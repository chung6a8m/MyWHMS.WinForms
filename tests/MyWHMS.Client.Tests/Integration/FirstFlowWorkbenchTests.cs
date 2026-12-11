using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Navigator;
using Krypton.Ribbon;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Integration.PurchaseKind;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Integration;

public sealed partial class FirstFlowTests
{
    [Fact(Timeout = 90000)]
    public async Task WorkbenchSavesIndependentOrderTabsPostsReceiptAndReconcilesTheConvertedStock()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var actor = await fixture.CreateOperatorAsync("Warehouse:View", "Warehouse:Create", "Warehouse:Update",
            "Warehouse:Confirm", "Warehouse:Post", "MasterData:Read");
        int grant = await fixture.GrantAsync(actor.UserId);
        var firstOrder = await fixture.NewOrder();
        var secondOrder = await fixture.NewOrder();
        string firstNumber = (await fixture.Detail(Order, firstOrder.Id)).Entity!.Number;
        string secondNumber = (await fixture.Detail(Order, secondOrder.Id)).Entity!.Number;

        ShellTests.RunShellAsync(async (shell, _, tabs, ribbon) =>
        {
            SessionDialogAction(ribbon, "sessionSignIn", expectedWarehouses: 1, (dialog, action) =>
            {
                Find<KryptonTextBox>(dialog, "sessionUsername").Text = actor.Username;
                Find<KryptonTextBox>(dialog, "sessionPassword").Text = actor.Password;
                action.PerformClick();
            });

            var tree = Find<KryptonTreeView>(shell, "navigationTree");
            KryptonPage Navigate(string key)
            {
                var purchasing = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("PurchaseMenu"));
                tree.SelectedNode = purchasing.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == key);
                PressEnter(tree);
                return tabs.SelectedPage!;
            }
            var orderList = Navigate("PurchaseOrderList");
            var orders = Find<KryptonListView>(orderList, "purchaseResults");
            await UntilAsync(() => orders.Enabled && orders.Items.Cast<ListViewItem>().Any(row => row.Text == firstNumber) &&
                orders.Items.Cast<ListViewItem>().Any(row => row.Text == secondNumber));
            KryptonPage OpenOrder(string number)
            {
                tabs.SelectedPage = orderList;
                SelectDocument(orderList, number);
                return tabs.SelectedPage!;
            }

            var first = OpenOrder(firstNumber);
            var firstPage = Assert.IsType<PageSession>(first.Tag);
            var grid = Find<PurchaseLinesGrid>(first, "purchaseLines");
            await UntilAsync(() => grid.Rows.Count == 1 && !grid.ReadOnly);
            await PickInCellAsync(grid, PurchaseLinesGrid.Product, fixture.Marker);
            await PickInCellAsync(grid, PurchaseLinesGrid.Unit, fixture.Marker + " thùng");
            EnterQuantity(grid, "4,000001");
            Assert.True(firstPage.IsDirty);
            var second = OpenOrder(secondNumber);
            var other = Find<PurchaseLinesGrid>(second, "purchaseLines");
            await UntilAsync(() => other.Rows.Count == 1 && !other.ReadOnly);
            Assert.Equal("4,000000", Assert.IsType<PurchaseDraftLine>(other.Rows[0].Tag).Quantity);
            Assert.Same(first, OpenOrder(firstNumber));
            Assert.Equal("4,000001", Assert.IsType<PurchaseDraftLine>(grid.Rows[0].Tag).Quantity);

            await fixture.RevokeAsync(grant);
            SessionDialogAction(ribbon, "sessionRefresh", expectedWarehouses: 0, (_, action) => action.PerformClick());
            await UntilAsync(() => !grid.Visible && !firstPage.CanSave);
            Assert.True(firstPage.IsDirty);
            Assert.Equal(firstOrder.Revision, (await fixture.Detail(Order, firstOrder.Id)).Entity!.Revision);

            await fixture.GrantAsync(actor.UserId);
            SessionDialogAction(ribbon, "sessionRefresh", expectedWarehouses: 1, (_, action) => action.PerformClick());
            await UntilAsync(() => grid.Visible && !grid.ReadOnly);
            Assert.Equal("4,000001", Assert.IsType<PurchaseDraftLine>(grid.Rows[0].Tag).Quantity);
            Assert.Equal(firstOrder.Revision, (await fixture.Detail(Order, firstOrder.Id)).Entity!.Revision);
            var save = Find<KryptonButton>(first, "purchaseSave");
            await UntilAsync(() => save.Enabled);
            save.PerformClick();
            await UntilAsync(() => !firstPage.IsDirty && !firstPage.Blocked && orders.Enabled);
            var updated = await fixture.Detail(Order, firstOrder.Id);
            Assert.NotEqual(firstOrder.Revision, updated.Entity!.Revision);
            var savedLine = Assert.Single(updated.Lines!);
            Assert.Equal("4.000001", savedLine.Quantity);
            Assert.Equal(fixture.CaseUnit, savedLine.UnitMeasureId);
            Assert.Equal(OrderLine, savedLine.LineId);

            ribbon("Close").PerformClick();
            await UntilAsync(() => first.IsDisposed);
            first = OpenOrder(firstNumber);
            grid = Find<PurchaseLinesGrid>(first, "purchaseLines");
            await UntilAsync(() => grid.Rows.Count == 1 && !grid.ReadOnly);
            Assert.Equal("4,000001", Assert.IsType<PurchaseDraftLine>(grid.Rows[0].Tag).Quantity);
            await TransitionAsync(first, PurchaseAction.Confirm);
            var confirmed = await fixture.Detail(Order, firstOrder.Id);
            Assert.Equal((int)PurchaseOrderState.Confirmed, confirmed.Entity!.State);

            var receiptList = Navigate("PurchaseReceiptList");
            var create = Find<KryptonButton>(receiptList, "New");
            await UntilAsync(() => create.Enabled);
            create.PerformClick();
            var receipt = tabs.SelectedPage!;
            var receiptPage = Assert.IsType<PageSession>(receipt.Tag);
            var selectOrder = Find<KryptonButton>(receipt, "purchaseSourceOrder");
            await UntilAsync(() => selectOrder.Enabled);
            WithDialog(() => selectOrder.PerformClick(), form => form.Text == T("PurchaseSourceOrder"), async dialog =>
            {
                var list = Find<KryptonListView>(dialog, "purchaseResults");
                await UntilAsync(() => list.Enabled && list.Items.Cast<ListViewItem>().Any(row => row.Text == firstNumber));
                SelectDocument(dialog, firstNumber);
            });
            var add = Find<KryptonButton>(receipt, "PurchaseAddLine");
            await UntilAsync(() => add.Enabled);
            add.PerformClick();
            var receiptGrid = Find<PurchaseLinesGrid>(receipt, "purchaseLines");
            await PickInCellAsync(receiptGrid, PurchaseLinesGrid.Source, OrderLine);
            await PickInCellAsync(receiptGrid, PurchaseLinesGrid.Unit, fixture.Marker + " thùng");
            EnterQuantity(receiptGrid, "1,000000");
            Find<KryptonButton>(receipt, "purchaseSave").PerformClick();
            await UntilAsync(() => receiptPage.PurchaseId != null && !receiptPage.IsDirty && !receiptPage.Blocked);
            var persisted = await fixture.Detail(Receipt, receiptPage.PurchaseId!);
            Assert.Equal(firstOrder.Id, persisted.Entity!.PurchaseOrderId);
            Assert.Equal(OrderLine, Assert.Single(persisted.Lines!).PurchaseOrderLineId);
            await TransitionAsync(receipt, PurchaseAction.Confirm);
            await TransitionAsync(receipt, PurchaseAction.Post);

            var posted = await fixture.Detail(Receipt, receiptPage.PurchaseId!);
            Assert.Equal((int)PurchaseReceiptState.Posted, posted.Entity!.State);
            var line = Assert.Single(posted.Lines!);
            Assert.Equal("3.000000", line.BaseQuantity);
            Assert.Equal("10.000001", line.AcquisitionAmount);
            Assert.Equal("3.333334", line.AcquisitionUnitCost);
            var expectedStock = await fixture.Inventory(InventoryInquiry.Stock, fixture.Marker);
            Assert.Equal("3.000000", Cell(expectedStock, "OnHand"));
            Assert.Equal("10.000001", Cell(expectedStock, "Value"));
            var journal = await fixture.Inventory(InventoryInquiry.Transactions, posted.Entity.Number);
            Assert.Equal(posted.Entity.Number, Cell(journal, "DocumentNumber"));
            Assert.Equal("3.000000", Cell(journal, "Quantity"));
            Assert.Equal("10.000001", Cell(journal, "Value"));
            var movement = await fixture.Inventory(InventoryInquiry.Movements, fixture.Marker);
            Assert.Equal("3.000000", Cell(movement, "Net"));
            Assert.Equal(secondOrder.Revision, (await fixture.Detail(Order, secondOrder.Id)).Entity!.Revision);

            var inquiry = Navigate("PurchaseInventory");
            var inventory = Find<KryptonListView>(inquiry, "purchaseResults");
            await UntilAsync(() => inventory.Enabled && inventory.Items.Count > 0);
            int warehouseColumn = DisplayedStockColumn(inventory, expectedStock, "Warehouse");
            int productColumn = DisplayedStockColumn(inventory, expectedStock, "Product");
            int onHandColumn = DisplayedStockColumn(inventory, expectedStock, "OnHand");
            int valueColumn = DisplayedStockColumn(inventory, expectedStock, "Value");
            var stockRow = Assert.Single(inventory.Items.Cast<ListViewItem>(), row =>
                row.SubItems[warehouseColumn].Text == fixture.WarehouseName &&
                row.SubItems[productColumn].Text == fixture.Marker);
            Assert.Equal("3,000000", stockRow.SubItems[onHandColumn].Text);
            Assert.Equal("10,000001", stockRow.SubItems[valueColumn].Text);
            // Normal shell close must settle with only clean tabs.
        }, timeout: TimeSpan.FromSeconds(65), server: fixture.Endpoint);
    }

    private static int DisplayedStockColumn(KryptonListView inventory, WarehouseReport contract, string key)
    {
        var field = Assert.Single(contract.Columns!, column => column.Key == key);
        string? heading = field.Format == "Money" ? $"{field.Title} ({contract.Currency})" : field.Title;
        return Assert.Single(inventory.Columns.Cast<ColumnHeader>(), column => column.Text == heading).Index;
    }

    internal static TControl Find<TControl>(Control parent, string name) where TControl : Control =>
        Assert.Single(parent.Controls.Find(name, true).OfType<TControl>());

    private static void SelectDocument(Control list, string number)
    {
        var rows = Find<KryptonListView>(list, "purchaseResults");
        rows.Items.Cast<ListViewItem>().Single(row => row.Text == number).Selected = true;
        var open = Find<KryptonButton>(list, "PurchaseOpen");
        Assert.True(open.Enabled);
        open.PerformClick();
    }

    private static async Task PickInCellAsync(PurchaseLinesGrid grid, string column, string text)
    {
        grid.CurrentCell = grid.Rows[0].Cells[column];
        grid.Focus();
        Assert.True(grid.IsCurrentCellInEditMode || grid.BeginEdit(true));
        grid.EditingControl.Text = text;
        var popup = Assert.Single(grid.Controls.OfType<KryptonListBox>());
        await UntilAsync(() => popup.Visible && popup.Items.Cast<object>().Count(item =>
            item.ToString()!.IndexOf(text, StringComparison.Ordinal) >= 0) == 1);
        popup.SelectedItem = popup.Items.Cast<object>().Single(item =>
            item.ToString()!.IndexOf(text, StringComparison.Ordinal) >= 0);
        Assert.True(grid.HandleKey(Keys.Enter));
    }

    private static void EnterQuantity(PurchaseLinesGrid grid, string quantity)
    {
        grid.CurrentCell = grid.Rows[0].Cells["Quantity"];
        Assert.True(grid.BeginEdit(true));
        grid.EditingControl.Text = quantity;
        Assert.True(grid.HandleKey(Keys.Tab));
    }

    private static async Task TransitionAsync(KryptonPage page, PurchaseAction action)
    {
        var button = Find<KryptonButton>(page, "PurchaseAction" + action);
        var session = Assert.IsType<PageSession>(page.Tag);
        await UntilAsync(() => button.Enabled);
        WithDialog(() => button.PerformClick(), form => form.Text == T("MasterPurchasing"), dialog =>
        {
            dialog.DialogResult = DialogResult.Yes;
            return Task.CompletedTask;
        });
        await UntilAsync(() => !button.Enabled && !session.Blocked);
    }

    internal static void SessionDialogAction(Func<string, KryptonRibbonGroupButton> ribbon, string name, int expectedWarehouses,
        Action<Form, KryptonButton> click)
    {
        WithDialog(() => ribbon("SessionTitle").PerformClick(), form => form is SessionDialog, async dialog =>
        {
            var action = Find<KryptonButton>(dialog, name);
            click(dialog, action);
            await UntilAsync(() => Find<KryptonComboBox>(dialog, "sessionWarehouses").Items.Count == expectedWarehouses &&
                Find<KryptonButton>(dialog, "sessionRefresh").Enabled);
            dialog.Close();
        });
    }

    internal static void WithDialog(Action open, Func<Form, bool> match, Func<Form, Task> handle)
    {
        Exception? failure = null;
        bool found = false;
        using var timer = new Timer { Interval = 25 };
        timer.Tick += async (_, _) =>
        {
            if (Application.OpenForms.Cast<Form>().SingleOrDefault(match) is not { } dialog) return;
            found = true;
            timer.Stop();
            try { await handle(dialog); }
            catch (Exception error) { failure = error; }
            finally { if (!dialog.IsDisposed && dialog.DialogResult == DialogResult.None) dialog.Close(); }
        };
        timer.Start();
        open();
        Assert.True(found, "Expected modal dialog did not appear.");
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
