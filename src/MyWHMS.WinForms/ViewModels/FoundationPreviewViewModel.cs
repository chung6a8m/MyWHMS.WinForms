namespace MyWHMS.WinForms.ViewModels;

public partial class FoundationPreviewViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    private string sampleText = string.Empty;

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ResetSampleText()
    {
        SampleText = string.Empty;
    }
}
