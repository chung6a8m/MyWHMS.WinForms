using System;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using Xunit;
using static MyWHMS.WinForms.Integration.WarehouseAction;
using static MyWHMS.WinForms.Integration.WarehouseKind;

namespace MyWHMS.Client.Tests.Integration;

public sealed partial class FirstFlowTests
{
    [Fact(Timeout = 90000)]
    public async Task TransferCountAdjustmentAndReturnsUsePinnedWarehouseContracts()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var api = fixture.WarehouseApi;
        var destination = await fixture.Create(MasterDefinitions.Warehouse, fixture.Marker + " đích");
        await fixture.RefreshAsync();
        var order = await fixture.Send(PurchaseKind.Order, PurchaseAction.Confirm, Revision(await fixture.NewOrder()));
        var receipt = await fixture.Post(await fixture.ConfirmReceipt(order, "2.000000"));
        var transferScope = new[] { fixture.Warehouse, destination };
        var localScope = new[] { fixture.Warehouse };

        Task<PurchaseAcknowledgement> Send(WarehouseKind kind, WarehouseAction action, DocumentRequest request, int[] scope) =>
            api.SendAsync(fixture.Context, new WarehouseCommand(kind, action, request, scope), fixture.Token);
        Task<WarehouseDetail> Detail(WarehouseKind kind, string id) => api.RetrieveAsync(fixture.Context, kind, id, fixture.Token);
        Task<PurchaseAcknowledgement> Change(WarehouseKind kind, WarehouseAction action, PurchaseAcknowledgement doc, int[] scope) =>
            Send(kind, action, Revision(doc), scope);
        WarehouseCommand Operation(WarehouseKind kind, WarehouseAction action, PurchaseAcknowledgement doc, int[] scope,
            string? reason = null, string? date = null) =>
            new(kind, action, new WarehouseOperation(doc.Id, doc.Revision, Guid.NewGuid(), reason, date), scope);
        Task<PurchaseAcknowledgement> Submit(WarehouseCommand cmd) => api.SendAsync(fixture.Context, cmd, fixture.Token);
        Task<string> Inspect(WarehouseCommand cmd) => api.InspectAsync(fixture.Context, cmd, fixture.Token);

        var transfer = await Send(WarehouseTransfer, Create, new TransferSave(null, null, fixture.Warehouse,
            destination, fixture.Date, [new(fixture.Product, fixture.CaseUnit, "1.000000")]), transferScope);
        transfer = await Change(WarehouseTransfer, Confirm, transfer, transferScope);
        var dispatch = Operation(WarehouseTransfer, Dispatch, transfer, transferScope);
        Assert.Equal("Unknown", await Inspect(dispatch));
        transfer = await Submit(dispatch);
        var transit = Assert.Single((await Detail(WarehouseTransfer, transfer.Id)).Lines);
        Assert.Equal(("3.000000", "10.000001"), (transit.TransitQuantity, transit.TransitValue));
        var receive = Operation(WarehouseTransfer, Receive, transfer, transferScope, date: fixture.Date);
        transfer = await Submit(receive);
        var received = await Detail(WarehouseTransfer, transfer.Id);
        Assert.Equal(4, received.Header.State);
        Assert.Equal(fixture.Date, received.Header.ReceiptDate?.ToString("yyyy-MM-dd"));
        Assert.Equal("10.000001", Assert.Single(received.Lines).ReceivedValue);
        var actor = await fixture.CreateOperatorAsync("Warehouse:View", "Warehouse:Post");
        await fixture.GrantAsync(actor.UserId);
        using var reader = new NativeSession(fixture.Endpoint);
        var scoped = await reader.SignInAsync(actor.Username, actor.Password, fixture.Token);
        var readerApi = new WarehouseDocuments(reader);
        Assert.Empty((await readerApi.ListAsync(scoped, WarehouseTransfer, received.Header.Number, 0, 25, fixture.Token)).Entities!);
        var secondGrant = await fixture.GrantAsync(actor.UserId, destination);
        scoped = await reader.RefreshAsync(full: true, fixture.Token);
        Assert.Equal(transfer.Id, Assert.Single((await readerApi.ListAsync(scoped, WarehouseTransfer, received.Header.Number,
            0, 25, fixture.Token)).Entities!).Id);
        await fixture.RevokeAsync(secondGrant);
        scoped = await reader.RefreshAsync(full: true, fixture.Token);
        var denied = await Assert.ThrowsAsync<BackendException>(() => readerApi.InspectAsync(scoped, receive, fixture.Token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);

        var undoReceipt = Operation(WarehouseTransfer, ReverseReceipt, transfer, transferScope, "Đảo nhận thử nghiệm");
        transfer = await Submit(undoReceipt);
        Assert.Equal(3, transfer.State);
        Assert.Equal("Committed", await Inspect(receive));
        var replay = await Submit(receive);
        Assert.True(replay.Replayed);
        Assert.Equal(4, replay.State);
        transfer = await Submit(Operation(WarehouseTransfer, ReverseDispatch, transfer, transferScope, "Đảo xuất thử nghiệm"));
        Assert.Equal(6, transfer.State);

        var count = await Send(StockCount, Create, new CountSave(null, null, fixture.Warehouse, fixture.Date,
            [new(fixture.Product, fixture.CaseUnit, "2.000000", null)]), localScope);
        count = await Change(StockCount, Confirm, count, localScope);
        var counted = Assert.Single((await Detail(StockCount, count.Id)).Lines);
        Assert.Equal(("6.000000", "6.000000", "0.000000"),
            (counted.CountedBaseQuantity, counted.SystemQuantity, counted.VarianceQuantity));
        count = await Submit(Operation(StockCount, Post, count, localScope));
        var countedHeader = (await Detail(StockCount, count.Id)).Header;
        Assert.False(countedHeader.HasVariance);
        Assert.False(WarehouseWorkflow.AllowsTransition(StockCount, countedHeader, Reverse));

        var stale = await Send(StockCount, Create, new CountSave(null, null, fixture.Warehouse, fixture.Date,
            [new(fixture.Product, fixture.CaseUnit, "1.000000", null)]), localScope);
        stale = await Change(StockCount, Confirm, stale, localScope);
        var adjustment = await Send(StockAdjustment, Create, new AdjustmentSave(null, null, AdjustmentKind.Positive, fixture.Date,
            null, null, [new(fixture.Warehouse, fixture.Product, fixture.CaseUnit, "1.000001", "1.000001")]), localScope);
        adjustment = await Change(StockAdjustment, Confirm, adjustment, localScope);
        adjustment = await Submit(Operation(StockAdjustment, Post, adjustment, localScope));
        var added = Assert.Single((await Detail(StockAdjustment, adjustment.Id)).Lines);
        Assert.Equal(("3.000003", "3.000006"), (added.PostedQuantity, added.PostedValue));
        var staleEditor = new WarehouseEditor(StockCount, stale.Id, fixture.Context.Binding, fixture.ClientSession, api, fixture.Token);
        await staleEditor.RefreshAsync(discard: false);
        await staleEditor.TransitionAsync(Post, null, null);
        Assert.True(staleEditor.BlocksClose);
        Assert.Equal("StockCountSnapshotStale", staleEditor.Error?.Code);
        await staleEditor.Inspect.ExecuteAsync(null);
        Assert.False(staleEditor.BlocksClose);
        Assert.False(staleEditor.CanRetry);
        Assert.True(staleEditor.CanTransition(Cancel));
        await staleEditor.TransitionAsync(Cancel, null, null);
        Assert.Equal(4, staleEditor.Detail?.Header.State);
        adjustment = await Submit(Operation(StockAdjustment, Reverse, adjustment, localScope, "Đảo điều chỉnh thử nghiệm"));
        Assert.Equal("-3.000006", Assert.Single((await Detail(StockAdjustment, adjustment.Id)).Lines).ReversedValue);
        foreach (var kind in new[] { AdjustmentKind.Negative, AdjustmentKind.Scrap })
        {
            bool scrap = kind == AdjustmentKind.Scrap;
            var changed = await Send(StockAdjustment, Create, new AdjustmentSave(null, null, kind, fixture.Date,
                scrap ? fixture.Warehouse : null, scrap ? null : "Khấu trừ thử nghiệm",
                [new(scrap ? 0 : fixture.Warehouse, fixture.Product, fixture.CaseUnit, "1.000000", null)]), localScope);
            changed = await Change(StockAdjustment, Confirm, changed, localScope);
            changed = await Submit(Operation(StockAdjustment, Post, changed, localScope));
            Assert.Equal("-3.000000", Assert.Single((await Detail(StockAdjustment, changed.Id)).Lines).PostedQuantity);
            Assert.Equal(5, (await Submit(Operation(StockAdjustment, Reverse, changed, localScope, "Đảo giảm thử nghiệm"))).State);
        }
        var variance = await Send(StockCount, Create, new CountSave(null, null, fixture.Warehouse, fixture.Date,
            [new(fixture.Product, fixture.CaseUnit, "1.000000", null)]), localScope);
        variance = await Change(StockCount, Confirm, variance, localScope);
        variance = await Submit(Operation(StockCount, Post, variance, localScope));
        var varianceDetail = await Detail(StockCount, variance.Id);
        Assert.True(varianceDetail.Header.HasVariance);
        Assert.Equal("-10.000001", Assert.Single(varianceDetail.Lines).PostedValue);
        variance = await Submit(Operation(StockCount, Reverse, variance, localScope, "Đảo kiểm kê thử nghiệm"));
        Assert.Equal("10.000001", Assert.Single((await Detail(StockCount, variance.Id)).Lines).ReversedValue);

        async Task Return(ReturnKind kind, string sourceNumber, PurchaseAcknowledgement sourceAck, string expected)
        {
            var eligible = await api.SourcesAsync(fixture.Context, kind, sourceNumber, 0, 25, fixture.Token);
            var source = Assert.Single(eligible.Entities!);
            Assert.Equal(sourceAck.Id, source.Id);
            var original = Assert.Single(await api.SourceLinesAsync(fixture.Context, kind, source, null, fixture.Token));
            var returned = await Send(CommercialReturn, Create, new ReturnSave(null, null, kind, source.Id, fixture.Date,
                [new(original.Id, original.UnitMeasureId, "1.000000")]), localScope);
            returned = await Change(CommercialReturn, Confirm, returned, localScope);
            var post = Operation(CommercialReturn, Post, returned, localScope);
            returned = await Submit(post);
            Assert.Equal("Committed", await Inspect(post));
            var detail = await Detail(CommercialReturn, returned.Id);
            Assert.Equal(kind, detail.Header.ReturnType);
            Assert.Equal(expected, Assert.Single(detail.Lines).ValueDelta);
            Assert.Equal(returned.Id, Assert.Single((await api.ListAsync(fixture.Context, CommercialReturn, detail.Header.Number,
                0, 25, fixture.Token)).Entities!).Id);
            var remaining = Assert.Single(await api.SourceLinesAsync(fixture.Context, kind, source, null, fixture.Token));
            Assert.Equal(kind == ReturnKind.PurchaseReturn ? "3.000000" : "0.000000", remaining.RemainingBaseQuantity);
            var sourceReverse = kind == ReturnKind.PurchaseReturn
                ? fixture.StockOperation(PurchaseAction.Reverse, sourceAck, "Đảo nguồn thử nghiệm")
                : new PurchasingCommand(PurchaseKind.Delivery, PurchaseAction.Reverse, fixture.Warehouse,
                    new StockRequest(sourceAck.Id, sourceAck.Revision, Guid.NewGuid(), "Đảo nguồn thử nghiệm"));
            var rejection = await Assert.ThrowsAsync<PurchaseOutcomeUnknownException>(() => fixture.DispatchAsync(sourceReverse));
            Assert.Equal("InventoryReversalHasDependents", rejection.Rejection?.Code);
            Assert.Equal("Unknown", await fixture.InspectAsync(sourceReverse));
            returned = await Submit(Operation(CommercialReturn, Reverse, returned, localScope, "Đảo trả hàng thử nghiệm"));
            Assert.Equal(5, returned.State);
            var restored = Assert.Single(await api.SourceLinesAsync(fixture.Context, kind, source, null, fixture.Token));
            Assert.Equal(original.RemainingBaseQuantity, restored.RemainingBaseQuantity);
        }

        await Return(ReturnKind.PurchaseReturn, (await fixture.Detail(PurchaseKind.Receipt, receipt.Id)).Entity!.Number,
            receipt, "-10.000001");
        var category = await fixture.Create(MasterDefinitions.CustomerCategory, fixture.Marker);
        var group = await fixture.Create(MasterDefinitions.CustomerGroup, fixture.Marker);
        var customer = await fixture.Create(MasterDefinitions.Customer, fixture.Marker, ("CustomerCategoryId", category),
            ("CustomerGroupId", group), ("Street", "1 Trial"), ("City", "Hà Nội"), ("State", "Hà Nội"),
            ("ZipCode", "10000"), ("PhoneNumber", "0101234567"), ("EmailAddress", "wf08@example.test"));
        var sale = await fixture.Send(PurchaseKind.SalesOrder, PurchaseAction.Create, new SalesOrderSave(null, null, fixture.Warehouse,
            customer, fixture.Date, null, [new OrderLineInput(OrderLine, fixture.Product, fixture.CaseUnit, "1.000000", "16.123456")]));
        sale = await fixture.Send(PurchaseKind.SalesOrder, PurchaseAction.Confirm, Revision(sale));
        var delivery = await fixture.Send(PurchaseKind.Delivery, PurchaseAction.Create, new SalesDeliverySave(null, null, sale.Id,
            fixture.Date, [new SalesDeliveryLineInput(ReceiptLine, OrderLine, fixture.CaseUnit, "1.000000")]));
        delivery = await fixture.Send(PurchaseKind.Delivery, PurchaseAction.Confirm, Revision(delivery));
        delivery = await fixture.DispatchAsync(new PurchasingCommand(PurchaseKind.Delivery, PurchaseAction.Post, fixture.Warehouse,
            new StockRequest(delivery.Id, delivery.Revision, Guid.NewGuid(), null)));
        await Return(ReturnKind.SalesReturn, (await fixture.Detail(PurchaseKind.Delivery, delivery.Id)).Entity!.Number,
            delivery, "10.000001");
    }
}
