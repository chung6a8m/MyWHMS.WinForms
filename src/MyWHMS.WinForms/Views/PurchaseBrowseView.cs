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

internal sealed class PurchaseBrowseView : AppUserControl
{
    private const int PageSize = 25;
    private readonly PurchaseKind? kind;
    private readonly bool confirmedOrders;
    private readonly SessionBinding owner;
    private readonly IClientSession session;
    private readonly IPurchasingDocuments documents;
    private readonly IPurchasingReads reads;
    private readonly DocumentExports? exports;
    private readonly CancellationToken lifetime;
    private readonly KryptonListView rows = new()
    {
        Name = "purchaseResults", Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
        HideSelection = false, MultiSelect = false
    };
    private readonly KryptonTextBox search = new() { Width = 235, MaxLength = 200, AccessibleName = T("Search") };
    private readonly KryptonComboBox report = new() { Name = "inventoryReport", DropDownStyle = ComboBoxStyle.DropDownList, Width = 165 };
    private readonly KryptonComboBox warehouse = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 155 };
    private readonly KryptonComboBox dashboardSection = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    private readonly KryptonTextBox from = new() { Width = 105, AccessibleName = T("PurchaseFrom") };
    private readonly KryptonTextBox to = new() { Width = 105, AccessibleName = T("PurchaseTo") };
    private readonly KryptonButton find = Button("Search");
    private readonly KryptonButton create = Button("New");
    private readonly KryptonButton open = Button("PurchaseOpen");
    private readonly KryptonButton previous = Button("MasterPrevious");
    private readonly KryptonButton next = Button("MasterNext");
    private readonly KryptonButton export = Button("MasterExport");
    private readonly KryptonButton exportDetail = Button("OutputDetailExcel");
    private readonly KryptonButton print = Button("OutputTabularPreview");
    private readonly KryptonLabel status = new() { AutoSize = true, Dock = DockStyle.Fill };
    private WinFormsDispatcher? dispatcher;
    private CancellationTokenSource? loading;
    private SessionContext? observed;
    private int offset;
    private bool more;
    private bool exporting;
    private bool hasResult;
    private WarehouseDashboard? dashboard;
    private (string? Text, InventoryInquiry Report, int? Warehouse, DateTime? From, DateTime? To) filter;

    internal PurchaseBrowseView(PurchaseKind? kind, SessionBinding owner, IClientSession session,
        IPurchasingDocuments documents, IPurchasingReads reads, CancellationToken lifetime, bool confirmedOrders = false,
        DocumentExports? exports = null)
    {
        this.kind = kind;
        this.owner = owner;
        this.session = session;
        this.documents = documents;
        this.reads = reads;
        this.exports = exports;
        this.lifetime = lifetime;
        this.confirmedOrders = confirmedOrders;
        var layout = new KryptonTableLayoutPanel { ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var controls = Strip(search, find);
        if (kind != null)
        {
            controls.Controls.Add(open);
            if (!confirmedOrders) controls.Controls.Add(create);
            if (exports != null) controls.Controls.Add(exportDetail);
        }
        else
        {
            foreach (InventoryInquiry value in Enum.GetValues(typeof(InventoryInquiry)))
                report.Items.Add(new ReportChoice(value));
            report.SelectedIndex = 0;
            var filters = Strip(report, warehouse, new KryptonLabel { Text = T("PurchaseFrom") }, from,
                new KryptonLabel { Text = T("PurchaseTo") }, to, dashboardSection);
            layout.Controls.Add(filters, 0, 1);
            report.SelectedIndexChanged += (_, _) => from.Enabled = to.Enabled = report.SelectedIndex > 0;
            from.Enabled = to.Enabled = false;
            dashboardSection.AccessibleName = T("OutputDashboardSection");
            dashboardSection.Items.AddRange([T("OutputSummary"), T("OutputClassifications"),
                T("OutputRecentPurchases"), T("OutputRecentSales")]);
            dashboardSection.SelectedIndex = 0;
            dashboardSection.Visible = false;
            dashboardSection.SelectedIndexChanged += (_, _) =>
            {
                if (dashboard is { } data && ReferenceEquals(Context, observed)) RenderDashboard(data);
            };
        }
        if (kind == null || exports != null)
        {
            controls.Controls.Add(export);
            controls.Controls.Add(print);
        }
        layout.Controls.Add(controls, 0, 0);
        layout.Controls.Add(rows, 0, 2);
        layout.Controls.Add(status, 0, 3);
        layout.Controls.Add(Strip(previous, next), 0, 4);
        Controls.Add(layout);
        find.Click += async (_, _) => await SearchAsync();
        search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            await SearchAsync();
        };
        open.Click += (_, _) => ActivateRow();
        create.Click += (_, _) => RequestNew();
        rows.ItemActivate += (_, _) => ActivateRow();
        rows.SelectedIndexChanged += (_, _) => Project();
        previous.Click += async (_, _) => await LoadAsync(Math.Max(0, offset - PageSize));
        next.Click += async (_, _) => await LoadAsync(offset + PageSize);
        export.Click += async (_, _) => await ExportAsync(detail: false);
        exportDetail.Click += async (_, _) => await ExportAsync(detail: true);
        print.Click += async (_, _) => await ExportAsync(detail: kind != null, preview: true);
        Project();
    }

    internal event Action<PurchaseDocument>? Opened;
    internal event Action? NewRequested;
    internal PurchaseKind? Kind => kind;
    private SessionContext? Context => session.Context is { } context && ReferenceEquals(context.Binding, owner) &&
        (kind is { } documentKind ? PurchasingDocuments.Allows(context, documentKind, "List") :
            PurchasingReads.CanReadInventory(context) || PurchasingReads.CanReadDashboard(context)) ? context : null;
    private PurchaseDocument? Selected => rows.SelectedItems.Count > 0 ? rows.SelectedItems[0].Tag as PurchaseDocument : null;
    private bool CanCreate => kind is { } documentKind && !confirmedOrders && Context is { } context &&
        context.Warehouses.Count > 0 && PurchasingDocuments.Allows(context, documentKind, "Create") &&
        PurchasingDocuments.Allows(context, documentKind, "Retrieve") && (documentKind.IsOrder() ||
            PurchasingDocuments.Allows(context, documentKind.ParentOrder(), "List") &&
            PurchasingDocuments.Allows(context, documentKind.ParentOrder(), "Retrieve"));

    internal void RequestNew()
    {
        if (CanCreate) NewRequested?.Invoke();
    }

    private void ActivateRow()
    {
        if (kind is { } documentKind && Selected is { } selected && ReferenceEquals(Context, observed) &&
            PurchasingDocuments.Allows(Context, documentKind, "Retrieve")) Opened?.Invoke(selected);
    }

    private static KryptonButton Button(string key) => new() { Name = key, Text = T(key), AutoSize = true };

    private static KryptonTableLayoutPanel Strip(params Control[] contents)
    {
        var strip = new KryptonTableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = contents.Length };
        foreach (var control in contents) strip.Controls.Add(control);
        return strip;
    }

    private Task SearchAsync()
    {
        if (kind == null && warehouse.SelectedItem == null)
        {
            status.Text = T("OutputSelectWarehouse");
            return Task.CompletedTask;
        }
        var mode = (report.SelectedItem as ReportChoice)?.Value ?? InventoryInquiry.Stock;
        DateTime? start = null, end = null;
        if (mode != InventoryInquiry.Stock && (!TryDate(from.Text, out start) || !TryDate(to.Text, out end) || start > end))
        {
            status.Text = T("PurchaseInvalidDates");
            return Task.CompletedTask;
        }
        return LoadAsync(0, (string.IsNullOrWhiteSpace(search.Text) ? null : search.Text.Trim(), mode,
            (warehouse.SelectedItem as WarehouseChoice)?.Id, start, end));
    }

    private static bool TryDate(string input, out DateTime? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(input)) return true;
        if (!DateTime.TryParseExact(input.Trim(), ["d/M/yyyy", "yyyy-MM-dd"], CultureInfo.GetCultureInfo("vi-VN"),
            DateTimeStyles.None, out var parsed)) return false;
        value = parsed.Date;
        return true;
    }

    internal Task RefreshAsync() => LoadAsync(offset);

    private async Task LoadAsync(int index,
        (string? Text, InventoryInquiry Report, int? Warehouse, DateTime? From, DateTime? To)? submitted = null)
    {
        if (IsDisposed || exporting || lifetime.IsCancellationRequested || Context is not { } context) return;
        loading?.Cancel();
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        loading = request;
        var query = submitted ?? filter;
        status.Text = T("MasterLoading");
        Project();
        try
        {
            if (kind is { } documentKind)
            {
                var result = await documents.ListAsync(context, documentKind, query.Text, index, PageSize, confirmedOrders, request.Token);
                if (!Current(context, request)) return;
                if (index > 0 && result.Entities!.Length == 0)
                {
                    await LoadAsync(0, query);
                    return;
                }
                RenderDocuments(result, documentKind);
                more = index + result.Entities!.Length < result.TotalCount;
            }
            else if (query.Report == InventoryInquiry.Dashboard)
            {
                var result = await reads.ReadDashboardAsync(context, query.Warehouse, query.Text, query.From,
                    query.To, request.Token);
                if (!Current(context, request)) return;
                dashboard = result;
                RenderDashboard(result);
                more = false;
            }
            else
            {
                var result = await reads.ReadInventoryAsync(context, query.Report, query.Warehouse, query.Text, query.From,
                    query.To, index, PageSize, request.Token);
                if (!Current(context, request)) return;
                dashboard = null;
                RenderInventory(result);
                more = result.HasMore == true;
            }
            offset = index;
            filter = query;
            hasResult = true;
            status.Text = rows.Items.Count == 0 ? T("MasterNoRows") : T("PurchaseRowRange", index + 1, index + rows.Items.Count);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (BackendException error)
        {
            if (Current(context, request))
            {
                if (error.Failure == BackendFailure.Denied)
                {
                    rows.Items.Clear();
                    more = false;
                    offset = 0;
                    hasResult = false;
                    dashboard = null;
                }
                status.Text = T("Session" + error.Failure);
            }
        }
        finally
        {
            if (loading == request)
            {
                loading = null;
                if (!IsDisposed) Project();
            }
        }
    }

    private bool Current(SessionContext context, CancellationTokenSource request) => !request.IsCancellationRequested &&
        loading == request && !IsDisposed && ReferenceEquals(context, Context);

    private void RenderDocuments(PurchaseList page, PurchaseKind documentKind)
    {
        var order = documentKind.IsOrder();
        string reference = order ? documentKind.IsSales() ? "MasterPageCustomer" : "MasterPageVendor" :
            PageContent.DocumentPage(documentKind.ParentOrder(), "List");
        Render([T("MasterFieldNumber"), T("MasterPageWarehouse"), T(reference),
                T("PurchaseDate"), T("PurchaseState")],
            page.Entities!.Select(row => new ListViewItem([row.Number, row.WarehouseName,
                (order ? row.PartyName(documentKind) : row.SourceOrderNumber(documentKind)) ?? "",
                row.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), State(documentKind, row.State)]) { Tag = row }).ToArray());
    }

    private void RenderInventory(WarehouseReport result)
    {
        var columns = result.Columns!;
        var titles = columns.Select(column => column.Format == "Money" ?
            column.Title + " (" + result.Currency + ")" : column.Title!).ToArray();
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        Render(titles, result.Rows!.Select(row => new ListViewItem(row.Values!.Select((value, index) =>
            value == null ? "—" : columns[index].Format is "Money" or "Quantity"
                ? PurchasingFormat.DisplayDecimal(value, culture) : value).ToArray())).ToArray());
    }

    private void RenderDashboard(WarehouseDashboard data)
    {
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        string Number(string? value) => value == null ? "—" : PurchasingFormat.DisplayDecimal(value, culture);
        switch (dashboardSection.SelectedIndex)
        {
            case 1:
                Render([T("WarehouseKind"), T("MasterFieldName"), T("PurchaseState"), T("MasterPageUnitMeasure"), T("PurchaseQuantity")],
                    data.PartnerClassifications!.Select(row => new ListViewItem([T("MasterPage" + row.Kind), row.Name!,
                        State(row.Kind!.StartsWith("Vendor", StringComparison.Ordinal) ? PurchaseKind.Order : PurchaseKind.SalesOrder,
                            row.State), row.Unit!, Number(row.Quantity)])).ToArray());
                break;
            case 2:
            case 3:
                var lines = dashboardSection.SelectedIndex == 2 ? data.RecentPurchaseLines! : data.RecentSalesLines!;
                Render([T("MasterFieldNumber"), T("PurchaseDate"), T("MasterPageWarehouse"), T("OutputPartner"),
                        T("MasterPageProduct"), T("MasterPageUnitMeasure"), T("PurchaseQuantity"), T("OutputUnitPrice"), T("OutputCurrency")],
                    lines.Select(row => new ListViewItem([row.OrderNumber!, row.OrderDate!, row.WarehouseName!, row.Partner!,
                        row.Product!, row.Unit!, Number(row.Quantity), Number(row.UnitPrice), row.Currency!])).ToArray());
                break;
            default:
                Render([T("MasterPageWarehouse"), T("OutputInventoryValue", data.Currency!), T("OutputUnvalued"),
                        T("OutputStockItems"), T("OutputOpenPurchases"), T("OutputOpenSales"), T("OutputPostedMovements")],
                    data.Warehouses!.Select(row => new ListViewItem([row.WarehouseName!, Number(row.InventoryValue),
                        row.UnvaluedItems!.Value.ToString(culture), row.StockItems!.Value.ToString(culture),
                        row.OpenPurchaseOrders!.Value.ToString(culture), row.OpenSalesOrders!.Value.ToString(culture),
                        row.PostedMovements!.Value.ToString(culture)])).ToArray());
                break;
        }
        status.Text = rows.Items.Count == 0 ? T("MasterNoRows") : T("PurchaseRowRange", 1, rows.Items.Count);
    }

    private bool CanExport(SessionContext? context, bool detail) => hasResult && context != null &&
        (kind is { } documentKind ? exports != null && DocumentExports.Allows(context, documentKind, detail) &&
            (!detail || Selected != null) : !detail && filter.Report != InventoryInquiry.Dashboard &&
            PurchasingReads.CanExportReport(context));

    private async Task ExportAsync(bool detail, bool preview = false)
    {
        if (Context is not { } context || !ReferenceEquals(context, observed) || exporting || loading != null ||
            !CanExport(context, detail)) return;
        var selected = detail ? Selected : null;
        var query = filter;
        bool CurrentOutput() => !IsDisposed && IsHandleCreated && !lifetime.IsCancellationRequested &&
            ReferenceEquals(Context, context) && ReferenceEquals(observed, context) &&
            (!detail || ReferenceEquals(Selected, selected));
        exporting = true;
        Project();
        try
        {
            var file = kind is { } documentKind
                ? selected != null ? await exports!.DetailAsync(context, documentKind, selected, lifetime)
                    : await exports!.ListAsync(context, documentKind, query.Text, lifetime)
                : await reads.ExportReportAsync(context, query.Report, query.Warehouse, query.Text, query.From, query.To, lifetime);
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
                if (Context is { } refreshed && !ReferenceEquals(context, refreshed)) await SearchAsync();
            }
        }
    }

    private void Render(string[] headings, ListViewItem[] items)
    {
        var selected = Selected?.Id;
        rows.BeginUpdate();
        try
        {
            rows.Items.Clear();
            rows.Columns.Clear();
            foreach (string header in headings) rows.Columns.Add(header, Math.Max(130, TextRenderer.MeasureText(header, Font).Width + 22));
            rows.Items.AddRange(items);
            if (selected != null && items.FirstOrDefault(item => (item.Tag as PurchaseDocument)?.Id == selected) is { } match)
                match.Selected = match.Focused = true;
        }
        finally { rows.EndUpdate(); }
    }

    internal static string State(PurchaseKind kind, int state) => T("PurchaseState" + (kind.IsOrder()
        ? ((PurchaseOrderState)state).ToString() : ((PurchaseReceiptState)state).ToString()));

    private void Project()
    {
        bool allowed = Context != null && ReferenceEquals(Context, observed);
        bool idle = allowed && loading == null && !exporting;
        find.Enabled = idle;
        create.Enabled = CanCreate;
        open.Enabled = idle && Selected != null && kind is { } documentKind &&
            PurchasingDocuments.Allows(Context, documentKind, "Retrieve");
        rows.Enabled = idle;
        previous.Enabled = idle && offset > 0;
        next.Enabled = idle && more && offset <= int.MaxValue - 2 * PageSize;
        export.Visible = CanExport(Context, false);
        export.Enabled = idle && export.Visible;
        exportDetail.Visible = kind is { } outputKind && exports != null && DocumentExports.Allows(Context, outputKind, true);
        exportDetail.Enabled = idle && CanExport(Context, true);
        print.Visible = kind == null ? export.Visible : exportDetail.Visible;
        print.Enabled = idle && CanExport(Context, kind != null);
        dashboardSection.Visible = allowed && dashboard != null;
        dashboardSection.Enabled = idle;
        if (!allowed) status.Text = T("MasterSessionRequired");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, lifetime);
        session.StateChanged += OnSessionChanged;
        dispatcher.TryPost(UpdateContext);
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= OnSessionChanged;
        dispatcher = null;
        loading?.Cancel();
        observed = null;
        base.OnHandleDestroyed(e);
    }

    private void OnSessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(UpdateContext);

    private async void UpdateContext()
    {
        var context = Context;
        if (ReferenceEquals(context, observed)) return;
        observed = context;
        loading?.Cancel();
        rows.Items.Clear();
        rows.Columns.Clear();
        dashboard = null;
        hasResult = false;
        var warehouseId = warehouse.SelectedItem is WarehouseChoice choice ? choice.Id : filter.Warehouse;
        warehouse.Items.Clear();
        warehouse.Items.Add(new WarehouseChoice(null, T("PurchaseAllWarehouses")));
        if (context != null) foreach (var item in context.Warehouses) warehouse.Items.Add(new WarehouseChoice(item.Id, item.Name));
        var retainedWarehouse = warehouse.Items.Cast<WarehouseChoice>().FirstOrDefault(item => item.Id == warehouseId);
        warehouse.SelectedItem = retainedWarehouse;
        if (kind == null && context != null && retainedWarehouse == null)
        {
            Project();
            status.Text = T("OutputSelectWarehouse");
            return;
        }
        if (kind == null && context != null)
        {
            var mode = (report.SelectedItem as ReportChoice)?.Value;
            report.Items.Clear();
            foreach (InventoryInquiry value in Enum.GetValues(typeof(InventoryInquiry)))
            {
                if (value == InventoryInquiry.Dashboard ? PurchasingReads.CanReadDashboard(context) : PurchasingReads.CanReadInventory(context))
                    report.Items.Add(new ReportChoice(value));
            }
            report.SelectedItem = report.Items.Cast<ReportChoice>().FirstOrDefault(item => item.Value == mode);
            if (report.SelectedIndex < 0 && report.Items.Count > 0) report.SelectedIndex = 0;
        }
        more = false;
        offset = 0;
        Project();
        if (context != null) await SearchAsync();
    }

    private sealed class WarehouseChoice(int? id, string name)
    {
        internal int? Id { get; } = id;
        public override string ToString() => name;
    }

    private sealed class ReportChoice(InventoryInquiry value)
    {
        internal InventoryInquiry Value { get; } = value;
        public override string ToString() => T("PurchaseReport" + Value);
    }
}
