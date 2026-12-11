using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "Unit")]
public sealed class PurchasingDocumentTests
{
    internal const string OrderRow = """
        {"Id":"9007199254740993","Revision":"3","Number":"PO-01","State":1,"WarehouseId":2,
        "WarehouseName":"Kho Hà Nội","VendorId":17,"VendorName":"Nhà cung cấp","OrderDate":"2026-12-11T00:00:00"}
        """;
    internal const string OrderLines = """
        [{"LineId":"9007199254740995","ProductId":9,"ProductName":"Cáp","UnitMeasureId":5,"UnitName":"Mét",
        "Quantity":"2.000000","UnitPrice":"12.345678","UnfulfilledQuantity":"2.000000"}]
        """;
    internal static string Detail(string row = OrderRow, string lines = OrderLines) =>
        $$"""{"Entity":{{row}},"Lines":{{lines}},"HasOpenReceipts":false}""";
    internal const string Context = """
        {"UserId":"7","AccountInactive":false,"UserData":{"UserId":7,"Username":"fixture",
        "Permissions":{"Warehouse:View":true,"Warehouse:Create":true,"Warehouse:Update":true,
        "Warehouse:Post":true,"Warehouse:Reverse":true,"Warehouse:Confirm":true,"Warehouse:Cancel":true,
        "Warehouse:Close":true,"MasterData:Read":true,"Settings:Read":true}},
        "DeniedServiceActions":[],"Warehouses":[{"Id":2,"Name":"Kho Hà Nội"}]}
        """;

    internal static async Task<SessionContext> SignInAsync(HttpFixture fixture, NativeSession session)
    {
        NativeSessionTests.Login(fixture, HttpFixture.Json(Context,
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        return await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task PurchaseOrderCreateOmitsIdentityAndUsesExactWireDecimals()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var response = fixture.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"1","State":1}"""));
        var api = new PurchasingDocuments(session);
        var draft = new OrderSave(null, null, 2, 7, "2026-12-11", null,
            [new OrderLineInput("9007199254740995", 17, 5, "9999999999999.123456", "0.000001")]);
        var ack = await api.SendAsync(context, new PurchasingCommand(PurchaseKind.Order, PurchaseAction.Create, 2, draft),
            CancellationToken.None);
        Assert.Equal("9007199254740993", ack.Id);
        var request = await response;
        Assert.Equal("POST /client/Services/Purchasing/PurchaseOrder/Create", request.Line);
        Assert.Equal("7", request.Headers["X-MyWHMS-Account"]);
        Assert.Equal("user/token", request.Headers["X-CSRF-TOKEN"]);
        using var json = JsonDocument.Parse(request.Body);
        Assert.False(json.RootElement.TryGetProperty("Id", out _));
        Assert.False(json.RootElement.TryGetProperty("Revision", out _));
        Assert.Equal("2026-12-11", json.RootElement.GetProperty("OrderDate").GetString());
        var line = json.RootElement.GetProperty("Lines")[0];
        Assert.Equal("9007199254740995", line.GetProperty("LineId").GetString());
        Assert.Equal("9999999999999.123456", line.GetProperty("Quantity").GetString());
        Assert.Equal("0.000001", line.GetProperty("UnitPrice").GetString());
    }

    [Fact]
    public void VietnamesePrecisionRejectsOutOfContractInputWithoutRounding()
    {
        var culture = CultureInfo.GetCultureInfo("vi-VN");
        Assert.Equal("9999999999999.123456", PurchasingFormat.InputDecimal("9999999999999,123456", culture, false));
        Assert.Null(PurchasingFormat.InputDecimal("0,0000001", culture, true));
        Assert.Null(PurchasingFormat.InputDecimal("1.000,45", culture, false));
        Assert.Null(PurchasingFormat.InputDecimal("0", culture, false));
    }

    [Fact]
    public async Task ReceiptInspectionAndReplayUseTheOriginalRevisionGuidAndReason()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var tuple = new StockRequest("9007199254740993", "23", System.Guid.NewGuid(), "Sai phiếu");
        var command = new PurchasingCommand(PurchaseKind.Receipt, PurchaseAction.Reverse, 2, tuple, ["9007199254740995"]);
        var lost = fixture.Reply(HttpFixture.Json("{}"));
        await Assert.ThrowsAsync<PurchaseOutcomeUnknownException>(() => api.SendAsync(context, command, CancellationToken.None));
        var inspection = fixture.Reply(HttpFixture.Json("""{"Outcome":"Unknown"}"""));
        Assert.Equal("Unknown", await api.InspectAsync(context, command, CancellationToken.None));
        var retry = fixture.Reply(HttpFixture.Json($$"""
            {"Id":"9007199254740993","Revision":"24","State":5,"OperationId":"{{tuple.OperationId:D}}","Replayed":false,
            "Amounts":[{"LineId":"9007199254740995","Amount":"-1.000001"}]}
            """));
        var acknowledgement = await api.SendAsync(context, command, CancellationToken.None);
        Assert.Equal("-1.000001", Assert.Single(acknowledgement.Amounts!).Amount);
        var requests = await Task.WhenAll(lost, inspection, retry);
        Assert.Contains("/PurchaseReceipt/InspectReverse", requests[1].Line);
        Assert.All(requests, request => Assert.Equal(requests[0].Body, request.Body));
    }

    [Fact]
    public async Task UnknownUpdateRetainsEditedValuesUntilOperatorAcceptsANewerRevision()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var editor = new PurchaseEditor(PurchaseKind.Order, "9007199254740993", context.Binding, session, api, CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(Detail()));
        await editor.RefreshAsync(false);
        editor.Lines[0].Quantity = "3,000001";
        var write = fixture.Reply(HttpFixture.Json("{}"));
        await editor.Save.ExecuteAsync(null);
        using var json = JsonDocument.Parse((await write).Body);
        Assert.Equal("3", json.RootElement.GetProperty("Revision").GetString());
        Assert.Equal("3.000001", json.RootElement.GetProperty("Lines")[0].GetProperty("Quantity").GetString());
        Assert.True(editor.BlocksClose);
        Assert.False(editor.CanSave);
        _ = fixture.Reply(HttpFixture.Json(Detail()));
        await editor.RefreshAsync(false);
        Assert.False(editor.CanAcceptComparison);
        Assert.Equal("3,000001", editor.Lines[0].Quantity);
        Assert.True(editor.BlocksClose);
        _ = fixture.Reply(HttpFixture.Json(Detail(OrderRow.Replace("\"Revision\":\"3\"", "\"Revision\":\"4\""))));
        await editor.RefreshAsync(false);
        Assert.True(editor.CanAcceptComparison);
        Assert.True(editor.BlocksClose);
        editor.AcceptComparison(editor.Comparison!);
        Assert.Equal("2,000000", editor.Lines[0].Quantity);
        Assert.False(editor.IsDirty);
        Assert.False(editor.BlocksClose);
    }

    [Fact]
    public async Task PostedReceiptRetiresTheParentFulfillmentEvenWhenItsRevisionIsUnchanged()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var order = new PurchaseEditor(PurchaseKind.Order, "9007199254740993", context.Binding, session, api, CancellationToken.None);
        var receipt = new PurchaseEditor(PurchaseKind.Receipt, "9007199254741001", context.Binding, session, api, CancellationToken.None);
        var confirmed = OrderRow.Replace("\"State\":1", "\"State\":2");
        _ = fixture.Reply(HttpFixture.Json(Detail(confirmed)));
        await order.RefreshAsync(false);
        _ = fixture.Reply(HttpFixture.Json(ConfirmedReceipt));
        await receipt.RefreshAsync(false);
        Assert.True(order.CanTransition(PurchaseAction.Cancel));
        receipt.OrderChanged += id => order.InvalidateDependency(id);
        var write = fixture.Reply(HttpFixture.Json("{}"));
        await receipt.TransitionAsync(PurchaseAction.Post);
        Assert.EndsWith("/PurchaseReceipt/Post", (await write).Line);
        Assert.True(receipt.BlocksClose);
        Assert.False(order.CanTransition(PurchaseAction.Cancel));
        Assert.False(order.CanTransition(PurchaseAction.Close));
        var received = OrderLines.Replace("\"UnfulfilledQuantity\":\"2.000000\"",
            "\"UnfulfilledQuantity\":\"0.000000\",\"ReceivedQuantity\":\"2.000000\"");
        _ = fixture.Reply(HttpFixture.Json(Detail(confirmed, received)));
        await order.RefreshAsync(false);
        Assert.Equal("3", order.Snapshot!.Entity!.Revision);
        Assert.False(order.CanTransition(PurchaseAction.Cancel));
        Assert.True(order.CanTransition(PurchaseAction.Close));
        Assert.True(receipt.BlocksClose);
    }

    [Fact]
    public async Task RelatedOrderChangeRetiresAnInFlightSourceReadAndKeepsDirtyReceiptLines()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, null, context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        var order = JsonSerializer.Deserialize<PurchaseDocument>(OrderRow)!;
        var confirmed = OrderRow.Replace("\"State\":1", "\"State\":2");
        _ = fixture.Reply(HttpFixture.Json(Detail(confirmed)));
        await editor.SelectSourceAsync(order);
        var edited = editor.AddLine()!;
        Assert.True(editor.SelectLineSource(edited, "9007199254740995"));
        edited.Quantity = "1,250000";
        Assert.True(editor.CanSave);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var read = fixture.Reply(HttpFixture.Json(Detail(confirmed)), release.Task);
        var refreshing = editor.RefreshAsync(false, sourceOnly: true);
        await read;
        Assert.False(editor.InvalidateDependency("9007199254740994"));
        Assert.True(editor.InvalidateDependency(order.Id));
        release.SetResult(true);
        await refreshing;
        Assert.False(editor.SourceReady);
        Assert.False(editor.CanSave);
        Assert.Equal("1,250000", Assert.Single(editor.Lines).Quantity);
        Assert.Equal("9007199254740995", edited.SourceId);
        _ = fixture.Reply(HttpFixture.Json(Detail(confirmed.Replace("\"State\":2", "\"State\":3"))));
        await editor.RefreshAsync(false, sourceOnly: true);
        Assert.False(editor.CanSave);
        Assert.Equal("1,250000", Assert.Single(editor.Lines).Quantity);
    }

    [Fact]
    public async Task ReloadClearsTheDependencyNoticeForAConfirmedReceipt()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, "9007199254741001", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(ConfirmedReceipt));
        await editor.RefreshAsync(false);
        Assert.True(editor.CanTransition(PurchaseAction.Post));

        Assert.True(editor.InvalidateDependency("9007199254740993"));
        Assert.True(editor.DependencyStale);
        Assert.False(editor.CanTransition(PurchaseAction.Post));

        var reloaded = fixture.Reply(HttpFixture.Json(ConfirmedReceipt));
        await editor.RefreshAsync(false);
        Assert.EndsWith("/PurchaseReceipt/Retrieve", (await reloaded).Line);
        Assert.False(editor.DependencyStale);
        Assert.True(editor.CanTransition(PurchaseAction.Post));
    }

    [Fact]
    public async Task UnrelatedOrderChangeDoesNotRetireTheFirstReceiptRead()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, "9007199254741001", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None, sourceOrderHint: "9007199254740993");
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = fixture.Reply(HttpFixture.Json(ConfirmedReceipt), release.Task);
        var initialRead = editor.RefreshAsync(false);
        await response;
        Assert.False(editor.InvalidateDependency("9007199254740994"));
        release.SetResult(true);
        await initialRead;
        Assert.Equal("9007199254740993", editor.SourceId);
        Assert.True(editor.CanTransition(PurchaseAction.Post));
    }

    [Fact]
    public async Task ReceiptComparisonShowsChangedSourceIdWithTheSameProductAndUnitLabels()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, "9007199254741001", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        var draft = ConfirmedReceipt.Replace("\"State\":2", "\"State\":1");
        _ = fixture.Reply(HttpFixture.Json(draft));
        _ = fixture.Reply(HttpFixture.Json(Detail(OrderRow.Replace("\"State\":1", "\"State\":2"))));
        await editor.RefreshAsync(false);
        editor.Lines[0].Quantity = "3,000000";
        _ = fixture.Reply(HttpFixture.Json("{}"));
        await editor.Save.ExecuteAsync(null);
        var remote = draft.Replace("\"Revision\":\"4\"", "\"Revision\":\"5\"")
            .Replace("\"PurchaseOrderLineId\":\"9007199254740995\"", "\"PurchaseOrderLineId\":\"9007199254740997\"");
        _ = fixture.Reply(HttpFixture.Json(remote));
        await editor.RefreshAsync(false);
        var comparison = Assert.IsType<PurchaseComparison>(editor.Comparison);
        var source = Assert.Single(comparison.Rows, row => row.Field == "PurchaseSourceLine" && row.LineId == "9007199254741002");
        Assert.Equal("9007199254740995", source.Submitted);
        Assert.Equal("9007199254740997", source.Current);
        editor.AcceptComparison(comparison);
        Assert.Equal("9007199254740997", Assert.Single(editor.Lines).SourceId);
        Assert.False(editor.BlocksClose);
    }

    [Fact]
    public async Task PurchaseOrderComparisonShowsTaxOnlyDifferenceAndExpiresAfterFailedRead()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Order, "9007199254740993", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(Detail()));
        await editor.RefreshAsync(false);
        editor.TaxId = 19;
        _ = fixture.Reply(HttpFixture.Json("{}"));
        await editor.Save.ExecuteAsync(null);
        var remote = OrderRow.Replace("\"Revision\":\"3\"", "\"Revision\":\"4\",\"TaxId\":23");
        _ = fixture.Reply(HttpFixture.Json(Detail(remote)));
        await editor.RefreshAsync(false);
        var comparison = Assert.IsType<PurchaseComparison>(editor.Comparison);
        var tax = Assert.Single(comparison.Rows, row => row.Field == "MasterPageTax");
        Assert.Equal("19", tax.Submitted);
        Assert.Equal("23", tax.Current);
        _ = fixture.Reply(HttpFixture.Json("{}"));
        await editor.RefreshAsync(false);
        Assert.Null(editor.Comparison);
        editor.AcceptComparison(comparison);
        Assert.Equal(19, editor.TaxId);
        Assert.True(editor.BlocksClose);
        Assert.False(editor.CanSave);
    }

    [Fact]
    public async Task SourceChoicesUseExactParentLineIdentityAndPreventDuplicates()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, null, context.Binding, session, api, CancellationToken.None);
        var order = JsonSerializer.Deserialize<PurchaseDocument>(OrderRow)!;
        _ = fixture.Reply(HttpFixture.Json(Detail(OrderRow.Replace("\"State\":1", "\"State\":2"))));
        await editor.SelectSourceAsync(order);
        var first = editor.AddLine()!;
        var second = editor.AddLine()!;
        var choice = Assert.Single(editor.EligibleLines(first));
        Assert.True(editor.SelectLineSource(first, choice.LineId));
        Assert.Empty(editor.EligibleLines(second));
        Assert.False(editor.SelectLineSource(second, choice.LineId));
        editor.RemoveLine(second);
        first.Quantity = "0,000001";
        var partial = fixture.Reply(HttpFixture.Json("{}"));
        await editor.Save.ExecuteAsync(null);
        using var request = JsonDocument.Parse((await partial).Body);
        var sent = Assert.Single(request.RootElement.GetProperty("Lines").EnumerateArray());
        Assert.Equal("9007199254740993", request.RootElement.GetProperty("PurchaseOrderId").GetString());
        Assert.Equal("9007199254740995", sent.GetProperty("PurchaseOrderLineId").GetString());
        Assert.Equal(first.Id, sent.GetProperty("LineId").GetString());
        Assert.Equal("0.000001", sent.GetProperty("Quantity").GetString());
        Assert.True(editor.BlocksClose);
        Assert.False(editor.CanRefresh);
    }

    [Fact]
    public async Task MissingScopedDocumentSuspendsAuthorizationAndHidesTheOldDraft()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Order, "9007199254740993", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(Detail()));
        await editor.RefreshAsync(false);
        editor.Lines[0].Quantity = "7,000001";
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"DocumentUnavailable"}}""", 400));
        await editor.RefreshAsync(discardEdits: true);
        Assert.Equal(BackendFailure.AuthorizationStale, session.Suspension);
        Assert.False(editor.CanRead);
        Assert.False(editor.CanSave);
        Assert.Equal("7,000001", editor.Lines[0].Quantity);
    }

    [Fact]
    public async Task StockRetryRequiresInspectionAndAKnownRejectionOfRetryKeepsOriginalUnknown()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        const string receiptId = "9007199254741001";
        var editor = new PurchaseEditor(PurchaseKind.Receipt, receiptId, context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(ConfirmedReceipt));
        await editor.RefreshAsync(false);
        var initial = fixture.Reply(HttpFixture.Json("{}"));
        await editor.TransitionAsync(PurchaseAction.Post);
        Assert.True(editor.BlocksClose);
        Assert.True(editor.CanInspect);
        Assert.False(editor.CanRetry);

        var inspect = fixture.Reply(HttpFixture.Json("""{"Outcome":"Unknown"}"""));
        await editor.Inspect.ExecuteAsync(null);
        Assert.True(editor.CanRetry);
        var retry = fixture.Reply(HttpFixture.Json("""
            {"Error":{"Code":"PurchaseQuantityExceeded","Arguments":"MyWHMS.StockOperationRejected.v1"}}
            """, 400));
        await editor.Retry.ExecuteAsync(null);
        Assert.True(editor.BlocksClose);
        Assert.False(editor.CanRetry);
        var recheck = fixture.Reply(HttpFixture.Json("""{"Outcome":"Unknown"}"""));
        await editor.Inspect.ExecuteAsync(null);
        Assert.True(editor.BlocksClose);
        Assert.True(editor.CanRetry);
        var requests = await Task.WhenAll(initial, inspect, retry, recheck);
        Assert.All(requests, request => Assert.Equal(requests[0].Body, request.Body));

        _ = fixture.Reply(HttpFixture.Json("""{"Outcome":"Conflicted"}"""));
        _ = fixture.Reply(HttpFixture.Json(ConfirmedReceipt.Replace("\"OrderOpen\":true", "\"OrderOpen\":false")));
        await editor.Inspect.ExecuteAsync(null);
        Assert.False(editor.BlocksClose);
        Assert.False(editor.CanTransition(PurchaseAction.Post));
    }

    [Fact]
    public async Task StockScopeRejectionOnFirstAttemptDoesNotLeaveAnUninspectableOperation()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, "9007199254741001", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(ConfirmedReceipt));
        await editor.RefreshAsync(false);
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"WarehouseScopeDenied"}}""", 400));
        await editor.TransitionAsync(PurchaseAction.Post);
        Assert.False(editor.BlocksClose);
        Assert.Equal(BackendFailure.AuthorizationStale, session.Suspension);
        Assert.False(editor.CanTransition(PurchaseAction.Post));
    }

    [Fact]
    public async Task RevokedInspectionPermissionReportsTheBlockAndKeepsTheOriginalOperation()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await SignInAsync(fixture, session);
        var editor = new PurchaseEditor(PurchaseKind.Receipt, "9007199254741001", context.Binding, session,
            new PurchasingDocuments(session), CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(ConfirmedReceipt));
        await editor.RefreshAsync(false);
        _ = fixture.Reply(HttpFixture.Json("{}"));
        await editor.TransitionAsync(PurchaseAction.Post);
        Assert.True(editor.CanInspect);

        _ = fixture.Reply(HttpFixture.Json(Context.Replace("\"Warehouse:Post\":true", "\"Warehouse:Post\":false"),
            headers: "Set-Cookie: CSRF-TOKEN=new%2Ftoken; Path=/client\r\n"));
        await session.RefreshAsync(full: true, CancellationToken.None);
        editor.AuthorizationChanged();
        Assert.True(editor.CanRead);
        Assert.False(editor.CanInspect);
        Assert.True(editor.OutcomeCheckBlocked);
        Assert.True(editor.BlocksClose);
    }

    private const string ConfirmedReceipt = """
        {"Entity":{"Id":"9007199254741001","Revision":"4","Number":"GR-1","State":2,"WarehouseId":2,
        "WarehouseName":"Kho Hà Nội","PurchaseOrderId":"9007199254740993","PurchaseOrderNumber":"PO-01",
        "DocumentDate":"2026-12-11T00:00:00"},
        "Lines":[{"LineId":"9007199254741002","PurchaseOrderLineId":"9007199254740995","ProductName":"Cáp",
        "UnitMeasureId":5,"UnitName":"Mét","Quantity":"2.000000"}],"OrderOpen":true}
        """;
}
