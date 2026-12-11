using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using Xunit;
using static MyWHMS.Client.Tests.Integration.PurchasingDocumentWorkbenchTests;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class CustomerMasterWorkbenchTests
{
    [Fact]
    public void CustomerGroupActionsUseTheAppliedFilterAndRefreshAfterConfirmedDelete()
    {
        using var http = new HttpFixture();
        string context = PurchasingDocumentTests.Context.Replace("\"MasterData:Read\":true",
            "\"MasterData:Read\":true,\"MasterData:Manage\":true");
        NativeSessionTests.Login(http, HttpFixture.Json(context,
            headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n"));
        ShellTests.RunShellAsync(async (shell, root, tabs, ribbon) =>
        {
            var tree = SignIn(shell, () => ribbon("SessionTitle").PerformClick());
            var sales = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("SalesMenu"));
            tree.SelectedNode = sales.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "CustomerGroup");
            _ = http.Reply(HttpFixture.Json("""{"Entities":[{"Id":42,"Name":"Nhóm gốc"}],"TotalCount":1}"""));
            PressEnter(tree);
            var page = tabs.SelectedPage!;
            var list = Find<KryptonListView>(page, "masterRows");
            var delete = Find<KryptonButton>(page, "masterDelete");
            var export = Find<KryptonButton>(page, "masterExport");
            Assert.True(export.Visible);
            await UntilAsync(() => list.Items.Count == 1);
            var search = Find<KryptonTextBox>(page, "masterSearch");
            search.Text = "Nhóm thử";
            var holdSearch = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var filtered = http.Reply(HttpFixture.Json("""{"Entities":[{"Id":42,"Name":"Nhóm thử"}],"TotalCount":1}"""),
                holdSearch.Task);
            PressEnter(search);
            await filtered;
            try { Assert.False(export.Enabled); }
            finally { holdSearch.TrySetResult(true); }
            await UntilAsync(() => list.Items.Count == 1 && list.Items[0].Text == "Nhóm thử");
            search.Text = "chưa áp dụng";
            var holdExport = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var excel = http.Reply(HttpFixture.Json("{}"), holdExport.Task);
            export.PerformClick();
            var exportRequest = await excel;
            try
            {
                Assert.EndsWith("/MasterData/CustomerGroup/ListExcel", exportRequest.Line);
                using var json = JsonDocument.Parse(exportRequest.Body);
                Assert.Equal("Nhóm thử", json.RootElement.GetProperty("ContainsText").GetString());
                Assert.Equal(0, json.RootElement.GetProperty("Take").GetInt32());
                PressEnter(search);
                Assert.False(search.Enabled);
                Assert.Equal("Nhóm thử", Assert.Single(list.Items.Cast<ListViewItem>()).Text);
            }
            finally { holdExport.TrySetResult(true); }
            await UntilAsync(() => search.Enabled && export.Enabled);
            _ = http.Reply(HttpFixture.Json("""{"Entity":{"Id":42,"Name":"Nhóm thử"}}"""));
            list.Items[0].Selected = true;
            await UntilAsync(() => delete.Enabled);

            _ = http.Reply(HttpFixture.Json("""{"Entities":[],"TotalCount":0}"""));
            PressEnter(search);
            await UntilAsync(() => list.Items.Count == 0 && !delete.Enabled);
            search.Text = "Nhóm thử";
            _ = http.Reply(HttpFixture.Json("""{"Entities":[{"Id":42,"Name":"Nhóm thử"}],"TotalCount":1}"""));
            PressEnter(search);
            await UntilAsync(() => delete.Enabled);

            void Confirm() => FirstFlowTests.WithDialog(() => delete.PerformClick(), form => form.Text == T("MasterDelete"), dialog =>
            {
                dialog.DialogResult = DialogResult.Yes;
                return Task.CompletedTask;
            });

            var rejected = http.Reply(HttpFixture.Json("""{"Error":{"Code":"RelatedRecordExist"}}""", 400));
            Confirm();
            Assert.EndsWith("/CustomerGroup/Delete", (await rejected).Line);
            var feedback = Find<KryptonWrapLabel>(page, "masterServerFeedback");
            await UntilAsync(() => delete.Enabled && feedback.Text == T("MasterDeleteReferenced"));
            Assert.Single(list.Items.Cast<ListViewItem>());

            var sent = http.Reply(HttpFixture.Json("""{"WasAlreadyDeleted":false}"""));
            _ = http.Reply(HttpFixture.Json("""{"Entities":[],"TotalCount":0}"""));
            Confirm();
            var request = await sent;
            Assert.EndsWith("/MasterData/CustomerGroup/Delete", request.Line);
            using (var json = JsonDocument.Parse(request.Body))
                Assert.Equal(42, json.RootElement.GetProperty("EntityId").GetInt32());
            await UntilAsync(() => list.Items.Count == 0 && !delete.Enabled);
        }, server: http.Address);
    }
}
