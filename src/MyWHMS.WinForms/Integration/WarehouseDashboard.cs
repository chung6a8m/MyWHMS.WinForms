using System;
using System.Linq;

namespace MyWHMS.WinForms.Integration;

internal sealed class WarehouseDashboard
{
    public string? Currency { get; set; }
    public int? DisplayDecimals { get; set; }
    public DashboardWarehouse[]? Warehouses { get; set; }
    public DashboardClassification[]? PartnerClassifications { get; set; }
    public DashboardOrderLine[]? RecentPurchaseLines { get; set; }
    public DashboardOrderLine[]? RecentSalesLines { get; set; }

    internal bool ValidFor(SessionContext context, int? selected)
    {
        bool InScope(int id) => PurchasingDocuments.InScope(context, id) && (selected == null || selected == id);
        bool ValidLine(DashboardOrderLine? row) => row != null && InScope(row.WarehouseId) &&
            PurchasingFormat.Identity(row.OrderId) > 0 && PurchasingFormat.Identity(row.LineId) > 0 &&
            row.OrderNumber != null && row.OrderDate != null && row.WarehouseName != null && row.Partner != null &&
            row.Product != null && row.Unit != null && row.Quantity != null && row.UnitPrice != null && row.Currency != null;

        return !string.IsNullOrWhiteSpace(Currency) && DisplayDecimals is >= 0 and <= 6 &&
            Warehouses != null && Warehouses.All(row => row != null && InScope(row.WarehouseId) &&
                !string.IsNullOrWhiteSpace(row.WarehouseName) && row.StockItems >= 0 && row.UnvaluedItems >= 0 &&
                row.OpenPurchaseOrders >= 0 && row.OpenSalesOrders >= 0 && row.PostedMovements >= 0) &&
            PartnerClassifications != null && PartnerClassifications.All(row => row != null &&
                (row.Kind is "VendorGroup" or "VendorCategory" or "CustomerGroup" or "CustomerCategory") &&
                row.Name != null && row.Unit != null && row.Quantity != null && row.State is >= 1 and <= 4) &&
            RecentPurchaseLines != null && RecentPurchaseLines.All(ValidLine) &&
            RecentSalesLines != null && RecentSalesLines.All(ValidLine);
    }
}

internal sealed class DashboardWarehouse
{
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public string? InventoryValue { get; set; }
    public int? UnvaluedItems { get; set; }
    public int? StockItems { get; set; }
    public int? OpenPurchaseOrders { get; set; }
    public int? OpenSalesOrders { get; set; }
    public int? PostedMovements { get; set; }
}

internal sealed class DashboardClassification
{
    public string? Kind { get; set; }
    public string? Name { get; set; }
    public int State { get; set; }
    public string? Unit { get; set; }
    public string? Quantity { get; set; }
}

internal sealed class DashboardOrderLine
{
    public string? OrderId { get; set; }
    public string? LineId { get; set; }
    public string? OrderNumber { get; set; }
    public string? OrderDate { get; set; }
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public string? Partner { get; set; }
    public string? Product { get; set; }
    public string? Unit { get; set; }
    public string? Quantity { get; set; }
    public string? UnitPrice { get; set; }
    public string? Currency { get; set; }
}
