using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static MyWHMS.WinForms.Views.BindingText;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class BindingPreviewViewModel : ObservableObject, IDisposable
{
    private readonly Func<string, CancellationToken, Task<string>> load;
    private readonly CancellationToken lifetime;
    private readonly Guid pageKey;
    private readonly RelayCommand cancel;
    private string context;
    private string inputText = T("InitialInput");
    private string selectedKey = "A";
    private string resultText = "";
    private string errorText = "";
    private long generation;
    private bool running;
    private bool cancelling;
    private bool disposed;

    internal BindingPreviewViewModel(Func<string, CancellationToken, Task<string>> load,
        CancellationToken lifetime, Guid pageKey, string context)
    {
        this.load = load;
        this.lifetime = lifetime;
        this.pageKey = pageKey;
        this.context = context;
        ResetCommand = new RelayCommand(() => InputText = T("InitialInput"));
        LoadCommand = new AsyncRelayCommand<string>(LoadAsync, CanLoad);
        CancelCommand = cancel = new RelayCommand(InvalidateRequest, () => IsLive && running && !cancelling);
    }

    public string InputText { get => inputText; set => SetProperty(ref inputText, value); }

    public string SelectedKey
    {
        get => selectedKey;
        set
        {
            if (selectedKey == value) return;
            selectedKey = value;
            InvalidateRequest();
            OnPropertyChanged();
        }
    }

    public string ResultText { get => resultText; private set => SetProperty(ref resultText, value); }
    public string ErrorText { get => errorText; private set => SetProperty(ref errorText, value); }
    internal IRelayCommand ResetCommand { get; }
    internal IAsyncRelayCommand<string> LoadCommand { get; }
    internal ICommand CancelCommand { get; }

    private bool IsLive => !disposed && !lifetime.IsCancellationRequested;

    private bool CanLoad(string? key) => IsLive && !running && !string.IsNullOrEmpty(key) && key == SelectedKey;

    internal void ChangeContext(string context)
    {
        if (this.context == context) return;
        this.context = context;
        InvalidateRequest();
    }

    internal void ReportBindingError(Exception error)
    {
        if (IsLive) ErrorText = T("BindingFailure");
    }

    private void InvalidateRequest()
    {
        generation++;
        if (running && !cancelling)
        {
            cancelling = true;
            LoadCommand.Cancel();
        }

        RefreshCommands();
    }

    private async Task LoadAsync(string? key, CancellationToken commandToken)
    {
        if (!CanLoad(key)) return;
        var request = (Page: pageKey, Context: context, Generation: ++generation, Key: key);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(lifetime, commandToken);
        var token = operation.Token;
        running = true;
        cancelling = false;
        bool Current() => IsLive && !token.IsCancellationRequested &&
            request == (pageKey, context, generation, SelectedKey);

        try
        {
            ErrorText = "";
            RefreshCommands();
            if (!Current()) return;
            string result;
            try { result = await load(key!, token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception)
            {
                if (Current()) ErrorText = T("LoadFailure");
                return;
            }

            if (Current()) ResultText = result;
        }
        finally
        {
            running = false;
            cancelling = false;
            if (IsLive) RefreshCommands();
        }
    }

    private void RefreshCommands()
    {
        LoadCommand.NotifyCanExecuteChanged();
        cancel.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        InvalidateRequest();
    }
}
