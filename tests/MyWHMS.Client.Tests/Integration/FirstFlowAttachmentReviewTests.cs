using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.Client.Tests.Integration.PurchasingMasterWorkbenchTests;
using static MyWHMS.WinForms.Views.ShellText;
using Operation = MyWHMS.WinForms.ViewModels.Operation;

namespace MyWHMS.Client.Tests.Integration;

public sealed partial class FirstFlowTests
{
    [Fact(Timeout = 90000)]
    public async Task AttachmentActionsConcealRevokedRowsAndKeepPendingRemovalUntilAuthorizedInspection()
    {
        using var fixture = await Trial.OpenAsync(TestContext.Current.CancellationToken);
        var order = await fixture.NewOrder();
        var key = new AttachmentKindAndId(AttachmentOwnerKind.PurchaseOrder, order.Id);
        var adminApi = new AttachmentsApi(fixture.Session, new PurchasingReads(fixture.Session));
        var admin = fixture.Session.Context!;
        var empty = await adminApi.ListAsync(admin, key.Kind, key.Id, fixture.Token);
        var uploaded = await adminApi.UploadAsync(admin, key, empty, "review.png", FixturePng(), fixture.Token);
        var actor = await fixture.CreateOperatorAsync("Warehouse:View", "Warehouse:Update", "Warehouse:Delete");
        int grant = await fixture.GrantAsync(actor.UserId);
        using var session = new NativeSession(fixture.Endpoint);
        var initial = await session.SignInAsync(actor.Username, actor.Password, fixture.Token);
        var api = new LostRemoveReply(new AttachmentsApi(session, new PurchasingReads(session)));

        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var page = new PageSession("Attachments", null);
            using var form = new AppForm { Width = 1000, Height = 520, ShowInTaskbar = false };
            using var view = new AttachmentsView(page, initial.Binding, session, api);
            page.AsyncEditor = view;
            form.Controls.Add(view);
            form.Show(shell);
            form.Activate();
            var owners = Find<KryptonListView>(view, "attachmentOwners");
            var files = Find<KryptonListView>(view, "attachmentFiles");
            var open = Find<KryptonButton>(view, "PurchaseOpen");
            var download = Find<KryptonButton>(view, "OutputDownload");
            var remove = Find<KryptonButton>(view, "MasterDelete");
            var upload = Find<KryptonButton>(view, "OutputUpload");
            var inspect = Find<KryptonButton>(view, "OutputInspect");

            async Task OpenFileAsync()
            {
                await UntilAsync(() => owners.Enabled && owners.Items.Count == 1);
                owners.Items[0].Selected = true;
                open.PerformClick();
                await UntilAsync(() => files.Enabled && files.Items.Count == 1);
                Assert.Equal(uploaded.Id, Assert.IsType<AttachmentInfo>(files.Items[0].Tag).Id);
                files.Items[0].Selected = true;
                Assert.True(download.Enabled && remove.Enabled && upload.Enabled);
            }

            void ClickRemove() => WithDialog(() => remove.PerformClick(), window => window.Text == T("MasterDelete"), dialog =>
            {
                dialog.DialogResult = DialogResult.Yes;
                return Task.CompletedTask;
            });

            async Task AssertScopeRetiredAsync()
            {
                await UntilAsync(() => session.Context == null && files.Items.Count == 0 && owners.Items.Count == 0);
                Assert.False(owners.Visible || files.Visible || download.Enabled || remove.Enabled || upload.Enabled);
                Assert.Equal(BackendFailure.AuthorizationStale, (await Assert.ThrowsAsync<BackendException>(() =>
                    session.RefreshAsync(full: false, fixture.Token))).Failure);
            }

            await OpenFileAsync();
            await fixture.RevokeAsync(grant);
            download.PerformClick();
            await AssertScopeRetiredAsync();
            Assert.Empty((await session.RefreshAsync(full: true, fixture.Token)).Warehouses);
            Assert.Empty(files.Items.Cast<ListViewItem>());

            grant = await fixture.GrantAsync(actor.UserId);
            await session.RefreshAsync(full: true, fixture.Token);
            await OpenFileAsync();
            await fixture.RevokeAsync(grant);
            ClickRemove();
            await AssertScopeRetiredAsync();
            Assert.Equal(uploaded.Id, Assert.Single((await adminApi.ListAsync(admin, key.Kind, key.Id, fixture.Token)).Files!).Id);

            grant = await fixture.GrantAsync(actor.UserId);
            await session.RefreshAsync(full: true, fixture.Token);
            await OpenFileAsync();
            api.DropAcknowledgement = true;
            ClickRemove();
            await UntilAsync(() => page.Operation == Operation.OutcomeUnknown && inspect.Enabled);
            Assert.True(page.Blocked);
            Assert.Empty((await adminApi.ListAsync(admin, key.Kind, key.Id, fixture.Token)).Files!);
            await fixture.RevokeAsync(grant);
            inspect.PerformClick();
            await AssertScopeRetiredAsync();
            Assert.True(page.Blocked);
            Assert.Equal(Operation.OutcomeUnknown, page.Operation);
            Assert.False(inspect.Enabled);

            await fixture.GrantAsync(actor.UserId);
            await session.RefreshAsync(full: true, fixture.Token);
            await UntilAsync(() => inspect.Enabled);
            inspect.PerformClick();
            await UntilAsync(() => page.Operation == Operation.Resolved && !page.Blocked);
            Assert.Empty(files.Items.Cast<ListViewItem>());
        }, timeout: System.TimeSpan.FromSeconds(45));
    }

    // Drop only the client acknowledgement after a real, authorized backend removal.
    private sealed class LostRemoveReply(IAttachmentsApi live) : IAttachmentsApi
    {
        internal bool DropAcknowledgement { get; set; }

        public Task<AttachmentOwners> OwnersAsync(SessionContext context, AttachmentOwnerKind kind, string? search,
            int skip, int take, CancellationToken token) => live.OwnersAsync(context, kind, search, skip, take, token);

        public Task<AttachmentList> ListAsync(SessionContext context, AttachmentOwnerKind kind, string ownerId,
            CancellationToken token) => live.ListAsync(context, kind, ownerId, token);

        public Task<BackendFile> DownloadAsync(SessionContext context, AttachmentList list, AttachmentInfo file,
            CancellationToken token) => live.DownloadAsync(context, list, file, token);

        public Task<AttachmentInfo> UploadAsync(SessionContext context, AttachmentKindAndId owner, AttachmentList list,
            string name, byte[] content, CancellationToken token) => live.UploadAsync(context, owner, list, name, content, token);

        public async Task RemoveAsync(SessionContext context, AttachmentList list, AttachmentInfo file, CancellationToken token)
        {
            await live.RemoveAsync(context, list, file, token);
            if (DropAcknowledgement) throw new SupportOutcomeUnknownException();
        }
    }
}
