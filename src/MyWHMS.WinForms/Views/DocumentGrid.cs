using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using Sample = MyWHMS.WinForms.ViewModels.DocumentSample;

namespace MyWHMS.WinForms.Views;

internal sealed class DocumentGrid : KryptonDataGridView
{
    // The editing control stays in the cell. The owned list only presents matches.
    private readonly KryptonListBox results = new()
    {
        Name = "documentChoices", Visible = false, TabStop = false, CausesValidation = false
    };
    private Control? editor;
    private int[] choices = Array.Empty<int>();
    private int? selected;
    private string original = "";
    private DocumentField field;
    private bool IsLookup => field == DocumentField.Product || field == DocumentField.Unit;
    public bool Pending => editor != null && (editor.Text != original || selected.HasValue);
    public event Action? Edited;
    public event Action<DocumentField>? InvalidInput;

    public DocumentGrid()
    {
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        MultiSelect = false;
        RowHeadersVisible = false;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        foreach (DocumentField key in new[] { DocumentField.Id, DocumentField.Product, DocumentField.Unit, DocumentField.Quantity, DocumentField.Price })
        {
            Columns.Add(new KryptonDataGridViewTextBoxColumn
            {
                Name = key.ToString(), HeaderText = Sample.Text(key.ToString()),
                ReadOnly = key == DocumentField.Id, SortMode = DataGridViewColumnSortMode.Automatic,
                MinimumWidth = key == DocumentField.Id ? 55 : 105,
                FillWeight = key == DocumentField.Id ? 45 : key == DocumentField.Product ? 180 : 100
            });
        }
        Controls.Add(results);
        results.ListBox.MouseUp += (_, e) =>
        {
            var index = results.ListBox.IndexFromPoint(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0) Choose(index);
        };
        Scroll += (_, _) => PositionResults();
        Resize += (_, _) => PositionResults();
        ColumnWidthChanged += (_, _) => PositionResults();
        CellClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex is 1 or 2 && CurrentCell == Rows[e.RowIndex].Cells[e.ColumnIndex])
                BeginEdit(true);
        };
        EditingControlShowing += (_, e) =>
        {
            Detach();
            field = (DocumentField)CurrentCell.ColumnIndex;
            original = CurrentCell.Value as string ?? "";
            editor = e.Control;
            editor.TextChanged += InputChanged;
            if (IsLookup) Search("");
        };
        CellValidating += (_, e) => { if (!ValidatePending()) e.Cancel = true; };
        CellEndEdit += (_, e) =>
        {
            var row = Rows[e.RowIndex];
            var line = (DocumentLine)row.Tag;
            var cell = row.Cells[e.ColumnIndex];
            var text = cell.Value as string ?? "";
            if (selected.HasValue) line.Select(field, selected.Value);
            if (field == DocumentField.Quantity) line.Quantity = text;
            if (field == DocumentField.Price) line.Price = text;
            Detach();
            Edited?.Invoke();
        };
        SortCompare += (_, e) =>
        {
            var fieldKey = (DocumentField)e.Column.Index;
            if (fieldKey != DocumentField.Price && fieldKey != DocumentField.Quantity) return;
            e.SortResult = Nullable.Compare(Sample.Number((string)e.CellValue1, true), Sample.Number((string)e.CellValue2, true));
            e.Handled = true;
        };
    }

    public void Append(DocumentLine line, bool focus)
    {
        var index = Rows.Add(line.Id, Sample.Label(DocumentField.Product, line.ProductId),
            Sample.Label(DocumentField.Unit, line.UnitId), line.Quantity, line.Price);
        Rows[index].Tag = line;
        if (focus) EditField(line.Id, DocumentField.Product);
    }

    public void EditField(int id, DocumentField key)
    {
        var row = Rows.Cast<DataGridViewRow>().Single(r => ((DocumentLine)r.Tag).Id == id);
        CurrentCell = row.Cells[(int)key];
        Focus();
        BeginEdit(true);
    }

    private void Detach()
    {
        if (editor != null) editor.TextChanged -= InputChanged;
        editor = null;
        selected = null;
        results.Hide();
    }

    private void InputChanged(object? sender, EventArgs e)
    {
        selected = null;
        if (IsLookup) Search(editor!.Text);
        Edited?.Invoke();
    }

    private void Search(string query)
    {
        choices = Sample.Choices(field).Where(id => Sample.Culture.CompareInfo.IndexOf(
            Sample.Label(field, id), query.Trim(), System.Globalization.CompareOptions.IgnoreCase) >= 0).ToArray();
        results.Items.Clear();
        foreach (var id in choices) results.Items.Add(Sample.Label(field, id));
        results.SelectedIndex = -1;
        PositionResults();
    }

    private void PositionResults()
    {
        if (editor == null || !IsLookup || CurrentCell == null || choices.Length == 0)
        {
            results.Hide();
            return;
        }
        var rect = GetCellDisplayRectangle(CurrentCell.ColumnIndex, CurrentCell.RowIndex, true);
        if (rect.IsEmpty) { results.Hide(); return; }
        int width = Math.Min(ClientSize.Width, Math.Max(rect.Width, Font.Height * 13));
        int below = ClientSize.Height - rect.Bottom;
        int height = Math.Min(Math.Max(below, rect.Top), (Font.Height + 12) * choices.Length + 8);
        results.Bounds = new Rectangle(Math.Min(rect.Left, ClientSize.Width - width),
            below >= height ? rect.Bottom : rect.Top - height, width, height);
        results.Show();
        results.BringToFront();
    }

    private void Choose(int index)
    {
        if (editor == null || index < 0 || index >= choices.Length) return;
        int id = choices[index];
        editor.Text = Sample.Label(field, id);
        selected = id;
        NotifyCurrentCellDirty(true);
        Finish();
        Focus();
    }

    internal DocumentField? PendingError =>
        Pending && !(IsLookup ? selected.HasValue : Sample.Number(editor!.Text, field == DocumentField.Price).HasValue)
            ? field : null;

    private bool ValidatePending()
    {
        if (PendingError == null) return true;
        InvalidInput?.Invoke(field);
        return false;
    }

    // Programmatic EndEdit can bypass CellValidating, including during shell Save.
    public bool Finish()
    {
        if (!IsCurrentCellInEditMode || (ValidatePending() && EndEdit())) return true;
        editor?.Focus();
        return false;
    }

    internal bool HandleKey(Keys key)
    {
        if (CurrentCell == null) return false;
        if (key == Keys.Escape && editor != null)
        {
            CancelEdit();
            Focus();
            return true;
        }
        if (results.Visible && key is Keys.Down or Keys.Up)
        {
            results.SelectedIndex = key == Keys.Down
                ? Math.Min(choices.Length - 1, results.SelectedIndex + 1)
                : results.SelectedIndex <= 0 ? choices.Length - 1 : results.SelectedIndex - 1;
            return true;
        }
        if (key != Keys.Enter && key != Keys.Tab && key != (Keys.Shift | Keys.Tab)) return false;
        if (results.Visible && results.SelectedIndex >= 0)
        {
            Choose(results.SelectedIndex);
            if (key == Keys.Enter) return true;
        }
        if (!Finish()) return true;
        int direction = key == (Keys.Shift | Keys.Tab) ? -1 : 1;
        int col = CurrentCell.ColumnIndex + direction;
        int row = CurrentCell.RowIndex;
        if (col >= ColumnCount) { row++; col = 1; }
        if (col <= 0) { row--; col = ColumnCount - 1; }
        if (row >= 0 && row < RowCount) CurrentCell = Rows[row].Cells[col];
        else Parent?.SelectNextControl(this, direction > 0, true, true, true);
        return true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        HandleKey(keyData) || base.ProcessCmdKey(ref msg, keyData);

    protected override bool ProcessDataGridViewKey(KeyEventArgs e) =>
        HandleKey(e.KeyData) || base.ProcessDataGridViewKey(e);

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) Detach();
        base.Dispose(disposing);
    }
}
