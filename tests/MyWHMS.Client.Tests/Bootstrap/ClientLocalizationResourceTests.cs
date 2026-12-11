using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Resources.Extensions;
using MyWHMS.WinForms;
using Xunit;

namespace MyWHMS.Client.Tests.Bootstrap;

[Trait("Suite", "Unit")]
public sealed class ClientLocalizationResourceTests
{
    internal static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    internal static readonly string[] Owners =
    [
        "Resources.ApplicationStrings", "Views.ShellStrings", "Views.MasterStrings",
        "Views.PurchaseStrings", "Views.WarehouseStrings", "Views.DocumentStrings",
        "Views.BindingStrings", "Views.WorkbenchForm"
    ];

    private static readonly Regex FormatItems = new(
        @"\{\{|\}\}|\{\d+(?:,\s*-?\d+)?(?::[^{}]*)?\}", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> SharedValues = new(StringComparer.Ordinal)
    {
        // Symbols and format-only templates.
        "Status", "SessionActive", "MasterStatus", "MasterPage", "TodoProgress", "PurchaseTab",
        // Conventional label, abbreviations and trade names.
        "ToolkitOk", "MasterFieldEmail", "MasterFieldEmailAddress", "MasterFieldFaxNumber",
        "MasterFieldWhatsApp", "MasterFieldLinkedIn", "MasterFieldFacebook", "MasterFieldInstagram",
        "MasterFieldTwitterX", "MasterFieldTikTok"
    };

    [Fact]
    public void EnglishSatelliteContainsEveryClientResource()
    {
        var application = typeof(Program).Assembly;
        VerifySatellite(application, application.GetSatelliteAssembly(English));
    }

    internal static void VerifySatellite(Assembly application, Assembly satellite)
    {
        var identity = satellite.GetName();
        Assert.Equal(application.GetName().Name + ".resources", identity.Name);
        Assert.Equal(application.GetName().Version, identity.Version);
        Assert.Equal(English.Name, identity.CultureName);

        var observedShared = new HashSet<string>(StringComparer.Ordinal);
        foreach (var owner in Owners)
        {
            var baseName = "MyWHMS.WinForms." + owner;
            using var englishStream = satellite.GetManifestResourceStream(baseName + ".en-US.resources");
            Assert.True(englishStream != null, $"Missing English resource set {owner}.");
            using var english = owner == "Views.WorkbenchForm"
                ? new ResourceSet(new DeserializingResourceReader(englishStream))
                : new ResourceSet(englishStream);
            var manager = new ResourceManager(baseName, application);
            using var neutral = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
            foreach (DictionaryEntry entry in neutral)
            {
                var key = (string)entry.Key;
                if (owner == "Views.WorkbenchForm" &&
                    (key.StartsWith(">>", StringComparison.Ordinal) ||
                     (entry.Value is not string && !key.StartsWith("sampleList.Items", StringComparison.Ordinal))))
                    continue;

                var translated = english.GetObject(key);
                Assert.True(translated != null, $"Missing English resource {owner}/{key}.");
                if (entry.Value is ListViewItem row)
                {
                    var englishRow = Assert.IsType<ListViewItem>(translated);
                    Assert.Equal(row.SubItems.Count, englishRow.SubItems.Count);
                    Assert.All(Enumerable.Range(0, row.SubItems.Count), index =>
                    {
                        Assert.False(string.IsNullOrWhiteSpace(englishRow.SubItems[index].Text));
                        Assert.NotEqual(row.SubItems[index].Text, englishRow.SubItems[index].Text);
                    });
                    continue;
                }
                if (entry.Value is not string original) continue;
                Assert.True(translated is string text && !string.IsNullOrWhiteSpace(text),
                    $"Empty English resource {owner}/{key}.");
                var translation = (string)translated;
                if (original == translation) observedShared.Add(key);
                Assert.Equal(Placeholders(original), Placeholders(translation));
                if (Placeholders(original).Length != 0)
                    _ = string.Format(English, translation, Enumerable.Repeat<object>(123, 10).ToArray());
            }

            switch (owner)
            {
                case "Resources.ApplicationStrings":
                    Assert.Equal("Invalid startup arguments. Usage: MyWHMS.WinForms.exe --probe-output <file-path>.",
                        english.GetString("InvalidArguments"));
                    break;
                case "Views.ShellStrings":
                    Assert.Equal("MyWHMS · Signed out", english.GetString("SessionSignedOut"));
                    Assert.Equal("Current language: English", string.Format(English,
                        english.GetString("UiLanguageActive")!, "English"));
                    break;
                case "Views.DocumentStrings":
                    Assert.Equal("Date (dd/MM/yyyy)", english.GetString("Date"));
                    break;
                case "Views.WarehouseStrings":
                    Assert.Equal("In transit", english.GetString("WarehouseTransferState3"));
                    break;
            }
        }
        Assert.Equal(SharedValues.OrderBy(key => key), observedShared.OrderBy(key => key));
    }

    private static string[] Placeholders(string text) => FormatItems.Matches(text).Cast<Match>()
        .Select(match => match.Value).OrderBy(value => value, StringComparer.Ordinal).ToArray();
}
