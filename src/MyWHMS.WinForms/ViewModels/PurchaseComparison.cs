using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MyWHMS.WinForms.Integration;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class PurchaseComparison
{
    internal PurchaseComparison(PurchasingCommand command, int submittedState, PurchaseDetail detail, SessionContext context)
    {
        Detail = detail;
        Context = context;
        var current = detail.Entity!;
        var rows = new List<PurchaseComparisonRow>();
        void Header(string field, object? submitted, object? persisted) =>
            rows.Add(new PurchaseComparisonRow(field, null, Wire(submitted), Wire(persisted)));
        Header("PurchaseDocumentId", command.Request.Id, current.Id);
        Header("PurchaseRevisionField", command.Request.Revision, current.Revision);
        Header("PurchaseState", submittedState, current.State);
        Header("MasterPageWarehouse", command.WarehouseId, current.WarehouseId);
        Header("PurchaseDate", command.Request switch
        {
            OrderSave order => order.OrderDate,
            ReceiptSave receipt => receipt.DocumentDate,
            _ => null
        }, current.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (command.Request is OrderSave orderSave)
        {
            Header("MasterPageVendor", orderSave.VendorId, current.VendorId);
            Header("MasterPageTax", orderSave.TaxId, current.TaxId);
        }
        if (command.Kind == PurchaseKind.Receipt)
            Header("PurchaseSourceOrder", (command.Request as ReceiptSave)?.PurchaseOrderId, current.PurchaseOrderId);

        var orderLines = (command.Request as OrderSave)?.Lines.ToDictionary(line => line.LineId);
        var receiptLines = (command.Request as ReceiptSave)?.Lines.ToDictionary(line => line.LineId);
        var serverLines = detail.Lines!.ToDictionary(line => line.LineId);
        var ownIds = orderLines?.Keys.AsEnumerable() ?? receiptLines?.Keys.AsEnumerable() ?? Enumerable.Empty<string>();
        foreach (string id in ownIds.Union(serverLines.Keys))
        {
            var orderLine = orderLines != null && orderLines.TryGetValue(id, out var orderInput) ? orderInput : null;
            var receiptLine = receiptLines != null && receiptLines.TryGetValue(id, out var receiptInput) ? receiptInput : null;
            serverLines.TryGetValue(id, out var saved);
            void Field(string key, object? submitted, object? persisted) =>
                rows.Add(new PurchaseComparisonRow(key, id, Wire(submitted), Wire(persisted)));
            Field("PurchaseLineId", orderLine?.LineId ?? receiptLine?.LineId, saved?.LineId);
            if (command.Kind == PurchaseKind.Order)
                Field("PurchaseProduct", orderLine?.ProductId, saved?.ProductId);
            else
                Field("PurchaseSourceLine", receiptLine?.PurchaseOrderLineId, saved?.PurchaseOrderLineId);
            Field("PurchaseUnit", orderLine?.UnitMeasureId ?? receiptLine?.UnitMeasureId, saved?.UnitMeasureId);
            Field("PurchaseQuantity", orderLine?.Quantity ?? receiptLine?.Quantity, saved?.Quantity);
            if (command.Kind == PurchaseKind.Order)
                Field("PurchasePrice", orderLine?.UnitPrice, saved?.UnitPrice);
        }
        Rows = rows.AsReadOnly();
    }

    internal PurchaseDetail Detail { get; }
    internal SessionContext Context { get; }
    internal IReadOnlyList<PurchaseComparisonRow> Rows { get; }

    private static string? Wire(object? value) =>
        value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
}

internal sealed class PurchaseComparisonRow(string field, string? lineId, string? submitted, string? current)
{
    internal string Field { get; } = field;
    internal string? LineId { get; } = lineId;
    internal string? Submitted { get; } = submitted;
    internal string? Current { get; } = current;
}
