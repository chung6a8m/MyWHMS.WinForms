using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;
using static MyWHMS.WinForms.Views.WarehouseBrowseView;

namespace MyWHMS.WinForms.Views;

internal sealed class WarehouseEditorView : AppUserControl, IAsyncEditor
{
    private readonly PageSession page;
    private readonly IClientSession session;
    private readonly IWarehouseDocuments api;
    private readonly WarehouseEditor model;
    private readonly WarehouseLinesGrid grid;
    private readonly KryptonTableLayoutPanel body = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
    private readonly KryptonTableLayoutPanel header = new() { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
    private readonly KryptonTextBox date = new() { Width = 140, Name = "warehouseDate" };
    private readonly KryptonComboBox warehouse = Combo("warehouseHeader");
    private readonly KryptonComboBox destination = Combo("warehouseDestination");
    private readonly KryptonComboBox adjustment = Combo("warehouseAdjustmentKind");
    private readonly KryptonComboBox returnKind = Combo("warehouseReturnKind");
    private readonly KryptonTextBox reason = new() { Width = 290, MaxLength = 250, Name = "warehouseReason" };
    private readonly KryptonButton source = Button("WarehouseChooseSource");
    private readonly KryptonWrapLabel summary = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly KryptonWrapLabel status = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly KryptonButton add = Button("PurchaseAddLine");
    private readonly KryptonButton remove = Button("PurchaseRemoveLine");
    private readonly KryptonButton save = Button("Save");
    private readonly KryptonButton refresh = Button("WarehouseRefresh");
    private readonly KryptonButton inspect = Button("MasterCheckOutcome");
    private readonly KryptonButton retry = Button("PurchaseRetry");
    private readonly KryptonButton compare = Button("PurchaseUseServer");
    private readonly KryptonButton canonical = Button("WarehouseOpenCanonical");
    private readonly Dictionary<WarehouseAction, KryptonButton> transitions = new();
    private KryptonLabel? warehouseLabel;
    private WinFormsDispatcher? dispatcher;
    private SessionContext? shownContext;
    private bool projecting;

    internal WarehouseEditorView(PageSession page, WarehouseKind kind, SessionBinding owner, IClientSession session,
        IWarehouseDocuments api, IPurchasingReads reads)
    {
        this.page = page;
        this.session = session;
        this.api = api;
        model = new WarehouseEditor(kind, page.PurchaseId, owner, session, api, page.Lifetime);
        grid = new WarehouseLinesGrid(model, reads, page.Lifetime);
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(6), ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        body.RowStyles.Add(new RowStyle(SizeType.Absolute, kind == WarehouseKind.StockAdjustment ? 158 : 130));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var scroll = new KryptonPanel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(header);
        body.Controls.Add(scroll, 0, 0);
        body.Controls.Add(grid, 0, 1);
        var actions = new KryptonPanel { AutoScroll = true, Dock = DockStyle.Fill, Height = 82 };
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, BackColor = Color.Transparent };
        buttons.Controls.AddRange([add, remove, save, refresh, compare, canonical]);
        foreach (var action in Enum.GetValues(typeof(WarehouseAction)).Cast<WarehouseAction>()
            .Where(action => action is not (WarehouseAction.Create or WarehouseAction.Update) &&
                WarehouseWorkflow.ResultState(kind, action) != 0))
        {
            string key = action is WarehouseAction.Confirm or WarehouseAction.Cancel or WarehouseAction.Post or WarehouseAction.Reverse ?
                "PurchaseAction" + action : "WarehouseAction" + action;
            var button = Button(key);
            button.Click += async (_, _) => await TransitionAsync(action, button.Text);
            transitions.Add(action, button);
            buttons.Controls.Add(button);
        }
        actions.Controls.Add(buttons);
        body.Controls.Add(actions, 0, 2);
        layout.Controls.Add(body, 0, 0);
        layout.Controls.Add(Strip(inspect, retry), 0, 1);
        layout.Controls.Add(status, 0, 2);
        Controls.Add(layout);
        Field("PurchaseDate", date);
        if (kind == WarehouseKind.StockAdjustment)
        {
            adjustment.Items.AddRange(Enum.GetValues(typeof(AdjustmentKind)).Cast<AdjustmentKind>()
                .Select(value => new Option<AdjustmentKind>(value, T("Warehouse" + value))).ToArray());
            Field("WarehouseKind", adjustment);
        }
        if (kind != WarehouseKind.CommercialReturn)
            warehouseLabel = Field(kind == WarehouseKind.WarehouseTransfer ? "WarehouseSourceWarehouse" : "MasterPageWarehouse", warehouse);
        if (kind == WarehouseKind.WarehouseTransfer) Field("WarehouseDestinationWarehouse", destination);
        if (kind == WarehouseKind.StockAdjustment) Field("WarehouseReason", reason);
        if (kind == WarehouseKind.CommercialReturn)
        {
            returnKind.Items.AddRange(Enum.GetValues(typeof(ReturnKind)).Cast<ReturnKind>()
                .Select(value => new Option<ReturnKind>(value, T("Warehouse" + value))).ToArray());
            Field("WarehouseKind", returnKind);
            Field("WarehouseReturnSource", source);
        }
        header.Controls.Add(summary, 0, header.RowCount++);
        header.SetColumnSpan(summary, 2);
        date.TextChanged += (_, _) => Input(() => model.Date = date.Text);
        reason.TextChanged += (_, _) => Input(() => model.Reason = reason.Text);
        warehouse.SelectedIndexChanged += (_, _) => Input(() => model.Warehouse = Selected<int>(warehouse));
        destination.SelectedIndexChanged += (_, _) => Input(() => model.Destination = Selected<int>(destination));
        adjustment.SelectedIndexChanged += (_, _) => ChangeAdjustmentKind();
        returnKind.SelectedIndexChanged += (_, _) =>
        {
            if (projecting || !model.CanEdit || Selected<ReturnKind>(returnKind) == model.Return) return;
            if (model.Source != null && !Ask(T("WarehouseReplaceSource"))) { Project(); return; }
            model.ChangeReturnKind(Selected<ReturnKind>(returnKind));
        };
        source.Click += async (_, _) => await PickSourceAsync();
        add.Click += (_, _) =>
        {
            if (!model.CanEdit || !grid.Finish() || Kind == WarehouseKind.CommercialReturn && !model.SourceReady) return;
            var line = new WarehouseDraftLine();
            model.Lines.Add(line);
            model.Notify();
            grid.FocusLine(line);
        };
        remove.Click += (_, _) =>
        {
            if (model.CanEdit && grid.Selected is { } line && grid.Finish())
            {
                model.Lines.Remove(line);
                model.Notify();
            }
        };
        grid.CurrentCellChanged += (_, _) => remove.Enabled = model.CanEdit && grid.Selected != null;
        save.Click += async (_, _) => await TrySaveAsync();
        refresh.Click += async (_, _) =>
        {
            if (!model.CanRefresh) return;
            bool discard = !model.BlocksClose && model.Id != null && IsDirty && Ask(T("PurchaseDiscardReload"));
            if (!discard && grid.Pending && model.CanEdit && !grid.Finish()) return;
            await model.RefreshAsync(discard, preserveGridInput: grid.Pending);
        };
        inspect.Click += async (_, _) => { if (model.CanInspect) await model.Inspect.ExecuteAsync(null); };
        retry.Click += async (_, _) =>
        {
            if (model.CanRetry && Ask(T("WarehouseConfirmRetry"))) await model.Retry.ExecuteAsync(null);
        };
        compare.Click += async (_, _) =>
        {
            if (model.Comparison is { } comparison && ReviewComparison(comparison))
                await model.AcceptComparisonAsync(comparison);
        };
        canonical.Click += (_, _) =>
        {
            if (page.LinkedPurchaseId is { } id) OpenCanonical?.Invoke(id);
        };
        model.PropertyChanged += (_, _) => Project();
        model.ServerChanged += stock => ServerChanged?.Invoke(Kind, stock);
        Project();
    }

    internal WarehouseKind Kind => model.Kind;
    internal string? DocumentId => model.Id;
    internal string? DocumentNumber => model.CanSee ? model.Detail?.Header.Number : null;
    internal event EventHandler? Changed;
    internal event Action<WarehouseKind, bool>? ServerChanged;
    internal event Action<string>? OpenCanonical;
    public bool IsDirty => model.IsDirty || grid.Pending;
    public bool BlocksClose => model.BlocksClose;
    public bool CanSave => model.CanSave || model.CanEdit && grid.Pending &&
        (Kind != WarehouseKind.CommercialReturn || model.SourceReady);

    public Task<bool> TrySaveAsync() => CanSave && grid.Finish() ? model.TrySaveAsync() : Task.FromResult(false);
    internal void InvalidateSource() => model.InvalidateSource();
    internal void ProjectLink()
    {
        model.Linked = page.LinkedPurchaseId != null;
        Project();
    }

    private void Input(Action change)
    {
        if (projecting || !model.CanEdit) return;
        change();
        model.Notify();
    }

    private void ChangeAdjustmentKind()
    {
        if (projecting || !model.CanEdit || model.Id != null ||
            adjustment.SelectedItem is not Option<AdjustmentKind> selected || selected.Value == model.Adjustment)
            return;
        if (!grid.PrepareAdjustmentChange(selected.Value))
        {
            model.Show("WarehouseResolveAdjustmentCell");
            return;
        }
        model.Adjustment = selected.Value;
        model.Show("");
    }

    private async Task TransitionAsync(WarehouseAction action, string name)
    {
        if (IsDirty || !model.CanTransition(action)) return;
        var context = model.Context;
        string? value = null;
        if (action.Reversal() || action == WarehouseAction.Receive)
        {
            using var dialog = new AppForm { Text = name, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(465, 130) };
            var input = new KryptonTextBox { Dock = DockStyle.Fill, MaxLength = action.Reversal() ? 250 : 10 };
            var label = new KryptonWrapLabel { Text = T(action.Reversal() ? "WarehouseReversalReason" : "WarehouseReceiptDateOptional"), AutoSize = true };
            var accept = Button("WarehouseApplyAction");
            accept.DialogResult = DialogResult.OK;
            var cancel = Button("Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            var fields = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), RowCount = 3, ColumnCount = 1 };
            fields.Controls.Add(label, 0, 0);
            fields.Controls.Add(input, 0, 1);
            fields.Controls.Add(Strip(accept, cancel), 0, 2);
            dialog.Controls.Add(fields);
            dialog.AcceptButton = accept;
            dialog.CancelButton = cancel;
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            value = input.Text.Trim();
        }
        else if (!Ask(T("PurchaseConfirmAction", name))) return;
        if (!ReferenceEquals(context, model.Context)) return;
        await model.TransitionAsync(action, action.Reversal() ? value : null, action == WarehouseAction.Receive ? value : null);
    }

    private async Task PickSourceAsync()
    {
        if (!model.CanEdit || model.Id != null || model.Context is not { } context) return;
        using var dialog = new AppForm
        {
            Text = T("WarehouseChooseSource"), ClientSize = new Size(660, 440), StartPosition = FormStartPosition.CenterParent
        };
        using var list = new WarehouseBrowseView(Kind, context.Binding, session, api, page.Lifetime, model.Return);
        WarehouseSource? selection = null;
        list.SelectSource += selected =>
        {
            selection = selected;
            dialog.DialogResult = DialogResult.OK;
        };
        dialog.Controls.Add(list);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || selection == null || !ReferenceEquals(model.Context, context)) return;
        if (model.Source is { } current && current.Id != selection.Id && model.Lines.Count > 0 &&
            !Ask(T("WarehouseReplaceSource"))) return;
        await model.SelectSourceAsync(selection);
    }

    private bool ReviewComparison(WarehouseDetail current)
    {
        var context = model.Context;
        if (context == null || !ReferenceEquals(current, model.Comparison)) return false;
        using var dialog = new AppForm
        {
            Text = T("MasterCheckOutcome"), ClientSize = new Size(760, 380), StartPosition = FormStartPosition.CenterParent
        };
        var list = new KryptonListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
        list.Columns.Add(T("PurchaseSubmittedValues"), 350);
        list.Columns.Add(T("PurchaseServerValues"), 350);
        string Line(string product, string unit, string quantity, string? warehouseName, string cost, string? sourceId) =>
            string.Join(" · ", new[] { sourceId, product, unit, quantity, warehouseName, cost }.Where(v => !string.IsNullOrWhiteSpace(v)));
        string? WarehouseName(int id) => context?.Warehouses.FirstOrDefault(w => w.Id == id)?.Name;
        var row = current.Header;
        list.Items.Add(new ListViewItem([model.Date, row.DocumentDate?.ToString("dd/MM/yyyy") ?? ""]));
        list.Items.Add(new ListViewItem([WarehouseBrowseView.State(Kind, model.Detail?.Header.State ?? 1),
            WarehouseBrowseView.State(Kind, row.State)]));
        list.Items.Add(new ListViewItem([WarehouseName(model.Warehouse) ?? "", row.SourceWarehouseName ?? row.ScrapWarehouseName ?? row.WarehouseName ?? ""]));
        if (Kind == WarehouseKind.WarehouseTransfer)
            list.Items.Add(new ListViewItem([WarehouseName(model.Destination) ?? "", row.DestinationWarehouseName ?? ""]));
        if (Kind == WarehouseKind.StockAdjustment) list.Items.Add(new ListViewItem([model.Reason, row.Reason ?? ""]));
        if (Kind == WarehouseKind.CommercialReturn) list.Items.Add(new ListViewItem([model.Source?.Number ?? "", row.SourceNumber ?? ""]));
        for (int index = 0; index < Math.Max(model.Lines.Count, current.Lines.Length); index++)
        {
            var draft = model.Lines.ElementAtOrDefault(index);
            var saved = current.Lines.ElementAtOrDefault(index);
            list.Items.Add(new ListViewItem([draft == null ? "" : Line(draft.Product, draft.Unit, draft.Quantity,
                    WarehouseName(draft.Warehouse), draft.Cost, draft.SourceId),
                saved == null ? "" : Line(saved.ProductName, saved.UnitName,
                    PurchasingFormat.DisplayDecimal(saved.Quantity ?? saved.CountedQuantity, WarehouseEditor.Culture),
                    saved.WarehouseName, PurchasingFormat.DisplayDecimal(saved.BaseUnitCost, WarehouseEditor.Culture), saved.SourceLineId)]));
        }
        var use = Button("PurchaseUseServer");
        use.DialogResult = DialogResult.OK;
        var cancel = Button("Cancel");
        cancel.DialogResult = DialogResult.Cancel;
        var actions = Strip(use, cancel);
        actions.Dock = DockStyle.Bottom;
        dialog.Controls.Add(list);
        dialog.Controls.Add(new KryptonWrapLabel { Text = T("WarehouseCompare", current.Header.Revision), Dock = DockStyle.Top, AutoSize = true });
        dialog.Controls.Add(actions);
        dialog.CancelButton = cancel;
        void CloseIfObsolete(object? sender, EventArgs args) => dispatcher?.TryPost(() =>
        {
            if (!dialog.IsDisposed && !ReferenceEquals(context, model.Context)) dialog.Close();
        });
        session.StateChanged += CloseIfObsolete;
        try
        {
            return ReferenceEquals(context, model.Context) && ReferenceEquals(current, model.Comparison) &&
                dialog.ShowDialog(FindForm()) == DialogResult.OK && ReferenceEquals(context, model.Context);
        }
        finally { session.StateChanged -= CloseIfObsolete; }
    }

    private bool Ask(string question) => KryptonMessageBox.Show(FindForm(), question, T(Kind + "Editor"),
        KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Question) == DialogResult.Yes;

    private void Project()
    {
        if (projecting || IsDisposed) return;
        projecting = true;
        try
        {
            grid.Project();
            body.Visible = model.CanSee;
            if (!ReferenceEquals(shownContext, model.Context))
            {
                shownContext = model.Context;
                foreach (var combo in new[] { warehouse, destination })
                {
                    combo.Items.Clear();
                    if (shownContext != null)
                        combo.Items.AddRange(shownContext.Warehouses.Select(w => new Option<int>(w.Id, w.Name)).ToArray());
                }
            }
            ProjectSelection(warehouse, model.Warehouse);
            ProjectSelection(destination, model.Destination);
            ProjectSelection(adjustment, model.Adjustment);
            ProjectSelection(returnKind, model.Return);
            if (date.Text != model.Date) date.Text = model.Date;
            if (reason.Text != model.Reason) reason.Text = model.Reason;
            date.ReadOnly = reason.ReadOnly = !model.CanEdit;
            warehouse.Enabled = destination.Enabled = model.CanEdit;
            adjustment.Enabled = returnKind.Enabled = model.CanEdit && model.Id == null;
            if (Kind == WarehouseKind.StockAdjustment)
                warehouseLabel!.Visible = warehouse.Visible = model.Adjustment == AdjustmentKind.Scrap;
            if (warehouseLabel != null && Kind == WarehouseKind.StockAdjustment)
                warehouseLabel.Text = T("WarehouseScrapWarehouse");
            source.Enabled = model.CanEdit && model.Id == null;
            source.Text = model.Source?.ToString() ?? T("WarehouseChooseSource");
            var row = model.Detail?.Header;
            summary.Text = row == null ? "" : string.Join(" · ", new[]
            {
                row.Number, WarehouseBrowseView.State(Kind, row.State), row.ConfirmedCurrency ?? row.Currency,
                row.ReceiptDate is { } received ? T("WarehouseReceiptDate", received.ToString("dd/MM/yyyy")) : null,
                Kind == WarehouseKind.StockCount && row.State == 3 && row.HasVariance == false ? T("WarehouseNoVariance") : null
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
            add.Enabled = model.CanEdit && (Kind != WarehouseKind.CommercialReturn || model.SourceReady);
            remove.Enabled = add.Enabled && grid.Selected != null;
            save.Enabled = CanSave;
            refresh.Enabled = model.CanRefresh;
            inspect.Enabled = model.CanInspect;
            retry.Enabled = model.CanRetry;
            inspect.Visible = model.CanInspect;
            retry.Visible = model.CanRetry;
            compare.Enabled = model.Comparison != null && !model.Busy;
            canonical.Visible = page.LinkedPurchaseId != null;
            foreach (var action in transitions) action.Value.Enabled = !IsDirty && model.CanTransition(action.Key);
            var errorKey = model.Error?.Code == null ? "" : "PurchaseError" + model.Error.Code;
            var error = model.Error is { } failure ? errorKey.Length > 0 && T(errorKey) != errorKey ?
                T(errorKey) : T("Session" + failure.Failure) : "";
            status.Text = string.Join(" · ", new[]
            {
                model.Busy ? T("MasterLoading") : model.Status.Length > 0 ? T(model.Status) : null,
                error,
                !model.CanSee ? T("SessionDenied") : null,
                !model.Busy && model.CanEdit && model.Source != null && !model.SourceReady ? T("WarehouseSourceStale") : null
            }.Where(value => !string.IsNullOrWhiteSpace(value)));
            Changed?.Invoke(this, EventArgs.Empty);
        }
        finally { projecting = false; }
    }

    private KryptonLabel Field(string label, Control input)
    {
        input.AccessibleName = T(label);
        var caption = new KryptonLabel { Text = T(label), AutoSize = true, Anchor = AnchorStyles.Left };
        int row = header.RowCount++;
        header.Controls.Add(caption, 0, row);
        header.Controls.Add(input, 1, row);
        return caption;
    }

    private static KryptonComboBox Combo(string name) => new() { Name = name, DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
    private static TChoice Selected<TChoice>(KryptonComboBox combo) where TChoice : struct =>
        combo.SelectedItem is Option<TChoice> selected ? selected.Value : default;
    private static void ProjectSelection<TChoice>(KryptonComboBox combo, TChoice value) where TChoice : struct
    {
        var selected = combo.Items.OfType<Option<TChoice>>().FirstOrDefault(item => EqualityComparer<TChoice>.Default.Equals(item.Value, value));
        if (!ReferenceEquals(combo.SelectedItem, selected)) combo.SelectedIndex = selected == null ? -1 : combo.Items.IndexOf(selected);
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
        model.AuthorizationChanged();
        if (model.CanRefresh && !model.BlocksClose) await model.RefreshAsync(discard: false, preserveGridInput: grid.Pending);
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        base.OnHandleDestroyed(e);
    }

    private sealed class Option<TChoice>(TChoice value, string label)
    {
        internal TChoice Value { get; } = value;
        public override string ToString() => label;
    }
}
