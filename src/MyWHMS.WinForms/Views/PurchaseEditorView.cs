using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class PurchaseEditorView : AppUserControl, IAsyncEditor
{
    private readonly PageSession page;
    private readonly IClientSession session;
    private readonly IPurchasingDocuments documents;
    private readonly IPurchasingMasterApi masters;
    private readonly IPurchasingReads reads;
    private readonly PurchaseEditor model;
    private readonly PurchaseLinesGrid grid;
    private readonly KryptonPanel body = new() { Dock = DockStyle.Fill };
    private readonly KryptonWrapLabel feedback = new() { Dock = DockStyle.Bottom, AutoSize = true, Name = "purchaseFeedback" };
    private readonly KryptonLabel summary = new() { AutoSize = true, Dock = DockStyle.Top };
    private readonly KryptonTextBox date = Field("PurchaseDate");
    private readonly KryptonComboBox warehouse = new()
    {
        Name = "purchaseWarehouse", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList,
        DisplayMember = nameof(SessionWarehouse.Name)
    };
    private readonly KryptonTextBox party;
    private readonly KryptonTextBox tax = Field("MasterPageTax", readOnly: true);
    private readonly KryptonTextBox source;
    private readonly KryptonTextBox reason = Field("PurchaseReason");
    private readonly KryptonButton chooseParty;
    private readonly KryptonButton chooseTax = Button("MasterChoose", "purchaseTax");
    private readonly KryptonButton clearTax = Button("MasterClear", "purchaseClearTax");
    private readonly KryptonButton chooseSource = Button("MasterChoose", "purchaseSourceOrder");
    private readonly KryptonButton save = Button("Save", "purchaseSave");
    private readonly KryptonButton add = Button("PurchaseAddLine");
    private readonly KryptonButton remove = Button("PurchaseRemoveLine");
    private readonly KryptonButton refresh = Button("MasterReload", "purchaseRefresh");
    private readonly KryptonButton inspect = Button("MasterCheckOutcome", "purchaseInspect");
    private readonly KryptonButton retry = Button("PurchaseRetry", "purchaseRetry");
    private readonly KryptonButton accept = Button("PurchaseReviewComparison");
    private readonly KryptonButton amounts = Button("PurchaseCommandAmounts");
    private readonly KryptonButton openCanonical = Button("PurchaseOpenCanonical");
    private readonly Dictionary<PurchaseAction, KryptonButton> transitions = new();
    private readonly MasterDefinition partyDefinition;
    private string SourceCaption => Kind.IsSales() ? "SalesSourceOrder" : "PurchaseSourceOrder";
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observed;
    private bool projecting;

    internal PurchaseEditorView(PageSession page, PurchaseKind kind, SessionBinding owner, IClientSession session,
        IPurchasingDocuments documents, IPurchasingMasterApi masters, IPurchasingReads reads, string? sourceOrderHint)
    {
        this.page = page;
        this.session = session;
        this.documents = documents;
        this.masters = masters;
        this.reads = reads;
        model = new PurchaseEditor(kind, page.PurchaseId, owner, session, documents, page.Lifetime, sourceOrderHint);
        partyDefinition = kind.IsSales() ? MasterDefinitions.Customer : MasterDefinitions.Vendor;
        var partyCaption = "MasterPage" + partyDefinition.Key;
        party = Field(partyCaption, readOnly: true);
        chooseParty = Button("MasterChoose", kind.IsSales() ? "salesCustomer" : "purchaseVendor");
        source = Field(SourceCaption, readOnly: true);
        grid = new PurchaseLinesGrid(model, page.Lifetime, LookupAsync);
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Color.Transparent
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddField(header, "MasterPageWarehouse", warehouse);
        AddField(header, "PurchaseDate", date);
        if (model.IsOrder)
        {
            AddField(header, partyCaption, ReferenceField(party, chooseParty));
            AddField(header, "MasterPageTax", ReferenceField(tax, chooseTax, clearTax));
        }
        else
        {
            AddField(header, SourceCaption, ReferenceField(source, chooseSource));
        }
        var scroll = new KryptonPanel { Dock = DockStyle.Top, AutoScroll = true, Height = 150, Padding = new Padding(6, 0, 6, 0) };
        scroll.Controls.Add(header);
        var actions = new KryptonTableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3 };
        foreach (var action in new[] { save, add, remove }) actions.Controls.Add(action);
        var workflow = new KryptonTableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 3 };
        foreach (var action in new[] { PurchaseAction.Confirm, PurchaseAction.Cancel,
            model.IsOrder ? PurchaseAction.Close : PurchaseAction.Post })
            AddTransition(workflow, action);
        if (!model.IsOrder)
        {
            AddTransition(workflow, PurchaseAction.Reverse);
            workflow.Controls.Add(reason);
            reason.Width = 215;
            reason.MaxLength = 250;
            reason.CueHint.CueHintText = T("PurchaseReason");
        }
        var recovery = new KryptonTableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 6 };
        foreach (var item in new[] { refresh, inspect, retry, accept, amounts, openCanonical }) recovery.Controls.Add(item);
        body.Controls.Add(grid);
        body.Controls.Add(workflow);
        body.Controls.Add(scroll);
        body.Controls.Add(actions);
        body.Controls.Add(summary);
        Controls.Add(body);
        Controls.Add(recovery);
        Controls.Add(feedback);

        model.PropertyChanged += (_, _) => Project();
        model.Replaced += grid.ReplaceLines;
        model.ServerChanged += NotifyServerChanged;
        model.OrderChanged += id => OrderChanged?.Invoke(Kind, id);
        grid.Edited += model.Notify;
        grid.CurrentCellChanged += (_, _) =>
        {
            if (!projecting) remove.Enabled = model.CanEdit && grid.SelectedLine != null;
        };
        date.TextChanged += (_, _) =>
        {
            if (projecting || !model.CanEdit) return;
            model.Date = date.Text;
            model.Notify();
        };
        warehouse.SelectedIndexChanged += (_, _) =>
        {
            if (projecting || !model.CanEdit || !model.IsOrder) return;
            model.WarehouseId = (warehouse.SelectedItem as SessionWarehouse)?.Id ?? 0;
            model.Notify();
        };
        chooseParty.Click += (_, _) => ChooseMaster(partyDefinition, selected =>
        {
            model.PartyId = selected.Id;
            model.PartyName = MasterListPane.Caption(selected);
        });
        chooseTax.Click += (_, _) => ChooseMaster(MasterDefinitions.Tax, selected =>
        {
            model.TaxId = selected.Id;
            model.TaxName = selected.Name;
        });
        clearTax.Click += (_, _) =>
        {
            if (!model.CanEdit || !MasterDefinitions.Tax.CanList(model.Context)) return;
            model.TaxId = null;
            model.TaxName = "";
            model.Notify();
        };
        chooseSource.Click += async (_, _) => await ChooseSourceAsync();
        add.Click += (_, _) =>
        {
            if (grid.Finish() && model.AddLine() is { } line) grid.Append(line, focus: true);
        };
        remove.Click += (_, _) => { if (model.CanEdit) grid.RemoveSelection(); };
        save.Click += async (_, _) => await TrySaveAsync();
        refresh.Click += async (_, _) => await RefreshAsync();
        inspect.Click += async (_, _) => await ExecuteAsync(model.Inspect);
        retry.Click += async (_, _) => await ExecuteAsync(model.Retry);
        accept.Click += (_, _) =>
        {
            if (model.Comparison is { } comparison && ReviewComparison(comparison))
                model.AcceptComparison(comparison);
        };
        openCanonical.Click += (_, _) =>
        {
            if (model.CanRead && page.LinkedPurchaseId is { } id) OpenCanonical?.Invoke(id);
        };
        amounts.Click += (_, _) =>
        {
            if (!model.CanRead || model.LastAcknowledgement?.Amounts is not { Length: > 0 } rows) return;
            Review(T("PurchaseCommandAmounts"), "",
                [T("PurchaseLineId"), T("PurchaseAcquisitionAmount")],
                rows.Select(row => new[] { row.LineId, PurchasingFormat.DisplayDecimal(row.Amount, model.Culture) }),
                acceptVersion: false);
        };
        Project();
    }

    internal event EventHandler? Changed;
    internal event Action<PurchaseKind>? ServerChanged;
    internal event Action<PurchaseKind, string>? OrderChanged;
    internal event Action<string>? OpenCanonical;
    internal string? DocumentId => model.Id;
    internal string? DocumentNumber => model.CanRead ? model.Number : null;
    internal PurchaseKind Kind => model.Kind;
    internal void InvalidateDependency(string orderId)
    {
        if (model.InvalidateDependency(orderId)) grid.InvalidateLookup();
    }
    internal void ProjectPurchaseLink() => model.SetLinkedToAnotherTab(page.LinkedPurchaseId != null);
    public bool IsDirty => model.IsDirty || grid.Pending;
    public bool BlocksClose => model.BlocksClose;
    public bool CanSave => model.SaveAllowed && IsDirty && !model.Save.IsRunning;

    public async Task<bool> TrySaveAsync()
    {
        if (!CanSave || !grid.Finish()) return false;
        if (!model.IsDirty) return true;
        await ExecuteAsync(model.Save);
        if (!IsDisposed && model.InvalidLine is { } id) grid.FocusLine(id);
        return !IsDisposed && model.LastSaveSucceeded && !IsDirty && !BlocksClose;
    }

    private async Task ExecuteAsync(CommunityToolkit.Mvvm.Input.IAsyncRelayCommand command)
    {
        if (!command.CanExecute(null)) return;
        try { await command.ExecuteAsync(null); }
        catch (OperationCanceledException) when (page.Lifetime.IsCancellationRequested) { }
        if (!IsDisposed) Project();
    }

    private void NotifyServerChanged() => ServerChanged?.Invoke(model.Kind);

    private static KryptonTextBox Field(string caption, bool readOnly = false) =>
        new() { Dock = DockStyle.Fill, AccessibleName = T(caption), Name = caption, ReadOnly = readOnly };

    private static KryptonButton Button(string caption, string? name = null) =>
        new() { Text = T(caption), Name = name ?? caption, AutoSize = true };

    private static Control ReferenceField(Control value, params KryptonButton[] actions)
    {
        var layout = new KryptonTableLayoutPanel { ColumnCount = actions.Length + 1, AutoSize = true, Dock = DockStyle.Fill };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.Controls.Add(value, 0, 0);
        for (int i = 0; i < actions.Length; i++)
        {
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.Controls.Add(actions[i], i + 1, 0);
        }
        return layout;
    }

    private static void AddField(TableLayoutPanel layout, string caption, Control input)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new KryptonLabel { Text = T(caption), Anchor = AnchorStyles.Left }, 0, row);
        layout.Controls.Add(input, 1, row);
    }

    private void AddTransition(KryptonTableLayoutPanel strip, PurchaseAction action)
    {
        var button = Button(Kind == PurchaseKind.SalesOrder && action == PurchaseAction.Close
            ? "SalesActionClose" : "PurchaseAction" + action);
        transitions.Add(action, button);
        strip.Controls.Add(button);
        button.Click += async (_, _) =>
        {
            if (!IsDirty && model.CanTransition(action) && Ask(T("PurchaseConfirmAction", button.Text)))
                await model.TransitionAsync(action, reason.Text);
        };
    }

    private bool Ask(string question) => KryptonMessageBox.Show(FindForm(), question,
        T(Kind.IsSales() ? PageContent.DocumentPage(Kind, "Editor") : "MasterPurchasing"),
        KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Question) == DialogResult.Yes;

    private bool ReviewComparison(PurchaseComparison comparison)
    {
        var row = comparison.Detail.Entity!;
        string Value(PurchaseComparisonRow field, string? value) =>
            field.Field == "PurchaseState" && int.TryParse(value, out int state)
                ? PurchaseBrowseView.State(model.Kind, state) : value ?? "—";
        return Review(T("MasterCheckOutcome"), row.Number + Environment.NewLine + T("PurchaseAcceptComparison"),
            [T("MasterFieldName"), T("PurchaseSubmittedValues"), T("PurchaseServerValues")],
            comparison.Rows.Select(field => new[]
            {
                field.LineId == null ? T(field.Field) : T("PurchaseComparisonLine", field.LineId, T(field.Field)),
                Value(field, field.Submitted), Value(field, field.Current)
            }), acceptVersion: true);
    }

    private bool Review(string title, string message, string[] columns, IEnumerable<string[]> rows, bool acceptVersion)
    {
        var context = model.Context;
        using var dialog = new AppForm { Text = title, ClientSize = new Size(740, 380), StartPosition = FormStartPosition.CenterParent };
        var list = new KryptonListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
        foreach (var column in columns) list.Columns.Add(column, Math.Max(120, TextRenderer.MeasureText(column, Font).Width + 22));
        list.Items.AddRange(rows.Select(row => new ListViewItem(row)).ToArray());
        if (acceptVersion) list.Columns[0].Width = 330;
        var close = Button(acceptVersion ? "Cancel" : "CloseWindow");
        close.Dock = DockStyle.Bottom;
        close.DialogResult = DialogResult.Cancel;
        dialog.CancelButton = close;
        dialog.Controls.Add(list);
        if (message.Length > 0)
            dialog.Controls.Add(new KryptonWrapLabel { Text = message, Dock = DockStyle.Top, AutoSize = true });
        dialog.Controls.Add(close);
        if (acceptVersion)
        {
            var use = Button("PurchaseUseServer");
            use.Dock = DockStyle.Bottom;
            use.DialogResult = DialogResult.OK;
            dialog.Controls.Add(use);
        }
        void CancelIfChanged(object? sender, EventArgs args) => dispatcher?.TryPost(() =>
        {
            if (!dialog.IsDisposed && !ReferenceEquals(context, model.Context)) dialog.Close();
        });
        session.StateChanged += CancelIfChanged;
        try { return dialog.ShowDialog(FindForm()) == DialogResult.OK && ReferenceEquals(context, model.Context); }
        finally { session.StateChanged -= CancelIfChanged; }
    }

    private async Task RefreshAsync()
    {
        if (!model.CanRefresh) return;
        if (!model.BlocksClose && IsDirty && model.Id != null)
        {
            if (model.DependencyStale && !model.RevisionConflict)
            {
                await model.RefreshAsync(discardEdits: false, preserveEdits: true);
                return;
            }
            if (!Ask(T("PurchaseDiscardReload")))
            {
                if (!model.IsOrder) await model.RefreshAsync(discardEdits: false, sourceOnly: true);
                return;
            }
            await model.RefreshAsync(discardEdits: true);
        }
        else await model.RefreshAsync(discardEdits: false);
    }

    private void ChooseMaster(MasterDefinition definition, Action<LookupItem> selected)
    {
        if (!model.CanEdit || model.Context is not { } context || !definition.CanList(context)) return;
        using var dialog = new MasterLookupDialog(definition, session, context, masters, page.Lifetime);
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK && model.CanEdit &&
            ReferenceEquals(context, model.Context) && dialog.Selection is { } item)
        {
            selected(item);
            model.Notify();
        }
    }

    private async Task ChooseSourceAsync()
    {
        if (!CanChooseSource || model.Context is not { } context) return;
        using var dialog = new AppForm
        {
            Text = T(SourceCaption), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            ClientSize = new Size(680, 420), MinimizeBox = false
        };
        using var list = new PurchaseBrowseView(Kind.ParentOrder(), context.Binding, session, documents, reads,
            page.Lifetime, confirmedOrders: true) { Dock = DockStyle.Fill };
        PurchaseDocument? selected = null;
        list.Opened += order =>
        {
            selected = order;
            dialog.DialogResult = DialogResult.OK;
        };
        dialog.Controls.Add(list);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || selected == null ||
            !ReferenceEquals(context, model.Context) || !CanChooseSource) return;
        if (model.SourceId != null && model.SourceId != selected.Id &&
            (model.Lines.Count > 0 || grid.Pending) &&
            !Ask(T(Kind.IsSales() ? "SalesChangeParent" : "PurchaseChangeParent"))) return;
        await model.SelectSourceAsync(selected);
    }

    private bool CanChooseSource => model.CanEdit && model.Id == null &&
        PurchasingDocuments.Allows(model.Context, Kind.ParentOrder(), "List") &&
        PurchasingDocuments.Allows(model.Context, Kind.ParentOrder(), "Retrieve");

    private async Task<IReadOnlyList<PurchaseCellChoice>> LookupAsync(string field, PurchaseDraftLine line,
        string query, CancellationToken token)
    {
        if (model.Context is not { } context || !model.CanEdit) return [];
        if (field == PurchaseLinesGrid.Source)
            return model.EligibleLines(line).Where(item => query.Length == 0 || item.LineId.IndexOf(query, StringComparison.Ordinal) >= 0 ||
                model.Culture.CompareInfo.IndexOf(item.ProductName, query, CompareOptions.IgnoreCase) >= 0)
                .Select(item => new PurchaseCellChoice(item.LineId, item.LineId + " · " + item.ProductName + " (" +
                    PurchasingFormat.DisplayDecimal(model.SourceQuantity(item), model.Culture) + " " + item.BaseUnitName + ")"))
                .Take(18).ToArray();
        var definition = field == PurchaseLinesGrid.Product ? MasterDefinitions.Product : MasterDefinitions.UnitMeasure;
        if (!definition.CanList(context)) throw new BackendException(BackendFailure.Denied);
        var page = await masters.LookupAsync(context, definition, query.Length == 0 ? null : query, 0, 18, token);
        if (!ReferenceEquals(context, model.Context)) throw new BackendException(BackendFailure.ObsoleteContext);
        return page.Items.Select(item => new PurchaseCellChoice(item.Id.ToString(CultureInfo.InvariantCulture),
            MasterListPane.Caption(item), item.BaseUnitMeasureId)).ToArray();
    }

    private void Project()
    {
        if (projecting || IsDisposed || page.Lifetime.IsCancellationRequested) return;
        projecting = true;
        try
        {
            grid.Project();
            body.Visible = model.CanRead;
            if (model.CanRead)
            {
                if (date.Text != model.Date) date.Text = model.Date;
                date.ReadOnly = !model.CanEdit;
                if ((warehouse.SelectedItem as SessionWarehouse)?.Id != model.WarehouseId)
                    warehouse.SelectedItem = warehouse.Items.Cast<SessionWarehouse>().FirstOrDefault(item => item.Id == model.WarehouseId);
                warehouse.Enabled = model.IsOrder && model.CanEdit;
                party.Text = model.PartyName;
                tax.Text = model.TaxName.Length > 0 ? model.TaxName : model.TaxId is int id ? "#" + id : "";
                source.Text = model.SourceNumber;
                summary.Text = Summary();
            }
            chooseParty.Enabled = model.CanEdit && partyDefinition.CanList(model.Context);
            chooseTax.Enabled = model.CanEdit && MasterDefinitions.Tax.CanList(model.Context);
            clearTax.Enabled = chooseTax.Enabled && model.TaxId != null;
            chooseSource.Enabled = CanChooseSource;
            add.Enabled = model.CanEdit && (model.IsOrder || model.HasSourceLines);
            remove.Enabled = model.CanEdit && grid.SelectedLine != null;
            refresh.Visible = refresh.Enabled = model.CanRefresh;
            save.Enabled = CanSave;
            foreach (var pair in transitions)
                pair.Value.Enabled = !IsDirty && model.CanTransition(pair.Key);
            if (transitions.TryGetValue(PurchaseAction.Reverse, out var reverse))
            {
                reason.Enabled = reverse.Enabled;
                reason.Visible = reverse.Enabled;
            }
            inspect.Visible = inspect.Enabled = model.CanInspect;
            retry.Visible = retry.Enabled = model.CanRetry;
            accept.Visible = accept.Enabled = model.CanAcceptComparison;
            amounts.Visible = amounts.Enabled = model.CanRead && model.LastAcknowledgement?.Amounts is { Length: > 0 };
            openCanonical.Visible = openCanonical.Enabled = model.CanRead && model.LinkedToAnotherTab;
            var notice = model.Busy ? T("MasterLoading") : model.Status.Length > 0 ? T(model.Status) : "";
            if (model.ComparisonRevision is { } rev && model.ComparisonState is int state)
                notice += " " + T("PurchaseComparisonDetails", rev, PurchaseBrowseView.State(model.Kind, state));
            string failure = model.ErrorCode is { } code && T("PurchaseError" + code) != "PurchaseError" + code
                ? T("PurchaseError" + code) : model.Error is { } error ? T("Session" + error) : "";
            if (!model.CanRead) failure = T("MasterSessionRequired");
            if (model.OutcomeCheckBlocked) failure = T("PurchaseOutcomeCheckBlocked");
            var dependency = model.DependencyStale ? T(Kind.IsSales() ? "SalesRelatedRefresh" : "PurchaseRelatedRefresh") : "";
            var link = model.LinkedToAnotherTab ? T("PurchaseLinkedReceipt") : "";
            feedback.Text = string.Join(" ", new[] { notice, failure, dependency, link }.Where(value => value.Length > 0));
            Changed?.Invoke(this, EventArgs.Empty);
        }
        finally { projecting = false; }
    }

    private string Summary()
    {
        var row = model.Snapshot?.Entity;
        if (row == null) return T("PurchaseStateDraft");
        var text = row.Number + " · " + PurchaseBrowseView.State(model.Kind, row.State) + " · " + T("PurchaseRevision", row.Revision);
        if (row.Total != null)
        {
            string Amount(string? value) => PurchasingFormat.DisplayDecimal(value, model.Culture);
            text += " · " + T("PurchaseTotals", Amount(row.Subtotal), Amount(row.TaxAmount), Amount(row.Total), row.ConfirmedCurrency ?? "");
        }
        if (Kind == PurchaseKind.Delivery && row.ConfirmedCurrency is { Length: > 0 } currency)
            text += " · " + T("SalesStockCurrency", currency);
        if (model.LastAcknowledgement is { Amounts: { Length: > 0 } amounts } acknowledgement &&
            acknowledgement.Revision == row.Revision)
            text += " · " + T("PurchaseBookedLines", amounts.Length);
        return text;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, page.Lifetime);
        session.StateChanged += OnSessionChanged;
        dispatcher.TryPost(UpdateContext);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= OnSessionChanged;
        dispatcher = null;
        observed = null;
        base.OnHandleDestroyed(e);
    }

    private void OnSessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(UpdateContext);

    private async void UpdateContext()
    {
        var context = model.Context;
        if (ReferenceEquals(context, observed)) return;
        observed = context;
        projecting = true;
        try
        {
            warehouse.Items.Clear();
            warehouse.Items.Add(new SessionWarehouse(0, ""));
            if (context != null) foreach (var item in context.Warehouses) warehouse.Items.Add(item);
        }
        finally { projecting = false; }
        grid.InvalidateLookup();
        model.AuthorizationChanged();
        if (model.CanRefresh && model.Snapshot == null && !model.BlocksClose)
            await model.RefreshAsync(discardEdits: false);
        else if (model.CanRefresh && !model.IsOrder && model.SourceId != null && model.CanEdit)
            await model.RefreshAsync(discardEdits: false, sourceOnly: true);
    }
}
