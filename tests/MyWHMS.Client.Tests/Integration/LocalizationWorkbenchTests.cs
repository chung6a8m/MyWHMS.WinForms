using System;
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
using static MyWHMS.Client.Tests.Integration.FirstFlowTests;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Views.ShellText;
using Operation = MyWHMS.WinForms.ViewModels.Operation;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class LocalizationWorkbenchTests
{
    private const string LocaleList = """
        {"Entities":[{"LanguageId":"en","LanguageName":"English"},{"LanguageId":"vi","LanguageName":"Tiếng Việt"}]}
        """;
    private const string LanguageRoute = "/client/Services/Administration/Language/List";
    private const string TranslationRoute = "/client/Services/Administration/Translation/";
    private const string Baseline = "English original";
    private const string Draft = "English draft";

    [Fact]
    public void SwitchingLocaleKeepsAppliedSelectionThroughCancellationFailureAndObsoleteRead()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, Snapshot());
        ShellTests.RunShellAsync(async (shell, root, tabs, ribbon) =>
        {
            var work = await OpenAsync(http, tabs, SignIn(shell, () => ribbon("SessionTitle").PerformClick()));
            work.OpenRow();
            work.Text.Text = Draft;
            WithDialog(() => work.Languages.SelectedIndex = 1, form => form is CloseDialog, dialog =>
            {
                AssertLocale(work, 0, Baseline);
                dialog.DialogResult = DialogResult.Cancel;
                return Task.CompletedTask;
            });
            AssertLocale(work, 0, Baseline);
            Assert.Equal(Draft, work.Text.Text);
            Assert.True(work.Page.CanSave);

            var languages = http.Reply(HttpFixture.Json(LocaleList));
            var failed = http.Reply(HttpFixture.Json("""{"Error":{"Code":"InvalidRequest"}}""", 400));
            WithDialog(() => work.Languages.SelectedIndex = 1, form => form is CloseDialog, dialog =>
            {
                dialog.DialogResult = DialogResult.No;
                return Task.CompletedTask;
            });
            Assert.EndsWith(LanguageRoute, (await languages).Line);
            AssertTarget(await failed, "vi");
            await UntilAsync(() => work.Save.Enabled);
            AssertLocale(work, 0, Baseline);
            Assert.Equal(Draft, work.Text.Text);

            var preflight = http.Reply(Translation(Baseline));
            var update = http.Reply(HttpFixture.Json("{}"));
            _ = http.Reply(HttpFixture.Json(LocaleList));
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var incoming = http.Reply(Translation("Bản dịch Việt"), release.Task);
            WithDialog(() => work.Languages.SelectedIndex = 1, form => form is CloseDialog, dialog =>
            {
                dialog.DialogResult = DialogResult.Yes;
                return Task.CompletedTask;
            });
            AssertTarget(await preflight, "en");
            var written = await update;
            Assert.EndsWith(TranslationRoute + "Update", written.Line);
            AssertTarget(written, "en");
            using (var json = JsonDocument.Parse(written.Body))
                Assert.Equal(Draft, json.RootElement.GetProperty("Translations").GetProperty("Site.Greeting").GetString());
            AssertTarget(await incoming, "vi");
            AssertLocale(work, 0, Draft);
            Assert.False(work.Open.Enabled);
            Assert.False(work.Save.Enabled);
            release.SetResult(true);
            await UntilAsync(() => work.Languages.Enabled && work.Languages.SelectedIndex == 1);
            AssertLocale(work, 1, "Bản dịch Việt");
            Assert.False(work.Text.Visible);

            _ = http.Reply(HttpFixture.Json(LocaleList));
            var releaseObsolete = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var obsolete = http.Reply(Translation("Old en result"), releaseObsolete.Task);
            work.Languages.SelectedIndex = 0;
            AssertTarget(await obsolete, "en");
            var sessionRefresh = http.Reply(Snapshot());
            _ = http.Reply(HttpFixture.Json(LocaleList));
            var fresh = http.Reply(Translation("Bản dịch Việt mới"));
            SessionDialogAction(ribbon, "sessionRefresh", 1, (_, action) => action.PerformClick());
            Assert.Contains("refreshAuthorization=true", (await sessionRefresh).Line);
            Assert.False(work.Open.Enabled);
            releaseObsolete.SetResult(true);
            AssertTarget(await fresh, "vi");
            await UntilAsync(() => work.Languages.Enabled);
            AssertLocale(work, 1, "Bản dịch Việt mới");
            Assert.False(work.Page.IsDirty);

            work.OpenRow();
            work.Text.Text = "Lời chào";
            var targetRead = http.Reply(Translation("Bản dịch Việt mới"));
            var targetWrite = http.Reply(HttpFixture.Json("{}"));
            work.Save.PerformClick();
            AssertTarget(await targetRead, "vi");
            AssertTarget(await targetWrite, "vi");
            await UntilAsync(() => !work.Page.IsDirty && !work.Page.Blocked);
            AssertLocale(work, 1, "Lời chào");
        }, server: http.Address);
    }

    [Fact]
    public void CurrentStateMatchSettlesDraftBeforeAFailedPresentationRefresh()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http, Snapshot());
        ShellTests.RunShellAsync(async (shell, root, tabs, ribbon) =>
        {
            var work = await OpenAsync(http, tabs, SignIn(shell, () => ribbon("SessionTitle").PerformClick()));
            work.OpenRow();
            work.Text.Text = Draft;
            _ = http.Reply(Translation(Baseline));
            var unknown = http.Reply(HttpFixture.Json("""{"Unexpected":true}"""));
            work.Save.PerformClick();
            Assert.EndsWith(TranslationRoute + "Update", (await unknown).Line);
            await UntilAsync(() => work.Inspect.Enabled);
            Assert.Equal(Operation.OutcomeUnknown, work.Page.Operation);
            Assert.True(work.Page.Blocked);

            var inspected = http.Reply(Translation(Draft));
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var failed = http.Reply(HttpFixture.Json("""{"Error":{"Code":"InvalidRequest"}}""", 400), release.Task);
            work.Inspect.PerformClick();
            AssertTarget(await inspected, "en");
            Assert.EndsWith(LanguageRoute, (await failed).Line);
            Assert.Equal(Operation.Resolved, work.Page.Operation);
            Assert.False(work.Page.Blocked);
            Assert.False(work.Page.IsDirty);
            Assert.False(work.Save.Enabled);
            release.SetResult(true);
            await UntilAsync(() => work.Load.Enabled);
            Assert.Contains(T("PersonalCurrentMatch"), work.Status.Text);
            Assert.False(work.Open.Enabled);
            Assert.False(work.Save.Enabled);
            Assert.False(work.Inspect.Enabled);

            _ = http.Reply(HttpFixture.Json(LocaleList));
            var rebound = http.Reply(Translation(Draft));
            work.Load.PerformClick();
            AssertTarget(await rebound, "en");
            await UntilAsync(() => work.Languages.Enabled);
            work.OpenRow();
            Assert.Equal(Draft, work.Text.Text);
            Assert.False(work.Save.Enabled);
        }, server: http.Address);
    }

    private static async Task<TranslationControls> OpenAsync(HttpFixture http, KryptonNavigator tabs, KryptonTreeView tree)
    {
        var languages = http.Reply(HttpFixture.Json(LocaleList));
        var translations = http.Reply(Translation(Baseline));
        var admin = tree.Nodes.Cast<TreeNode>().Single(node => node.Text == T("AdministrationMenu"));
        tree.SelectedNode = admin.Nodes.Cast<TreeNode>().Single(node => (string)node.Tag == "Translation");
        PressEnter(tree);
        var work = new TranslationControls(tabs.SelectedPage!);
        Assert.EndsWith(LanguageRoute, (await languages).Line);
        AssertTarget(await translations, "en");
        await UntilAsync(() => work.Languages.Enabled);
        AssertLocale(work, 0, Baseline);
        return work;
    }

    private static void AssertLocale(TranslationControls work, int index, string text)
    {
        Assert.Equal(index, work.Languages.SelectedIndex);
        Assert.Equal(text, Assert.Single(work.Rows.Items.Cast<ListViewItem>()).SubItems[1].Text);
    }

    private static void AssertTarget(HttpFixture.Request request, string locale)
    {
        using var json = JsonDocument.Parse(request.Body);
        Assert.Equal(locale, json.RootElement.GetProperty("TargetLanguageID").GetString());
    }

    private static HttpFixture.Response Translation(string text) => HttpFixture.Json(JsonSerializer.Serialize(new
    {
        Entities = new[] { new { Key = "Site.Greeting", SourceText = "Hello", TargetText = "Hello", CustomText = text } }
    }));

    private static HttpFixture.Response Snapshot() => HttpFixture.Json("""
        {"UserId":"7","AccountInactive":false,"IssuedUtc":"2026-12-11T03:00:00Z","ExpiresUtc":"2026-12-11T03:30:00Z",
        "UserData":{"UserId":7,"Username":"fixture","DisplayName":"Đặng An","IsAdmin":false,"Permissions":{"Administration:Translation":true}},
        "DeniedServiceActions":[],"Warehouses":[{"Id":2,"Name":"Kho Hà Nội"}]}
        """, headers: "Set-Cookie: CSRF-TOKEN=user%2Ftoken; Path=/client\r\n");

    private sealed class TranslationControls(KryptonPage tab)
    {
        internal PageSession Page => (PageSession)tab.Tag;
        internal KryptonComboBox Languages => Find<KryptonComboBox>(tab, "localizationLanguages");
        internal KryptonListView Rows => Find<KryptonListView>(tab, "localizationRows");
        internal KryptonTextBox Text => Find<KryptonTextBox>(tab, "localizationText");
        internal KryptonWrapLabel Status => Find<KryptonWrapLabel>(tab, "localizationStatus");
        internal KryptonButton Open => Find<KryptonButton>(tab, "PurchaseOpen");
        internal KryptonButton Save => Find<KryptonButton>(tab, "Save");
        internal KryptonButton Load => Find<KryptonButton>(tab, "Refresh");
        internal KryptonButton Inspect => Find<KryptonButton>(tab, "OutputInspect");

        internal void OpenRow()
        {
            Rows.Items[0].Selected = true;
            Open.PerformClick();
            Assert.True(Text.Visible);
        }
    }
}
