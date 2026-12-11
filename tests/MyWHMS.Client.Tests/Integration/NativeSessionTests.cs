using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "Unit")]
public sealed class NativeSessionTests
{
    private const string Context = """
        {"UserId":"7","AccountInactive":false,"IssuedUtc":"2026-12-11T03:00:00Z",
        "ExpiresUtc":"2026-12-11T03:30:00Z","UserData":{"UserId":7,"Username":"fixture","DisplayName":"Đặng An",
        "IsAdmin":false,"Permissions":{"Warehouse:View":true,"MasterData:Read":true}},
        "DeniedServiceActions":["Services/Reports/WarehouseReport/Export"],"Warehouses":[{"Id":2,"Name":"Kho Hà Nội"}]}
        """;

    [Fact]
    public async Task NativeCookiesAndAccountBindTheExactPagedLookupRequest()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        Login(fixture);
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        Assert.Equal("Đặng An", context.DisplayName);
        Assert.True(context.HasPermission("masterdata:read"));
        Assert.True(context.IsDenied("services/reports/warehousereport/export"));
        Assert.Equal(2, Assert.Single(context.Warehouses).Id);

        var lookup = fixture.Reply(HttpFixture.Json("""{"Entities":[{"Id":41,"Number":"00041","Name":"Ống đồng","BaseUnitMeasureId":9}],"TotalCount":72}"""));
        var page = await new PurchasingReads(session).FindAsync(context, LookupKind.Product, "Ống", 20, 10,
            TestContext.Current.CancellationToken);
        Assert.Equal("00041", Assert.Single(page.Items).Number);
        Assert.Equal(9, page.Items.Single().BaseUnitMeasureId);
        Assert.Equal(72, page.TotalCount);
        var request = await lookup;
        Assert.Equal("POST /client/Services/MasterData/Product/List", request.Line);
        Assert.Equal("7", request.Headers["X-MyWHMS-Account"]);
        Assert.Equal("user/token", request.Headers["X-CSRF-TOKEN"]);
        Assert.Contains(".AspNetAuth=fixture-ticket", request.Headers["Cookie"]);
        using var json = System.Text.Json.JsonDocument.Parse(request.Body);
        Assert.Equal("Ống", json.RootElement.GetProperty("ContainsText").GetString());
        Assert.Equal(5, json.RootElement.GetProperty("ColumnSelection").GetInt32());
        Assert.Equal(20, json.RootElement.GetProperty("Skip").GetInt32());
        Assert.Equal(10, json.RootElement.GetProperty("Take").GetInt32());
        Assert.Equal(new[] { "Name", "Id" }, json.RootElement.GetProperty("Sort").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact(Timeout = 30000)]
    public async Task SharedRefreshUpdatesScopeAndRejectsTheOldSnapshot()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        Login(fixture);
        var old = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = fixture.Reply(FullContext(Context.Replace("\"Warehouse:View\":true", "\"Warehouse:View\":false")
            .Replace("[{\"Id\":2,\"Name\":\"Kho Hà Nội\"}]", "[]")), release.Task);
        var first = session.RefreshAsync(true, TestContext.Current.CancellationToken);
        var second = session.RefreshAsync(true, TestContext.Current.CancellationToken);
        Assert.Contains("refreshWarehouseScope=true", (await request).Line);
        release.SetResult(true);
        var refreshed = await first;
        Assert.Same(refreshed, await second);
        Assert.Empty(refreshed.Warehouses);
        Assert.False(refreshed.HasPermission("Warehouse:View"));
        await ExpectError(BackendFailure.ObsoleteContext,
            () => new PurchasingReads(session).FindAsync(old, LookupKind.Warehouse, null, 0, 10, CancellationToken.None));

        var passive = fixture.Reply(HttpFixture.Json("""{"UserId":"7","AccountInactive":false}"""));
        Assert.Same(refreshed, await session.RefreshAsync(false, TestContext.Current.CancellationToken));
        Assert.Equal("GET /client/Account/SessionStatus", (await passive).Line);
    }

    [Fact(Timeout = 30000)]
    public async Task FullRefreshFollowsPassiveAndCancellationOnlyReleasesOneWaiter()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        using var cancel = new CancellationTokenSource();
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var original = await session.SignInAsync("fixture", "test-only", token);
        var releasePassive = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var passiveRequest = fixture.Reply(HttpFixture.Json("""{"UserId":"7","AccountInactive":false}"""), releasePassive.Task);
        var passive = session.RefreshAsync(false, token);
        Assert.Equal("GET /client/Account/SessionStatus", (await passiveRequest).Line);
        var fullRequest = fixture.Reply(FullContext());
        var abandoned = session.RefreshAsync(true, cancel.Token);
        var full = session.RefreshAsync(true, token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        Assert.False(fullRequest.IsCompleted);
        releasePassive.SetResult(true);
        Assert.Same(original, await passive);
        var active = await full;
        Assert.NotSame(original, active);
        Assert.Same(original.Binding, active.Binding);
        Assert.Contains("refreshAuthorization=true", (await fullRequest).Line);
    }

    [Fact(Timeout = 30000)]
    public async Task RecoveryDoesNotJoinARefreshStartedBeforeAuthorizationWasRetired()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var original = await session.SignInAsync("fixture", "test-only", token);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldRequest = fixture.Reply(FullContext(), release.Task);
        var oldRefresh = session.RefreshAsync(true, token);
        await oldRequest;

        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"WarehouseScopeDenied"}}""", 400));
        await ExpectError(BackendFailure.Denied,
            () => new PurchasingReads(session).FindAsync(original, LookupKind.Warehouse, null, 0, 10, token));
        var recoveryRequest = fixture.Reply(FullContext(Context.Replace("[{\"Id\":2,\"Name\":\"Kho Hà Nội\"}]", "[]")));
        var recovery = session.RefreshAsync(true, token);
        Assert.False(recoveryRequest.IsCompleted);
        release.SetResult(true);

        await ExpectError(BackendFailure.ObsoleteContext, () => oldRefresh);
        Assert.Empty((await recovery).Warehouses);
        Assert.Contains("refreshWarehouseScope=true", (await recoveryRequest).Line);
    }

    [Fact(Timeout = 30000)]
    public async Task AntiforgeryRefreshRecoversOnceWithoutReplayingTheFailedCall()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var context = await session.SignInAsync("fixture", "test-only", token);
        var reads = new PurchasingReads(session);
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"AntiforgeryRejected"}}""", 400,
            "X-MyWHMS-Session-Error: AntiforgeryRejected\r\n"));
        await ExpectError(BackendFailure.Antiforgery,
            () => reads.FindAsync(context, LookupKind.Vendor, null, 0, 10, token));
        Assert.Null(session.Context);
        var renewal = fixture.Reply(HttpFixture.Json(Context, headers: "Set-Cookie: CSRF-TOKEN=recovery%2Ftoken; Path=/client\r\n"));
        var active = await session.RefreshAsync(true, token);
        Assert.StartsWith("GET /client/Account/SessionStatus?", (await renewal).Line);
        var explicitRead = fixture.Reply(HttpFixture.Json("""{"Entities":[],"TotalCount":0}"""));
        await reads.FindAsync(active, LookupKind.Vendor, null, 0, 10, token);
        Assert.Equal("recovery/token", (await explicitRead).Headers["X-CSRF-TOKEN"]);
    }

    [Fact(Timeout = 30000)]
    public async Task AReplyFromANowObsoleteContextCannotReplaceCurrentLookups()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var original = await session.SignInAsync("fixture", "test-only", token);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var slowRequest = fixture.Reply(HttpFixture.Json("""{"Entities":[{"Id":8,"Name":"Kho cũ"}],"TotalCount":1}"""), release.Task);
        var pending = new PurchasingReads(session).FindAsync(original, LookupKind.Warehouse, null, 0, 10, token);
        await slowRequest;
        _ = fixture.Reply(FullContext());
        var current = await session.RefreshAsync(true, token);
        release.SetResult(true);
        await ExpectError(BackendFailure.ObsoleteContext, () => pending);
        Assert.Same(current, session.Context);
    }

    [Fact]
    public async Task ReportKeepsDateAndDecimalTextInvariantUnderVietnameseCulture()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var original = await session.SignInAsync("fixture", "test-only", token);
        var response = fixture.Reply(HttpFixture.Json("""
            {"Columns":[{"Key":"Value","Title":"Giá trị","Format":"Money"}],"Rows":[{"Values":["9999999999999.123456"]}],
            "HasMore":false,"Currency":"VND","DisplayDecimals":6}
            """));
        using var culture = new CultureScope("vi-VN");
        var result = await new PurchasingReads(session).ReadMovementsAsync(original, 2,
            new DateTime(2026, 12, 10, 23, 59, 59, DateTimeKind.Local), new DateTime(2026, 12, 11), 0, 10, token);
        Assert.Equal("9999999999999.123456", Assert.Single(Assert.Single(result.Rows!).Values!));
        var request = await response;
        Assert.Equal("POST /client/Services/Reports/WarehouseReport/List", request.Line);
        Assert.Equal("""{"Report":"Movements","WarehouseId":2,"FromDate":"2026-12-10","ToDate":"2026-12-11","Skip":0,"Take":10}""", request.Body);
    }

    [Theory]
    [InlineData(401, "NotLoggedIn", "NotLoggedIn", nameof(BackendFailure.Expired))]
    [InlineData(401, "NotLoggedIn", "AccountInactive", nameof(BackendFailure.Inactive))]
    [InlineData(409, "AccountChanged", "AccountChanged", nameof(BackendFailure.AccountChanged))]
    [InlineData(400, "AntiforgeryRejected", "AntiforgeryRejected", nameof(BackendFailure.Antiforgery))]
    [InlineData(400, "AccessDenied", null, nameof(BackendFailure.Denied))]
    [InlineData(400, "WarehouseScopeDenied", null, nameof(BackendFailure.Denied))]
    [InlineData(400, "PurchaseOrderRevisionConflict", null, nameof(BackendFailure.Conflict))]
    [InlineData(400, "InvalidAttachment", null, nameof(BackendFailure.Validation))]
    [InlineData(503, "AttachmentValidationBusy", null, nameof(BackendFailure.Busy))]
    public async Task NativeErrorsPreserveTheirMeaning(int status, string code, string? header, string expected)
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        Login(fixture);
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var reads = new PurchasingReads(session);
        _ = fixture.Reply(HttpFixture.Json($$$"""{"Error":{"Code":"{{{code}}}","Message":"untrusted response"}}""",
            status, header is null ? "" : "X-MyWHMS-Session-Error: " + header + "\r\n"));
        var failure = (BackendFailure)Enum.Parse(typeof(BackendFailure), expected);
        var error = await ExpectError(failure, () => reads.FindAsync(context, LookupKind.Vendor, null, 0, 10, CancellationToken.None));
        Assert.Equal(code, error.Code);
        Assert.DoesNotContain("untrusted response", error.ToString());
        if (failure is BackendFailure.Expired or BackendFailure.Inactive or BackendFailure.AccountChanged or
            BackendFailure.Antiforgery or BackendFailure.Denied)
        {
            Assert.Null(session.Context);
            await ExpectError(BackendFailure.ObsoleteContext,
                () => reads.FindAsync(context, LookupKind.Vendor, null, 0, 10, CancellationToken.None));
        }
    }

    [Fact]
    public async Task FullStatusWithoutAuthenticatedTokenCannotEnableAPost()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture, HttpFixture.Json(Context));
        await ExpectError(BackendFailure.Antiforgery, () => session.SignInAsync("fixture", "test-only", token));
        Assert.Null(session.Context);

        Login(fixture);
        var active = await session.SignInAsync("fixture", "test-only", token);
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"AntiforgeryRejected"}}""", 400));
        await ExpectError(BackendFailure.Antiforgery,
            () => new PurchasingReads(session).FindAsync(active, LookupKind.Vendor, null, 0, 10, token));
        _ = fixture.Reply(HttpFixture.Json(Context));
        await ExpectError(BackendFailure.Antiforgery, () => session.RefreshAsync(true, token));
        Assert.Null(session.Context);
    }

    [Fact]
    public async Task AConfirmedPermissionDenialRetiresTheGrantUntilExplicitRefresh()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var original = await session.SignInAsync("fixture", "test-only", token);
        Assert.True(original.HasPermission("Warehouse:View"));
        Assert.NotEmpty(original.Warehouses);
        var reads = new PurchasingReads(session);
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"WarehouseScopeDenied"}}""", 400));
        await ExpectError(BackendFailure.Denied,
            () => reads.FindAsync(original, LookupKind.Warehouse, null, 0, 10, token));
        Assert.Equal(BackendFailure.AuthorizationStale, session.Suspension);
        Assert.Null(session.Context);
        Assert.True(session.CanRefresh);
        _ = fixture.Reply(FullContext(Context.Replace("\"Warehouse:View\":true", "\"Warehouse:View\":false")
            .Replace("[{\"Id\":2,\"Name\":\"Kho Hà Nội\"}]", "[]")));
        var refreshed = await session.RefreshAsync(true, token);
        Assert.False(refreshed.HasPermission("Warehouse:View"));
        Assert.Empty(refreshed.Warehouses);
    }

    [Fact]
    public async Task InvalidFullContextRetiresOldPermissionsUntilExplicitRecovery()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var token = TestContext.Current.CancellationToken;
        Login(fixture);
        var original = await session.SignInAsync("fixture", "test-only", token);
        Assert.True(original.HasPermission("Warehouse:View"));
        Assert.NotEmpty(original.Warehouses);

        var invalid = fixture.Reply(FullContext(Context.Replace("[{\"Id\":2,\"Name\":\"Kho Hà Nội\"}]", "null")));
        await ExpectError(BackendFailure.Protocol, () => session.RefreshAsync(true, token));
        Assert.Equal(original.Binding.Account, (await invalid).Headers["X-MyWHMS-Account"]);
        Assert.Null(session.Context);
        Assert.Equal(BackendFailure.AuthorizationStale, session.Suspension);
        Assert.True(session.HasAccount);
        Assert.True(session.CanRefresh);
        var reads = new PurchasingReads(session);
        await ExpectError(BackendFailure.ObsoleteContext,
            () => reads.FindAsync(original, LookupKind.Warehouse, null, 0, 10, token));

        var recovery = fixture.Reply(FullContext(Context.Replace("\"Warehouse:View\":true", "\"Warehouse:View\":false")
            .Replace("[{\"Id\":2,\"Name\":\"Kho Hà Nội\"}]", "[]")));
        var refreshed = await session.RefreshAsync(true, token);
        Assert.Equal(original.Binding.Account, (await recovery).Headers["X-MyWHMS-Account"]);
        Assert.Same(original.Binding, refreshed.Binding);
        Assert.Same(refreshed, session.Context);
        Assert.Null(session.Suspension);
        Assert.False(refreshed.HasPermission("Warehouse:View"));
        Assert.Empty(refreshed.Warehouses);
    }

    [Fact]
    public async Task RecoveryCannotSwapAccountsAndDisconnectRetiresOldLeases()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        Login(fixture);
        var old = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        _ = fixture.Reply(HttpFixture.LoginPage);
        var attempted = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"AccountChanged"}}""", 400));
        await ExpectError(BackendFailure.AccountChanged, () => session.SignInAsync("other", "test-only", CancellationToken.None));
        Assert.Equal("7", (await attempted).Headers["X-MyWHMS-Account"]);
        Assert.Same(old, session.Context);
        session.Disconnect();
        Login(fixture);
        var active = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        Assert.NotSame(old, active);
        await ExpectError(BackendFailure.ObsoleteContext,
            () => new PurchasingReads(session).FindAsync(old, LookupKind.Product, null, 0, 10, CancellationToken.None));
    }

    [Fact]
    public async Task RedirectHtmlAndMissingEnvelopesCannotBecomeSuccessfulData()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        Login(fixture);
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var reads = new PurchasingReads(session);
        foreach (var response in new[]
        {
            HttpFixture.Json("{}", 302, "Location: /client/Account/Login\r\n"),
            HttpFixture.LoginPage,
            HttpFixture.Json("{}")
        })
        {
            _ = fixture.Reply(response);
            await ExpectError(BackendFailure.Protocol,
                () => reads.FindAsync(context, LookupKind.UnitMeasure, null, 0, 10, CancellationToken.None));
            Assert.Same(context, session.Context);
        }
    }

    [Fact]
    public async Task FileAndReportRequestsUseTheirOwnAuthenticatedContracts()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        Login(fixture);
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var reads = new PurchasingReads(session);
        var id = Guid.Parse("78318747-c8ba-4d66-a044-525664098e86");
        var download = fixture.Reply(HttpFixture.File("application/pdf", "ticket.pdf", "%PDF-1.7"));
        var file = await reads.DownloadAttachmentAsync(context, id, TestContext.Current.CancellationToken);
        Assert.Equal("ticket.pdf", file.FileName);
        Assert.Equal("%PDF-1.7", System.Text.Encoding.ASCII.GetString(file.Content));
        var get = await download;
        Assert.Equal($"GET /client/Services/Attachments/WarehouseAttachment/Download?id={id:D}", get.Line);
        Assert.Equal("7", get.Headers["X-MyWHMS-Account"]);
        Assert.False(get.Headers.ContainsKey("X-CSRF-TOKEN"));

        foreach (var (mime, name) in new[]
        {
            ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "fixture.docx"),
            ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "fixture.xlsx")
        })
        {
            _ = fixture.Reply(HttpFixture.File(mime, name, "PK\u0003\u0004"));
            var office = await reads.DownloadAttachmentAsync(context, id, TestContext.Current.CancellationToken);
            Assert.Equal(mime, office.MediaType);
            Assert.Equal(name, office.FileName);
        }

        var export = fixture.Reply(HttpFixture.File("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "PurchaseOrder-Lines.xlsx", "PK\u0003\u0004"));
        using var culture = new CultureScope("vi-VN");
        await reads.ExportPurchaseOrderAsync(context, "9007199254740993", "9223372036854775807", CancellationToken.None);
        var post = await export;
        Assert.Equal("POST /client/Services/Reports/WarehouseDocumentExport/PurchaseOrder/DetailExcel", post.Line);
        Assert.Equal("user/token", post.Headers["X-CSRF-TOKEN"]);
        Assert.Equal("""{"Id":"9007199254740993","Revision":"9223372036854775807"}""", post.Body);
    }

    internal static void Login(HttpFixture fixture, HttpFixture.Response? full = null)
    {
        _ = fixture.Reply(HttpFixture.LoginPage);
        _ = fixture.Reply(HttpFixture.Json("{}", headers: "Set-Cookie: .AspNetAuth=fixture-ticket; Path=/client; HttpOnly\r\n"));
        _ = fixture.Reply(HttpFixture.Json("""{"UserId":"7","AccountInactive":false}"""));
        _ = fixture.Reply(full ?? FullContext());
    }

    private static HttpFixture.Response FullContext(string body = Context) =>
        HttpFixture.Json(body, headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n");

    private static async Task<BackendException> ExpectError(BackendFailure expected, Func<Task> action)
    {
        var error = await Assert.ThrowsAsync<BackendException>(action);
        Assert.Equal(expected, error.Failure);
        return error;
    }

    private sealed class CultureScope : IDisposable
    {
        private readonly CultureInfo original = CultureInfo.CurrentCulture;
        internal CultureScope(string name) => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        public void Dispose() => CultureInfo.CurrentCulture = original;
    }
}
