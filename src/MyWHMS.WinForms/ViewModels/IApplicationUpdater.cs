using System;
using System.Threading;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class ClientRelease(Version version, string backendRevision)
{
    internal Version Version { get; } = version;
    internal string BackendRevision { get; } = backendRevision;
}

internal interface IApplicationUpdater
{
    Task<ClientRelease?> CheckAsync(CancellationToken token);
    Task PrepareAsync(ClientRelease release, CancellationToken token);
    void LaunchPrepared();
}
