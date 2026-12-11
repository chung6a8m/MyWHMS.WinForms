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
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            var listCall = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":5,"Name":"Cuộn"},{"Id":7,"Name":"Hộp"}],"TotalCount":2}
                """));
            OpenUnits(tree);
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

    [Fact]
    public void UncertainUpdateKeepsTheListAndOutcomeCheckOnTheSameRecord()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, PurchasingMasterTests.Grants());
        ShellTests.RunShellAsync(async (shell, root, tabs, button) =>
        {
            var tree = SignIn(shell, () => button("SessionTitle").PerformClick());
            const string rows = """{"Entities":[{"Id":5,"Name":"Cuộn"},{"Id":7,"Name":"Hộp"}],"TotalCount":2}""";
            _ = http.Reply(HttpFixture.Json(rows));
            OpenUnits(tree);
            var tab = tabs.SelectedPage!;
            Control Field(string name) => Assert.Single(tab.Controls.Find(name, true));
            var list = Assert.IsType<KryptonListView>(Field("masterRows"));
            await UntilAsync(() => list.Items.Count == 2);
            const string original = """{"Entity":{"Id":5,"Name":"Cuộn","Description":"Ban đầu"}}""";
            _ = http.Reply(HttpFixture.Json(original));
            list.Items[0].Selected = true;
            var description = Assert.IsType<KryptonTextBox>(Field("masterFieldDescription"));
            await UntilAsync(() => description.Visible && description.Text == "Ban đầu");
            description.Text = "Điều chỉnh";

            var write = http.Reply(HttpFixture.Json("{}"));
            button("Save").PerformClick();
            Assert.Equal(5, await AssertRecordRequestAsync(write, "Update"));
            var check = Assert.IsType<KryptonButton>(Field("masterCheck"));
            await UntilAsync(() => check.Visible && check.Enabled);
            Assert.False(list.Enabled);
            list.Items[1].Selected = true;
            await UntilAsync(() => list.SelectedItems.Count == 1 && list.SelectedItems[0].Text == "Cuộn");
            Assert.Equal("Điều chỉnh", description.Text);

            var read = http.Reply(HttpFixture.Json(original));
            using var dismiss = new Timer { Interval = 25 };
            dismiss.Tick += (_, _) =>
            {
                var comparison = Application.OpenForms.Cast<Form>().SingleOrDefault(form => form.Text == T("MasterCheckOutcome"));
                if (comparison == null) return;
                dismiss.Stop();
                comparison.DialogResult = DialogResult.OK;
            };
            dismiss.Start();
            check.PerformClick();
            Assert.Equal(5, await AssertRecordRequestAsync(read, "Retrieve"));
            await UntilAsync(() => !dismiss.Enabled);

            Assert.False(button("Save").Enabled);
            button("Save").PerformClick();
            var search = Assert.IsType<KryptonTextBox>(Field("masterSearch"));
            Assert.True(search.Enabled);
            search.Text = "Cuộn";
            var searchProbe = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":5,"Name":"Cuộn"}],"TotalCount":26}
                """));
            PressEnter(search);
            var searchRequest = await searchProbe;
            Assert.EndsWith("/UnitMeasure/List", searchRequest.Line);
            using var searchBody = JsonDocument.Parse(searchRequest.Body);
            Assert.Equal("Cuộn", searchBody.RootElement.GetProperty("ContainsText").GetString());
            var next = tab.Controls.Find("masterRows", true).Single().Parent!.Controls
                .OfType<KryptonTableLayoutPanel>().SelectMany(container => container.Controls.OfType<KryptonButton>())
                .Single(control => control.Text == T("MasterNext"));
            await UntilAsync(() => next.Enabled);
            var pageProbe = http.Reply(HttpFixture.Json("""
                {"Entities":[{"Id":27,"Name":"Cuộn 27"}],"TotalCount":26}
                """));
            next.PerformClick();
            var pageRequest = await pageProbe;
            Assert.EndsWith("/UnitMeasure/List", pageRequest.Line);
            using var pageBody = JsonDocument.Parse(pageRequest.Body);
            Assert.Equal(25, pageBody.RootElement.GetProperty("Skip").GetInt32());
            await UntilAsync(() => list.Items.Count == 1 && list.Items[0].Text == "Cuộn 27");
            Assert.Empty(list.SelectedItems.Cast<ListViewItem>());
            button("Close").PerformClick();
            Assert.Same(tab, tabs.SelectedPage);
            Assert.False(tab.IsDisposed);
            shell.Close();
            Assert.False(shell.IsDisposed);
            // Dispose the test fixture after checking that ordinary close remains blocked.
            shell.Dispose();
        }, server: http.Address);
    }

    private static async Task<int> AssertRecordRequestAsync(Task<HttpFixture.Request> request, string action)
    {
        var received = await request;
        Assert.EndsWith("/UnitMeasure/" + action, received.Line);
        using var body = JsonDocument.Parse(received.Body);
        return body.RootElement.GetProperty("EntityId").GetInt32();
    }

    internal static KryptonTreeView SignIn(Form shell, Action openSession)
    {
        var tree = Assert.IsType<KryptonTreeView>(Assert.Single(shell.Controls.Find("navigationTree", true)));
        var group = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("MasterPurchasing"));
        Assert.Empty(group.Nodes.Cast<TreeNode>());
        Exception? loginFailure = null;
        using var timer = new Timer { Interval = 25 };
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
        openSession();
        Assert.Null(loginFailure);
        return tree;
    }

    private static void OpenUnits(KryptonTreeView tree)
    {
        var group = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("MasterPurchasing"));
        tree.SelectedNode = group.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "UnitMeasure");
        PressEnter(tree);
    }

    internal static void PressEnter(Control control) =>
        typeof(Control).GetMethod("OnKeyDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(control, new object[] { new KeyEventArgs(Keys.Enter) });

    internal static async Task UntilAsync(Func<bool> condition)
    {
        for (int attempt = 0; attempt < 150 && !condition(); attempt++) await Task.Delay(20);
        Assert.True(condition());
    }
}
