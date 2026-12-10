using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Trait("Suite", "Unit")]
public sealed class LayoutTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly Rectangle screen = new(0, 0, 1280, 720);

    [Fact]
    public void LayoutRoundTripContainsOnlyWindowThemeAndNavigation()
    {
        var store = new LayoutStore(root);
        var layout = new Layout { Dark = true, Mode = "floating", Edge = "Right", Size = 330 };
        layout.Window = new Rectangle(60, 20, 1170, 680);
        layout.Floating = new Rectangle(200, 100, 300, 400);
        Assert.True(store.Save(layout));
        var read = store.Load(out var recovered);
        Assert.False(recovered);
        Assert.True(read.Dark);
        Assert.Equal("floating", read.Mode);
        Assert.Equal("Right", read.Edge);
        Assert.Equal(330, read.Size);
        Assert.Equal(layout.Floating, read.Floating);
        Assert.Equal(layout.Window, read.Window);
        using var json = JsonDocument.Parse(File.ReadAllBytes(Assert.Single(Directory.GetFiles(root))));
        Assert.Equal(new[] { "Dark", "Edge", "Floating", "Mode", "Size", "Version", "Window" },
            json.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("{\"Version\":99}")]
    [InlineData("{\"Version\":1,\"PanelType\":\"custom\"}")]
    [InlineData("{\"Version\":1,\"Mode\":\"unknown\"}")]
    public void UntrustedLayoutFallsBackWithoutDeletingOtherFiles(string content)
    {
        var store = new LayoutStore(root);
        Assert.True(store.Save(new Layout()));
        File.WriteAllText(Assert.Single(Directory.GetFiles(root)), content);
        var other = Path.Combine(root, "other.txt");
        File.WriteAllText(other, "keep");
        Layout fallback = store.Load(out bool recovered);
        Assert.True(recovered);
        Assert.Equal("Left", fallback.Edge);
        Assert.Equal("docked", fallback.Mode);
        Assert.Equal("keep", File.ReadAllText(other));
    }

    [Fact]
    public void RejectsOversizedInputEvenIfItIsValidJson()
    {
        var store = new LayoutStore(root);
        Assert.True(store.Save(new Layout { Dark = true }));
        File.AppendAllText(Assert.Single(Directory.GetFiles(root)), new string(' ', 4096));
        Assert.False(store.Load(out var recovered).Dark);
        Assert.True(recovered);
    }

    [Fact]
    public void OversizedAndOffscreenWindowsRemainReachableOnRemainingMonitor()
    {
        var rect = Layout.Visible(new Rectangle(-4200, 800, 2400, 1700), new[] { screen }, new Size(900, 580));
        Assert.True(screen.Contains(rect));
        Assert.True(rect.Width >= 900 && rect.Height >= 580);
        var second = new Rectangle(-1920, 0, 1920, 1080);
        var floating = new Rectangle(-1200, 40, 320, 520);
        Assert.Equal(floating, Layout.Visible(floating, new[] { screen, second }, new Size(200, 160)));
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
