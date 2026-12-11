using System;
using System.Collections.Generic;

namespace MyWHMS.WinForms.Integration;

internal sealed class SessionContext
{
    private readonly HashSet<string> deniedActions;
    private readonly Dictionary<string, bool> permissions;

    internal SessionContext(SessionBinding binding, SessionStatus reply)
    {
        Binding = binding;
        DisplayName = string.IsNullOrWhiteSpace(reply.UserData!.DisplayName) ? reply.UserData.Username! : reply.UserData.DisplayName!;
        IssuedUtc = reply.IssuedUtc;
        ExpiresUtc = reply.ExpiresUtc;
        permissions = new Dictionary<string, bool>(reply.UserData.Permissions!, StringComparer.OrdinalIgnoreCase);
        deniedActions = new HashSet<string>(reply.DeniedServiceActions!, StringComparer.OrdinalIgnoreCase);
        Warehouses = Array.AsReadOnly(reply.Warehouses!);
    }

    internal SessionBinding Binding { get; }
    internal string DisplayName { get; }
    internal DateTimeOffset? IssuedUtc { get; }
    internal DateTimeOffset? ExpiresUtc { get; }
    internal IReadOnlyList<SessionWarehouse> Warehouses { get; }
    internal bool HasPermission(string permission) => permissions.TryGetValue(permission, out bool granted) && granted;
    internal bool IsDenied(string action) => deniedActions.Contains(action);
}

// Reference identity persists through same-account recovery and is retired on local sign-out.
internal sealed class SessionBinding(Uri server, string account)
{
    internal Uri Server { get; } = server;
    internal string Account { get; } = account;
}

internal sealed class SessionWarehouse(int id, string name)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
}

internal sealed class SessionStatus
{
    public string? UserId { get; set; }
    public bool? AccountInactive { get; set; }
    public DateTimeOffset? IssuedUtc { get; set; }
    public DateTimeOffset? ExpiresUtc { get; set; }
    public SessionUser? UserData { get; set; }
    public string[]? DeniedServiceActions { get; set; }
    public SessionWarehouse[]? Warehouses { get; set; }
}

internal sealed class SessionUser
{
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public string? DisplayName { get; set; }
    public Dictionary<string, bool>? Permissions { get; set; }
}
