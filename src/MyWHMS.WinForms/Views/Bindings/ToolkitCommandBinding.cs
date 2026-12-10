using System;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Krypton.Toolkit;

namespace MyWHMS.WinForms.Views.Bindings;

internal sealed class ToolkitCommandBinding : IDisposable
{
    private readonly KryptonCommand source;
    private readonly ICommand command;
    private readonly Func<object?> parameter;
    private readonly WinFormsDispatcher dispatcher;
    private readonly Action<Exception> reportError;
    private readonly Action detachExecute;
    private bool executing;
    private volatile bool disposed;

    internal ToolkitCommandBinding(KryptonCommand source, ICommand command, Func<object?> parameter,
        WinFormsDispatcher dispatcher, Action<Exception> reportError, Func<Action, Action> subscribeExecute)
    {
        this.source = source;
        this.command = command;
        this.parameter = parameter;
        this.dispatcher = dispatcher;
        this.reportError = reportError;
        detachExecute = subscribeExecute(OnExecute);
        command.CanExecuteChanged += OnCanExecuteChanged;
    }

    private bool IsLive => !disposed && dispatcher.IsLive;
    private bool CanExecute(object? value) =>
        !executing && command is not IAsyncRelayCommand { IsRunning: true } && command.CanExecute(value);

    private async void OnExecute() => await ExecuteAsync();
    private void OnCanExecuteChanged(object? sender, EventArgs e) => Refresh();

    internal async Task ExecuteAsync()
    {
        if (!IsLive) return;
        try
        {
            var value = parameter();
            if (!CanExecute(value)) return;
            executing = true;
            try
            {
                if (command is IAsyncRelayCommand asyncCommand)
                {
                    var operation = asyncCommand.ExecuteAsync(value);
                    Refresh();
                    await operation;
                }
                else
                    command.Execute(value);
            }
            finally
            {
                executing = false;
                Refresh();
            }
        }
        catch (OperationCanceledException) when (command is IAsyncRelayCommand)
        {
            // A cancelled Toolkit operation has no error to present.
        }
        catch (Exception error)
        {
            if (IsLive) reportError(error);
        }
    }

    internal void Refresh()
    {
        if (!IsLive) return;
        if (dispatcher.IsUiThread) UpdateEnabled();
        else dispatcher.TryPost(UpdateEnabled);
    }

    private void UpdateEnabled()
    {
        if (!IsLive) return;
        try { source.Enabled = CanExecute(parameter()); }
        catch (Exception error) { reportError(error); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        command.CanExecuteChanged -= OnCanExecuteChanged;
        detachExecute();
    }
}
