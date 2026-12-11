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
using static MyWHMS.WinForms.Integration.PurchasingFormat;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class WarehouseLinesGrid : KryptonDataGridView
{
    private const string Product = "Product";
    private const string Unit = "Unit";
    private const string Quantity = "Quantity";
    private const string Cost = "Cost";
    private const string Warehouse = "Warehouse";
    private readonly WarehouseEditor editor;
    private readonly IPurchasingReads reads;
    private readonly CancellationToken lifetime;
    private readonly KryptonListBox results = new() { Name = "warehouseLineChoices", TabStop = false, Visible = false, CausesValidation = false };
    private readonly Dictionary<string, Func<WarehouseLine, string?>> facts = new();
    private Control? input;
    private DataGridViewCell? editingCell;
    private string original = "";
    private CancellationTokenSource? lookup;
    private long lookupGeneration;
    private (long Generation, DataGridViewCell Cell, SessionContext Context, string InputText, Choice[] Items)? lookupResult;
    private (WarehouseDraftLine Line, string Field, string Text)? held;
    private bool resetting;

    internal WarehouseLinesGrid(WarehouseEditor editor, IPurchasingReads reads, CancellationToken lifetime)
    {
        this.editor = editor;
        this.reads = reads;
        this.lifetime = lifetime;
        Name = "warehouseLines";
        Dock = DockStyle.Fill;
        AllowUserToAddRows = AllowUserToDeleteRows = AllowUserToResizeRows = MultiSelect = RowHeadersVisible = false;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        AddColumn(Product, editor.Kind == WarehouseKind.CommercialReturn ? "WarehouseSourceLine" : "PurchaseProduct", 235);
        AddColumn(Unit, "PurchaseUnit", 130);
        AddColumn(Quantity, editor.Kind == WarehouseKind.StockCount ? "WarehouseCountedQuantity" : "PurchaseQuantity", 125);
        if (editor.Kind is WarehouseKind.StockCount or WarehouseKind.StockAdjustment) AddColumn(Cost, "WarehouseCost", 145);
        if (editor.Kind == WarehouseKind.StockAdjustment) AddColumn(Warehouse, "MasterPageWarehouse", 150);
        AddFact("BaseQuantity", line => line.CountedBaseQuantity ?? line.BaseQuantity);
        AddFact("Factor", line => line.ConversionFactor);
        if (editor.Kind == WarehouseKind.WarehouseTransfer)
        {
            AddFact("DispatchedQuantity", line => line.DispatchedQuantity);
            AddFact("DispatchedValue", line => line.DispatchedValue);
            AddFact("TransitQuantity", line => line.TransitQuantity);
            AddFact("TransitValue", line => line.TransitValue);
            AddFact("ReceivedQuantity", line => line.ReceivedQuantity);
            AddFact("ReceivedValue", line => line.ReceivedValue);
        }
        if (editor.Kind == WarehouseKind.StockCount)
        {
            AddFact("SystemQuantity", line => line.SystemQuantity);
            AddFact("SystemValue", line => line.SystemValue);
            AddFact("VarianceQuantity", line => line.VarianceQuantity);
            AddFact("AcquisitionAmount", line => line.AcquisitionAmount);
        }
        if (editor.Kind is WarehouseKind.StockCount or WarehouseKind.StockAdjustment)
        {
            AddFact("PostedQuantity", line => line.PostedQuantity);
            AddFact("PostedValue", line => line.PostedValue);
            AddFact("ReversedQuantity", line => line.ReversedQuantity);
            AddFact("ReversedValue", line => line.ReversedValue);
        }
        if (editor.Kind == WarehouseKind.StockAdjustment) AddFact("SettlementValue", line => line.SettlementValue);
        if (editor.Kind == WarehouseKind.CommercialReturn)
        {
            AddColumn("Remaining", "WarehouseRemaining", 145, readOnly: true);
            AddFact("ValueDelta", line => line.ValueDelta);
        }
        Controls.Add(results);
        Scroll += (_, _) => PositionResults();
        Resize += (_, _) => PositionResults();
        ColumnWidthChanged += (_, _) => PositionResults();
        results.ListBox.MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) Choose(results.ListBox.IndexFromPoint(e.Location));
        };
        CellBeginEdit += (_, e) =>
        {
            if (!CanEditCell)
            {
                e.Cancel = true;
                return;
            }
            if (held is not { } pending || IsHeldCell(Rows[e.RowIndex].Cells[e.ColumnIndex], pending)) return;
            e.Cancel = true;
            // Changing CurrentCell inside CellBeginEdit would re-enter the grid's navigation.
            BeginInvoke(new Action(() =>
            {
                if (!IsDisposed && Visible && held == pending && !IsCurrentCellInEditMode) RestoreHeldEdit();
            }));
        };
        CellClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && IsLookup(Columns[e.ColumnIndex].Name))
                BeginEdit(true);
        };
        EditingControlShowing += (_, e) =>
        {
            Detach();
            editingCell = CurrentCell;
            input = e.Control;
            original = editingCell?.Value as string ?? "";
            input.TextChanged += InputChanged;
            if (held is { } pending && IsHeldCell(editingCell, pending))
            {
                held = null;
                if (input.Text == pending.Text && IsLookup(Field)) Search(pending.Text);
                else input.Text = pending.Text;
            }
            else if (IsLookup(Field)) Search("");
        };
        CellValidating += (_, e) => { if (!resetting && !ValidateInput()) e.Cancel = true; };
        CellEndEdit += (_, e) =>
        {
            if (resetting) return;
            var row = Rows[e.RowIndex];
            var line = (WarehouseDraftLine)row.Tag;
            var text = row.Cells[e.ColumnIndex].Value as string ?? "";
            if (Columns[e.ColumnIndex].Name == Quantity) line.Quantity = text;
            if (Columns[e.ColumnIndex].Name == Cost) line.Cost = text;
            Detach();
            editor.Notify();
        };
    }

    internal WarehouseDraftLine? Selected => CurrentRow?.Tag as WarehouseDraftLine;
    private bool CanEditCell => editor.CanEdit && (editor.Kind != WarehouseKind.CommercialReturn || editor.SourceReady);
    private string Field => editingCell?.OwningColumn.Name ?? "";
    private bool PendingText => input != null && input.Text != original;
    internal bool Pending => held.HasValue || PendingText;

    private Choice[]? CurrentChoices => lookupResult is { } batch && batch.Generation == lookupGeneration &&
        ReferenceEquals(batch.Cell, editingCell) && ReferenceEquals(batch.Cell, CurrentCell) &&
        ReferenceEquals(batch.Context, editor.Context) && input?.Text == batch.InputText && CanEditCell ? batch.Items : null;

    internal void Project()
    {
        bool readOnly = !CanEditCell;
        if (readOnly && input != null)
        {
            if (PendingText && editingCell?.OwningRow.Tag is WarehouseDraftLine line) held = (line, Field, input.Text);
            CancelInput();
        }
        if (ReadOnly != readOnly) ReadOnly = readOnly;
        var displayed = Rows.Cast<DataGridViewRow>().Select(row => (WarehouseDraftLine)row.Tag).ToArray();
        if (displayed.Length != editor.Lines.Count || displayed.Any(line => !editor.Lines.Contains(line)))
        {
            if (held is { } pending && !editor.Lines.Contains(pending.Line)) held = null;
            CancelInput();
            Rows.Clear();
            foreach (var line in editor.Lines) Rows[Rows.Add()].Tag = line;
        }
        if (Columns.Contains(Cost)) Columns[Cost].Visible = editor.Kind == WarehouseKind.StockCount ||
            AdjustmentColumnVisible(Cost, editor.Adjustment);
        if (Columns.Contains(Warehouse)) Columns[Warehouse].Visible = AdjustmentColumnVisible(Warehouse, editor.Adjustment);
        if (Columns.Contains("Remaining")) Columns["Remaining"].Visible = editor.SourceReady;
        foreach (var fact in facts)
            Columns[fact.Key].Visible = editor.Lines.Any(line => line.Facts is { } saved && fact.Value(saved) != null);
        foreach (DataGridViewRow row in Rows)
            if (!ReferenceEquals(row, editingCell?.OwningRow)) Render(row, (WarehouseDraftLine)row.Tag);
    }

    internal void FocusLine(WarehouseDraftLine line)
    {
        var row = Rows.Cast<DataGridViewRow>().First(r => ReferenceEquals(r.Tag, line));
        CurrentCell = row.Cells[Product];
        Focus();
        BeginEdit(true);
    }

    private void Render(DataGridViewRow row, WarehouseDraftLine line)
    {
        row.Cells[Product].Value = line.Product;
        row.Cells[Unit].Value = line.Unit;
        row.Cells[Quantity].Value = line.Quantity;
        if (Columns.Contains(Cost)) row.Cells[Cost].Value = line.Cost;
        if (Columns.Contains(Warehouse))
            row.Cells[Warehouse].Value = editor.Context?.Warehouses.FirstOrDefault(w => w.Id == line.Warehouse)?.Name ??
                (line.Warehouse == 0 ? "" : "#" + line.Warehouse);
        foreach (var fact in facts)
        {
            var wire = line.Facts == null ? null : fact.Value(line.Facts);
            var value = DisplayDecimal(wire, WarehouseEditor.Culture);
            row.Cells[fact.Key].Value = fact.Key == "BaseQuantity" && wire != null
                ? (value + " " + line.Facts!.BaseUnitName).TrimEnd() : value;
        }
        if (Columns.Contains("Remaining"))
            row.Cells["Remaining"].Value = editor.SelectedSourceLine(line) is { } source ?
                DisplayDecimal(source.RemainingBaseQuantity, WarehouseEditor.Culture) + " " + source.BaseUnitName : "";
    }

    private void AddColumn(string key, string text, int width, bool readOnly = false) =>
        Columns.Add(new KryptonDataGridViewTextBoxColumn
        {
            Name = key, HeaderText = T(text), Width = width, ReadOnly = readOnly,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });

    private void AddFact(string key, Func<WarehouseLine, string?> value)
    {
        AddColumn(key, "WarehouseFact" + key, 145, readOnly: true);
        facts.Add(key, value);
    }

    private static bool IsLookup(string field) => field is Product or Unit or Warehouse;

    private void InputChanged(object? sender, EventArgs e)
    {
        if (IsLookup(Field)) Search(input!.Text);
        editor.Notify();
    }

    private async void Search(string text)
    {
        InvalidateLookup();
        if (!CanEditCell || input is not { } control || editor.Context is not { } context ||
            editingCell is not { } cell || cell.OwningRow.Tag is not WarehouseDraftLine line) return;
        long generation = lookupGeneration;
        string inputText = control.Text;
        string field = Field;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        lookup = request;
        try
        {
            var matches = await ChoicesAsync(context, field, line, text.Trim(), request.Token);
            if (request.IsCancellationRequested || IsDisposed || generation != lookupGeneration ||
                !ReferenceEquals(cell, editingCell) || !ReferenceEquals(cell, CurrentCell) ||
                !ReferenceEquals(context, editor.Context) || input?.Text != inputText || !CanEditCell) return;
            lookupResult = (generation, cell, context, inputText, matches);
            foreach (var match in matches) results.Items.Add(match);
            results.SelectedIndex = matches.Length == 0 ? -1 : 0;
            PositionResults();
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (BackendException error)
        {
            if (!request.IsCancellationRequested && ReferenceEquals(lookup, request) && ReferenceEquals(context, editor.Context))
                editor.Show("Session" + error.Failure);
        }
        finally { if (ReferenceEquals(lookup, request)) lookup = null; }
    }

    private async Task<Choice[]> ChoicesAsync(SessionContext context, string field, WarehouseDraftLine line, string text,
        CancellationToken token)
    {
        bool Contains(string value) => WarehouseEditor.Culture.CompareInfo.IndexOf(value, text,
            System.Globalization.CompareOptions.IgnoreCase) >= 0;
        if (field == Warehouse)
            return context.Warehouses.Where(w => Contains(w.Name)).Select(w => new Choice(w.Id, w.Name)).ToArray();
        if (editor.Kind == WarehouseKind.CommercialReturn)
        {
            if (field == Product)
                return editor.EligibleSourceLines(line).Where(source => Contains(source.ProductName) || Contains(source.Id))
                    .Select(source => new Choice(0, source.Id + " · " + source.ProductName + " (" +
                        DisplayDecimal(source.RemainingBaseQuantity, WarehouseEditor.Culture) + " " + source.BaseUnitName + ")", source: source)).ToArray();
            if (editor.SelectedSourceLine(line) is not { } selected) return [];
            return new[] { new Choice(selected.UnitMeasureId, selected.UnitName), new Choice(selected.BaseUnitMeasureId, selected.BaseUnitName) }
                .Where(item => Contains(item.Label)).GroupBy(item => item.Id).Select(group => group.First()).ToArray();
        }
        var page = await reads.FindAsync(context, field == Product ? LookupKind.PhysicalProduct : LookupKind.UnitMeasure,
            text.Length == 0 ? null : text, 0, 20, token);
        return page.Items.Select(item => new Choice(item.Id, MasterListPane.Caption(item), item.BaseUnitMeasureId)).ToArray();
    }

    private void PositionResults()
    {
        if (CurrentChoices is not { Length: > 0 } choices || results.Items.Count != choices.Length)
        {
            results.Hide();
            return;
        }
        var cell = editingCell!;
        var rect = GetCellDisplayRectangle(cell.ColumnIndex, cell.RowIndex, true);
        int width = Math.Min(ClientSize.Width, Math.Max(rect.Width, Font.Height * 19));
        int below = ClientSize.Height - rect.Bottom;
        int height = Math.Min(Math.Max(below, rect.Top), (Font.Height + 10) * Math.Min(7, choices.Length) + 6);
        if (rect.IsEmpty || height <= 0 || width <= 0) { results.Hide(); return; }
        results.Bounds = new Rectangle(Math.Max(0, Math.Min(rect.Left, ClientSize.Width - width)),
            below >= height ? rect.Bottom : rect.Top - height, width, height);
        results.Show();
        results.BringToFront();
    }

    private void Choose(int index)
    {
        if (CurrentChoices is not { } choices || index < 0 || index >= choices.Length || !results.Visible ||
            editingCell?.OwningRow.Tag is not WarehouseDraftLine line) return;
        var choice = choices[index];
        var field = Field;
        CancelInput();
        switch (field)
        {
            case Product when choice.Source is { } source:
                line.SourceId = source.Id;
                line.Product = source.ProductName;
                line.UnitId = source.UnitMeasureId;
                line.Unit = source.UnitName;
                break;
            case Product when line.ProductId != choice.Id:
                line.ProductId = choice.Id;
                line.Product = choice.Label;
                line.UnitId = choice.BaseUnit ?? 0;
                line.Unit = line.UnitId == 0 ? "" : "#" + line.UnitId;
                break;
            case Unit:
                line.UnitId = choice.Id;
                line.Unit = choice.Label;
                break;
            case Warehouse:
                line.Warehouse = choice.Id;
                break;
        }
        editor.Notify();
        Focus();
    }

    private bool ValidateInput()
    {
        if (!PendingText) return true;
        if (IsLookup(Field)) return false;
        if (Field == Cost && string.IsNullOrWhiteSpace(input!.Text)) return true;
        return InputDecimal(input!.Text, WarehouseEditor.Culture, Field == Cost || editor.Kind == WarehouseKind.StockCount) != null;
    }

    internal bool Finish()
    {
        RestoreHeldEdit();
        if (held.HasValue) return false;
        if (!IsCurrentCellInEditMode || ValidateInput() && EndEdit()) return true;
        input?.Focus();
        editor.Show("WarehouseInvalidLine");
        return false;
    }

    internal bool PrepareAdjustmentChange(AdjustmentKind kind)
    {
        if (AdjustmentColumnVisible(held?.Field ?? Field, kind)) return true;
        if (!Pending)
        {
            CancelInput();
            return true;
        }

        RestoreHeldEdit();
        input?.Focus();
        return false;
    }

    private static bool AdjustmentColumnVisible(string field, AdjustmentKind kind) => field switch
    {
        Cost => kind == AdjustmentKind.Positive,
        Warehouse => kind != AdjustmentKind.Scrap,
        _ => true
    };

    private static bool IsHeldCell(DataGridViewCell? cell, (WarehouseDraftLine Line, string Field, string Text) pending) =>
        ReferenceEquals(cell?.OwningRow.Tag, pending.Line) && cell?.OwningColumn.Name == pending.Field;

    private void RestoreHeldEdit()
    {
        if (held is not { } pending || !CanEditCell || ReadOnly) return;
        var row = Rows.Cast<DataGridViewRow>().FirstOrDefault(item => ReferenceEquals(item.Tag, pending.Line));
        if (row == null || !row.Cells[pending.Field].Visible) return;
        CurrentCell = row.Cells[pending.Field];
        Focus();
        BeginEdit(true);
    }

    private void Detach()
    {
        if (input != null) input.TextChanged -= InputChanged;
        input = null;
        editingCell = null;
        InvalidateLookup();
    }

    private void InvalidateLookup()
    {
        lookupGeneration++;
        lookupResult = null;
        results.Hide();
        results.Items.Clear();
        var request = lookup;
        lookup = null;
        request?.Cancel();
    }

    private void CancelInput()
    {
        resetting = true;
        try { if (IsCurrentCellInEditMode) CancelEdit(); }
        finally { resetting = false; Detach(); }
    }

    private bool HandleKey(Keys key)
    {
        if (key == Keys.Escape && (input != null || held is { } pending && IsHeldCell(CurrentCell, pending)))
        {
            held = null;
            CancelInput();
            editor.Notify();
            return true;
        }
        if (!results.Visible || CurrentChoices is not { Length: > 0 } choices) return false;
        if (key is Keys.Down or Keys.Up)
        {
            results.SelectedIndex = Math.Max(0, Math.Min(choices.Length - 1,
                results.SelectedIndex + (key == Keys.Down ? 1 : -1)));
            return true;
        }
        if (key != Keys.Enter || results.SelectedIndex < 0) return false;
        Choose(results.SelectedIndex);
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

    private sealed class Choice(int id, string label, int? baseUnit = null, WarehouseSourceLine? source = null)
    {
        internal int Id { get; } = id;
        internal string Label { get; } = label;
        internal int? BaseUnit { get; } = baseUnit;
        internal WarehouseSourceLine? Source { get; } = source;
        public override string ToString() => Label;
    }
}
