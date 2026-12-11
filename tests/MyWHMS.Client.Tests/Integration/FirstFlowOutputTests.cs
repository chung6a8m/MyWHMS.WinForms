using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Navigator;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.WinForms.Integration.PurchaseKind;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Integration;

public sealed partial class FirstFlowTests
{
    [Fact(Timeout = 90000)]
    public async Task ReportExcelAndAttachmentsUseTheSameAuthorizedDocumentScope()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        int otherWarehouse = await fixture.Create(MasterDefinitions.Warehouse, fixture.Marker + " ngoài phạm vi");
        await fixture.RefreshAsync();
        var saved = await fixture.Send(Order, PurchaseAction.Confirm, Revision(await fixture.NewOrder()));
        var outside = await fixture.NewOrder(otherWarehouse);
        var order = (await fixture.Detail(Order, saved.Id)).Entity!;
        var hidden = (await fixture.Detail(Order, outside.Id)).Entity!;
        var user = await fixture.CreateOperatorAsync("Warehouse:View", "Warehouse:Update", "Warehouse:Delete");
        await fixture.GrantAsync(user.UserId);
        using var session = new NativeSession(fixture.Endpoint);
        var reader = await session.SignInAsync(user.Username, user.Password, fixture.Token);
        var reports = new PurchasingReads(session);
        var docs = new DocumentExports(session);
        var attachments = new AttachmentsApi(session, reports);

        var report = await reports.ReadInventoryAsync(reader, InventoryInquiry.Purchasing, fixture.Warehouse,
            order.Number, order.Date, order.Date, 0, 25, fixture.Token);
        Assert.Contains(order.Number, Assert.Single(report.Rows!).Values!);
        var dashboard = await reports.ReadDashboardAsync(reader, null, null, order.Date, order.Date, fixture.Token);
        Assert.Equal(fixture.Warehouse, Assert.Single(dashboard.Warehouses!).WarehouseId);
        Assert.Empty((await reports.ReadInventoryAsync(reader, InventoryInquiry.Sales, fixture.Warehouse,
            order.Number, order.Date, order.Date, 0, 25, fixture.Token)).Rows!);
        Assert.Equal(BackendFailure.Denied, (await Assert.ThrowsAsync<BackendException>(() =>
            reports.ExportReportAsync(reader, InventoryInquiry.Purchasing, fixture.Warehouse,
                order.Number, order.Date, order.Date, fixture.Token))).Failure);
        Assert.Equal(BackendFailure.Denied, (await Assert.ThrowsAsync<BackendException>(() =>
            docs.DetailAsync(reader, Order, order, fixture.Token))).Failure);

        await fixture.Admin("Services/Administration/RolePermission/Update", new
        {
            RoleID = user.RoleId,
            Permissions = new[] { "Warehouse:View", "Warehouse:Update", "Warehouse:Delete", "Warehouse:Export" }
        });
        var exporter = await session.RefreshAsync(true, fixture.Token);
        var reportFile = await reports.ExportReportAsync(exporter, InventoryInquiry.Purchasing, fixture.Warehouse,
            order.Number, order.Date, order.Date, fixture.Token);
        var workbook = WorkbookText(reportFile);
        Assert.Contains(order.Number, workbook);
        Assert.DoesNotContain(hidden.Number, workbook);
        Assert.Contains("40.000004", workbook);
        var printed = WorkbookPrint.ReadLines(reportFile, fixture.Token);
        Assert.Contains(printed, line => line.EndsWith("40.000004", StringComparison.Ordinal));
        Assert.Contains(printed, line => line.EndsWith(order.Number, StringComparison.Ordinal));
        Assert.Contains("10.000001", WorkbookText(await docs.DetailAsync(exporter, Order, order, fixture.Token)));
        Assert.Contains(order.Number, WorkbookText(await docs.ListAsync(exporter, Order, order.Number, fixture.Token)));
        Assert.Equal(BackendFailure.Denied, (await Assert.ThrowsAsync<BackendException>(() =>
            docs.DetailAsync(exporter, Order, hidden, fixture.Token))).Failure);

        var owners = await attachments.OwnersAsync(exporter, AttachmentOwnerKind.PurchaseOrder, null, 0, 25, fixture.Token);
        Assert.Equal(saved.Id, Assert.Single(owners.Owners!).Id);
        var key = new AttachmentKindAndId(AttachmentOwnerKind.PurchaseOrder, saved.Id);
        var empty = await attachments.ListAsync(exporter, key.Kind, key.Id, fixture.Token);
        Assert.Empty(empty.Files!);
        byte[] png = FixturePng();
        var uploaded = await attachments.UploadAsync(exporter, key, empty, "image-00001.png", png, fixture.Token);
        var fileList = await attachments.ListAsync(exporter, key.Kind, key.Id, fixture.Token);
        var entry = Assert.Single(fileList.Files!);
        Assert.Equal(uploaded.Id, entry.Id);
        Assert.Equal("image-00001.png", entry.Name);
        Assert.Equal(png, (await attachments.DownloadAsync(exporter, fileList, entry, fixture.Token)).Content);
        await attachments.RemoveAsync(exporter, fileList, entry, fixture.Token);
        Assert.Empty((await attachments.ListAsync(exporter, key.Kind, key.Id, fixture.Token)).Files!);
        Assert.Equal(BackendFailure.Unavailable, (await Assert.ThrowsAsync<BackendException>(() =>
            attachments.ListAsync(exporter, key.Kind, outside.Id, fixture.Token))).Failure);
        Assert.Null(session.Context);

        int tax = await fixture.Create(MasterDefinitions.Tax, fixture.Marker + " Thuế", ("PercentageText", "0.125001"));
        Assert.Contains("0.125001", WorkbookText(await fixture.ExportMaster(MasterDefinitions.Tax, fixture.Marker)));
        Assert.False(await fixture.DeleteMaster(MasterDefinitions.Tax, tax));
    }

    private static byte[] FixturePng()
    {
        using var image = new System.Drawing.Bitmap(2, 2);
        image.SetPixel(0, 0, System.Drawing.Color.Navy);
        using var stream = new System.IO.MemoryStream();
        image.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        return stream.ToArray();
    }

    [Fact(Timeout = 90000)]
    public async Task PersonalAndAdministrativeActionsHonorOwnershipAndNativeRequestTypes()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var admin = fixture.Session.Context!;
        var masters = new PurchasingMasterApi(fixture.Session, new PurchasingReads(fixture.Session));
        var access = new AccessAssignments(fixture.Session, masters);
        var actor = await fixture.CreateOperatorAsync("Warehouse:View");
        var user = await masters.RetrieveAsync(admin, MasterDefinitions.User, actor.UserId, fixture.Token);
        Assert.Equal(actor.Username, user.Username);
        var role = await masters.RetrieveAsync(admin, MasterDefinitions.Role, actor.RoleId, fixture.Token);
        Assert.Equal(actor.RoleId, role.Id);
        var grantFields = new Dictionary<string, object?>
        {
            ["UserId"] = actor.UserId, ["WarehouseId"] = fixture.Warehouse, ["AllWarehouses"] = false
        };
        int grant = await masters.SaveAsync(admin, MasterDefinitions.WarehouseGrant, new MasterChange(null, grantFields), fixture.Token);
        Assert.Equal(fixture.Warehouse, (await masters.RetrieveAsync(admin, MasterDefinitions.WarehouseGrant, grant, fixture.Token)).WarehouseId);
        Assert.Contains((await masters.ListAsync(admin, MasterDefinitions.WarehouseGrant, actor.Username, 0, 25, fixture.Token)).Items,
            item => item.Id == grant);
        var roles = await access.BrowseAsync(admin, AssignmentKind.UserRole, actor.UserId, fixture.Token);
        Assert.Contains(actor.RoleId.ToString(System.Globalization.CultureInfo.InvariantCulture), roles.Current.Keys);
        var rolePermissions = await access.BrowseAsync(admin, AssignmentKind.RolePermission, actor.RoleId, fixture.Token);
        Assert.True(rolePermissions.Current["Warehouse:View"]);
        Assert.Contains("Warehouse:Export", rolePermissions.Labels.Keys);
        var overrides = await access.BrowseAsync(admin, AssignmentKind.UserPermission, actor.UserId, fixture.Token);
        Assert.Contains("Warehouse:View", overrides.Inherited);
        var changed = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase) { ["Warehouse:Export"] = false };
        await access.SaveAsync(admin, AssignmentKind.UserPermission, actor.UserId, overrides.Current, changed, fixture.Token);
        var current = await access.ReadAsync(admin, AssignmentKind.UserPermission, actor.UserId, fixture.Token);
        Assert.False(current["Warehouse:Export"]);
        Assert.Equal(BackendFailure.Conflict, (await Assert.ThrowsAsync<BackendException>(() =>
            access.SaveAsync(admin, AssignmentKind.UserPermission, actor.UserId, overrides.Current, changed, fixture.Token))).Failure);

        var locales = new LocalizationAdmin(fixture.Session);
        string languageCode = "zz-WF";
        await locales.SaveLanguageAsync(admin, languageCode, "Thử nghiệm WinForms", true, fixture.Token);
        Assert.Equal("Thử nghiệm WinForms", Assert.Single(await locales.LanguagesAsync(admin, fixture.Token),
            row => row.LanguageId == languageCode).LanguageName);
        Assert.NotEmpty(await locales.LoadAsync(admin, languageCode, fixture.Token));
        await locales.DeleteLanguageAsync(admin, languageCode, fixture.Token);

        using var same = new NativeSession(fixture.Endpoint);
        var owner = await same.SignInAsync(actor.Username, actor.Password, fixture.Token);
        var personal = new PersonalApi(same);
        Assert.Equal(fixture.Warehouse, Assert.Single(owner.Warehouses).Id);
        var profile = await personal.UpdateProfileAsync(owner, new ProfileInput(" An ", " Đặng ", " Công ty 001 "), fixture.Token);
        Assert.Equal(("An", "Đặng", "Công ty 001"), (profile.FirstName, profile.LastName, profile.CompanyLabel));
        Assert.Contains("Công ty 001", WorkbookText(await personal.ExportProfileAsync(owner, fixture.Token)));
        byte[] image = FixturePng();
        await personal.UploadAvatarAsync(owner, "avatar.png", image, fixture.Token);
        Assert.True((await personal.ProfileAsync(owner, fixture.Token)).HasAvatar);
        Assert.Equal(image, (await personal.AvatarAsync(owner, fixture.Token)).Content);

        var saved = await personal.SaveTodoAsync(owner, new TodoInput(null, null, "Kiểm kho 0001", "Dòng 1\nDòng 2",
            [new TodoItem { Name = "Kiện 0003", Completed = true }]), fixture.Token);
        Assert.Equal("1", saved.Revision);
        var todo = await personal.TodoAsync(owner, saved.Id, fixture.Token);
        Assert.True(Assert.Single(todo.Items!).Completed);
        Assert.Contains("Kiện 0003", WorkbookText(await personal.ExportTodoAsync(owner, saved.Id, fixture.Token)));
        var otherAccount = new PersonalApi(fixture.Session);
        Assert.Equal(BackendFailure.Unavailable, (await Assert.ThrowsAsync<BackendException>(() =>
            otherAccount.TodoAsync(admin, saved.Id, fixture.Token))).Failure);
        var update = new TodoInput(saved.Id, saved.Revision, "Đã kiểm kho 0001", null,
            [new TodoItem { Name = "Kiện 0003", Completed = true }]);
        var receipt = await personal.SaveTodoAsync(owner, update, fixture.Token);
        Assert.Equal("2", receipt.Revision);
        Assert.Equal(BackendFailure.Conflict, (await Assert.ThrowsAsync<BackendException>(() =>
            personal.SaveTodoAsync(owner, update, fixture.Token))).Failure);
        await personal.DeleteTodoAsync(owner, saved.Id, receipt.Revision, fixture.Token);
        Assert.Empty((await personal.ListTodosAsync(owner, 0, 25, fixture.Token)).Entities!);
        Assert.False(await masters.DeleteAsync(admin, MasterDefinitions.WarehouseGrant, grant, fixture.Token));
        Assert.Empty((await same.RefreshAsync(true, fixture.Token)).Warehouses);
    }

    [Fact(Timeout = 90000)]
    public async Task WorkbenchExposesScopedOutputAndSavesPersonalTodo()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var actor = await fixture.CreateOperatorAsync("Warehouse:View");
        await fixture.GrantAsync(actor.UserId);
        var saved = await fixture.NewOrder();
        string number = (await fixture.Detail(Order, saved.Id)).Entity!.Number;
        ShellTests.RunShellAsync(async (shell, _, tabs, ribbon) =>
        {
            SessionDialogAction(ribbon, "sessionSignIn", expectedWarehouses: 1, (dialog, action) =>
            {
                Find<KryptonTextBox>(dialog, "sessionUsername").Text = actor.Username;
                Find<KryptonTextBox>(dialog, "sessionPassword").Text = actor.Password;
                action.PerformClick();
            });
            var tree = Find<KryptonTreeView>(shell, "navigationTree");
            KryptonPage Navigate(string group, string key)
            {
                var root = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T(group));
                tree.SelectedNode = root.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == key);
                PressEnter(tree);
                return tabs.SelectedPage!;
            }
            var report = Navigate("PurchaseMenu", "PurchaseInventory");
            var search = Find<KryptonButton>(report, "Search");
            await UntilAsync(() => search.Enabled);
            var modes = Find<KryptonComboBox>(report, "inventoryReport");
            modes.SelectedIndex = modes.Items.Cast<object>().ToList().FindIndex(item => item.ToString() == T("PurchaseReportDashboard"));
            Assert.True(modes.SelectedIndex >= 0);
            search.PerformClick();
            var rows = Find<KryptonListView>(report, "purchaseResults");
            await UntilAsync(() => rows.Items.Count == 1 && rows.Items[0].Text == fixture.WarehouseName);
            Assert.False(Find<KryptonButton>(report, "MasterExport").Visible);

            var attachments = Navigate("WarehouseMenu", "Attachments");
            var owners = Find<KryptonListView>(attachments, "attachmentOwners");
            await UntilAsync(() => owners.Items.Count == 1 && owners.Enabled);
            Assert.Equal(number, owners.Items[0].Text);
            owners.Items[0].Selected = true;
            Find<KryptonButton>(attachments, "PurchaseOpen").PerformClick();
            await UntilAsync(() => owners.Enabled);
            Assert.False(Find<KryptonButton>(attachments, "OutputUpload").Enabled);

            var todo = Navigate("SupportMenu", "PersonalTodo");
            var todoPage = Assert.IsType<PageSession>(todo.Tag);
            var create = Find<KryptonButton>(todo, "New");
            await UntilAsync(() => create.Enabled);
            create.PerformClick();
            Find<KryptonTextBox>(todo, "todoTitle").Text = "Việc WF-09 0004";
            Assert.True(todoPage.IsDirty);
            Find<KryptonButton>(todo, "Save").PerformClick();
            await UntilAsync(() => !todoPage.IsDirty && !todoPage.Blocked);
        }, server: fixture.Endpoint);
        using var session = new NativeSession(fixture.Endpoint);
        var owner = await session.SignInAsync(actor.Username, actor.Password, fixture.Token);
        var todos = await new PersonalApi(session).ListTodosAsync(owner, 0, 25, fixture.Token);
        Assert.Equal("Việc WF-09 0004", Assert.Single(todos.Entities!).Name);
    }
}
