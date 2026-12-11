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
    private readonly KryptonWrapLabel status = new() { AutoSize = true, Dock = DockStyle.Fill };
    private WinFormsDispatcher? dispatcher;
    private CancellationTokenSource? loading;
    private SessionContext? observed;
    private string? filter;
    private int offset;
    private bool more;

    internal WarehouseBrowseView(WarehouseKind kind, SessionBinding owner, IClientSession session,
        IWarehouseDocuments api, CancellationToken lifetime, ReturnKind? sourceKind = null)
    {
        Kind = kind;
        this.owner = owner;
        this.session = session;
        this.api = api;
        this.lifetime = lifetime;
        this.sourceKind = sourceKind;
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(sourceKind == null ? Strip(search, find, open, create) : Strip(search, find, open), 0, 0);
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
        Project();
    }

    internal WarehouseKind Kind { get; }
    internal event Action<string?>? OpenDocument;
    internal event Action<WarehouseSource>? SelectSource;

    private SessionContext? Context => session.Context is { } context && ReferenceEquals(context.Binding, owner) &&
        WarehouseDocuments.Allows(context, Kind, sourceKind == null ? "List" : "SourceList") &&
        (sourceKind == null || WarehouseDocuments.Allows(context, Kind, "Create")) ? context : null;
    private bool CanOpen => loading == null && rows.SelectedItems.Count == 1 && Context != null &&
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
        if (Context is not { } context || lifetime.IsCancellationRequested || IsDisposed || !IsHandleCreated) return;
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

    private void Project()
    {
        rows.Visible = Context != null && ReferenceEquals(Context, observed);
        find.Enabled = Context != null;
        open.Enabled = CanOpen;
        create.Enabled = CanCreate(Context, Kind);
        previous.Enabled = rows.Visible && loading == null && offset > 0;
        next.Enabled = rows.Visible && loading == null && more;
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
