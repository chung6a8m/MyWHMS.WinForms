using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static MyWHMS.WinForms.Integration.PurchasingFormat;

namespace MyWHMS.WinForms.Integration;

internal sealed class PersonalApi(NativeSession session)
{
    private const string ProfilePath = "Services/Membership/PersonalProfile/";
    private const string TodoPath = "Services/Todo/PersonalTodo/";
    internal const int MaxAvatarBytes = 2 * 1024 * 1024;

    internal static bool ProfileAllows(SessionContext? context, string action) =>
        context != null && !context.IsDenied(ProfilePath + action);

    internal static bool TodoAllows(SessionContext? context, string action) =>
        context != null && !context.IsDenied(TodoPath + action);

    internal Task<ProfileDetails> ProfileAsync(SessionContext context, CancellationToken token)
    {
        Demand(ProfileAllows(context, "Retrieve"));
        return session.ReadAsync(context, (client, account) => client.JsonAsync<ProfileDetails>(
            ProfilePath + "Retrieve", account, new { }, ValidProfile, token));
    }

    internal Task<ProfileDetails> UpdateProfileAsync(SessionContext context, ProfileInput input, CancellationToken token)
    {
        Demand(ProfileAllows(context, "Update"));
        if (!input.IsValid) throw new BackendException(BackendFailure.Validation);
        return SupportWrites.SendAsync(session, context, (client, account, sent) => client.JsonAsync<ProfileDetails>(
            ProfilePath + "Update", account, input, result => ValidProfile(result) && input.Matches(result), token, onDispatch: sent));
    }

    internal Task<BackendFile> ExportProfileAsync(SessionContext context, CancellationToken token)
    {
        Demand(ProfileAllows(context, "Export"));
        return session.ReadAsync(context, (client, account) =>
            client.FileAsync(ProfilePath + "Export", account, new { }, true, token));
    }

    internal Task<BackendFile> AvatarAsync(SessionContext context, CancellationToken token)
    {
        Demand(ProfileAllows(context, "Avatar"));
        return session.ReadAsync(context, (client, account) => client.AvatarAsync(ProfilePath + "Avatar", account, MaxAvatarBytes, token));
    }

    internal async Task UploadAvatarAsync(SessionContext context, string name, byte[] content, CancellationToken token)
    {
        Demand(ProfileAllows(context, "UploadAvatar"));
        var extension = System.IO.Path.GetExtension(name).ToLowerInvariant();
        if (content.Length is <= 0 or > MaxAvatarBytes || name.Any(char.IsControl) || extension is not (".png" or ".jpg" or ".jpeg"))
            throw new BackendException(BackendFailure.Validation);
        using var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new MediaTypeHeaderValue(extension == ".png" ? "image/png" : "image/jpeg");
        form.Add(part, "file", name);
        await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<Dictionary<string, JsonElement>>(ProfilePath + "UploadAvatar", account, form,
                EmptyReceipt, token, onDispatch: sent)).ConfigureAwait(false);
    }

    internal Task<TodoPage> ListTodosAsync(SessionContext context, int skip, int take, CancellationToken token)
    {
        Demand(TodoAllows(context, "List"));
        if (skip < 0 || take is < 1 or > 100 || skip > int.MaxValue - take)
            throw new BackendException(BackendFailure.Validation);
        return session.ReadAsync(context, (client, account) => client.JsonAsync<TodoPage>(TodoPath + "List", account,
            new { Skip = skip, Take = take }, page => page.Entities is { } rows && rows.Length <= take &&
                page.TotalCount >= rows.Length && rows.All(row => ValidTodo(row) &&
                    row.ItemCount is >= 0 and <= 200 && row.CompletedCount >= 0 && row.CompletedCount <= row.ItemCount), token));
    }

    internal Task<TodoDetails> TodoAsync(SessionContext context, string id, CancellationToken token)
    {
        Demand(TodoAllows(context, "Retrieve"));
        if (Identity(id) <= 0) throw new BackendException(BackendFailure.Validation);
        return session.ReadAsync(context, (client, account) => client.JsonAsync<TodoDetails>(TodoPath + "Retrieve",
            account, new { Id = id }, result => result.Id == id && ValidTodo(result) && ValidItems(result.Items), token));
    }

    internal Task<TodoIdentity> SaveTodoAsync(SessionContext context, TodoInput input, CancellationToken token)
    {
        string action = input.Id == null ? "Create" : "Update";
        Demand(TodoAllows(context, action));
        long revision = Identity(input.Revision);
        if ((input.Id == null ? input.Revision != null : Identity(input.Id) <= 0 || revision <= 0 || revision == long.MaxValue) ||
            !ValidName(input.Name) || !ValidDescription(input.Description) || !ValidItems(input.Items))
            throw new BackendException(BackendFailure.Validation);
        return SupportWrites.SendAsync(session, context, (client, account, sent) => client.JsonAsync<TodoIdentity>(
            TodoPath + action, account, input, receipt => Identity(receipt.Id) > 0 &&
                (input.Id == null ? Identity(receipt.Revision) == 1 :
                    receipt.Id == input.Id && Identity(receipt.Revision) == revision + 1), token, onDispatch: sent));
    }

    internal async Task DeleteTodoAsync(SessionContext context, string id, string revision, CancellationToken token)
    {
        Demand(TodoAllows(context, "Delete"));
        if (Identity(id) <= 0 || Identity(revision) <= 0) throw new BackendException(BackendFailure.Validation);
        await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<TodoDeletion>(TodoPath + "Delete", account,
                new { Id = id, Revision = revision }, result => result.WasAlreadyDeleted == false, token,
                onDispatch: sent)).ConfigureAwait(false);
    }

    internal Task<BackendFile> ExportTodoAsync(SessionContext context, string? id, CancellationToken token)
    {
        Demand(TodoAllows(context, "Export"));
        if (id != null && Identity(id) == 0) throw new BackendException(BackendFailure.Validation);
        return session.ReadAsync(context, (client, account) =>
            client.FileAsync(TodoPath + "Export", account, new { Id = id }, true, token));
    }

    private static bool ValidProfile(ProfileDetails result) => result.HasAvatar.HasValue &&
        result.FirstName is null or { Length: <= 100 } && result.LastName is null or { Length: <= 100 } &&
        result.CompanyLabel is null or { Length: <= 200 };
    private static bool ValidTodo(TodoEntry? result) => result != null && Identity(result.Id) > 0 &&
        Identity(result.Revision) > 0 && ValidName(result.Name) && ValidDescription(result.Description);
    private static bool ValidItems(TodoItem[]? items) => items is { Length: <= 200 } &&
        items.All(item => item != null && ValidName(item.Name) && ValidDescription(item.Description) && item.Completed.HasValue);
    private static bool ValidName(string? input) => input?.Trim() is { Length: > 0 and <= 200 } name && !name.Any(char.IsControl);
    private static bool ValidDescription(string? input) => input == null || input.Length <= 2000 &&
        !input.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'));
    private static bool EmptyReceipt(Dictionary<string, JsonElement> receipt) => receipt.Keys.All(key => key == "Error");

    private sealed class TodoDeletion
    {
        public bool? WasAlreadyDeleted { get; set; }
    }

    private static void Demand(bool allowed)
    {
        if (!allowed) throw new BackendException(BackendFailure.Denied);
    }
}

internal sealed class ProfileInput(string first, string last, string company)
{
    public string FirstName { get; } = first.Trim();
    public string LastName { get; } = last.Trim();
    public string? CompanyLabel { get; } = string.IsNullOrWhiteSpace(company) ? null : company.Trim();
    internal bool IsValid => FirstName.Length is > 0 and <= 100 && LastName.Length is > 0 and <= 100 &&
        CompanyLabel?.Length is not > 200 && !FirstName.Any(char.IsControl) && !LastName.Any(char.IsControl) &&
        CompanyLabel?.Any(char.IsControl) != true;
    internal bool Matches(ProfileDetails row) => FirstName == row.FirstName && LastName == row.LastName && CompanyLabel == row.CompanyLabel;
}

internal sealed class ProfileDetails
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyLabel { get; set; }
    public bool? HasAvatar { get; set; }
}

internal class TodoIdentity
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
}

internal class TodoEntry : TodoIdentity
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}

internal sealed class TodoSummary : TodoEntry
{
    public int ItemCount { get; set; }
    public int CompletedCount { get; set; }
}

internal sealed class TodoDetails : TodoEntry
{
    public TodoItem[]? Items { get; set; }
}

internal sealed class TodoItem
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool? Completed { get; set; }
}

internal sealed class TodoPage
{
    public TodoSummary[]? Entities { get; set; }
    public int? TotalCount { get; set; }
}

internal sealed class TodoInput(string? id, string? revision, string name, string? description, TodoItem[] items)
{
    public string? Id { get; } = id;
    public string? Revision { get; } = revision;
    public string Name { get; } = name.Trim();
    public string? Description { get; } = Normalize(description);
    public TodoItem[] Items { get; } = items.Select(item => new TodoItem
    {
        Name = item.Name?.Trim(), Description = Normalize(item.Description), Completed = item.Completed
    }).ToArray();

    internal bool Matches(TodoDetails todo) => Name == todo.Name && Description == todo.Description &&
        todo.Items!.Length == Items.Length && todo.Items.Zip(Items, (saved, submitted) => saved.Name == submitted.Name &&
            saved.Description == submitted.Description && saved.Completed == submitted.Completed).All(match => match);

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text!.Trim();
}
