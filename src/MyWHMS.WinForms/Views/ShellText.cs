using System.Globalization;
using System.Resources;

namespace MyWHMS.WinForms.Views;

internal static class ShellText
{
    private static readonly ResourceManager Strings = new("MyWHMS.WinForms.Views.ShellStrings", typeof(ShellText).Assembly);
    private static readonly ResourceManager MasterStrings = new("MyWHMS.WinForms.Views.MasterStrings", typeof(ShellText).Assembly);
    private static readonly ResourceManager PurchaseStrings = new("MyWHMS.WinForms.Views.PurchaseStrings", typeof(ShellText).Assembly);
    private static readonly ResourceManager WarehouseStrings = new("MyWHMS.WinForms.Views.WarehouseStrings", typeof(ShellText).Assembly);

    internal static string T(string key, params object[] args)
    {
        string template = Strings.GetString(key, CultureInfo.CurrentUICulture) ??
            MasterStrings.GetString(key, CultureInfo.CurrentUICulture) ??
            PurchaseStrings.GetString(key, CultureInfo.CurrentUICulture) ??
            WarehouseStrings.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        return args.Length == 0 ? template : string.Format(CultureInfo.CurrentCulture, template, args);
    }
}
