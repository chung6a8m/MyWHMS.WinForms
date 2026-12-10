using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using static MyWHMS.WinForms.ViewModels.DocumentSample;

namespace MyWHMS.WinForms.Views;

internal sealed class DocumentView : AppUserControl, IEditorView
{
    internal readonly KryptonButton SaveButton = new() { AutoSize = true };
    private readonly DocumentCatalog catalog;
    private readonly DocumentDraft draft;
    private readonly KryptonTextBox title = new() { Name = "documentTitle", Dock = DockStyle.Fill };
    private readonly KryptonTextBox date = new() { Name = "documentDate", Dock = DockStyle.Fill };
    private readonly KryptonButton add = new() { AutoSize = true };
    private bool showErrors;
    private readonly KryptonWrapLabel status = new() { Name = "validation", AutoSize = true, Dock = DockStyle.Fill };
    private readonly KryptonLabel total = new() { AutoSize = true };
    private readonly DocumentGrid grid = new() { Dock = DockStyle.Fill, Name = "documentLines" };

    public int? DocumentId => draft.Id;
    public bool IsDirty => grid.Pending || draft.IsDirty;
    public event EventHandler? Changed;

    public DocumentView(DocumentCatalog catalog, int? id, Action save)
    {
        // A rejected cell stays editable without blocking the shell or another page.
        AutoValidate = AutoValidate.EnableAllowFocusChange;
        this.catalog = catalog;
        draft = catalog.Open(id);
        title.Text = draft.Title;
        date.Text = draft.Date;
        title.TextChanged += (_, _) => draft.Title = title.Text;
        date.TextChanged += (_, _) => draft.Date = date.Text;
        draft.PropertyChanged += (_, _) => RefreshState();
        grid.Edited += RefreshState;
        grid.InvalidInput += _ =>
        {
            showErrors = true;
            RefreshState();
        };

        var layout = new TableLayoutPanel
        {
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 2, RowCount = 6, AutoScroll = true
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++)
            layout.RowStyles.Add(new RowStyle(i == 3 ? SizeType.Percent : SizeType.AutoSize, 100));
        layout.Controls.Add(new KryptonLabel { Text = Caption("Title") }, 0, 0);
        layout.Controls.Add(title, 1, 0);
        layout.Controls.Add(new KryptonLabel { Text = Caption("Date") }, 0, 1);
        layout.Controls.Add(date, 1, 1);

        var actions = new TableLayoutPanel
        {
            BackColor = Color.Transparent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3, RowCount = 1, Dock = DockStyle.Top
        };
        for (int i = 0; i < 3; i++) actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        add.Text = Caption("Add");
        add.Click += (_, _) =>
        {
            if (!grid.Finish()) return;
            if (draft.Lines.Count == DocumentDraft.MaxLines) { status.Text = Caption("Limit"); return; }
            grid.Append(draft.Add(), true);
            RefreshState();
        };
        var remove = new KryptonButton { Text = Caption("Delete"), AutoSize = true };
        remove.Click += (_, _) =>
        {
            if (grid.CurrentRow?.Tag is not DocumentLine line) return;
            grid.CancelEdit();
            grid.Rows.Remove(grid.CurrentRow);
            draft.Remove(line);
            RefreshState();
        };
        SaveButton.Text = Caption("Save");
        SaveButton.Click += (_, _) => save();
        actions.Controls.Add(add, 0, 0);
        actions.Controls.Add(remove, 1, 0);
        actions.Controls.Add(SaveButton, 2, 0);
        grid.MinimumSize = new Size(300, 180);
        void Span(Control control, int row)
        {
            layout.Controls.Add(control, 0, row);
            layout.SetColumnSpan(control, 2);
        }
        Span(actions, 2);
        Span(grid, 3);
        Span(total, 4);
        Span(status, 5);
        var surface = new KryptonPanel { Dock = DockStyle.Fill };
        surface.Controls.Add(layout);
        Controls.Add(surface);
        foreach (var line in draft.Lines) grid.Append(line, false);
        RefreshState();
    }

    private static string Caption(string key) => DocumentSample.Text(key);

    private void RefreshState()
    {
        var amount = grid.Pending ? null : draft.Total;
        total.Text = string.Format(Culture, Caption("Total"), amount?.ToString("N8", Culture).TrimEnd('0').TrimEnd(',') ?? "—");
        var errors = showErrors ? draft.Errors().ToArray() : Array.Empty<(DocumentField Field, int? LineId)>();
        if (showErrors && grid.PendingError is { } pending)
        {
            status.Text = Caption(pending + "Error");
        }
        else if (errors.Length == 0)
        {
            status.Text = Caption("Hint");
            showErrors = false;
        }
        else
        {
            string message = Caption(errors[0].Field + "Error");
            status.Text = errors.Length == 1 ? message : string.Format(Culture, Caption("Summary"), errors.Length, message);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TrySave()
    {
        if (!grid.Finish()) return false;
        var error = catalog.Save(draft);
        if (error.HasValue)
        {
            var (field, lineId) = error.Value;
            if (lineId.HasValue) grid.EditField(lineId.Value, field);
            else if (field == DocumentField.Title) title.Focus();
            else if (field == DocumentField.Date) date.Focus();
            else add.Focus();
            showErrors = true;
            RefreshState();
            return false;
        }
        RefreshState();
        status.Text = Caption("Saved");
        return true;
    }
}
