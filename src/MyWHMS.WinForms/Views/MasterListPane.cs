using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class MasterListPane : AppUserControl
{
    internal const int PageSize = 25;
    private readonly CancellationToken lifetime;
    private readonly Func<string?, int, CancellationToken, Task<LookupPage>> fetch;
    private readonly KryptonTextBox search = new() { Name = "masterSearch", Dock = DockStyle.Fill, AccessibleName = T("Search") };
    private readonly KryptonButton searchButton = Button("Search");
    private readonly KryptonButton previous = Button("MasterPrevious");
    private readonly KryptonButton next = Button("MasterNext");
    private readonly KryptonLabel count = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly KryptonListView list = new()
    {
        Name = "masterRows", Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true,
        HideSelection = false, MultiSelect = false, AccessibleName = T("MasterResults")
    };
    private CancellationTokenSource? request;
    private bool projecting;
    private bool authorized;
    private bool selectionEnabled = true;
    private bool filterEnabled = true;
    private string loadError = "";
    private string? appliedSearch;
    private int skip;
    private int total;

    internal MasterListPane(CancellationToken lifetime, Func<string?, int, CancellationToken, Task<LookupPage>> fetch)
    {
        this.lifetime = lifetime;
        this.fetch = fetch;
        var layout = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var top = new KryptonTableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(search, 0, 0);
        top.Controls.Add(searchButton, 1, 0);
        var pager = new KryptonTableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2 };
        pager.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        pager.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        pager.Controls.Add(previous, 0, 0);
        pager.Controls.Add(next, 1, 0);
        list.Columns.Add(T("MasterResults"));
        list.Resize += (_, _) => list.Columns[0].Width = Math.Max(0, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        layout.Controls.Add(top, 0, 0);
        layout.Controls.Add(list, 0, 1);
        layout.Controls.Add(count, 0, 2);
        layout.Controls.Add(pager, 0, 3);
        Controls.Add(layout);

        searchButton.Click += async (_, _) => await SearchAsync();
        search.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            if (searchButton.Enabled) await SearchAsync();
        };
        previous.Click += async (_, _) => await LoadAsync(appliedSearch, Math.Max(0, skip - PageSize));
        next.Click += async (_, _) => await LoadAsync(appliedSearch, skip + PageSize);
        list.SelectedIndexChanged += (_, _) =>
        {
            if (!projecting) SelectionChanged?.Invoke();
        };
        list.ItemActivate += (_, _) => Activated?.Invoke();
        Project();
    }

    internal event Action? SelectionChanged;
    internal event Action? Activated;
    internal event Action? Loaded;
    internal event Action? LoadStateChanged;
    internal bool IsLoading => request != null;
    internal string? AppliedSearch => string.IsNullOrWhiteSpace(appliedSearch) ? null : appliedSearch;
    internal LookupItem? Selected => list.SelectedItems.Count == 0 ? null : list.SelectedItems[0].Tag as LookupItem;

    internal void SetAuthorized(bool value, bool reset = false)
    {
        if (authorized == value && !reset) return;
        authorized = value;
        request?.Cancel();
        request = null;
        loadError = "";
        skip = total = 0;
        Render(new LookupPage(Array.Empty<LookupItem>(), 0), null);
        Project();
    }

    internal void SetSelectionEnabled(bool value)
    {
        selectionEnabled = value;
        list.Enabled = authorized && value;
    }

    internal void SetFilterEnabled(bool value)
    {
        filterEnabled = value;
        ProjectFilter();
    }

    internal void SelectId(int? id)
    {
        if (IsDisposed || Selected?.Id == id) return;
        projecting = true;
        try
        {
            while (list.SelectedItems.Count > 0) list.SelectedItems[0].Selected = false;
            foreach (ListViewItem item in list.Items)
            {
                if ((item.Tag as LookupItem)?.Id != id) continue;
                item.Selected = item.Focused = true;
                break;
            }
        }
        finally { projecting = false; }
    }

    internal Task RefreshAsync() => LoadAsync(appliedSearch, skip);
    private Task SearchAsync() => filterEnabled ? LoadAsync(search.Text.Trim(), 0) : Task.CompletedTask;

    private async Task LoadAsync(string? filter, int offset)
    {
        if (!authorized || lifetime.IsCancellationRequested || IsDisposed) return;
        request?.Cancel();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        request = source;
        int? selected = Selected?.Id;
        loadError = "";
        Project();
        try
        {
            var page = await fetch(string.IsNullOrEmpty(filter) ? null : filter, offset, source.Token);
            if (source.IsCancellationRequested || request != source || IsDisposed) return;
            if (offset > 0 && offset >= page.TotalCount)
            {
                int lastPage = Math.Max(0, page.TotalCount - 1) / PageSize * PageSize;
                await LoadAsync(filter, lastPage);
                return;
            }
            appliedSearch = filter;
            skip = offset;
            total = page.TotalCount;
            Render(page, selected);
            Loaded?.Invoke();
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (!source.IsCancellationRequested && !IsDisposed && request == source)
                loadError = T(error is BackendException failure ? "Session" + failure.Failure : "SessionProtocol");
        }
        finally
        {
            if (request == source)
            {
                request = null;
                if (!IsDisposed) Project();
            }
        }
    }

    private void Render(LookupPage page, int? selected)
    {
        projecting = true;
        list.BeginUpdate();
        try
        {
            var previousTop = list.IsHandleCreated && list.Items.Count > 0 ? (list.TopItem?.Tag as LookupItem)?.Id : null;
            list.Items.Clear();
            list.Items.AddRange(page.Items.Select(row => new ListViewItem(Caption(row)) { Tag = row }).ToArray());
            if (selected != null)
            {
                foreach (ListViewItem item in list.Items)
                    if ((item.Tag as LookupItem)?.Id == selected) item.Selected = item.Focused = true;
            }
            if (previousTop is int id && list.Items.Cast<ListViewItem>()
                .FirstOrDefault(item => (item.Tag as LookupItem)?.Id == id) is { } top)
                list.TopItem = top;
        }
        finally
        {
            list.EndUpdate();
            projecting = false;
        }
    }

    private void Project()
    {
        ProjectFilter();
        list.Enabled = authorized && selectionEnabled;
        count.Text = !authorized ? "" : request != null ? T("MasterLoading") : loadError.Length != 0 ? loadError :
            total == 0 ? T("MasterNoRows") : T("MasterPage", skip + 1, (int)Math.Min((long)skip + PageSize, total), total);
        LoadStateChanged?.Invoke();
    }

    private void ProjectFilter()
    {
        bool canFilter = authorized && filterEnabled;
        search.Enabled = canFilter;
        searchButton.Enabled = canFilter && !IsLoading;
        previous.Enabled = searchButton.Enabled && skip > 0;
        next.Enabled = searchButton.Enabled && (long)skip + PageSize < total;
    }

    internal static string Caption(LookupItem item) =>
        string.IsNullOrWhiteSpace(item.Number) ? item.Name : item.Name + "  ·  " + item.Number;

    private static KryptonButton Button(string key) => new() { Text = T(key), AutoSize = true, Dock = DockStyle.Fill };

    protected override void Dispose(bool disposing)
    {
        if (disposing) request?.Cancel();
        base.Dispose(disposing);
    }
}
