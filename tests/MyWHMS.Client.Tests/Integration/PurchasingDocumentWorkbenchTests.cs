using System;
using System.IO;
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
            var session = Assert.IsType<PageSession>(first.Tag);
            Assert.True(session.Blocked);
            UiLanguageSelectionTests.SaveEnglish(shell, button("UiLanguage"));
            Assert.Equal("en-US", File.ReadAllText(Path.Combine(root, "ui-language.txt")));
            Assert.Same(first, tabs.SelectedPage);
            Assert.Same(session, first.Tag);
            Assert.True(session.Blocked);
            button("Close").PerformClick();
            Assert.False(first.IsDisposed);
            released.SetResult(true);
            await UntilAsync(() => !session.Blocked && !session.IsDirty);
            Assert.Equal(9, Assert.IsType<PurchaseDraftLine>(secondGrid.Rows[0].Tag).ProductId);
        }, server: http.Address);
    }

    [Fact]
    public void DelayedCreateAcknowledgementKeepsTheAlreadyOpenOrderCanonical()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, HttpFixture.Json(Context,
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            var navigation = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("PurchaseMenu"));
            tree.SelectedNode = navigation.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "PurchaseOrderList");
            var empty = http.Reply(HttpFixture.Json("""{"Entities":[],"TotalCount":0}"""));
            PressEnter(tree);
            await empty;
            var listing = tabs.SelectedPage!;
            Find<KryptonButton>(listing, "New").PerformClick();
            var draft = tabs.SelectedPage!;
            var warehouse = Find<KryptonComboBox>(draft, "purchaseWarehouse");
            await UntilAsync(() => warehouse.Items.Count == 2 && warehouse.Enabled);
            warehouse.SelectedIndex = 1;
            _ = http.Reply(HttpFixture.Json("""{"Entities":[{"Id":17,"Name":"Nhà cung cấp"}],"TotalCount":1}"""));
            await ChooseVendorAsync(Find<KryptonButton>(draft, "purchaseVendor"));

            var grid = Find<PurchaseLinesGrid>(draft, "purchaseLines");
            _ = http.Reply(HttpFixture.Json("""{"Entities":[{"Id":9,"Name":"Cáp","BaseUnitMeasureId":5}],"TotalCount":1}"""));
            Find<KryptonButton>(draft, "PurchaseAddLine").PerformClick();
            var popup = Assert.Single(grid.Controls.OfType<KryptonListBox>());
            await UntilAsync(() => popup.Visible && popup.Items.Count == 1);
            Assert.True(grid.HandleKey(Keys.Down));
            Assert.True(grid.HandleKey(Keys.Enter));
            void Enter(string column, string value)
            {
                grid.CurrentCell = grid.Rows[0].Cells[column];
                Assert.True(grid.BeginEdit(true));
                grid.EditingControl.Text = value;
                Assert.True(grid.Finish());
            }
            Enter("Quantity", "2,000000");
            Enter("Price", "12,345678");

            const string id = "9007199254740993";
            var released = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var create = http.Reply(HttpFixture.Json($$"""{"Id":"{{id}}","Revision":"1","State":1}"""), released.Task);
            Find<KryptonButton>(draft, "purchaseSave").PerformClick();
            Assert.EndsWith("/PurchaseOrder/Create", (await create).Line);
            tabs.SelectedPage = listing;
            var persisted = OrderRow.Replace("\"Revision\":\"3\"", "\"Revision\":\"1\"");
            string detail = Detail(persisted, OrderLines.Replace("9007199254740995", "1"));
            string result = $$"""{"Entities":[{{persisted}}],"TotalCount":1}""";
            _ = http.Reply(HttpFixture.Json(result));
            Find<KryptonButton>(listing, "Search").PerformClick();
            var records = Find<KryptonListView>(listing, "purchaseResults");
            await UntilAsync(() => records.Enabled && records.Items.Count == 1);
            _ = http.Reply(HttpFixture.Json(detail));
            records.Items[0].Selected = true;
            var open = Find<KryptonButton>(listing, "PurchaseOpen");
            open.PerformClick();
            var canonical = tabs.SelectedPage!;
            var date = Find<KryptonTextBox>(canonical, "PurchaseDate");
            await UntilAsync(() => !date.ReadOnly);
            string savedDate = date.Text;
            date.Text = "12/12/2026";
            Assert.True(Assert.IsType<PageSession>(canonical.Tag).IsDirty);

            _ = http.Reply(HttpFixture.Json(detail));
            _ = http.Reply(HttpFixture.Json(result));
            released.SetResult(true);
            var draftPage = Assert.IsType<PageSession>(draft.Tag);
            await UntilAsync(() => !draftPage.Blocked);
            Assert.Null(draftPage.PurchaseId);
            Assert.Equal(id, draftPage.LinkedPurchaseId);
            Assert.Equal(id, Assert.IsType<PageSession>(canonical.Tag).PurchaseId);
            Assert.Equal("12/12/2026", date.Text);
            Assert.False(draft.IsDisposed);
            Assert.False(canonical.IsDisposed);
            Assert.False(draftPage.CanSave);
            tabs.SelectedPage = draft;
            Find<KryptonButton>(draft, "PurchaseOpenCanonical").PerformClick();
            Assert.Same(canonical, tabs.SelectedPage);

            tabs.SelectedPage = listing;
            await UntilAsync(() => records.Enabled);
            records.Items[0].Selected = true;
            open.PerformClick();
            Assert.Same(canonical, tabs.SelectedPage);
            Assert.Equal("12/12/2026", date.Text);
            var revalidate = http.Reply(HttpFixture.Json(detail));
            Find<KryptonButton>(canonical, "purchaseRefresh").PerformClick();
            Assert.EndsWith("/PurchaseOrder/Retrieve", (await revalidate).Line);
            var canonicalPage = Assert.IsType<PageSession>(canonical.Tag);
            await UntilAsync(() => canonicalPage.CanSave);
            Assert.Equal("12/12/2026", date.Text);
            date.Text = savedDate;
            button("Close").PerformClick();
            await UntilAsync(() => canonical.IsDisposed);
            tabs.SelectedPage = listing;
            open.PerformClick();
            Assert.Same(draft, tabs.SelectedPage);
            Assert.Equal(id, draftPage.PurchaseId);
            Assert.Null(draftPage.LinkedPurchaseId);
        }, server: http.Address);
    }

    private static async Task ChooseVendorAsync(KryptonButton button)
    {
        Exception? failure = null;
        using var timer = new Timer { Interval = 25 };
        timer.Tick += async (_, _) =>
        {
            if (Application.OpenForms.OfType<MasterLookupDialog>().SingleOrDefault() is not { } dialog) return;
            timer.Stop();
            try
            {
                var rows = Find<KryptonListView>(dialog, "masterRows");
                await UntilAsync(() => rows.Items.Count == 1);
                rows.Items[0].Selected = true;
                dialog.AcceptButton?.PerformClick();
            }
            catch (Exception error) { failure = error; }
            finally
            {
                if (dialog.DialogResult == DialogResult.None) dialog.Close();
            }
        };
        timer.Start();
        button.PerformClick();
        await UntilAsync(() => !timer.Enabled);
        Assert.Null(failure);
    }

    internal static TControl Find<TControl>(Control page, string name) where TControl : Control =>
        Assert.IsType<TControl>(Assert.Single(page.Controls.Find(name, true)));
}
