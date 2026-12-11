using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.Integration;

internal sealed class LocalizationAdmin(NativeSession session)
{
    private const string Root = "Services/Administration/";
    private const string Permission = "Administration:Translation";

    internal static bool Allows(SessionContext? context, string resource, string operation) =>
        context != null && context.HasPermission(Permission) && !context.IsDenied(Root + resource + "/" + operation);

    internal async Task<LanguageEntry[]> LanguagesAsync(SessionContext context, CancellationToken token)
    {
        Demand(context, "Language", "List");
        var page = await session.ReadAsync(context, (client, account) => client.JsonAsync<Rows<LanguageEntry>>(Root + "Language/List",
            account, new { Sort = new[] { "LanguageName", "LanguageId" } }, result => result.Entities is { } languages &&
                languages.All(row => row != null && ValidLanguage(row.LanguageId, row.LanguageName)) &&
                languages.Select(row => row.LanguageId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == languages.Length, token))
            .ConfigureAwait(false);
        return page.Entities!;
    }

    internal async Task SaveLanguageAsync(SessionContext context, string code, string name, bool create, CancellationToken token)
    {
        string action = create ? "Create" : "Update";
        Demand(context, "Language", action);
        if (!ValidLanguage(code, name)) throw new BackendException(BackendFailure.Validation);
        var entity = new { LanguageId = code, LanguageName = name };
        object request = create ? new { Entity = entity } : new { EntityId = code, Entity = entity };
        await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<LanguageAcknowledgement>(Root + "Language/" + action, account, request,
                result => result.EntityId == code, token, onDispatch: sent)).ConfigureAwait(false);
    }

    internal async Task DeleteLanguageAsync(SessionContext context, string code, CancellationToken token)
    {
        Demand(context, "Language", "Delete");
        if (!ValidCode(code)) throw new BackendException(BackendFailure.Validation);
        await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<LanguageDeletion>(Root + "Language/Delete", account, new { EntityId = code },
                result => result.WasAlreadyDeleted.HasValue, token, onDispatch: sent)).ConfigureAwait(false);
    }

    internal async Task<TranslationEntry[]> LoadAsync(SessionContext context, string code, CancellationToken token)
    {
        Demand(context, "Translation", "List");
        if (!CanTranslate(code)) throw new BackendException(BackendFailure.Validation);
        var page = await session.ReadAsync(context, (client, account) => client.JsonAsync<Rows<TranslationEntry>>(Root + "Translation/List",
            account, new { SourceLanguageID = "", TargetLanguageID = code }, result => result.Entities is { } entries &&
                entries.All(row => row != null && !string.IsNullOrWhiteSpace(row.Key)) &&
                entries.Select(row => row.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count() == entries.Length, token)).ConfigureAwait(false);
        return page.Entities!;
    }

    internal async Task UpdateAsync(SessionContext context, string code, TranslationEntry original, string customText, CancellationToken token)
    {
        Demand(context, "Translation", "Update");
        if (!CanTranslate(code) || string.IsNullOrWhiteSpace(original.Key)) throw new BackendException(BackendFailure.Validation);
        var current = (await LoadAsync(context, code, token).ConfigureAwait(false)).SingleOrDefault(row => row.Key == original.Key);
        if (current == null || current.CustomText != original.CustomText) throw new BackendException(BackendFailure.Conflict);
        await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<Dictionary<string, JsonElement>>(Root + "Translation/Update", account,
                new { TargetLanguageID = code, Translations = new Dictionary<string, string> { [original.Key] = customText } },
                result => result.Keys.All(key => key is "Error" or "EntityId"), token, onDispatch: sent)).ConfigureAwait(false);
    }

    internal static bool CanTranslate(string code) => Regex.IsMatch(code, @"\A[a-z]{2}(?:-[A-Z]{2})?\z", RegexOptions.CultureInvariant);
    private static bool ValidLanguage(string? code, string? name) => ValidCode(code) &&
        name is { Length: > 0 and <= 50 } && !name.Any(char.IsControl);
    private static bool ValidCode(string? code) => code is { Length: > 0 and <= 10 } && !code.Any(char.IsControl);

    private static void Demand(SessionContext context, string resource, string operation)
    {
        if (!Allows(context, resource, operation)) throw new BackendException(BackendFailure.Denied);
    }

    private sealed class Rows<T>
    {
        public T[]? Entities { get; set; }
    }

    private sealed class LanguageAcknowledgement
    {
        public string? EntityId { get; set; }
    }

    private sealed class LanguageDeletion
    {
        public bool? WasAlreadyDeleted { get; set; }
    }
}

internal sealed class LanguageEntry
{
    public string LanguageId { get; set; } = "";
    public string LanguageName { get; set; } = "";
    public override string ToString() => LanguageName + " (" + LanguageId + ")";
}

internal sealed class TranslationEntry
{
    public string Key { get; set; } = "";
    public string? SourceText { get; set; }
    public string? TargetText { get; set; }
    public string? CustomText { get; set; }
}
