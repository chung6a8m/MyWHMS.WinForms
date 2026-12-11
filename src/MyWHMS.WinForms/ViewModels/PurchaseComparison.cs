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
            SalesOrderSave order => order.OrderDate,
            SalesDeliverySave delivery => delivery.DocumentDate,
            _ => null
        }, current.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (command.Request is OrderSave orderSave)
        {
            Header("MasterPageVendor", orderSave.VendorId, current.VendorId);
            Header("MasterPageTax", orderSave.TaxId, current.TaxId);
        }
        if (command.Request is SalesOrderSave salesOrder)
        {
            Header("MasterPageCustomer", salesOrder.CustomerId, current.CustomerId);
            Header("MasterPageTax", salesOrder.TaxId, current.TaxId);
        }
        if (!command.Kind.IsOrder())
            Header(command.Kind.IsSales() ? "SalesSourceOrder" : "PurchaseSourceOrder",
                (command.Request as ReceiptSave)?.PurchaseOrderId ?? (command.Request as SalesDeliverySave)?.SalesOrderId,
                current.SourceOrderId(command.Kind));

        var orderLines = ((command.Request as OrderSave)?.Lines ?? (command.Request as SalesOrderSave)?.Lines)
            ?.ToDictionary(line => line.LineId);
        var sourceLines = command.Request switch
        {
            ReceiptSave receipt => receipt.Lines.ToDictionary(line => line.LineId,
                line => (Source: (string?)line.PurchaseOrderLineId, Unit: (int?)line.UnitMeasureId, Quantity: (string?)line.Quantity)),
            SalesDeliverySave delivery => delivery.Lines.ToDictionary(line => line.LineId,
                line => (Source: (string?)line.SalesOrderLineId, Unit: (int?)line.UnitMeasureId, Quantity: (string?)line.Quantity)),
            _ => null
        };
        var serverLines = detail.Lines!.ToDictionary(line => line.LineId);
        var ownIds = orderLines?.Keys.AsEnumerable() ?? sourceLines?.Keys.AsEnumerable() ?? Enumerable.Empty<string>();
        foreach (string id in ownIds.Union(serverLines.Keys))
        {
            var orderLine = orderLines != null && orderLines.TryGetValue(id, out var orderInput) ? orderInput : null;
            var sourced = sourceLines != null && sourceLines.TryGetValue(id, out var input) ? input : default;
            serverLines.TryGetValue(id, out var saved);
            void Field(string key, object? submitted, object? persisted) =>
                rows.Add(new PurchaseComparisonRow(key, id, Wire(submitted), Wire(persisted)));
            Field("PurchaseLineId", orderLine?.LineId ?? (sourced.Source != null ? id : null), saved?.LineId);
            if (command.Kind.IsOrder())
                Field("PurchaseProduct", orderLine?.ProductId, saved?.ProductId);
            else
                Field(command.Kind.IsSales() ? "SalesSourceLine" : "PurchaseSourceLine", sourced.Source, saved?.SourceLineId(command.Kind));
            Field("PurchaseUnit", orderLine?.UnitMeasureId ?? sourced.Unit, saved?.UnitMeasureId);
            Field("PurchaseQuantity", orderLine?.Quantity ?? sourced.Quantity, saved?.Quantity);
            if (command.Kind.IsOrder())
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
