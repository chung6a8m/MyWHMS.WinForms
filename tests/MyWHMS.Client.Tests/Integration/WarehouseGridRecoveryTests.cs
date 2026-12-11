using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Ribbon;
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
public sealed class WarehouseGridRecoveryTests
{
    private const string Csrf = "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n";
    private const string Header = """
        {"Id":"9007199254740993","Revision":"1","Number":"CT-01","WarehouseId":2,"WarehouseName":"Kho Hà Nội",
        "DocumentDate":"2026-12-11","State":1,"HasVariance":false}
        """;
    private static readonly string Detail = $$"""
        {"Entity":{{Header}},"Lines":[
        {"LineId":"1","ProductId":9,"ProductName":"Cáp","UnitMeasureId":5,"UnitName":"Mét","CountedQuantity":"2.000000"},
        {"LineId":"2","ProductId":10,"ProductName":"Ống","UnitMeasureId":6,"UnitName":"Cái","CountedQuantity":"3.000000"}]}
        """;

    [Fact]
    public void HeldQuantityMustBeResolvedBeforeAnotherCellCanEditAndEscapeCancelsOnlyTheActiveEdit()
    {
        RunCountEditor(async (http, editor, grid, button) =>
        {
            var page = Assert.IsType<PageSession>(editor.Tag);
            var first = grid.Rows[0].Cells["Quantity"];
            var second = grid.Rows[1].Cells["Quantity"];
            TypeQuantity(grid, first, "0,000001");
            RefreshCount(http, page, grid, button);
            Assert.Equal("2,000000", first.Value);
            Assert.True(page.IsDirty);

            grid.CurrentCell = second;
            Assert.False(grid.BeginEdit(true), "Resolve the held edit before another cell begins editing.");
            await UntilAsync(() => grid.IsCurrentCellInEditMode && ReferenceEquals(grid.CurrentCell, first));
            Assert.Equal("0,000001", grid.EditingControl!.Text);
            Assert.True(grid.EndEdit());
            Assert.Equal("0,000001", first.Value);

            TypeQuantity(grid, second, "7,654321");
            RefreshCount(http, page, grid, button);
            Assert.Equal("3,000000", second.Value);
            grid.CurrentCell = second;
            Assert.True(grid.BeginEdit(true));
            Assert.Equal("7,654321", grid.EditingControl!.Text);
            Assert.True(PressGridKey(grid, Keys.Escape));
            Assert.Equal("0,000001", first.Value);
            Assert.Equal("3,000000", second.Value);

            TypeQuantity(grid, second, "4,000002");
            var written = http.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"2","State":1}"""));
            _ = http.Reply(HttpFixture.Json(Detail.Replace("\"Revision\":\"1\"", "\"Revision\":\"2\"")
                .Replace("2.000000", "0.000001").Replace("3.000000", "4.000002")));
            Find<KryptonButton>(editor, "Save").PerformClick();
            var wire = await written;
            Assert.EndsWith("/StockCounts/StockCount/Update", wire.Line);
            using var json = JsonDocument.Parse(wire.Body);
            var lines = json.RootElement.GetProperty("Lines").EnumerateArray();
            Assert.Equal(new[] { "0.000001", "4.000002" },
                lines.Select(line => line.GetProperty("CountedQuantity").GetString()).ToArray());
            await UntilAsync(() => !page.IsDirty && !page.Blocked && grid.Rows.Count == 2);
        });
    }

    [Fact]
    public void LookupCannotReshowOrCommitPreviousChoicesWhileReplacementResponseIsPending()
    {
        RunCountEditor(async (http, editor, grid, button) =>
        {
            grid.CurrentCell = grid.Rows[0].Cells["Product"];
            grid.Focus();
            _ = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":19,"Name":"Alpha","Number":"A","BaseUnitMeasureId":15}],"TotalCount":1}
                """));
            Assert.True(grid.BeginEdit(true));
            var popup = Assert.Single(grid.Controls.OfType<KryptonListBox>());
            await UntilAsync(() => popup.Visible && popup.Items.Count == 1);
            Assert.Contains("Alpha", popup.Items[0].ToString());

            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var beta = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":29,"Name":"Beta","Number":"B","BaseUnitMeasureId":25}],"TotalCount":1}
                """), release.Task);
            try
            {
                grid.EditingControl!.Text = "Beta";
                using (var request = JsonDocument.Parse((await beta).Body))
                    Assert.Equal("Beta", request.RootElement.GetProperty("ContainsText").GetString());
                grid.Columns["Product"].Width += 12;
                Assert.False(popup.Visible, "Repositioning during a replacement query must leave the old popup hidden.");
                Assert.Empty(popup.Items.Cast<object>());
                PressGridKey(grid, Keys.Enter);
                Assert.Equal(9, Assert.IsType<WarehouseDraftLine>(grid.Rows[0].Tag).ProductId);
                Assert.Equal("Beta", grid.EditingControl!.Text);
            }
            finally { release.SetResult(true); }

            await UntilAsync(() => popup.Visible && popup.Items.Count == 1);
            Assert.Contains("Beta", popup.Items[0].ToString());
            Assert.True(PressGridKey(grid, Keys.Enter));
            var selected = Assert.IsType<WarehouseDraftLine>(grid.Rows[0].Tag);
            Assert.Equal((29, 25), (selected.ProductId, selected.UnitId));

            var page = Assert.IsType<PageSession>(editor.Tag);
            var written = http.Reply(HttpFixture.Json("""{"Id":"9007199254740993","Revision":"2","State":1}"""));
            _ = http.Reply(HttpFixture.Json(Detail.Replace("\"Revision\":\"1\"", "\"Revision\":\"2\"")
                .Replace("\"ProductId\":9,\"ProductName\":\"Cáp\",\"UnitMeasureId\":5,\"UnitName\":\"Mét\"",
                    "\"ProductId\":29,\"ProductName\":\"Beta\",\"UnitMeasureId\":25,\"UnitName\":\"Hộp\"")));
            Find<KryptonButton>(editor, "Save").PerformClick();
            var wire = await written;
            Assert.EndsWith("/StockCounts/StockCount/Update", wire.Line);
            using var json = JsonDocument.Parse(wire.Body);
            var submitted = json.RootElement.GetProperty("Lines")[0];
            Assert.Equal((29, 25), (submitted.GetProperty("ProductId").GetInt32(), submitted.GetProperty("UnitMeasureId").GetInt32()));
            await UntilAsync(() => !page.IsDirty && !page.Blocked);
        });
    }

    private static void RunCountEditor(
        Func<HttpFixture, Control, WarehouseLinesGrid, Func<string, KryptonRibbonGroupButton>, Task> inspect)
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, HttpFixture.Json(PurchasingDocumentTests.Context, headers: Csrf));
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            var warehouse = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("WarehouseMenu"));
            tree.SelectedNode = warehouse.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "StockCountList");
            _ = http.Reply(HttpFixture.Json($$"""{"Entities":[{{Header}}],"TotalCount":1}"""));
            PressEnter(tree);
            var listing = tabs.SelectedPage!;
            var rows = Find<KryptonListView>(listing, "warehouseResults");
            await UntilAsync(() => rows.Items.Count == 1);
            rows.Items[0].Selected = true;
            _ = http.Reply(HttpFixture.Json(Detail));
            Find<KryptonButton>(listing, "PurchaseOpen").PerformClick();
            var editor = tabs.SelectedPage!;
            var grid = Find<WarehouseLinesGrid>(editor, "warehouseLines");
            await UntilAsync(() => grid.Rows.Count == 2 && !grid.ReadOnly);
            tabs.SelectedPage = listing;
            button("Close").PerformClick();
            await UntilAsync(() => listing.IsDisposed);
            tabs.SelectedPage = editor;
            await inspect(http, editor, grid, button);
        }, server: http.Address);
    }

    private static void RefreshCount(HttpFixture http, PageSession page, WarehouseLinesGrid grid,
        Func<string, KryptonRibbonGroupButton> button)
    {
        _ = http.Reply(HttpFixture.Json(PurchasingDocumentTests.Context, headers: Csrf));
        var refreshed = http.Reply(HttpFixture.Json(Detail));
        FirstFlowTests.WithDialog(() => button("SessionTitle").PerformClick(), form => form is SessionDialog, async dialog =>
        {
            Find<KryptonButton>(dialog, "sessionRefresh").PerformClick();
            Assert.EndsWith("/StockCounts/StockCount/Retrieve", (await refreshed).Line);
            await UntilAsync(() => !page.Blocked && !grid.ReadOnly);
        });
    }

    private static void TypeQuantity(WarehouseLinesGrid grid, DataGridViewCell cell, string text)
    {
        grid.CurrentCell = cell;
        grid.Focus();
        Assert.True(grid.BeginEdit(true));
        grid.EditingControl!.Text = text;
    }

    private static bool PressGridKey(WarehouseLinesGrid grid, Keys key) =>
        (bool)typeof(WarehouseLinesGrid).GetMethod("ProcessDataGridViewKey", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(grid, [new KeyEventArgs(key)])!;
}
