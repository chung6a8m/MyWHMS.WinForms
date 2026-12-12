using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace MyWHMS.WinForms.Views;

internal enum UiIconId
{
    New, Save, Close, ThemeLight, ThemeDark, Navigation, Refresh, Stock, Receipt, Shipment,
    Account, Settings, Catalogue, Document, Preview, Access, Language, Attachment, Checklist, Update
}

// The Shell and Navigation borrow the embedded bitmaps until their controls are released.
internal sealed class UiIcons : IDisposable
{
    private readonly Dictionary<(UiIconId, bool, int), Bitmap?> bitmaps = new();

    internal const string ResourcePrefix = "MyWHMS.WinForms.Resources.Icons.";

    internal static int PixelSize(int dpi)
    {
        // ImageList supports at most 256 pixels in either dimension.
        long size = (16L * dpi + 48) / 96;
        return size is > 0 and <= 256 ? (int)size : 0;
    }

    internal static int SourceSize(int pixels) => pixels switch
    {
        <= 16 => 16,
        <= 20 => 20,
        <= 24 => 24,
        _ => 32
    };

    internal Bitmap? Borrow(UiIconId id, bool dark, int pixels)
    {
        if (pixels != SourceSize(pixels)) return null;
        var key = (id, dark, pixels);
        if (!bitmaps.TryGetValue(key, out var bitmap))
        {
            var stem = id switch
            {
                UiIconId.ThemeLight => "theme_light",
                UiIconId.ThemeDark => "theme_dark",
                _ => id.ToString().ToLowerInvariant()
            };
            var variant = dark ? "dark" : "light";
            var resource = ResourcePrefix + stem + "_" + variant + "_" + pixels.ToString(CultureInfo.InvariantCulture) + ".png";
            using var stream = typeof(UiIcons).Assembly.GetManifestResourceStream(resource);
            try
            {
                if (stream != null)
                {
                    using var image = Image.FromStream(stream);
                    if (image.Width == pixels && image.Height == pixels)
                        bitmap = image is Bitmap decoded ? decoded.Clone(new Rectangle(0, 0, pixels, pixels), PixelFormat.Format32bppArgb) : null;
                }
            }
            catch (ArgumentException) { } // An invalid cosmetic image leaves its text caption usable.
            catch (ExternalException) { }
            catch (IOException) { }
            bitmaps.Add(key, bitmap);
        }
        return bitmap;
    }

    public void Dispose()
    {
        foreach (var bitmap in bitmaps.Values) bitmap?.Dispose();
        bitmaps.Clear();
    }
}

// One current palette/size per control owner. Only non-inventory resizes are owned here.
internal sealed class UiIconImages(UiIcons catalogue, bool dark, int pixels) : IDisposable
{
    private readonly Dictionary<UiIconId, Bitmap> resized = new();

    internal bool Matches(bool darkMode, int size) => dark == darkMode && pixels == size;

    internal Image? Get(UiIconId id)
    {
        if (pixels == 0) return null;
        if (resized.TryGetValue(id, out var image)) return image;
        var source = catalogue.Borrow(id, dark, UiIcons.SourceSize(pixels));
        if (source == null || source.Width == pixels) return source;

        image = new Bitmap(pixels, pixels, PixelFormat.Format32bppPArgb);
        using (var graphics = Graphics.FromImage(image))
        {
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(source, new Rectangle(0, 0, pixels, pixels), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        }
        resized.Add(id, image);
        return image;
    }

    public void Dispose()
    {
        foreach (var image in resized.Values) image.Dispose();
        resized.Clear();
    }
}
