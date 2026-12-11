using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace MyWHMS.WinForms.Integration;

internal enum PurchaseKind { Order, Receipt, SalesOrder, Delivery }
internal enum PurchaseAction { Create, Update, Confirm, Cancel, Close, Post, Reverse }
internal enum PurchaseOrderState { Draft = 1, Confirmed, Closed, Cancelled }
internal enum PurchaseReceiptState { Draft = 1, Confirmed, Posted, Cancelled, Reversed }

internal static class DocumentKinds
{
    internal static bool IsOrder(this PurchaseKind kind) => kind is PurchaseKind.Order or PurchaseKind.SalesOrder;
    internal static bool IsSales(this PurchaseKind kind) => kind is PurchaseKind.SalesOrder or PurchaseKind.Delivery;
    internal static PurchaseKind ParentOrder(this PurchaseKind kind) =>
        kind.IsSales() ? PurchaseKind.SalesOrder : PurchaseKind.Order;
}

internal static class PurchasingFormat
{
    internal static long Identity(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed > 0 ? parsed : 0;

    internal static string? InputDecimal(string text, CultureInfo culture, bool allowZero)
    {
        var parts = text.Trim().Split([culture.NumberFormat.NumberDecimalSeparator], StringSplitOptions.None);
        if (parts.Length > 2 || parts[0].Length is < 1 or > 13 ||
            (parts.Length == 2 && parts[1].Length is < 1 or > 6) ||
            parts.Any(part => part.Any(digit => digit is < '0' or > '9')))
            return null;
        var wire = string.Join(".", parts);
        return allowZero || Positive(wire) ? wire : null;
    }

    internal static bool Positive(string? wire) =>
        decimal.TryParse(wire, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) && value > 0;

    internal static string DisplayDecimal(string? wire, CultureInfo culture) =>
        wire?.Replace(".", culture.NumberFormat.NumberDecimalSeparator) ?? "";
}

internal class DocumentRequest(string? id, string? revision)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Id { get; } = id;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Revision { get; } = revision;
}

internal sealed class OrderSave(string? id, string? revision, int warehouse, int vendor, string date, int? tax,
    IEnumerable<OrderLineInput> lines) : DocumentRequest(id, revision)
{
    public int WarehouseId { get; } = warehouse;
    public int VendorId { get; } = vendor;
    public string OrderDate { get; } = date;
    public int? TaxId { get; } = tax;
    public IReadOnlyList<OrderLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class OrderLineInput(string id, int product, int unit, string quantity, string price)
{
    public string LineId { get; } = id;
    public int ProductId { get; } = product;
    public int UnitMeasureId { get; } = unit;
    public string Quantity { get; } = quantity;
    public string UnitPrice { get; } = price;
}

internal sealed class ReceiptSave(string? id, string? revision, string order, string date,
    IEnumerable<ReceiptLineInput> lines) : DocumentRequest(id, revision)
{
    public string PurchaseOrderId { get; } = order;
    public string DocumentDate { get; } = date;
    public IReadOnlyList<ReceiptLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class ReceiptLineInput(string id, string source, int unit, string quantity)
{
    public string LineId { get; } = id;
    public string PurchaseOrderLineId { get; } = source;
    public int UnitMeasureId { get; } = unit;
    public string Quantity { get; } = quantity;
}

internal sealed class SalesOrderSave(string? id, string? revision, int warehouse, int customer, string date, int? tax,
    IEnumerable<OrderLineInput> lines) : DocumentRequest(id, revision)
{
    public int WarehouseId { get; } = warehouse;
    public int CustomerId { get; } = customer;
    public string OrderDate { get; } = date;
    public int? TaxId { get; } = tax;
    public IReadOnlyList<OrderLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class SalesDeliverySave(string? id, string? revision, string order, string date,
    IEnumerable<SalesDeliveryLineInput> lines) : DocumentRequest(id, revision)
{
    public string SalesOrderId { get; } = order;
    public string DocumentDate { get; } = date;
    public IReadOnlyList<SalesDeliveryLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class SalesDeliveryLineInput(string id, string source, int unit, string quantity)
{
    public string LineId { get; } = id;
    public string SalesOrderLineId { get; } = source;
    public int UnitMeasureId { get; } = unit;
    public string Quantity { get; } = quantity;
}

internal sealed class StockRequest(string id, string revision, Guid operationId, string? reason) : DocumentRequest(id, revision)
{
    public Guid OperationId { get; } = operationId;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; } = reason;
}

internal sealed class PurchasingCommand(PurchaseKind kind, PurchaseAction action, int warehouseId, DocumentRequest request,
    IEnumerable<string>? receiptLineIds = null)
{
    internal PurchaseKind Kind { get; } = kind;
    internal PurchaseAction Action { get; } = action;
    internal int WarehouseId { get; } = warehouseId;
    internal DocumentRequest Request { get; } = request;
    internal IReadOnlyList<string>? ReceiptLineIds { get; } = receiptLineIds == null
        ? null : Array.AsReadOnly(receiptLineIds.ToArray());
    internal bool IsStock => Action is PurchaseAction.Post or PurchaseAction.Reverse;
}

internal sealed class PurchaseDocument
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public string Number { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public int State { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = "";
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public int? TaxId { get; set; }
    public DateTime? OrderDate { get; set; }
    public DateTime? DocumentDate { get; set; }
    public string? PurchaseOrderId { get; set; }
    public string? PurchaseOrderNumber { get; set; }
    public string? SalesOrderId { get; set; }
    public string? SalesOrderNumber { get; set; }
    public string? ConfirmedCurrency { get; set; }
    public string? TaxRate { get; set; }
    public string? Subtotal { get; set; }
    public string? TaxAmount { get; set; }
    public string? Total { get; set; }
    internal DateTime Date => (OrderDate ?? DocumentDate)!.Value.Date;
    internal int PartyId(PurchaseKind kind) => kind.IsSales() ? CustomerId : VendorId;
    internal string PartyName(PurchaseKind kind) => kind.IsSales() ? CustomerName : VendorName;
    internal string? SourceOrderId(PurchaseKind kind) => kind.IsSales() ? SalesOrderId : PurchaseOrderId;
    internal string? SourceOrderNumber(PurchaseKind kind) => kind.IsSales() ? SalesOrderNumber : PurchaseOrderNumber;
}

internal sealed class PurchaseLine
{
    public string LineId { get; set; } = "";
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public string? PurchaseOrderLineId { get; set; }
    public string? SalesOrderLineId { get; set; }
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string? UnitPrice { get; set; }
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? LineAmount { get; set; }
    public string? ReceivedQuantity { get; set; }
    public string? ReceivedAmount { get; set; }
    public string? UnfulfilledQuantity { get; set; }
    public string? UnfulfilledAmount { get; set; }
    public string? AcquisitionAmount { get; set; }
    public string? AcquisitionUnitCost { get; set; }
    public string? DeliveredQuantity { get; set; }
    public string? ReservedQuantity { get; set; }
    public string? ReleasedQuantity { get; set; }
    public string? StockValue { get; set; }
    public string? UnitCost { get; set; }
    internal string? SourceLineId(PurchaseKind kind) => kind.IsSales() ? SalesOrderLineId : PurchaseOrderLineId;
}

internal sealed class PurchaseList
{
    public PurchaseDocument[]? Entities { get; set; }
    public int? TotalCount { get; set; }
}

internal sealed class PurchaseDetail
{
    public PurchaseDocument? Entity { get; set; }
    public PurchaseLine[]? Lines { get; set; }
    public bool? HasOpenReceipts { get; set; }
    public bool? HasOpenDeliveries { get; set; }
    public bool? OrderOpen { get; set; }
}

internal sealed class PurchaseAcknowledgement
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public int State { get; set; }
    public Guid? OperationId { get; set; }
    public bool? Replayed { get; set; }
    public ReceiptAmount[]? Amounts { get; set; }
}

internal sealed class ReceiptAmount
{
    public string LineId { get; set; } = "";
    public string Amount { get; set; } = "";
}

internal sealed class PurchaseOutcomeUnknownException(BackendException? rejection = null) : Exception
{
    internal BackendException? Rejection { get; } = rejection;
}
