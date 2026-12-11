using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "Unit")]
public sealed class CustomerMasterActionTests
{
    private const string MasterRowDetail = """{"Entity":{"Id":42,"Name":"Nhóm thử"}}""";

    [Theory]
    [InlineData("Customer")]
    [InlineData("CustomerGroup")]
    [InlineData("CustomerCategory")]
    [InlineData("CustomerContact")]
    public async Task AuthorizedCustomerMasterActionsUseNativeRoutesAndServerWorkbook(string key)
    {
        using var http = new HttpFixture();
        using var session = new NativeSession(http.Address);
        var context = await SignInAsync(http, session);
        var api = new PurchasingMasterApi(session, new PurchasingReads(session));
        var definition = MasterDefinitions.Sales.Single(def => def.Key == key);
        var token = TestContext.Current.CancellationToken;
        var export = http.Reply(HttpFixture.File(NativeTransport.ExcelType, key + ".xlsx", "PK\u0003\u0004 workbook"));
        var file = await api.ExportAsync(context, definition, "Hà Nội", token);
        Assert.Equal(key + ".xlsx", file.FileName);
        Assert.Equal("PK\u0003\u0004 workbook", System.Text.Encoding.UTF8.GetString(file.Content));
        var request = await export;
        Assert.EndsWith($"/MasterData/{key}/ListExcel", request.Line);
        Assert.Equal("user/token", request.Headers["X-CSRF-TOKEN"]);
        using (var json = JsonDocument.Parse(request.Body))
        {
            var payload = json.RootElement;
            Assert.Equal("Hà Nội", payload.GetProperty("ContainsText").GetString());
            Assert.Equal(0, payload.GetProperty("Skip").GetInt32());
            Assert.Equal(0, payload.GetProperty("Take").GetInt32());
            Assert.Contains(payload.GetProperty("ExportColumns").EnumerateArray(), column => column.GetString() == "Name");
        }

        var delete = http.Reply(HttpFixture.Json("""{"WasAlreadyDeleted":false}"""));
        Assert.False(await api.DeleteAsync(context, definition, 42, token));
        request = await delete;
        Assert.EndsWith($"/MasterData/{key}/Delete", request.Line);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal(42, body.RootElement.GetProperty("EntityId").GetInt32());
    }

    [Fact]
    public async Task UnknownDeleteKeepsSelectionUntilExactAuthorizedReadFindsNoRecord()
    {
        using var http = new HttpFixture();
        using var session = new NativeSession(http.Address);
        var context = await SignInAsync(http, session);
        var token = TestContext.Current.CancellationToken;
        var editor = new PurchasingMasterEditor(MasterDefinitions.CustomerGroup, context.Binding, session,
            new PurchasingMasterApi(session, new PurchasingReads(session)), token);
        _ = http.Reply(HttpFixture.Json(MasterRowDetail));
        Assert.True(await editor.SelectAsync(42));
        _ = http.Reply(HttpFixture.Json("{}"));
        await editor.DeleteAsync(context, 42);
        Assert.True(editor.BlocksClose);
        Assert.False(editor.CanDelete);
        Assert.Equal(42, editor.Id);

        _ = http.Reply(HttpFixture.Json(MasterRowDetail));
        await editor.CheckOutcomeAsync();
        Assert.True(editor.BlocksClose);
        Assert.Equal(42, editor.Id);
        var absent = http.Reply(HttpFixture.Json("""{"Error":{"Code":"EntityNotFound"}}""", 400));
        await editor.CheckOutcomeAsync();
        var request = await absent;
        Assert.EndsWith("/CustomerGroup/Retrieve", request.Line);
        using var json = JsonDocument.Parse(request.Body);
        Assert.Equal(42, json.RootElement.GetProperty("EntityId").GetInt32());
        Assert.False(editor.BlocksClose);
        Assert.Null(editor.Id);
    }

    private static async Task<SessionContext> SignInAsync(HttpFixture http, NativeSession session)
    {
        var context = PurchasingDocumentTests.Context.Replace("\"MasterData:Read\":true",
            "\"MasterData:Read\":true,\"MasterData:Manage\":true");
        NativeSessionTests.Login(http, HttpFixture.Json(context,
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        return await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
    }
}
