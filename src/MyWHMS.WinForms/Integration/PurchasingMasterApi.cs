using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MyWHMS.WinForms.Integration;

internal sealed class MasterChange
{
    internal MasterChange(int? id, IDictionary<string, object?> fields)
    {
        Id = id;
        Fields = new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>(fields, StringComparer.Ordinal));
    }

    internal int? Id { get; }
    internal IReadOnlyDictionary<string, object?> Fields { get; }
}

internal sealed class MasterOutcomeUnknownException : Exception { }

internal interface IPurchasingMasterApi
{
    Task<LookupPage> ListAsync(SessionContext context, MasterDefinition definition, string? search, int skip, int take,
        CancellationToken token);
    Task<LookupPage> LookupAsync(SessionContext context, MasterDefinition definition, string? search, int skip, int take,
        CancellationToken token);
    Task<MasterRow> RetrieveAsync(SessionContext context, MasterDefinition definition, int id, CancellationToken token);
    Task<int> SaveAsync(SessionContext context, MasterDefinition definition, MasterChange change, CancellationToken token);
    Task<bool> DeleteAsync(SessionContext context, MasterDefinition definition, int id, CancellationToken token);
    Task<BackendFile> ExportAsync(SessionContext context, MasterDefinition definition, string? search, CancellationToken token);
}

internal sealed class PurchasingMasterApi(NativeSession session, IPurchasingReads reads) : IPurchasingMasterApi
{
    public async Task<LookupPage> ListAsync(SessionContext context, MasterDefinition definition, string? search,
        int skip, int take, CancellationToken token)
    {
        Demand(definition.CanList(context));
        if (skip < 0 || take is < 1 or > 100 || skip > int.MaxValue - take)
            throw new ArgumentOutOfRangeException(nameof(take));
        var conversion = definition == MasterDefinitions.Conversion;
        var grants = definition == MasterDefinitions.WarehouseGrant;
        var request = new
        {
            ContainsText = conversion || grants ? null : search,
            Criteria = conversion ? ConversionCriteria(search) : grants && !string.IsNullOrWhiteSpace(search)
                ? new object[] { new[] { "Username" }, "like", "%" + search + "%" } : null,
            Skip = skip,
            Take = take,
            ColumnSelection = 4,
            IncludeColumns = definition.ListColumns,
            ExcludeTotalCount = false,
            Sort = new[] { definition.ListColumns[0], definition.IdentityColumn }
        };
        var result = await session.ReadAsync(context, (client, account) =>
            client.JsonAsync<ListResponse>(definition.Path + "List", account, request,
                page => page.TotalCount is >= 0 && page.Entities != null && page.Entities.Length <= take &&
                    page.TotalCount >= page.Entities.Length &&
                    page.Entities.All(row => ValidRow(row, definition, context)) &&
                    page.Entities.Select(row => row.Id).Distinct().Count() == page.Entities.Length, token))
            .ConfigureAwait(false);
        return new LookupPage(Array.AsReadOnly(result.Entities!.Select(row =>
            new LookupItem(row.Id, definition.Title(row)!, definition.Subtitle(row), row.BaseUnitMeasureId)).ToArray()),
            result.TotalCount!.Value);
    }

    public Task<LookupPage> LookupAsync(SessionContext context, MasterDefinition definition, string? search, int skip,
        int take, CancellationToken token)
    {
        Demand(definition.CanList(context));
        return definition.Key switch
        {
            "Vendor" => reads.FindAsync(context, LookupKind.Vendor, search, skip, take, token),
            "Product" => reads.FindAsync(context, LookupKind.Product, search, skip, take, token),
            "UnitMeasure" => reads.FindAsync(context, LookupKind.UnitMeasure, search, skip, take, token),
            _ => ListAsync(context, definition, search, skip, take, token)
        };
    }

    public async Task<MasterRow> RetrieveAsync(SessionContext context, MasterDefinition definition, int id,
        CancellationToken token)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        Demand(definition.CanRetrieve(context, id));
        var request = new
        {
            EntityId = id,
            IncludeColumns = definition.Fields.Where(field => !field.Secret).SelectMany(field => field.LabelColumn is { } label
                ? new[] { field.Name, label } : new[] { field.Name }).Concat(definition.ListColumns).Distinct().ToArray()
        };
        var result = await session.ReadAsync(context, (client, account) =>
            client.JsonAsync<RetrieveResponse>(definition.Path + "Retrieve", account, request,
                data => ValidRow(data.Entity, definition, context) && data.Entity!.Id == id &&
                    definition.Fields.All(field => field.ValidRead(data.Entity)), token),
            warehouseReadScopeMayHideRecord: definition.IsWarehouse).ConfigureAwait(false);
        return result.Entity!;
    }

    public async Task<int> SaveAsync(SessionContext context, MasterDefinition definition, MasterChange change,
        CancellationToken token)
    {
        if (change.Id <= 0) throw new ArgumentOutOfRangeException(nameof(change));
        Demand(definition.CanSave(context, change.Id));
        var creating = change.Id == null;
        var entity = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in definition.Fields.Where(field => field.CanWrite(creating)))
        {
            if (!change.Fields.TryGetValue(field.Name, out var supplied) && !creating) continue;
            if (!field.TryValue(supplied, out var wire)) throw new BackendException(BackendFailure.Validation);
            entity.Add(field.Name, wire);
        }
        if (entity.Count == 0 || change.Fields.Keys.Any(name => !entity.ContainsKey(name)))
            throw new BackendException(BackendFailure.Validation);
        if (definition == MasterDefinitions.User)
        {
            entity.TryGetValue("Password", out var password);
            entity.TryGetValue("PasswordConfirm", out var confirmation);
            if (creating && password == null || !Equals(password, confirmation))
                throw new BackendException(BackendFailure.Validation);
        }
        var path = definition.Path + (creating ? "Create" : "Update");
        object request = creating ? new { Entity = entity } : new { EntityId = change.Id, Entity = entity };
        bool sent = false;
        try
        {
            var response = await session.WriteAsync(context, (client, account) =>
                client.JsonAsync<SaveResponse>(path, account, request,
                    saved => saved.EntityId is > 0 && (creating || saved.EntityId == change.Id), token,
                    onDispatch: () => sent = true),
                warehouseReadScopeMayHideRecord: definition.IsWarehouse && !creating).ConfigureAwait(false);
            return response.EntityId!.Value;
        }
        catch (BackendException error) when (sent && !DefiniteRejection(error))
        {
            throw new MasterOutcomeUnknownException();
        }
        catch (OperationCanceledException) when (sent)
        {
            throw new MasterOutcomeUnknownException();
        }
    }

    public async Task<bool> DeleteAsync(SessionContext context, MasterDefinition definition, int id, CancellationToken token)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        Demand(definition.CanDelete(context, id));
        bool sent = false;
        try
        {
            var response = await session.WriteAsync(context, (client, account) => client.JsonAsync<DeleteResponse>(
                definition.Path + "Delete", account, new { EntityId = id },
                result => result.WasAlreadyDeleted.HasValue, token, onDispatch: () => sent = true),
                warehouseReadScopeMayHideRecord: definition.IsWarehouse).ConfigureAwait(false);
            return response.WasAlreadyDeleted!.Value;
        }
        catch (BackendException error) when (sent && !DefiniteRejection(error))
        {
            throw new MasterOutcomeUnknownException();
        }
        catch (OperationCanceledException) when (sent)
        {
            throw new MasterOutcomeUnknownException();
        }
    }

    public async Task<BackendFile> ExportAsync(SessionContext context, MasterDefinition definition, string? search,
        CancellationToken token)
    {
        Demand(definition.CanExport(context));
        var conversion = definition == MasterDefinitions.Conversion;
        var columns = new[] { nameof(MasterRow.Id) }.Concat(definition.Fields.Select(field =>
            field.Name == nameof(MasterRow.UnitPriceText) ? "UnitPriceDisplay" : field.LabelColumn ?? field.Name)).ToArray();
        var request = new
        {
            ContainsText = conversion ? null : search,
            Criteria = conversion ? ConversionCriteria(search) : null,
            Skip = 0,
            Take = 0,
            ColumnSelection = 4,
            IncludeColumns = columns,
            ExportColumns = columns,
            ExcludeTotalCount = true,
            Sort = new[] { definition.ListColumns[0], "Id" }
        };
        var file = await session.ReadAsync(context, (client, account) =>
            client.FileAsync(definition.Path + "ListExcel", account, request, true, token)).ConfigureAwait(false);
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new BackendException(BackendFailure.Protocol);
        return file;
    }

    // The conversion row has no QuickSearch metadata.
    private static object[]? ConversionCriteria(string? search) => string.IsNullOrWhiteSpace(search) ? null :
        [new object[] { new[] { "ProductNumber" }, "like", "%" + search + "%" }, "or",
         new object[] { new[] { "UnitMeasureName" }, "like", "%" + search + "%" }];

    private static bool ValidRow(MasterRow? row, MasterDefinition definition, SessionContext context)
    {
        if (row == null) return false;
        row.Id = definition.ReadId(row);
        return row.Id > 0 && !string.IsNullOrWhiteSpace(definition.Title(row)) && definition.InScope(context, row.Id);
    }

    private static bool DefiniteRejection(BackendException error) => error.Code == "EntityNotFound" || error.Failure is
        BackendFailure.Validation or BackendFailure.Conflict or BackendFailure.Denied or
        BackendFailure.Expired or BackendFailure.Inactive or BackendFailure.AccountChanged or BackendFailure.Antiforgery;

    private static void Demand(bool allowed)
    {
        if (!allowed) throw new BackendException(BackendFailure.Denied);
    }

    private sealed class ListResponse
    {
        public MasterRow[]? Entities { get; set; }
        public int? TotalCount { get; set; }
    }

    private sealed class RetrieveResponse
    {
        public MasterRow? Entity { get; set; }
    }

    private sealed class SaveResponse
    {
        public int? EntityId { get; set; }
    }

    private sealed class DeleteResponse
    {
        public bool? WasAlreadyDeleted { get; set; }
    }
}
