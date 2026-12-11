using System.Collections.Generic;

namespace MyWHMS.WinForms.Views;

internal static class NavigationIconMap
{
    internal static readonly IReadOnlyList<UiIconId> TreeIcons =
    [
        UiIconId.Catalogue, UiIconId.Receipt, UiIconId.Shipment, UiIconId.Stock,
        UiIconId.Account, UiIconId.Settings, UiIconId.Document, UiIconId.New,
        UiIconId.Checklist, UiIconId.Attachment, UiIconId.Access, UiIconId.Language
    ];

    internal static UiIconId? Root(string key) => key switch
    {
        "Catalogue" or "MasterPurchasing" => UiIconId.Catalogue,
        "PurchaseMenu" => UiIconId.Receipt,
        "SalesMenu" => UiIconId.Shipment,
        "WarehouseMenu" => UiIconId.Stock,
        "SupportMenu" => UiIconId.Account,
        "AdministrationMenu" => UiIconId.Settings,
        _ => null
    };

    internal static UiIconId? Leaf(string key) => key switch
    {
        "Documents" or "PurchaseOrderList" or "SalesOrderList" => UiIconId.Document,
        "Master" or "ProductGroup" or "UnitMeasure" or "ProductUnitConversion" => UiIconId.Catalogue,
        "New" => UiIconId.New,
        "Warehouse" or "Product" or "PurchaseInventory" or "StockAdjustmentList" => UiIconId.Stock,
        "VendorGroup" or "VendorCategory" or "Vendor" or "VendorContact" or "CustomerGroup" or "CustomerCategory" or "Customer" or "CustomerContact" or "PersonalProfile" or "User" => UiIconId.Account,
        "Tax" or "CompanySettings" or "NumberSequence" => UiIconId.Settings,
        "PurchaseReceiptList" or "CommercialReturnList" => UiIconId.Receipt,
        "SalesDeliveryList" or "WarehouseTransferList" => UiIconId.Shipment,
        "StockCountList" or "PersonalTodo" => UiIconId.Checklist,
        "Attachments" => UiIconId.Attachment,
        "Role" or "UserWarehouseGrant" or "UserRole" or "RolePermission" or "UserPermission" => UiIconId.Access,
        "Language" or "Translation" => UiIconId.Language,
        _ => null
    };
}
