using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Trait("Suite", "Unit")]
public sealed class FoundationPreviewViewModelTests
{
    [Fact]
    public void SampleText_ResetCommand_RaisesNotificationsAndClearsText()
    {
        var viewModel = new FoundationPreviewViewModel();
        var changes = new List<string>();
        ((INotifyPropertyChanged)viewModel).PropertyChanged += (_, args) => changes.Add(args.PropertyName ?? "<missing>");

        viewModel.SampleText = "Dữ liệu thử nghiệm";

        Assert.Equal("Dữ liệu thử nghiệm", viewModel.SampleText);
        Assert.Equal(new[] { nameof(FoundationPreviewViewModel.SampleText) }, changes);

        ICommand reset = viewModel.ResetSampleTextCommand;
        Assert.True(reset.CanExecute(null));
        reset.Execute(null);

        Assert.Equal(string.Empty, viewModel.SampleText);
        Assert.Equal(new[] { nameof(FoundationPreviewViewModel.SampleText), nameof(FoundationPreviewViewModel.SampleText) }, changes);
    }
}
