using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Integration;
using Xunit;
using static MyWHMS.WinForms.Integration.PurchaseAction;
using static MyWHMS.WinForms.Integration.PurchaseKind;

namespace MyWHMS.Client.Tests.Integration;

[Trait("Suite", "FirstFlow")]
[Collection("Desktop")]
public sealed partial class FirstFlowTests
{
    private const string OrderLine = "9007199254740993";
    private const string ReceiptLine = "9007199254740999";

    [Fact(Timeout = 90000)]
    public async Task ReceiptRejectionsLeaveAuthoritativeStockAndDocumentsConsistent()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var order = await fixture.Send(Order, Confirm, Revision(await fixture.NewOrder()));
        var draft = await fixture.NewReceipt(order);
        var cancelled = await fixture.Send(Receipt, Cancel, Revision(draft));
        Assert.Equal((int)PurchaseReceiptState.Cancelled, cancelled.State);
        await Reject("InventoryDocumentTransitionInvalid", () => fixture.Send(Receipt, Confirm, Revision(cancelled)));
        Assert.Empty((await fixture.Inventory(InventoryInquiry.Transactions)).Rows!);

        var pending = await fixture.ConfirmReceipt(order);
        var firstPost = fixture.StockOperation(PurchaseAction.Post, pending, null);
        Assert.Equal("Unknown", await fixture.InspectAsync(firstPost));
        var first = await fixture.DispatchAsync(firstPost);
        Assert.False(first.Replayed);
        Assert.Equal("Committed", await fixture.InspectAsync(firstPost));
        string ledgerId = await AssertPostedSnapshotAsync(fixture, first);

        var replay = await fixture.DispatchAsync(firstPost);
        Assert.True(replay.Replayed);
        Assert.Equal((first.Id, first.Revision, first.State, first.OperationId),
            (replay.Id, replay.Revision, replay.State, replay.OperationId));
        Assert.Equal(first.Amounts!.Select(amount => (amount.LineId, amount.Amount)),
            replay.Amounts!.Select(amount => (amount.LineId, amount.Amount)));
        Assert.Equal(ledgerId, await AssertPostedSnapshotAsync(fixture, first));
        Assert.Equal("Committed", await fixture.InspectAsync(firstPost));
        Assert.Equal("Conflicted", await fixture.InspectAsync(fixture.StockOperation(PurchaseAction.Post, pending, null)));
        var second = await fixture.Post(await fixture.ConfirmReceipt(order));
        await Reject("InventoryDocumentTransitionInvalid", () => fixture.Send(Receipt, Cancel, Revision(first)));
        await Reject("PurchaseReceiptReversalOrder", () => fixture.Reverse(first));
        var excess = await fixture.ConfirmReceipt(order, "3.000000");
        await Reject("PurchaseQuantityExceeded", () => fixture.Post(excess));
        await Reject("PurchaseOrderPendingReceipts", () => fixture.Send(Order, Close, Revision(order)));
        Assert.Equal(excess.Revision, (await fixture.Detail(Receipt, excess.Id)).Entity!.Revision);
        Assert.Equal(first.Revision, (await fixture.Detail(Receipt, first.Id)).Entity!.Revision);

        var stock = await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker);
        Assert.Equal("6.000000", Cell(stock, "OnHand"));
        Assert.Equal("20.000002", Cell(stock, "Value"));
        var cancelledConfirmed = await fixture.Send(Receipt, Cancel, Revision(excess));
        Assert.Equal((int)PurchaseReceiptState.Cancelled, cancelledConfirmed.State);
        Assert.Equal("-10.000001", Assert.Single((await fixture.Reverse(second)).Amounts!).Amount);
        Assert.Equal("-10.000001", Assert.Single((await fixture.Reverse(first)).Amounts!).Amount);
        var movement = await fixture.Inventory(InventoryInquiry.Movements, fixture.Marker);
        Assert.Equal("0.000000", Cell(movement, "Net"));
        Assert.Equal("12.000000", Assert.Single((await fixture.Detail(Order, order.Id)).Lines!).UnfulfilledQuantity);

        var replacement = await fixture.Post(await fixture.ConfirmReceipt(order));
        var unrelatedOrder = await fixture.Send(Order, Confirm, Revision(await fixture.NewOrder()));
        await fixture.Post(await fixture.ConfirmReceipt(unrelatedOrder));
        await Reject("InventoryReversalNotLatest", () => fixture.Reverse(replacement));
        var closed = await fixture.Send(Order, Close, Revision(unrelatedOrder));
        Assert.Equal((int)PurchaseOrderState.Closed, closed.State);
        await Reject("PurchaseOrderTransitionInvalid", () => fixture.NewReceipt(closed));
        var cancelledOrder = await fixture.Send(Order, Cancel, Revision(await fixture.NewOrder()));
        Assert.Equal((int)PurchaseOrderState.Cancelled, cancelledOrder.State);
        Assert.Equal("6.000000", Cell(await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker), "OnHand"));
    }

    [Fact(Timeout = 90000)]
    public async Task LiveRoleAndWarehouseRevocationRejectStaleAuthorityAndRestoreOnlyCurrentGrants()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var order = await fixture.NewOrder();
        int otherWarehouse = await fixture.Create(MasterDefinitions.Warehouse, fixture.Marker + " ngoài phạm vi");
        await fixture.RefreshAsync();
        var hidden = await fixture.NewOrder(otherWarehouse);
        var actor = await fixture.CreateOperatorAsync("Warehouse:View", "Warehouse:Confirm", "MasterData:Read");
        int grant = await fixture.GrantAsync(actor.UserId);
        Task<RoleOrGrant> SetPermissions(params string[] permissions) =>
            fixture.Admin("Services/Administration/RolePermission/Update",
                new { RoleID = actor.RoleId, Permissions = permissions });
        using var operatorSession = new NativeSession(fixture.Endpoint);
        var context = await operatorSession.SignInAsync(actor.Username, actor.Password, fixture.Token);
        var documents = new PurchasingDocuments(operatorSession);
        Assert.Equal(fixture.Warehouse, Assert.Single(context.Warehouses).Id);
        Assert.True(context.HasPermission("Warehouse:Confirm"));
        var visible = await documents.ListAsync(context, Order, null, 0, 25, false, fixture.Token);
        Assert.Equal(order.Id, Assert.Single(visible.Entities!).Id);
        using (var outsideSession = new NativeSession(fixture.Endpoint))
        {
            var outsideContext = await outsideSession.SignInAsync(actor.Username, actor.Password, fixture.Token);
            var outside = await Assert.ThrowsAsync<BackendException>(() =>
                new PurchasingDocuments(outsideSession).RetrieveAsync(outsideContext, Order, hidden.Id, fixture.Token));
            Assert.Equal(BackendFailure.Unavailable, outside.Failure);
            Assert.NotNull(outside.Status);
        }

        await SetPermissions("Warehouse:View", "MasterData:Read");
        var confirm = new PurchasingCommand(Order, Confirm, fixture.Warehouse, Revision(order));
        var denied = await Assert.ThrowsAsync<BackendException>(() => documents.SendAsync(context, confirm, fixture.Token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);
        Assert.NotNull(denied.Status);
        Assert.Null(operatorSession.Context);
        context = await operatorSession.SignInAsync(actor.Username, actor.Password, fixture.Token);
        Assert.False(context.HasPermission("Warehouse:Confirm"));
        Assert.Equal(order.Revision, (await fixture.Detail(Order, order.Id)).Entity!.Revision);

        await SetPermissions("Warehouse:View", "Warehouse:Confirm", "MasterData:Read");
        context = await operatorSession.RefreshAsync(full: true, fixture.Token);
        Assert.True(context.HasPermission("Warehouse:Confirm"));
        await fixture.RevokeAsync(grant);
        denied = await Assert.ThrowsAsync<BackendException>(() => documents.SendAsync(context, confirm, fixture.Token));
        Assert.Equal(BackendFailure.Denied, denied.Failure);
        Assert.NotNull(denied.Status);
        Assert.Null(operatorSession.Context);
        context = await operatorSession.SignInAsync(actor.Username, actor.Password, fixture.Token);
        Assert.Empty(context.Warehouses);
        Assert.Empty((await documents.ListAsync(context, Order, null, 0, 25, false, fixture.Token)).Entities!);
        Assert.Equal(order.Revision, (await fixture.Detail(Order, order.Id)).Entity!.Revision);

        await fixture.GrantAsync(actor.UserId);
        context = await operatorSession.RefreshAsync(full: true, fixture.Token);
        Assert.Equal(fixture.Warehouse, Assert.Single(context.Warehouses).Id);
        Assert.Equal((int)PurchaseOrderState.Confirmed, (await documents.SendAsync(context, confirm, fixture.Token)).State);
    }

    private static async Task<string> AssertPostedSnapshotAsync(Trial fixture, PurchaseAcknowledgement posted)
    {
        Assert.Equal((int)PurchaseReceiptState.Posted, posted.State);
        var amount = Assert.Single(posted.Amounts!);
        Assert.Equal(ReceiptLine, amount.LineId);
        Assert.Equal("10.000001", amount.Amount);

        var receipt = await fixture.Detail(Receipt, posted.Id);
        var entity = Assert.IsType<PurchaseDocument>(receipt.Entity);
        Assert.Equal((posted.Id, posted.Revision, posted.State), (entity.Id, entity.Revision, entity.State));
        var line = Assert.Single(receipt.Lines!);
        Assert.Equal(ReceiptLine, line.LineId);
        Assert.Equal("3.000000", line.BaseQuantity);
        Assert.Equal("10.000001", line.AcquisitionAmount);

        var stock = await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker);
        Assert.Equal("3.000000", Cell(stock, "OnHand"));
        Assert.Equal("10.000001", Cell(stock, "Value"));
        var journal = await fixture.Inventory(InventoryInquiry.Transactions, entity.Number);
        Assert.False(journal.HasMore);
        Assert.Equal(entity.Number, Cell(journal, "DocumentNumber"));
        Assert.Equal(fixture.WarehouseName, Cell(journal, "Warehouse"));
        Assert.Equal(fixture.Marker, Cell(journal, "Product"));
        Assert.Equal("3.000000", Cell(journal, "Quantity"));
        Assert.Equal("10.000001", Cell(journal, "Value"));
        string? ledgerId = Cell(journal, "LedgerId");
        Assert.Matches("^[1-9][0-9]*$", ledgerId!);
        return ledgerId!;
    }

    private static async Task Reject(string code, Func<Task<PurchaseAcknowledgement>> send)
    {
        var failure = await Record.ExceptionAsync(send);
        var backend = failure is PurchaseOutcomeUnknownException uncertain ? uncertain.Rejection : failure as BackendException;
        Assert.NotNull(backend);
        Assert.Equal(code, backend.Code);
    }

    private static DocumentRequest Revision(PurchaseAcknowledgement ack) => new(ack.Id, ack.Revision);

    private static string? Cell(WarehouseReport report, string key)
    {
        int index = Array.FindIndex(report.Columns!, column => column.Key == key);
        Assert.True(index >= 0, "The report omitted the " + key + " column.");
        return Assert.Single(report.Rows!).Values![index];
    }

    private static string Required(string name) =>
        Environment.GetEnvironmentVariable("MYWHMS_WF05_TRIAL_" + name) is { Length: > 0 } value
            ? value : throw new InvalidOperationException("Missing WF-05 trial setting " + name);

    private sealed class Trial : IDisposable
    {
        private readonly NativeSession session;
        private readonly PurchasingReads reads;
        private readonly PurchasingMasterApi masters;
        private readonly PurchasingDocuments documents;
        private SessionContext context = null!;
        internal CancellationToken Token { get; }
        internal readonly string Marker = "WF05-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        internal readonly string Date = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        internal string WarehouseName => Marker + " kho";
        internal Uri Endpoint { get; }
        internal SessionContext Context => context;
        internal IClientSession ClientSession => session;
        internal WarehouseDocuments WarehouseApi => new(session);
        internal NativeSession Session => session;
        internal int Warehouse { get; private set; }
        internal int Vendor { get; private set; }
        internal int Product { get; private set; }
        internal int CaseUnit { get; private set; }

        private Trial(CancellationToken token)
        {
            Token = token;
            Endpoint = new Uri(Required("URL"));
            if (Endpoint.Scheme != Uri.UriSchemeHttp || Endpoint.Host != "127.0.0.1" || Required("DISPOSABLE") != "1")
                throw new InvalidOperationException("WF-05 requires an explicitly disposable IPv4 loopback fixture.");
            session = new NativeSession(Endpoint);
            reads = new PurchasingReads(session);
            masters = new PurchasingMasterApi(session, reads);
            documents = new PurchasingDocuments(session);
        }

        internal static async Task<Trial> OpenAsync(CancellationToken token)
        {
            var trial = new Trial(token);
            try
            {
                trial.context = await trial.session.SignInAsync("admin", Required("PASSWORD"), trial.Token);
                trial.Warehouse = await trial.Create(MasterDefinitions.Warehouse, trial.WarehouseName);
                trial.context = await trial.session.RefreshAsync(full: true, trial.Token);
                int unit = await trial.Create(MasterDefinitions.UnitMeasure, trial.Marker + " cái");
                trial.CaseUnit = await trial.Create(MasterDefinitions.UnitMeasure, trial.Marker + " thùng");
                int group = await trial.Create(MasterDefinitions.ProductGroup, trial.Marker);
                trial.Product = await trial.Create(MasterDefinitions.Product, trial.Marker, ("BaseUnitMeasureId", unit),
                    ("ProductGroupId", group), ("Physical", true), ("UnitPriceText", "10.000001"));
                await trial.Save(MasterDefinitions.Conversion, ("ProductId", trial.Product),
                    ("UnitMeasureId", trial.CaseUnit), ("FactorText", "3.000000000"));
                int category = await trial.Create(MasterDefinitions.VendorCategory, trial.Marker);
                int vendorGroup = await trial.Create(MasterDefinitions.VendorGroup, trial.Marker);
                trial.Vendor = await trial.Create(MasterDefinitions.Vendor, trial.Marker, ("VendorCategoryId", category),
                    ("VendorGroupId", vendorGroup), ("Street", "1 Main"), ("City", "Hà Nội"), ("State", "Hà Nội"),
                    ("ZipCode", "10000"), ("PhoneNumber", "0101234567"), ("EmailAddress", "wf05@example.test"));
                return trial;
            }
            catch
            {
                trial.Dispose();
                throw;
            }
        }

        internal Task<int> Create(MasterDefinition definition, string name, params (string Key, object Value)[] fields) =>
            Save(definition, fields.Append(("Name", name)).ToArray());

        private Task<int> Save(MasterDefinition definition, params (string Key, object Value)[] fields) =>
            masters.SaveAsync(context, definition, new MasterChange(null,
                fields.ToDictionary(field => field.Key, field => (object?)field.Value)), Token);

        private const string Grants = "Services/WarehouseSecurity/UserWarehouseGrant/";

        internal async Task<(string Username, string Password, int UserId, int RoleId)> CreateOperatorAsync(
            params string[] permissions)
        {
            const string administration = "Services/Administration/";
            string username = Marker.ToLowerInvariant();
            string password = "WF05!" + Guid.NewGuid().ToString("N");
            var user = await Admin(administration + "User/Create", new
            {
                Entity = new
                {
                    Username = username, DisplayName = Marker, Email = username + "@example.test",
                    Password = password, PasswordConfirm = password
                }
            });
            var role = await Admin(administration + "Role/Create", new { Entity = new { RoleName = Marker } });
            await Admin(administration + "RolePermission/Update", new { RoleID = role.EntityId, Permissions = permissions });
            await Admin(administration + "UserRole/Update", new { UserID = user.EntityId, Roles = new[] { role.EntityId } });
            return (username, password, user.EntityId, role.EntityId);
        }

        internal async Task<int> GrantAsync(int userId, int? warehouse = null) =>
            (await Admin(Grants + "Create",
                new { Entity = new { UserId = userId, WarehouseId = warehouse ?? Warehouse, AllWarehouses = false } })).EntityId;

        internal Task RevokeAsync(int grantId) => Admin(Grants + "Delete", new { EntityId = grantId });

        internal async Task<RoleOrGrant> Admin(string route, object body)
        {
            var result = await session.WriteAsync(context,
                (transport, account) => transport.JsonAsync<RoleOrGrant>(route, account, body, _ => true, Token));
            if (route.EndsWith("/Create", StringComparison.Ordinal)) Assert.True(result.EntityId > 0);
            return result;
        }

        internal async Task RefreshAsync() => context = await session.RefreshAsync(full: true, Token);

        internal Task<PurchaseAcknowledgement> Send(PurchaseKind kind, PurchaseAction action, DocumentRequest request) =>
            documents.SendAsync(context, new PurchasingCommand(kind, action, Warehouse, request), Token);

        internal Task<PurchaseAcknowledgement> NewOrder(int? warehouse = null) =>
            documents.SendAsync(context, new PurchasingCommand(Order, PurchaseAction.Create, warehouse ?? Warehouse,
                new OrderSave(null, null, warehouse ?? Warehouse, Vendor, Date, null,
                    [new OrderLineInput(OrderLine, Product, CaseUnit, "4.000000", "10.000001")])), Token);

        internal Task<PurchaseAcknowledgement> NewReceipt(PurchaseAcknowledgement order, string quantity = "1.000000") =>
            Send(Receipt, PurchaseAction.Create, new ReceiptSave(null, null, order.Id, Date,
                [new ReceiptLineInput(ReceiptLine, OrderLine, CaseUnit, quantity)]));

        internal async Task<PurchaseAcknowledgement> ConfirmReceipt(PurchaseAcknowledgement order, string quantity = "1.000000") =>
            await Send(Receipt, Confirm, Revision(await NewReceipt(order, quantity)));

        internal Task<PurchaseDetail> Detail(PurchaseKind kind, string id) => documents.RetrieveAsync(context, kind, id, Token);

        internal Task<PurchaseList> List(PurchaseKind kind, string search, bool confirmedOrders = false) =>
            documents.ListAsync(context, kind, search, 0, 25, confirmedOrders, Token);

        internal Task<MasterRow> Master(MasterDefinition definition, int id) =>
            masters.RetrieveAsync(context, definition, id, Token);

        internal Task<LookupPage> Lookup(MasterDefinition definition, string search) =>
            masters.LookupAsync(context, definition, search, 0, 25, Token);

        internal Task<int> UpdateMaster(MasterDefinition definition, int id, string description) =>
            masters.SaveAsync(context, definition, new MasterChange(id,
                new System.Collections.Generic.Dictionary<string, object?> { ["Description"] = description }), Token);

        internal Task<bool> DeleteMaster(MasterDefinition definition, int id) =>
            masters.DeleteAsync(context, definition, id, Token);

        internal Task<BackendFile> ExportMaster(MasterDefinition definition, string search) =>
            masters.ExportAsync(context, definition, search, Token);

        internal Task<WarehouseReport> Inventory(InventoryInquiry inquiry, string? search = null) =>
            reads.ReadInventoryAsync(context, inquiry, Warehouse, search, null, null, 0, 25, Token);

        internal PurchasingCommand StockOperation(PurchaseAction action, PurchaseAcknowledgement receipt, string? reason) =>
            new(Receipt, action, Warehouse, new StockRequest(receipt.Id, receipt.Revision, Guid.NewGuid(), reason), [ReceiptLine]);

        internal Task<PurchaseAcknowledgement> DispatchAsync(PurchasingCommand operation) =>
            documents.SendAsync(context, operation, Token);

        internal Task<string> InspectAsync(PurchasingCommand operation) => documents.InspectAsync(context, operation, Token);

        internal Task<PurchaseAcknowledgement> Post(PurchaseAcknowledgement receipt) =>
            DispatchAsync(StockOperation(PurchaseAction.Post, receipt, null));

        internal Task<PurchaseAcknowledgement> Reverse(PurchaseAcknowledgement receipt) =>
            DispatchAsync(StockOperation(PurchaseAction.Reverse, receipt, "Đảo thử nghiệm WF-05"));

        public void Dispose() => session.Dispose();
    }

    private sealed class RoleOrGrant
    {
        public int EntityId { get; set; }
    }
}
