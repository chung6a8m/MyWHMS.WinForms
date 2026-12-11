using System;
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

internal sealed class PersonalTodoView : AppUserControl, IAsyncEditor
{
    private const int PageSize = 25;
    private readonly PageSession page;
    private readonly SessionBinding binding;
    private readonly IClientSession session;
    private readonly PersonalApi api;
    private readonly KryptonListView lists = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
    private readonly KryptonTextBox title = new() { Name = "todoTitle", Dock = DockStyle.Fill, MaxLength = 200, AccessibleName = T("MasterFieldName") };
    private readonly KryptonTextBox description = new()
    {
        Dock = DockStyle.Fill, MaxLength = 2000, Multiline = true, Height = 52, AccessibleName = T("MasterFieldDescription")
    };
    private readonly KryptonDataGridView items = new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false
    };
    private readonly KryptonTableLayoutPanel editor = new() { Dock = DockStyle.Fill, ColumnCount = 1 };
    private readonly KryptonButton create = Button("New");
    private readonly KryptonButton open = Button("PurchaseOpen");
    private readonly KryptonButton reload = Button("Refresh");
    private readonly KryptonButton previous = Button("MasterPrevious");
    private readonly KryptonButton next = Button("MasterNext");
    private readonly KryptonButton save = Button("Save");
    private readonly KryptonButton remove = Button("MasterDelete");
    private readonly KryptonButton addItem = Button("TodoAddItem");
    private readonly KryptonButton removeItem = Button("TodoRemoveItem");
    private readonly KryptonButton excel = Button("MasterExport");
    private readonly KryptonButton detailExcel = Button("OutputDetailExcel");
    private readonly KryptonButton inspect = Button("OutputInspect");
    private readonly KryptonWrapLabel status = new() { Dock = DockStyle.Fill };
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observed;
    private TodoIdentity? saved;
    private TodoInput? pendingSave;
    private TodoIdentity? pendingDelete;
    private bool busy;
    private bool loading;
    private bool dirty;
    private bool editing;
    private int offset;
    private int total;

    internal PersonalTodoView(PageSession page, SessionBinding binding, IClientSession session, PersonalApi api)
    {
        this.page = page;
        this.binding = binding;
        this.session = session;
        this.api = api;
        lists.Columns.Add(T("MasterFieldName"), 180);
        lists.Columns.Add(T("TodoCompleted"), 95);
        items.Columns.Add(new KryptonDataGridViewTextBoxColumn
        {
            HeaderText = T("MasterFieldName"), MaxInputLength = 200, SortMode = DataGridViewColumnSortMode.NotSortable
        });
        items.Columns.Add(new KryptonDataGridViewTextBoxColumn
        {
            HeaderText = T("MasterFieldDescription"), MaxInputLength = 2000, SortMode = DataGridViewColumnSortMode.NotSortable
        });
        items.Columns.Add(new KryptonDataGridViewCheckBoxColumn { HeaderText = T("TodoCompleted"), FillWeight = 65 });
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(6) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(Strip(create, open, reload, excel), 0, 0);
        layout.Controls.Add(Strip(save, remove, detailExcel, inspect), 1, 0);
        layout.Controls.Add(lists, 0, 1);
        layout.Controls.Add(editor, 1, 1);
        layout.Controls.Add(Strip(previous, next), 0, 2);
        layout.Controls.Add(Strip(addItem, removeItem), 1, 2);
        layout.Controls.Add(status, 0, 3);
        layout.SetColumnSpan(status, 2);
        for (int index = 0; index < 4; index++) editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        editor.Controls.Add(new KryptonLabel { Text = T("MasterFieldName") }, 0, 0);
        editor.Controls.Add(title, 0, 1);
        editor.Controls.Add(new KryptonLabel { Text = T("MasterFieldDescription") }, 0, 2);
        editor.Controls.Add(description, 0, 3);
        editor.Controls.Add(items, 0, 4);
        Controls.Add(layout);

        title.TextChanged += (_, _) => MarkDirty();
        description.TextChanged += (_, _) => MarkDirty();
        items.CellValueChanged += (_, e) => { if (e.RowIndex >= 0) MarkDirty(); };
        items.CurrentCellDirtyStateChanged += (_, _) => { if (items.IsCurrentCellDirty) MarkDirty(); };
        items.CellBeginEdit += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        items.CellEndEdit += (_, _) => { if (!loading) Project(); };
        items.SelectionChanged += (_, _) => { if (!loading) removeItem.Enabled = Editable && items.CurrentRow != null; };
        addItem.Click += (_, _) =>
        {
            if (!Editable || items.Rows.Count >= 200) return;
            var row = items.Rows[items.Rows.Add("", "", false)];
            items.CurrentCell = row.Cells[0];
            MarkDirty();
            items.Focus();
            items.BeginEdit(true);
        };
        removeItem.Click += (_, _) =>
        {
            if (!Editable || items.CurrentRow is not { } row) return;
            items.CancelEdit();
            items.Rows.Remove(row);
            MarkDirty();
        };
        lists.SelectedIndexChanged += (_, _) => Project();
        create.Click += async (_, _) => { if (await ResolveDraftAsync() && Current(Context)) Apply(null, isNew: true); };
        open.Click += async (_, _) => await OpenAsync();
        reload.Click += async (_, _) => await RunAsync(context => ListAsync(context, 0));
        lists.ItemActivate += async (_, _) => await OpenAsync();
        previous.Click += async (_, _) => await RunAsync(context => ListAsync(context, Math.Max(0, offset - PageSize)));
        next.Click += async (_, _) => await RunAsync(context => ListAsync(context, offset + PageSize));
        save.Click += async (_, _) => await TrySaveAsync();
        remove.Click += async (_, _) => await DeleteAsync();
        excel.Click += async (_, _) => await ExportAsync(false);
        detailExcel.Click += async (_, _) => await ExportAsync(true);
        inspect.Click += async (_, _) => await InspectAsync();
        Project();
    }

    internal event EventHandler? Changed;
    public bool IsDirty => dirty || items.IsCurrentCellDirty;
    public bool BlocksClose => pendingSave != null || pendingDelete != null || page.Operation == Operation.InFlight;
    public bool CanSave => IsDirty && Editable;
    private bool CanShowEditor => Current(Context) && editing &&
        PersonalApi.TodoAllows(Context, saved == null ? "Create" : "Retrieve");
    private bool Editable => CanShowEditor && !busy && !BlocksClose &&
        PersonalApi.TodoAllows(Context, saved == null ? "Create" : "Update");
    private SessionContext? Context => session.Context is { } context && ReferenceEquals(binding, context.Binding) &&
        PersonalApi.TodoAllows(context, "List") ? context : null;
    private bool Current(SessionContext? context) => context != null && !IsDisposed && IsHandleCreated &&
        !page.Lifetime.IsCancellationRequested && ReferenceEquals(observed, context) && ReferenceEquals(context, Context);
    private TodoSummary? Selected => lists.SelectedItems.Count == 1 ? lists.SelectedItems[0].Tag as TodoSummary : null;

    private async Task OpenAsync()
    {
        if (Selected is not { } chosen || !await ResolveDraftAsync()) return;
        await RunAsync(async context =>
        {
            var result = await api.TodoAsync(context, chosen.Id, page.Lifetime);
            if (Current(context)) Apply(result);
        });
    }

    private async Task<bool> ResolveDraftAsync()
    {
        if (busy || BlocksClose || !Current(Context)) return false;
        if (!IsDirty) return true;
        using var dialog = new CloseDialog(T("PersonalTodo"));
        return dialog.Ask(FindForm()) switch
        {
            CloseChoice.Discard => true,
            CloseChoice.Save => await TrySaveAsync(),
            _ => false
        };
    }

    public async Task<bool> TrySaveAsync()
    {
        if (!CanSave || !items.EndEdit()) return !IsDirty;
        var input = new TodoInput(saved?.Id, saved?.Revision, title.Text, description.Text,
            items.Rows.Cast<DataGridViewRow>().Select(row => new TodoItem
            {
                Name = row.Cells[0].Value as string, Description = row.Cells[1].Value as string,
                Completed = row.Cells[2].Value is true
            }).ToArray());
        bool accepted = false;
        await RunAsync(async context =>
        {
            pendingSave = input;
            await SubmitAsync(context, async () =>
            {
                var result = await api.SaveTodoAsync(context, input, page.Lifetime);
                Apply(new TodoDetails { Id = result.Id, Revision = result.Revision, Name = input.Name,
                    Description = input.Description, Items = input.Items });
                accepted = true;
            });
            if (accepted && Current(context)) await ListAsync(context, 0);
        });
        return accepted;
    }

    private Task DeleteAsync() => saved is { } identity && !IsDirty ? RunAsync(async context =>
    {
        if (KryptonMessageBox.Show(FindForm(), T("TodoConfirmDelete", title.Text), T("MasterDelete"),
            KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Warning, KryptonMessageBoxDefaultButton.Button2)
            != DialogResult.Yes || !Current(context)) return;
        pendingDelete = identity;
        await SubmitAsync(context, async () =>
        {
            await api.DeleteTodoAsync(context, identity.Id, identity.Revision, page.Lifetime);
            Apply(null);
        });
        if (pendingDelete == null && Current(context)) await ListAsync(context, 0);
    }) : Task.CompletedTask;

    private async Task SubmitAsync(SessionContext context, Func<Task> send)
    {
        page.Operation = Operation.InFlight;
        Project();
        try
        {
            await send();
            Finish();
            if (Current(context)) status.Text = T("MasterSavedServer");
        }
        catch (SupportOutcomeUnknownException)
        {
            page.Operation = Operation.OutcomeUnknown;
            if (Current(context)) status.Text = T("PersonalUnknown");
        }
        catch
        {
            Finish();
            throw;
        }
    }

    private Task InspectAsync() => RunAsync(async context =>
    {
        if (pendingDelete is { } deleted)
        {
            try { await api.TodoAsync(context, deleted.Id, page.Lifetime); }
            catch (BackendException error) when (error.Code == "TodoUnavailable" && Current(context))
            {
                Apply(null);
                Finish();
            }
        }
        else if (pendingSave is { Id: { } id } submitted)
        {
            var result = await api.TodoAsync(context, id, page.Lifetime);
            if (Current(context) && PurchasingFormat.Identity(result.Revision) > PurchasingFormat.Identity(submitted.Revision) &&
                submitted.Matches(result))
            {
                Apply(result);
                Finish();
            }
        }
        if (!Current(context)) return;
        status.Text = T(BlocksClose ? "PersonalUnknown" : "PersonalCurrentMatch");
        if (!BlocksClose) await ListAsync(context, 0);
    }, allowPending: true);

    private void Finish()
    {
        pendingSave = null;
        pendingDelete = null;
        page.Operation = Operation.Resolved;
    }

    private Task ExportAsync(bool detail) => RunAsync(async context =>
    {
        string? id = detail ? saved?.Id : null;
        if (detail && id == null) return;
        var file = await api.ExportTodoAsync(context, id, page.Lifetime);
        if (await FileOutput.SaveAsync(FindForm(), file, () => Current(context), page.Lifetime))
            status.Text = T("MasterExportSaved");
    });

    private async Task ListAsync(SessionContext context, int start)
    {
        var result = await api.ListTodosAsync(context, start, PageSize, page.Lifetime);
        if (!Current(context)) return;
        lists.Items.Clear();
        lists.Items.AddRange(result.Entities!.Select(row => new ListViewItem([row.Name,
            T("TodoProgress", row.CompletedCount, row.ItemCount)]) { Tag = row }).ToArray());
        offset = start;
        total = result.TotalCount!.Value;
    }

    private void Apply(TodoDetails? row, bool isNew = false)
    {
        loading = true;
        editing = row != null || isNew;
        saved = row;
        title.Text = row?.Name ?? "";
        description.Text = row?.Description ?? "";
        items.Rows.Clear();
        if (row?.Items is { } rows)
            foreach (var item in rows) items.Rows.Add(item.Name ?? "", item.Description ?? "", item.Completed);
        dirty = isNew;
        loading = false;
        Project();
    }

    private void MarkDirty()
    {
        if (loading) return;
        dirty = true;
        Project();
    }

    private async Task RunAsync(Func<SessionContext, Task> action, bool allowPending = false)
    {
        if (busy || !Current(Context) || BlocksClose && !allowPending) return;
        var context = Context!;
        if (!items.EndEdit()) return;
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
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            if (Current(context)) status.Text = T("MasterExportFailed");
        }
        finally
        {
            busy = false;
            if (!IsDisposed) Project();
        }
        if (Current(Context) && !ReferenceEquals(context, Context) && !BlocksClose)
            await RunAsync(refreshed => ListAsync(refreshed, 0));
    }

    private void Project()
    {
        var context = Context;
        bool ready = Current(context);
        bool idle = ready && !busy && !BlocksClose;
        editor.Visible = CanShowEditor;
        title.ReadOnly = description.ReadOnly = !Editable;
        items.ReadOnly = !Editable;
        lists.Enabled = idle;
        create.Enabled = idle && PersonalApi.TodoAllows(context, "Create");
        open.Enabled = idle && Selected != null && PersonalApi.TodoAllows(context, "Retrieve");
        reload.Enabled = idle;
        previous.Enabled = idle && offset > 0;
        next.Enabled = idle && offset < total - PageSize;
        save.Enabled = CanSave;
        addItem.Enabled = Editable && items.Rows.Count < 200;
        removeItem.Enabled = Editable && items.CurrentRow != null;
        remove.Enabled = idle && saved != null && !IsDirty && PersonalApi.TodoAllows(context, "Delete");
        excel.Enabled = idle && PersonalApi.TodoAllows(context, "Export");
        detailExcel.Enabled = excel.Enabled && saved != null;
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

    private void SessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(async () =>
    {
        if (ReferenceEquals(observed, Context)) return;
        items.EndEdit();
        observed = Context;
        lists.Items.Clear();
        total = offset = 0;
        Project();
        if (BlocksClose) status.Text = T("PersonalUnknown");
        else if (Context != null) await RunAsync(context => ListAsync(context, 0));
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        observed = null;
        base.OnHandleDestroyed(e);
    }
}
