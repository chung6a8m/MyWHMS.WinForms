using System.Globalization;
using System.Resources;

namespace MyWHMS.WinForms.Views;

internal static class ShellText
{
    private static readonly ResourceManager Strings = new("MyWHMS.WinForms.Views.ShellStrings", typeof(ShellText).Assembly);

    internal static string T(string key, params object[] args)
    {
        string template = Strings.GetString(key, CultureInfo.CurrentUICulture) ?? key;
        return args.Length == 0 ? template : string.Format(CultureInfo.CurrentCulture, template, args);
    }
}
