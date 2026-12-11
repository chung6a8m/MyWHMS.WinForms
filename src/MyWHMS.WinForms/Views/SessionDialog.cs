using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class SessionDialog : AppForm
{
    private readonly SessionViewModel model;
    private readonly KryptonTextBox username = new() { Name = "sessionUsername", Dock = DockStyle.Top, MaxLength = 256 };
    private readonly KryptonTextBox password = new()
    {
        Name = "sessionPassword", Dock = DockStyle.Top, MaxLength = 1024, UseSystemPasswordChar = true
    };
    private readonly KryptonComboBox warehouses = new()
    {
        Name = "sessionWarehouses", Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList,
        DisplayMember = nameof(SessionWarehouse.Name)
    };
    private readonly KryptonWrapLabel state = new() { Name = "sessionState", AutoSize = true, Dock = DockStyle.Top };
    private readonly KryptonWrapLabel feedback = new() { Name = "sessionFeedback", AutoSize = true, Dock = DockStyle.Top };
    private readonly KryptonCommand signIn = new() { Text = T("SessionSignIn"), Enabled = false };
    private readonly KryptonCommand refresh = new() { Text = T("SessionRefresh"), Enabled = false };
    private readonly KryptonCommand disconnect = new() { Text = T("SessionSignOut"), Enabled = false };
    private ViewBindings? bindings;
    private WinFormsDispatcher? dispatcher;
    private bool loaded;
    private bool disposed;
    private bool closeRequested;

    internal SessionDialog(SessionViewModel model)
    {
        this.model = model;
        Name = "sessionDialog";
        Text = T("SessionTitle");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(720, 370);
        MinimumSize = new Size(500, 310);

        var surface = new KryptonPanel { Dock = DockStyle.Fill };
        var fields = new TableLayoutPanel
        {
            AutoScroll = true, BackColor = Color.Transparent, Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void AddRow(string key, Control control)
        {
            int row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(new KryptonLabel { Text = T(key), AutoSize = true }, 0, row);
            fields.Controls.Add(control, 1, row);
        }
        AddRow("SessionServer", new KryptonWrapLabel { Text = model.EndpointText, AutoSize = true, Dock = DockStyle.Top });
        AddRow("SessionStatusLabel", state);
        AddRow("SessionUsername", username);
        AddRow("SessionPassword", password);
        AddRow("SessionWarehouse", warehouses);
        int feedbackRow = fields.RowCount++;
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.Controls.Add(feedback, 0, feedbackRow);
        fields.SetColumnSpan(feedback, 2);

        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Bottom, Padding = new Padding(12), BackColor = Color.Transparent };
        KryptonButton Action(string name, KryptonCommand command) => new() { Name = name, KryptonCommand = command, AutoSize = true };
        var login = Action("sessionSignIn", signIn);
        var close = new KryptonButton { Name = "sessionClose", Text = T("CloseWindow"), AutoSize = true, DialogResult = DialogResult.Cancel };
        actions.Controls.AddRange(new Control[] { login, Action("sessionRefresh", refresh), Action("sessionSignOut", disconnect), close });
        AcceptButton = login;
        CancelButton = close;
        surface.Controls.Add(fields);
        surface.Controls.Add(actions);
        Controls.Add(surface);
        username.TextChanged += (_, _) => model.SignIn.NotifyCanExecuteChanged();
        password.TextChanged += (_, _) => model.SignIn.NotifyCanExecuteChanged();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        loaded = true;
        Attach();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (loaded) Attach();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        Detach();
        base.OnHandleDestroyed(e);
    }

    private void Attach()
    {
        if (bindings != null || disposed) return;
        bindings = new ViewBindings(this, CancellationToken.None, model.ReportError);
        bindings.BindCommand(signIn, model.SignIn, () => new SessionCredentials(username.Text, password.Text));
        bindings.BindCommand(refresh, model.Refresh, () => null);
        bindings.BindCommand(disconnect, model.Disconnect, () => null);
        model.PropertyChanged += Project;
        dispatcher = new WinFormsDispatcher(this, CancellationToken.None);
        model.SessionChanged += SessionChanged;
        feedback.Text = model.ErrorText;
        model.UpdateSession();
    }

    private void SessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(model.UpdateSession);

    private void Project(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(model.Busy))
        {
            if (model.Busy) password.Clear();
            else if (closeRequested && IsHandleCreated) BeginInvoke(new Action(Close));
        }
        if (e.PropertyName == nameof(model.CanEnterCredentials)) username.Enabled = password.Enabled = model.CanEnterCredentials;
        if (e.PropertyName == nameof(model.Warehouses)) RenderContext();
        if (e.PropertyName == nameof(model.ContextText)) state.Text = model.ContextText;
        if (e.PropertyName == nameof(model.ErrorText)) feedback.Text = model.ErrorText;
    }

    private void RenderContext()
    {
        username.Enabled = password.Enabled = model.CanEnterCredentials;
        var current = (warehouses.SelectedItem as SessionWarehouse)?.Id;
        var items = model.Warehouses;
        warehouses.Items.Clear();
        warehouses.Items.AddRange(items.Cast<object>().ToArray());
        warehouses.Enabled = items.Count > 0;
        warehouses.SelectedItem = items.FirstOrDefault(w => w.Id == current) ?? items.FirstOrDefault();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (model.Busy && e.CloseReason != CloseReason.WindowsShutDown)
        {
            e.Cancel = true;
            closeRequested = true;
            model.SignIn.Cancel();
            model.Refresh.Cancel();
        }
    }

    private void Detach()
    {
        model.SessionChanged -= SessionChanged;
        dispatcher = null;
        model.PropertyChanged -= Project;
        bindings?.Dispose();
        bindings = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            Detach();
            model.SignIn.Cancel();
            model.Refresh.Cancel();
            password.Clear();
            signIn.Dispose();
            refresh.Dispose();
            disconnect.Dispose();
        }
        base.Dispose(disposing);
    }
}
