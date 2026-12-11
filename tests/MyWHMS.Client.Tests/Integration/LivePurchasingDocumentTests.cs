using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "LivePurchasingDocuments")]
public sealed class LivePurchasingDocumentTests
{
    [Fact(Timeout = 90000)]
    public async Task PinnedBackendReconcilesPurchasingQuantitiesAndSignedStockOperations()
    {
        var token = TestContext.Current.CancellationToken;
        var endpoint = new Uri(Required("URL"));
        if (!endpoint.IsLoopback || Required("DISPOSABLE") != "1")
            throw new InvalidOperationException("Live WF-04 writes require an explicitly disposable loopback fixture.");
        using var session = new NativeSession(endpoint);
        var context = await session.SignInAsync(Required("USER"), Required("PASSWORD"), token);
        var reads = new PurchasingReads(session);
        var masters = new PurchasingMasterApi(session, reads);
        var api = new PurchasingDocuments(session);
        var marker = "WF04-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        var date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Task<int> Create(MasterDefinition definition, params (string Key, object Value)[] extra) =>
            masters.SaveAsync(context, definition, new MasterChange(null,
                extra.Append(("Name", marker)).ToDictionary(field => field.Item1, field => (object?)field.Item2)), token);
        int warehouse = await Create(MasterDefinitions.Warehouse);
        context = await session.RefreshAsync(full: true, token);
        int unit = await Create(MasterDefinitions.UnitMeasure);
        int productGroup = await Create(MasterDefinitions.ProductGroup);
        int product = await Create(MasterDefinitions.Product, ("BaseUnitMeasureId", unit),
            ("ProductGroupId", productGroup), ("Physical", true), ("UnitPriceText", "12.34"));
        int vendorCategory = await Create(MasterDefinitions.VendorCategory);
        int vendorGroup = await Create(MasterDefinitions.VendorGroup);
        int vendor = await Create(MasterDefinitions.Vendor, ("VendorCategoryId", vendorCategory), ("VendorGroupId", vendorGroup),
            ("Street", "1 Main"), ("City", "Hà Nội"), ("State", "Hà Nội"), ("ZipCode", "10000"),
            ("PhoneNumber", "0101234567"), ("EmailAddress", "wf04@example.test"));
        const string orderLine = "9007199254740993";
        const string receiptLine = "9007199254740999";

        Task<PurchaseAcknowledgement> Write(PurchaseKind kind, PurchaseAction action, DocumentRequest request) =>
            api.SendAsync(context, new PurchasingCommand(kind, action, warehouse, request), token);
        DocumentRequest Revision(PurchaseAcknowledgement ack) => new(ack.Id, ack.Revision);
        Task<PurchaseDetail> Get(PurchaseKind kind, string id) => api.RetrieveAsync(context, kind, id, token);
        OrderSave Order(string? id = null, string? rev = null, string quantity = "3.000000") =>
            new(id, rev, warehouse, vendor, date, null, [new OrderLineInput(orderLine, product, unit, quantity, "12.340000")]);

        var created = await Write(PurchaseKind.Order, PurchaseAction.Create, Order());
        var updated = await Write(PurchaseKind.Order, PurchaseAction.Update, Order(created.Id, created.Revision, "3.000001"));
        var conflict = await Assert.ThrowsAsync<BackendException>(() =>
            Write(PurchaseKind.Order, PurchaseAction.Confirm, Revision(created)));
        Assert.Equal(BackendFailure.Conflict, conflict.Failure);
        var confirmed = await Write(PurchaseKind.Order, PurchaseAction.Confirm, Revision(updated));
        var order = await Get(PurchaseKind.Order, created.Id);
        var modelLine = Assert.Single(order.Lines!);
        Assert.Equal(orderLine, modelLine.LineId);
        Assert.Equal("3.000001", modelLine.UnfulfilledQuantity);
        Assert.Equal(date, order.Entity!.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var list = await api.ListAsync(context, PurchaseKind.Order, order.Entity.Number, 0, 25, true, token);
        Assert.Equal(confirmed.Id, Assert.Single(list.Entities!).Id);

        async Task<PurchaseAcknowledgement> ConfirmReceipt()
        {
            ReceiptSave Receipt(string? id, string? rev, string quantity) => new(id, rev, order.Entity.Id, date,
                [new ReceiptLineInput(receiptLine, modelLine.LineId, unit, quantity)]);
            var receipt = await Write(PurchaseKind.Receipt, PurchaseAction.Create, Receipt(null, null, "1.000000"));
            var ready = await Write(PurchaseKind.Receipt, PurchaseAction.Update, Receipt(receipt.Id, receipt.Revision, "2.000000"));
            var snapshot = await Get(PurchaseKind.Receipt, ready.Id);
            var savedLine = Assert.Single(snapshot.Lines!);
            Assert.Equal(receiptLine, savedLine.LineId);
            Assert.Equal(orderLine, savedLine.PurchaseOrderLineId);
            Assert.Equal("2.000000", savedLine.Quantity);
            Assert.True(snapshot.OrderOpen);
            return await Write(PurchaseKind.Receipt, PurchaseAction.Confirm, Revision(ready));
        }

        var receiptConfirmed = await ConfirmReceipt();
        var post = new PurchasingCommand(PurchaseKind.Receipt, PurchaseAction.Post, warehouse,
            new StockRequest(receiptConfirmed.Id, receiptConfirmed.Revision, Guid.NewGuid(), null), [receiptLine]);
        Assert.Equal("Unknown", await api.InspectAsync(context, post, token));
        var posted = await api.SendAsync(context, post, token);
        Assert.Equal("24.680000", Assert.Single(posted.Amounts!).Amount);
        Assert.Equal("Committed", await api.InspectAsync(context, post, token));
        var conflictingPost = new PurchasingCommand(PurchaseKind.Receipt, PurchaseAction.Post, warehouse,
            new StockRequest(receiptConfirmed.Id, receiptConfirmed.Revision, Guid.NewGuid(), null), [receiptLine]);
        Assert.Equal("Conflicted", await api.InspectAsync(context, conflictingPost, token));
        Assert.True((await api.SendAsync(context, post, token)).Replayed);

        var postedDetail = await Get(PurchaseKind.Receipt, posted.Id);
        Assert.Equal("24.680000", Assert.Single(postedDetail.Lines!).AcquisitionAmount);
        var receipts = await api.ListAsync(context, PurchaseKind.Receipt, postedDetail.Entity!.Number, 0, 25, false, token);
        Assert.Equal(posted.Id, Assert.Single(receipts.Entities!).Id);
        var stock = await reads.ReadInventoryAsync(context, InventoryInquiry.Stock, warehouse, marker, null, null, 0, 25, token);
        Assert.Equal("2.000000", Cell(stock, "OnHand"));
        Assert.Equal("24.680000", Cell(stock, "Value"));
        var journal = await reads.ReadInventoryAsync(context, InventoryInquiry.Transactions, warehouse,
            postedDetail.Entity.Number, null, null, 0, 25, token);
        Assert.Equal(postedDetail.Entity.Number, Cell(journal, "DocumentNumber"));
        Assert.Equal("2.000000", Cell(journal, "Quantity"));
        Assert.Equal("24.680000", Cell(journal, "Value"));

        var reverse = new PurchasingCommand(PurchaseKind.Receipt, PurchaseAction.Reverse, warehouse,
            new StockRequest(posted.Id, posted.Revision, Guid.NewGuid(), "Đảo thử nghiệm"), [receiptLine]);
        var reversed = await api.SendAsync(context, reverse, token);
        Assert.Equal("-24.680000", Assert.Single(reversed.Amounts!).Amount);
        Assert.Equal("Committed", await api.InspectAsync(context, reverse, token));
        Assert.Equal("Committed", await api.InspectAsync(context, post, token));
        Assert.Equal(posted.Revision, (await api.SendAsync(context, post, token)).Revision);
        Assert.Equal("3.000001", Assert.Single((await Get(PurchaseKind.Order, confirmed.Id)).Lines!).UnfulfilledQuantity);
        var movements = await reads.ReadInventoryAsync(context, InventoryInquiry.Movements, warehouse, marker, null, null, 0, 25, token);
        Assert.Equal("0.000000", Cell(movements, "Net"));

        var replacement = await ConfirmReceipt();
        var repost = new PurchasingCommand(PurchaseKind.Receipt, PurchaseAction.Post, warehouse,
            new StockRequest(replacement.Id, replacement.Revision, Guid.NewGuid(), null), [receiptLine]);
        await api.SendAsync(context, repost, token);
        Assert.Equal((int)PurchaseOrderState.Closed,
            (await Write(PurchaseKind.Order, PurchaseAction.Close, Revision(confirmed))).State);
        var cancellable = await Write(PurchaseKind.Order, PurchaseAction.Create, Order());
        Assert.Equal((int)PurchaseOrderState.Cancelled,
            (await Write(PurchaseKind.Order, PurchaseAction.Cancel, Revision(cancellable))).State);
    }

    private static string? Cell(WarehouseReport report, string column) =>
        Assert.Single(report.Rows!).Values![Array.FindIndex(report.Columns!, item => item.Key == column)];

    private static string Required(string name) =>
        Environment.GetEnvironmentVariable("MYWHMS_WF04_TRIAL_" + name) is { Length: > 0 } value
            ? value : throw new InvalidOperationException("Missing disposable WF-04 fixture setting " + name);
}
