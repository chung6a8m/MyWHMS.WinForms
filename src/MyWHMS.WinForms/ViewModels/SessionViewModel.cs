using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyWHMS.WinForms.Integration;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class SessionViewModel : ObservableObject
{
    private readonly IClientSession session;
    private readonly Uri? endpoint;
    private bool busy;
    private string error = "";

    internal SessionViewModel(IClientSession session, Uri? endpoint, Func<bool>? allowDisconnect = null)
    {
        this.session = session;
        this.endpoint = endpoint;
        SignIn = new AsyncRelayCommand<SessionCredentials>(AuthenticateAsync, CanSignIn);
        Refresh = new AsyncRelayCommand(token => RunAsync(() => session.RefreshAsync(true, token), token),
            () => !Busy && session.CanRefresh);
        this.allowDisconnect = allowDisconnect ?? (() => true);
        Disconnect = new RelayCommand(() =>
        {
            session.Disconnect();
            ErrorText = "";
            UpdateSession();
        }, () => !Busy && session.HasAccount && this.allowDisconnect());
    }

    private readonly Func<bool> allowDisconnect;

    internal IAsyncRelayCommand<SessionCredentials> SignIn { get; }
    internal IAsyncRelayCommand Refresh { get; }
    internal IRelayCommand Disconnect { get; }
    internal event EventHandler? SessionChanged
    {
        add => session.StateChanged += value;
        remove => session.StateChanged -= value;
    }
    internal bool Busy { get => busy; private set => SetProperty(ref busy, value); }
    internal bool CanEnterCredentials => endpoint != null && session.Context == null && !Busy;
    internal string EndpointText => endpoint?.AbsoluteUri ?? T("SessionNoEndpoint");
    public string ContextText => Busy ? T("SessionWorking") : FormatSession(session, endpoint) +
        (allowDisconnect() ? "" : Environment.NewLine + T("MasterDisconnectLocked"));
    public string ErrorText { get => error; private set => SetProperty(ref error, value); }
    internal IReadOnlyList<SessionWarehouse> Warehouses => session.Context?.Warehouses ?? Array.Empty<SessionWarehouse>();

    internal static string FormatSession(IClientSession session, Uri? endpoint) =>
        session.Context is { } active ? T("SessionActive", active.DisplayName)
        : session.Suspension is { } reason ? T("Session" + reason)
        : T(endpoint == null ? "SessionNoEndpoint" : "SessionSignedOut");

    private bool CanSignIn(SessionCredentials? input) => CanEnterCredentials && input != null &&
        !string.IsNullOrWhiteSpace(input.Username) && !string.IsNullOrEmpty(input.Password);

    private Task AuthenticateAsync(SessionCredentials? input, CancellationToken token) =>
        input == null ? Task.CompletedTask :
            RunAsync(() => session.SignInAsync(input.Username.Trim(), input.Password, token), token);

    private async Task RunAsync(Func<Task<SessionContext>> operation, CancellationToken token)
    {
        if (Busy) return;
        Busy = true;
        ErrorText = "";
        UpdateSession();
        try
        {
            await operation();
        }
        catch (BackendException failure) when (!token.IsCancellationRequested)
        {
            ReportError(failure);
        }
        finally
        {
            Busy = false;
            UpdateSession();
        }
    }

    internal void ReportError(Exception failure) =>
        ErrorText = T(failure is BackendException backend ? "Session" + backend.Failure : "SessionProtocol");

    internal void UpdateSession()
    {
        OnPropertyChanged(nameof(ContextText));
        OnPropertyChanged(nameof(Warehouses));
        OnPropertyChanged(nameof(CanEnterCredentials));
        SignIn.NotifyCanExecuteChanged();
        Refresh.NotifyCanExecuteChanged();
        Disconnect.NotifyCanExecuteChanged();
    }
}

internal sealed class SessionCredentials(string username, string password)
{
    internal string Username { get; } = username;
    internal string Password { get; } = password;
}
