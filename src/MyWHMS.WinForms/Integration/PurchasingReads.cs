using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace MyWHMS.WinForms.Integration;

internal enum LookupKind { Warehouse, Vendor, Product, UnitMeasure, PhysicalProduct }
internal enum InventoryInquiry { Stock, Movements, Transactions, Purchasing, Sales, Dashboard }

internal interface IPurchasingReads
{
    Task<LookupPage> FindAsync(SessionContext context, LookupKind kind, string? search, int skip, int take, CancellationToken token);
    Task<BackendFile> DownloadAttachmentAsync(SessionContext context, Guid id, CancellationToken token);
    Task<BackendFile> ExportPurchaseOrderAsync(SessionContext context, string id, string revision, CancellationToken token);
    Task<BackendFile> ExportStockAsync(SessionContext context, int? warehouseId, string? search, CancellationToken token);
    Task<WarehouseReport> ReadMovementsAsync(SessionContext context, int? warehouseId, DateTime? fromDate,
        DateTime? toDate, int skip, int take, CancellationToken token);
    Task<WarehouseReport> ReadInventoryAsync(SessionContext context, InventoryInquiry report, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, int skip, int take, CancellationToken token);
    Task<BackendFile> ExportReportAsync(SessionContext context, InventoryInquiry report, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, CancellationToken token);
    Task<WarehouseDashboard> ReadDashboardAsync(SessionContext context, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, CancellationToken token);
}

internal sealed class PurchasingReads(NativeSession session) : IPurchasingReads
{
    private const string ReportPath = "Services/Reports/WarehouseReport/";

    public async Task<LookupPage> FindAsync(SessionContext context, LookupKind kind, string? search, int skip, int take,
        CancellationToken token)
    {
        ValidatePage(skip, take);
        // Each Row has the same ReadPermission and ServiceLookupPermission.
        var (route, include) = kind switch
        {
            LookupKind.Warehouse => ("Warehouse", Array.Empty<string>()),
            LookupKind.Vendor => ("Vendor", new[] { "Number" }),
            LookupKind.Product or LookupKind.PhysicalProduct => ("Product", new[] { "Number", "BaseUnitMeasureId" }),
            LookupKind.UnitMeasure => ("UnitMeasure", Array.Empty<string>()),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string path = "Services/MasterData/" + route + "/List";
        var request = new Dictionary<string, object?>
        {
            ["ContainsText"] = search,
            ["Skip"] = skip,
            ["Take"] = take,
            ["ColumnSelection"] = 5,
            ["IncludeColumns"] = include,
            ["ExcludeTotalCount"] = false,
            ["Sort"] = new[] { "Name", "Id" }
        };
        if (kind == LookupKind.PhysicalProduct) request["EqualityFilter"] = new { Physical = true };
        var result = await session.ReadAsync(context, (client, account) =>
            client.JsonAsync<LookupResponse>(path, account, request,
                page => page.TotalCount is >= 0 && page.Entities != null && page.Entities.Length <= take &&
                    page.Entities.All(e => e != null && e.Id > 0 && !string.IsNullOrWhiteSpace(e.Name) &&
                        (kind is not (LookupKind.Product or LookupKind.PhysicalProduct) || e.BaseUnitMeasureId is > 0)), token))
            .ConfigureAwait(false);
        return new LookupPage(Array.AsReadOnly(result.Entities!), result.TotalCount!.Value);
    }

    public Task<BackendFile> DownloadAttachmentAsync(SessionContext context, Guid id, CancellationToken token)
    {
        if (id == Guid.Empty) throw new ArgumentException("Attachment identity is required.", nameof(id));
        return session.ReadAsync(context, async (client, account) =>
        {
            try
            {
                return await client.FileAsync("Services/Attachments/WarehouseAttachment/Download?id=" + id.ToString("D"),
                    account, null, false, token).ConfigureAwait(false);
            }
            catch (BackendException error) when (error.Failure == BackendFailure.Unavailable &&
                error.Status == System.Net.HttpStatusCode.NotFound && error.Code == null)
            {
                // Download masks both an unavailable file and owner scope denial as a bare 404.
                throw new BackendException(BackendFailure.Unavailable, error.Status, "AttachmentUnavailable");
            }
        }, warehouseReadScopeMayHideRecord: true);
    }

    public Task<BackendFile> ExportPurchaseOrderAsync(SessionContext context, string id, string revision, CancellationToken token)
    {
        if (!PositiveInt64(id) || !PositiveInt64(revision))
            throw new ArgumentException("The document identity and revision must be positive integer strings.");
        return session.ReadAsync(context, (client, account) => client.FileAsync(
            "Services/Reports/WarehouseDocumentExport/PurchaseOrder/DetailExcel", account, new { Id = id, Revision = revision },
            true, token));
    }

    public Task<BackendFile> ExportStockAsync(SessionContext context, int? warehouseId, string? search, CancellationToken token)
    {
        ValidateWarehouse(warehouseId);
        return session.ReadAsync(context, (client, account) => client.FileAsync(ReportPath + "Export", account,
            new { Report = "Stock", WarehouseId = warehouseId, ContainsText = search }, true, token));
    }

    public Task<WarehouseReport> ReadMovementsAsync(SessionContext context, int? warehouseId, DateTime? fromDate,
        DateTime? toDate, int skip, int take, CancellationToken token) =>
        ReadInventoryAsync(context, InventoryInquiry.Movements, warehouseId, null, fromDate, toDate, skip, take, token);

    internal static bool CanReadInventory(SessionContext? context) => context != null &&
        context.HasPermission("Warehouse:View") && !context.IsDenied(ReportPath + "List");

    internal static bool CanReadDashboard(SessionContext? context) => context != null &&
        context.HasPermission("Warehouse:View") && !context.IsDenied(ReportPath + "Dashboard");

    internal static bool CanExportReport(SessionContext? context) => CanReadInventory(context) &&
        context!.HasPermission("Warehouse:Export") && !context.IsDenied(ReportPath + "Export");

    public Task<BackendFile> ExportReportAsync(SessionContext context, InventoryInquiry report, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, CancellationToken token)
    {
        if (report == InventoryInquiry.Dashboard) throw new BackendException(BackendFailure.Validation);
        var request = ReportRequest(context, CanExportReport(context), report, warehouseId, search, fromDate, toDate, 0, 0);
        return session.ReadAsync(context, (client, account) =>
            client.FileAsync(ReportPath + "Export", account, request, true, token));
    }

    public Task<WarehouseDashboard> ReadDashboardAsync(SessionContext context, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, CancellationToken token)
    {
        var request = ReportRequest(context, CanReadDashboard(context), InventoryInquiry.Dashboard, warehouseId,
            search, fromDate, toDate, 0, 0);
        return session.ReadAsync(context, (client, account) =>
            client.JsonAsync<WarehouseDashboard>(ReportPath + "Dashboard", account, request,
                dashboard => dashboard.ValidFor(context, warehouseId), token));
    }

    public Task<WarehouseReport> ReadInventoryAsync(SessionContext context, InventoryInquiry report, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, int skip, int take, CancellationToken token)
    {
        ValidatePage(skip, take);
        if (report == InventoryInquiry.Dashboard)
            throw new BackendException(BackendFailure.Validation);
        var request = ReportRequest(context, CanReadInventory(context), report, warehouseId, search, fromDate, toDate, skip, take);
        return session.ReadAsync(context, (client, account) => client.JsonAsync<WarehouseReport>(ReportPath + "List", account,
            request, result => result.Columns is { Length: > 0 } && result.HasMore.HasValue &&
                result.Columns.All(column => column != null && !string.IsNullOrWhiteSpace(column.Key) &&
                    !string.IsNullOrWhiteSpace(column.Title)) &&
                !string.IsNullOrWhiteSpace(result.Currency) && result.DisplayDecimals.HasValue &&
                result.Rows != null && result.Rows.Length <= take &&
                result.Rows.All(row => row?.Values?.Length == result.Columns.Length), token));
    }

    private static InventoryRequest ReportRequest(SessionContext context, bool allowed, InventoryInquiry report, int? warehouseId,
        string? search, DateTime? fromDate, DateTime? toDate, int skip, int take)
    {
        if (!allowed || warehouseId is int warehouse && !PurchasingDocuments.InScope(context, warehouse))
            throw new BackendException(BackendFailure.Denied);
        if (!Enum.IsDefined(typeof(InventoryInquiry), report) || fromDate?.Date > toDate?.Date ||
            report == InventoryInquiry.Stock && (fromDate.HasValue || toDate.HasValue) ||
            search is { Length: > 200 } || search?.Any(char.IsControl) == true)
            throw new BackendException(BackendFailure.Validation);
        return new InventoryRequest(report, warehouseId, search, fromDate, toDate, skip, take);
    }

    private sealed class InventoryRequest(InventoryInquiry report, int? warehouse, string? search,
        DateTime? from, DateTime? to, int skip, int take)
    {
        public string Report { get; } = report.ToString();
        public int? WarehouseId { get; } = warehouse;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ContainsText { get; } = search;
        public string? FromDate { get; } = from?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public string? ToDate { get; } = to?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public int Skip { get; } = skip;
        public int Take { get; } = take;
    }

    private static bool PositiveInt64(string text) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long value) && value > 0;

    private static void ValidateWarehouse(int? warehouseId)
    {
        if (warehouseId <= 0) throw new ArgumentOutOfRangeException(nameof(warehouseId));
    }

    private static void ValidatePage(int skip, int take)
    {
        if (skip < 0 || take is < 1 or > 100 || skip > int.MaxValue - take)
            throw new ArgumentOutOfRangeException(nameof(take), "Specify a valid offset and a page size between 1 and 100.");
    }

    private sealed class LookupResponse
    {
        public LookupItem[]? Entities { get; set; }
        public int? TotalCount { get; set; }
    }
}

internal sealed class LookupItem(int id, string name, string? number, int? baseUnitMeasureId)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public string? Number { get; } = number;
    public int? BaseUnitMeasureId { get; } = baseUnitMeasureId;
}

internal sealed class LookupPage(IReadOnlyList<LookupItem> items, int totalCount)
{
    internal IReadOnlyList<LookupItem> Items { get; } = items;
    internal int TotalCount { get; } = totalCount;
}

internal sealed class WarehouseReport
{
    public WarehouseReportColumn[]? Columns { get; set; }
    public WarehouseReportRow[]? Rows { get; set; }
    public string? Currency { get; set; }
    public int? DisplayDecimals { get; set; }
    public bool? HasMore { get; set; }
}

internal sealed class WarehouseReportColumn
{
    public string? Key { get; set; }
    public string? Title { get; set; }
    public string? Format { get; set; }
}

internal sealed class WarehouseReportRow
{
    public string?[]? Values { get; set; }
}
