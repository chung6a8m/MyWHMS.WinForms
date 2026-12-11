using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyWHMS.WinForms.Integration;
using static MyWHMS.WinForms.Integration.PurchasingFormat;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class PurchaseDraftLine(string id)
{
    internal string Id { get; } = id;
    internal int ProductId { get; set; }
    internal string ProductName { get; set; } = "";
    internal string? SourceId { get; set; }
    internal int UnitId { get; set; }
    internal string UnitName { get; set; } = "";
    internal string Quantity { get; set; } = "";
    internal string Price { get; set; } = "";

    internal (string, int, string?, int, string, string) Values =>
        (Id, ProductId, SourceId, UnitId, Quantity, Price);
}

internal sealed class PurchaseEditor : ObservableObject
{
    private readonly SessionBinding owner;
    private readonly IClientSession session;
    private readonly IPurchasingDocuments api;
    private readonly CancellationToken lifetime;
    private readonly HashSet<string> issuedIds = new(StringComparer.Ordinal);
    private (int Warehouse, int Vendor, int? Tax, string? Source, string Date) savedHeader;
    private (string, int, string?, int, string, string)[] savedLines = [];
    private SessionContext? sourceContext;
    private PurchaseDetail? source;
    private PurchaseDetail? comparison;
    private PurchaseAcknowledgement? acknowledgement;
    private PurchasingCommand? pending;
    private BackendException? stockRejection;
    private bool retryAllowed;
    private bool requiresRead;
    private bool accessRestricted;
    private bool revisionConflict;
    private bool busy;
    private long nextLine = 1;

    internal PurchaseEditor(PurchaseKind kind, string? id, SessionBinding owner, IClientSession session,
        IPurchasingDocuments api, CancellationToken lifetime)
    {
        Kind = kind;
        Id = id;
        this.owner = owner;
        this.session = session;
        this.api = api;
        this.lifetime = lifetime;
        Date = DateTime.Today.ToString("d", Culture);
        savedHeader = Header;
        Save = new AsyncRelayCommand(SaveCoreAsync, () => CanSave);
        Inspect = new AsyncRelayCommand(InspectCoreAsync, () => CanInspect);
        Retry = new AsyncRelayCommand(RetryCoreAsync, () => CanRetry);
    }

    internal CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("vi-VN");
    internal PurchaseKind Kind { get; }
    internal bool IsOrder => Kind == PurchaseKind.Order;
    internal string? Id { get; private set; }
    internal string? Number => Snapshot?.Entity?.Number;
    internal PurchaseDetail? Snapshot { get; private set; }
    internal PurchaseAcknowledgement? LastAcknowledgement { get; private set; }
    internal int WarehouseId { get; set; }
    internal int VendorId { get; set; }
    internal string VendorName { get; set; } = "";
    internal int? TaxId { get; set; }
    internal string TaxName { get; set; } = "";
    internal string? SourceId { get; private set; }
    internal string SourceNumber { get; private set; } = "";
    internal string Date { get; set; }
    internal string Status { get; private set; } = "";
    internal BackendFailure? Error { get; private set; }
    internal string? ErrorCode { get; private set; }
    internal string? InvalidLine { get; private set; }
    internal bool LastSaveSucceeded { get; private set; }
    internal List<PurchaseDraftLine> Lines { get; } = new();
    internal IAsyncRelayCommand Save { get; }
    internal IAsyncRelayCommand Inspect { get; }
    internal IAsyncRelayCommand Retry { get; }
    internal event Action? Replaced;
    internal event Action? ServerChanged;

    internal SessionContext? Context => session.Context is { } current && ReferenceEquals(current.Binding, owner)
        ? current : null;
    private int BoundWarehouse => acknowledgement == null ? Snapshot?.Entity?.WarehouseId ?? WarehouseId : WarehouseId;
    private bool MayRetrieve => Context is { } context && PurchasingDocuments.Allows(context, Kind, "Retrieve") &&
        (BoundWarehouse == 0 || PurchasingDocuments.InScope(context, BoundWarehouse));
    internal bool CanRead => !accessRestricted && MayRetrieve;
    internal bool Busy => busy;
    internal bool BlocksClose => busy || pending != null;
    internal bool IsDirty => Header != savedHeader || !Lines.Select(line => line.Values).SequenceEqual(savedLines);
    internal bool CanEdit => !busy && pending == null && !requiresRead && CanRead &&
        (Id == null || Snapshot?.Entity?.State == 1) &&
        PurchasingDocuments.Allows(Context, Kind, Id == null ? "Create" : "Update");
    internal bool SourceReady => source?.Entity?.State == (int)PurchaseOrderState.Confirmed &&
        ReferenceEquals(sourceContext, Context) && PurchasingDocuments.InScope(Context, WarehouseId);
    internal bool HasSourceLines => SourceReady && source!.Lines!.Any(IsEligibleSource);
    internal bool SaveAllowed => CanEdit && !revisionConflict && (IsOrder || SourceReady);
    internal bool CanSave => SaveAllowed && IsDirty;
    internal bool CanRefresh => !busy && MayRetrieve && pending is not { IsStock: true } &&
        (Id != null || pending == null && !IsOrder && SourceId != null);
    internal bool CanAcceptComparison => !busy && CanRead && comparison != null && pending != null;
    internal bool CanInspect => !busy && pending is { IsStock: true } command && CanInspectCommand(Context, command);
    internal bool OutcomeCheckBlocked => Context is { } context && pending is { } command &&
        (command.IsStock ? !CanInspectCommand(context, command) : !MayRetrieve);
    internal bool CanRetry => CanInspect && retryAllowed && pending is { } command &&
        PurchasingDocuments.Allows(Context, Kind, command.Action.ToString());

    private (int, int, int?, string?, string) Header => (WarehouseId, VendorId, TaxId, SourceId, Date);
    private bool Live => !lifetime.IsCancellationRequested;

    private static bool CanInspectCommand(SessionContext? context, PurchasingCommand command) =>
        PurchasingDocuments.Allows(context, command.Kind, "Inspect" + command.Action) &&
        PurchasingDocuments.InScope(context, command.WarehouseId);

    internal void Notify()
    {
        if (!Live) return;
        OnPropertyChanged(string.Empty);
        Save.NotifyCanExecuteChanged();
        Inspect.NotifyCanExecuteChanged();
        Retry.NotifyCanExecuteChanged();
    }

    internal void AuthorizationChanged()
    {
        comparison = null;
        retryAllowed = false;
        Notify();
    }

    internal PurchaseDraftLine? AddLine()
    {
        if (!CanEdit || (!IsOrder && !HasSourceLines)) return null;
        string id;
        do
        {
            id = nextLine.ToString(CultureInfo.InvariantCulture);
            nextLine = nextLine == long.MaxValue ? 1 : nextLine + 1;
        } while (!issuedIds.Add(id));
        var line = new PurchaseDraftLine(id);
        Lines.Add(line);
        Notify();
        return line;
    }

    internal void RemoveLine(PurchaseDraftLine line)
    {
        if (CanEdit && Lines.Remove(line)) Notify();
    }

    internal async Task SelectSourceAsync(PurchaseDocument order)
    {
        if (IsOrder || Id != null || !CanEdit || !PurchasingDocuments.InScope(Context, order.WarehouseId)) return;
        if (SourceId != order.Id)
        {
            SourceId = order.Id;
            SourceNumber = order.Number;
            WarehouseId = order.WarehouseId;
            source = null;
            Lines.Clear();
            Replaced?.Invoke();
        }
        await RefreshAsync(discardEdits: false, sourceOnly: true);
    }

    internal IReadOnlyList<PurchaseLine> EligibleLines(PurchaseDraftLine line)
    {
        if (!SourceReady) return Array.Empty<PurchaseLine>();
        return source!.Lines!.Where(item => IsEligibleSource(item) &&
            !Lines.Any(other => !ReferenceEquals(other, line) && other.SourceId == item.LineId)).ToArray();
    }

    private bool IsEligibleSource(PurchaseLine line) => Positive(line.UnfulfilledQuantity) ||
        Snapshot?.Lines?.Any(saved => saved.PurchaseOrderLineId == line.LineId) == true;

    internal bool SelectLineSource(PurchaseDraftLine line, string sourceId)
    {
        if (!CanEdit || EligibleLines(line).FirstOrDefault(item => item.LineId == sourceId) is not { } selection)
            return false;
        if (line.SourceId != sourceId)
        {
            line.SourceId = sourceId;
            line.ProductName = selection.ProductName;
            line.UnitId = selection.UnitMeasureId;
            line.UnitName = selection.UnitName;
        }
        return true;
    }

    internal bool CanTransition(PurchaseAction action)
    {
        if (busy || pending != null || requiresRead || revisionConflict || IsDirty || !CanRead ||
            Snapshot?.Entity is not { } row || !PurchasingDocuments.Allows(Context, Kind, action.ToString()))
            return false;
        if (!IsOrder)
            return action switch
            {
                PurchaseAction.Confirm => row.State == (int)PurchaseReceiptState.Draft && Snapshot.OrderOpen == true && SourceReady,
                PurchaseAction.Cancel => row.State is (int)PurchaseReceiptState.Draft or (int)PurchaseReceiptState.Confirmed,
                PurchaseAction.Post => row.State == (int)PurchaseReceiptState.Confirmed && Snapshot.OrderOpen == true,
                PurchaseAction.Reverse => row.State == (int)PurchaseReceiptState.Posted && Snapshot.OrderOpen == true,
                _ => false
            };
        bool hasPosted = Snapshot.Lines!.Any(line => Positive(line.ReceivedQuantity));
        return action switch
        {
            PurchaseAction.Confirm => row.State == (int)PurchaseOrderState.Draft,
            PurchaseAction.Cancel => row.State is (int)PurchaseOrderState.Draft or (int)PurchaseOrderState.Confirmed &&
                Snapshot.HasOpenReceipts == false && !hasPosted,
            PurchaseAction.Close => row.State == (int)PurchaseOrderState.Confirmed && Snapshot.HasOpenReceipts == false && hasPosted,
            _ => false
        };
    }

    internal Task TransitionAsync(PurchaseAction action, string? reason = null)
    {
        if (!CanTransition(action) || Context is not { } context) return Task.CompletedTask;
        var row = Snapshot!.Entity!;
        var normalizedReason = action == PurchaseAction.Reverse ? reason?.Trim() : null;
        if (action == PurchaseAction.Reverse &&
            (string.IsNullOrEmpty(normalizedReason) || normalizedReason!.Length > 250 || normalizedReason.Any(char.IsControl)))
        {
            Show("PurchaseReasonRequired");
            return Task.CompletedTask;
        }
        DocumentRequest request = action is PurchaseAction.Post or PurchaseAction.Reverse
            ? new StockRequest(row.Id, row.Revision, Guid.NewGuid(), normalizedReason)
            : new DocumentRequest(row.Id, row.Revision);
        var receiptLines = request is StockRequest ? Snapshot.Lines!.Select(line => line.LineId) : null;
        return SendAsync(context, new PurchasingCommand(Kind, action, row.WarehouseId, request, receiptLines), isRetry: false);
    }

    private async Task SaveCoreAsync()
    {
        LastSaveSucceeded = false;
        if (!CanSave || Context is not { } context) return;
        InvalidLine = null;
        if (!DateTime.TryParseExact(Date.Trim(), ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd"], Culture, DateTimeStyles.None, out var date) ||
            date == DateTime.MinValue || !PurchasingDocuments.InScope(context, WarehouseId) ||
            IsOrder && VendorId == 0 || Lines.Count == 0)
        {
            Show("PurchaseInvalidHeader");
            return;
        }
        var dateWire = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var revision = Snapshot?.Entity?.Revision;
        var orderLines = new List<OrderLineInput>();
        var receiptLines = new List<ReceiptLineInput>();
        foreach (var line in Lines)
        {
            var quantity = InputDecimal(line.Quantity, Culture, false);
            var price = IsOrder ? InputDecimal(line.Price, Culture, true) : null;
            if (quantity == null || line.UnitId == 0 || (IsOrder ? line.ProductId == 0 || price == null :
                !EligibleLines(line).Any(item => item.LineId == line.SourceId)))
            {
                InvalidLine = line.Id;
                Show("PurchaseInvalidLine");
                return;
            }
            if (IsOrder) orderLines.Add(new OrderLineInput(line.Id, line.ProductId, line.UnitId, quantity, price!));
            else receiptLines.Add(new ReceiptLineInput(line.Id, line.SourceId!, line.UnitId, quantity));
        }
        DocumentRequest request = IsOrder
            ? new OrderSave(Id, revision, WarehouseId, VendorId, dateWire, TaxId, orderLines)
            : new ReceiptSave(Id, revision, SourceId!, dateWire, receiptLines);
        await SendAsync(context, new PurchasingCommand(Kind, Id == null ? PurchaseAction.Create : PurchaseAction.Update,
            WarehouseId, request), isRetry: false);
    }

    private async Task SendAsync(SessionContext context, PurchasingCommand command, bool isRetry)
    {
        if (!isRetry) stockRejection = null;
        retryAllowed = false;
        pending = command;
        Begin();
        try
        {
            var ack = await api.SendAsync(context, command, lifetime);
            if (!Live) return;
            Id = ack.Id;
            acknowledgement = LastAcknowledgement = ack;
            pending = null;
            requiresRead = true;
            CaptureBaseline();
            LastSaveSucceeded = true;
            Notify();
            try { await LoadCurrentAsync("PurchaseSaved"); }
            finally { if (Live) ServerChanged?.Invoke(); }
        }
        catch (PurchaseOutcomeUnknownException error)
        {
            if (!isRetry) stockRejection = error.Rejection;
            Status = Id == null ? "PurchaseUnknownCreate" : "PurchaseUnknown";
        }
        catch (BackendException error)
        {
            if (!isRetry) pending = null;
            revisionConflict |= error.Failure == BackendFailure.Conflict;
            Record(error);
        }
        catch (OperationCanceledException) when (!Live) { }
        finally { End(); }
    }

    internal async Task RefreshAsync(bool discardEdits, bool sourceOnly = false)
    {
        if (!CanRefresh || pending is { IsStock: true }) return;
        if (!sourceOnly && pending == null && IsDirty && !discardEdits && !requiresRead)
        {
            if (IsOrder || SourceId == null) return;
            sourceOnly = true;
        }
        Begin();
        try
        {
            if (sourceOnly || Id == null)
                await LoadSourceAsync();
            else if (pending is { } command)
            {
                var current = await ReadCurrentAsync();
                if (!Live) return;
                comparison = Identity(current.Entity?.Revision) > Identity(command.Request.Revision) ? current : null;
                Status = comparison == null ? "PurchaseStillUnknown" : "PurchaseCompare";
            }
            else
                await LoadCurrentAsync("");
        }
        catch (BackendException error) { Record(error); }
        catch (OperationCanceledException) when (!Live) { }
        finally { End(); }
    }

    internal void AcceptComparison()
    {
        if (!CanAcceptComparison) return;
        Accept(comparison!);
        comparison = null;
        pending = null;
        Status = "PurchaseReconciled";
        ServerChanged?.Invoke();
        Notify();
    }

    internal string? ComparisonRevision => comparison?.Entity?.Revision;
    internal int? ComparisonState => comparison?.Entity?.State;
    internal PurchaseDetail? Comparison => CanAcceptComparison ? comparison : null;

    private async Task InspectCoreAsync()
    {
        if (!CanInspect || pending is not { } command || Context is not { } context) return;
        retryAllowed = false;
        Begin();
        try
        {
            var status = await api.InspectAsync(context, command, lifetime);
            RequireCurrent(context);
            if (status == "Unknown" && stockRejection == null)
            {
                retryAllowed = true;
                Status = "PurchaseRetryAvailable";
            }
            else
            {
                pending = null;
                Status = status == "Unknown" ? "PurchaseRejected" :
                    status == "Committed" ? "PurchaseCommitted" : "PurchaseSuperseded";
                if (status != "Unknown")
                {
                    requiresRead = true;
                    ServerChanged?.Invoke();
                    await LoadCurrentAsync(Status);
                }
                else if (stockRejection != null) Record(stockRejection);
            }
        }
        catch (BackendException error) { Record(error); }
        catch (OperationCanceledException) when (!Live) { }
        finally { End(); }
    }

    private Task RetryCoreAsync() => CanRetry && pending is { } command && Context is { } context
        ? SendAsync(context, command, isRetry: true) : Task.CompletedTask;

    private async Task<PurchaseDetail> ReadCurrentAsync()
    {
        var context = MayRetrieve ? Context! : throw new BackendException(BackendFailure.Denied);
        PurchaseDetail result;
        try { result = await api.RetrieveAsync(context, Kind, Id!, lifetime); }
        catch (BackendException error) when (error.Failure is BackendFailure.Unavailable or BackendFailure.Denied)
        {
            if (Context == null || ReferenceEquals(context, Context)) accessRestricted = true;
            throw;
        }
        RequireCurrent(context);
        accessRestricted = false;
        return result;
    }

    private async Task LoadCurrentAsync(string message)
    {
        try
        {
            var detail = await ReadCurrentAsync();
            if (acknowledgement is { } ack && Identity(detail.Entity?.Revision) < Identity(ack.Revision))
                throw new BackendException(BackendFailure.Protocol);
            Accept(detail);
            Status = message;
        }
        catch (BackendException error)
        {
            Record(error);
            if (requiresRead) Status = acknowledgement != null ? "PurchaseSavedRefresh" : message;
            return;
        }
        if (!IsOrder && Snapshot?.Entity?.State == 1) await LoadSourceAsync();
    }

    private async Task LoadSourceAsync()
    {
        sourceContext = null;
        source = null;
        if (SourceId == null) return;
        var context = Context ?? throw new BackendException(BackendFailure.Denied);
        var detail = await api.RetrieveAsync(context, PurchaseKind.Order, SourceId, lifetime);
        RequireCurrent(context);
        source = detail;
        sourceContext = context;
        Status = !SourceReady ? "PurchaseSourceClosed" : HasSourceLines ? "" : "PurchaseNoSourceLines";
    }

    private void Accept(PurchaseDetail detail)
    {
        Snapshot = detail;
        var row = detail.Entity!;
        acknowledgement = null;
        requiresRead = revisionConflict = false;
        WarehouseId = row.WarehouseId;
        VendorId = row.VendorId;
        VendorName = row.VendorName;
        TaxId = row.TaxId;
        TaxName = "";
        SourceId = row.PurchaseOrderId;
        SourceNumber = row.PurchaseOrderNumber ?? "";
        Date = row.Date.ToString("d", Culture);
        Lines.Clear();
        foreach (var line in detail.Lines!)
        {
            issuedIds.Add(line.LineId);
            Lines.Add(new PurchaseDraftLine(line.LineId)
            {
                ProductId = line.ProductId, ProductName = line.ProductName, SourceId = line.PurchaseOrderLineId,
                UnitId = line.UnitMeasureId, UnitName = line.UnitName, Quantity = DisplayDecimal(line.Quantity, Culture),
                Price = DisplayDecimal(line.UnitPrice, Culture)
            });
        }
        CaptureBaseline();
        Replaced?.Invoke();
    }

    private void CaptureBaseline()
    {
        savedHeader = Header;
        savedLines = Lines.Select(line => line.Values).ToArray();
    }

    private void RequireCurrent(SessionContext context)
    {
        lifetime.ThrowIfCancellationRequested();
        if (!ReferenceEquals(context, Context)) throw new BackendException(BackendFailure.ObsoleteContext);
    }

    internal void Show(string key)
    {
        Error = null;
        ErrorCode = null;
        Status = key;
        Notify();
    }

    private void Record(BackendException error)
    {
        if (!Live) return;
        Error = error.Failure;
        ErrorCode = error.Code;
    }

    private void Begin()
    {
        busy = true;
        Show("");
    }

    private void End()
    {
        busy = false;
        Notify();
    }
}
