using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class MasterLookupDialog : AppForm
{
    private readonly CancellationTokenSource lifetime;
    private readonly IClientSession session;
    private readonly SessionContext context;
    private readonly MasterListPane list;
    private readonly KryptonButton choose = new() { AutoSize = true, Text = T("MasterChoose"), Enabled = false };
    private WinFormsDispatcher? dispatcher;

    internal MasterLookupDialog(MasterDefinition definition, IClientSession session, SessionContext context,
        IPurchasingMasterApi api, CancellationToken pageLifetime)
    {
        lifetime = CancellationTokenSource.CreateLinkedTokenSource(pageLifetime);
        this.session = session;
        this.context = context;
        Text = T("MasterLookupTitle", T("MasterPage" + definition.Key));
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 450);
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        var panel = new KryptonPanel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        list = new MasterListPane(lifetime.Token, (search, skip, token) =>
            api.LookupAsync(context, definition, search, skip, MasterListPane.PageSize, token));
        list.Loaded += () => choose.Enabled = list.Selected != null;
        list.SelectionChanged += () => choose.Enabled = list.Selected != null;
        list.Activated += AcceptSelection;
        var cancel = new KryptonButton { Text = T("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true };
        choose.Click += (_, _) => AcceptSelection();
        var actions = new KryptonTableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2 };
        actions.Controls.Add(choose, 0, 0);
        actions.Controls.Add(cancel, 1, 0);
        AcceptButton = choose;
        CancelButton = cancel;
        panel.Controls.Add(list);
        panel.Controls.Add(actions);
        Controls.Add(panel);
        Shown += async (_, _) =>
        {
            list.SetAuthorized(ReferenceEquals(context, session.Context));
            await list.RefreshAsync();
        };
    }

    internal LookupItem? Selection { get; private set; }

    private void AcceptSelection()
    {
        if (!ReferenceEquals(context, session.Context) || lifetime.IsCancellationRequested || list.Selected == null) return;
        Selection = list.Selected;
        DialogResult = DialogResult.OK;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, lifetime.Token);
        session.StateChanged += OnSessionChanged;
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= OnSessionChanged;
        dispatcher = null;
        base.OnHandleDestroyed(e);
    }

    private void OnSessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(() =>
    {
        if (ReferenceEquals(context, session.Context)) return;
        list.SetAuthorized(false);
        DialogResult = DialogResult.Cancel;
        Close();
    });

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            lifetime.Cancel();
            lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
