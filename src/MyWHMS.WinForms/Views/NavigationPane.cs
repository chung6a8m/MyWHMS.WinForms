using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Krypton.Docking;
using Krypton.Navigator;
using Krypton.Toolkit;
using MyWHMS.WinForms.Bootstrap;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

// Manage only the auxiliary surface. Document tabs never participate in docking or layout serialization.
internal sealed class NavigationPane : IDisposable
{
    private readonly KryptonDockingManager manager = new();
    private readonly Control host;
    private readonly Action<string> open;
    private readonly UiIcons icons;
    private KryptonPage? navigation;
    private KryptonTreeView? tree;
    private ImageList? imageList;
    private UiIconImages? images;
    private TreeNode? masterRoot;
    private TreeNode? purchasingRoot;
    private TreeNode? salesRoot;
    private TreeNode? warehouseRoot;
    private TreeNode? supportRoot;
    private TreeNode? adminRoot;
    private string[] masterKeys = Array.Empty<string>();
    private string[] purchasingKeys = Array.Empty<string>();
    private string[] salesKeys = Array.Empty<string>();
    private string[] salesMasterKeys = Array.Empty<string>();
    private string[] warehouseKeys = Array.Empty<string>();
    private string[] supportKeys = Array.Empty<string>();
    private string[] adminKeys = Array.Empty<string>();

    internal NavigationPane(Form owner, Control host, Action<string> open, UiIcons icons)
    {
        this.host = host;
        this.open = open;
        this.icons = icons;
        manager.Strings.TextFloat = T("Float");
        manager.Strings.TextDock = T("Dock");
        manager.Strings.TextAutoHide = T("AutoHide");
        manager.Strings.TextWindowLocation = T("WindowLocation");
        manager.Strings.TextHide = T("Hide");
        manager.Strings.TextClose = T("CloseWindow");
        manager.ManageControl("Body", host);
        manager.ManageFloating("Windows", owner);
    }

    internal void Restore(Layout layout, Rectangle[] screens)
    {
        RemoveNavigation();
        var tree = new KryptonTreeView { Name = "navigationTree", Dock = DockStyle.Fill, HideSelection = false };
        this.tree = tree;
        var root = AddRoot(tree, "Catalogue");
        foreach (var key in new[] { "Documents", "Master", "New" })
            root.Nodes.Add(Leaf(key, key));
        root.Expand();
        masterRoot = AddRoot(tree, "MasterPurchasing");
        PopulateMaster();
        purchasingRoot = AddRoot(tree, "PurchaseMenu");
        PopulateDocuments(purchasingRoot, purchasingKeys);
        salesRoot = AddRoot(tree, "SalesMenu");
        PopulateSales();
        warehouseRoot = AddRoot(tree, "WarehouseMenu");
        PopulateDocuments(warehouseRoot, warehouseKeys);
        supportRoot = AddRoot(tree, "SupportMenu");
        PopulateDocuments(supportRoot, supportKeys);
        adminRoot = AddRoot(tree, "AdministrationMenu");
        PopulateDocuments(adminRoot, adminKeys);
        tree.HandleCreated += RefreshOnTreeChange;
        tree.DpiChangedAfterParent += RefreshOnTreeChange;
        tree.NodeMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && e.Node.Tag is string key) open(key);
        };
        tree.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || tree.SelectedNode?.Tag is not string key) return;
            e.SuppressKeyPress = true;
            open(key);
        };
        navigation = new KryptonPage { UniqueName = "navigation", Text = T("Navigation"), TextTitle = T("Navigation") };
        navigation.ClearFlags(KryptonPageFlags.DockingAllowClose | KryptonPageFlags.DockingAllowWorkspace |
            KryptonPageFlags.DockingAllowNavigator | KryptonPageFlags.AllowConfigSave);
        navigation.Controls.Add(tree);
        var pages = new[] { navigation };
        var edge = (DockingEdge)Enum.Parse(typeof(DockingEdge), layout.Edge);
        bool vertical = edge is DockingEdge.Left or DockingEdge.Right;
        int extent = Math.Min(Math.Max(140, layout.Size), Math.Max(140, (vertical ? host.Width : host.Height) / 2));
        if (layout.Mode == "floating")
        {
            var bounds = Layout.Visible(layout.Floating, screens, new Size(220, 180));
            manager.AddFloatingWindow("Windows", pages, bounds.Location, bounds.Size);
            if (navigation.FindForm() is { } window && window != host.FindForm()) window.Bounds = bounds;
        }
        else if (layout.Mode == "hidden")
        {
            navigation.AutoHiddenSlideSize = new Size(extent, extent);
            manager.AddAutoHiddenGroup("Body", edge, pages);
        }
        else
        {
            var dock = manager.AddDockspace("Body", edge, pages).DockspaceControl;
            if (vertical) dock.Width = extent;
            else dock.Height = extent;
        }
    }

    private static TreeNode AddRoot(KryptonTreeView tree, string key)
    {
        var node = Node(key, NavigationIconMap.Root(key));
        tree.Nodes.Add(node);
        return node;
    }

    private static TreeNode Leaf(string key, string captionKey)
    {
        var node = Node(captionKey, NavigationIconMap.Leaf(key));
        node.Tag = key;
        return node;
    }

    private static TreeNode Node(string captionKey, UiIconId? id)
    {
        // An empty key lets the native tree fall back to the first image.
        var key = id?.ToString() ?? "missing";
        return new TreeNode(T(captionKey)) { ImageKey = key, SelectedImageKey = key };
    }

    private void RefreshOnTreeChange(object? sender, EventArgs e) => RefreshImages();

    private void RefreshImages()
    {
        if (tree is not { IsHandleCreated: true } current) return;
        int pixels = UiIcons.PixelSize(current.DeviceDpi);
        // Both supported palettes use a light Navigation canvas, including SparkleBlue.
        if (images?.Matches(false, pixels) == true) return;

        var nextImages = new UiIconImages(icons, false, pixels);
        ImageList? nextList = null;
        if (pixels > 0)
        {
            nextList = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(pixels, pixels) };
            foreach (UiIconId icon in NavigationIconMap.TreeIcons)
                if (nextImages.Get(icon) is { } image) nextList.Images.Add(icon.ToString(), image);
        }

        var previousList = imageList;
        var previousImages = images;
        current.ImageList = imageList = nextList;
        images = nextImages;
        previousList?.Dispose();
        previousImages?.Dispose();
    }

    internal void SetMasterPages(string[] keys)
    {
        if (keys.SequenceEqual(masterKeys)) return;
        masterKeys = keys;
        PopulateMaster();
    }

    internal void SetPurchasingPages(string[] keys)
    {
        if (keys.SequenceEqual(purchasingKeys)) return;
        purchasingKeys = keys;
        PopulateDocuments(purchasingRoot, purchasingKeys);
    }

    internal void SetSalesPages(string[] keys, string[] masterKeys)
    {
        if (keys.SequenceEqual(salesKeys) && masterKeys.SequenceEqual(salesMasterKeys)) return;
        salesKeys = keys;
        salesMasterKeys = masterKeys;
        PopulateSales();
    }

    internal void SetWarehousePages(string[] keys)
    {
        if (keys.SequenceEqual(warehouseKeys)) return;
        warehouseKeys = keys;
        PopulateDocuments(warehouseRoot, warehouseKeys);
    }

    internal void SetSupportPages(string[] keys)
    {
        if (keys.SequenceEqual(supportKeys)) return;
        supportKeys = keys;
        PopulateDocuments(supportRoot, supportKeys);
    }

    internal void SetAdminPages(string[] keys)
    {
        if (keys.SequenceEqual(adminKeys)) return;
        adminKeys = keys;
        PopulateDocuments(adminRoot, adminKeys);
    }

    private void PopulateSales()
    {
        if (salesRoot == null) return;
        PopulateDocuments(salesRoot, salesKeys);
        foreach (var key in salesMasterKeys)
            salesRoot.Nodes.Add(Leaf(key, "MasterPage" + key));
        salesRoot.Expand();
    }

    private static void PopulateDocuments(TreeNode? root, string[] keys)
    {
        if (root == null) return;
        root.Nodes.Clear();
        foreach (var key in keys) root.Nodes.Add(Leaf(key, key));
        root.Expand();
    }

    private void PopulateMaster()
    {
        if (masterRoot == null) return;
        masterRoot.Nodes.Clear();
        foreach (var key in masterKeys)
            masterRoot.Nodes.Add(Leaf(key, "MasterPage" + key));
        masterRoot.Expand();
    }

    internal void Show()
    {
        if (navigation == null) return;
        // ShowPage alone leaves an auto-hidden tab collapsed on this Krypton build.
        if (manager.FindPageLocation(navigation) == DockingLocation.AutoHidden)
            manager.MakeDockedRequest(navigation.UniqueName);
        manager.ShowPage(navigation);
        if (navigation.FindForm() is { } window && window != host.FindForm())
        {
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }
        navigation.Controls[0].Focus();
    }

    internal void Capture(Layout layout)
    {
        if (navigation == null) return;
        var location = manager.FindPageLocation(navigation);
        if (location == DockingLocation.Floating)
        {
            layout.Mode = "floating";
            if (navigation.FindForm() is { } window && window != host.FindForm())
                layout.Floating = window.WindowState == FormWindowState.Normal ? window.Bounds : window.RestoreBounds;
            return;
        }

        for (var element = manager.FindPageElement(navigation); element != null; element = element.Parent)
        {
            if (element is KryptonDockingAutoHiddenGroup hidden)
            {
                layout.Edge = hidden.Edge.ToString();
                layout.Mode = "hidden";
                layout.Size = hidden.Edge is DockingEdge.Left or DockingEdge.Right
                    ? navigation.AutoHiddenSlideSize.Width : navigation.AutoHiddenSlideSize.Height;
                return;
            }
            if (element is KryptonDockingDockspace dock)
            {
                if (dock.Parent is not KryptonDockingEdgeDocked docked) continue;
                var edge = docked.Edge;
                layout.Edge = edge.ToString();
                layout.Mode = "docked";
                layout.Size = edge is DockingEdge.Left or DockingEdge.Right
                    ? dock.DockspaceControl.Width : dock.DockspaceControl.Height;
                return;
            }
        }
    }

    private void RemoveNavigation()
    {
        if (tree != null)
        {
            tree.HandleCreated -= RefreshOnTreeChange;
            tree.DpiChangedAfterParent -= RefreshOnTreeChange;
            if (!tree.IsDisposed) tree.ImageList = null;
            tree = null;
        }
        imageList?.Dispose();
        imageList = null;
        images?.Dispose();
        images = null;
        if (navigation != null && !navigation.IsDisposed) manager.RemovePage(navigation, true);
        navigation = null;
    }

    public void Dispose()
    {
        RemoveNavigation();
        manager.Dispose();
    }
}
