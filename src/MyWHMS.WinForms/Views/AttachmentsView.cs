using System;
using System.Drawing;
using System.Globalization;
using System.IO;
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

internal sealed class AttachmentsView : AppUserControl, IAsyncEditor
{
    private const int PageSize = 25;
    private readonly PageSession page;
    private readonly SessionBinding owner;
    private readonly IClientSession session;
    private readonly IAttachmentsApi api;
    private readonly KryptonComboBox kinds = new()
    {
        Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = T("OutputOwnerKind")
    };
    private readonly KryptonTextBox search = new() { Width = 180, MaxLength = 200, AccessibleName = T("MasterFieldNumber") };
    private readonly KryptonListView owners = new()
    {
        Name = "attachmentOwners", Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false
    };
    private readonly KryptonListView files = new()
    {
        Name = "attachmentFiles", Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false
    };
    private readonly KryptonButton find = Button("Search");
    private readonly KryptonButton open = Button("PurchaseOpen");
    private readonly KryptonButton previous = Button("MasterPrevious");
    private readonly KryptonButton next = Button("MasterNext");
    private readonly KryptonButton download = Button("OutputDownload");
    private readonly KryptonButton preview = Button("OutputPreview");
    private readonly KryptonButton upload = Button("OutputUpload");
    private readonly KryptonButton remove = Button("MasterDelete");
    private readonly KryptonButton inspect = Button("OutputInspect");
    private readonly KryptonWrapLabel status = new() { Dock = DockStyle.Fill };
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observed;
    private AttachmentKindAndId? selectedOwner;
    private AttachmentList? fileList;
    private KryptonForm? previewForm;
    private PendingChange? pending;
    private string? appliedSearch;
    private int offset;
    private bool more;
    private bool busy;

    internal AttachmentsView(PageSession page, SessionBinding owner, IClientSession session, IAttachmentsApi api)
    {
        this.page = page;
        this.owner = owner;
        this.session = session;
        this.api = api;
        foreach (AttachmentOwnerKind kind in Enum.GetValues(typeof(AttachmentOwnerKind))) kinds.Items.Add(new OwnerChoice(kind));
        kinds.SelectedIndex = 0;
        owners.Columns.Add(T("MasterFieldNumber"), 195);
        files.Columns.Add(T("MasterFieldName"), 220);
        files.Columns.Add(T("OutputFileSize"), 135);
        files.Columns.Add(T("OutputFileDate"), 200);
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(6) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var filters = Strip(kinds, search, find);
        layout.Controls.Add(filters, 0, 0);
        layout.SetColumnSpan(filters, 2);
        layout.Controls.Add(owners, 0, 1);
        layout.Controls.Add(files, 1, 1);
        layout.Controls.Add(Strip(open, previous, next), 0, 2);
        layout.Controls.Add(Strip(download, preview, upload, remove, inspect), 1, 2);
        layout.Controls.Add(status, 0, 3);
        layout.SetColumnSpan(status, 2);
        Controls.Add(layout);

        kinds.SelectedIndexChanged += async (_, _) => await FindAsync(0, search.Text.Trim());
        find.Click += async (_, _) => await FindAsync(0, search.Text.Trim());
        previous.Click += async (_, _) => await FindAsync(offset - PageSize, appliedSearch);
        next.Click += async (_, _) => await FindAsync(offset + PageSize, appliedSearch);
        open.Click += async (_, _) => await OpenAsync();
        owners.ItemActivate += async (_, _) => await OpenAsync();
        owners.SelectedIndexChanged += (_, _) =>
        {
            if (pending == null && selectedOwner != null && SelectedOwner?.Id != selectedOwner.Id) ClearList();
            Project();
        };
        files.SelectedIndexChanged += (_, _) => Project();
        download.Click += async (_, _) => await ReadFileAsync(showPreview: false);
        preview.Click += async (_, _) => await ReadFileAsync(showPreview: true);
        upload.Click += async (_, _) => await UploadAsync();
        remove.Click += async (_, _) => await RemoveAsync();
        inspect.Click += async (_, _) => await InspectAsync();
        Project();
    }

    internal event EventHandler? Changed;
    bool IAsyncEditor.IsDirty => false;
    bool IAsyncEditor.BlocksClose => pending != null || page.Operation == Operation.InFlight;
    bool IAsyncEditor.CanSave => false;
    Task<bool> IAsyncEditor.TrySaveAsync() => Task.FromResult(false);

    private SessionContext? Context => session.Context is { } context && ReferenceEquals(context.Binding, owner) &&
        AttachmentsApi.Allows(context, "Owners") && AttachmentsApi.Allows(context, "List") ? context : null;
    private AttachmentOwnerKind Kind => ((OwnerChoice)kinds.SelectedItem!).Kind;
    private AttachmentOwner? SelectedOwner => owners.SelectedItems.Count == 1 ? owners.SelectedItems[0].Tag as AttachmentOwner : null;
    private AttachmentInfo? SelectedFile => files.SelectedItems.Count == 1 ? files.SelectedItems[0].Tag as AttachmentInfo : null;
    private bool Current(SessionContext context) => !IsDisposed && IsHandleCreated && !page.Lifetime.IsCancellationRequested &&
        ReferenceEquals(Context, context) && ReferenceEquals(observed, context);

    private Task FindAsync(int start, string? text) => RunAsync(async context =>
    {
        ClearList();
        owners.Items.Clear();
        more = false;
        var result = await api.OwnersAsync(context, Kind, text, start, PageSize, page.Lifetime);
        if (!Current(context)) return;
        owners.Items.AddRange(result.Owners!.Select(row => new ListViewItem(row.Number) { Tag = row }).ToArray());
        offset = start;
        appliedSearch = text;
        more = result.HasMore == true;
        status.Text = owners.Items.Count == 0 ? T("MasterNoRows") : T("PurchaseRowRange", start + 1, start + owners.Items.Count);
    });

    private Task OpenAsync() => SelectedOwner is { } selected
        ? RunAsync(context => ReloadFilesAsync(context, new AttachmentKindAndId(Kind, selected.Id))) : Task.CompletedTask;

    private async Task ReloadFilesAsync(SessionContext context, AttachmentKindAndId key)
    {
        ClearList();
        var result = await api.ListAsync(context, key.Kind, key.Id, page.Lifetime);
        if (!Current(context)) return;
        selectedOwner = key;
        fileList = result;
        files.Items.AddRange(result.Files!.Select(row => new ListViewItem([row.Name,
            row.Size.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")), row.UploadedUtc]) { Tag = row }).ToArray());
        status.Text = T("OutputOwnerFiles", result.OwnerNumber!, result.Files!.Length);
    }

    private Task ReadFileAsync(bool showPreview) => SelectedFile is { } selected && fileList is { } list
        ? RunAsync(async context =>
        {
            var file = await api.DownloadAsync(context, list, selected, page.Lifetime);
            if (!Current(context)) return;
            if (showPreview) ShowPreview(context, file);
            else if (await FileOutput.SaveAsync(FindForm(), file, () => Current(context), page.Lifetime))
                status.Text = T("OutputFileSaved");
        }, allowPending: true) : Task.CompletedTask;

    private void ShowPreview(SessionContext context, BackendFile file)
    {
        if (file.MediaType is not ("image/jpeg" or "image/png") || !Current(context)) return;
        using var data = new MemoryStream(file.Content, writable: false);
        using var image = Image.FromStream(data, useEmbeddedColorManagement: false, validateImageData: true);
        using var form = new AppForm { Text = file.FileName, Width = 800, Height = 600,
            StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false };
        form.Controls.Add(new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = image });
        previewForm = form;
        try { form.ShowDialog(FindForm()); }
        finally { previewForm = null; }
    }

    private Task UploadAsync() => selectedOwner is { } key && fileList is { } list ? RunAsync(async context =>
    {
        using var picker = new OpenFileDialog { Filter = T("OutputAttachmentTypes"), RestoreDirectory = true };
        if (picker.ShowDialog(FindForm()) != DialogResult.OK || !Current(context)) return;
        var content = await FileOutput.ReadLocalAsync(picker.FileName, AttachmentsApi.MaxBytes, page.Lifetime);
        if (!Current(context)) return;
        string name = Path.GetFileName(picker.FileName);
        await ChangeAsync(context, new PendingChange(key, null, name, content),
            () => api.UploadAsync(context, key, list, name, content, page.Lifetime));
    }) : Task.CompletedTask;

    private Task RemoveAsync() => selectedOwner is { } key && fileList is { } list && SelectedFile is { } file
        ? RunAsync(async context =>
        {
            if (KryptonMessageBox.Show(FindForm(), T("OutputConfirmRemove", file.Name), T("MasterDelete"),
                KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Warning, KryptonMessageBoxDefaultButton.Button2)
                != DialogResult.Yes || !Current(context)) return;
            await ChangeAsync(context, new PendingChange(key, file.Id, file.Name, null),
                () => api.RemoveAsync(context, list, file, page.Lifetime));
        }) : Task.CompletedTask;

    private async Task ChangeAsync(SessionContext context, PendingChange change, Func<Task> send)
    {
        pending = change;
        page.Operation = Operation.InFlight;
        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            await send();
            ClearChange();
        }
        catch (SupportOutcomeUnknownException)
        {
            page.Operation = Operation.OutcomeUnknown;
            if (Current(context)) status.Text = T("OutputAttachmentUnknown");
            return;
        }
        catch
        {
            ClearChange();
            throw;
        }
        finally { Changed?.Invoke(this, EventArgs.Empty); }
        if (Current(context)) await ReloadFilesAsync(context, change.Owner);
    }

    private Task InspectAsync() => pending is { } change ? RunAsync(async context =>
    {
        await ReloadFilesAsync(context, change.Owner);
        if (!Current(context) || fileList == null) return;
        if (change.RemovedId is { } id && fileList.Files!.All(row => row.Id != id))
        {
            ClearChange();
            Changed?.Invoke(this, EventArgs.Empty);
            status.Text = T("OutputRemovalObserved");
        }
        else status.Text = T("OutputAttachmentUnknown");
    }, allowPending: true) : Task.CompletedTask;

    private void ClearChange()
    {
        pending = null;
        page.Operation = Operation.Resolved;
    }

    private async Task RunAsync(Func<SessionContext, Task> action, bool allowPending = false)
    {
        if (busy || (pending != null && !allowPending) || Context is not { } context || !Current(context)) return;
        busy = true;
        status.Text = T("MasterLoading");
        Project();
        try { await action(context); }
        catch (BackendException error) { if (Current(context)) status.Text = T("Session" + error.Failure); }
        catch (OperationCanceledException) when (page.Lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (Current(context)) status.Text = T("OutputFileFailed");
        }
        finally
        {
            busy = false;
            if (!IsDisposed) Project();
        }
        if (Context is { } refreshed && !ReferenceEquals(refreshed, context) && pending == null && !IsDisposed)
            await FindAsync(0, appliedSearch);
    }

    private void ClearList()
    {
        selectedOwner = null;
        fileList = null;
        files.Items.Clear();
    }

    private void Project()
    {
        var context = Context;
        bool ready = context != null && ReferenceEquals(context, observed);
        bool idle = ready && !busy;
        owners.Visible = files.Visible = ready;
        kinds.Enabled = search.Enabled = find.Enabled = idle && pending == null;
        owners.Enabled = kinds.Enabled;
        files.Enabled = idle;
        open.Enabled = owners.Enabled && SelectedOwner != null;
        previous.Enabled = owners.Enabled && offset > 0;
        next.Enabled = owners.Enabled && more && offset <= int.MaxValue - 2 * PageSize;
        download.Enabled = idle && SelectedFile != null && AttachmentsApi.Allows(context, "Download");
        preview.Enabled = download.Enabled && SelectedFile?.MediaType is "image/png" or "image/jpeg";
        upload.Enabled = kinds.Enabled && fileList != null && AttachmentsApi.Allows(context, "Upload");
        remove.Enabled = kinds.Enabled && SelectedFile != null && AttachmentsApi.Allows(context, "Remove");
        inspect.Enabled = idle && pending != null;
        if (!ready) status.Text = pending == null ? T("MasterSessionRequired") :
            T("MasterSessionRequired") + " " + T("OutputAttachmentUnknown");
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
        observed = Context;
        previewForm?.Close();
        ClearList();
        owners.Items.Clear();
        offset = 0;
        more = false;
        Project();
        if (Context != null && pending == null) await FindAsync(0, appliedSearch);
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        observed = null;
        previewForm?.Close();
        base.OnHandleDestroyed(e);
    }

    private sealed class OwnerChoice(AttachmentOwnerKind kind)
    {
        internal AttachmentOwnerKind Kind { get; } = kind;
        public override string ToString() => T(Kind + "List");
    }

    private sealed class PendingChange(AttachmentKindAndId owner, Guid? removedId, string name, byte[]? content)
    {
        internal AttachmentKindAndId Owner { get; } = owner;
        internal Guid? RemovedId { get; } = removedId;
        internal string Name { get; } = name;
        internal byte[]? Content { get; } = content;
    }
}
