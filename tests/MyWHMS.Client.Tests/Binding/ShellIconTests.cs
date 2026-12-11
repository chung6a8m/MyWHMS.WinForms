using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using Krypton.Ribbon;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Bootstrap;
using MyWHMS.Client.Tests.Integration;
using MyWHMS.WinForms.ViewModels;
using Operation = MyWHMS.WinForms.ViewModels.Operation;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class ShellIconTests
{
    [Theory]
    [InlineData("vi-VN")]
    [InlineData("en-US")]
    public void MediumRibbonAndAuthorizedNavigationMatchTheReviewedGlyphs(string culture)
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, Grants([]));
        ShellTests.RunShellAsync(async (shell, _, tabs, button) =>
        {
            var map = UiIconResourceTests.ReadMap();
            var tree = Find<KryptonTreeView>(shell, "navigationTree");
            var ribbon = Assert.Single(shell.Controls.OfType<KryptonRibbon>());
            var groups = ribbon.RibbonTabs[0].Groups.Cast<KryptonRibbonGroup>()
                .SelectMany(group => group.Items.Cast<KryptonRibbonGroupTriple>()).ToArray();
            var ribbonMap = map.Where(pair => pair.Key.StartsWith("Ribbon.", StringComparison.Ordinal)).ToArray();
            Assert.Equal(17, ribbonMap.Length);
            Assert.All(groups, group =>
            {
                Assert.Equal(GroupItemSize.Medium, group.MinimumSize);
                Assert.Equal(GroupItemSize.Medium, group.MaximumSize);
            });
            Assert.Equal(16, groups.Sum(group => group.Items!.Count)); // No installation updater.
            Assert.DoesNotContain(groups.SelectMany(group => group.Items!.Cast<KryptonRibbonGroupButton>()),
                action => action.TextLine1 == T("UpdateCheck"));
            Assert.False(button("Save").Enabled);
            Assert.False(button("BindingRibbonLoad").Enabled);
            Assert.Equal(Keys.Control | Keys.Shift | Keys.L, button("UiLanguage").ShortcutKeys);

            Assert.Equal(3, tree.Nodes.Cast<TreeNode>().Sum(node => node.Nodes.Count));
            var authorizedTree = PurchasingMasterWorkbenchTests.SignIn(shell, () => button("SessionTitle").PerformClick());
            Assert.Same(tree, authorizedTree);
            var roots = tree.Nodes.Cast<TreeNode>().ToArray();
            var mapRoots = map.Where(pair => pair.Key.StartsWith("NavRoot.", StringComparison.Ordinal)).ToArray();
            Assert.Equal(7, roots.Length);
            Assert.Equal(7, mapRoots.Length);
            foreach (var pair in mapRoots)
            {
                var node = Assert.Single(roots, root => root.Text == T(pair.Key.Substring("NavRoot.".Length)));
                Assert.Null(node.Tag);
                AssertNodeIcon(node, pair.Value, tree.ImageList!);
            }

            var leaves = roots.SelectMany(node => node.Nodes.Cast<TreeNode>()).ToArray();
            Assert.Equal(39, leaves.Length);
            Assert.Equal(39, map.Keys.Count(key => key.StartsWith("NavLeaf.", StringComparison.Ordinal)));
            Assert.Equal(39, leaves.Select(node => node.Tag).Distinct().Count());
            foreach (var leaf in leaves) AssertNodeIcon(leaf, map["NavLeaf." + leaf.Tag], tree.ImageList!);

            var local = Assert.Single(leaves, node => Equals(node.Tag, "Documents"));
            tree.SelectedNode = local;
            PurchasingMasterWorkbenchTests.PressEnter(tree);
            Assert.Single(tabs.Pages.Cast<Krypton.Navigator.KryptonPage>());
            shell.Size = shell.MinimumSize;
            using var atlas = new UiIcons();
            foreach (var (theme, dark) in new[] { ("Light", false), ("Dark", true) })
            {
                button(theme).PerformClick();
                using var images = new UiIconImages(atlas, dark, UiIcons.PixelSize(ribbon.DeviceDpi));
                foreach (var pair in ribbonMap.Where(pair => pair.Key != "Ribbon.UpdateCheck"))
                {
                    var command = button(pair.Key.Substring("Ribbon.".Length));
                    AssertBitmap(Assert.IsType<Bitmap>(images.Get(pair.Value)), Assert.IsType<Bitmap>(command.ImageSmall));
                }
                Assert.Same(local, tree.SelectedNode);
                tree.TopNode = tree.Nodes[0];
                Capture(shell, $"{culture}-{theme}-min");
                shell.WindowState = FormWindowState.Maximized;
                Capture(shell, $"{culture}-{theme}-max");
                shell.WindowState = FormWindowState.Normal;
            }

            button("BindingNative").PerformClick();
            var load = button("BindingRibbonLoad");
            Assert.NotNull(load.KryptonCommand?.ImageSmall);
            Assert.True(load.KryptonCommand!.Enabled);
            shell.WindowState = FormWindowState.Maximized;
            Capture(shell, $"{culture}-binding-active");
            button("Documents").PerformClick();
            Assert.Null(load.KryptonCommand);
            shell.WindowState = FormWindowState.Normal;
            var oldProduct = Assert.Single(leaves, node => Equals(node.Tag, "Product"));
            var refresh = http.Reply(Grants(["Services/MasterData/Product/List", "Services/Administration/Language/List"]));
            Exception? refreshError = null;
            using (var timer = new Timer { Interval = 20 })
            {
                timer.Tick += async (_, _) =>
                {
                    var dialog = Application.OpenForms.OfType<SessionDialog>().SingleOrDefault();
                    if (dialog == null) return;
                    timer.Stop();
                    try
                    {
                        Find<KryptonButton>(dialog, "sessionRefresh").PerformClick();
                        await refresh;
                        await PurchasingMasterWorkbenchTests.UntilAsync(() => oldProduct.TreeView == null);
                    }
                    catch (Exception error) { refreshError = error; }
                    finally { dialog.Close(); }
                };
                timer.Start();
                button("SessionTitle").PerformClick();
            }

            Assert.Null(refreshError);
            var remaining = roots.SelectMany(node => node.Nodes.Cast<TreeNode>()).ToArray();
            Assert.Equal(36, remaining.Length);
            Assert.DoesNotContain(remaining, node => node.Tag is "Product" or "Language" or "Translation");
            Assert.NotSame(Assert.Single(leaves, node => Equals(node.Tag, "Warehouse")),
                Assert.Single(remaining, node => Equals(node.Tag, "Warehouse")));
            foreach (var leaf in remaining) AssertNodeIcon(leaf, map["NavLeaf." + leaf.Tag], tree.ImageList!);
        }, server: http.Address, uiCulture: culture);
    }

    [Fact]
    public void PaletteChangesPreservePendingCellAndLiveCloseGuard()
    {
        ShellTests.RunShell((shell, _, tabs, button) =>
        {
            var list = tabs.SelectedPage!;
            var records = Find<KryptonListView>(list, "records");
            records.Items[0].Selected = true;
            Find<KryptonButton>(list, "openRecord").PerformClick();
            var first = tabs.SelectedPage!;
            var firstTitle = Find<KryptonTextBox>(first, "documentTitle");
            var originalTitle = firstTitle.Text;
            firstTitle.Text = "first dirty document";
            button("Documents").PerformClick();
            records.Items[1].Selected = true;
            Find<KryptonButton>(list, "openRecord").PerformClick();
            var second = tabs.SelectedPage!;
            var secondTitle = Find<KryptonTextBox>(second, "documentTitle");
            secondTitle.Text = "second dirty document";
            var grid = Find<DocumentGrid>(second, "documentLines");
            var line = Assert.IsType<DocumentLine>(grid.Rows[0].Tag);
            var quantity = line.Quantity;
            grid.EditField(line.Id, DocumentField.Quantity);
            var edit = Assert.IsAssignableFrom<KryptonTextBox>(grid.EditingControl);
            edit.Text = "1,";
            edit.Select(2, 0);
            var cell = grid.CurrentCell;
            var page = Assert.IsType<PageSession>(second.Tag);
            bool saveEnabled = button("Save").Enabled;

            for (int i = 0; i < 8; i++) button(i % 2 == 0 ? "Dark" : "Light").PerformClick();

            Assert.Same(second, tabs.SelectedPage);
            Assert.Same(cell, grid.CurrentCell);
            Assert.Same(edit, grid.EditingControl);
            Assert.Equal("1,", edit.Text);
            Assert.Equal(2, edit.SelectionStart);
            Assert.Equal(quantity, line.Quantity);
            Assert.Equal(saveEnabled, button("Save").Enabled);
            using (var cancel = new Timer { Interval = 20 })
            {
                cancel.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CloseDialog>().FirstOrDefault() is not { } prompt) return;
                    cancel.Stop();
                    prompt.DialogResult = DialogResult.Cancel;
                };
                cancel.Start();
                button("Close").PerformClick();
                Assert.False(cancel.Enabled);
            }
            Assert.Equal("1,", edit.Text);
            Assert.Equal("first dirty document", firstTitle.Text);
            Assert.Equal("second dirty document", secondTitle.Text);
            page.Operation = Operation.OutcomeUnknown;
            button("Dark").PerformClick();
            Assert.Equal(Operation.OutcomeUnknown, page.Operation);
            button("Close").PerformClick();
            Assert.Same(second, tabs.SelectedPage);
            page.Operation = Operation.None;

            grid.CancelEdit();
            using var discard = new Timer { Interval = 20 };
            discard.Tick += (_, _) =>
            {
                if (Application.OpenForms.OfType<CloseDialog>().FirstOrDefault() is not { } prompt) return;
                discard.Stop();
                prompt.DialogResult = DialogResult.No;
            };
            discard.Start();
            button("Close").PerformClick();
            Assert.True(second.IsDisposed);
            firstTitle.Text = originalTitle;
        });
    }

    private static HttpFixture.Response Grants(string[] denied) => HttpFixture.Json(JsonSerializer.Serialize(new
    {
        UserId = "7", AccountInactive = false,
        UserData = new
        {
            UserId = 7, Username = "fixture",
            Permissions = new[] { "MasterData:Read", "Settings:Read", "Warehouse:View", "Warehouse:ManageScope",
                "Administration:Security", "Administration:Translation" }.ToDictionary(key => key, _ => true)
        },
        DeniedServiceActions = denied,
        Warehouses = new[] { new { Id = 2, Name = "Test Warehouse" } }
    }), headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n");

    private static void AssertNodeIcon(TreeNode node, UiIconId expected, ImageList list)
    {
        Assert.Equal(expected.ToString(), node.ImageKey);
        Assert.Equal(node.ImageKey, node.SelectedImageKey);
        Assert.True(list.Images.ContainsKey(node.ImageKey), node.ImageKey);
    }

    internal static void AssertBitmap(Bitmap expected, Bitmap actual)
    {
        Assert.Equal(expected.Size, actual.Size);
        for (int y = 0; y < actual.Height; y++)
            for (int x = 0; x < actual.Width; x++)
                Assert.Equal(expected.GetPixel(x, y), actual.GetPixel(x, y));
    }

    private static TControl Find<TControl>(Control parent, string name) where TControl : Control =>
        Assert.IsAssignableFrom<TControl>(Assert.Single(parent.Controls.Find(name, true)));

    private static void Capture(Form shell, string label)
    {
        var output = Environment.GetEnvironmentVariable("MYWHMS_ICON_CAPTURE");
        if (string.IsNullOrEmpty(output)) return;
        shell.Refresh();
        Application.DoEvents();
        using var image = new Bitmap(shell.Width, shell.Height);
        using var graphics = Graphics.FromImage(image);
        var dc = graphics.GetHdc();
        try { Assert.True(PrintWindow(shell.Handle, dc, 2), "Could not capture the workbench window."); }
        finally { graphics.ReleaseHdc(dc); }
        image.Save(Path.Combine(output, $"{label}-{shell.DeviceDpi}.png"), ImageFormat.Png);
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
}
