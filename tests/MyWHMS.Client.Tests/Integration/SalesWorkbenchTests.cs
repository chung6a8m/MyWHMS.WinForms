using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Navigator;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.Client.Tests.Integration.PurchasingDocumentWorkbenchTests;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class SalesWorkbenchTests
{
    [Fact]
    public void SalesTabsShowAllocationAndRefreshStockAfterClosingTheOrder()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, HttpFixture.Json(PurchasingDocumentTests.Context,
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            var sales = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("SalesMenu"));
            Assert.Contains(sales.Nodes.Cast<TreeNode>(), node => (string)node.Tag == "Customer");
            async Task<KryptonPage> Open(string key, string route, string detail, string? source = null)
            {
                using var json = JsonDocument.Parse(detail);
                var entity = json.RootElement.GetProperty("Entity").GetRawText();
                var list = http.Reply(HttpFixture.Json($$"""{"Entities":[{{entity}}],"TotalCount":1}"""));
                tree.SelectedNode = sales.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == key);
                PressEnter(tree);
                var listing = tabs.SelectedPage!;
                Assert.EndsWith(route + "/List", (await list).Line);
                var rows = Find<KryptonListView>(listing, "purchaseResults");
                await UntilAsync(() => rows.Enabled && rows.Items.Count == 1);
                rows.Items[0].Selected = true;
                var retrieve = http.Reply(HttpFixture.Json(detail));
                var sourceRead = source == null ? null : http.Reply(HttpFixture.Json(source));
                Find<KryptonButton>(listing, "PurchaseOpen").PerformClick();
                var editor = tabs.SelectedPage!;
                Assert.EndsWith(route + "/Retrieve", (await retrieve).Line);
                if (sourceRead != null) Assert.EndsWith("/Sales/SalesOrder/Retrieve", (await sourceRead).Line);
                return editor;
            }

            var confirmedOrder = SalesDocumentTests.Order
                .Replace("\"ReservedQuantity\":\"0.000000\"", "\"ReservedQuantity\":\"2.000000\"")
                .Replace("\"ReleasedQuantity\":\"1.000000\"", "\"ReleasedQuantity\":\"0.000000\"")
                .Replace("\"UnfulfilledQuantity\":\"1.000000\"", "\"UnfulfilledQuantity\":\"2.000000\"");
            var order = await Open("SalesOrderList", "/Sales/SalesOrder", confirmedOrder);
            var orderGrid = Find<PurchaseLinesGrid>(order, "purchaseLines");
            await UntilAsync(() => orderGrid.Rows.Count == 1);
            var orderLine = orderGrid.Rows[0];
            Assert.Equal("2,000000", orderLine.Cells["ReservedQuantity"].Value);
            Assert.Equal("1,000000", orderLine.Cells["DeliveredQuantity"].Value);
            Assert.Equal("0,000000", orderLine.Cells["ReleasedQuantity"].Value);

            var draft = SalesDocumentTests.Delivery.Replace("\"State\":2", "\"State\":1");
            var delivery = await Open("SalesDeliveryList", "/Sales/SalesDelivery", draft, confirmedOrder);
            Assert.NotSame(order, delivery);
            var grid = Find<PurchaseLinesGrid>(delivery, "purchaseLines");
            await UntilAsync(() => grid.Rows.Count == 1 && !grid.ReadOnly);
            grid.CurrentCell = grid.Rows[0].Cells[PurchaseLinesGrid.Source];
            grid.Focus();
            Assert.True(grid.BeginEdit(true));
            var popup = Assert.Single(grid.Controls.OfType<KryptonListBox>());
            await UntilAsync(() => popup.Visible && popup.Items.Count == 1);
            Assert.Contains("9007199254740995", popup.Items[0].ToString());
            Assert.True(grid.HandleKey(Keys.Down));
            Assert.True(grid.HandleKey(Keys.Enter));
            var line = Assert.IsType<PurchaseDraftLine>(grid.Rows[0].Tag);
            Assert.Equal("1", line.Id);
            Assert.Equal("9007199254740995", line.SourceId);
            Assert.False(Assert.IsType<PageSession>(delivery.Tag).IsDirty);

            tabs.SelectedPage = tabs.Pages.Cast<KryptonPage>().Single(page => page.Tag is PageSession { Kind: "SalesOrderList" });
            button("Close").PerformClick();
            var purchasing = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("PurchaseMenu"));
            tree.SelectedNode = purchasing.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "PurchaseInventory");
            const string stock = """
                {"Columns":[{"Key":"Reserved","Title":"Đang giữ chỗ","Format":"Quantity"}],
                "Rows":[{"Values":["2.000000"]}],"Currency":"VND","DisplayDecimals":0,"HasMore":false}
                """;
            _ = http.Reply(HttpFixture.Json(stock));
            PressEnter(tree);
            var inventoryPage = tabs.SelectedPage!;
            var inventory = Find<KryptonListView>(inventoryPage, "purchaseResults");
            await UntilAsync(() => inventory.Items.Count == 1);
            Assert.Equal("2,000000", inventory.Items[0].Text);

            tabs.SelectedPage = order;
            var close = Find<KryptonButton>(order, "SalesActionClose");
            await UntilAsync(() => close.Enabled);
            var written = http.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"5","State":3}"""));
            _ = http.Reply(HttpFixture.Json(confirmedOrder.Replace("\"State\":2", "\"State\":3")
                .Replace("\"Revision\":\"4\"", "\"Revision\":\"5\"")
                .Replace("\"ReservedQuantity\":\"2.000000\"", "\"ReservedQuantity\":\"0.000000\"")
                .Replace("\"ReleasedQuantity\":\"0.000000\"", "\"ReleasedQuantity\":\"2.000000\"")));
            var refreshed = http.Reply(HttpFixture.Json(stock.Replace("2.000000", "0.000000")));
            FirstFlowTests.WithDialog(() => close.PerformClick(), form => form.Text == T("SalesOrderEditor"), dialog =>
            {
                dialog.DialogResult = DialogResult.Yes;
                return Task.CompletedTask;
            });
            Assert.EndsWith("/Sales/SalesOrder/Close", (await written).Line);
            Assert.EndsWith("/Reports/WarehouseReport/List", (await refreshed).Line);
            await UntilAsync(() => inventory.Items.Count == 1 && inventory.Items[0].Text == "0,000000");
        }, server: http.Address);
    }
}
