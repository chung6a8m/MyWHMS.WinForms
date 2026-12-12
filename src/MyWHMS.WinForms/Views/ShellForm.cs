using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Navigator;
using Krypton.Ribbon;
using Krypton.Toolkit;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class ShellForm : AppForm
{
    private readonly Workspace workspace = new("catalogue", "local");
    private readonly Dictionary<PageSession, (IServiceScope Scope, PageContent Content)> pages = new();
    private readonly IServiceScopeFactory scopes;
    private readonly ClientConfiguration configuration;
    private readonly IClientSession session;
    private readonly UiLanguageContext language;
    private readonly IApplicationUpdater? updater;
    private WinFormsDispatcher? sessionDispatcher;
    private readonly ClientTheme theme;
    private readonly UiIcons icons;
    private readonly Dictionary<KryptonRibbonGroupButton, UiIconId> ribbonIcons = new();
    private UiIconImages? ribbonImages;
    private readonly KryptonRibbon ribbon;
    private readonly LayoutStore preferences;
    private readonly NavigationPane navigation;
    private readonly KryptonNavigator tabs = new() { Dock = DockStyle.Fill, Name = "workspace", AllowPageDrag = false };
    private readonly KryptonLabel status = new() { Name = "shellStatus", AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(6) };
    private readonly KryptonLabel sessionStatus = new() { Name = "shellSessionStatus", AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(6, 0, 6, 3) };
    private readonly KryptonRibbonGroupButton save;
    private readonly KryptonRibbonGroupButton close;
    private readonly KryptonRibbonGroupButton bindingLoad;
    private Bootstrap.Layout layout;
    private int draftNumber;
    private bool disposing;
    private bool resolvingClose;
    private bool applyingUpdate;
    private bool updateExit;
    private PageSession? Active => tabs.SelectedPage?.Tag as PageSession;
    private static Rectangle[] Screens => Screen.AllScreens.Select(s => s.WorkingArea).ToArray();

    public ShellForm(IServiceScopeFactory scopes, ClientConfiguration configuration, ClientTheme theme, LayoutStore preferences,
        IClientSession session, UiLanguageContext language, UiIcons icons, IApplicationUpdater? updater = null)
    {
        this.scopes = scopes;
        this.configuration = configuration;
        this.session = session;
        this.language = language;
        this.updater = updater;
        this.theme = theme;
        this.icons = icons;
        this.preferences = preferences;
        layout = preferences.Load(out bool recovered);
        theme.Apply(layout.Dark);
        Text = T("Title");
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(900, 580);
        AutoValidate = AutoValidate.EnableAllowFocusChange;
        var host = new KryptonPanel { Dock = DockStyle.Fill, Name = "body" };
        var surface = new KryptonPanel { Dock = DockStyle.Fill };
        var rows = new TableLayoutPanel
        {
            BackColor = Color.Transparent, Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3
        };
        rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rows.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rows.Controls.Add(host, 0, 0);
        rows.Controls.Add(status, 0, 1);
        rows.Controls.Add(sessionStatus, 0, 2);
        UpdateSessionStatus();
        surface.Controls.Add(rows);
        Controls.Add(surface);
        ribbon = new KryptonRibbon { Dock = DockStyle.Top, Name = "ribbon" };
        ribbon.RibbonFileAppButton.AppButtonVisible = false;
        ribbon.RibbonFileAppButton.FormCloseBoxVisible = true;
        var home = new KryptonRibbonTab { Text = T("Home") };
        ribbon.RibbonTabs.Add(home);
        Controls.Add(ribbon);

        KryptonRibbonGroupTriple Group(string key, bool allowCollapsed = true)
        {
            var group = new KryptonRibbonGroup
            {
                TextLine1 = T(key), DialogBoxLauncher = false, AllowCollapsed = allowCollapsed
            };
            var buttons = new KryptonRibbonGroupTriple { MaximumSize = GroupItemSize.Medium, MinimumSize = GroupItemSize.Medium };
            group.Items.Add(buttons);
            home.Groups.Add(group);
            return buttons;
        }
        KryptonRibbonGroupButton Button(KryptonRibbonGroupTriple group, string key, UiIconId icon, Action action)
        {
            var button = new KryptonRibbonGroupButton
            {
                TextLine1 = T(key), ImageLarge = null, ImageSmall = null, ItemSizeMaximum = GroupItemSize.Medium
            };
            button.Click += (_, _) => action();
            group.Items!.Add(button);
            ribbonIcons.Add(button, icon);
            return button;
        }
        var browse = Group("Catalogue");
        Button(browse, "Documents", UiIconId.Document, () => Open("Documents"));
        Button(browse, "Master", UiIconId.Catalogue, () => Open("Master"));
        Button(browse, "Preview", UiIconId.Preview, Preview);
        var purchasing = Group("MasterPurchasing");
        Button(purchasing, "MasterBrowse", UiIconId.Catalogue, () =>
        {
            if (session.Context == null) OpenSession();
            if (session.Context != null) navigation!.Show();
        });
        Button(purchasing, "SessionTitle", UiIconId.Account, OpenSession);
        var edit = Group("Work");
        Button(edit, "New", UiIconId.New, NewActive);
        save = Button(edit, "Save", UiIconId.Save, SaveActive);
        close = Button(edit, "Close", UiIconId.Close, () => CloseTab(Active));
        var view = Group("View");
        Button(view, "Light", UiIconId.ThemeLight, () => ApplyTheme(false));
        Button(view, "Dark", UiIconId.ThemeDark, () => ApplyTheme(true));
        Button(view, "Panel", UiIconId.Navigation, () => navigation!.Show());
        var binding = Group("BindingTrial");
        Button(binding, "BindingNative", UiIconId.Preview, () => Open("BindingNative"));
        bindingLoad = new KryptonRibbonGroupButton
        {
            TextLine1 = T("BindingRibbonLoad"), ImageLarge = null, ImageSmall = null,
            ItemSizeMaximum = GroupItemSize.Medium, Enabled = false
        };
        binding.Items!.Add(bindingLoad);
        ribbonIcons.Add(bindingLoad, UiIconId.Refresh);
        var settings = Group("UiPreferences", allowCollapsed: false);
        Button(settings, "UiLanguage", UiIconId.Language, OpenUiLanguage).ShortcutKeys = Keys.Control | Keys.Shift | Keys.L;
        Button(settings, "LayoutSave", UiIconId.Save, () => SaveLayout(true));
        Button(settings, "Reset", UiIconId.Refresh, ResetLayout);
        if (updater != null) Button(Group("UpdateTitle"), "UpdateCheck", UiIconId.Update, ApplyUpdate).ShortcutKeys = Keys.Control | Keys.Shift | Keys.U;

        tabs.Button.CloseButtonAction = CloseButtonAction.None;
        tabs.Button.CloseButtonDisplay = ButtonDisplay.ShowEnabled;
        tabs.Button.CloseButton.ToolTipTitle = T("Close");
        tabs.CloseAction += (_, e) =>
        {
            e.Action = CloseButtonAction.None;
            if (e.Item?.Tag is PageSession target)
                BeginInvoke(new Action(() => CloseTab(target)));
        };
        tabs.SelectedPageChanged += (_, _) => UpdateCommands();
        host.Controls.Add(tabs);
        navigation = new NavigationPane(this, host, Open, icons);
        ribbon.HandleCreated += (_, _) => RefreshRibbonImages();
        ribbon.DpiChangedAfterParent += (_, _) => RefreshRibbonImages();
        Load += (_, _) =>
        {
            var screens = Screens;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, Screen.PrimaryScreen.WorkingArea.Width),
                Math.Min(MinimumSize.Height, Screen.PrimaryScreen.WorkingArea.Height));
            Bounds = Bootstrap.Layout.Visible(layout.Window, screens, MinimumSize);
            navigation.Restore(layout, screens);
            Open("Documents");
            if (language.Recovered) status.Text = T("UiLanguageRecovered");
            else if (recovered) status.Text = T("Recovered");
        };
    }

    private void OpenUiLanguage()
    {
        using var dialog = new UiLanguageDialog(language);
        if (dialog.ShowDialog(this) == DialogResult.OK && dialog.SavedCultureName is string saved)
            status.Text = T("UiLanguageConfirmed", UiLanguageDialog.DisplayName(saved));
    }

    private void Preview()
    {
        using var preview = new WorkbenchForm(new FoundationPreviewViewModel(), configuration);
        preview.ShowDialog(this);
    }

    private void OpenSession()
    {
        using var dialog = new SessionDialog(new SessionViewModel(session, configuration.ServerBaseUri,
            () => workspace.Pages.All(page => page.AsyncEditor == null || !page.IsDirty && !page.Blocked)));
        dialog.ShowDialog(this);
        UpdateSessionStatus();
    }

    private void UpdateSessionStatus()
    {
        sessionStatus.Text = SessionViewModel.FormatSession(session, configuration.ServerBaseUri);
        var context = session.Context;
        navigation?.SetMasterPages(MasterDefinitions.Purchasing.Where(definition => definition.CanList(context))
            .Select(definition => definition.Key).ToArray());
        var purchasing = new List<string>();
        if (PurchasingDocuments.Allows(context, PurchaseKind.Order, "List")) purchasing.Add("PurchaseOrderList");
        if (PurchasingDocuments.Allows(context, PurchaseKind.Receipt, "List")) purchasing.Add("PurchaseReceiptList");
        if (PurchasingReads.CanReadInventory(context) || PurchasingReads.CanReadDashboard(context)) purchasing.Add("PurchaseInventory");
        navigation?.SetPurchasingPages(purchasing.ToArray());
        navigation?.SetSalesPages(new[] { PurchaseKind.SalesOrder, PurchaseKind.Delivery }
            .Where(kind => PurchasingDocuments.Allows(context, kind, "List"))
            .Select(kind => PageContent.DocumentPage(kind, "List")).ToArray(),
            MasterDefinitions.Sales.Where(definition => definition.CanList(context)).Select(definition => definition.Key).ToArray());
        var warehouse = WarehouseWorkflow.Kinds.Where(kind => WarehouseDocuments.Allows(context, kind, "List"))
            .Select(kind => kind + "List").ToList();
        if (AttachmentsApi.Allows(context, "Owners") && AttachmentsApi.Allows(context, "List")) warehouse.Add("Attachments");
        navigation?.SetWarehousePages(warehouse.ToArray());
        var support = new List<string>();
        if (PersonalApi.ProfileAllows(context, "Retrieve")) support.Add("PersonalProfile");
        if (PersonalApi.TodoAllows(context, "List")) support.Add("PersonalTodo");
        navigation?.SetSupportPages(support.ToArray());
        var admin = MasterDefinitions.Administration.Where(definition => definition.CanList(context))
            .Select(definition => definition.Key).ToList();
        foreach (AssignmentKind assignment in Enum.GetValues(typeof(AssignmentKind)))
            if (AccessAssignments.Allows(context, assignment, "List") &&
                (assignment == AssignmentKind.RolePermission ? MasterDefinitions.Role : MasterDefinitions.User).CanList(context))
                admin.Add(assignment.ToString());
        if (LocalizationAdmin.Allows(context, "Language", "List"))
        {
            admin.Add("Language");
            if (LocalizationAdmin.Allows(context, "Translation", "List")) admin.Add("Translation");
        }
        navigation?.SetAdminPages(admin.ToArray());
        if (!session.HasAccount)
        {
            foreach (var page in workspace.Pages.Where(p => p.Owner != null && !p.IsDirty && !p.Blocked).ToArray())
                Release(page);
            if (navigation != null) UpdateCommands();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        sessionDispatcher = new WinFormsDispatcher(this, CancellationToken.None);
        session.StateChanged += SessionChanged;
        UpdateSessionStatus();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        sessionDispatcher = null;
        base.OnHandleDestroyed(e);
    }

    private void SessionChanged(object? sender, EventArgs e) => sessionDispatcher?.TryPost(UpdateSessionStatus);

    private void RefreshRibbonImages()
    {
        if (disposing) return;
        int pixels = UiIcons.PixelSize(ribbon.DeviceDpi);
        if (ribbonImages?.Matches(theme.Dark, pixels) == true) return;

        var previous = ribbonImages;
        ribbonImages = new UiIconImages(icons, theme.Dark, pixels);
        foreach (var pair in ribbonIcons) pair.Key.ImageSmall = ribbonImages.Get(pair.Value);
        if (bindingLoad.KryptonCommand is { } command)
            command.ImageSmall = bindingLoad.ImageSmall;
        previous?.Dispose();
    }

    private void ApplyTheme(bool dark)
    {
        layout.Dark = dark;
        theme.Apply(dark);
        RefreshRibbonImages();
        foreach (var tree in Controls.Find("navigationTree", true).OfType<KryptonTreeView>())
            tree.ExpandAll();
    }

    private void ResetLayout()
    {
        layout = new Bootstrap.Layout();
        ApplyTheme(false);
        WindowState = FormWindowState.Normal;
        Bounds = Bootstrap.Layout.Visible(layout.Window, Screens, MinimumSize);
        navigation.Restore(layout, Screens);
        SaveLayout(true);
    }

    private void SaveLayout(bool showResult)
    {
        layout.Window = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        navigation.Capture(layout);
        bool saved = preferences.Save(layout);
        if (showResult) status.Text = T(saved ? "Saved" : "StorageError");
    }

    private void Open(string key)
    {
        var assignment = PageContent.AssignmentPage(key);
        if (key is "Attachments" or "PersonalProfile" or "PersonalTodo" or "Language" or "Translation" || assignment != null)
        {
            var allowed = key switch
            {
                "Attachments" => AttachmentsApi.Allows(session.Context, "Owners") && AttachmentsApi.Allows(session.Context, "List"),
                "PersonalProfile" => PersonalApi.ProfileAllows(session.Context, "Retrieve"),
                "PersonalTodo" => PersonalApi.TodoAllows(session.Context, "List"),
                "Language" or "Translation" => LocalizationAdmin.Allows(session.Context, "Language", "List") &&
                    LocalizationAdmin.Allows(session.Context, key, "List"),
                _ => assignment is { } mode && AccessAssignments.Allows(session.Context, mode, "List")
            };
            if (session.Context is { } current && allowed)
                ShowPage(workspace.OpenPurchasing(key, current.Binding, null, singleton: true), T(key));
            return;
        }
        var kind = PageContent.DocumentKind(key, "List");
        if (kind != null || key == "PurchaseInventory")
        {
            if (session.Context is not { } context) return;
            bool permitted = kind is { } documentKind ? PurchasingDocuments.Allows(context, documentKind, "List") :
                PurchasingReads.CanReadInventory(context) || PurchasingReads.CanReadDashboard(context);
            if (permitted) ShowPage(workspace.OpenPurchasing(key, context.Binding, null, singleton: true), T(key));
        }
        else if (PageContent.WarehousePageKind(key, "List") is { } warehouseKind)
        {
            if (session.Context is { } context && WarehouseDocuments.Allows(context, warehouseKind, "List"))
                ShowPage(workspace.OpenPurchasing(key, context.Binding, null, singleton: true), T(key));
        }
        else if (MasterDefinitions.All.FirstOrDefault(definition => definition.Key == key) is { } master)
        {
            var context = session.Context;
            if (context == null || !master.CanList(context)) return;
            var page = workspace.Open(key, 0);
            page.Owner ??= context.Binding;
            if (ReferenceEquals(page.Owner, context.Binding)) ShowPage(page, T("MasterPage" + key));
        }
        else if (key == "New") OpenDocument(null);
        else ShowPage(workspace.Open(key, 0), T(key));
    }

    private void OpenDocument(int? id)
    {
        ShowPage(workspace.Open("Document", id), id.HasValue ? T("Document", id.Value) : T("Draft", ++draftNumber));
    }

    private void OpenPurchase(PurchaseKind kind, string? id, string? sourceOrderHint = null)
    {
        var context = session.Context;
        if (context == null || !PurchasingDocuments.Allows(context, kind, "Retrieve") ||
            (id == null && (!PurchasingDocuments.Allows(context, kind, "Create") || context.Warehouses.Count == 0))) return;
        var key = PageContent.DocumentPage(kind, "Editor");
        var page = workspace.OpenPurchasing(key, context.Binding, id, singleton: false);
        ShowPage(page, id == null ? T("PurchaseDraftTab", T(key), ++draftNumber) : T(key), sourceOrderHint);
    }

    private async void PurchaseChanged(PurchaseKind kind)
    {
        if (disposing) return;
        if (kind is PurchaseKind.Receipt or PurchaseKind.Delivery) InvalidateReturnSources();
        var lists = pages.Values.Select(entry => entry.Content.View).OfType<PurchaseBrowseView>()
            .Where(list => list.Kind == kind || list.Kind == null && kind != PurchaseKind.Order).ToArray();
        await Task.WhenAll(lists.Select(list => list.RefreshAsync()));
    }

    private void OpenWarehouse(WarehouseKind kind, string? id)
    {
        if (session.Context is not { } context || !WarehouseDocuments.Allows(context, kind, "Retrieve") ||
            id == null && !WarehouseBrowseView.CanCreate(context, kind)) return;
        string key = kind + "Editor";
        var page = workspace.OpenPurchasing(key, context.Binding, id, singleton: false);
        ShowPage(page, id == null ? T("PurchaseDraftTab", T(key), ++draftNumber) : T(key));
    }

    private async void WarehouseChanged(WarehouseKind kind, bool stock)
    {
        if (disposing) return;
        if (kind == WarehouseKind.CommercialReturn && stock) InvalidateReturnSources();
        var views = pages.Values.Select(entry => entry.Content.View).ToArray();
        var refreshes = views.OfType<WarehouseBrowseView>().Where(list => list.Kind == kind)
            .Select(list => list.RefreshAsync());
        if (stock)
            refreshes = refreshes.Concat(views.OfType<PurchaseBrowseView>().Where(list => list.Kind == null)
                .Select(list => list.RefreshAsync()));
        await Task.WhenAll(refreshes);
    }

    private void InvalidateReturnSources()
    {
        foreach (var editor in pages.Values.Select(entry => entry.Content.View).OfType<WarehouseEditorView>().ToArray())
            editor.InvalidateSource();
    }

    private void PurchaseOrderChanged(PageSession origin, PurchaseKind kind, string orderId)
    {
        if (disposing) return;
        foreach (var entry in pages)
            if (!ReferenceEquals(entry.Key, origin) && ReferenceEquals(entry.Key.Owner, origin.Owner) &&
                entry.Value.Content.View is PurchaseEditorView editor && editor.Kind.ParentOrder() == kind.ParentOrder())
                editor.InvalidateDependency(orderId);
    }

    private void ShowPage(PageSession page, string caption, string? sourceOrderHint = null)
    {
        if (!pages.TryGetValue(page, out var entry))
        {
            var scope = scopes.CreateScope();
            try
            {
                var content = scope.ServiceProvider.GetRequiredService<PageContent>();
                content.Initialize(page, caption, id => OpenDocument(id), () => Resolve(new[] { page }),
                    SaveActive, (_, _) => Changed(page), OpenPurchase, PurchaseChanged,
                    (kind, orderId) => PurchaseOrderChanged(page, kind, orderId), sourceOrderHint,
                    OpenWarehouse, WarehouseChanged);
                entry = (scope, content);
                pages.Add(page, entry);
                content.RefreshState(page);
                tabs.Pages.Add(content.Tab);
            }
            catch
            {
                pages.Remove(page);
                workspace.Close(page);
                scope.Dispose();
                throw;
            }
        }
        if (entry.Content.View is PurchaseEditorView purchasing) purchasing.ProjectPurchaseLink();
        if (entry.Content.View is WarehouseEditorView warehouse) warehouse.ProjectLink();
        tabs.SelectedPage = entry.Content.Tab;
        UpdateCommands();
    }

    private void Changed(PageSession page)
    {
        if (disposing || !pages.TryGetValue(page, out var entry)) return;
        if (entry.Content.View is PurchaseEditorView purchasing && page.PurchaseId == null &&
            page.LinkedPurchaseId == null && purchasing.DocumentId is { } purchaseId)
        {
            workspace.PromotePurchase(page, purchaseId);
            purchasing.ProjectPurchaseLink();
        }
        if (entry.Content.View is WarehouseEditorView warehouse && page.PurchaseId == null &&
            page.LinkedPurchaseId == null && warehouse.DocumentId is { } warehouseId)
        {
            workspace.PromotePurchase(page, warehouseId);
            warehouse.ProjectLink();
        }
        if (entry.Content.View is DocumentView document && document.DocumentId is int id && !document.IsDirty)
        {
            if (page.Id == null && !workspace.Promote(page, id))
            {
                page.Suspended = true;
                status.Text = T("Conflict");
            }
            foreach (var list in pages.Values.Select(p => p.Content.View).OfType<RecordList>())
                list.Reload(list.Current ?? id);
        }
        entry.Content.RefreshState(page);
        UpdateCommands();
    }

    private void UpdateCommands()
    {
        if (disposing) return;
        save.Enabled = Active?.CanSave == true;
        close.Enabled = Active != null;
        var trial = Active != null && pages.TryGetValue(Active, out var entry)
            ? entry.Content.View as BindingPreviewView
            : null;
        SetRibbonLoadCommand(trial?.LoadRibbonCommand);
        var state = Active?.Blocked == true ? "Blocked" : Active?.IsDirty == true ? "Dirty" : "Ready";
        var caption = tabs.SelectedPage?.Text ?? T("Home");
        status.Text = Active?.Owner != null ? T("MasterStatus", caption, T(state))
            : T("Status", caption, T(state), T("Notice"));
    }

    private void SetRibbonLoadCommand(KryptonCommand? command)
    {
        if (bindingLoad.KryptonCommand == command) return;
        var previous = bindingLoad.KryptonCommand;
        // Krypton uses the bound command image in place of the button image.
        if (command != null) command.ImageSmall = bindingLoad.ImageSmall;
        bindingLoad.KryptonCommand = command;
        bindingLoad.Enabled = command != null;
        if (previous != null) previous.ImageSmall = null;
    }

    private async void NewActive()
    {
        var view = Active != null && pages.TryGetValue(Active, out var entry) ? entry.Content.View : null;
        switch (view)
        {
            case PurchasingMasterView master: await master.NewRecordAsync(); break;
            case PurchaseBrowseView browse: browse.RequestNew(); break;
            case PurchaseEditorView purchase: OpenPurchase(purchase.Kind, null); break;
            case WarehouseBrowseView browse: browse.RequestNew(); break;
            case WarehouseEditorView warehouse: OpenWarehouse(warehouse.Kind, null); break;
            default: Open("New"); break;
        }
    }

    private async void SaveActive()
    {
        if (Active is { CanSave: true } page) await page.SaveAsync();
    }

    private CloseChoice PromptClose(PageSession[] dirty)
    {
        using var prompt = new CloseDialog(string.Join(Environment.NewLine, dirty.Select(p => pages[p].Content.Tab.Text)));
        return prompt.Ask(this);
    }

    private void ActivatePage(PageSession page) => tabs.SelectedPage = pages[page].Content.Tab;

    private async void ApplyUpdate()
    {
        if (updater == null || applyingUpdate || resolvingClose || disposing) return;
        applyingUpdate = true;
        try
        {
            var release = UpdateProgressDialog.Run<ClientRelease>(this, T("UpdateChecking"), updater.CheckAsync);
            if (release == null)
            {
                status.Text = T("UpdateUnavailable");
                return;
            }
            var consent = string.Format(T("UpdateConsent"), release.Version, release.BackendRevision.Substring(0, 12));
            if (KryptonMessageBox.Show(this, consent, T("UpdateTitle"), KryptonMessageBoxButtons.OKCancel,
                KryptonMessageBoxIcon.Question) != DialogResult.OK) return;

            var blocked = workspace.Pages.FirstOrDefault(page => page.Blocked);
            if (blocked != null)
            {
                ShowCloseBlocker(blocked);
                status.Text = T("UpdateBlocked");
                return;
            }
            // Discard only takes effect if the final close succeeds.
            var failed = await CloseGuard.ResolveAsync(workspace.Pages, PromptClose, ActivatePage, SaveBeforeUpdateAsync);
            if (!ShowCloseBlocker(failed)) return;

            UpdateProgressDialog.Run<ClientRelease>(this, T("UpdatePreparing"), async token =>
            {
                await updater.PrepareAsync(release, token).ConfigureAwait(false);
                return release;
            });
            updateExit = true;
            Close();
        }
        catch (OperationCanceledException)
        {
            status.Text = T("UpdateCancelled");
        }
        catch (Exception)
        {
            status.Text = T("UpdateFailed");
        }
        finally
        {
            updateExit = applyingUpdate = false;
        }
    }

    private async Task<bool> SaveBeforeUpdateAsync(PageSession page)
    {
        // Immediate validation can still focus the input. Freeze the shell only while the save is pending.
        var save = page.SaveAsync();
        if (save.IsCompleted) return await save;
        Enabled = false;
        try { return await save; }
        finally { if (!disposing) Enabled = true; }
    }

    private bool Resolve(IEnumerable<PageSession> targets) => ShowCloseBlocker(CloseGuard.Resolve(targets, PromptClose, ActivatePage));

    private async Task<bool> ResolveAsync(IEnumerable<PageSession> targets) =>
        ShowCloseBlocker(await CloseGuard.ResolveAsync(targets, PromptClose, ActivatePage));

    private bool ShowCloseBlocker(PageSession? failed)
    {
        if (failed == null) return true;
        if (disposing || !pages.ContainsKey(failed)) return false;
        ActivatePage(failed);
        UpdateCommands();
        return false;
    }

    private async void CloseTab(PageSession? page)
    {
        if (disposing || resolvingClose || applyingUpdate || page == null || !pages.ContainsKey(page)) return;
        resolvingClose = true;
        try
        {
            if (!await ResolveAsync(new[] { page }) || disposing || !pages.ContainsKey(page)) return;
            Release(page);
            UpdateCommands();
        }
        finally { resolvingClose = false; }
    }

    private void Release(PageSession page)
    {
        var entry = pages[page];
        if (entry.Content.View is BindingPreviewView trial && bindingLoad.KryptonCommand == trial.LoadRibbonCommand)
            SetRibbonLoadCommand(null);
        pages.Remove(page);
        workspace.Close(page);
        tabs.Pages.Remove(entry.Content.Tab);
        entry.Scope.Dispose();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.N: NewActive(); return true;
            case Keys.Control | Keys.S: SaveActive(); return true;
            case Keys.Control | Keys.W:
            case Keys.Control | Keys.F4: CloseTab(Active); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    protected override async void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel || disposing) return;
        if (applyingUpdate)
        {
            e.Cancel = true;
            if (!updateExit) return;
            if (!ShowCloseBlocker(workspace.Pages.FirstOrDefault(page => page.Blocked)))
            {
                status.Text = T("UpdateBlocked");
                return;
            }
            try
            {
                SaveLayout(false);
                updater!.LaunchPrepared();
                e.Cancel = false;
            }
            catch (Exception) { status.Text = T("UpdateFailed"); }
            return;
        }
        e.Cancel = true;
        if (resolvingClose) return;
        resolvingClose = true;
        bool closeAgain = false;
        try
        {
            var resolution = ResolveAsync(workspace.Pages);
            if (resolution.IsCompleted)
            {
                e.Cancel = !await resolution;
                if (!e.Cancel) SaveLayout(false);
            }
            else closeAgain = await resolution;
        }
        finally { resolvingClose = false; }
        if (closeAgain && !disposing) Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !this.disposing)
        {
            this.disposing = true;
            foreach (var page in workspace.Pages.ToArray()) Release(page);
            workspace.Dispose();
            navigation?.Dispose();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            ribbonImages?.Dispose();
            ribbonImages = null;
        }
    }
}
