using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;
using static MyWHMS.WinForms.Views.WarehouseBrowseView;
using Operation = MyWHMS.WinForms.ViewModels.Operation;

namespace MyWHMS.WinForms.Views;

internal sealed class AccessAssignmentView : AppUserControl, IAsyncEditor
{
    private readonly PageSession page;
    private readonly AssignmentKind kind;
    private readonly SessionBinding binding;
    private readonly IClientSession session;
    private readonly AccessAssignments api;
    private readonly IPurchasingMasterApi masters;
    private readonly KryptonButton choose = Button("MasterChoose");
    private readonly KryptonButton allow = Button("AdminAllow");
    private readonly KryptonButton deny = Button("AdminDeny");
    private readonly KryptonButton clear = Button("AdminDefault");
    private readonly KryptonButton save = Button("Save");
    private readonly KryptonButton reload = Button("Refresh");
    private readonly KryptonButton inspect = Button("OutputInspect");
    private readonly KryptonLabel account = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly KryptonWrapLabel status = new() { Dock = DockStyle.Fill };
    private readonly KryptonTextBox search = new() { Dock = DockStyle.Fill, MaxLength = 100, AccessibleName = T("Search") };
    private readonly KryptonListView rows = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observed;
    private LookupItem? target;
    private AssignmentSnapshot? snapshot;
    private Dictionary<string, bool>? draft;
    private Dictionary<string, bool>? pending;
    private bool busy;

    internal AccessAssignmentView(PageSession page, AssignmentKind kind, SessionBinding binding, IClientSession session,
        AccessAssignments api, IPurchasingMasterApi masters)
    {
        this.page = page;
        this.kind = kind;
        this.binding = binding;
        this.session = session;
        this.api = api;
        this.masters = masters;
        rows.Columns.Add(T(kind == AssignmentKind.UserRole ? "MasterPageRole" : "AdminPermission"), 360);
        rows.Columns.Add(T("PurchaseState"), 160);
        if (kind == AssignmentKind.UserPermission) rows.Columns.Add(T("AdminInherited"), 160);
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(Strip(choose, account, reload), 0, 0);
        layout.Controls.Add(search, 0, 1);
        layout.Controls.Add(rows, 0, 2);
        var edits = kind == AssignmentKind.UserPermission ? Strip(allow, deny, clear, save, inspect) : Strip(allow, clear, save, inspect);
        layout.Controls.Add(edits, 0, 3);
        layout.Controls.Add(status, 0, 4);
        Controls.Add(layout);
        choose.Click += async (_, _) => await ChooseAsync();
        reload.Click += async (_, _) => { if (target is { } selected && await ResolveAsync()) await LoadAsync(selected); };
        allow.Click += (_, _) => Edit(true);
        deny.Click += (_, _) => Edit(false);
        clear.Click += (_, _) => Edit(null);
        save.Click += async (_, _) => await TrySaveAsync();
        inspect.Click += async (_, _) => await InspectAsync();
        search.TextChanged += (_, _) => Render();
        rows.SelectedIndexChanged += (_, _) => Project();
        Project();
    }

    internal event EventHandler? Changed;
    public bool IsDirty => snapshot != null && draft != null && !AccessAssignments.Same(snapshot.Current, draft);
    public bool BlocksClose => pending != null || page.Operation == Operation.InFlight;
    public bool CanSave => IsDirty && Editable;
    private bool Editable => Current(Context) && !busy && !BlocksClose && snapshot != null &&
        AccessAssignments.Allows(Context, kind, "Update");
    private MasterDefinition Definition => kind == AssignmentKind.RolePermission ? MasterDefinitions.Role : MasterDefinitions.User;
    private SessionContext? Context => session.Context is { } context && ReferenceEquals(context.Binding, binding) &&
        AccessAssignments.Allows(context, kind, "List") && Definition.CanList(context) ? context : null;
    private bool Current(SessionContext? context) => context != null && !IsDisposed && IsHandleCreated &&
        !page.Lifetime.IsCancellationRequested && ReferenceEquals(observed, context) && ReferenceEquals(Context, context);
    private string? Selected => rows.SelectedItems.Count == 1 ? rows.SelectedItems[0].Tag as string : null;

    private async Task ChooseAsync()
    {
        if (!await ResolveAsync() || Context is not { } context || !Current(context)) return;
        using var dialog = new MasterLookupDialog(Definition, session, context, masters, page.Lifetime);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK && Current(context) && dialog.Selection is { } selection)
            await LoadAsync(selection);
    }

    private async Task<bool> ResolveAsync()
    {
        if (busy || BlocksClose || !Current(Context)) return false;
        if (!IsDirty) return true;
        using var dialog = new CloseDialog(T(kind.ToString()));
        return dialog.Ask(FindForm()) switch
        {
            CloseChoice.Discard => true,
            CloseChoice.Save => await TrySaveAsync(),
            _ => false
        };
    }

    private Task LoadAsync(LookupItem selection) => RunAsync(async context =>
    {
        var result = await api.BrowseAsync(context, kind, selection.Id, page.Lifetime);
        if (!Current(context)) return;
        target = selection;
        snapshot = result;
        draft = new Dictionary<string, bool>(result.Current, StringComparer.OrdinalIgnoreCase);
        Render();
    });

    private void Edit(bool? granted)
    {
        if (!Editable || Selected is not { } key || draft == null) return;
        if (granted is bool value) draft[key] = value;
        else draft.Remove(key);
        Render();
    }

    public async Task<bool> TrySaveAsync()
    {
        if (!CanSave || target == null || snapshot == null || draft == null) return !IsDirty;
        int id = target.Id;
        var original = snapshot.Current;
        var proposed = new Dictionary<string, bool>(draft, StringComparer.OrdinalIgnoreCase);
        bool accepted = false;
        await RunAsync(async context =>
        {
            pending = proposed;
            page.Operation = Operation.InFlight;
            Project();
            try
            {
                await api.SaveAsync(context, kind, id, original, proposed, page.Lifetime);
                Finish(proposed);
                accepted = true;
                if (Current(context)) status.Text = T("MasterSavedServer");
            }
            catch (SupportOutcomeUnknownException)
            {
                page.Operation = Operation.OutcomeUnknown;
                if (Current(context)) status.Text = T("PersonalUnknown");
            }
            catch
            {
                pending = null;
                page.Operation = Operation.None;
                throw;
            }
        });
        return accepted;
    }

    private Task InspectAsync() => RunAsync(async context =>
    {
        if (target == null || pending == null) return;
        var actual = await api.ReadAsync(context, kind, target.Id, page.Lifetime);
        if (!Current(context)) return;
        if (AccessAssignments.Same(actual, pending)) Finish(actual);
        status.Text = T(BlocksClose ? "PersonalUnknown" : "PersonalCurrentMatch");
    }, allowPending: true);

    private void Finish(Dictionary<string, bool> actual)
    {
        if (snapshot != null) snapshot.Current = actual;
        draft = new Dictionary<string, bool>(actual, StringComparer.OrdinalIgnoreCase);
        pending = null;
        page.Operation = Operation.Resolved;
        if (Current(Context)) Render();
    }

    private void Render()
    {
        string? selected = Selected;
        rows.BeginUpdate();
        try
        {
            rows.Items.Clear();
            if (!Current(Context) || snapshot == null || draft == null) return;
            string filter = search.Text.Trim();
            foreach (var pair in snapshot.Labels.OrderBy(pair => pair.Value, StringComparer.CurrentCultureIgnoreCase))
            {
                if (pair.Value.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                string state = draft.TryGetValue(pair.Key, out bool granted) ? granted ? "AdminAllow" : "AdminDeny" : "AdminDefault";
                var item = new ListViewItem([pair.Value, T(state), snapshot.Inherited.Contains(pair.Key) ? T("AdminAllow") : "—"])
                {
                    Tag = pair.Key
                };
                rows.Items.Add(item);
                item.Selected = string.Equals(selected, pair.Key, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally { rows.EndUpdate(); Project(); }
    }

    private async Task RunAsync(Func<SessionContext, Task> action, bool allowPending = false)
    {
        if (busy || !Current(Context) || BlocksClose && !allowPending) return;
        var context = Context!;
        busy = true;
        status.Text = T("MasterLoading");
        Project();
        try
        {
            await action(context);
            if (Current(context) && status.Text == T("MasterLoading")) status.Text = "";
        }
        catch (BackendException error) { if (Current(context)) status.Text = T("Session" + error.Failure); }
        catch (OperationCanceledException) when (page.Lifetime.IsCancellationRequested) { }
        finally
        {
            busy = false;
            if (!IsDisposed) Project();
        }
    }

    private void Project()
    {
        bool ready = Current(Context);
        bool idle = ready && !busy && !BlocksClose;
        account.Text = ready && target is { } selected ? MasterListPane.Caption(selected) : T("AdminChooseTarget");
        choose.Enabled = idle;
        reload.Enabled = idle && target != null;
        search.Enabled = ready && snapshot != null;
        rows.Visible = ready;
        allow.Enabled = deny.Enabled = clear.Enabled = Editable && Selected != null;
        save.Enabled = CanSave;
        inspect.Enabled = ready && !busy && BlocksClose;
        if (!ready) status.Text = T(BlocksClose ? "PersonalUnknown" : "MasterSessionRequired");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, page.Lifetime);
        session.StateChanged += SessionChanged;
        SessionChanged(this, EventArgs.Empty);
    }

    private void SessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(() =>
    {
        if (ReferenceEquals(Context, observed)) return;
        observed = Context;
        Render();
        status.Text = T(BlocksClose ? "PersonalUnknown" : Context == null ? "MasterSessionRequired" : "AdminRefresh");
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        observed = null;
        base.OnHandleDestroyed(e);
    }
}
