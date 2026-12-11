using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class WarehouseBrowseView : AppUserControl
{
    private const int PageSize = 25;
    private readonly SessionBinding owner;
    private readonly IClientSession session;
    private readonly IWarehouseDocuments api;
    private readonly DocumentExports? exports;
    private readonly CancellationToken lifetime;
    private readonly ReturnKind? sourceKind;
    private readonly KryptonListView rows = new()
    {
        Name = "warehouseResults", Dock = DockStyle.Fill, View = View.Details, MultiSelect = false, FullRowSelect = true
    };
    private readonly KryptonTextBox search = new() { Width = 235, MaxLength = 100, AccessibleName = T("Search") };
    private readonly KryptonButton find = Button("Search");
    private readonly KryptonButton open = Button("PurchaseOpen");
    private readonly KryptonButton create = Button("New");
    private readonly KryptonButton previous = Button("MasterPrevious");
    private readonly KryptonButton next = Button("MasterNext");
    private readonly KryptonButton export = Button("MasterExport");
    private readonly KryptonButton exportDetail = Button("OutputDetailExcel");
    private readonly KryptonButton exportReceipt = Button("OutputReceiptExcel");
    private readonly KryptonButton print = Button("OutputTabularPreview");
    private readonly KryptonWrapLabel status = new() { AutoSize = true, Dock = DockStyle.Fill };
    private WinFormsDispatcher? dispatcher;
    private CancellationTokenSource? loading;
    private SessionContext? observed;
    private string? filter;
    private int offset;
    private bool more;
    private bool exporting;
    private bool hasResult;

    internal WarehouseBrowseView(WarehouseKind kind, SessionBinding owner, IClientSession session,
        IWarehouseDocuments api, CancellationToken lifetime, ReturnKind? sourceKind = null, DocumentExports? exports = null)
    {
        Kind = kind;
        this.owner = owner;
        this.session = session;
        this.api = api;
        this.exports = exports;
        this.lifetime = lifetime;
        this.sourceKind = sourceKind;
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var toolbar = sourceKind == null ? Strip(search, find, open, create) : Strip(search, find, open);
        if (exports != null && sourceKind == null)
        {
            toolbar.Controls.Add(export);
            toolbar.Controls.Add(exportDetail);
            toolbar.Controls.Add(print);
            if (Kind == WarehouseKind.WarehouseTransfer) toolbar.Controls.Add(exportReceipt);
        }
        layout.Controls.Add(toolbar, 0, 0);
        layout.Controls.Add(rows, 0, 1);
        layout.Controls.Add(status, 0, 2);
        layout.Controls.Add(Strip(previous, next), 0, 3);
        Controls.Add(layout);
        rows.Columns.Add(T("MasterFieldNumber"), 175);
        rows.Columns.Add(T("MasterPageWarehouse"), 240);
        if (sourceKind == null)
        {
            rows.Columns.Add(T("PurchaseDate"), 135);
            rows.Columns.Add(T("PurchaseState"), 155);
            if (kind is WarehouseKind.StockAdjustment or WarehouseKind.CommercialReturn)
                rows.Columns.Add(T("WarehouseKind"), 160);
        }
        rows.SelectedIndexChanged += (_, _) => Project();
        rows.ItemActivate += (_, _) => OpenSelected();
        open.Click += (_, _) => OpenSelected();
        create.Click += (_, _) => RequestNew();
        find.Click += async (_, _) => await FindAsync();
        search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await FindAsync();
        };
        previous.Click += async (_, _) => await LoadAsync(Math.Max(0, offset - PageSize), filter);
        next.Click += async (_, _) => await LoadAsync(offset + PageSize, filter);
        export.Click += async (_, _) => await ExportAsync(detail: false);
        exportDetail.Click += async (_, _) => await ExportAsync(detail: true);
        exportReceipt.Click += async (_, _) => await ExportAsync(detail: true, receipt: true);
        print.Click += async (_, _) => await ExportAsync(detail: true, preview: true);
        Project();
    }

    internal WarehouseKind Kind { get; }
    internal event Action<string?>? OpenDocument;
    internal event Action<WarehouseSource>? SelectSource;

    private SessionContext? Context => session.Context is { } context && ReferenceEquals(context.Binding, owner) &&
        WarehouseDocuments.Allows(context, Kind, sourceKind == null ? "List" : "SourceList") &&
        (sourceKind == null || WarehouseDocuments.Allows(context, Kind, "Create")) ? context : null;
    private WarehouseHeader? Selected => rows.SelectedItems.Count == 1 ? rows.SelectedItems[0].Tag as WarehouseHeader : null;
    private bool CanOpen => !exporting && loading == null && rows.SelectedItems.Count == 1 && Context != null &&
        ReferenceEquals(Context, observed) && (sourceKind != null || WarehouseDocuments.Allows(Context, Kind, "Retrieve"));

    internal static bool CanCreate(SessionContext? context, WarehouseKind kind) =>
        context != null && WarehouseDocuments.Allows(context, kind, "Create") && WarehouseDocuments.Allows(context, kind, "Retrieve") &&
        context.Warehouses.Count >= (kind == WarehouseKind.WarehouseTransfer ? 2 : 1) &&
        WarehouseDocuments.CanUseDraftLookups(context, kind) &&
        (kind != WarehouseKind.CommercialReturn || WarehouseDocuments.Allows(context, kind, "SourceList"));

    internal void RequestNew()
    {
        if (sourceKind == null && CanCreate(Context, Kind)) OpenDocument?.Invoke(null);
    }

    private void OpenSelected()
    {
        if (!CanOpen) return;
        if (rows.SelectedItems[0].Tag is WarehouseHeader document) OpenDocument?.Invoke(document.Id);
        if (rows.SelectedItems[0].Tag is WarehouseSource source) SelectSource?.Invoke(source);
    }

    private Task FindAsync() => LoadAsync(0, string.IsNullOrWhiteSpace(search.Text) ? null : search.Text.Trim());
    internal Task RefreshAsync() => LoadAsync(offset, filter);

    private async Task LoadAsync(int start, string? text)
    {
        if (Context is not { } context || exporting || lifetime.IsCancellationRequested || IsDisposed || !IsHandleCreated) return;
        loading?.Cancel();
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        loading = request;
        status.Text = T("MasterLoading");
        Project();
        try
        {
            ListViewItem[] items;
            int total;
            if (sourceKind is { } kind)
            {
                var result = await api.SourcesAsync(context, kind, text, start, PageSize, request.Token);
                total = result.TotalCount!.Value;
                items = result.Entities!.Select(row => new ListViewItem([row.Number, row.WarehouseName ?? ""]) { Tag = row }).ToArray();
            }
            else
            {
                var result = await api.ListAsync(context, Kind, text, start, PageSize, request.Token);
                total = result.TotalCount!.Value;
                items = result.Entities!.Select(Render).ToArray();
            }
            if (request.IsCancellationRequested || !ReferenceEquals(Context, context)) return;
            if (start > 0 && items.Length == 0)
            {
                await LoadAsync(0, text);
                return;
            }
            rows.BeginUpdate();
            try
            {
                rows.Items.Clear();
                rows.Items.AddRange(items);
            }
            finally { rows.EndUpdate(); }
            observed = context;
            hasResult = true;
            offset = start;
            filter = text;
            more = offset + items.Length < total;
            status.Text = items.Length == 0 ? T("MasterNoRows") : T("WarehouseListCount", offset + 1, offset + items.Length, total);
        }
        catch (BackendException error) when (!request.IsCancellationRequested && !IsDisposed)
        {
            if (ReferenceEquals(loading, request)) status.Text = T("Session" + error.Failure);
        }
        catch (BackendException) when (request.IsCancellationRequested || IsDisposed) { }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(loading, request))
            {
                loading = null;
                if (!IsDisposed) Project();
            }
        }
    }

    private ListViewItem Render(WarehouseHeader row)
    {
        string warehouses = Kind == WarehouseKind.WarehouseTransfer ?
            row.SourceWarehouseName + " → " + row.DestinationWarehouseName : row.WarehouseName ?? row.ScrapWarehouseName ?? "";
        return new ListViewItem([row.Number, warehouses, row.DocumentDate!.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            State(Kind, row.State), row.AdjustmentType is { } adjustment ? T("Warehouse" + adjustment) :
                row.ReturnType is { } returned ? T("Warehouse" + returned) : ""]) { Tag = row };
    }

    internal static string State(WarehouseKind kind, int state) => T((kind == WarehouseKind.WarehouseTransfer ?
        "WarehouseTransferState" : "WarehouseState") + state);

    private async Task ExportAsync(bool detail, bool receipt = false, bool preview = false)
    {
        if (Context is not { } context || !ReferenceEquals(context, observed) || exporting || loading != null ||
            !hasResult || exports == null || sourceKind != null ||
            !(receipt ? DocumentExports.AllowsReceiptHistory(context) : DocumentExports.Allows(context, Kind, detail))) return;
        var selected = Selected;
        if (detail && selected == null) return;
        bool CurrentOutput() => !IsDisposed && IsHandleCreated && !lifetime.IsCancellationRequested &&
            ReferenceEquals(Context, context) && ReferenceEquals(observed, context) &&
            (!detail || ReferenceEquals(selected, Selected));
        exporting = true;
        Project();
        try
        {
            BackendFile file;
            if (receipt)
            {
                var transfer = await api.RetrieveAsync(context, Kind, selected!.Id, lifetime);
                if (!CurrentOutput()) return;
                if (transfer.ReceiptHistory.Count == 0)
                {
                    status.Text = T("OutputNoReceiptHistory");
                    return;
                }
                var choice = ChooseReceipt(transfer);
                if (choice == null || !CurrentOutput()) return;
                file = await exports.ReceiptAsync(context, transfer, choice, lifetime);
            }
            else file = detail ? await exports.DetailAsync(context, Kind, selected!, lifetime) :
                await exports.ListAsync(context, Kind, filter, lifetime);
            if (preview) await WorkbookPrint.PreviewAsync(FindForm(), file, CurrentOutput, lifetime);
            else if (await FileOutput.SaveAsync(FindForm(), file, CurrentOutput, lifetime))
                status.Text = T("MasterExportSaved");
        }
        catch (BackendException error) { if (CurrentOutput()) status.Text = T("Session" + error.Failure); }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            if (CurrentOutput()) status.Text = T("MasterExportFailed");
        }
        catch (System.Drawing.Printing.InvalidPrinterException) { if (CurrentOutput()) status.Text = T("OutputPrinterFailed"); }
        finally
        {
            exporting = false;
            if (!IsDisposed)
            {
                Project();
                if (Context is { } refreshed && !ReferenceEquals(context, refreshed)) await LoadAsync(0, filter);
            }
        }
    }

    private TransferReceipt? ChooseReceipt(WarehouseDetail transfer)
    {
        using var picker = new AppForm
        {
            Text = T("OutputReceiptExcel"), Width = 540, Height = 340, ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent
        };
        var revisions = new KryptonListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
        revisions.Columns.Add(T("OutputRevision"), 125);
        revisions.Columns.Add(T("PurchaseDate"), 145);
        revisions.Columns.Add(T("PurchaseState"), 160);
        revisions.Items.AddRange(transfer.ReceiptHistory.Select(row => new ListViewItem([row.Revision, row.DocumentDate,
            T(row.Reversed == true ? "WarehouseState5" : "WarehouseState3")]) { Tag = row }).ToArray());
        var choose = Button("MasterChoose");
        choose.Dock = DockStyle.Bottom;
        choose.Enabled = false;
        choose.DialogResult = DialogResult.OK;
        revisions.SelectedIndexChanged += (_, _) => choose.Enabled = revisions.SelectedItems.Count == 1;
        revisions.ItemActivate += (_, _) => { if (choose.Enabled) picker.DialogResult = DialogResult.OK; };
        picker.AcceptButton = choose;
        picker.Controls.Add(revisions);
        picker.Controls.Add(choose);
        return picker.ShowDialog(FindForm()) == DialogResult.OK && revisions.SelectedItems.Count == 1
            ? revisions.SelectedItems[0].Tag as TransferReceipt : null;
    }

    private void Project()
    {
        rows.Visible = Context != null && ReferenceEquals(Context, observed);
        bool idle = !exporting && loading == null;
        find.Enabled = Context != null && !exporting;
        rows.Enabled = !exporting;
        open.Enabled = CanOpen;
        create.Enabled = CanCreate(Context, Kind);
        previous.Enabled = rows.Visible && idle && offset > 0;
        next.Enabled = rows.Visible && idle && more;
        export.Visible = exports != null && DocumentExports.Allows(Context, Kind, false);
        exportDetail.Visible = exports != null && DocumentExports.Allows(Context, Kind, true);
        export.Enabled = export.Visible && rows.Visible && idle && hasResult;
        exportDetail.Enabled = exportDetail.Visible && rows.Visible && idle && Selected != null;
        print.Visible = exportDetail.Visible;
        print.Enabled = exportDetail.Enabled;
        exportReceipt.Visible = exports != null && Kind == WarehouseKind.WarehouseTransfer && DocumentExports.AllowsReceiptHistory(Context);
        exportReceipt.Enabled = exportReceipt.Visible && rows.Visible && idle && Selected != null;
        if (Context == null) status.Text = T("SessionDenied");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, lifetime);
        session.StateChanged += SessionChanged;
        SessionChanged(this, EventArgs.Empty);
    }

    private void SessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(async () =>
    {
        if (!ReferenceEquals(observed, Context))
        {
            rows.Items.Clear();
            hasResult = false;
            Project();
            await LoadAsync(0, filter);
        }
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        loading?.Cancel();
        base.OnHandleDestroyed(e);
    }

    internal static KryptonButton Button(string key) => new() { Name = key, Text = T(key), AutoSize = true };
    internal static KryptonTableLayoutPanel Strip(params Control[] contents)
    {
        var strip = new KryptonTableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = contents.Length };
        foreach (var control in contents) strip.Controls.Add(control);
        return strip;
    }
}
