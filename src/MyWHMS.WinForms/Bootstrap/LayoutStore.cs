using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyWHMS.WinForms.Bootstrap;

// Deliberately closed projection. Never feed a navigator, docking graph or page to a serializer.
internal sealed class Layout
{
    public int Version { get; set; } = 1;
    public bool Dark { get; set; }
    public string Mode { get; set; } = "docked";
    public string Edge { get; set; } = "Left";
    public int Size { get; set; } = 232;
    public Rectangle Window { get; set; } = new(48, 48, 1200, 760);
    public Rectangle Floating { get; set; } = new(80, 120, 300, 460);

    internal bool Valid => Version == 1 && Mode is "docked" or "hidden" or "floating" &&
        Edge is "Left" or "Right" or "Top" or "Bottom" && Size is >= 1 and <= 32768 &&
        ValidRect(Window) && ValidRect(Floating);

    private static bool ValidRect(Rectangle r) => r.Width is > 0 and <= 65536 && r.Height is > 0 and <= 65536 &&
        r.X is >= -100000 and <= 100000 && r.Y is >= -100000 and <= 100000;

    internal static Rectangle Visible(Rectangle bounds, Rectangle[] screens, Size minimum)
    {
        var area = screens.OrderByDescending(s =>
        {
            var intersection = Rectangle.Intersect(bounds, s);
            return (long)intersection.Width * intersection.Height;
        }).First();
        int width = Math.Min(area.Width, Math.Max(bounds.Width, minimum.Width));
        int height = Math.Min(area.Height, Math.Max(bounds.Height, minimum.Height));
        return new Rectangle(Math.Max(area.Left, Math.Min(bounds.Left, area.Right - width)),
            Math.Max(area.Top, Math.Min(bounds.Top, area.Bottom - height)), width, height);
    }
}

internal sealed class LayoutStore(string directory)
{
    private readonly string path = Path.Combine(directory, "catalogue.layout.json");
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        IgnoreReadOnlyProperties = true,
        MaxDepth = 5
    };

    internal Layout Load(out bool recovered)
    {
        recovered = false;
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length <= 4096)
            {
                using var json = JsonDocument.Parse(file, new JsonDocumentOptions { MaxDepth = 5 });
                var root = json.RootElement;
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("Version", out _) &&
                    root.Deserialize<Layout>(Options) is { Valid: true } layout)
                    return layout;
            }
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return new Layout(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException) { }
        recovered = true;
        return new Layout();
    }

    internal bool Save(Layout layout)
    {
        if (!layout.Valid) return false;
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(layout, Options));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            try { File.Delete(temp); }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException or SecurityException) { }
            return false;
        }
    }
}
