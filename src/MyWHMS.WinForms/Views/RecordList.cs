using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Krypton.Toolkit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

// Only the small, local catalogue is filtered here. No remote records are fetched.
internal sealed class RecordList : AppUserControl
{
    private readonly KryptonTextBox search = new() { Dock = DockStyle.Top, Name = "search", AccessibleName = T("Search") };
    private readonly KryptonListView list = new()
    {
        Name = "records", Dock = DockStyle.Fill, View = View.Details,
        FullRowSelect = true, HideSelection = false, MultiSelect = false
    };
    private readonly Func<IEnumerable<KeyValuePair<int, string>>> source;
    private bool refreshing;
    private int? rememberedId = 1;

    internal event Action<int>? Selected;
    internal int? Current => list.SelectedItems.Count == 1 ? (int)list.SelectedItems[0].Tag : null;

    internal RecordList(Func<IEnumerable<KeyValuePair<int, string>>> source, Action<int>? open = null)
    {
        this.source = source;
        var panel = new KryptonPanel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        Controls.Add(panel);
        list.Columns.Add(T("Number"), 65);
        list.Columns.Add(T(open == null ? "Warehouse" : "Name"), 230);
        panel.Controls.Add(list);
        panel.Controls.Add(search);
        panel.Controls.Add(new KryptonLabel { Text = T("Search"), Dock = DockStyle.Top });
        search.TextChanged += (_, _) => Reload(Current ?? rememberedId);
        list.ItemSelectionChanged += (_, e) =>
        {
            if (refreshing || !e.IsSelected) return;
            int id = (int)e.Item.Tag;
            if (open != null) rememberedId = id;
            Selected?.Invoke(id);
        };
        if (open != null)
        {
            void OpenSelected()
            {
                if (Current is int id) open(id);
            }
            list.ItemActivate += (_, _) => OpenSelected();
            var button = new KryptonButton { Text = T("Open"), Dock = DockStyle.Bottom, AutoSize = true, Name = "openRecord" };
            button.Click += (_, _) => OpenSelected();
            list.SelectedIndexChanged += (_, _) => button.Enabled = Current.HasValue;
            panel.Controls.Add(button);
            panel.Controls.Add(new KryptonWrapLabel { Text = T("DocumentHint"), Dock = DockStyle.Bottom, AutoSize = true });
        }
        list.Resize += (_, _) => list.Columns[1].Width = Math.Max(150, list.ClientSize.Width - list.Columns[0].Width - 26);
        Reload(1);
    }

    internal void Reload(int? selected, bool includeSelection = false)
    {
        rememberedId = selected;
        refreshing = true;
        list.BeginUpdate();
        try
        {
            var top = list.IsHandleCreated && list.Items.Count > 0 ? list.TopItem?.Tag : null;
            list.Items.Clear();
            foreach (var pair in source())
            {
                var key = pair.Key.ToString(CultureInfo.InvariantCulture);
                if ((!includeSelection || selected != pair.Key) && (key + " " + pair.Value).IndexOf(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) < 0)
                    continue;
                var item = new ListViewItem(new[] { key, pair.Value }) { Tag = pair.Key };
                list.Items.Add(item);
                item.Selected = item.Focused = pair.Key == selected;
            }
            if (top != null && list.Items.Cast<ListViewItem>().FirstOrDefault(i => i.Tag.Equals(top)) is { } previous)
                list.TopItem = previous;
        }
        finally
        {
            list.EndUpdate();
            refreshing = false;
        }
    }

    internal void SelectRecord(int id)
    {
        rememberedId = id;
        if (!list.Items.Cast<ListViewItem>().Any(item => (int)item.Tag == id))
        {
            Reload(id, includeSelection: true);
            return;
        }
        refreshing = true;
        try
        {
            foreach (ListViewItem item in list.Items)
                item.Selected = item.Focused = (int)item.Tag == id;
        }
        finally { refreshing = false; }
    }
}
