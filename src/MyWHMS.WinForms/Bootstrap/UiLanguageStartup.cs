using System;
using System.Globalization;
using System.IO;
using System.Security;

namespace MyWHMS.WinForms.Bootstrap;

internal sealed class UiLanguageContext(string activeCultureName, UiLanguagePreferenceStore store, bool recovered)
{
    internal string ActiveCultureName { get; } = activeCultureName;
    internal UiLanguagePreferenceStore Store { get; } = store;
    internal bool Recovered { get; } = recovered;
}

internal static class UiLanguageStartup
{
    internal static UiLanguageContext Initialize() => Initialize(UserStore());

    internal static UiLanguageContext Initialize(UiLanguagePreferenceStore store)
    {
        var cultureName = store.Load(out bool recovered);
        var culture = CultureInfo.GetCultureInfo(cultureName);
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        return new UiLanguageContext(cultureName, store, recovered);
    }

    internal static UiLanguagePreferenceStore UserStore()
    {
        try
        {
            return StoreForLocalApplicationData(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException
            or ArgumentException or NotSupportedException)
        {
            return new UiLanguagePreferenceStore(null);
        }
    }

    internal static UiLanguagePreferenceStore StoreForLocalApplicationData(string? path) =>
        new(string.IsNullOrWhiteSpace(path) ? null : Path.Combine(path, "MyWHMS.WinForms"));
}
