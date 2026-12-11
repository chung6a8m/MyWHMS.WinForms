using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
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
public sealed class WarehouseWorkbenchTests
{
    [Fact]
    public void CountWorkbenchRetainsAnUncommittedGridEditDuringSameAccountRefresh()
    {
        using var http = new HttpFixture();
        const string csrf = "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n";
        NativeSessionTests.Login(http, HttpFixture.Json(PurchasingDocumentTests.Context, headers: csrf));
        const string row = """
            {"Id":"9007199254740993","Revision":"1","Number":"CT-01","WarehouseId":2,"WarehouseName":"Kho Hà Nội",
            "DocumentDate":"2026-12-11","State":1,"HasVariance":false}
            """;
        const string line = """
            {"LineId":"1","ProductId":9,"ProductName":"Cáp","UnitMeasureId":5,"UnitName":"Mét","CountedQuantity":"2.000000"}
            """;
        string detail = $$"""{"Entity":{{row}},"Lines":[{{line}}]}""";
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            var warehouse = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("WarehouseMenu"));
            tree.SelectedNode = warehouse.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "StockCountList");
            _ = http.Reply(HttpFixture.Json($$"""{"Entities":[{{row}}],"TotalCount":1}"""));
            PressEnter(tree);
            var listing = tabs.SelectedPage!;
            var rows = Find<KryptonListView>(listing, "warehouseResults");
            await UntilAsync(() => rows.Items.Count == 1);
            rows.Items[0].Selected = true;
            _ = http.Reply(HttpFixture.Json(detail));
            Find<KryptonButton>(listing, "PurchaseOpen").PerformClick();
            var editor = tabs.SelectedPage!;
            var page = Assert.IsType<PageSession>(editor.Tag);
            var grid = Find<WarehouseLinesGrid>(editor, "warehouseLines");
            await UntilAsync(() => grid.Rows.Count == 1 && !grid.ReadOnly);
            tabs.SelectedPage = listing;
            button("Close").PerformClick();
            await UntilAsync(() => listing.IsDisposed);
            tabs.SelectedPage = editor;
            grid.CurrentCell = grid.Rows[0].Cells["Product"];
            grid.Focus();
            var product = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":9,"Name":"Cáp","Number":"CAB","BaseUnitMeasureId":5}],"TotalCount":1}
                """));
            Assert.True(grid.BeginEdit(true));
            using (var request = JsonDocument.Parse((await product).Body))
                Assert.True(request.RootElement.GetProperty("EqualityFilter").GetProperty("Physical").GetBoolean());
            var popup = Assert.Single(grid.Controls.OfType<KryptonListBox>());
            await UntilAsync(() => popup.Items.Count == 1);
            grid.CancelEdit();
            grid.CurrentCell = grid.Rows[0].Cells["Quantity"];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl!.Text = "0,000001";
            Assert.True(page.IsDirty);

            _ = http.Reply(HttpFixture.Json(PurchasingDocumentTests.Context, headers: csrf));
            var refreshed = http.Reply(HttpFixture.Json(detail));
            FirstFlowTests.WithDialog(() => button("SessionTitle").PerformClick(), form => form is SessionDialog, async dialog =>
            {
                Find<KryptonButton>(dialog, "sessionRefresh").PerformClick();
                Assert.EndsWith("/StockCounts/StockCount/Retrieve", (await refreshed).Line);
                await UntilAsync(() => !page.Blocked && !grid.ReadOnly);
            });
            Assert.True(page.IsDirty);
            var written = http.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"2","State":1}"""));
            _ = http.Reply(HttpFixture.Json(detail.Replace("\"Revision\":\"1\"", "\"Revision\":\"2\"")
                .Replace("2.000000", "0.000001")));
            Find<KryptonButton>(editor, "Save").PerformClick();
            var wire = await written;
            Assert.EndsWith("/StockCounts/StockCount/Update", wire.Line);
            using var json = JsonDocument.Parse(wire.Body);
            Assert.Equal("0.000001", json.RootElement.GetProperty("Lines")[0].GetProperty("CountedQuantity").GetString());
            await UntilAsync(() => !page.IsDirty && !page.Blocked);
            Assert.Equal("0,000001", grid.Rows[0].Cells["Quantity"].Value);
        }, server: http.Address);
    }
}
