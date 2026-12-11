using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.Client.Tests.Integration.PurchasingDocumentTests;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class PurchasingDocumentWorkbenchTests
{
    [Fact]
    public void WorkbenchCommitsAuthorizedInlineLookupAndKeepsTheOtherOrderIndependent()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, HttpFixture.Json(Context,
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            var navigation = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("PurchaseMenu"));
            tree.SelectedNode = navigation.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "PurchaseOrderList");
            string secondRow = OrderRow.Replace("9007199254740993", "9007199254740994").Replace("PO-01", "PO-02");
            string rows = $$"""{"Entities":[{{OrderRow}},{{secondRow}}],"TotalCount":2}""";
            _ = http.Reply(HttpFixture.Json(rows));
            PressEnter(tree);
            var listing = tabs.SelectedPage!;
            var results = Find<KryptonListView>(listing, "purchaseResults");
            await UntilAsync(() => results.Items.Count == 2);
            var open = Find<KryptonButton>(listing, "PurchaseOpen");
            _ = http.Reply(HttpFixture.Json(Detail()));
            results.Items[0].Selected = true;
            open.PerformClick();
            var first = tabs.SelectedPage!;
            var grid = Find<PurchaseLinesGrid>(first, "purchaseLines");
            await UntilAsync(() => grid.Rows.Count == 1 && !grid.ReadOnly);

            var lookup = http.Reply(HttpFixture.Json("""{"Entities":[{"Id":501,"Name":"Ống đồng","BaseUnitMeasureId":5}],"TotalCount":1}"""));
            grid.CurrentCell = grid.Rows[0].Cells[PurchaseLinesGrid.Product];
            grid.Focus();
            Assert.True(grid.BeginEdit(true));
            Assert.EndsWith("/Product/List", (await lookup).Line);
            var popup = Assert.Single(grid.Controls.OfType<KryptonListBox>());
            await UntilAsync(() => popup.Visible && popup.Items.Count == 1);
            Assert.True(grid.HandleKey(Keys.Down));
            Assert.True(grid.HandleKey(Keys.Enter));
            var firstLine = Assert.IsType<PurchaseDraftLine>(grid.Rows[0].Tag);
            Assert.Equal(501, firstLine.ProductId);
            Assert.Equal("9007199254740995", firstLine.Id);

            tabs.SelectedPage = listing;
            _ = http.Reply(HttpFixture.Json(Detail(secondRow)));
            results.Items[1].Selected = true;
            open.PerformClick();
            var second = tabs.SelectedPage!;
            var secondGrid = Find<PurchaseLinesGrid>(second, "purchaseLines");
            await UntilAsync(() => secondGrid.Rows.Count == 1);
            Assert.Equal(9, Assert.IsType<PurchaseDraftLine>(secondGrid.Rows[0].Tag).ProductId);
            Assert.Equal(501, firstLine.ProductId);
            tabs.SelectedPage = listing;
            results.Items[0].Selected = true;
            open.PerformClick();
            Assert.Same(first, tabs.SelectedPage);

            grid.CurrentCell = grid.Rows[0].Cells["Quantity"];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = "4,";
            button("Save").PerformClick();
            Assert.Equal("4,", grid.EditingControl.Text);
            Assert.True(grid.HandleKey(Keys.Escape));
            Assert.Equal("2,000000", firstLine.Quantity);
            grid.CurrentCell = grid.Rows[0].Cells["Quantity"];
            Assert.True(grid.BeginEdit(true));
            grid.EditingControl.Text = "4,000001";
            Assert.True(grid.HandleKey(Keys.Tab));
            Assert.True(Equals("4,000001", grid.Rows[0].Cells["Quantity"].Value),
                "Tab did not commit the edited text to the quantity cell.");
            Assert.True(firstLine.Quantity == "4,000001",
                "The quantity cell changed but the draft line did not.");

            var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var write = http.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"4","State":1}"""), released.Task);
            string refreshed = Detail(OrderRow.Replace("\"Revision\":\"3\"", "\"Revision\":\"4\""),
                OrderLines.Replace("\"ProductId\":9", "\"ProductId\":501").Replace("2.000000", "4.000001"));
            _ = http.Reply(HttpFixture.Json(refreshed));
            _ = http.Reply(HttpFixture.Json(rows));
            button("Save").PerformClick();
            using var request = JsonDocument.Parse((await write).Body);
            var sent = Assert.Single(request.RootElement.GetProperty("Lines").EnumerateArray());
            Assert.Equal("4.000001", sent.GetProperty("Quantity").GetString());
            Assert.Equal(501, sent.GetProperty("ProductId").GetInt32());
            Assert.Equal("9007199254740995", sent.GetProperty("LineId").GetString());
            button("Close").PerformClick();
            Assert.False(first.IsDisposed);
            released.SetResult(true);
            var session = Assert.IsType<PageSession>(first.Tag);
            await UntilAsync(() => !session.Blocked && !session.IsDirty);
            Assert.Equal(9, Assert.IsType<PurchaseDraftLine>(secondGrid.Rows[0].Tag).ProductId);
        }, server: http.Address);
    }

    private static TControl Find<TControl>(Control page, string name) where TControl : Control =>
        Assert.IsType<TControl>(Assert.Single(page.Controls.Find(name, true)));
}
