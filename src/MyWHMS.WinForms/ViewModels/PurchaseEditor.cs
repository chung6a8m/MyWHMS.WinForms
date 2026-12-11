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
    private readonly string? sourceOrderHint;
    private readonly HashSet<string> issuedIds = new(StringComparer.Ordinal);
    private (int Warehouse, int Party, int? Tax, string? Source, string Date) savedHeader;
    private (string, int, string?, int, string, string)[] savedLines = [];
    private SessionContext? sourceContext;
    private PurchaseDetail? source;
    private PurchaseComparison? comparison;
    private PurchaseAcknowledgement? acknowledgement;
    private PurchasingCommand? pending;
    private BackendException? stockRejection;
    private bool retryAllowed;
    private bool requiresRead;
    private bool accessRestricted;
    private bool revisionConflict;
    private bool busy;
    private bool detailStale;
    private bool sourceStale;
    private long dependencyGeneration;
    private long nextLine = 1;

    internal PurchaseEditor(PurchaseKind kind, string? id, SessionBinding owner, IClientSession session,
        IPurchasingDocuments api, CancellationToken lifetime, string? sourceOrderHint = null)
    {
        Kind = kind;
        Id = id;
        this.owner = owner;
        this.session = session;
        this.api = api;
        this.lifetime = lifetime;
        this.sourceOrderHint = sourceOrderHint;
        Date = DateTime.Today.ToString("d", Culture);
        savedHeader = Header;
        Save = new AsyncRelayCommand(SaveCoreAsync, () => CanSave);
        Inspect = new AsyncRelayCommand(InspectCoreAsync, () => CanInspect);
        Retry = new AsyncRelayCommand(RetryCoreAsync, () => CanRetry);
    }

    internal CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("vi-VN");
    internal PurchaseKind Kind { get; }
    internal bool IsOrder => Kind.IsOrder();
    internal string? Id { get; private set; }
    internal string? Number => Snapshot?.Entity?.Number;
    internal PurchaseDetail? Snapshot { get; private set; }
    internal PurchaseAcknowledgement? LastAcknowledgement { get; private set; }
    internal int WarehouseId { get; set; }
    internal int PartyId { get; set; }
    internal string PartyName { get; set; } = "";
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
    internal event Action<string>? OrderChanged;

    internal SessionContext? Context => session.Context is { } current && ReferenceEquals(current.Binding, owner)
        ? current : null;
    private int BoundWarehouse => acknowledgement == null ? Snapshot?.Entity?.WarehouseId ?? WarehouseId : WarehouseId;
    private bool MayRetrieve => Context is { } context && PurchasingDocuments.Allows(context, Kind, "Retrieve") &&
        (BoundWarehouse == 0 || PurchasingDocuments.InScope(context, BoundWarehouse));
    internal bool CanRead => !accessRestricted && MayRetrieve;
    internal bool Busy => busy;
    internal bool DependencyStale => detailStale || sourceStale;
    internal bool RevisionConflict => revisionConflict;
    internal bool LinkedToAnotherTab { get; private set; }
    internal bool BlocksClose => busy || pending != null;
    internal bool IsDirty => Header != savedHeader || !Lines.Select(line => line.Values).SequenceEqual(savedLines);
    internal bool CanEdit => !LinkedToAnotherTab && !busy && pending == null && !requiresRead && CanRead &&
        (Id == null || Snapshot?.Entity?.State == 1) &&
        PurchasingDocuments.Allows(Context, Kind, Id == null ? "Create" : "Update");
    internal bool SourceReady => source?.Entity?.State == (int)PurchaseOrderState.Confirmed &&
        ReferenceEquals(sourceContext, Context) && PurchasingDocuments.InScope(Context, WarehouseId);
    internal bool HasSourceLines => SourceReady && source!.Lines!.Any(IsEligibleSource);
    internal bool SaveAllowed => CanEdit && !revisionConflict && (IsOrder ? !detailStale : SourceReady);
    internal bool CanSave => SaveAllowed && IsDirty;
    internal bool CanRefresh => !busy && MayRetrieve && pending is not { IsStock: true } &&
        (Id != null || pending == null && !IsOrder && SourceId != null);
    internal bool CanAcceptComparison => !busy && CanRead && comparison != null && pending != null &&
        ReferenceEquals(comparison.Context, Context);
    internal bool CanInspect => !busy && pending is { IsStock: true } command && CanInspectCommand(Context, command);
    internal bool OutcomeCheckBlocked => Context is { } context && pending is { } command &&
        (command.IsStock ? !CanInspectCommand(context, command) : !MayRetrieve);
    internal bool CanRetry => CanInspect && retryAllowed && pending is { } command &&
        PurchasingDocuments.Allows(Context, Kind, command.Action.ToString());

    private (int, int, int?, string?, string) Header => (WarehouseId, PartyId, TaxId, SourceId, Date);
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

    internal bool InvalidateDependency(string orderId)
    {
        var relatedOrder = IsOrder ? Id : SourceId ?? sourceOrderHint;
        if (!Live || relatedOrder != orderId)
            return false;
        dependencyGeneration++;
        detailStale = Id != null;
        sourceStale = !IsOrder && SourceId != null;
        sourceContext = null;
        source = null;
        comparison = null;
        retryAllowed = false;
        Notify();
        return true;
    }

    internal void SetLinkedToAnotherTab(bool linked)
    {
        if (LinkedToAnotherTab == linked) return;
        LinkedToAnotherTab = linked;
        Notify();
    }

    private void NotifyOrderChanged()
    {
        if ((IsOrder ? Id : SourceId) is { } orderId) OrderChanged?.Invoke(orderId);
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
            sourceStale = false;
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

    internal string? SourceQuantity(PurchaseLine line) =>
        Kind == PurchaseKind.Delivery ? line.ReservedQuantity : line.UnfulfilledQuantity;

    private bool IsEligibleSource(PurchaseLine line) => Positive(SourceQuantity(line)) ||
        Snapshot?.Lines?.Any(saved => saved.SourceLineId(Kind) == line.LineId) == true;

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
        if (LinkedToAnotherTab || busy || pending != null || requiresRead || detailStale || revisionConflict || IsDirty || !CanRead ||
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
        bool sales = Kind == PurchaseKind.SalesOrder;
        bool openDependents = (sales ? Snapshot.HasOpenDeliveries : Snapshot.HasOpenReceipts) != false;
        bool hasPosted = !sales && Snapshot.Lines!.Any(line => Positive(line.ReceivedQuantity));
        return action switch
        {
            PurchaseAction.Confirm => row.State == (int)PurchaseOrderState.Draft,
            PurchaseAction.Cancel => row.State is (int)PurchaseOrderState.Draft or (int)PurchaseOrderState.Confirmed &&
                !openDependents && !hasPosted,
            PurchaseAction.Close => row.State == (int)PurchaseOrderState.Confirmed && !openDependents && (sales || hasPosted),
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
        var receiptLines = Kind == PurchaseKind.Receipt && request is StockRequest
            ? Snapshot.Lines!.Select(line => line.LineId) : null;
        return SendAsync(context, new PurchasingCommand(Kind, action, row.WarehouseId, request, receiptLines), isRetry: false);
    }

    private async Task SaveCoreAsync()
    {
        LastSaveSucceeded = false;
        if (!CanSave || Context is not { } context) return;
        InvalidLine = null;
        if (!DateTime.TryParseExact(Date.Trim(), ["d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd"], Culture, DateTimeStyles.None, out var date) ||
            date == DateTime.MinValue || !PurchasingDocuments.InScope(context, WarehouseId) ||
            IsOrder && PartyId == 0 || Lines.Count == 0)
        {
            Show(Kind.IsSales() ? "SalesInvalidHeader" : "PurchaseInvalidHeader");
            return;
        }
        var dateWire = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var revision = Snapshot?.Entity?.Revision;
        var orderLines = new List<OrderLineInput>();
        var receiptLines = new List<ReceiptLineInput>();
        var deliveryLines = new List<SalesDeliveryLineInput>();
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
            else if (Kind == PurchaseKind.Delivery)
                deliveryLines.Add(new SalesDeliveryLineInput(line.Id, line.SourceId!, line.UnitId, quantity));
            else receiptLines.Add(new ReceiptLineInput(line.Id, line.SourceId!, line.UnitId, quantity));
        }
        DocumentRequest request = Kind switch
        {
            PurchaseKind.Order => new OrderSave(Id, revision, WarehouseId, PartyId, dateWire, TaxId, orderLines),
            PurchaseKind.Receipt => new ReceiptSave(Id, revision, SourceId!, dateWire, receiptLines),
            PurchaseKind.SalesOrder => new SalesOrderSave(Id, revision, WarehouseId, PartyId, dateWire, TaxId, orderLines),
            _ => new SalesDeliverySave(Id, revision, SourceId!, dateWire, deliveryLines)
        };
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
            NotifyOrderChanged();
            try { await LoadCurrentAsync("PurchaseSaved"); }
            finally { if (Live) ServerChanged?.Invoke(); }
        }
        catch (PurchaseOutcomeUnknownException error)
        {
            if (!isRetry) stockRejection = error.Rejection;
            Status = Id == null ? "PurchaseUnknownCreate" : "PurchaseUnknown";
            NotifyOrderChanged();
            if (Live && (command.Kind == PurchaseKind.Delivery && command.IsStock ||
                command.Kind == PurchaseKind.SalesOrder && command.Action is PurchaseAction.Confirm or PurchaseAction.Close or PurchaseAction.Cancel))
                ServerChanged?.Invoke();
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

    internal async Task RefreshAsync(bool discardEdits, bool sourceOnly = false, bool preserveEdits = false)
    {
        if (!CanRefresh || pending is { IsStock: true }) return;
        bool preserving = !discardEdits && pending == null && !requiresRead && (IsDirty || preserveEdits);
        if (!sourceOnly && preserving)
        {
            sourceOnly = !IsOrder && SourceId != null;
            if (!sourceOnly && (!detailStale || Snapshot == null)) return;
        }
        comparison = null;
        Begin();
        try
        {
            if (sourceOnly || Id == null)
                await LoadSourceAsync();
            else if (pending is { } command)
            {
                var context = Context!;
                var current = await ReadCurrentAsync();
                RequireCurrent(context);
                if (Identity(current.Entity?.Revision) > Identity(command.Request.Revision))
                    comparison = new PurchaseComparison(command, Snapshot?.Entity?.State ?? 1, current, context);
                Status = comparison == null ? "PurchaseStillUnknown" : "PurchaseCompare";
            }
            else if (preserving)
            {
                var current = await ReadCurrentAsync();
                if (current.Entity!.Revision == Snapshot!.Entity!.Revision)
                {
                    Snapshot = current;
                    detailStale = false;
                }
                else
                {
                    revisionConflict = true;
                    Status = "PurchaseDirtyRevisionChanged";
                }
            }
            else
                await LoadCurrentAsync("");
        }
        catch (BackendException error)
        {
            if (pending != null) Status = "PurchaseStillUnknown";
            Record(error);
        }
        catch (OperationCanceledException) when (!Live) { }
        finally { End(); }
    }

    internal void AcceptComparison(PurchaseComparison expected)
    {
        if (!CanAcceptComparison || !ReferenceEquals(comparison, expected)) return;
        Accept(expected.Detail);
        comparison = null;
        pending = null;
        if (!IsOrder && Snapshot?.Entity?.State == (int)PurchaseReceiptState.Draft)
        {
            sourceContext = null;
            sourceStale = true;
        }
        Status = "PurchaseReconciled";
        NotifyOrderChanged();
        ServerChanged?.Invoke();
        Notify();
    }

    internal string? ComparisonRevision => Comparison?.Detail.Entity?.Revision;
    internal int? ComparisonState => Comparison?.Detail.Entity?.State;
    internal PurchaseComparison? Comparison => CanAcceptComparison ? comparison : null;

    private async Task InspectCoreAsync()
    {
        if (!CanInspect || pending is not { } command || Context is not { } context) return;
        retryAllowed = false;
        var generation = dependencyGeneration;
        Begin();
        try
        {
            var status = await api.InspectAsync(context, command, lifetime);
            RequireCurrent(context);
            RequireDependencyGeneration(generation);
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
                    NotifyOrderChanged();
                    try { await LoadCurrentAsync(Status); }
                    finally { if (Live) ServerChanged?.Invoke(); }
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
        var generation = dependencyGeneration;
        PurchaseDetail result;
        try { result = await api.RetrieveAsync(context, Kind, Id!, lifetime); }
        catch (BackendException error) when (error.Failure is BackendFailure.Unavailable or BackendFailure.Denied)
        {
            if (Context == null || ReferenceEquals(context, Context)) accessRestricted = true;
            throw;
        }
        RequireCurrent(context);
        RequireDependencyGeneration(generation);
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
        var generation = dependencyGeneration;
        var detail = await api.RetrieveAsync(context, Kind.ParentOrder(), SourceId, lifetime);
        RequireCurrent(context);
        RequireDependencyGeneration(generation);
        if (detail.Entity!.WarehouseId != WarehouseId) throw new BackendException(BackendFailure.Protocol);
        source = detail;
        sourceContext = context;
        sourceStale = false;
        Status = !SourceReady ? Kind.IsSales() ? "SalesSourceClosed" : "PurchaseSourceClosed" :
            HasSourceLines ? "" : Kind.IsSales() ? "SalesNoSourceLines" : "PurchaseNoSourceLines";
    }

    private void Accept(PurchaseDetail detail)
    {
        Snapshot = detail;
        var row = detail.Entity!;
        acknowledgement = null;
        requiresRead = revisionConflict = detailStale = false;
        if (!IsOrder && row.State != (int)PurchaseReceiptState.Draft)
            sourceStale = false;
        WarehouseId = row.WarehouseId;
        PartyId = row.PartyId(Kind);
        PartyName = row.PartyName(Kind);
        TaxId = row.TaxId;
        TaxName = "";
        SourceId = row.SourceOrderId(Kind);
        SourceNumber = row.SourceOrderNumber(Kind) ?? "";
        Date = row.Date.ToString("d", Culture);
        Lines.Clear();
        foreach (var line in detail.Lines!)
        {
            issuedIds.Add(line.LineId);
            Lines.Add(new PurchaseDraftLine(line.LineId)
            {
                ProductId = line.ProductId, ProductName = line.ProductName, SourceId = line.SourceLineId(Kind),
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

    private void RequireDependencyGeneration(long generation)
    {
        if (generation != dependencyGeneration) throw new BackendException(BackendFailure.ObsoleteContext);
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
