using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static MyWHMS.WinForms.Integration.PurchasingFormat;

namespace MyWHMS.WinForms.Integration;

internal interface IPurchasingDocuments
{
    Task<PurchaseList> ListAsync(SessionContext context, PurchaseKind kind, string? search, int skip, int take,
        bool confirmedOrders, CancellationToken token);
    Task<PurchaseDetail> RetrieveAsync(SessionContext context, PurchaseKind kind, string id, CancellationToken token);
    Task<PurchaseAcknowledgement> SendAsync(SessionContext context, PurchasingCommand command, CancellationToken token);
    Task<string> InspectAsync(SessionContext context, PurchasingCommand command, CancellationToken token);
}

internal sealed class PurchasingDocuments(NativeSession session) : IPurchasingDocuments
{
    private static string Path(PurchaseKind kind) =>
        "Services/Purchasing/" + (kind == PurchaseKind.Order ? "PurchaseOrder/" : "PurchaseReceipt/");

    internal static bool InScope(SessionContext? context, int warehouse) =>
        context != null && context.Warehouses.Any(item => item.Id == warehouse);

    internal static bool Allows(SessionContext? context, PurchaseKind kind, string action) =>
        context != null && context.HasPermission("Warehouse:" + (action switch
        {
            "List" or "Retrieve" => "View",
            "InspectPost" => "Post",
            "InspectReverse" => "Reverse",
            _ => action
        })) && !context.IsDenied(Path(kind) + action);

    public Task<PurchaseList> ListAsync(SessionContext context, PurchaseKind kind, string? search, int skip, int take,
        bool confirmedOrders, CancellationToken token)
    {
        Demand(Allows(context, kind, "List"));
        if (skip < 0 || take is < 1 or > 100 || skip > int.MaxValue - take ||
            (confirmedOrders && kind != PurchaseKind.Order))
            throw new ArgumentOutOfRangeException(nameof(take));
        var request = new
        {
            ContainsText = search, Skip = skip, Take = take, ExcludeTotalCount = false,
            Sort = new[] { kind == PurchaseKind.Order ? "OrderDate DESC" : "DocumentDate DESC", "Id DESC" },
            ColumnSelection = 4,
            IncludeColumns = kind == PurchaseKind.Order
                ? new[] { "Id", "Revision", "Number", "WarehouseId", "WarehouseName", "VendorId", "VendorName", "OrderDate", "State" }
                : new[] { "Id", "Revision", "Number", "WarehouseId", "WarehouseName", "PurchaseOrderId", "PurchaseOrderNumber", "DocumentDate", "State" },
            EqualityFilter = confirmedOrders ? new { State = (int)PurchaseOrderState.Confirmed } : null
        };
        return session.ReadAsync(context, (client, account) => client.JsonAsync<PurchaseList>(
            Path(kind) + "List", account, request, result => result.Entities is { } rows && rows.Length <= take &&
                result.TotalCount >= rows.Length && rows.Select(row => row?.Id).Distinct().Count() == rows.Length &&
                rows.All(row => ValidRow(row, context, kind) && (!confirmedOrders || row.State == 2)), token));
    }

    public Task<PurchaseDetail> RetrieveAsync(SessionContext context, PurchaseKind kind, string id, CancellationToken token)
    {
        Demand(Allows(context, kind, "Retrieve"));
        if (Identity(id) == 0) throw new ArgumentException("A saved document identity is required.", nameof(id));
        return session.ReadAsync(context, (client, account) => client.JsonAsync<PurchaseDetail>(
            Path(kind) + "Retrieve", account, new DocumentRequest(id, null),
            result => result.Entity is { } row && ValidRow(row, context, kind) && row.Id == id &&
                ValidDetail(result, kind), token), warehouseReadScopeMayHideRecord: true);
    }

    public async Task<PurchaseAcknowledgement> SendAsync(SessionContext context, PurchasingCommand command, CancellationToken token)
    {
        Demand(InScope(context, command.WarehouseId) && Allows(context, command.Kind, command.Action.ToString()));
        var request = command.Request;
        var creating = command.Action == PurchaseAction.Create;
        if (creating ? request.Id != null || request.Revision != null :
            Identity(request.Id) == 0 || Identity(request.Revision) is 0 or long.MaxValue)
            throw new BackendException(BackendFailure.Validation);

        bool sent = false;
        try
        {
            return await session.WriteAsync(context, (client, account) => client.JsonAsync<PurchaseAcknowledgement>(
                Path(command.Kind) + command.Action, account, request, ack => ValidAcknowledgement(command, ack), token,
                onDispatch: () => sent = true)).ConfigureAwait(false);
        }
        catch (BackendException error) when (sent && (command.IsStock
            ? error.StockOperationRejected || !DefinitePreActionRejection(error)
            : !DefiniteRejection(error)))
        {
            // Stock error envelopes can describe a retry while the original operation is already committed.
            throw new PurchaseOutcomeUnknownException(error.StockOperationRejected ? error : null);
        }
        catch (OperationCanceledException) when (sent)
        {
            throw new PurchaseOutcomeUnknownException();
        }
    }

    public async Task<string> InspectAsync(SessionContext context, PurchasingCommand command, CancellationToken token)
    {
        if (command.Kind != PurchaseKind.Receipt || !command.IsStock || command.Request is not StockRequest)
            throw new ArgumentException("Inspection requires an original receipt stock operation.", nameof(command));
        var action = "Inspect" + command.Action;
        Demand(InScope(context, command.WarehouseId) && Allows(context, command.Kind, action));
        var result = await session.ReadAsync(context, (client, account) => client.JsonAsync<Inspection>(
            Path(command.Kind) + action, account, command.Request,
            reply => reply.Outcome is "Committed" or "Conflicted" or "Unknown", token)).ConfigureAwait(false);
        return result.Outcome;
    }

    private static bool ValidRow(PurchaseDocument? row, SessionContext context, PurchaseKind kind) =>
        row != null && Identity(row.Id) > 0 && Identity(row.Revision) > 0 && !string.IsNullOrWhiteSpace(row.Number) &&
        InScope(context, row.WarehouseId) && row.State >= 1 &&
        (kind == PurchaseKind.Order ? row.State <= 4 && row.OrderDate.HasValue && row.VendorId > 0 :
            row.State <= 5 && row.DocumentDate.HasValue && Identity(row.PurchaseOrderId) > 0);

    private static bool ValidDetail(PurchaseDetail detail, PurchaseKind kind) =>
        (kind == PurchaseKind.Order ? detail.HasOpenReceipts.HasValue : detail.OrderOpen.HasValue) &&
        detail.Lines is { Length: > 0 } lines && lines.All(line => line != null && Identity(line.LineId) > 0 &&
            Positive(line.Quantity) && line.UnitMeasureId > 0 && !string.IsNullOrWhiteSpace(line.ProductName) &&
            !string.IsNullOrWhiteSpace(line.UnitName) && (kind == PurchaseKind.Order
                ? line.ProductId > 0 && line.UnitPrice is { } price && InputDecimal(price, CultureInfo.InvariantCulture, true) != null
                : Identity(line.PurchaseOrderLineId) > 0)) &&
        lines.Select(line => line.LineId).Distinct().Count() == lines.Length &&
        (kind != PurchaseKind.Receipt || lines.Select(line => line.PurchaseOrderLineId).Distinct().Count() == lines.Length);

    private static bool ValidAcknowledgement(PurchasingCommand command, PurchaseAcknowledgement ack)
    {
        int state = command.Action switch
        {
            PurchaseAction.Confirm => 2, PurchaseAction.Cancel => 4, PurchaseAction.Close or PurchaseAction.Post => 3,
            PurchaseAction.Reverse => 5, _ => 1
        };
        if (Identity(ack.Id) == 0 || (command.Request.Id != null && command.Request.Id != ack.Id) ||
            Identity(ack.Revision) != Identity(command.Request.Revision) + 1 || ack.State != state)
            return false;
        if (command.Request is not StockRequest stock) return true;
        return stock.OperationId != Guid.Empty && stock.OperationId == ack.OperationId && ack.Replayed.HasValue &&
            command.ReceiptLineIds is { } expected &&
            ack.Amounts is { Length: > 0 } amounts &&
            amounts.All(amount => amount != null && Identity(amount.LineId) > 0 &&
                ValidAmount(amount.Amount, command.Action == PurchaseAction.Reverse)) &&
            amounts.Length == expected.Count &&
            amounts.Select(amount => amount.LineId).Distinct().Count() == amounts.Length &&
            amounts.All(amount => expected.Contains(amount.LineId));
    }

    private static bool ValidAmount(string? amount, bool reversal)
    {
        if (string.IsNullOrEmpty(amount)) return false;
        var firstDigit = amount![0] == '-' ? 1 : 0;
        var point = amount.IndexOf('.');
        return point > firstDigit && amount.Length - point == 7 &&
            amount.Skip(firstDigit).Where((_, index) => index != point - firstDigit).All(digit => digit is >= '0' and <= '9') &&
            decimal.TryParse(amount, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value) && (reversal ? value <= 0 : value >= 0);
    }

    private static bool DefiniteRejection(BackendException error) =>
        error.Failure is BackendFailure.Validation or BackendFailure.Conflict || DefinitePreActionRejection(error);

    private static bool DefinitePreActionRejection(BackendException error) =>
        error.Failure is BackendFailure.Denied or BackendFailure.Expired or BackendFailure.Inactive or
            BackendFailure.AccountChanged or BackendFailure.Antiforgery;

    private static void Demand(bool permitted)
    {
        if (!permitted) throw new BackendException(BackendFailure.Denied);
    }

    private sealed class Inspection
    {
        public string Outcome { get; set; } = "";
    }
}
