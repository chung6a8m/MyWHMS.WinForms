using System;
using System.Collections.Generic;
using System.ComponentModel;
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

namespace MyWHMS.WinForms.Views;

internal sealed class PurchasingMasterView : AppUserControl, IAsyncEditor
{
    private readonly PurchasingMasterEditor editor;
    private readonly PageSession page;
    private readonly IClientSession session;
    private readonly IPurchasingMasterApi api;
    private readonly MasterListPane list;
    private readonly KryptonPanel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly KryptonWrapLabel feedback = new() { Dock = DockStyle.Bottom, AutoSize = true, Name = "masterServerFeedback" };
    private readonly KryptonButton create = Button("masterNew", "New");
    private readonly KryptonButton reload = Button("masterReload", "MasterReload");
    private readonly KryptonButton check = Button("masterCheck", "MasterCheckOutcome");
    private readonly KryptonButton delete = Button("masterDelete", "MasterDelete");
    private readonly KryptonButton export = Button("masterExport", "MasterExport");
    private readonly KryptonCommand saveCommand = new() { Text = T("Save"), Enabled = false };
    private readonly List<Action> projectFields = new();
    private readonly Dictionary<string, Control> focusFields = new(StringComparer.Ordinal);
    private ViewBindings? bindings;
    private ToolkitCommandBinding? saveBinding;
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observedContext;
    private int observedChange;
    private bool loadingFields;
    private bool transitioning;
    private bool exporting;
    private string? exportFeedback;
    private bool disposed;
    private string? focusedError;

    internal PurchasingMasterView(PageSession page, MasterDefinition definition, SessionBinding owner,
        IClientSession session, IPurchasingMasterApi api)
    {
        this.page = page;
        this.session = session;
        this.api = api;
        editor = new PurchasingMasterEditor(definition, owner, session, api, page.Lifetime);
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        list = new MasterListPane(page.Lifetime, LoadListAsync);
        list.Loaded += RestoreSelection;
        list.SelectionChanged += RecordSelected;
        layout.Controls.Add(list, 0, 0);

        var pane = new KryptonPanel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0) };
        var fields = new TableLayoutPanel
        {
            BackColor = Color.Transparent, Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(4)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var field in definition.Fields) AddField(fields, field);
        scroll.Controls.Add(fields);
        var save = Button("masterServerSave", "Save");
        save.KryptonCommand = saveCommand;
        var actions = new KryptonTableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 4, AutoSize = true };
        foreach (var button in new[] { create, save, reload, check })
            actions.Controls.Add(button);
        if (definition.CustomerMaintenance)
        {
            actions.Controls.Add(delete, 0, 1);
            actions.Controls.Add(export, 1, 1);
            delete.Click += async (_, _) => await DeleteAsync();
            export.Click += async (_, _) => await ExportAsync();
            list.LoadStateChanged += ProjectExport;
        }
        else
        {
            delete.Dispose();
            export.Dispose();
        }
        create.Click += async (_, _) => await NewRecordAsync();
        reload.Click += async (_, _) =>
        {
            if (editor.Id is int id && editor.CanSelect)
                await TransitionAsync(() => editor.SelectAsync(id));
            await list.RefreshAsync();
        };
        check.Click += async (_, _) =>
        {
            if (await editor.CheckOutcomeAsync() is { } comparison && !IsDisposed && editor.CanShowEditor)
                KryptonMessageBox.Show(FindForm(), T("MasterOutcomeReview") + Environment.NewLine + Environment.NewLine + comparison,
                    T("MasterCheckOutcome"), KryptonMessageBoxButtons.OK, KryptonMessageBoxIcon.Information);
        };
        pane.Controls.Add(scroll);
        pane.Controls.Add(feedback);
        pane.Controls.Add(actions);
        layout.Controls.Add(pane, 1, 0);
        Controls.Add(layout);
        Project();
    }

    internal event EventHandler? Changed;
    public bool IsDirty => editor.IsDirty;
    public bool BlocksClose => editor.BlocksClose;
    public bool CanSave => editor.CanSave && !editor.Save.IsRunning;
    private bool CanSelectRecord => !transitioning && !editor.Save.IsRunning && editor.CanSelect;
    private bool CanDeleteSelection => !transitioning && editor.CanDelete && list.Selected?.Id == editor.Id;
    private bool CanExport => !exporting && !list.IsLoading && editor.Definition.CanExport(editor.Context);
    internal Task NewRecordAsync() => editor.CanStart
        ? TransitionAsync(() => Task.FromResult(editor.BeginNew())) : Task.CompletedTask;
    public async Task<bool> TrySaveAsync()
    {
        if (saveBinding == null || !CanSave) return false;
        await saveBinding.ExecuteAsync();
        return !IsDisposed && !IsDirty && !BlocksClose;
    }

    private async Task DeleteAsync()
    {
        if (!CanDeleteSelection || list.Selected is not { } selected || editor.Context is not { } context) return;
        if (KryptonMessageBox.Show(FindForm(), T("MasterConfirmDelete", MasterListPane.Caption(selected), selected.Id),
            T("MasterDelete"), KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Warning,
            KryptonMessageBoxDefaultButton.Button2) == DialogResult.Yes && CanDeleteSelection && list.Selected?.Id == selected.Id)
            await editor.DeleteAsync(context, selected.Id);
    }

    private async Task ExportAsync()
    {
        if (!CanExport || editor.Context is not { } context) return;
        var filter = list.AppliedSearch;
        exporting = true;
        list.SetFilterEnabled(false);
        exportFeedback = null;
        Project();
        try
        {
            var file = await api.ExportAsync(context, editor.Definition, filter, page.Lifetime);
            if (!CanFinishExport(context)) return;
            using var save = new SaveFileDialog
            {
                Title = T("MasterExport"), Filter = T("MasterExcelFilter"), DefaultExt = "xlsx",
                AddExtension = true, FileName = file.FileName, OverwritePrompt = false, RestoreDirectory = true
            };
            if (save.ShowDialog(FindForm()) != DialogResult.OK || !CanFinishExport(context)) return;
            var destination = save.FileName;
            bool overwrite = File.Exists(destination);
            if (overwrite && KryptonMessageBox.Show(FindForm(), T("MasterConfirmOverwrite", Path.GetFileName(destination)),
                    T("MasterExport"), KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Warning,
                    KryptonMessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            if (!CanFinishExport(context)) return;
            string temporary = Path.Combine(Path.GetDirectoryName(destination)!, Guid.NewGuid().ToString("N") + ".tmp");
            bool owned = false;
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 8192, useAsync: true))
                {
                    owned = true;
                    await stream.WriteAsync(file.Content, 0, file.Content.Length, page.Lifetime);
                }
                if (!CanFinishExport(context)) return;
                if (overwrite) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
                exportFeedback = T("MasterExportSaved");
            }
            finally { if (owned) File.Delete(temporary); }
        }
        catch (BackendException error) when (!IsDisposed) { editor.ReportError(error); }
        catch (BackendException) { }
        catch (OperationCanceledException) when (page.Lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (!IsDisposed) exportFeedback = T("MasterExportFailed");
        }
        finally
        {
            exporting = false;
            if (!IsDisposed)
            {
                list.SetFilterEnabled(true);
                Project();
            }
        }
    }

    private bool CanFinishExport(SessionContext context) =>
        !IsDisposed && ReferenceEquals(context, editor.Context) && editor.Definition.CanExport(context);

    private void ProjectExport() => export.Enabled = CanExport;

    private async Task<LookupPage> LoadListAsync(string? search, int skip, System.Threading.CancellationToken token)
    {
        var context = editor.Context ?? throw new BackendException(BackendFailure.ObsoleteContext);
        var result = await api.ListAsync(context, editor.Definition, search, skip, MasterListPane.PageSize, token);
        if (!ReferenceEquals(context, editor.Context)) throw new BackendException(BackendFailure.ObsoleteContext);
        return result;
    }

    private void RecordSelected()
    {
        ProjectDelete();
        if (list.Selected is not { } item || editor.Id == item.Id) return;
        dispatcher?.TryPost(async () =>
        {
            if (list.Selected?.Id != item.Id) return;
            if (!CanSelectRecord)
            {
                RestoreSelection();
                return;
            }
            await TransitionAsync(() => editor.SelectAsync(item.Id));
        });
    }

    private void RestoreSelection()
    {
        list.SelectId(editor.CanShowEditor ? editor.Id : null);
        ProjectDelete();
    }

    private void ProjectDelete()
    {
        if (editor.Definition.CustomerMaintenance) delete.Enabled = CanDeleteSelection;
    }

    private async Task TransitionAsync(Func<Task<bool>> transition)
    {
        if (transitioning || !editor.CanSelect) return;
        transitioning = true;
        list.SetSelectionEnabled(false);
        try
        {
            // Defer restoring the selection until the native notification has unwound.
            RestoreSelection();
            if (editor.IsDirty)
            {
                using var prompt = new CloseDialog(T("MasterPage" + editor.Definition.Key));
                var choice = prompt.Ask(FindForm());
                if (choice == CloseChoice.Cancel || (choice == CloseChoice.Save && !await TrySaveAsync())) return;
            }
            if (await transition() && !IsDisposed) scroll.AutoScrollPosition = Point.Empty;
        }
        catch (Exception error)
        {
            if (!IsDisposed) editor.ReportError(error);
        }
        finally
        {
            transitioning = false;
            if (!IsDisposed)
            {
                RestoreSelection();
                Project();
            }
        }
    }

    private void AddField(TableLayoutPanel table, MasterField field)
    {
        string caption = T("MasterField" + field.Name);
        Control control;
        Control? focusTarget = null;
        if (field.Kind == MasterFieldKind.Boolean)
        {
            var flag = new KryptonCheckBox { Dock = DockStyle.Fill, AccessibleName = caption };
            flag.CheckedChanged += (_, _) =>
            {
                if (!loadingFields) editor.Edit(field.Name, flag.Checked);
            };
            projectFields.Add(() =>
            {
                flag.Checked = editor.CanShowEditor && editor.Value(field.Name) is true;
                flag.Enabled = CanWrite(field);
            });
            control = flag;
        }
        else if (field.Lookup is { } lookup)
        {
            var row = new KryptonTableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Top };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var value = new KryptonTextBox { ReadOnly = true, AccessibleName = caption, Dock = DockStyle.Fill };
            var choose = Button("masterChoose" + field.Name, "MasterChoose");
            focusTarget = choose;
            var clear = Button("masterClear" + field.Name, "MasterClear");
            choose.Click += (_, _) => Choose(field, lookup);
            clear.Click += (_, _) => editor.Edit(field.Name, null);
            row.Controls.Add(value, 0, 0);
            row.Controls.Add(choose, 1, 0);
            if (field.TryValue(null, out _)) row.Controls.Add(clear, 2, 0);
            else clear.Dispose();
            projectFields.Add(() =>
            {
                var text = editor.CanShowEditor && editor.Value(field.Name) is int id
                    ? editor.Label(field.Name) is { Length: > 0 } label ? label : "#" + id.ToString(CultureInfo.InvariantCulture)
                    : "";
                if (value.Text != text) value.Text = text;
                choose.Enabled = CanWrite(field) && MasterDefinitions.All.First(d => d.Key == lookup).CanList(editor.Context);
                if (!clear.IsDisposed) clear.Enabled = choose.Enabled && editor.Value(field.Name) != null;
            });
            control = row;
        }
        else
        {
            var input = new KryptonTextBox { AccessibleName = caption, Dock = DockStyle.Fill };
            input.TextChanged += (_, _) =>
            {
                if (!loadingFields) editor.Edit(field.Name, input.Text.Length == 0 && field.Kind == MasterFieldKind.Text ? null : input.Text);
            };
            projectFields.Add(() =>
            {
                string text = editor.CanShowEditor
                    ? Convert.ToString(editor.Value(field.Name), CultureInfo.InvariantCulture) ?? "" : "";
                if (input.Text != text) input.Text = text;
                input.ReadOnly = !CanWrite(field);
            });
            control = input;
        }
        control.Name = "masterField" + field.Name;
        focusFields.Add(field.Name, focusTarget ?? control);
        int index = table.RowCount;
        table.RowCount += 2;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new KryptonLabel { Text = caption }, 0, index);
        table.Controls.Add(control, 0, index + 1);
    }

    private void Choose(MasterField field, string lookup)
    {
        if (!CanWrite(field) || editor.Context is not { } context) return;
        var definition = MasterDefinitions.All.First(d => d.Key == lookup);
        using var dialog = new MasterLookupDialog(definition, session, context, api, page.Lifetime);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK && ReferenceEquals(context, editor.Context) &&
            dialog.Selection is { } item)
            editor.Edit(field.Name, item.Id, MasterListPane.Caption(item));
    }

    private bool CanWrite(MasterField field) => editor.CanEdit && field.CanWrite(editor.Id == null);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, page.Lifetime);
        bindings = new ViewBindings(this, page.Lifetime, editor.ReportError);
        saveBinding = bindings.BindCommand(saveCommand, editor.Save, () => null);
        editor.PropertyChanged += EditorChanged;
        session.StateChanged += SessionChanged;
        dispatcher.TryPost(UpdateContext);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Detach();
        base.OnHandleDestroyed(e);
    }

    private void Detach()
    {
        session.StateChanged -= SessionChanged;
        editor.PropertyChanged -= EditorChanged;
        dispatcher = null;
        saveBinding = null;
        bindings?.Dispose();
        bindings = null;
        observedContext = null;
        if (!list.IsDisposed) list.SetAuthorized(false);
    }

    private void SessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(UpdateContext);

    private async void UpdateContext()
    {
        var context = editor.Context;
        if (ReferenceEquals(context, observedContext)) return;
        observedContext = context;
        list.SetAuthorized(editor.CanBrowse, reset: true);
        editor.SessionChanged();
        if (editor.CanBrowse) await list.RefreshAsync();
    }

    private void EditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        exportFeedback = null;
        Project();
        if (editor.ErrorField != focusedError)
        {
            focusedError = editor.ErrorField;
            if (focusedError != null && focusFields.TryGetValue(focusedError, out var field) && field.CanFocus)
                field.Focus();
        }
        Changed?.Invoke(this, EventArgs.Empty);
        if (observedChange == editor.ChangeVersion) return;
        observedChange = editor.ChangeVersion;
        dispatcher?.TryPost(async () => await list.RefreshAsync());
    }

    private void Project()
    {
        loadingFields = true;
        try
        {
            scroll.Visible = editor.CanShowEditor;
            foreach (var project in projectFields) project();
            feedback.Text = exportFeedback ?? editor.Message;
            list.SetSelectionEnabled(CanSelectRecord);
            create.Enabled = editor.CanStart;
            reload.Enabled = editor.CanBrowse;
            check.Visible = editor.Submission is ViewModels.Operation.OutcomeUnknown or ViewModels.Operation.Reconciling;
            check.Enabled = editor.CanCheckOutcome;
            if (editor.Definition.CustomerMaintenance)
            {
                ProjectDelete();
                ProjectExport();
            }
        }
        finally { loadingFields = false; }
    }

    private static KryptonButton Button(string name, string key) =>
        new() { Name = name, Text = T(key), AutoSize = true, Dock = DockStyle.Fill };

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            Detach();
            saveCommand.Dispose();
        }
        base.Dispose(disposing);
    }
}
