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

internal enum AttachmentOwnerKind
{
    PurchaseOrder, PurchaseReceipt, SalesOrder, SalesDelivery, WarehouseTransfer, StockCount, StockAdjustment, CommercialReturn
}

internal interface IAttachmentsApi
{
    Task<AttachmentOwners> OwnersAsync(SessionContext context, AttachmentOwnerKind kind, string? search, int skip, int take,
        CancellationToken token);
    Task<AttachmentList> ListAsync(SessionContext context, AttachmentOwnerKind kind, string ownerId, CancellationToken token);
    Task<BackendFile> DownloadAsync(SessionContext context, AttachmentList list, AttachmentInfo file, CancellationToken token);
    Task<AttachmentInfo> UploadAsync(SessionContext context, AttachmentKindAndId owner, AttachmentList list,
        string name, byte[] content, CancellationToken token);
    Task RemoveAsync(SessionContext context, AttachmentList list, AttachmentInfo file, CancellationToken token);
}

internal sealed class AttachmentsApi(NativeSession session, IPurchasingReads reads) : IAttachmentsApi
{
    private const string Path = "Services/Attachments/WarehouseAttachment/";
    internal const int MaxBytes = 10 * 1024 * 1024;

    internal static bool Allows(SessionContext? context, string action) => context != null &&
        context.HasPermission("Warehouse:View") && !context.IsDenied(Path + action) && (action switch
        {
            "Upload" => context.HasPermission("Warehouse:Update"),
            "Remove" => context.HasPermission("Warehouse:Delete"),
            _ => true
        });

    public Task<AttachmentOwners> OwnersAsync(SessionContext context, AttachmentOwnerKind kind, string? search, int skip,
        int take, CancellationToken token)
    {
        Demand(Allows(context, "Owners"));
        if (skip < 0 || take is < 1 or > 100 || skip > int.MaxValue - take ||
            search is { Length: > 200 } || search?.Any(char.IsControl) == true)
            throw new BackendException(BackendFailure.Validation);
        return session.ReadAsync(context, (client, account) => client.JsonAsync<AttachmentOwners>(Path + "Owners",
            account, new { OwnerKind = kind.ToString(), ContainsText = search, Skip = skip, Take = take },
            response => response.HasMore.HasValue && response.Owners is { } owners && owners.Length <= take &&
                owners.All(row => row != null && Identity(row.Id) > 0 && !string.IsNullOrWhiteSpace(row.Number)) &&
                owners.Select(row => row.Id).Distinct().Count() == owners.Length, token));
    }

    public Task<AttachmentList> ListAsync(SessionContext context, AttachmentOwnerKind kind, string ownerId, CancellationToken token)
    {
        Demand(Allows(context, "List"));
        if (Identity(ownerId) == 0) throw new BackendException(BackendFailure.Validation);
        return session.ReadAsync(context, (client, account) => client.JsonAsync<AttachmentList>(Path + "List",
            account, new { OwnerKind = kind.ToString(), OwnerId = ownerId }, list => !string.IsNullOrWhiteSpace(list.OwnerNumber) &&
                list.WarehouseIds != null && WarehouseDocuments.InScope(context, list.WarehouseIds) &&
                list.Files is { } files && files.All(ValidFile) && files.Select(row => row.Id).Distinct().Count() == files.Length, token),
            warehouseReadScopeMayHideRecord: true);
    }

    public Task<BackendFile> DownloadAsync(SessionContext context, AttachmentList list, AttachmentInfo file, CancellationToken token)
    {
        Demand(CanUse(context, list, file, "Download"));
        return reads.DownloadAttachmentAsync(context, file.Id, token);
    }

    public async Task<AttachmentInfo> UploadAsync(SessionContext context, AttachmentKindAndId owner, AttachmentList list,
        string name, byte[] content, CancellationToken token)
    {
        Demand(Allows(context, "Upload") && list.WarehouseIds != null && WarehouseDocuments.InScope(context, list.WarehouseIds));
        if (Identity(owner.Id) == 0 || content.Length is <= 0 or > MaxBytes || name.Length is < 1 or > 255 ||
            name.Any(char.IsControl) || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
            throw new BackendException(BackendFailure.Validation);
        var type = System.IO.Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xlsx" => NativeTransport.ExcelType,
            _ => throw new BackendException(BackendFailure.Validation)
        };
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(owner.Kind.ToString()), "OwnerKind");
        form.Add(new StringContent(owner.Id), "OwnerId");
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new MediaTypeHeaderValue(type);
        form.Add(part, "File", name);
        return await SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<AttachmentInfo>(Path + "Upload", account, form, result =>
                ValidFile(result) && result.Size == content.Length && result.MediaType == type &&
                !list.Files!.Any(item => item.Id == result.Id), token, onDispatch: sent),
            warehouseReadScopeMayHideRecord: true).ConfigureAwait(false);
    }

    public Task RemoveAsync(SessionContext context, AttachmentList list,
        AttachmentInfo file, CancellationToken token)
    {
        Demand(CanUse(context, list, file, "Remove"));
        return SupportWrites.SendAsync(session, context, (client, account, sent) =>
            client.JsonAsync<Dictionary<string, JsonElement>>(Path + "Remove", account, new { Id = file.Id.ToString("D") },
                response => response.Keys.All(key => key == "Error"), token, onDispatch: sent),
            warehouseReadScopeMayHideRecord: true);
    }

    private static bool CanUse(SessionContext context, AttachmentList list, AttachmentInfo file, string action) =>
        Allows(context, action) && list.WarehouseIds != null && WarehouseDocuments.InScope(context, list.WarehouseIds) &&
        list.Files?.Contains(file) == true;

    private static bool ValidFile(AttachmentInfo? file) =>
        file != null && file.Id != Guid.Empty && !string.IsNullOrWhiteSpace(file.Name) && file.Size is > 0 and <= MaxBytes &&
        !string.IsNullOrWhiteSpace(file.UploadedUtc) &&
        file.MediaType is "image/jpeg" or "image/png" or "application/pdf" or NativeTransport.ExcelType or
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private static void Demand(bool allowed)
    {
        if (!allowed) throw new BackendException(BackendFailure.Denied);
    }
}

internal sealed class AttachmentKindAndId(AttachmentOwnerKind kind, string id)
{
    internal AttachmentOwnerKind Kind { get; } = kind;
    internal string Id { get; } = id;
}

internal sealed class AttachmentOwners
{
    public AttachmentOwner[]? Owners { get; set; }
    public bool? HasMore { get; set; }
}

internal sealed class AttachmentOwner
{
    public string Id { get; set; } = "";
    public string Number { get; set; } = "";
}

internal sealed class AttachmentList
{
    public string? OwnerNumber { get; set; }
    public int[]? WarehouseIds { get; set; }
    public AttachmentInfo[]? Files { get; set; }
}

internal sealed class AttachmentInfo
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string MediaType { get; set; } = "";
    public int Size { get; set; }
    public string UploadedUtc { get; set; } = "";
}
