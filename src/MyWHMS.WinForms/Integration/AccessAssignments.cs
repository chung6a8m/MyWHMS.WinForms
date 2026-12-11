using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.Integration;

internal enum AssignmentKind { UserRole, RolePermission, UserPermission }

internal sealed class AccessAssignments(NativeSession session, IPurchasingMasterApi masters)
{
    private const string Administration = "Services/Administration/";
    private const string Keys = Administration + "UserPermission/ListPermissionKeys";
    private const string Inherited = Administration + "UserPermission/ListRolePermissions";
    private static string Route(AssignmentKind kind, string action) => Administration + kind + "/" + action;

    internal static bool Allows(SessionContext? context, AssignmentKind kind, string action) =>
        context != null && context.HasPermission("Administration:Security") && !context.IsDenied(Route(kind, action));

    internal async Task<AssignmentSnapshot> BrowseAsync(SessionContext context, AssignmentKind kind, int id, CancellationToken token)
    {
        var current = await ReadAsync(context, kind, id, token).ConfigureAwait(false);
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var inherited = Array.Empty<string>();
        if (kind == AssignmentKind.UserRole)
        {
            int start = 0;
            while (true)
            {
                var page = await masters.ListAsync(context, MasterDefinitions.Role, null, start, 100, token).ConfigureAwait(false);
                foreach (var role in page.Items) labels[role.Id.ToString(CultureInfo.InvariantCulture)] = role.Name;
                start += page.Items.Count;
                if (start >= page.TotalCount || page.Items.Count == 0) break;
            }
        }
        else
        {
            var keys = await ReadValuesAsync<string>(context, Keys, new { }, ValidKey, token).ConfigureAwait(false);
            foreach (var key in keys) labels[key] = key;
            if (kind == AssignmentKind.UserPermission)
                inherited = await ReadValuesAsync<string>(context, Inherited, new { UserID = id }, ValidKey, token).ConfigureAwait(false);
        }
        foreach (string key in current.Keys.Concat(inherited))
            if (!labels.ContainsKey(key)) labels.Add(key, key);
        return new AssignmentSnapshot(labels, current, new HashSet<string>(inherited, StringComparer.OrdinalIgnoreCase));
    }

    internal async Task<Dictionary<string, bool>> ReadAsync(SessionContext context, AssignmentKind kind, int id, CancellationToken token)
    {
        if (!Allows(context, kind, "List")) throw new BackendException(BackendFailure.Denied);
        if (id <= 0) throw new BackendException(BackendFailure.Validation);
        var route = Route(kind, "List");
        var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        switch (kind)
        {
            case AssignmentKind.UserRole:
                foreach (int role in await ReadValuesAsync<int>(context, route, new { UserID = id }, value => value > 0, token)
                    .ConfigureAwait(false))
                    result[role.ToString(CultureInfo.InvariantCulture)] = true;
                break;
            case AssignmentKind.RolePermission:
                foreach (string key in await ReadValuesAsync<string>(context, route, new { RoleID = id }, ValidKey, token)
                    .ConfigureAwait(false)) result[key] = true;
                break;
            case AssignmentKind.UserPermission:
                foreach (var permission in await ReadValuesAsync<PermissionRow>(context, route, new { UserID = id },
                    item => item != null && ValidKey(item.PermissionKey) && item.Granted.HasValue, token).ConfigureAwait(false))
                    result[permission.PermissionKey!] = permission.Granted!.Value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
        return result;
    }

    internal async Task SaveAsync(SessionContext context, AssignmentKind kind, int id, Dictionary<string, bool> original,
        Dictionary<string, bool> proposed, CancellationToken token)
    {
        if (!Allows(context, kind, "Update")) throw new BackendException(BackendFailure.Denied);
        if (id <= 0 || proposed.Keys.Any(key => !ValidKey(key)) ||
            kind != AssignmentKind.UserPermission && proposed.Values.Any(value => !value) ||
            kind == AssignmentKind.UserRole && proposed.Keys.Any(key => !int.TryParse(key, NumberStyles.None,
                CultureInfo.InvariantCulture, out int role) || role <= 0))
            throw new BackendException(BackendFailure.Validation);
        var current = await ReadAsync(context, kind, id, token).ConfigureAwait(false);
        if (!Same(current, original)) throw new BackendException(BackendFailure.Conflict);
        object request = kind switch
        {
            AssignmentKind.UserRole => new { UserID = id, Roles = proposed.Keys.Select(key => int.Parse(key, CultureInfo.InvariantCulture)).ToArray() },
            AssignmentKind.RolePermission => new { RoleID = id, Permissions = proposed.Keys.ToArray() },
            AssignmentKind.UserPermission => new { UserID = id, Permissions = proposed.Select(pair =>
                new { PermissionKey = pair.Key, Granted = pair.Value }).ToArray() },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<Dictionary<string, JsonElement>>(Route(kind, "Update"), account, request,
                result => result.Keys.All(key => key is "Error" or "EntityId"), token, onDispatch: sent)).ConfigureAwait(false);
    }

    internal static bool Same(Dictionary<string, bool> a, Dictionary<string, bool> b) =>
        a.Count == b.Count && a.All(pair => b.TryGetValue(pair.Key, out bool value) && value == pair.Value);

    private async Task<T[]> ReadValuesAsync<T>(SessionContext context, string path, object request, Func<T, bool> validate,
        CancellationToken token)
    {
        if (context.IsDenied(path)) throw new BackendException(BackendFailure.Denied);
        var page = await session.ReadAsync(context, (client, account) => client.JsonAsync<Rows<T>>(path, account, request,
            result => result.Entities is { } values && values.All(validate), token)).ConfigureAwait(false);
        return page.Entities!;
    }

    private static bool ValidKey(string? value) => value is { Length: > 0 and <= 100 } && !value.Any(char.IsControl);

    private sealed class Rows<T>
    {
        public T[]? Entities { get; set; }
    }

    private sealed class PermissionRow
    {
        public string? PermissionKey { get; set; }
        public bool? Granted { get; set; }
    }
}

internal sealed class AssignmentSnapshot(Dictionary<string, string> labels, Dictionary<string, bool> current,
    HashSet<string> inherited)
{
    internal Dictionary<string, string> Labels { get; } = labels;
    internal Dictionary<string, bool> Current { get; set; } = current;
    internal HashSet<string> Inherited { get; } = inherited;
}
