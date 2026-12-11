using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "Unit")]
public sealed class WarehouseDocumentTests
{
    [Fact]
    public async Task ReceiveKeepsExactRevisionAndReceiptDateForInspectionAndReplay()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        NativeSessionTests.Login(fixture, HttpFixture.Json(PurchasingDocumentTests.Context.Replace(
            """{"Id":2,"Name":"Kho Hà Nội"}""", """{"Id":2,"Name":"Kho Hà Nội"},{"Id":3,"Name":"Kho Đà Nẵng"}"""),
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        var context = await session.SignInAsync("fixture", "test-only", TestContext.Current.CancellationToken);
        var api = new WarehouseDocuments(session);
        var id = "9007199254740993";
        var operation = Guid.NewGuid();
        var command = new WarehouseCommand(WarehouseKind.WarehouseTransfer, WarehouseAction.Receive,
            new WarehouseOperation(id, "9", operation, null, "2026-12-11"), [2, 3]);
        var sent = fixture.Reply(HttpFixture.Json($$"""
            {"Id":"{{id}}","Revision":"10","State":4,"OperationId":"{{operation}}"}
            """));
        await Assert.ThrowsAsync<PurchaseOutcomeUnknownException>(() => api.SendAsync(context, command, CancellationToken.None));
        var check = fixture.Reply(HttpFixture.Json("""{"Outcome":"Unknown"}"""));
        Assert.Equal("Unknown", await api.InspectAsync(context, command, CancellationToken.None));
        var replay = fixture.Reply(HttpFixture.Json($$"""
            {"Id":"{{id}}","Revision":"10","State":4,"OperationId":"{{operation}}","Replayed":true}
            """));
        Assert.True((await api.SendAsync(context, command, CancellationToken.None)).Replayed);
        var original = await sent;
        Assert.EndsWith("/Transfers/WarehouseTransfer/Receive", original.Line);
        var inspected = await check;
        Assert.EndsWith("/Transfers/WarehouseTransfer/InspectReceive", inspected.Line);
        Assert.Equal(original.Body, inspected.Body);
        Assert.Equal(original.Body, (await replay).Body);
        using var json = JsonDocument.Parse(original.Body);
        Assert.Equal(id, json.RootElement.GetProperty("Id").GetString());
        Assert.Equal("9", json.RootElement.GetProperty("Revision").GetString());
        Assert.Equal("2026-12-11", json.RootElement.GetProperty("ReceiptDate").GetString());
    }

    [Fact]
    public async Task TransferWithAnOutOfScopeDestinationCannotDispatch()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var command = new WarehouseCommand(WarehouseKind.WarehouseTransfer, WarehouseAction.Dispatch,
            new WarehouseOperation("1", "2", Guid.NewGuid(), null, null), [2, 99]);
        var error = await Assert.ThrowsAsync<BackendException>(() =>
            new WarehouseDocuments(session).SendAsync(context, command, CancellationToken.None));
        Assert.Equal(BackendFailure.Denied, error.Failure);
    }

    [Fact]
    public async Task InvalidatingReturnSourceDiscardsTheInFlightCapacityRead()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var editor = new WarehouseEditor(WarehouseKind.CommercialReturn, null, context.Binding,
            session, new WarehouseDocuments(session), CancellationToken.None);
        var source = new WarehouseSource { Id = "9007199254740993", Number = "PR-01", WarehouseId = 2 };
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        const string lines = """
            {"TotalCount":1,"Entities":[{"Id":"9007199254740997","ProductName":"Cáp","UnitMeasureId":5,
            "UnitName":"Thùng","BaseUnitMeasureId":6,"BaseUnitName":"Mét","Factor":"3.000000000","RemainingBaseQuantity":"2.000000"}]}
            """;
        var requested = fixture.Reply(HttpFixture.Json(lines), release.Task);
        var selecting = editor.SelectSourceAsync(source);
        await requested;
        editor.InvalidateSource();
        release.SetResult(true);
        await selecting;
        Assert.False(editor.SourceReady);
        Assert.Null(editor.Source);

        _ = fixture.Reply(HttpFixture.Json(lines));
        await editor.SelectSourceAsync(source);
        var item = Assert.Single(editor.EligibleSourceLines(new WarehouseDraftLine()));
        editor.Lines.Add(new WarehouseDraftLine { SourceId = item.Id, UnitId = 5, Quantity = "1,000000" });
        Assert.False(await editor.TrySaveAsync());
        Assert.Equal("WarehouseInvalidLine", editor.Status);
        Assert.Equal("1,000000", Assert.Single(editor.Lines).Quantity);
    }

    [Fact]
    public async Task ReturnConfirmWithMaskedScopeDenialRetiresContextWithoutAnUncertainCommand()
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var api = new WarehouseDocuments(session);
        var editor = new WarehouseEditor(WarehouseKind.CommercialReturn, "22", context.Binding, session,
            api, CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json("""
            {"Id":"22","Revision":"1","Number":"RT-01","Kind":"SalesReturn","SourceId":"14","SourceNumber":"SD-01",
            "WarehouseId":2,"DocumentDate":"2026-12-11","State":1,
            "Lines":[{"SourceLineId":"1","ProductName":"Cáp","UnitMeasureId":5,"UnitName":"Mét","Quantity":"1.000000"}]}
            """));
        _ = fixture.Reply(HttpFixture.Json("""{"Entities":[],"TotalCount":0}"""));
        await editor.RefreshAsync(discard: false);
        Assert.True(editor.CanTransition(WarehouseAction.Confirm));
        _ = fixture.Reply(HttpFixture.Json("""{"Error":{"Code":"DocumentUnavailable"}}""", 400));
        await editor.TransitionAsync(WarehouseAction.Confirm, null, null);
        Assert.Null(session.Context);
        Assert.Equal(BackendFailure.AuthorizationStale, session.Suspension);
        Assert.False(editor.CanSee);
        Assert.False(editor.BlocksClose);
    }
}
