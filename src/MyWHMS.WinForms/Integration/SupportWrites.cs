using System;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.Integration;

internal sealed class SupportOutcomeUnknownException : Exception { }

internal static class SupportWrites
{
    internal static async Task<T> SendAsync<T>(NativeSession session, SessionContext context,
        Func<NativeTransport, string, Action, Task<T>> send, bool warehouseReadScopeMayHideRecord = false)
    {
        bool sent = false;
        try
        {
            return await session.WriteAsync(context, (client, account) =>
                send(client, account, () => sent = true), warehouseReadScopeMayHideRecord).ConfigureAwait(false);
        }
        catch (BackendException error) when (sent && error.Failure is BackendFailure.Connection or BackendFailure.Timeout
            or BackendFailure.Protocol or BackendFailure.ObsoleteContext)
        {
            throw new SupportOutcomeUnknownException();
        }
        catch (OperationCanceledException) when (sent)
        {
            throw new SupportOutcomeUnknownException();
        }
    }
}
