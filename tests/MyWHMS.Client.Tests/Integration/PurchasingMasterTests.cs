using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "Unit")]
public sealed class PurchasingMasterTests
{
    [Fact(Timeout = 30000)]
    public async Task ConversionUpdateUsesExactTextAndServerIdentity()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, Grants());
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var reply = fixture.Reply(HttpFixture.Json("""{"EntityId":41}"""));
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var id = await api.SaveAsync(context, MasterDefinitions.Conversion,
            new MasterChange(41, new Dictionary<string, object?> { ["FactorText"] = "9999999999.999999999" }),
            TestContext.Current.CancellationToken);
        Assert.Equal(41, id);
        var request = await reply;
        Assert.Equal("POST /client/Services/MasterData/ProductUnitConversion/Update", request.Line);
        Assert.Equal("7", request.Headers["X-MyWHMS-Account"]);
        Assert.Equal("user/token", request.Headers["X-CSRF-TOKEN"]);
        using var json = JsonDocument.Parse(request.Body);
        Assert.Equal(41, json.RootElement.GetProperty("EntityId").GetInt32());
        Assert.Equal("""{"FactorText":"9999999999.999999999"}""", json.RootElement.GetProperty("Entity").GetRawText());
        Assert.False(json.RootElement.TryGetProperty("Revision", out _));
    }

    [Fact(Timeout = 30000)]
    public async Task WarehouseOutsideSnapshotAndNumberSequenceWritesAreDenied()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, Grants());
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var error = await Assert.ThrowsAsync<BackendException>(() => api.RetrieveAsync(context,
            MasterDefinitions.Warehouse, 44, CancellationToken.None));
        Assert.Equal(BackendFailure.Denied, error.Failure);
        var numberChange = new MasterChange(1, new Dictionary<string, object?> { ["Prefix"] = "PO" });
        error = await Assert.ThrowsAsync<BackendException>(() => api.SaveAsync(context,
            MasterDefinitions.NumberSequence, numberChange, CancellationToken.None));
        Assert.Equal(BackendFailure.Denied, error.Failure);
        var list = fixture.Reply(HttpFixture.Json("""{"Entities":[{"Id":2,"Name":"Kho"}],"TotalCount":1}"""));
        Assert.Equal(2, Assert.Single((await api.ListAsync(context, MasterDefinitions.Warehouse,
            null, 0, 25, CancellationToken.None)).Items).Id);
        Assert.Equal("POST /client/Services/MasterData/Warehouse/List", (await list).Line);
    }

    [Fact(Timeout = 30000)]
    public async Task MalformedSaveKeepsTheDraftAndBlocksReplacement()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, Grants());
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync("fixture", "test-only", token);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var editor = new PurchasingMasterEditor(MasterDefinitions.UnitMeasure, context.Binding, session, api, token);
        Assert.True(editor.BeginNew());
        editor.Edit("Name", "Cuộn");
        var reply = fixture.Reply(HttpFixture.Json("{}"));
        Assert.False(await editor.TrySaveAsync());
        Assert.EndsWith("/UnitMeasure/Create", (await reply).Line);
        Assert.Equal(Operation.OutcomeUnknown, editor.Submission);
        Assert.Equal("Cuộn", editor.Value("Name"));
        Assert.False(editor.CanSave);
        Assert.False(editor.BeginNew());
    }

    [Fact(Timeout = 30000)]
    public async Task KnownCreateWithFailedRetrieveCanRefreshWithoutRecreating()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, Grants());
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync("fixture", "test-only", token);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var editor = new PurchasingMasterEditor(MasterDefinitions.UnitMeasure, context.Binding, session, api, token);
        Assert.True(editor.BeginNew());
        editor.Edit("Name", "Hộp");
        _ = fixture.Reply(HttpFixture.Json("""{"EntityId":41}"""));
        _ = fixture.Reply(HttpFixture.Json("{}"));
        Assert.True(await editor.TrySaveAsync());
        Assert.Equal(41, editor.Id);
        Assert.False(editor.IsDirty);
        Assert.False(editor.CanSave);
        Assert.True(editor.NeedsRefresh);
        var read = fixture.Reply(HttpFixture.Json("""{"Entity":{"Id":41,"Name":"Hộp lưu"}}"""));
        Assert.True(await editor.SelectAsync(41));
        Assert.Equal("Hộp lưu", editor.Value("Name"));
        Assert.EndsWith("/UnitMeasure/Retrieve", (await read).Line);
        Assert.False(editor.NeedsRefresh);
    }

    [Fact(Timeout = 30000)]
    public async Task WarehouseNotFoundAfterEditingHidesTheDraftUntilExplicitScopeRefresh()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, Grants());
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync("fixture", "test-only", token);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var editor = new PurchasingMasterEditor(MasterDefinitions.Warehouse, context.Binding, session, api, token);
        _ = fixture.Reply(HttpFixture.Json("""{"Entity":{"Id":2,"Name":"Kho"}}"""));
        Assert.True(await editor.SelectAsync(2));
        editor.Edit("Name", "Bản chỉnh sửa");
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"EntityNotFound"}}""", 400));
        Assert.False(await editor.TrySaveAsync());
        Assert.Null(session.Context);
        Assert.False(editor.CanShowEditor);
        Assert.False(editor.CanSave);
        Assert.True(editor.IsDirty);
        Assert.False(editor.BlocksClose);
        Assert.Equal("Bản chỉnh sửa", editor.Value("Name"));

        var granted = Grants();
        _ = fixture.Reply(HttpFixture.Json(granted.Body.Replace("""[{"Id":2,"Name":"Kho"}]""", "[]"),
            headers: granted.Headers));
        await session.RefreshAsync(true, token);
        Assert.True(editor.CanBrowse);
        Assert.False(editor.CanShowEditor);
        Assert.Equal("Bản chỉnh sửa", editor.Value("Name"));
    }

    [Fact(Timeout = 30000)]
    public async Task IncompleteProductCannotReplaceTheEditorSnapshot()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, Grants());
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync("fixture", "test-only", token);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var editor = new PurchasingMasterEditor(MasterDefinitions.Product, context.Binding, session, api, token);
        _ = fixture.Reply(HttpFixture.Json("""{"Entity":{"Id":41,"Name":"Thiếu dữ liệu"}}"""));
        Assert.False(await editor.SelectAsync(41));
        Assert.False(editor.CanShowEditor);
        Assert.Null(editor.Id);
    }

    [Fact(Timeout = 30000)]
    public async Task UnknownWarehouseSaveExplainsWhyOutcomeCheckIsUnavailableAfterScopeRevocation()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var granted = Grants();
        NativeSessionTests.Login(fixture, granted);
        var token = TestContext.Current.CancellationToken;
        var context = await session.SignInAsync("fixture", "test-only", token);
        var editor = new PurchasingMasterEditor(MasterDefinitions.Warehouse, context.Binding, session,
            new PurchasingMasterApi(session, new PurchasingReads(session)), token);
        _ = fixture.Reply(HttpFixture.Json("""{"Entity":{"Id":2,"Name":"Kho"}}"""));
        Assert.True(await editor.SelectAsync(2));
        editor.Edit("Name", "Kho đã chỉnh");
        _ = fixture.Reply(HttpFixture.Json("{}"));
        Assert.False(await editor.TrySaveAsync());
        Assert.True(editor.CanCheckOutcome);

        _ = fixture.Reply(HttpFixture.Json(granted.Body.Replace("""[{"Id":2,"Name":"Kho"}]""", "[]"),
            headers: granted.Headers));
        await session.RefreshAsync(true, token);
        Assert.False(editor.CanCheckOutcome);
        Assert.True(editor.BlocksClose);
        Assert.Contains(MyWHMS.WinForms.Views.ShellText.T("SessionDenied"), editor.Message);
        Assert.DoesNotContain("Kho đã chỉnh", editor.Message);
    }

    internal static HttpFixture.Response Grants() => HttpFixture.Json("""
        {"UserId":"7","AccountInactive":false,"UserData":{"UserId":7,"Username":"fixture",
        "Permissions":{"MasterData:Read":true,"MasterData:Manage":true,"Settings:Read":true,
        "Settings:Manage":true,"Warehouse:View":true,"Warehouse:Update":true}},
        "DeniedServiceActions":[],"Warehouses":[{"Id":2,"Name":"Kho"}]}
        """, headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n");
}
