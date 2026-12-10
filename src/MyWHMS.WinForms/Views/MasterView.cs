using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class MasterView : AppUserControl, IEditorView
{
    private readonly MasterCatalog catalog;
    private readonly RecordList records;
    private readonly KryptonTextBox[] fields;
    private readonly KryptonLabel heading = new() { Dock = DockStyle.Top, LabelStyle = LabelStyle.TitlePanel };
    private readonly KryptonWrapLabel error = new() { Name = "masterFeedback", Dock = DockStyle.Bottom, AutoSize = true };
    internal readonly KryptonButton SaveButton = new() { Dock = DockStyle.Bottom, AutoSize = true, Text = T("Save") };
    private MasterEdit edit;
    private bool loading;
    private bool invalidName;

    public bool IsDirty => edit.IsDirty;
    public event EventHandler? Changed;

    internal MasterView(MasterCatalog catalog, Func<bool> canLeave, Action save)
    {
        this.catalog = catalog;
        edit = catalog.Open(1);
        var split = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(split);
        records = new RecordList(() => catalog.Records);
        split.Controls.Add(records, 0, 0);
        var pane = new KryptonPanel { Dock = DockStyle.Fill };
        split.Controls.Add(pane, 1, 0);
        pane.Padding = new Padding(8);
        var scroll = new KryptonPanel { Dock = DockStyle.Fill, AutoScroll = true };
        var table = new TableLayoutPanel
        {
            BackColor = Color.Transparent,
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(4)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        scroll.Controls.Add(table);
        pane.Controls.Add(scroll);
        pane.Controls.Add(heading);
        pane.Controls.Add(error);
        pane.Controls.Add(SaveButton);
        fields = T("MasterFields").Split('|').Select((caption, index) =>
        {
            var field = new KryptonTextBox { Name = "masterField" + index, Dock = DockStyle.Fill, AccessibleName = caption };
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new KryptonLabel { Text = caption }, 0, 2 * index);
            table.Controls.Add(field, 0, 2 * index + 1);
            field.TextChanged += (_, _) =>
            {
                if (loading) return;
                edit[index] = field.Text;
                invalidName &= string.IsNullOrWhiteSpace(edit.Name);
                error.Text = invalidName ? T("MasterError") : string.Empty;
                Changed?.Invoke(this, EventArgs.Empty);
            };
            return field;
        }).ToArray();
        SaveButton.Click += (_, _) => save();
        records.Selected += id =>
        {
            if (edit.Id == id || loading) return;
            // Defer list mutations until the native selection notification has unwound.
            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || records.Current != id || edit.Id == id) return;
                if (!canLeave()) { records.SelectRecord(edit.Id); return; }
                LoadRecord(id);
                records.SelectRecord(id);
                scroll.AutoScrollPosition = Point.Empty;
            }));
        };
        LoadRecord(1);
    }

    private void LoadRecord(int id)
    {
        loading = true;
        edit = catalog.Open(id);
        invalidName = false;
        heading.Text = T("MasterHeading") + "  #" + id;
        error.Text = string.Empty;
        for (int i = 0; i < fields.Length; i++) fields[i].Text = edit[i];
        loading = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TrySave()
    {
        if (!catalog.Save(edit))
        {
            invalidName = true;
            error.Text = T("MasterError");
            fields[0].Focus();
            return false;
        }
        records.Reload(edit.Id);
        error.Text = T("MasterSaved");
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
