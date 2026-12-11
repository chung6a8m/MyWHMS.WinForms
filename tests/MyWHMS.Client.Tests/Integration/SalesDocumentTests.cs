using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "Unit")]
public sealed class SalesDocumentTests
{
    private const string OrderId = "9007199254740993";
    private const string DeliveryId = "9007199254740994";
    private const string OrderLineId = "9007199254740995";
    internal const string Order = """
        {"Entity":{"Id":"9007199254740993","Revision":"4","Number":"SO-01","State":2,"WarehouseId":2,
        "WarehouseName":"Kho Hà Nội","CustomerId":17,"CustomerName":"Khách hàng","OrderDate":"2026-12-11","ConfirmedCurrency":"VND"},
        "Lines":[{"LineId":"9007199254740995","ProductId":9,"ProductName":"Cáp","UnitMeasureId":5,"UnitName":"Mét",
        "Quantity":"2.000000","UnitPrice":"12.345678","DeliveredQuantity":"1.000000","ReservedQuantity":"0.000000",
        "ReleasedQuantity":"1.000000","UnfulfilledQuantity":"1.000000"}],"HasOpenDeliveries":false}
        """;
    internal const string Delivery = """
        {"Entity":{"Id":"9007199254740994","Revision":"3","Number":"SD-01","State":2,"WarehouseId":2,
        "WarehouseName":"Kho Hà Nội","SalesOrderId":"9007199254740993","SalesOrderNumber":"SO-01","DocumentDate":"2026-12-11"},
        "Lines":[{"LineId":"1","SalesOrderLineId":"9007199254740995","ProductName":"Cáp","UnitMeasureId":5,
        "UnitName":"Mét","Quantity":"1.000000"}],"OrderOpen":true}
        """;
    internal static string ValuedDelivery => Delivery.Replace("\"State\":2", "\"State\":3")
        .Replace("\"Quantity\":\"1.000000\"", "\"Quantity\":\"1.000000\",\"StockValue\":\"-10.000001\",\"UnitCost\":\"10.000001\"");

    private static string UnconfirmedOrder(int state) => $$"""
        {"Entity":{"Id":"9007199254740993","Revision":"4","Number":"SO-01","State":{{state}},"WarehouseId":2,
        "CustomerId":17,"CustomerName":"Khách hàng","OrderDate":"2026-12-11"},
        "Lines":[{"LineId":"9007199254740995","ProductId":9,"ProductName":"Cáp","UnitMeasureId":5,"UnitName":"Mét",
        "Quantity":"2.000000","UnitPrice":"12.345678"}],"HasOpenDeliveries":false}
        """;

    [Fact]
    public async Task SalesOrderUsesCustomerAndExactWireValues()
    {
        var kind = PurchaseKind.SalesOrder;
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var editor = new PurchaseEditor(kind, null, context.Binding, session, new PurchasingDocuments(session),
            CancellationToken.None) { WarehouseId = 2, PartyId = 17, Date = "11/12/2026" };
        var line = Assert.IsType<PurchaseDraftLine>(editor.AddLine());
        line.ProductId = 9;
        line.UnitId = 5;
        line.Quantity = "2,000001";
        line.Price = "12,345678";
        var sent = fixture.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"1","State":1}"""));
        var read = fixture.Reply(HttpFixture.Json(UnconfirmedOrder(1).Replace("\"Revision\":\"4\"", "\"Revision\":\"1\"")));
        await editor.Save.ExecuteAsync(null);
        Assert.Equal(OrderId, editor.Id);
        Assert.Equal("Khách hàng", editor.PartyName);
        var request = await sent;
        Assert.EndsWith("/Sales/SalesOrder/Create", request.Line);
        Assert.EndsWith("/Sales/SalesOrder/Retrieve", (await read).Line);
        using var json = JsonDocument.Parse(request.Body);
        var payload = json.RootElement;
        Assert.Equal(17, payload.GetProperty("CustomerId").GetInt32());
        Assert.False(payload.TryGetProperty("VendorId", out _));
        Assert.Equal("2026-12-11", payload.GetProperty("OrderDate").GetString());
        Assert.Equal("2.000001", payload.GetProperty("Lines")[0].GetProperty("Quantity").GetString());
    }

    [Theory]
    [InlineData("ReservedQuantity", "null")]
    [InlineData("ReservedQuantity", "\"garbled\"")]
    [InlineData("ReservedQuantity", "\"-1.000000\"")]
    [InlineData("DeliveredQuantity", "\"1.0000001\"")]
    [InlineData("ReleasedQuantity", "null")]
    [InlineData("UnfulfilledQuantity", "\"10000000000000.000000\"")]
    public async Task InvalidAllocationPreservesLastValidOrderAndBlocksDeliverySource(string field, string invalid)
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var editor = new PurchaseEditor(PurchaseKind.SalesOrder, OrderId, context.Binding, session, api, CancellationToken.None);
        var delivery = new PurchaseEditor(PurchaseKind.Delivery, null, context.Binding, session, api, CancellationToken.None);
        var available = Order.Replace("\"ReservedQuantity\":\"0.000000\"", "\"ReservedQuantity\":\"1.000000\"")
            .Replace("\"ReleasedQuantity\":\"1.000000\"", "\"ReleasedQuantity\":\"0.000000\"");
        _ = fixture.Reply(HttpFixture.Json(available));
        await editor.RefreshAsync(discardEdits: false);
        var previous = editor.Snapshot!;
        _ = fixture.Reply(HttpFixture.Json(available));
        await delivery.SelectSourceAsync(previous.Entity!);
        Assert.True(delivery.HasSourceLines);
        var draft = Assert.IsType<PurchaseDraftLine>(delivery.AddLine());
        Assert.True(delivery.SelectLineSource(draft, OrderLineId));

        using var json = JsonDocument.Parse(available);
        var fact = json.RootElement.GetProperty("Lines")[0].GetProperty(field).GetRawText();
        string invalidDetail = available.Replace($"\"{field}\":{fact}", $"\"{field}\":{invalid}");
        _ = fixture.Reply(HttpFixture.Json(invalidDetail));
        await editor.RefreshAsync(discardEdits: false);
        Assert.Equal(BackendFailure.Protocol, editor.Error);
        Assert.Same(previous, editor.Snapshot);
        _ = fixture.Reply(HttpFixture.Json(invalidDetail));
        await delivery.RefreshAsync(discardEdits: false, sourceOnly: true);
        Assert.Equal(BackendFailure.Protocol, delivery.Error);
        Assert.False(delivery.SourceReady);
        Assert.Same(draft, Assert.Single(delivery.Lines));

        _ = fixture.Reply(HttpFixture.Json(Order));
        await delivery.RefreshAsync(discardEdits: false, sourceOnly: true);
        Assert.Null(delivery.Error);
        Assert.True(delivery.SourceReady);
        Assert.False(delivery.HasSourceLines);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task UnconfirmedOrderDoesNotRequireAllocationFacts(int state)
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        _ = fixture.Reply(HttpFixture.Json(UnconfirmedOrder(state)));
        var detail = await new PurchasingDocuments(session).RetrieveAsync(context, PurchaseKind.SalesOrder, OrderId, CancellationToken.None);
        Assert.Equal(state, detail.Entity!.State);
        Assert.Null(Assert.Single(detail.Lines!).ReservedQuantity);
    }

    [Theory]
    [InlineData(3, "StockValue", "null")]
    [InlineData(5, "UnitCost", "\"-10.000001\"")]
    [InlineData(5, "StockValue", "\"10.000001\"")]
    public async Task PostedAndReversedDeliveriesRequireOriginalIssueValuation(int state, string field, string invalid)
    {
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        string valued = ValuedDelivery.Replace("\"State\":3", $"\"State\":{state}");
        _ = fixture.Reply(HttpFixture.Json(valued));
        var detail = await api.RetrieveAsync(context, PurchaseKind.Delivery, DeliveryId, CancellationToken.None);
        Assert.Equal("-10.000001", Assert.Single(detail.Lines!).StockValue);
        using var json = JsonDocument.Parse(valued);
        var fact = json.RootElement.GetProperty("Lines")[0].GetProperty(field).GetRawText();
        _ = fixture.Reply(HttpFixture.Json(valued.Replace($"\"{field}\":{fact}", $"\"{field}\":{invalid}")));
        var error = await Assert.ThrowsAsync<BackendException>(() =>
            api.RetrieveAsync(context, PurchaseKind.Delivery, DeliveryId, CancellationToken.None));
        Assert.Equal(BackendFailure.Protocol, error.Failure);
    }

    [Fact]
    public async Task SalesCloseAndCancelAllowPostedFulfillmentButDeliveryRequiresRemainingReservation()
    {
        var orderKind = PurchaseKind.SalesOrder;
        var deliveryKind = PurchaseKind.Delivery;
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var editor = new PurchaseEditor(orderKind, OrderId, context.Binding, session, api, CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(Order));
        await editor.RefreshAsync(discardEdits: false);
        Assert.True(editor.CanTransition(PurchaseAction.Close));
        Assert.True(editor.CanTransition(PurchaseAction.Cancel));
        var delivery = new PurchaseEditor(deliveryKind, null, context.Binding, session, api, CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(Order));
        await delivery.SelectSourceAsync(editor.Snapshot!.Entity!);
        Assert.False(delivery.HasSourceLines);
        Assert.Null(delivery.AddLine());
    }

    [Fact]
    public async Task DeliveryReverseRetainsTupleAndAcceptsAcknowledgementWithoutReceiptAmounts()
    {
        var kind = PurchaseKind.Delivery;
        using var fixture = new HttpFixture();
        using var session = new NativeSession(fixture.Address);
        var context = await PurchasingDocumentTests.SignInAsync(fixture, session);
        var api = new PurchasingDocuments(session);
        var editor = new PurchaseEditor(kind, DeliveryId, context.Binding, session, api, CancellationToken.None);
        _ = fixture.Reply(HttpFixture.Json(ValuedDelivery));
        await editor.RefreshAsync(discardEdits: false);

        var sent = fixture.Reply(HttpFixture.Json("{}"));
        await editor.TransitionAsync(PurchaseAction.Reverse, "  Giao sai  ");
        Assert.True(editor.BlocksClose);
        Assert.False(editor.CanRetry);
        var inspected = fixture.Reply(HttpFixture.Json("""{"Outcome":"Unknown"}"""));
        await editor.Inspect.ExecuteAsync(null);
        Assert.True(editor.CanRetry);
        var original = await sent;
        using var json = JsonDocument.Parse(original.Body);
        var request = json.RootElement;
        Assert.Equal("Giao sai", request.GetProperty("Reason").GetString());
        Assert.Equal("3", request.GetProperty("Revision").GetString());
        var operation = request.GetProperty("OperationId").GetGuid();
        var retried = fixture.Reply(HttpFixture.Json($$"""
            {"Id":"9007199254740994","Revision":"4","State":5,"OperationId":"{{operation:D}}","Replayed":false}
            """));
        _ = fixture.Reply(HttpFixture.Json(ValuedDelivery.Replace("\"Revision\":\"3\"", "\"Revision\":\"4\"")
            .Replace("\"State\":3", "\"State\":5")));
        await editor.Retry.ExecuteAsync(null);
        Assert.False(editor.BlocksClose);
        Assert.Equal(5, editor.Snapshot!.Entity!.State);
        Assert.EndsWith("/Sales/SalesDelivery/InspectReverse", (await inspected).Line);
        Assert.EndsWith("/Sales/SalesDelivery/Reverse", (await retried).Line);
        Assert.Equal(original.Body, (await inspected).Body);
        Assert.Equal(original.Body, (await retried).Body);
    }
}
