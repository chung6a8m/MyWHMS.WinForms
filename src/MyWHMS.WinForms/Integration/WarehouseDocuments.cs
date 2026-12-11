using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static MyWHMS.WinForms.Integration.PurchasingFormat;

namespace MyWHMS.WinForms.Integration;

internal interface IWarehouseDocuments
{
    Task<WarehouseList<WarehouseHeader>> ListAsync(SessionContext context, WarehouseKind kind, string? text,
        int skip, int take, CancellationToken token);
    Task<WarehouseDetail> RetrieveAsync(SessionContext context, WarehouseKind kind, string id, CancellationToken token);
    Task<WarehouseList<WarehouseSource>> SourcesAsync(SessionContext context, ReturnKind kind, string? text,
        int skip, int take, CancellationToken token);
    Task<WarehouseSourceLine[]> SourceLinesAsync(SessionContext context, ReturnKind kind, WarehouseSource source,
        string? returnId, CancellationToken token);
    Task<PurchaseAcknowledgement> SendAsync(SessionContext context, WarehouseCommand command, CancellationToken token);
    Task<string> InspectAsync(SessionContext context, WarehouseCommand command, CancellationToken token);
}

internal sealed class WarehouseDocuments(NativeSession session) : IWarehouseDocuments
{
    private static string Path(WarehouseKind kind) => kind switch
    {
        WarehouseKind.WarehouseTransfer => "Services/Transfers/WarehouseTransfer/",
        WarehouseKind.StockCount => "Services/StockCounts/StockCount/",
        WarehouseKind.StockAdjustment => "Services/Adjustments/StockAdjustment/",
        WarehouseKind.CommercialReturn => "Services/Returns/CommercialReturn/",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static bool Allows(SessionContext? context, WarehouseKind kind, string action)
    {
        var permission = action.StartsWith("Inspect", StringComparison.Ordinal) ? action.Substring(7) : action;
        permission = permission switch
        {
            "List" or "Retrieve" or "SourceList" or "SourceLines" => "View",
            "Dispatch" or "Receive" => "Post",
            "ReverseReceipt" or "ReverseDispatch" => "Reverse",
            _ => permission
        };
        return context != null && context.HasPermission("Warehouse:" + permission) && !context.IsDenied(Path(kind) + action);
    }

    internal static bool InScope(SessionContext? context, IEnumerable<int> warehouses) =>
        context != null && warehouses.Any() && warehouses.All(id => PurchasingDocuments.InScope(context, id));

    internal static bool CanUseDraftLookups(SessionContext? context, WarehouseKind kind) =>
        kind == WarehouseKind.CommercialReturn ? Allows(context, kind, "SourceLines") :
            MasterDefinitions.Product.CanList(context) && MasterDefinitions.UnitMeasure.CanList(context);

    public Task<WarehouseList<WarehouseHeader>> ListAsync(SessionContext context, WarehouseKind kind, string? text,
        int skip, int take, CancellationToken token)
    {
        Demand(Allows(context, kind, "List"));
        CheckPage(skip, take);
        string[] columns = kind switch
        {
            WarehouseKind.WarehouseTransfer => ["SourceWarehouseId", "SourceWarehouseName", "DestinationWarehouseId", "DestinationWarehouseName"],
            WarehouseKind.StockAdjustment => ["Kind", "ScrapWarehouseId", "ScrapWarehouseName"],
            WarehouseKind.StockCount => ["WarehouseId", "WarehouseName"],
            _ => ["Kind", "SourceId", "SourceNumber", "WarehouseId", "WarehouseName"]
        };
        var request = new
        {
            ContainsText = text, Skip = skip, Take = take, ExcludeTotalCount = false, ColumnSelection = 4,
            Sort = new[] { "DocumentDate DESC", "Id DESC" },
            IncludeColumns = new[] { "Id", "Revision", "Number", "DocumentDate", "State" }.Concat(columns).ToArray()
        };
        return session.ReadAsync(context, (transport, account) => transport.JsonAsync<WarehouseList<WarehouseHeader>>(
            Path(kind) + "List", account, request, list => ValidPage(list, take, row => ValidHeader(context, kind, row), row => row.Id),
            token));
    }

    public async Task<WarehouseDetail> RetrieveAsync(SessionContext context, WarehouseKind kind, string id, CancellationToken token)
    {
        Demand(Allows(context, kind, "Retrieve"));
        if (Identity(id) == 0) throw new ArgumentException("Expected a saved document ID.", nameof(id));
        var request = new DocumentRequest(id, null);
        bool Valid(WarehouseHeader? header, WarehouseLine[]? lines) =>
            ValidHeader(context, kind, header) && header!.Id == id &&
            (kind != WarehouseKind.StockCount || header.HasVariance.HasValue) &&
            lines is { Length: > 0 } && lines.All(line => ValidLine(context, kind, line)) &&
            lines.Select(LineIdentity).Distinct().Count() == lines.Length;
        if (kind == WarehouseKind.CommercialReturn)
        {
            var detail = await session.ReadAsync(context, (transport, account) => transport.JsonAsync<WarehouseReturnDetail>(
                Path(kind) + "Retrieve", account, request, result => Valid(result, result.Lines), token),
                warehouseReadScopeMayHideRecord: true).ConfigureAwait(false);
            return new(detail, detail.Lines!);
        }
        var wrapped = await session.ReadAsync(context, (transport, account) => transport.JsonAsync<WarehouseDetailEnvelope>(
            Path(kind) + "Retrieve", account, request, result => Valid(result.Entity, result.Lines) &&
                (kind != WarehouseKind.WarehouseTransfer || ValidHistory(result)), token),
            warehouseReadScopeMayHideRecord: true).ConfigureAwait(false);
        return new(wrapped.Entity!, wrapped.Lines!, kind == WarehouseKind.WarehouseTransfer ? wrapped.ReceiptHistory : null);
    }

    private static bool ValidHistory(WarehouseDetailEnvelope result) => result.ReceiptHistory is not { } history ||
        history.All(row => row != null && Identity(row.Revision) > 1 && Identity(row.Revision) <= Identity(result.Entity!.Revision) &&
            row.DocumentDate is { Length: 10 } && WarehouseWorkflow.Date(row.DocumentDate) == row.DocumentDate && row.Reversed.HasValue) &&
        history.Select(row => row.Revision).Distinct().Count() == history.Length;

    public Task<WarehouseList<WarehouseSource>> SourcesAsync(SessionContext context, ReturnKind kind, string? text,
        int skip, int take, CancellationToken token)
    {
        const WarehouseKind family = WarehouseKind.CommercialReturn;
        Demand(Allows(context, family, "SourceList") && Allows(context, family, "Create"));
        CheckPage(skip, take);
        return session.ReadAsync(context, (transport, account) => transport.JsonAsync<WarehouseList<WarehouseSource>>(
            Path(family) + "SourceList", account, new { Kind = kind.ToString(), ContainsText = text, Skip = skip, Take = take },
            list => ValidPage(list, take, row => row != null && Identity(row.Id) > 0 && !string.IsNullOrWhiteSpace(row.Number) &&
                PurchasingDocuments.InScope(context, row.WarehouseId), row => row.Id), token));
    }

    public async Task<WarehouseSourceLine[]> SourceLinesAsync(SessionContext context, ReturnKind kind, WarehouseSource source,
        string? returnId, CancellationToken token)
    {
        const WarehouseKind family = WarehouseKind.CommercialReturn;
        Demand(Allows(context, family, "SourceLines") && Allows(context, family, returnId == null ? "Create" : "Update") &&
            PurchasingDocuments.InScope(context, source.WarehouseId));
        var list = await session.ReadAsync(context, (transport, account) => transport.JsonAsync<WarehouseList<WarehouseSourceLine>>(
            Path(family) + "SourceLines", account, new { Kind = kind.ToString(), SourceId = source.Id, ReturnId = returnId },
            result => ValidPage(result, int.MaxValue, line => line != null && Identity(line.Id) > 0 &&
                line.UnitMeasureId > 0 && line.BaseUnitMeasureId > 0 && Positive(line.Factor) &&
                Exact(line.RemainingBaseQuantity) && !string.IsNullOrWhiteSpace(line.ProductName) &&
                !string.IsNullOrWhiteSpace(line.UnitName) && !string.IsNullOrWhiteSpace(line.BaseUnitName), line => line.Id) &&
                result.Entities!.Length == result.TotalCount, token), warehouseReadScopeMayHideRecord: true).ConfigureAwait(false);
        return list.Entities!;
    }

    public async Task<PurchaseAcknowledgement> SendAsync(SessionContext context, WarehouseCommand command, CancellationToken token)
    {
        Demand(CommandInScope(context, command) && Allows(context, command.Kind, command.Action.ToString()));
        var expectedState = WarehouseWorkflow.ResultState(command.Kind, command.Action);
        long revision = Identity(command.Request.Revision);
        if (expectedState == 0 || revision == long.MaxValue || (command.Action == WarehouseAction.Create
            ? command.Request.Id != null || command.Request.Revision != null
            : Identity(command.Request.Id) == 0 || revision == 0) ||
            !ValidRequest(command))
            throw new BackendException(BackendFailure.Validation);
        var stock = command.Request as WarehouseOperation;
        bool sent = false;
        try
        {
            return await session.WriteAsync(context, (transport, account) => transport.JsonAsync<PurchaseAcknowledgement>(
                Path(command.Kind) + command.Action, account, command.Request,
                ack => Identity(ack.Id) > 0 && (command.Request.Id == null || ack.Id == command.Request.Id) &&
                    Identity(ack.Revision) == revision + 1 && ack.State == expectedState &&
                    (stock == null || ack.OperationId == stock.OperationId && ack.Replayed.HasValue), token,
                onDispatch: () => sent = true), warehouseReadScopeMayHideRecord: command.Kind == WarehouseKind.CommercialReturn)
                .ConfigureAwait(false);
        }
        catch (BackendException error) when (sent && (error.StockOperationRejected || !DefiniteRejection(error, command)))
        {
            throw new PurchaseOutcomeUnknownException(error);
        }
        catch (OperationCanceledException) when (sent)
        {
            throw new PurchaseOutcomeUnknownException();
        }
    }

    public async Task<string> InspectAsync(SessionContext context, WarehouseCommand command, CancellationToken token)
    {
        if (!command.Action.Stock() || !ValidRequest(command))
            throw new ArgumentException("Inspection requires the original operation.", nameof(command));
        var action = "Inspect" + command.Action;
        Demand(CommandInScope(context, command) && Allows(context, command.Kind, action));
        var response = await session.ReadAsync(context, (transport, account) => transport.JsonAsync<Inspection>(
            Path(command.Kind) + action, account, command.Request, reply => reply.Outcome is "Committed" or "Conflicted" or "Unknown",
            token), warehouseReadScopeMayHideRecord: command.Kind == WarehouseKind.CommercialReturn).ConfigureAwait(false);
        return response.Outcome;
    }

    internal static bool ValidHeader(SessionContext context, WarehouseKind kind, WarehouseHeader? row) =>
        row != null && Identity(row.Id) > 0 && Identity(row.Revision) > 0 && row.DocumentDate.HasValue &&
        !string.IsNullOrWhiteSpace(row.Number) && row.State >= 1 &&
        row.State <= (kind == WarehouseKind.WarehouseTransfer ? 6 : 5) && (kind switch
        {
            WarehouseKind.WarehouseTransfer => row.SourceWarehouseId != row.DestinationWarehouseId &&
                InScope(context, [row.SourceWarehouseId, row.DestinationWarehouseId]),
            WarehouseKind.StockAdjustment => row.AdjustmentType is { } type &&
                (type == AdjustmentKind.Scrap ? PurchasingDocuments.InScope(context, row.ScrapWarehouseId ?? 0) : row.ScrapWarehouseId == null),
            WarehouseKind.CommercialReturn => row.ReturnType.HasValue && Identity(row.SourceId) > 0 &&
                PurchasingDocuments.InScope(context, row.WarehouseId),
            _ => PurchasingDocuments.InScope(context, row.WarehouseId)
        });

    private static bool ValidLine(SessionContext context, WarehouseKind kind, WarehouseLine? line) =>
        line != null && Identity(LineIdentity(line)) > 0 && line.UnitMeasureId > 0 &&
        !string.IsNullOrWhiteSpace(line.ProductName) && !string.IsNullOrWhiteSpace(line.UnitName) &&
        (kind == WarehouseKind.StockCount ? Exact(line.CountedQuantity) : Exact(line.Quantity) && Positive(line.Quantity)) &&
        (kind == WarehouseKind.CommercialReturn ? Identity(line.SourceLineId) > 0 :
            line.ProductId > 0 && Identity(line.LineId) > 0) &&
        (kind != WarehouseKind.StockAdjustment || PurchasingDocuments.InScope(context, line.WarehouseId));

    private static string? LineIdentity(WarehouseLine line) => line.LineId ?? line.SourceLineId;

    private static bool CommandInScope(SessionContext context, WarehouseCommand command) =>
        (command.Kind != WarehouseKind.WarehouseTransfer || command.Warehouses.Count >= 2) &&
        InScope(context, command.Warehouses);

    private static bool ValidRequest(WarehouseCommand command)
    {
        if (command.Action.Stock())
        {
            if (command.Request is not WarehouseOperation stock || stock.OperationId == Guid.Empty) return false;
            return (command.Action.Reversal() ? !string.IsNullOrWhiteSpace(stock.Reason) && stock.Reason!.Length <= 250 &&
                !stock.Reason.Any(char.IsControl) : stock.Reason == null) &&
                (stock.ReceiptDate == null || command.Action == WarehouseAction.Receive &&
                    WarehouseWorkflow.Date(stock.ReceiptDate) == stock.ReceiptDate);
        }
        if (command.Action is not (WarehouseAction.Create or WarehouseAction.Update))
            return command.Request.GetType() == typeof(DocumentRequest);
        return command.Kind switch
        {
            WarehouseKind.WarehouseTransfer => command.Request is TransferSave transfer &&
                command.Warehouses.Contains(transfer.SourceWarehouseId) && command.Warehouses.Contains(transfer.DestinationWarehouseId) &&
                transfer.SourceWarehouseId != transfer.DestinationWarehouseId,
            WarehouseKind.StockCount => command.Request is CountSave count && command.Warehouses.Contains(count.WarehouseId),
            WarehouseKind.StockAdjustment => command.Request is AdjustmentSave adjustment &&
                (adjustment.ScrapWarehouseId is int scrap ? command.Warehouses.Contains(scrap) :
                    adjustment.Lines.All(line => command.Warehouses.Contains(line.WarehouseId))),
            _ => command.Request is ReturnSave
        };
    }

    private static bool Exact(string? value) => value != null &&
        InputDecimal(value, System.Globalization.CultureInfo.InvariantCulture, allowZero: true) == value;

    private static bool ValidPage<T>(WarehouseList<T> list, int take, Func<T, bool> valid, Func<T, string> id) =>
        list.Entities is { } rows && rows.Length <= take && list.TotalCount >= rows.Length &&
        rows.All(valid) && rows.Select(id).Distinct().Count() == rows.Length;

    private static bool DefiniteRejection(BackendException error, WarehouseCommand command) => error.Failure is
        BackendFailure.Denied or BackendFailure.Expired or BackendFailure.Inactive or BackendFailure.AccountChanged or
        BackendFailure.Antiforgery || !command.Action.Stock() &&
        (error.Failure is BackendFailure.Validation or BackendFailure.Conflict ||
            command.Kind == WarehouseKind.CommercialReturn && error.Failure == BackendFailure.Unavailable &&
            error.Code == "DocumentUnavailable");

    private static void Demand(bool permitted)
    {
        if (!permitted) throw new BackendException(BackendFailure.Denied);
    }

    private static void CheckPage(int skip, int take)
    {
        if (skip < 0 || take is < 1 or > 100 || skip > int.MaxValue - take)
            throw new ArgumentOutOfRangeException(nameof(take));
    }

    private sealed class Inspection
    {
        public string Outcome { get; set; } = "";
    }
}
