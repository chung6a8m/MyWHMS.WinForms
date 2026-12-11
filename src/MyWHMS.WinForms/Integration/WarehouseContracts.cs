using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyWHMS.WinForms.Integration;

internal enum WarehouseKind { WarehouseTransfer, StockCount, StockAdjustment, CommercialReturn }
internal enum WarehouseAction { Create, Update, Confirm, Cancel, Post, Reverse, Dispatch, Receive, ReverseReceipt, ReverseDispatch }
internal enum AdjustmentKind { Positive = 1, Negative, Scrap }
internal enum ReturnKind { PurchaseReturn, SalesReturn }

internal static class WarehouseWorkflow
{
    internal static WarehouseKind[] Kinds { get; } = (WarehouseKind[])Enum.GetValues(typeof(WarehouseKind));

    internal static bool Stock(this WarehouseAction action) => action >= WarehouseAction.Post;
    internal static bool Reversal(this WarehouseAction action) =>
        action is WarehouseAction.Reverse or WarehouseAction.ReverseReceipt or WarehouseAction.ReverseDispatch;

    internal static int ResultState(WarehouseKind kind, WarehouseAction action) => action switch
    {
        WarehouseAction.Create or WarehouseAction.Update => 1,
        WarehouseAction.Confirm => 2,
        WarehouseAction.Cancel => kind == WarehouseKind.WarehouseTransfer ? 5 : 4,
        WarehouseAction.Post when kind != WarehouseKind.WarehouseTransfer => 3,
        WarehouseAction.Reverse when kind != WarehouseKind.WarehouseTransfer => 5,
        WarehouseAction.Dispatch or WarehouseAction.ReverseReceipt when kind == WarehouseKind.WarehouseTransfer => 3,
        WarehouseAction.Receive when kind == WarehouseKind.WarehouseTransfer => 4,
        WarehouseAction.ReverseDispatch when kind == WarehouseKind.WarehouseTransfer => 6,
        _ => 0
    };

    internal static bool AllowsTransition(WarehouseKind kind, WarehouseHeader header, WarehouseAction action) =>
        (header.State, action) switch
        {
            (1, WarehouseAction.Confirm or WarehouseAction.Cancel) or (2, WarehouseAction.Cancel) => true,
            (2, WarehouseAction.Dispatch) or (3, WarehouseAction.Receive or WarehouseAction.ReverseDispatch) or
                (4, WarehouseAction.ReverseReceipt) => kind == WarehouseKind.WarehouseTransfer,
            (2, WarehouseAction.Post) => kind != WarehouseKind.WarehouseTransfer,
            (3, WarehouseAction.Reverse) => kind != WarehouseKind.WarehouseTransfer &&
                (kind != WarehouseKind.StockCount || header.HasVariance == true),
            _ => false
        };

    internal static string? Date(string input) => DateTime.TryParseExact(input.Trim(), ["d/M/yyyy", "yyyy-MM-dd"],
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date != DateTime.MinValue ?
        date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
}

internal sealed class WarehouseCommand(WarehouseKind kind, WarehouseAction action, DocumentRequest request,
    IEnumerable<int> warehouses)
{
    internal WarehouseKind Kind { get; } = kind;
    internal WarehouseAction Action { get; } = action;
    internal DocumentRequest Request { get; } = request;
    internal IReadOnlyList<int> Warehouses { get; } = Array.AsReadOnly(warehouses.Distinct().ToArray());
}

internal sealed class WarehouseOperation(string id, string revision, Guid operationId, string? reason,
    string? receiptDate) : DocumentRequest(id, revision)
{
    public Guid OperationId { get; } = operationId;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reason { get; } = reason;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiptDate { get; } = receiptDate;
}

internal sealed class TransferLineInput(int product, int unit, string quantity)
{
    public int ProductId { get; } = product;
    public int UnitMeasureId { get; } = unit;
    public string Quantity { get; } = quantity;
}

internal sealed class CountLineInput(int product, int unit, string quantity, string? cost)
{
    public int ProductId { get; } = product;
    public int UnitMeasureId { get; } = unit;
    public string CountedQuantity { get; } = quantity;
    public string? BaseUnitCost { get; } = cost;
}

internal sealed class AdjustmentLineInput(int warehouse, int product, int unit, string quantity, string? cost)
{
    public int WarehouseId { get; } = warehouse;
    public int ProductId { get; } = product;
    public int UnitMeasureId { get; } = unit;
    public string Quantity { get; } = quantity;
    public string? BaseUnitCost { get; } = cost;
}

internal sealed class ReturnLineInput(string source, int unit, string quantity)
{
    public string SourceLineId { get; } = source;
    public int UnitMeasureId { get; } = unit;
    public string Quantity { get; } = quantity;
}

internal sealed class TransferSave(string? id, string? revision, int from, int to, string date,
    IEnumerable<TransferLineInput> lines) : DocumentRequest(id, revision)
{
    public int SourceWarehouseId { get; } = from;
    public int DestinationWarehouseId { get; } = to;
    public string DocumentDate { get; } = date;
    public IReadOnlyList<TransferLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class CountSave(string? id, string? revision, int warehouse, string date,
    IEnumerable<CountLineInput> lines) : DocumentRequest(id, revision)
{
    public int WarehouseId { get; } = warehouse;
    public string DocumentDate { get; } = date;
    public IReadOnlyList<CountLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class AdjustmentSave(string? id, string? revision, AdjustmentKind kind, string date, int? scrap,
    string? reason, IEnumerable<AdjustmentLineInput> lines) : DocumentRequest(id, revision)
{
    public int Kind { get; } = (int)kind;
    public string DocumentDate { get; } = date;
    public int? ScrapWarehouseId { get; } = scrap;
    public string? Reason { get; } = reason;
    public IReadOnlyList<AdjustmentLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal sealed class ReturnSave(string? id, string? revision, ReturnKind kind, string sourceId, string date,
    IEnumerable<ReturnLineInput> lines) : DocumentRequest(id, revision)
{
    public string Kind { get; } = kind.ToString();
    public string SourceId { get; } = sourceId;
    public string DocumentDate { get; } = date;
    public IReadOnlyList<ReturnLineInput> Lines { get; } = Array.AsReadOnly(lines.ToArray());
}

internal class WarehouseHeader
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public string Number { get; set; } = "";
    public int State { get; set; }
    public DateTime? DocumentDate { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public int SourceWarehouseId { get; set; }
    public string? SourceWarehouseName { get; set; }
    public int DestinationWarehouseId { get; set; }
    public string? DestinationWarehouseName { get; set; }
    public int? ScrapWarehouseId { get; set; }
    public string? ScrapWarehouseName { get; set; }
    public string? Reason { get; set; }
    public JsonElement Kind { get; set; }
    public string? SourceId { get; set; }
    public string? SourceNumber { get; set; }
    public bool? HasVariance { get; set; }
    public string? ConfirmedCurrency { get; set; }
    public string? Currency { get; set; }

    internal ReturnKind? ReturnType => Kind.ValueKind == JsonValueKind.String && Kind.GetString() is { } code ?
        code switch { "PurchaseReturn" => ReturnKind.PurchaseReturn, "SalesReturn" => ReturnKind.SalesReturn, _ => null } : null;
    internal AdjustmentKind? AdjustmentType => Kind.ValueKind == JsonValueKind.Number && Kind.TryGetInt32(out var code) &&
        code is >= 1 and <= 3 ? (AdjustmentKind)code : null;
}

internal sealed class WarehouseLine
{
    public string? LineId { get; set; }
    public string? SourceLineId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public string? Quantity { get; set; }
    public string? CountedQuantity { get; set; }
    public string? BaseUnitCost { get; set; }
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? CountedBaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? SystemQuantity { get; set; }
    public string? SystemValue { get; set; }
    public string? VarianceQuantity { get; set; }
    public string? AcquisitionAmount { get; set; }
    public string? PostedQuantity { get; set; }
    public string? PostedValue { get; set; }
    public string? SettlementValue { get; set; }
    public string? ReversedQuantity { get; set; }
    public string? ReversedValue { get; set; }
    public string? DispatchedQuantity { get; set; }
    public string? DispatchedValue { get; set; }
    public string? TransitQuantity { get; set; }
    public string? TransitValue { get; set; }
    public string? ReceivedQuantity { get; set; }
    public string? ReceivedValue { get; set; }
    public string? ValueDelta { get; set; }
}

internal sealed class WarehouseSource
{
    public string Id { get; set; } = "";
    public string Number { get; set; } = "";
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public override string ToString() => Number + " · " + WarehouseName;
}

internal sealed class WarehouseSourceLine
{
    public string Id { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public int BaseUnitMeasureId { get; set; }
    public string BaseUnitName { get; set; } = "";
    public string Factor { get; set; } = "";
    public string RemainingBaseQuantity { get; set; } = "";
}

internal sealed class WarehouseList<T>
{
    public T[]? Entities { get; set; }
    public int? TotalCount { get; set; }
}

internal sealed class WarehouseDetail(WarehouseHeader header, WarehouseLine[] lines, TransferReceipt[]? receiptHistory = null)
{
    internal WarehouseHeader Header { get; } = header;
    internal WarehouseLine[] Lines { get; } = lines;
    internal IReadOnlyList<TransferReceipt> ReceiptHistory { get; } = Array.AsReadOnly(receiptHistory ?? []);
    internal IEnumerable<int> Warehouses(WarehouseKind kind) => kind switch
    {
        WarehouseKind.WarehouseTransfer => [Header.SourceWarehouseId, Header.DestinationWarehouseId],
        WarehouseKind.StockAdjustment => Lines.Select(line => line.WarehouseId),
        _ => [Header.WarehouseId]
    };
}

internal sealed class WarehouseDetailEnvelope
{
    public WarehouseHeader? Entity { get; set; }
    public WarehouseLine[]? Lines { get; set; }
    public TransferReceipt[]? ReceiptHistory { get; set; }
}

internal sealed class TransferReceipt
{
    public string Revision { get; set; } = "";
    public string DocumentDate { get; set; } = "";
    public bool? Reversed { get; set; }
}

internal sealed class WarehouseReturnDetail : WarehouseHeader
{
    public WarehouseLine[]? Lines { get; set; }
}
