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

internal sealed class WarehouseDraftLine
{
    internal string? SourceId { get; set; }
    internal int ProductId { get; set; }
    internal string Product { get; set; } = "";
    internal int UnitId { get; set; }
    internal string Unit { get; set; } = "";
    internal int Warehouse { get; set; }
    internal string Quantity { get; set; } = "";
    internal string Cost { get; set; } = "";
    internal WarehouseLine? Facts { get; set; }
    internal (string?, int, int, int, string, string) Input => (SourceId, ProductId, UnitId, Warehouse, Quantity, Cost);
}

internal sealed class WarehouseEditor : ObservableObject
{
    private readonly SessionBinding owner;
    private readonly IClientSession session;
    private readonly IWarehouseDocuments api;
    private readonly CancellationToken lifetime;
    private SessionContext? loadedContext;
    private SessionContext? sourceContext;
    private int sourceGeneration;
    private WarehouseSourceLine[] sourceLines = [];
    private (string, int, int, AdjustmentKind, ReturnKind, string, string?) savedHeader;
    private (string?, int, int, int, string, string)[] savedLines = [];
    private WarehouseCommand? pending;
    private (WarehouseDetail Detail, SessionContext Context)? comparison;
    private BackendException? initialStockRejection;
    private bool retry;
    private bool requiresRead;
    private bool revisionConflict;

    internal WarehouseEditor(WarehouseKind kind, string? id, SessionBinding owner, IClientSession session,
        IWarehouseDocuments api, CancellationToken lifetime)
    {
        Kind = kind;
        Id = id;
        this.owner = owner;
        this.session = session;
        this.api = api;
        this.lifetime = lifetime;
        Date = DateTime.Today.ToString("dd/MM/yyyy", Culture);
        Capture();
        Save = new AsyncRelayCommand(SaveAsync, () => CanSave);
        Inspect = new AsyncRelayCommand(InspectAsync, () => CanInspect);
        Retry = new AsyncRelayCommand(RetryAsync, () => CanRetry);
    }

    internal static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("vi-VN");
    internal WarehouseKind Kind { get; }
    internal string? Id { get; private set; }
    internal WarehouseDetail? Detail { get; private set; }
    internal WarehouseDetail? Comparison => comparison is { } candidate && ReferenceEquals(candidate.Context, Context)
        ? candidate.Detail : null;
    internal PurchaseAcknowledgement? Acknowledgement { get; private set; }
    internal string Date { get; set; }
    internal int Warehouse { get; set; }
    internal int Destination { get; set; }
    internal string Reason { get; set; } = "";
    internal AdjustmentKind Adjustment { get; set; } = AdjustmentKind.Positive;
    internal ReturnKind Return { get; set; }
    internal WarehouseSource? Source { get; private set; }
    internal List<WarehouseDraftLine> Lines { get; } = new();
    internal bool Busy { get; private set; }
    internal bool Linked { get; set; }
    internal string Status { get; private set; } = "";
    internal BackendException? Error { get; private set; }
    internal AsyncRelayCommand Save { get; }
    internal AsyncRelayCommand Inspect { get; }
    internal AsyncRelayCommand Retry { get; }
    internal event Action<bool>? ServerChanged;

    private bool Live => !lifetime.IsCancellationRequested;
    internal SessionContext? Context => Live && session.Context is { } context && ReferenceEquals(context.Binding, owner)
        ? context : null;
    internal bool CanSee => Context is { } context && Allows(context, "Retrieve") &&
        WarehouseDocuments.InScope(context, Detail?.Warehouses(Kind) ??
            (Source is { } selected ? [selected.WarehouseId] : context.Warehouses.Select(w => w.Id)));
    internal bool CanEdit => CanSee && !Busy && pending == null && !Linked && !requiresRead && !revisionConflict &&
        (Id == null || Detail?.Header.State == 1 && ReferenceEquals(Context, loadedContext)) &&
        Allows(Context, Id == null ? "Create" : "Update") && WarehouseDocuments.CanUseDraftLookups(Context, Kind) &&
        (Source == null || PurchasingDocuments.InScope(Context, Source.WarehouseId));
    internal bool SourceReady => sourceContext != null && ReferenceEquals(Context, sourceContext);
    internal bool CanSave => CanEdit && IsDirty && (Kind != WarehouseKind.CommercialReturn || SourceReady);
    internal bool CanRefresh => CanSee && !Busy && pending?.Action.Stock() != true && (Id != null || Source != null);
    internal bool IsDirty => Header != savedHeader || !Lines.Select(line => line.Input).SequenceEqual(savedLines);
    internal bool BlocksClose => Busy || pending != null;
    internal bool CanInspect => !Busy && pending is { } action && action.Action.Stock() &&
        Allows(Context, "Inspect" + action.Action) && WarehouseDocuments.InScope(Context, action.Warehouses);
    internal bool CanRetry => !Busy && retry && pending is { } action &&
        Allows(Context, action.Action.ToString()) && WarehouseDocuments.InScope(Context, action.Warehouses);
    private (string, int, int, AdjustmentKind, ReturnKind, string, string?) Header =>
        (Date, Warehouse, Destination, Adjustment, Return, Reason, Source?.Id);

    internal void Notify()
    {
        if (!lifetime.IsCancellationRequested) OnPropertyChanged("");
        Save.NotifyCanExecuteChanged();
        Inspect.NotifyCanExecuteChanged();
        Retry.NotifyCanExecuteChanged();
    }

    internal void AuthorizationChanged()
    {
        if (!ReferenceEquals(Context, sourceContext)) sourceContext = null;
        comparison = null;
        retry = false;
        Notify();
    }

    internal void InvalidateSource()
    {
        if (Kind != WarehouseKind.CommercialReturn) return;
        sourceGeneration++;
        sourceContext = null;
        Notify();
    }

    internal async Task SelectSourceAsync(WarehouseSource source)
    {
        if (Kind != WarehouseKind.CommercialReturn || !CanEdit || Id != null || Context is not { } context ||
            !PurchasingDocuments.InScope(context, source.WarehouseId)) return;
        await RunAsync(async () =>
        {
            int generation = sourceGeneration;
            var rows = await api.SourceLinesAsync(context, Return, source, null, lifetime);
            RequireCurrent(context);
            if (generation != sourceGeneration)
            {
                Status = "WarehouseSourceStale";
                return;
            }
            if (Source?.Id != source.Id) Lines.Clear();
            Source = source;
            sourceLines = rows;
            sourceContext = context;
        });
    }

    internal void ChangeReturnKind(ReturnKind kind)
    {
        if (Return == kind || Id != null || !CanEdit) return;
        Return = kind;
        Source = null;
        sourceContext = null;
        Lines.Clear();
        Notify();
    }

    internal IEnumerable<WarehouseSourceLine> EligibleSourceLines(WarehouseDraftLine line) =>
        SourceReady ? sourceLines.Where(source => Positive(source.RemainingBaseQuantity) &&
            !Lines.Any(other => !ReferenceEquals(other, line) && other.SourceId == source.Id)) : [];

    internal WarehouseSourceLine? SelectedSourceLine(WarehouseDraftLine line) =>
        SourceReady ? sourceLines.FirstOrDefault(source => source.Id == line.SourceId) : null;

    internal bool CanTransition(WarehouseAction action) => CanSee && !Busy && !Linked && !IsDirty && pending == null &&
        !requiresRead && !revisionConflict && ReferenceEquals(Context, loadedContext) &&
        Detail is { } detail && Allows(Context, action.ToString()) && WarehouseWorkflow.AllowsTransition(Kind, detail.Header, action);

    internal Task TransitionAsync(WarehouseAction action, string? reason, string? receiptDate)
    {
        if (!CanTransition(action) || Context is not { } context || Detail is not { } detail) return Task.CompletedTask;
        if (action.Reversal() && (string.IsNullOrWhiteSpace(reason) || reason!.Length > 250 || reason.Any(char.IsControl)) ||
            action == WarehouseAction.Receive && receiptDate is { Length: > 0 } && WarehouseWorkflow.Date(receiptDate) == null)
        {
            Show(action.Reversal() ? "PurchaseReasonRequired" : "PurchaseInvalidDates");
            return Task.CompletedTask;
        }
        var row = detail.Header;
        DocumentRequest request = action.Stock() ? new WarehouseOperation(row.Id, row.Revision, Guid.NewGuid(),
            action.Reversal() ? reason!.Trim() : null, action == WarehouseAction.Receive && receiptDate != null ?
                WarehouseWorkflow.Date(receiptDate) : null) : new DocumentRequest(row.Id, row.Revision);
        return SendAsync(context, new WarehouseCommand(Kind, action, request, detail.Warehouses(Kind)), isRetry: false);
    }

    internal async Task<bool> TrySaveAsync()
    {
        await Save.ExecuteAsync(null);
        return !IsDirty && pending == null;
    }

    private Task SaveAsync()
    {
        if (!CanSave || Context is not { } context) return Task.CompletedTask;
        var date = WarehouseWorkflow.Date(Date);
        var warehouses = DraftWarehouses().Concat(Detail?.Warehouses(Kind) ?? []).Distinct().ToArray();
        string reason = Reason.Trim();
        if (date == null || Lines.Count == 0 || !WarehouseDocuments.InScope(context, warehouses) ||
            Kind == WarehouseKind.WarehouseTransfer && Warehouse == Destination ||
            Kind == WarehouseKind.StockAdjustment && (Adjustment == AdjustmentKind.Negative && reason.Length == 0 ||
                reason.Length > 250 || reason.Any(char.IsControl)))
        {
            Show("WarehouseInvalidHeader");
            return Task.CompletedTask;
        }
        var request = MakeSave(date, reason);
        if (request == null)
        {
            Show("WarehouseInvalidLine");
            return Task.CompletedTask;
        }
        return SendAsync(context, new WarehouseCommand(Kind, Id == null ? WarehouseAction.Create : WarehouseAction.Update,
            request, warehouses), isRetry: false);
    }

    private IEnumerable<int> DraftWarehouses() => Kind switch
    {
        WarehouseKind.WarehouseTransfer => [Warehouse, Destination],
        WarehouseKind.StockAdjustment when Adjustment != AdjustmentKind.Scrap => Lines.Select(line => line.Warehouse),
        WarehouseKind.CommercialReturn => [Source?.WarehouseId ?? 0],
        _ => [Warehouse]
    };

    private DocumentRequest? MakeSave(string date, string reason)
    {
        var revision = Detail?.Header.Revision;
        var transfers = new List<TransferLineInput>();
        var counts = new List<CountLineInput>();
        var adjustments = new List<AdjustmentLineInput>();
        var returns = new List<ReturnLineInput>();
        var sourceIds = new HashSet<string>();
        foreach (var line in Lines)
        {
            var quantity = InputDecimal(line.Quantity, Culture, Kind == WarehouseKind.StockCount);
            var cost = line.Cost.Trim().Length == 0 ? null : InputDecimal(line.Cost, Culture, true);
            if (quantity == null || line.UnitId <= 0 || (Kind != WarehouseKind.CommercialReturn && line.ProductId <= 0) ||
                (line.Cost.Trim().Length > 0 && cost == null))
                return null;
            switch (Kind)
            {
                case WarehouseKind.WarehouseTransfer:
                    transfers.Add(new(line.ProductId, line.UnitId, quantity));
                    break;
                case WarehouseKind.StockCount:
                    counts.Add(new(line.ProductId, line.UnitId, quantity, cost));
                    break;
                case WarehouseKind.StockAdjustment:
                    adjustments.Add(new(Adjustment == AdjustmentKind.Scrap ? 0 : line.Warehouse,
                        line.ProductId, line.UnitId, quantity, Adjustment == AdjustmentKind.Positive ? cost : null));
                    break;
                case WarehouseKind.CommercialReturn:
                    if (SelectedSourceLine(line) is not { } source || !sourceIds.Add(source.Id) ||
                        !FitsSource(source, line.UnitId, quantity)) return null;
                    returns.Add(new(source.Id, line.UnitId, quantity));
                    break;
            }
        }
        return Kind switch
        {
            WarehouseKind.WarehouseTransfer => new TransferSave(Id, revision, Warehouse, Destination, date, transfers),
            WarehouseKind.StockCount => new CountSave(Id, revision, Warehouse, date, counts),
            WarehouseKind.StockAdjustment => new AdjustmentSave(Id, revision, Adjustment, date,
                Adjustment == AdjustmentKind.Scrap ? Warehouse : null, reason.Length == 0 ? null : reason, adjustments),
            _ => new ReturnSave(Id, revision, Return, Source!.Id, date, returns)
        };
    }

    private static bool FitsSource(WarehouseSourceLine source, int unit, string quantity)
    {
        if (unit != source.UnitMeasureId && unit != source.BaseUnitMeasureId) return false;
        var invariant = CultureInfo.InvariantCulture;
        decimal value = decimal.Parse(quantity, invariant);
        decimal factor = unit == source.UnitMeasureId ? decimal.Parse(source.Factor, invariant) : 1;
        try { return value * factor <= decimal.Parse(source.RemainingBaseQuantity, invariant); }
        catch (OverflowException) { return false; }
    }

    private async Task SendAsync(SessionContext context, WarehouseCommand action, bool isRetry)
    {
        if (!isRetry) initialStockRejection = null;
        retry = false;
        pending = action;
        await RunAsync(async () =>
        {
            try
            {
                var ack = await api.SendAsync(context, action, lifetime);
                if (!Live) return;
                Id = ack.Id;
                Acknowledgement = ack;
                pending = null;
                requiresRead = true;
                Capture();
                Status = "PurchaseSaved";
                Notify();
                ServerChanged?.Invoke(action.Action.Stock());
                await ReadAsync(keepDraft: false, "PurchaseSaved");
            }
            catch (PurchaseOutcomeUnknownException outcome)
            {
                if (!Live) return;
                Error = outcome.Rejection;
                if (!isRetry && outcome.Rejection is { StockOperationRejected: true } rejection)
                    initialStockRejection = rejection;
                Status = Id == null ? "PurchaseUnknownCreate" : "PurchaseUnknown";
                if (action.Action.Stock()) ServerChanged?.Invoke(true);
            }
            catch (BackendException error)
            {
                if (!isRetry && ReferenceEquals(pending, action)) pending = null;
                revisionConflict |= error.Failure == BackendFailure.Conflict;
                throw;
            }
            catch (OperationCanceledException) when (Live)
            {
                if (!isRetry && ReferenceEquals(pending, action)) pending = null;
            }
        });
    }

    private Task RetryAsync() => CanRetry && Context is { } context && pending is { } action ?
        SendAsync(context, action, isRetry: true) : Task.CompletedTask;

    private Task InspectAsync()
    {
        if (!CanInspect || Context is not { } context || pending is not { } action) return Task.CompletedTask;
        retry = false;
        return RunAsync(async () =>
        {
            var outcome = await api.InspectAsync(context, action, lifetime);
            RequireCurrent(context);
            if (outcome == "Unknown" && initialStockRejection == null)
            {
                retry = true;
                Status = "WarehouseInspectUnknown";
                return;
            }
            pending = null;
            if (outcome == "Unknown")
            {
                Status = "PurchaseRejected";
                Error = initialStockRejection;
                initialStockRejection = null;
                return;
            }
            requiresRead = true;
            var message = outcome == "Committed" ? "WarehouseInspectCommitted" : "WarehouseInspectConflicted";
            Status = message;
            ServerChanged?.Invoke(true);
            await ReadAsync(keepDraft: false, message);
        });
    }

    internal Task RefreshAsync(bool discard, bool preserveGridInput = false)
    {
        if (!CanRefresh || Context is not { } context) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            if (pending is { } ordinary && Id != null)
            {
                var current = await api.RetrieveAsync(context, Kind, Id, lifetime);
                RequireCurrent(context);
                comparison = Identity(current.Header.Revision) > Identity(ordinary.Request.Revision) ? (current, context) : null;
                Status = Comparison == null ? "PurchaseStillUnknown" : "PurchaseCompare";
                return;
            }
            if (Id != null) await ReadAsync(!discard && (IsDirty || preserveGridInput), "");
            else await ReadSourceAsync(context);
        });
    }

    internal Task AcceptComparisonAsync(WarehouseDetail expected)
    {
        if (Busy || !CanSee || Context is not { } context || !ReferenceEquals(expected, Comparison) || pending == null)
            return Task.CompletedTask;
        pending = null;
        requiresRead = revisionConflict = false;
        comparison = null;
        Detail = expected;
        loadedContext = context;
        Apply(expected);
        ServerChanged?.Invoke(false);
        if (Kind != WarehouseKind.CommercialReturn || expected.Header.State != 1 || !Allows(context, "Update"))
        {
            Show("WarehouseCurrentLoaded");
            return Task.CompletedTask;
        }
        return RunAsync(async () =>
        {
            await ReadSourceAsync(context);
            Status = "WarehouseCurrentLoaded";
        });
    }

    private async Task ReadAsync(bool keepDraft, string message)
    {
        if (Context is not { } context || !Allows(context, "Retrieve")) throw new BackendException(BackendFailure.Denied);
        var current = await api.RetrieveAsync(context, Kind, Id!, lifetime);
        RequireCurrent(context);
        if (Acknowledgement is { } ack && Identity(current.Header.Revision) < Identity(ack.Revision))
            throw new BackendException(BackendFailure.Protocol);
        if (keepDraft && current.Header.Revision != Detail?.Header.Revision)
        {
            revisionConflict = true;
            Status = "PurchaseDirtyRevisionChanged";
            return;
        }
        Detail = current;
        requiresRead = revisionConflict = false;
        loadedContext = context;
        if (!keepDraft) Apply(current);
        Status = message;
        if (Kind == WarehouseKind.CommercialReturn && current.Header.State == 1 && Allows(context, "Update"))
            await ReadSourceAsync(context);
    }

    private async Task ReadSourceAsync(SessionContext context)
    {
        if (Source is not { } source) return;
        sourceContext = null;
        int generation = sourceGeneration;
        var rows = await api.SourceLinesAsync(context, Return, source, Id, lifetime);
        RequireCurrent(context);
        if (generation != sourceGeneration) return;
        sourceLines = rows;
        sourceContext = context;
    }

    private void Apply(WarehouseDetail current)
    {
        var header = current.Header;
        Date = header.DocumentDate!.Value.ToString("dd/MM/yyyy", Culture);
        Warehouse = Kind == WarehouseKind.WarehouseTransfer ? header.SourceWarehouseId : header.ScrapWarehouseId ?? header.WarehouseId;
        Destination = header.DestinationWarehouseId;
        Adjustment = header.AdjustmentType ?? AdjustmentKind.Positive;
        Return = header.ReturnType ?? ReturnKind.PurchaseReturn;
        Reason = header.Reason ?? "";
        Source = header.SourceId == null ? null : new WarehouseSource
        {
            Id = header.SourceId, Number = header.SourceNumber ?? header.SourceId,
            WarehouseId = header.WarehouseId, WarehouseName = header.WarehouseName
        };
        sourceContext = null;
        Lines.Clear();
        foreach (var line in current.Lines)
            Lines.Add(new WarehouseDraftLine
            {
                Facts = line, ProductId = line.ProductId, Product = line.ProductName, SourceId = line.SourceLineId,
                UnitId = line.UnitMeasureId, Unit = line.UnitName, Warehouse = line.WarehouseId,
                Quantity = DisplayDecimal(line.CountedQuantity ?? line.Quantity, Culture), Cost = DisplayDecimal(line.BaseUnitCost, Culture)
            });
        Capture();
    }

    private async Task RunAsync(Func<Task> work)
    {
        Busy = true;
        Error = null;
        Status = "";
        Notify();
        try { await work(); }
        catch (BackendException error) when (Live) { Error = error; }
        catch (BackendException) when (!Live) { }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || !Live) { }
        finally
        {
            Busy = false;
            if (Live) Notify();
        }
    }

    private void Capture()
    {
        savedHeader = Header;
        savedLines = Lines.Select(line => line.Input).ToArray();
    }

    internal void Show(string key)
    {
        Status = key;
        Error = null;
        Notify();
    }

    private bool Allows(SessionContext? context, string action) => WarehouseDocuments.Allows(context, Kind, action);

    private void RequireCurrent(SessionContext context)
    {
        if (!ReferenceEquals(Context, context)) throw new BackendException(BackendFailure.ObsoleteContext);
    }
}
