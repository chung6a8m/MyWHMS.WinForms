using System;
using System.Windows.Forms;
using System.Windows.Input;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.Resources;
using MyWHMS.WinForms.ViewModels;

namespace MyWHMS.WinForms.Views;

public partial class WorkbenchForm : AppForm
{
    private ICommand? resetCommand;

    // Designer construction is local only: no service provider, configuration or network access.
    public WorkbenchForm()
    {
        InitializeComponent();

        // The localization serializer captures default row styles along with the text.
        // Reset them so the rows inherit the current list font and colors.
        foreach (ListViewItem item in sampleList.Items)
        {
            foreach (ListViewItem.ListViewSubItem subItem in item.SubItems)
            {
                subItem.ResetStyle();
            }
        }
    }

    public WorkbenchForm(FoundationPreviewViewModel viewModel, ClientConfiguration configuration)
        : this()
    {
        if (viewModel == null)
        {
            throw new ArgumentNullException(nameof(viewModel));
        }

        if (configuration == null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        sampleTextBox.DataBindings.Add(
            nameof(sampleTextBox.Text), viewModel, nameof(FoundationPreviewViewModel.SampleText),
            formattingEnabled: false, DataSourceUpdateMode.OnPropertyChanged);

        resetCommand = viewModel.ResetSampleTextCommand;
        resetCommand.CanExecuteChanged += ResetCommand_CanExecuteChanged;
        resetButton.Click += ResetButton_Click;
        ResetCommand_CanExecuteChanged(this, EventArgs.Empty);

        configurationStatus.Text = ApplicationText.Get(configuration.ServerBaseUri == null ? "UnconfiguredStatus" : "ConfiguredStatus");
    }

    private void ResetButton_Click(object? sender, EventArgs e)
    {
        if (resetCommand != null && resetCommand.CanExecute(null))
        {
            resetCommand.Execute(null);
        }
    }

    private void ResetCommand_CanExecuteChanged(object? sender, EventArgs e)
    {
        resetButton.Enabled = resetCommand?.CanExecute(null) == true;
    }

    private void DetachBindings()
    {
        if (resetCommand != null)
        {
            resetCommand.CanExecuteChanged -= ResetCommand_CanExecuteChanged;
            resetCommand = null;
        }

        if (resetButton != null)
        {
            resetButton.Click -= ResetButton_Click;
        }

        sampleTextBox?.DataBindings.Clear();
    }
}
