using System;
using System.ComponentModel;
using System.Drawing;
using System.Resources;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.BindingText;

namespace MyWHMS.WinForms.Views;

internal sealed class BindingPreviewView : AppUserControl
{
    private readonly CancellationToken lifetime;
    private readonly KryptonTextBox input = new() { Name = "bindingInput", Dock = DockStyle.Top };
    private readonly KryptonComboBox selection = new() { Name = "bindingSelection", DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly KryptonLabel result = new() { Name = "bindingResult", AutoSize = true };
    private readonly KryptonLabel error = new() { Name = "bindingError", AutoSize = true };
    private readonly KryptonCommand reset = new() { Enabled = false };
    private readonly KryptonCommand cancel = new() { Enabled = false };
    private ViewBindings? bindings;
    private bool loaded;
    private bool disposed;

    internal BindingPreviewView(PageSession session) : this(session, LoadFixtureAsync) { }

    internal BindingPreviewView(PageSession session,
        Func<string, CancellationToken, Task<string>> load)
    {
        lifetime = session.Lifetime;
        ViewModel = new BindingPreviewViewModel(load, lifetime, session.Key, "catalogue");
        LoadUiCommand.Text = LoadUiCommand.TextLine1 = T("Load");
        LoadRibbonCommand.Text = LoadRibbonCommand.TextLine1 = T("Load");
        cancel.Text = T("Cancel");
        reset.Text = T("Reset");
        selection.Items.AddRange(new object[] { "A", "B" });

        var fields = new TableLayoutPanel
        {
            AutoScroll = true, Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2,
            BackColor = Color.Transparent
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void AddRow(string label, Control field)
        {
            int row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(new KryptonLabel { Text = T(label), AutoSize = true }, 0, row);
            fields.Controls.Add(field, 1, row);
        }

        AddRow("Input", input);
        AddRow("Selection", selection);
        AddRow("Result", result);
        AddRow("Error", error);
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, BackColor = Color.Transparent };
        KryptonButton ActionButton(string name, KryptonCommand command, int width) =>
            new() { Name = name, KryptonCommand = command, Size = new Size(width, 30) };
        buttons.Controls.AddRange(new Control[]
        {
            ActionButton("bindingLoad", LoadUiCommand, 96),
            ActionButton("bindingCancel", cancel, 96),
            ActionButton("bindingReset", reset, 170)
        });
        AddRow("Actions", buttons);
        var surface = new KryptonPanel { Dock = DockStyle.Fill };
        surface.Controls.Add(fields);
        Controls.Add(surface);
    }

    internal BindingPreviewViewModel ViewModel { get; }
    internal KryptonCommand LoadUiCommand { get; } = new() { Enabled = false };
    internal KryptonCommand LoadRibbonCommand { get; } = new() { Enabled = false };

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        loaded = true;
        AttachBindings();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (loaded) AttachBindings();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        DetachBindings();
        base.OnHandleDestroyed(e);
    }

    private void AttachBindings()
    {
        if (bindings != null || disposed || lifetime.IsCancellationRequested || !IsHandleCreated) return;
        var scope = new ViewBindings(this, lifetime, ViewModel.ReportBindingError);
        try
        {
            scope.BindText(input, ViewModel, nameof(ViewModel.InputText));
            scope.BindLabel(result, ViewModel, nameof(ViewModel.ResultText));
            scope.BindLabel(error, ViewModel, nameof(ViewModel.ErrorText));
            scope.BindCommand(LoadUiCommand, ViewModel.LoadCommand, () => ViewModel.SelectedKey);
            scope.BindCommand(LoadRibbonCommand, ViewModel.LoadCommand, () => ViewModel.SelectedKey);
            scope.BindCommand(cancel, ViewModel.CancelCommand, () => null);
            scope.BindCommand(reset, ViewModel.ResetCommand, () => null);
            selection.SelectedItem = ViewModel.SelectedKey;
            selection.SelectedIndexChanged += SelectKey;
            ViewModel.PropertyChanged += ProjectKey;
            bindings = scope;
        }
        catch { scope.Dispose(); throw; }
    }

    private void SelectKey(object? sender, EventArgs e) =>
        ViewModel.SelectedKey = selection.SelectedItem as string ?? "";

    private void ProjectKey(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModel.SelectedKey)) selection.SelectedItem = ViewModel.SelectedKey;
    }

    private void DetachBindings()
    {
        if (bindings == null) return;
        selection.SelectedIndexChanged -= SelectKey;
        ViewModel.PropertyChanged -= ProjectKey;
        bindings.Dispose();
        bindings = null;
        LoadUiCommand.Enabled = LoadRibbonCommand.Enabled = reset.Enabled = cancel.Enabled = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            DetachBindings();
            ViewModel.Dispose();
            LoadUiCommand.Dispose();
            LoadRibbonCommand.Dispose();
            reset.Dispose();
            cancel.Dispose();
        }
        base.Dispose(disposing);
    }

    private static async Task<string> LoadFixtureAsync(string key, CancellationToken token)
    {
        await Task.Delay(TimeSpan.FromSeconds(4), token);
        if (key == "B") throw new InvalidOperationException(T("LoadFailure"));
        return T("FixtureA");
    }
}

internal static class BindingText
{
    private static readonly ResourceManager Strings = new("MyWHMS.WinForms.Views.BindingStrings", typeof(BindingText).Assembly);

    internal static string T(string key) => Strings.GetString(key) ?? key;
}
