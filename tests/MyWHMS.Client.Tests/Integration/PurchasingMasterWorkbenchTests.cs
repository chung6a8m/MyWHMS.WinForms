using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class PurchasingMasterWorkbenchTests
{
    [Fact]
    public void WorkbenchUsesRemoteMasterRecordAndAwaitsSaveOnClose()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, PurchasingMasterTests.Grants());
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = Assert.IsType<KryptonTreeView>(Assert.Single(shell.Controls.Find("navigationTree", true)));
            var group = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("MasterPurchasing"));
            Assert.Empty(group.Nodes.Cast<TreeNode>());
            Exception? loginFailure = null;
            using (var timer = new Timer { Interval = 25 })
            {
                timer.Tick += async (_, _) =>
                {
                    if (Application.OpenForms.OfType<SessionDialog>().SingleOrDefault() is not { } dialog) return;
                    timer.Stop();
                    Control Find(string name) => Assert.Single(dialog.Controls.Find(name, true));
                    try
                    {
                        Find("sessionUsername").Text = "fixture";
                        Find("sessionPassword").Text = "test-only";
                        Assert.IsType<KryptonButton>(Find("sessionSignIn")).PerformClick();
                        await UntilAsync(() => ((KryptonComboBox)Find("sessionWarehouses")).Items.Count == 1);
                    }
                    catch (Exception error) { loginFailure = error; }
                    finally { dialog.Close(); }
                };
                timer.Start();
                button("SessionTitle").PerformClick();
            }
            Assert.Null(loginFailure);
            var listCall = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":5,"Name":"Cuộn"},{"Id":7,"Name":"Hộp"}],"TotalCount":2}
                """));
            tree.SelectedNode = group.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "UnitMeasure");
            typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(tree, new object[] { new KeyEventArgs(Keys.Enter) });
            Assert.EndsWith("/UnitMeasure/List", (await listCall).Line);
            var tab = tabs.SelectedPage!;
            Control Field(string name) => Assert.Single(tab.Controls.Find(name, true));
            var list = Assert.IsType<KryptonListView>(Field("masterRows"));
            await UntilAsync(() => list.Items.Count == 2);
            var releaseRead = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var detail = http.Reply(HttpFixture.Json("""{"Entity":{"Id":5,"Name":"Cuộn","Description":"Ban đầu"}}"""), releaseRead.Task);
            list.Items[0].Selected = true;
            Assert.EndsWith("/UnitMeasure/Retrieve", (await detail).Line);
            Assert.False(list.Enabled);
            releaseRead.SetResult(true);
            var description = Assert.IsType<KryptonTextBox>(Field("masterFieldDescription"));
            await UntilAsync(() => description.Text == "Ban đầu" && description.Visible);
            description.Text = "Đã chỉnh";
            Assert.True(button("Save").Enabled);

            using (var cancel = new Timer { Interval = 25 })
            {
                cancel.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CloseDialog>().SingleOrDefault() is not { } dialog) return;
                    cancel.Stop();
                    dialog.DialogResult = DialogResult.Cancel;
                };
                cancel.Start();
                list.Items[1].Selected = true;
                await UntilAsync(() => !cancel.Enabled);
            }
            Assert.Equal("Đã chỉnh", description.Text);
            Assert.Equal("Cuộn", Assert.Single(list.SelectedItems.Cast<ListViewItem>()).Text);

            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var saveCall = http.Reply(HttpFixture.Json("""{"EntityId":5}"""), release.Task);
            var retrieved = http.Reply(HttpFixture.Json("""{"Entity":{"Id":5,"Name":"Cuộn","Description":"Đã chỉnh"}}"""));
            using (var save = new Timer { Interval = 25 })
            {
                save.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CloseDialog>().SingleOrDefault() is not { } dialog) return;
                    save.Stop();
                    dialog.DialogResult = DialogResult.Yes;
                };
                save.Start();
                button("Close").PerformClick();
            }
            var update = await saveCall;
            Assert.EndsWith("/UnitMeasure/Update", update.Line);
            using var body = JsonDocument.Parse(update.Body);
            var field = Assert.Single(body.RootElement.GetProperty("Entity").EnumerateObject());
            Assert.Equal("Description", field.Name);
            Assert.Equal("Đã chỉnh", field.Value.GetString());
            Assert.False(tab.IsDisposed);
            Assert.False(button("Save").Enabled);
            release.SetResult(true);
            Assert.EndsWith("/UnitMeasure/Retrieve", (await retrieved).Line);
            await UntilAsync(() => tab.IsDisposed);
        }, server: http.Address);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 150 && !condition(); attempt++) await Task.Delay(20);
        Assert.True(condition());
    }
}
