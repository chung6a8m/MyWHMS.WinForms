using System;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using Xunit;
using static MyWHMS.WinForms.Integration.PurchaseAction;
using static MyWHMS.WinForms.Integration.PurchaseKind;

namespace MyWHMS.Client.Tests.Integration;

public sealed partial class FirstFlowTests
{
    [Fact(Timeout = 90000)]
    public async Task SalesOrderReservesDeliveryConsumesAndReversalRestoresStock()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        int category = await fixture.Create(MasterDefinitions.CustomerCategory, fixture.Marker);
        int group = await fixture.Create(MasterDefinitions.CustomerGroup, fixture.Marker);
        int customer = await fixture.Create(MasterDefinitions.Customer, fixture.Marker, ("CustomerCategoryId", category),
            ("CustomerGroupId", group), ("Street", "1 Trial"), ("City", "Hà Nội"), ("State", "Hà Nội"),
            ("ZipCode", "10000"), ("PhoneNumber", "0101234567"), ("EmailAddress", "wf07@example.test"));
        int contact = await fixture.Create(MasterDefinitions.CustomerContact, fixture.Marker, ("CustomerId", customer),
            ("JobTitle", "Mua hàng"), ("PhoneNumber", "0101234567"), ("EmailAddress", "contact@example.test"));
        var customerRow = await fixture.Master(MasterDefinitions.Customer, customer);
        Assert.Equal((category, group), (customerRow.CustomerCategoryId, customerRow.CustomerGroupId));
        Assert.Equal(customerRow.Number, (await fixture.Master(MasterDefinitions.CustomerContact, contact)).CustomerNumber);
        Assert.Equal(customer, Assert.Single((await fixture.Lookup(MasterDefinitions.Customer, fixture.Marker)).Items).Id);
        await fixture.UpdateMaster(MasterDefinitions.CustomerContact, contact, "Liên hệ giao hàng");
        Assert.Equal("Liên hệ giao hàng", (await fixture.Master(MasterDefinitions.CustomerContact, contact)).Description);

        var purchase = await fixture.Send(Order, Confirm, Revision(await fixture.NewOrder()));
        await fixture.Post(await fixture.ConfirmReceipt(purchase, "2.000000"));

        var sales = await fixture.Send(SalesOrder, Create, new SalesOrderSave(null, null, fixture.Warehouse,
            customer, fixture.Date, null, [new OrderLineInput(OrderLine, fixture.Product, fixture.CaseUnit, "2.000000", "16.123456")]));
        sales = await fixture.Send(SalesOrder, Confirm, Revision(sales));
        var order = await fixture.Detail(SalesOrder, sales.Id);
        Assert.Equal(customerRow.Name, order.Entity!.CustomerName);
        Assert.Equal("32.246912", order.Entity.Total);
        Assert.Equal("6.000000", Assert.Single(order.Lines!).ReservedQuantity);
        Assert.Equal("6.000000", Cell(await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker), "Reserved"));
        var orders = await fixture.List(SalesOrder, order.Entity.Number, confirmedOrders: true);
        Assert.Equal(order.Entity.Id, Assert.Single(orders.Entities!).Id);

        var delivery = await fixture.Send(Delivery, Create, new SalesDeliverySave(null, null, sales.Id, fixture.Date,
            [new SalesDeliveryLineInput(ReceiptLine, OrderLine, fixture.CaseUnit, "1.000000")]));
        await Reject("SalesOrderPendingDeliveries", () => fixture.Send(SalesOrder, Close, Revision(sales)));
        delivery = await fixture.Send(Delivery, Confirm, Revision(delivery));
        var operation = new PurchasingCommand(Delivery, Post, fixture.Warehouse,
            new StockRequest(delivery.Id, delivery.Revision, Guid.NewGuid(), null));
        Assert.Equal("Unknown", await fixture.InspectAsync(operation));
        var posted = await fixture.DispatchAsync(operation);
        Assert.Equal("Committed", await fixture.InspectAsync(operation));
        var replay = await fixture.DispatchAsync(operation);
        Assert.True(replay.Replayed);
        Assert.Equal((posted.Id, posted.Revision, posted.State, posted.OperationId),
            (replay.Id, replay.Revision, replay.State, replay.OperationId));
        var delivered = await fixture.Detail(Delivery, delivery.Id);
        Assert.Equal(sales.Id, delivered.Entity!.SalesOrderId);
        Assert.Equal(delivery.Id, Assert.Single((await fixture.List(Delivery, delivered.Entity.Number)).Entities!).Id);
        var shipped = Assert.Single(delivered.Lines!);
        Assert.Equal((ReceiptLine, OrderLine), (shipped.LineId, shipped.SalesOrderLineId));
        Assert.Equal("-10.000001", shipped.StockValue);
        var allocation = Assert.Single((await fixture.Detail(SalesOrder, sales.Id)).Lines!);
        Assert.Equal(("3.000000", "3.000000"), (allocation.DeliveredQuantity, allocation.ReservedQuantity));
        var stock = await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker);
        Assert.Equal(("3.000000", "3.000000", "10.000001"),
            (Cell(stock, "OnHand"), Cell(stock, "Reserved"), Cell(stock, "Value")));

        var reversal = new PurchasingCommand(Delivery, Reverse, fixture.Warehouse,
            new StockRequest(posted.Id, posted.Revision, Guid.NewGuid(), "Đảo thử nghiệm WF-07"));
        var reversed = await fixture.DispatchAsync(reversal);
        Assert.Equal(5, reversed.State);
        Assert.Equal("Committed", await fixture.InspectAsync(reversal));
        allocation = Assert.Single((await fixture.Detail(SalesOrder, sales.Id)).Lines!);
        Assert.Equal(("0.000000", "6.000000"), (allocation.DeliveredQuantity, allocation.ReservedQuantity));
        var closed = await fixture.Send(SalesOrder, Close, Revision(sales));
        Assert.Equal(3, closed.State);
        allocation = Assert.Single((await fixture.Detail(SalesOrder, sales.Id)).Lines!);
        Assert.Equal(("0.000000", "6.000000"), (allocation.ReservedQuantity, allocation.ReleasedQuantity));
        stock = await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker);
        Assert.Equal(("6.000000", "0.000000", "20.000002"),
            (Cell(stock, "OnHand"), Cell(stock, "Reserved"), Cell(stock, "Value")));

        var actor = await fixture.CreateOperatorAsync("Warehouse:View", "MasterData:Read");
        using var reader = new NativeSession(fixture.Endpoint);
        var context = await reader.SignInAsync(actor.Username, actor.Password, fixture.Token);
        var documents = new PurchasingDocuments(reader);
        Assert.Empty((await documents.ListAsync(context, Delivery, null, 0, 25, false, fixture.Token)).Entities!);
        await fixture.GrantAsync(actor.UserId);
        context = await reader.RefreshAsync(full: true, fixture.Token);
        Assert.Equal(delivery.Id, Assert.Single((await documents.ListAsync(context, Delivery, null, 0, 25,
            false, fixture.Token)).Entities!).Id);
        var denied = await Assert.ThrowsAsync<BackendException>(() => documents.InspectAsync(context, reversal, fixture.Token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);
    }
}
