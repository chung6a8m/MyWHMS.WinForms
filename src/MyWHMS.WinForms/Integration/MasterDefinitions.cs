using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static MyWHMS.WinForms.Integration.MasterField;

namespace MyWHMS.WinForms.Integration;

// The wire shape is the union of the supported Serenity rows. Each endpoint selects and
// writes only its declared properties. Read-only projections never enter a save request.
internal sealed class MasterRow
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string? Number { get; set; }
    public string? Description { get; set; }
    public bool? Physical { get; set; }
    public string? UnitPriceText { get; set; }
    public int? BaseUnitMeasureId { get; set; }
    public string? BaseUnitMeasureName { get; set; }
    public int? ProductGroupId { get; set; }
    public string? ProductGroupName { get; set; }
    public int? ProductId { get; set; }
    public string? ProductNumber { get; set; }
    public int? UnitMeasureId { get; set; }
    public string? UnitMeasureName { get; set; }
    public string? FactorText { get; set; }
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public string? Country { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FaxNumber { get; set; }
    public string? EmailAddress { get; set; }
    public string? Website { get; set; }
    public string? WhatsApp { get; set; }
    public string? LinkedIn { get; set; }
    public string? Facebook { get; set; }
    public string? Instagram { get; set; }
    public string? TwitterX { get; set; }
    public string? TikTok { get; set; }
    public int? VendorGroupId { get; set; }
    public string? VendorGroupName { get; set; }
    public int? VendorCategoryId { get; set; }
    public string? VendorCategoryName { get; set; }
    public int? VendorId { get; set; }
    public string? VendorNumber { get; set; }
    public int? CustomerGroupId { get; set; }
    public string? CustomerGroupName { get; set; }
    public int? CustomerCategoryId { get; set; }
    public string? CustomerCategoryName { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerNumber { get; set; }
    public string? JobTitle { get; set; }
    public string? PercentageText { get; set; }
    public string? BaseCurrency { get; set; }
    public short? DisplayDecimals { get; set; }
    public string? BusinessTimeZone { get; set; }
    public string? SequenceKey { get; set; }
    public string? Prefix { get; set; }
    public int? LastValue { get; set; }
    public int? RoleId { get; set; }
    public string? RoleName { get; set; }
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public string? DisplayName { get; set; }
    public string? Email { get; set; }
    public short? IsActive { get; set; }
    public int? WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public bool? AllWarehouses { get; set; }
}

internal enum MasterFieldKind { Text, ExactDecimal, Boolean, Integer, Reference }

internal sealed class MasterField
{
    private readonly Func<MasterRow, object?> read;
    private readonly Func<object?, (bool Valid, object? Value)> parse;
    private readonly Func<object?, bool>? readOnlyValue;

    private MasterField(string name, MasterFieldKind kind, Func<MasterRow, object?> read,
        Func<object?, (bool, object?)> parse, bool create = true, bool update = true, object? initial = null,
        string? lookup = null, string? labelColumn = null, Func<MasterRow, string?>? label = null,
        Func<object?, bool>? readOnlyValue = null)
    {
        Name = name;
        Kind = kind;
        this.read = read;
        this.parse = parse;
        Create = create;
        Update = update;
        Initial = initial;
        Lookup = lookup;
        LabelColumn = labelColumn;
        Label = label;
        this.readOnlyValue = readOnlyValue;
    }

    internal string Name { get; }
    internal MasterFieldKind Kind { get; }
    internal bool Create { get; }
    internal bool Update { get; }
    internal bool Secret => Name is "Password" or "PasswordConfirm";
    internal object? Initial { get; }
    internal string? Lookup { get; }
    internal string? LabelColumn { get; }
    internal Func<MasterRow, string?>? Label { get; }
    internal object? Read(MasterRow row) => read(row);
    internal bool ValidRead(MasterRow row) => readOnlyValue?.Invoke(read(row)) ?? parse(read(row)).Valid;
    internal bool CanWrite(bool isNew) => isNew ? Create : Update;

    internal bool TryValue(object? input, out object? wire)
    {
        (bool valid, wire) = parse(input);
        return valid;
    }

    internal static MasterField Text(string name, Func<MasterRow, string?> read, int max, bool required = false) =>
        new(name, MasterFieldKind.Text, read, input =>
        {
            if (input is not (null or string)) return (false, null);
            var text = ((string?)input)?.Trim();
            return (string.IsNullOrEmpty(text) ? !required : text!.Length <= max,
                string.IsNullOrEmpty(text) ? null : text);
        });

    internal static MasterField Amount(string name, Func<MasterRow, string?> read,
        decimal min, decimal max, int scale, string? initial = null) =>
        new(name, MasterFieldKind.ExactDecimal, read, input =>
        {
            if (input is not string text || text.Length > 24 ||
                !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number) ||
                number < min || number > max || decimal.Round(number, scale) != number)
                return (false, null);
            return (true, text);
        }, initial: initial);

    internal static MasterField Flag(string name, Func<MasterRow, object?> read, bool initial) =>
        new(name, MasterFieldKind.Boolean, read, input => (input is bool, input), initial: initial);

    internal static MasterField Active() => new(nameof(MasterRow.IsActive), MasterFieldKind.Boolean,
        row => row.IsActive == 1, input => input is bool enabled ? (true, (short)(enabled ? 1 : 0)) :
            input is short value && value is 0 or 1 ? (true, value) : (false, null), create: false, initial: true);

    internal static MasterField PositiveId(string name, Func<MasterRow, object?> read, bool required) =>
        new(name, MasterFieldKind.Integer, read, input =>
        {
            var text = Convert.ToString(input, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(text)) return (!required, null);
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0
                ? (true, id) : (false, null);
        });

    internal static MasterField Password(string name) =>
        new(name, MasterFieldKind.Text, _ => null,
            input => (input is null or string { Length: <= 50 }, input), readOnlyValue: _ => true);

    internal static MasterField Digits(string name, Func<MasterRow, object?> read) =>
        new(name, MasterFieldKind.Integer, read, input =>
            short.TryParse(Convert.ToString(input, CultureInfo.InvariantCulture), NumberStyles.None,
                CultureInfo.InvariantCulture, out short value) && value is >= 0 and <= 6
                ? (true, value) : (false, null));

    internal static MasterField Reference(string name, Func<MasterRow, object?> read,
        string lookup, string labelColumn, Func<MasterRow, string?> label, bool required = true, bool update = true) =>
        new(name, MasterFieldKind.Reference, read, input => (input is int id && id > 0 || input == null && !required, input),
            update: update, lookup: lookup, labelColumn: labelColumn, label: label);

    internal static MasterField ReadOnly(string name, Func<MasterRow, object?> read, Func<object?, bool>? valid = null) =>
        new(name, MasterFieldKind.Text, read, _ => (false, null), create: false, update: false,
            readOnlyValue: valid ?? (input => input is string text && !string.IsNullOrWhiteSpace(text)));
}

internal sealed class MasterDefinition
{
    internal MasterDefinition(string key, string group, string read, string? create, string? update,
        MasterField[] fields, string[] listColumns, Func<MasterRow, string?> title, Func<MasterRow, string?>? subtitle = null,
        string? delete = null, string? export = null, string identityColumn = "Id")
    {
        Key = key;
        Path = "Services/" + group + "/" + key + "/";
        ReadPermission = read;
        CreatePermission = create;
        UpdatePermission = update;
        Fields = fields;
        ListColumns = listColumns;
        Title = title;
        Subtitle = subtitle ?? (_ => null);
        DeletePermission = delete;
        ExportPermission = export;
        IdentityColumn = identityColumn;
    }

    internal string Key { get; }
    internal string Path { get; }
    private string ReadPermission { get; }
    private string? CreatePermission { get; }
    private string? UpdatePermission { get; }
    internal IReadOnlyList<MasterField> Fields { get; }
    internal string[] ListColumns { get; }
    internal Func<MasterRow, string?> Title { get; }
    internal Func<MasterRow, string?> Subtitle { get; }
    internal bool IsWarehouse => Key == "Warehouse";
    private string? DeletePermission { get; }
    private string? ExportPermission { get; }
    internal bool HasDelete => DeletePermission != null;
    internal bool HasExport => ExportPermission != null;
    internal string IdentityColumn { get; }
    internal int ReadId(MasterRow row) => IdentityColumn switch
    {
        "RoleId" => row.RoleId ?? 0,
        "UserId" => row.UserId ?? 0,
        _ => row.Id
    };

    internal bool CanList(SessionContext? context) => Allows(context, ReadPermission, "List");
    internal bool CanRetrieve(SessionContext? context, int id) =>
        Allows(context, ReadPermission, "Retrieve") && InScope(context!, id);
    internal bool CanSave(SessionContext? context, int? id) =>
        CanList(context) && (id is int saved
            ? CanRetrieve(context, saved) && Allows(context, UpdatePermission, "Update")
            : Allows(context, CreatePermission, "Create"));
    internal bool CanDelete(SessionContext? context, int id) => CanList(context) &&
        CanRetrieve(context, id) && Allows(context, DeletePermission, "Delete");
    internal bool CanExport(SessionContext? context) => CanList(context) &&
        Allows(context, ExportPermission, "ListExcel");
    internal bool InScope(SessionContext context, int id) =>
        !IsWarehouse || context.Warehouses.Any(w => w.Id == id);

    private bool Allows(SessionContext? context, string? permission, string action) =>
        context != null && permission != null && context.HasPermission(permission) && !context.IsDenied(Path + action);
}

internal static class MasterDefinitions
{
    private static readonly MasterField Name = Text(nameof(MasterRow.Name), row => row.Name, 120, true);
    private static readonly MasterField Description = Text(nameof(MasterRow.Description), row => row.Description, 500);
    private static readonly MasterField Number = ReadOnly(nameof(MasterRow.Number), row => row.Number);
    private const string MasterRead = "MasterData:Read";
    private const string MasterManage = "MasterData:Manage";
    private const string SettingsRead = "Settings:Read";
    private const string SettingsManage = "Settings:Manage";
    private const string AdminSecurity = "Administration:Security";
    private const string ManageScope = "Warehouse:ManageScope";

    internal static readonly MasterDefinition Warehouse = new("Warehouse", "MasterData", "Warehouse:View",
        "Warehouse:Create", "Warehouse:Update", [Name, Description], ["Name"], row => row.Name,
        delete: "Warehouse:Delete", export: "Warehouse:Export");
    internal static readonly MasterDefinition ProductGroup = Standard("ProductGroup", [Name, Description]);
    internal static readonly MasterDefinition UnitMeasure = Standard("UnitMeasure", [Name, Description]);
    internal static readonly MasterDefinition VendorGroup = Standard("VendorGroup", [Name, Description]);
    internal static readonly MasterDefinition VendorCategory = Standard("VendorCategory", [Name, Description]);
    internal static readonly MasterDefinition CustomerGroup = Standard("CustomerGroup", [Name, Description]);
    internal static readonly MasterDefinition CustomerCategory = Standard("CustomerCategory", [Name, Description]);
    internal static readonly MasterDefinition Product = Standard("Product", [
        Number, Name, Description, Flag(nameof(MasterRow.Physical), row => row.Physical, true),
        Amount(nameof(MasterRow.UnitPriceText), row => row.UnitPriceText, 0m, 9999999999999.999999m, 6, "0"),
        Reference(nameof(MasterRow.BaseUnitMeasureId), row => row.BaseUnitMeasureId,
            "UnitMeasure", nameof(MasterRow.BaseUnitMeasureName), row => row.BaseUnitMeasureName),
        Reference(nameof(MasterRow.ProductGroupId), row => row.ProductGroupId,
            "ProductGroup", nameof(MasterRow.ProductGroupName), row => row.ProductGroupName)
    ], numbered: true);
    internal static readonly MasterDefinition Conversion = new("ProductUnitConversion", "MasterData", MasterRead,
        MasterManage, MasterManage, [
            Reference(nameof(MasterRow.ProductId), row => row.ProductId,
                "Product", nameof(MasterRow.ProductNumber), row => row.ProductNumber, update: false),
            Reference(nameof(MasterRow.UnitMeasureId), row => row.UnitMeasureId,
                "UnitMeasure", nameof(MasterRow.UnitMeasureName), row => row.UnitMeasureName, update: false),
            Amount(nameof(MasterRow.FactorText), row => row.FactorText, 0.000000001m, 9999999999.999999999m, 9)
        ], ["ProductNumber", "UnitMeasureName", "FactorText"], row => row.ProductNumber, row => row.UnitMeasureName,
        delete: MasterManage, export: MasterRead);
    internal static readonly MasterDefinition Vendor = Standard("Vendor", [
        Number, Name, Description, .. Address(true), .. SocialLinks(),
        Reference(nameof(MasterRow.VendorGroupId), row => row.VendorGroupId,
            "VendorGroup", nameof(MasterRow.VendorGroupName), row => row.VendorGroupName),
        Reference(nameof(MasterRow.VendorCategoryId), row => row.VendorCategoryId,
            "VendorCategory", nameof(MasterRow.VendorCategoryName), row => row.VendorCategoryName)
    ], numbered: true);
    internal static readonly MasterDefinition Customer = Standard("Customer", [
        Number, Name, Description, .. Address(true), .. SocialLinks(),
        Reference(nameof(MasterRow.CustomerGroupId), row => row.CustomerGroupId,
            "CustomerGroup", nameof(MasterRow.CustomerGroupName), row => row.CustomerGroupName),
        Reference(nameof(MasterRow.CustomerCategoryId), row => row.CustomerCategoryId,
            "CustomerCategory", nameof(MasterRow.CustomerCategoryName), row => row.CustomerCategoryName)
    ], numbered: true);
    internal static readonly MasterDefinition VendorContact = Standard("VendorContact", [
        Number, Name, Description, Text(nameof(MasterRow.JobTitle), row => row.JobTitle, 120, true),
        Text(nameof(MasterRow.PhoneNumber), row => row.PhoneNumber, 40, true),
        Text(nameof(MasterRow.EmailAddress), row => row.EmailAddress, 254, true),
        Reference(nameof(MasterRow.VendorId), row => row.VendorId,
            "Vendor", nameof(MasterRow.VendorNumber), row => row.VendorNumber, required: false)
    ], numbered: true);
    internal static readonly MasterDefinition CustomerContact = Standard("CustomerContact", [
        Number, Name, Description, Text(nameof(MasterRow.JobTitle), row => row.JobTitle, 120, true),
        Text(nameof(MasterRow.PhoneNumber), row => row.PhoneNumber, 40, true),
        Text(nameof(MasterRow.EmailAddress), row => row.EmailAddress, 254, true),
        Reference(nameof(MasterRow.CustomerId), row => row.CustomerId,
            "Customer", nameof(MasterRow.CustomerNumber), row => row.CustomerNumber, required: false)
    ], numbered: true);
    internal static readonly MasterDefinition Tax = new("Tax", "Settings", SettingsRead, SettingsManage, SettingsManage,
        [Name, Description, Amount(nameof(MasterRow.PercentageText), row => row.PercentageText, 0m, 100m, 6)],
        ["Name", "PercentageText"], row => row.Name, row => row.PercentageText, delete: SettingsManage, export: SettingsRead);
    internal static readonly MasterDefinition Company = new("CompanySettings", "Settings", SettingsRead, null, SettingsManage, [
        Name, Description, Text(nameof(MasterRow.BaseCurrency), row => row.BaseCurrency, 3, true),
        Digits(nameof(MasterRow.DisplayDecimals), row => row.DisplayDecimals),
        Text(nameof(MasterRow.BusinessTimeZone), row => row.BusinessTimeZone, 100, true),
        .. Address(false)
    ], ["Name", "BaseCurrency"], row => row.Name, row => row.BaseCurrency, export: SettingsRead);
    internal static readonly MasterDefinition NumberSequence = new("NumberSequence", "Settings", SettingsRead, null, null, [
        ReadOnly(nameof(MasterRow.SequenceKey), row => row.SequenceKey),
        ReadOnly(nameof(MasterRow.Prefix), row => row.Prefix),
        ReadOnly(nameof(MasterRow.LastValue), row => row.LastValue, value => value is int number && number >= 0)
    ], ["SequenceKey", "Prefix", "LastValue"], row => row.SequenceKey, row => row.Prefix, export: SettingsRead);
    internal static readonly MasterDefinition Role = new("Role", "Administration", AdminSecurity, AdminSecurity, AdminSecurity,
        [Text(nameof(MasterRow.RoleName), row => row.RoleName, 100, true)], ["RoleName"], row => row.RoleName,
        delete: AdminSecurity, identityColumn: "RoleId");
    internal static readonly MasterDefinition User = new("User", "Administration", AdminSecurity, AdminSecurity, AdminSecurity,
        [Text(nameof(MasterRow.Username), row => row.Username, 100, true),
         Text(nameof(MasterRow.DisplayName), row => row.DisplayName, 100, true),
         Text(nameof(MasterRow.Email), row => row.Email, 100), Active(), Password("Password"), Password("PasswordConfirm")],
        ["Username", "DisplayName"], row => row.Username, row => row.DisplayName, delete: AdminSecurity, identityColumn: "UserId");
    internal static readonly MasterDefinition WarehouseGrant = new("UserWarehouseGrant", "WarehouseSecurity", ManageScope, ManageScope, ManageScope,
        [PositiveId(nameof(MasterRow.UserId), row => row.UserId, required: true),
         PositiveId(nameof(MasterRow.WarehouseId), row => row.WarehouseId, required: false),
         Flag(nameof(MasterRow.AllWarehouses), row => row.AllWarehouses, false)],
        ["Username", "WarehouseName", "AllWarehouses"], row => row.Username, row => row.WarehouseName,
        delete: ManageScope);

    internal static IReadOnlyList<MasterDefinition> Purchasing { get; } = Array.AsReadOnly(new[] {
        Warehouse, ProductGroup, UnitMeasure, Product, Conversion, VendorGroup, VendorCategory, Vendor,
        VendorContact, Tax, Company, NumberSequence
    });
    internal static IReadOnlyList<MasterDefinition> Sales { get; } =
        Array.AsReadOnly(new[] { CustomerGroup, CustomerCategory, Customer, CustomerContact });
    internal static IReadOnlyList<MasterDefinition> Administration { get; } = Array.AsReadOnly(new[] { Role, User, WarehouseGrant });
    internal static IReadOnlyList<MasterDefinition> All { get; } = Array.AsReadOnly(Purchasing.Concat(Sales).Concat(Administration).ToArray());

    private static MasterDefinition Standard(string key, MasterField[] fields, bool numbered = false) =>
        new(key, "MasterData", MasterRead, MasterManage, MasterManage, fields, numbered ? ["Name", "Number"] : ["Name"],
            row => row.Name, row => row.Number, delete: MasterManage, export: MasterRead);

    private static MasterField[] Address(bool required) => [
        Text(nameof(MasterRow.Street), row => row.Street, 250, required),
        Text(nameof(MasterRow.City), row => row.City, 100, required),
        Text(nameof(MasterRow.State), row => row.State, 100, required),
        Text(nameof(MasterRow.ZipCode), row => row.ZipCode, 30, required),
        Text(nameof(MasterRow.Country), row => row.Country, 100),
        Text(nameof(MasterRow.PhoneNumber), row => row.PhoneNumber, 40, required),
        Text(nameof(MasterRow.FaxNumber), row => row.FaxNumber, 40),
        Text(nameof(MasterRow.EmailAddress), row => row.EmailAddress, 254, required),
        Text(nameof(MasterRow.Website), row => row.Website, 254)
    ];

    private static MasterField[] SocialLinks() => [
        Text(nameof(MasterRow.WhatsApp), row => row.WhatsApp, 254),
        Text(nameof(MasterRow.LinkedIn), row => row.LinkedIn, 254),
        Text(nameof(MasterRow.Facebook), row => row.Facebook, 254),
        Text(nameof(MasterRow.Instagram), row => row.Instagram, 254),
        Text(nameof(MasterRow.TwitterX), row => row.TwitterX, 254),
        Text(nameof(MasterRow.TikTok), row => row.TikTok, 254)
    ];
}
