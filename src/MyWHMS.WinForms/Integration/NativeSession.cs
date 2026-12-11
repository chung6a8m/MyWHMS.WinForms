using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.Integration;

internal interface IClientSession
{
    event EventHandler? StateChanged;
    SessionContext? Context { get; }
    BackendFailure? Suspension { get; }
    bool CanRefresh { get; }
    bool HasAccount { get; }
    Task<SessionContext> SignInAsync(string username, string password, CancellationToken token);
    Task<SessionContext> RefreshAsync(bool full, CancellationToken token);
    void Disconnect();
}

internal sealed class NativeSession(Uri? server) : IClientSession, IDisposable
{
    private const string StatusPath = "Account/SessionStatus";
    private const string FullStatusPath = StatusPath + "?refreshToken=true&refreshAuthorization=true&refreshWarehouseScope=true";
    private readonly object sync = new();
    private NativeTransport? transport;
    private SessionBinding? binding;
    private SessionContext? context;
    private BackendFailure? suspension;
    private object? signIn;
    private RefreshRequest? refresh;
    private long revision;
    private bool disposed;

    public event EventHandler? StateChanged;

    public SessionContext? Context { get { lock (sync) return context; } }
    public BackendFailure? Suspension { get { lock (sync) return suspension; } }
    public bool CanRefresh { get { lock (sync) return context != null || RefreshCanRecover; } }
    public bool HasAccount { get { lock (sync) return binding != null; } }
    private bool RefreshCanRecover => suspension is BackendFailure.Antiforgery or BackendFailure.AuthorizationStale;

    public async Task<SessionContext> SignInAsync(string username, string password, CancellationToken token)
    {
        var attempt = new object();
        SessionBinding? previousBinding;
        lock (sync)
        {
            if (disposed || signIn != null) throw new BackendException(BackendFailure.ObsoleteContext);
            signIn = attempt;
            previousBinding = binding;
        }

        NativeTransport? candidate = null;
        try
        {
            candidate = new NativeTransport(server);
            await candidate.BeginLoginAsync(token).ConfigureAwait(false);
            await candidate.JsonAsync<object>(NativeTransport.LoginPath, previousBinding?.Account,
                new { Username = username, Password = password }, _ => true, token).ConfigureAwait(false);
            var identity = await QueryStatusAsync(candidate, false, previousBinding?.Account, token).ConfigureAwait(false);
            var activeBinding = previousBinding ?? new SessionBinding(server!, identity.UserId!);
            var full = await QueryStatusAsync(candidate, true, activeBinding.Account, token).ConfigureAwait(false);
            var verified = new SessionContext(activeBinding, full);
            lock (sync)
            {
                token.ThrowIfCancellationRequested();
                if (signIn != attempt || disposed) throw new BackendException(BackendFailure.ObsoleteContext);
                transport?.Dispose();
                transport = candidate;
                candidate = null;
                binding = activeBinding;
                suspension = null;
                context = verified;
                refresh = null;
                revision++;
            }
            StateChanged?.Invoke(this, EventArgs.Empty);
            return verified;
        }
        finally
        {
            candidate?.Dispose();
            lock (sync)
            {
                if (signIn == attempt) signIn = null;
            }
        }
    }

    public Task<SessionContext> RefreshAsync(bool full, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (disposed || transport == null || binding == null ||
                (context == null && (!full || !RefreshCanRecover)))
                throw new BackendException(suspension ?? BackendFailure.ObsoleteContext);
            if (refresh == null || refresh.Revision != revision || (full && !refresh.Full))
            {
                // Keep token updates ordered, including a recovery queued behind an obsolete refresh.
                var preceding = refresh?.Result;
                refresh = new RefreshRequest(full, revision);
                refresh.Result = RefreshCoreAsync(refresh, transport, binding, preceding);
            }
            return WaitForRefreshAsync(refresh.Result!, token);
        }
    }

    private async Task<SessionContext> RefreshCoreAsync(RefreshRequest request, NativeTransport client,
        SessionBinding owner, Task<SessionContext>? preceding)
    {
        // Let the shared task be assigned before any completion can clear its slot.
        await Task.Yield();
        long startingRevision = request.Revision;
        try
        {
            if (preceding != null)
            {
                try { await preceding.ConfigureAwait(false); }
                catch (BackendException) { } // The current version determines whether the preceding result retired this context.
            }
            lock (sync) EnsureCurrent(client, startingRevision);
            var reply = await QueryStatusAsync(client, request.Full, owner.Account, CancellationToken.None).ConfigureAwait(false);
            SessionContext current;
            lock (sync)
            {
                EnsureCurrent(client, startingRevision);
                if (request.Full)
                {
                    context = new SessionContext(owner, reply);
                    suspension = null;
                    revision++;
                }
                current = context!;
            }
            if (request.Full) StateChanged?.Invoke(this, EventArgs.Empty);
            return current;
        }
        catch (BackendException error)
        {
            SuspendIfCurrent(client, startingRevision, error, fullRefresh: request.Full);
            throw;
        }
        catch (ObjectDisposedException)
        {
            throw new BackendException(BackendFailure.ObsoleteContext);
        }
        finally
        {
            lock (sync)
            {
                if (refresh == request) refresh = null;
            }
        }
    }

    private static async Task<SessionContext> WaitForRefreshAsync(Task<SessionContext> shared, CancellationToken token)
    {
        var canceled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(() => canceled.TrySetResult(true));
        if (await Task.WhenAny(shared, canceled.Task).ConfigureAwait(false) != shared)
        {
            // Another tab can keep using this task. Observe its error even if every waiter cancels.
            _ = shared.ContinueWith(task => _ = task.Exception, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            token.ThrowIfCancellationRequested();
        }
        var result = await shared.ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return result;
    }

    private static async Task<SessionStatus> QueryStatusAsync(NativeTransport client, bool full, string? account,
        CancellationToken token)
    {
        var reply = await client.JsonAsync<SessionStatus>(full ? FullStatusPath : StatusPath, account, null,
            status => status.AccountInactive.HasValue && status.UserId != null, token,
            status => full && status.AccountInactive == false && status.UserId == account).ConfigureAwait(false);
        if (reply.AccountInactive == true)
            throw new BackendException(BackendFailure.Inactive);
        if (reply.UserId == "")
            throw new BackendException(BackendFailure.Expired);
        if (!int.TryParse(reply.UserId, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0)
            throw new BackendException(BackendFailure.Protocol);
        if (account != null && !string.Equals(account, reply.UserId, StringComparison.Ordinal))
            throw new BackendException(BackendFailure.AccountChanged);
        if (full)
        {
            if (reply.UserData?.UserId != id || string.IsNullOrWhiteSpace(reply.UserData.Username) ||
                reply.UserData.Permissions == null || reply.DeniedServiceActions == null || reply.Warehouses == null ||
                reply.Warehouses.Any(w => w == null || w.Id <= 0 || string.IsNullOrWhiteSpace(w.Name)) ||
                reply.Warehouses.Select(w => w.Id).Distinct().Count() != reply.Warehouses.Length ||
                reply.UserData.Permissions.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != reply.UserData.Permissions.Count)
                throw new BackendException(BackendFailure.Protocol);
            client.RequireAuthenticatedCookies();
        }
        return reply;
    }

    internal Task<T> ReadAsync<T>(SessionContext expected, Func<NativeTransport, string, Task<T>> read,
        bool warehouseReadScopeMayHideRecord = false) =>
        ExecuteAsync(expected, read, warehouseReadScopeMayHideRecord, writeOwner: null);

    // A validated write receipt belongs to the dispatched command and its original binding.
    // The caller must authorize any follow-up read against the current context.
    internal Task<T> WriteAsync<T>(SessionContext expected, Func<NativeTransport, string, Task<T>> write,
        bool warehouseReadScopeMayHideRecord = false) =>
        ExecuteAsync(expected, write, warehouseReadScopeMayHideRecord, writeOwner: expected.Binding);

    private async Task<T> ExecuteAsync<T>(SessionContext expected, Func<NativeTransport, string, Task<T>> request,
        bool warehouseReadScopeMayHideRecord, SessionBinding? writeOwner)
    {
        NativeTransport client;
        long startingRevision;
        lock (sync)
        {
            if (transport == null || context == null || !ReferenceEquals(context, expected))
                throw new BackendException(BackendFailure.ObsoleteContext);
            client = transport;
            startingRevision = revision;
        }

        try
        {
            var result = await request(client, expected.Binding.Account).ConfigureAwait(false);
            lock (sync)
            {
                if (writeOwner == null) EnsureCurrent(client, startingRevision);
                else EnsureBinding(writeOwner);
            }
            return result;
        }
        catch (BackendException error)
        {
            SuspendIfCurrent(client, startingRevision, error,
                warehouseReadScopeMayHideRecord: warehouseReadScopeMayHideRecord, writeOwner: writeOwner);
            throw;
        }
        catch (ObjectDisposedException)
        {
            throw new BackendException(BackendFailure.ObsoleteContext);
        }
    }

    private void SuspendIfCurrent(NativeTransport client, long startingRevision, BackendException error,
        bool fullRefresh = false, bool warehouseReadScopeMayHideRecord = false, SessionBinding? writeOwner = null)
    {
        lock (sync)
        {
            if (writeOwner == null) EnsureCurrent(client, startingRevision);
            else
            {
                EnsureBinding(writeOwner);
                // A reply to an older write cannot retire a newer authorization snapshot.
                if (transport != client || revision != startingRevision) return;
            }
            var reason = error.Failure switch
            {
                BackendFailure.Expired or BackendFailure.Inactive or BackendFailure.AccountChanged or
                    BackendFailure.Antiforgery => error.Failure,
                BackendFailure.Denied when error.Code is "AccessDenied" or "WarehouseScopeDenied" => BackendFailure.AuthorizationStale,
                BackendFailure.Unavailable when warehouseReadScopeMayHideRecord &&
                    error.Code is "EntityNotFound" or "DocumentUnavailable" or "AttachmentUnavailable" =>
                    BackendFailure.AuthorizationStale,
                BackendFailure.Protocol when fullRefresh => BackendFailure.AuthorizationStale,
                _ => (BackendFailure?)null
            };
            if (reason == null) return;
            suspension = reason;
            context = null;
            revision++;
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void EnsureCurrent(NativeTransport client, long startingRevision)
    {
        if (transport != client || revision != startingRevision)
            throw new BackendException(BackendFailure.ObsoleteContext);
    }

    private void EnsureBinding(SessionBinding expected)
    {
        if (!ReferenceEquals(binding, expected)) throw new BackendException(BackendFailure.ObsoleteContext);
    }

    public void Disconnect()
    {
        lock (sync) Clear();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
            Clear();
            StateChanged = null;
        }
    }

    private void Clear()
    {
        transport?.Dispose();
        transport = null;
        binding = null;
        context = null;
        suspension = null;
        signIn = null;
        refresh = null;
        revision++;
    }

    private sealed class RefreshRequest(bool full, long revision)
    {
        internal bool Full { get; } = full;
        internal long Revision { get; } = revision;
        internal Task<SessionContext>? Result { get; set; }
    }
}
