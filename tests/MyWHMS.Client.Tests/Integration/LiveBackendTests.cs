using System;
using System.Security.Cryptography;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "LiveBackend")]
public sealed class LiveBackendTests
{
    [Fact]
    public async Task KnownTrialAccountCanReadScopedContextLookupsAndStockWorkbook()
    {
        var endpoint = new Uri(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_URL"));
        Assert.True(endpoint.IsLoopback, "Use a disposable local MyWHMS trial.");
        using var session = new NativeSession(endpoint);
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_USER"),
            RequiredFixtureSetting("MYWHMS_WF02_TRIAL_PASSWORD"), token);
        Assert.True(context.HasPermission("MasterData:Read"));
        Assert.True(context.HasPermission("Warehouse:View"));
        Assert.True(context.HasPermission("Warehouse:Export"));
        Assert.NotNull(context.ExpiresUtc);
        Assert.True(context.Warehouses.Count > 1);
        Assert.Same(context, await session.RefreshAsync(false, token));

        var reads = new PurchasingReads(session);
        foreach (LookupKind kind in Enum.GetValues(typeof(LookupKind)))
        {
            var page = await reads.FindAsync(context, kind, null, 0, 10, token);
            Assert.True(page.TotalCount >= page.Items.Count);
            Assert.NotEmpty(page.Items);
            if (kind == LookupKind.Warehouse)
                Assert.All(page.Items, warehouse => Assert.Contains(context.Warehouses, w => w.Id == warehouse.Id));
        }

        var movements = await reads.ReadMovementsAsync(context, null, new DateTime(2026, 1, 1), null, 0, 10, token);
        Assert.NotEmpty(movements.Columns!);
        var workbook = await reads.ExportStockAsync(context, null, null, token);
        Assert.Equal("Warehouse-Stock.xlsx", workbook.FileName);
        Assert.True(workbook.Content.Length > 4);
        var document = await reads.ExportPurchaseOrderAsync(context, RequiredFixtureSetting("MYWHMS_WF02_TRIAL_ORDER_ID"),
            RequiredFixtureSetting("MYWHMS_WF02_TRIAL_ORDER_REVISION"), token);
        Assert.Equal("PurchaseOrder-Lines.xlsx", document.FileName);
        Assert.True(document.Content.Length > 4);

        var attachmentId = Guid.Parse(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_ATTACHMENT_ID"));
        var attachment = await reads.DownloadAttachmentAsync(context, attachmentId, token);
        Assert.Equal("mẫu hàng.png", attachment.FileName);
        Assert.Equal("image/png", attachment.MediaType);
        using var sha = SHA256.Create();
        Assert.Equal(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_ATTACHMENT_DIGEST"),
            BitConverter.ToString(sha.ComputeHash(attachment.Content)).Replace("-", ""));

        var unavailable = await Assert.ThrowsAsync<BackendException>(() => reads.DownloadAttachmentAsync(context,
            Guid.Parse("07c4ee0c-388b-45f3-90d3-f32d1cae09d0"), token));
        Assert.Equal(BackendFailure.Unavailable, unavailable.Failure);
    }

    [Fact]
    public async Task RestrictedTrialAccountCannotReadAnotherWarehouseAttachmentOrExport()
    {
        var endpoint = new Uri(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_URL"));
        Assert.True(endpoint.IsLoopback, "Use a disposable local MyWHMS trial.");
        using var session = new NativeSession(endpoint);
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_SCOPED_USER"),
            RequiredFixtureSetting("MYWHMS_WF02_TRIAL_SCOPED_PASSWORD"), token);
        Assert.True(context.HasPermission("Warehouse:View"));
        Assert.False(context.HasPermission("Warehouse:Export"));
        Assert.Equal("Kho bán hàng", Assert.Single(context.Warehouses).Name);
        Assert.True(context.IsDenied("Services/Reports/WarehouseReport/Export"));

        var reads = new PurchasingReads(session);
        var warehouses = await reads.FindAsync(context, LookupKind.Warehouse, null, 0, 10, token);
        Assert.Equal(context.Warehouses[0].Id, Assert.Single(warehouses.Items).Id);
        var file = await Assert.ThrowsAsync<BackendException>(() => reads.DownloadAttachmentAsync(context,
            Guid.Parse(RequiredFixtureSetting("MYWHMS_WF02_TRIAL_ATTACHMENT_ID")), token));
        Assert.Equal(BackendFailure.Unavailable, file.Failure);

        var denied = await Assert.ThrowsAsync<BackendException>(() => reads.ExportStockAsync(context, context.Warehouses[0].Id,
            null, token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);
        Assert.Equal(BackendFailure.AuthorizationStale, session.Suspension);
        var refreshed = await session.RefreshAsync(true, token);
        Assert.Equal(context.Warehouses[0].Id, Assert.Single(refreshed.Warehouses).Id);
        Assert.False(refreshed.HasPermission("Warehouse:Export"));
    }

    private static string RequiredFixtureSetting(string name) =>
        Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException("Provide trial setting " + name + ".");
}
