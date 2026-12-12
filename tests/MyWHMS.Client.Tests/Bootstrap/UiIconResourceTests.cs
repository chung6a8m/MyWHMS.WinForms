using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using MyWHMS.WinForms.Views;
using Xunit;
using Xunit.Sdk;

namespace MyWHMS.Client.Tests.Bootstrap;

[Trait("Suite", "Unit")]
public sealed class UiIconResourceTests
{
    internal const string Prefix = "MyWHMS.WinForms.Resources.Icons.";

    internal static JsonDocument ReadInventory() =>
        JsonDocument.Parse(typeof(UiIconResourceTests).Assembly.GetManifestResourceStream("reviewed-icons.json")!);

    internal static Dictionary<string, UiIconId> ReadMap()
    {
        using var inventory = ReadInventory();
        return inventory.RootElement.GetProperty("icons").EnumerateArray().SelectMany(icon =>
            icon.GetProperty("mapKeys").EnumerateArray().Select(key => (
                Key: key.GetString()!, Id: (UiIconId)Enum.Parse(typeof(UiIconId), icon.GetProperty("id").GetString()!)
            ))).ToDictionary(pair => pair.Key, pair => pair.Id, StringComparer.Ordinal);
    }

    private static Dictionary<string, (int Size, string Hash)> ReadOutputs()
    {
        using var inventory = ReadInventory();
        var icons = inventory.RootElement.GetProperty("icons").EnumerateArray().ToArray();
        Assert.Equal(20, icons.Select(icon => icon.GetProperty("assetStem").GetString()).Distinct().Count());
        Assert.All(icons, icon =>
        {
            var files = icon.GetProperty("outputs").EnumerateArray().ToArray();
            Assert.Equal(8, files.Length);
            var stem = icon.GetProperty("assetStem").GetString();
            foreach (var mode in new[] { "light", "dark" })
                foreach (var size in new[] { 16, 20, 24, 32 })
                    Assert.Contains(files, file =>
                        file.GetProperty("resource").GetString() == $"{Prefix}{stem}_{mode}_{size}" + ".png" &&
                        file.GetProperty("size").GetInt32() == size);
        });
        return icons.SelectMany(icon => icon.GetProperty("outputs").EnumerateArray()).ToDictionary(
            file => file.GetProperty("resource").GetString()!,
            file => (file.GetProperty("size").GetInt32(), file.GetProperty("sha256").GetString()!),
            StringComparer.Ordinal);
    }

    internal static void AssertIconAssets(Assembly assembly) =>
        AssertIconAssets(assembly.GetManifestResourceNames(), assembly.GetManifestResourceStream);

    private static void AssertIconAssets(IEnumerable<string> names, Func<string, Stream?> open)
    {
        var expected = ReadOutputs();
        var actual = names.Where(name => name.StartsWith(Prefix, StringComparison.Ordinal)).ToArray();
        Assert.Equal(expected.Keys.OrderBy(name => name, StringComparer.Ordinal), actual.OrderBy(name => name, StringComparer.Ordinal));
        foreach (var pair in expected)
        {
            using var stream = Assert.IsAssignableFrom<Stream>(open(pair.Key));
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var bytes = buffer.ToArray();
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes.Take(8));
            Assert.Equal(pair.Value.Hash, Hash(bytes));
            using var png = new Bitmap(buffer);
            Assert.Equal(new Size(pair.Value.Size, pair.Value.Size), png.Size);
            bool transparent = false, visible = false;
            for (int y = 0; y < png.Height; y++)
                for (int x = 0; x < png.Width; x++)
                {
                    byte alpha = png.GetPixel(x, y).A;
                    transparent |= alpha == 0;
                    visible |= alpha >= 128;
                }
            Assert.True(transparent && visible, pair.Key);
        }
    }

    [Fact]
    public void NeutralManifestContainsTheReviewedPngBytes()
    {
        var assembly = typeof(UiIcons).Assembly;
        AssertIconAssets(assembly);
        var english = assembly.GetSatelliteAssembly(CultureInfo.GetCultureInfo("en-US"));
        Assert.DoesNotContain(english.GetManifestResourceNames(), name => name.StartsWith(Prefix, StringComparison.Ordinal));
    }

    [Fact]
    public void MissingEmbeddedSaveAssetFailsQualification()
    {
        var assembly = typeof(UiIcons).Assembly;
        var names = assembly.GetManifestResourceNames();
        const string missing = Prefix + "save_light_16.png";
        Assert.Contains(missing, names);
        Assert.Throws<EqualException>(() =>
            AssertIconAssets(names.Where(name => name != missing), assembly.GetManifestResourceStream));
    }

    [Fact]
    public void CultureAndInvalidSizesPreserveTheNeutralCatalogue()
    {
        var original = CultureInfo.CurrentUICulture;
        using var catalogue = new UiIcons();
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("vi-VN");
            using var vietnamese = new UiIconImages(catalogue, false, 16);
            var save = Assert.IsType<Bitmap>(vietnamese.Get(UiIconId.Save));
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            using var english = new UiIconImages(catalogue, false, 16);
            Assert.Same(save, english.Get(UiIconId.Save));
            using var unsupported = new UiIconImages(catalogue, false, UiIcons.PixelSize(2000));
            Assert.Null(unsupported.Get(UiIconId.Save));
        }
        finally { CultureInfo.CurrentUICulture = original; }
    }

    [Theory]
    [InlineData(96, 16, 16)]
    [InlineData(120, 20, 20)]
    [InlineData(144, 24, 24)]
    [InlineData(168, 28, 32)]
    [InlineData(192, 32, 32)]
    [InlineData(216, 36, 32)]
    public void DpiUsesTheSmallestAdequateOriginal(int dpi, int pixels, int source)
    {
        Assert.Equal(pixels, UiIcons.PixelSize(dpi));
        Assert.Equal(source, UiIcons.SourceSize(pixels));
        using var catalogue = new UiIcons();
        var original = Assert.IsType<Bitmap>(catalogue.Borrow(UiIconId.Save, false, source));
        for (int i = 0; i < 5; i++)
        {
            var owner = new UiIconImages(catalogue, false, pixels);
            var image = Assert.IsType<Bitmap>(owner.Get(UiIconId.Save));
            Assert.Equal(new Size(pixels, pixels), image.Size);
            Assert.Same(image, owner.Get(UiIconId.Save));
            owner.Dispose();
            if (pixels == source) Assert.Same(original, image);
            else Assert.Throws<ArgumentException>(() => image.Width);
            Assert.Equal(source, original.Width);
        }
    }

    internal static string Hash(byte[] bytes)
    {
        using var hash = SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }
}
