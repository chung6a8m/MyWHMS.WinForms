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
    private static string Path(PurchaseKind kind) => kind switch
    {
        PurchaseKind.Order => "Services/Purchasing/PurchaseOrder/",
        PurchaseKind.Receipt => "Services/Purchasing/PurchaseReceipt/",
        PurchaseKind.SalesOrder => "Services/Sales/SalesOrder/",
        PurchaseKind.Delivery => "Services/Sales/SalesDelivery/",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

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
            (confirmedOrders && !kind.IsOrder()))
            throw new ArgumentOutOfRangeException(nameof(take));
        string[] columns = kind switch
        {
            PurchaseKind.Order => ["VendorId", "VendorName", "OrderDate"],
            PurchaseKind.Receipt => ["PurchaseOrderId", "PurchaseOrderNumber", "DocumentDate"],
            PurchaseKind.SalesOrder => ["CustomerId", "CustomerName", "OrderDate"],
            _ => ["SalesOrderId", "SalesOrderNumber", "DocumentDate"]
        };
        var request = new
        {
            ContainsText = search, Skip = skip, Take = take, ExcludeTotalCount = false,
            Sort = new[] { kind.IsOrder() ? "OrderDate DESC" : "DocumentDate DESC", "Id DESC" },
            ColumnSelection = 4,
            IncludeColumns = new[] { "Id", "Revision", "Number", "WarehouseId", "WarehouseName", "State" }.Concat(columns).ToArray(),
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
                ValidDetail(result, kind, row), token), warehouseReadScopeMayHideRecord: true);
    }

    public async Task<PurchaseAcknowledgement> SendAsync(SessionContext context, PurchasingCommand command, CancellationToken token)
    {
        Demand(InScope(context, command.WarehouseId) && Allows(context, command.Kind, command.Action.ToString()));
        var request = command.Request;
        var creating = command.Action == PurchaseAction.Create;
        if (!ValidRequest(command) || (creating ? request.Id != null || request.Revision != null :
            Identity(request.Id) == 0 || Identity(request.Revision) is 0 or long.MaxValue))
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
        if (!command.IsStock || !ValidRequest(command))
            throw new ArgumentException("Inspection requires the original stock operation.", nameof(command));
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
        (kind.IsOrder() ? row.State <= 4 && row.OrderDate.HasValue && row.PartyId(kind) > 0 :
            row.State <= 5 && row.DocumentDate.HasValue && Identity(row.SourceOrderId(kind)) > 0);

    private static bool ValidDetail(PurchaseDetail detail, PurchaseKind kind, PurchaseDocument row) =>
        (kind.IsOrder() ? (kind.IsSales() ? detail.HasOpenDeliveries.HasValue : detail.HasOpenReceipts.HasValue) :
            detail.OrderOpen.HasValue) &&
        detail.Lines is { Length: > 0 } lines && lines.All(line => line != null && Identity(line.LineId) > 0 &&
            Positive(line.Quantity) && line.UnitMeasureId > 0 && !string.IsNullOrWhiteSpace(line.ProductName) &&
            !string.IsNullOrWhiteSpace(line.UnitName) && (kind.IsOrder()
                ? line.ProductId > 0 && line.UnitPrice is { } price && InputDecimal(price, CultureInfo.InvariantCulture, true) != null
                : Identity(line.SourceLineId(kind)) > 0) && ValidSalesFacts(kind, row, line)) &&
        lines.Select(line => line.LineId).Distinct().Count() == lines.Length &&
        (kind.IsOrder() || lines.Select(line => line.SourceLineId(kind)).Distinct().Count() == lines.Length);

    private static bool ValidSalesFacts(PurchaseKind kind, PurchaseDocument row, PurchaseLine line)
    {
        if (kind == PurchaseKind.SalesOrder && ((PurchaseOrderState)row.State is PurchaseOrderState.Confirmed or PurchaseOrderState.Closed ||
            (PurchaseOrderState)row.State == PurchaseOrderState.Cancelled && row.ConfirmedCurrency != null))
            return ValidSalesAmount(line.DeliveredQuantity, 19) && ValidSalesAmount(line.ReservedQuantity, 19) &&
                ValidSalesAmount(line.ReleasedQuantity, 19) && ValidSalesAmount(line.UnfulfilledQuantity, 19);
        if (kind == PurchaseKind.Delivery && (PurchaseReceiptState)row.State is PurchaseReceiptState.Posted or PurchaseReceiptState.Reversed)
            return ValidSalesAmount(line.StockValue, 28, issueValue: true) && ValidSalesAmount(line.UnitCost, 19);
        return true;
    }

    private static bool ValidSalesAmount(string? amount, int precision, bool issueValue = false) =>
        ValidAmount(amount, reversal: issueValue) && (issueValue || amount![0] != '-') &&
        amount!.Length <= precision + (amount[0] == '-' ? 2 : 1);

    private static bool ValidRequest(PurchasingCommand command) => command.Action switch
    {
        PurchaseAction.Create or PurchaseAction.Update => command.Kind switch
        {
            PurchaseKind.Order => command.Request is OrderSave,
            PurchaseKind.Receipt => command.Request is ReceiptSave,
            PurchaseKind.SalesOrder => command.Request is SalesOrderSave,
            PurchaseKind.Delivery => command.Request is SalesDeliverySave,
            _ => false
        },
        PurchaseAction.Post or PurchaseAction.Reverse =>
            !command.Kind.IsOrder() && command.Request is StockRequest { OperationId: var operation } && operation != Guid.Empty,
        PurchaseAction.Close => command.Kind.IsOrder() && command.Request.GetType() == typeof(DocumentRequest),
        _ => command.Request.GetType() == typeof(DocumentRequest)
    };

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
        if (stock.OperationId != ack.OperationId || !ack.Replayed.HasValue) return false;
        if (command.Kind == PurchaseKind.Delivery) return true;
        return command.ReceiptLineIds is { } expected &&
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
