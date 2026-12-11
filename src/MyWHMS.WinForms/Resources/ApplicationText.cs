using System.Globalization;
using System.Resources;

namespace MyWHMS.WinForms.Resources;

internal static class ApplicationText
{
    private static readonly ResourceManager Resources =
        new("MyWHMS.WinForms.Resources.ApplicationStrings", typeof(ApplicationText).Assembly);

    internal static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? string.Empty;
}
