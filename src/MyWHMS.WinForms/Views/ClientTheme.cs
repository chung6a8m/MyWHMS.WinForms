using System;
using System.Drawing;
using Krypton.Toolkit;

namespace MyWHMS.WinForms.Views;

internal sealed class ClientTheme : IDisposable
{
    private readonly Font bodyFont;
    private readonly KryptonManager manager;

    public ClientTheme()
    {
        manager = new KryptonManager();
        try
        {
            bodyFont = CreateBodyFont();
            Apply(false);
        }
        catch
        {
            bodyFont?.Dispose();
            manager.Dispose();
            throw;
        }
    }

    internal bool Dark { get; private set; }

    internal void Apply(bool dark)
    {
        manager.GlobalPaletteMode = dark ? PaletteMode.SparkleBlue : PaletteMode.Microsoft365Blue;
        manager.BaseFont = bodyFont;
        Dark = dark;
    }

    internal static Font CreateBodyFont()
    {
        // 14 logical pixels at the 96-DPI design baseline = 10.5 points.
        return new Font("Segoe UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point);
    }

    public void Dispose()
    {
        try
        {
            manager.Dispose();
        }
        finally
        {
            bodyFont.Dispose();
        }
    }
}
