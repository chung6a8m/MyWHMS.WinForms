using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class PurchaseCellChoice(string id, string label, int? baseUnit = null)
{
    internal string Id { get; } = id;
    internal string Label { get; } = label;
    internal int? BaseUnit { get; } = baseUnit;
    public override string ToString() => Label;
}

internal sealed class PurchaseLinesGrid : KryptonDataGridView
{
    internal const string Product = "Product";
    internal const string Source = "SourceLine";
    internal const string Unit = "Unit";
    private const string Quantity = "Quantity";
    private const string Price = "Price";
    private readonly PurchaseEditor model;
    private readonly CancellationToken lifetime;
    private readonly Func<string, PurchaseDraftLine, string, CancellationToken, Task<IReadOnlyList<PurchaseCellChoice>>> lookup;
    private readonly KryptonListBox results = new() { Visible = false, TabStop = false, CausesValidation = false };
    private readonly List<string> computed = new();
    private Control? input;
    private DataGridViewCell? editingCell;
    private CancellationTokenSource? search;
    private PurchaseCellChoice? picked;
    private SessionContext? choiceContext;
    private (PurchaseDraftLine Line, string Field, string Text)? heldInput;
    private bool projecting;
    private PurchaseDetail? displayedFacts;
    private string original = "";
    private string Field => editingCell?.OwningColumn.Name ?? "";
    private bool IsLookup => Field is Product or Source or Unit;
    private bool CellPending => input != null && (input.Text != original || picked != null);
    internal bool Pending => heldInput != null || CellPending;
    internal PurchaseDraftLine? SelectedLine => CurrentRow?.Tag as PurchaseDraftLine;
    internal event Action? Edited;

    internal PurchaseLinesGrid(PurchaseEditor model, CancellationToken lifetime,
        Func<string, PurchaseDraftLine, string, CancellationToken, Task<IReadOnlyList<PurchaseCellChoice>>> lookup)
    {
        this.model = model;
        this.lifetime = lifetime;
        this.lookup = lookup;
        Name = "purchaseLines";
        Dock = DockStyle.Fill;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = MultiSelect = RowHeadersVisible = false;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        AddColumn("LineId", 65, true);
        AddColumn(model.IsOrder ? Product : Source, 255);
        AddColumn(Unit, 130);
        AddColumn(Quantity, 125);
        if (model.IsOrder) AddColumn(Price, 125);
        AddComputed("BaseQuantity");
        AddComputed("Factor");
        if (model.Kind == PurchaseKind.SalesOrder)
        {
            AddComputed("LineAmount");
            AddComputed("ReservedQuantity");
            AddComputed("DeliveredQuantity");
            AddComputed("ReleasedQuantity");
            AddComputed("UnfulfilledQuantity");
        }
        else if (model.Kind == PurchaseKind.Delivery)
        {
            AddComputed("StockValue");
            AddComputed("UnitCost");
        }
        else if (model.IsOrder)
        {
            AddComputed("LineAmount");
            AddComputed("ReceivedQuantity");
            AddComputed("ReceivedAmount");
            AddComputed("UnfulfilledQuantity");
            AddComputed("UnfulfilledAmount");
        }
        else
        {
            AddComputed("AcquisitionAmount");
            AddComputed("AcquisitionUnitCost");
        }
        Controls.Add(results);
        Scroll += (_, _) => PositionResults();
        Resize += (_, _) => PositionResults();
        ColumnWidthChanged += (_, _) => PositionResults();
        CellBeginEdit += (_, e) =>
        {
            var field = Columns[e.ColumnIndex].Name;
            if (!model.CanEdit || (field == Source && !model.SourceReady)) e.Cancel = true;
        };
        CellClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && Columns[e.ColumnIndex].Name is Product or Unit or Source)
                BeginEdit(true);
        };
        EditingControlShowing += (_, e) =>
        {
            RetireLookup();
            editingCell = CurrentCell;
            input = e.Control;
            original = CurrentCell.Value as string ?? "";
            input.TextChanged += InputChanged;
            if (IsLookup) Search("");
        };
        CellValidating += (_, e) => e.Cancel = !ValidateCell();
        CellEndEdit += (_, e) =>
        {
            var row = Rows[e.RowIndex];
            var line = (PurchaseDraftLine)row.Tag;
            switch (Columns[e.ColumnIndex].Name)
            {
                case Product when picked is { } product:
                    int id = (int)PurchasingFormat.Identity(product.Id);
                    if (line.ProductId != id)
                    {
                        line.ProductId = id;
                        line.ProductName = product.Label;
                        line.UnitId = product.BaseUnit ?? 0;
                        line.UnitName = "";
                        row.Cells[Unit].Value = line.UnitId == 0 ? "" : "#" + line.UnitId;
                    }
                    break;
                case Source when picked is { } source:
                    model.SelectLineSource(line, source.Id);
                    row.Cells[Source].Value = SourceLabel(line);
                    row.Cells[Unit].Value = line.UnitName;
                    break;
                case Unit when picked is { } unit:
                    line.UnitId = (int)PurchasingFormat.Identity(unit.Id);
                    line.UnitName = unit.Label;
                    break;
                case Quantity: line.Quantity = (string?)row.Cells[Quantity].Value ?? ""; break;
                case Price: line.Price = (string?)row.Cells[Price].Value ?? ""; break;
            }
            RetireLookup();
            Edited?.Invoke();
        };
        SortCompare += (_, e) =>
        {
            if (e.Column.Name == "LineId")
                e.SortResult = PurchasingFormat.Identity(e.CellValue1 as string).CompareTo(PurchasingFormat.Identity(e.CellValue2 as string));
            else if (e.Column.Name is Quantity or Price)
                e.SortResult = Nullable.Compare(Number(e.CellValue1), Number(e.CellValue2));
            else return;
            e.Handled = true;
        };
        results.ListBox.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) Choose(results.ListBox.IndexFromPoint(e.Location));
        };
    }

    private decimal? Number(object? value) => decimal.TryParse(value as string,
        System.Globalization.NumberStyles.AllowDecimalPoint, model.Culture, out var parsed) ? parsed : null;

    private void AddColumn(string id, int width, bool readOnly = false) => Columns.Add(new KryptonDataGridViewTextBoxColumn
    {
        Name = id, HeaderText = T((id == Source && model.Kind.IsSales() ? "Sales" : "Purchase") + id),
        Width = width, ReadOnly = readOnly,
        SortMode = DataGridViewColumnSortMode.Automatic
    });

    private void AddComputed(string id)
    {
        AddColumn(id, 155, true);
        computed.Add(id);
        Columns[id].Visible = false;
    }

    internal void Project()
    {
        if (projecting) return;
        projecting = true;
        try
        {
            bool readOnly = !model.CanEdit;
            if (ReadOnly != readOnly)
            {
                if (readOnly && input != null)
                {
                    if (CellPending && editingCell?.OwningRow.Tag is PurchaseDraftLine line)
                        heldInput = (line, Field, input.Text);
                    SuspendInput();
                }
                ReadOnly = readOnly;
            }
            if (!ReferenceEquals(displayedFacts, model.Snapshot))
            {
                displayedFacts = model.Snapshot;
                var facts = displayedFacts?.Lines?.ToDictionary(line => line.LineId);
                foreach (DataGridViewRow row in Rows)
                    if (row.Tag is PurchaseDraftLine line && facts?.TryGetValue(line.Id, out var saved) == true)
                        PopulateFacts(row, saved);
            }
            bool showComputed = model.Snapshot?.Entity?.State > 1 && (!model.Kind.IsSales() || !model.DependencyStale);
            foreach (var id in computed)
                if (Columns[id].Visible != showComputed) Columns[id].Visible = showComputed;
            if (!readOnly && heldInput is { } held && Visible && ContainsFocus)
                RestoreInput(held);
        }
        finally { projecting = false; }
    }

    internal void ReplaceLines()
    {
        heldInput = null;
        SuspendInput();
        Rows.Clear();
        foreach (var line in model.Lines) Append(line, focus: false);
    }

    internal void Append(PurchaseDraftLine line, bool focus)
    {
        var row = Rows[Rows.Add()];
        row.Tag = line;
        row.Cells["LineId"].Value = line.Id;
        var choice = model.IsOrder ? Product : Source;
        row.Cells[choice].Value = model.IsOrder ? line.ProductName : SourceLabel(line);
        row.Cells[Unit].Value = line.UnitName;
        row.Cells[Quantity].Value = line.Quantity;
        if (model.IsOrder) row.Cells[Price].Value = line.Price;
        if (model.Snapshot?.Lines?.FirstOrDefault(old => old.LineId == line.Id) is { } saved)
            PopulateFacts(row, saved);
        if (focus)
        {
            CurrentCell = row.Cells[choice];
            Focus();
            BeginEdit(true);
        }
    }

    private void PopulateFacts(DataGridViewRow row, PurchaseLine saved)
    {
        string DecimalText(string? value) => PurchasingFormat.DisplayDecimal(value, model.Culture);
        Set(row, "BaseQuantity", PurchasingFormat.DisplayDecimal(saved.BaseQuantity, model.Culture) + " " + saved.BaseUnitName);
        Set(row, "Factor", model.Kind.IsSales() ? DecimalText(saved.ConversionFactor) : saved.ConversionFactor);
        if (model.Kind == PurchaseKind.SalesOrder)
        {
            Set(row, "LineAmount", DecimalText(saved.LineAmount));
            Set(row, "ReservedQuantity", DecimalText(saved.ReservedQuantity));
            Set(row, "DeliveredQuantity", DecimalText(saved.DeliveredQuantity));
            Set(row, "ReleasedQuantity", DecimalText(saved.ReleasedQuantity));
            Set(row, "UnfulfilledQuantity", DecimalText(saved.UnfulfilledQuantity));
        }
        else if (model.Kind == PurchaseKind.Delivery)
        {
            Set(row, "StockValue", DecimalText(saved.StockValue));
            Set(row, "UnitCost", DecimalText(saved.UnitCost));
        }
        else if (model.IsOrder)
        {
            Set(row, "LineAmount", saved.LineAmount);
            Set(row, "ReceivedQuantity", saved.ReceivedQuantity);
            Set(row, "ReceivedAmount", saved.ReceivedAmount);
            Set(row, "UnfulfilledQuantity", saved.UnfulfilledQuantity);
            Set(row, "UnfulfilledAmount", saved.UnfulfilledAmount);
        }
        else
        {
            Set(row, "AcquisitionAmount", saved.AcquisitionAmount);
            Set(row, "AcquisitionUnitCost", saved.AcquisitionUnitCost);
        }
    }

    private void Set(DataGridViewRow row, string column, string? value) => row.Cells[column].Value = value;
    private static string SourceLabel(PurchaseDraftLine line) =>
        line.SourceId == null ? "" : line.SourceId + " · " + line.ProductName;

    internal void FocusLine(string id)
    {
        var row = Rows.Cast<DataGridViewRow>().FirstOrDefault(item => (item.Tag as PurchaseDraftLine)?.Id == id);
        if (row == null) return;
        CurrentCell = row.Cells[model.IsOrder ? Product : Source];
        Focus();
    }

    internal void RemoveSelection()
    {
        if (!Finish() || CurrentRow is not { Tag: PurchaseDraftLine line } row) return;
        Rows.Remove(row);
        model.RemoveLine(line);
    }

    private void InputChanged(object? sender, EventArgs e)
    {
        picked = null;
        if (IsLookup) Search(input!.Text);
        Edited?.Invoke();
    }

    private async void Search(string text)
    {
        InvalidateLookup();
        if (editingCell?.OwningRow.Tag is not PurchaseDraftLine line) return;
        using var token = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        search = token;
        var cell = editingCell;
        var context = model.Context;
        try
        {
            if (text.Length > 0) await Task.Delay(180, token.Token);
            var choices = await lookup(cell.OwningColumn.Name, line, text.Trim(), token.Token);
            if (token.IsCancellationRequested || search != token || editingCell != cell || IsDisposed ||
                !model.CanEdit || context == null || !ReferenceEquals(context, model.Context)) return;
            choiceContext = context;
            results.Items.Clear();
            foreach (var choice in choices) results.Items.Add(choice);
            results.SelectedIndex = -1;
            PositionResults();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (BackendException error)
        {
            if (search == token && !token.IsCancellationRequested && !IsDisposed)
                model.Show("Session" + error.Failure);
        }
        finally
        {
            if (search == token) search = null;
        }
    }

    private void PositionResults()
    {
        if (editingCell == null || input == null || results.Items.Count == 0 || !IsLookup || !model.CanEdit)
        {
            results.Hide();
            return;
        }
        var rect = GetCellDisplayRectangle(editingCell.ColumnIndex, editingCell.RowIndex, true);
        if (rect.IsEmpty) { results.Hide(); return; }
        var width = Math.Min(ClientSize.Width, Math.Max(rect.Width, Font.Height * 16));
        var height = Math.Min(Math.Max(ClientSize.Height - rect.Bottom, rect.Top), (Font.Height + 12) * results.Items.Count + 8);
        results.Bounds = new Rectangle(Math.Min(rect.Left, ClientSize.Width - width),
            ClientSize.Height - rect.Bottom >= height ? rect.Bottom : rect.Top - height, width, height);
        results.Show();
        results.BringToFront();
    }

    private void Choose(int index)
    {
        if (input == null || !ChoiceIsCurrent || index < 0 || index >= results.Items.Count) return;
        var choice = (PurchaseCellChoice)results.Items[index];
        input.TextChanged -= InputChanged;
        input.Text = choice.Label;
        input.TextChanged += InputChanged;
        picked = choice;
        NotifyCurrentCellDirty(true);
        Finish();
        Focus();
    }

    private bool ValidateCell()
    {
        if (!CellPending) return true;
        if (model.CanEdit && (IsLookup ? picked != null && ChoiceIsCurrent :
            PurchasingFormat.InputDecimal(input!.Text, model.Culture, Field == Price) != null))
            return true;
        model.Show(IsLookup ? "PurchasePickResult" : "PurchaseInvalidNumber");
        return false;
    }

    internal bool Finish()
    {
        if (heldInput is { } held && !RestoreInput(held)) return false;
        if (!IsCurrentCellInEditMode || (ValidateCell() && EndEdit())) return true;
        input?.Focus();
        return false;
    }

    private bool RestoreInput((PurchaseDraftLine Line, string Field, string Text) held)
    {
        if (!model.CanEdit) return false;
        var row = Rows.Cast<DataGridViewRow>().FirstOrDefault(item => ReferenceEquals(item.Tag, held.Line));
        if (row == null) return false;
        CurrentCell = row.Cells[held.Field];
        if (!BeginEdit(true) || input == null) return false;
        heldInput = null;
        input.Text = held.Text;
        return true;
    }

    internal void InvalidateLookup()
    {
        search?.Cancel();
        search = null;
        choiceContext = null;
        results.Hide();
        results.Items.Clear();
    }

    private bool ChoiceIsCurrent => model.CanEdit && choiceContext != null && ReferenceEquals(choiceContext, model.Context) &&
        (Field != Source || model.SourceReady);

    private void SuspendInput()
    {
        InvalidateLookup();
        if (input == null) return;
        picked = null;
        CancelEdit();
        RetireLookup();
    }

    private void RetireLookup()
    {
        InvalidateLookup();
        if (input != null) input.TextChanged -= InputChanged;
        input = null;
        editingCell = null;
        picked = null;
    }

    internal bool HandleKey(Keys key)
    {
        if (CurrentCell == null || ReadOnly) return false;
        if (key == Keys.Escape && input != null)
        {
            SuspendInput();
            Focus();
            return true;
        }
        if (results.Visible && key is Keys.Down or Keys.Up)
        {
            results.SelectedIndex = key == Keys.Down ? Math.Min(results.Items.Count - 1, results.SelectedIndex + 1) :
                results.SelectedIndex <= 0 ? results.Items.Count - 1 : results.SelectedIndex - 1;
            return true;
        }
        if (key != Keys.Enter && key != Keys.Tab && key != (Keys.Shift | Keys.Tab)) return false;
        if (results.Visible && results.SelectedIndex >= 0)
        {
            Choose(results.SelectedIndex);
            if (key == Keys.Enter) return true;
        }
        if (!Finish()) return true;
        var editable = Columns.Cast<DataGridViewColumn>().Where(col => col.Visible && !col.ReadOnly).ToArray();
        var direction = key == (Keys.Shift | Keys.Tab) ? -1 : 1;
        var index = Array.IndexOf(editable, CurrentCell.OwningColumn);
        var next = CurrentCell.RowIndex * editable.Length + index + direction;
        if (next >= 0 && next < RowCount * editable.Length)
            CurrentCell = Rows[next / editable.Length].Cells[editable[next % editable.Length].Index];
        else Parent?.SelectNextControl(this, direction > 0, true, true, true);
        return true;
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        if (heldInput is { } held) RestoreInput(held);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        HandleKey(keyData) || base.ProcessCmdKey(ref msg, keyData);

    protected override bool ProcessDataGridViewKey(KeyEventArgs e) =>
        HandleKey(e.KeyData) || base.ProcessDataGridViewKey(e);

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed) RetireLookup();
        base.Dispose(disposing);
    }
}
