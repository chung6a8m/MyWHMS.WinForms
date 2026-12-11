using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class UpdateWorkbenchTests
{
    private sealed class FixtureUpdater : IApplicationUpdater
    {
        private readonly ClientRelease release = new(new Version(2, 0, 0, 0), UpdateInstallation.BackendRevision);
        internal int Preparations;
        internal int Launches;
        internal bool WaitForCancel;
        internal TaskCompletionSource<bool> Preparing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<ClientRelease?> CheckAsync(CancellationToken token) => Task.FromResult<ClientRelease?>(release);

        public async Task PrepareAsync(ClientRelease target, CancellationToken token)
        {
            Interlocked.Increment(ref Preparations);
            Preparing.TrySetResult(true);
            if (WaitForCancel) await Task.Delay(Timeout.Infinite, token);
        }

        public void LaunchPrepared()
        {
            Launches++;
            throw new InvalidOperationException("Simulated failure to start the updater.");
        }
    }

    [Theory]
    [InlineData("dirty-cancel")]
    [InlineData("failed-save")]
    [InlineData("save-before-update")]
    [InlineData("discard-launch-failure")]
    [InlineData("in-flight")]
    [InlineData("uncertain")]
    [InlineData("cancel-preparation")]
    public void UpdateUsesWorkbenchCloseRulesAndKeepsWorkOnFailure(string scenario)
    {
        var updater = new FixtureUpdater { WaitForCancel = scenario == "cancel-preparation" };
        ShellTests.RunShellAsync(async (form, _, tabs, button) =>
        {
            var update = button("UpdateCheck");
            Assert.Equal(Keys.Control | Keys.Shift | Keys.U, update.ShortcutKeys);
            var ribbon = Assert.Single(form.Controls.OfType<Krypton.Ribbon.KryptonRibbon>());
            using var icons = new UiIcons();
            using var images = new UiIconImages(icons, false, UiIcons.PixelSize(ribbon.DeviceDpi));
            ShellIconTests.AssertBitmap(Assert.IsType<System.Drawing.Bitmap>(images.Get(UiIconId.Update)),
                Assert.IsType<System.Drawing.Bitmap>(update.ImageSmall));
            var saving = scenario == "save-before-update";
            if (saving)
                Assert.IsType<Krypton.Toolkit.KryptonButton>(Assert.Single(tabs.SelectedPage!.Controls.Find("openRecord", true))).PerformClick();
            else button("New").PerformClick();
            var tab = tabs.SelectedPage!;
            var page = Assert.IsType<PageSession>(tab.Tag);
            var title = Assert.Single(tab.Controls.Find("documentTitle", true));
            var edit = saving ? "Phiếu thử cập nhật" : " ";
            title.Text = edit;
            page.Operation = scenario switch
            {
                "in-flight" => Operation.InFlight,
                "uncertain" => Operation.OutcomeUnknown,
                _ => Operation.None
            };
            var initialOperation = page.Operation;
            bool consented = false;
            bool dirtyPrompt = false;
            using var timer = new System.Windows.Forms.Timer { Interval = 20 };
            timer.Tick += (_, _) =>
            {
                foreach (Form dialog in Application.OpenForms.Cast<Form>().ToArray())
                {
                    if (dialog is CloseDialog)
                    {
                        dirtyPrompt = true;
                        dialog.DialogResult = scenario switch
                        {
                            "dirty-cancel" => DialogResult.Cancel,
                            "failed-save" or "save-before-update" => DialogResult.Yes,
                            _ => DialogResult.No
                        };
                    }
                    else if (dialog is UpdateProgressDialog && updater.WaitForCancel && updater.Preparing.Task.IsCompleted)
                        dialog.Close();
                    else if (dialog != form && dialog is not UpdateProgressDialog && dialog.Text == T("UpdateTitle"))
                    {
                        consented = true;
                        dialog.DialogResult = DialogResult.OK;
                    }
                }
            };
            timer.Start();
            button("UpdateCheck").PerformClick();
            await Task.Yield();
            timer.Stop();

            Assert.True(consented);
            Assert.Equal(initialOperation == Operation.None, dirtyPrompt);
            Assert.Equal(scenario is "discard-launch-failure" or "cancel-preparation" or "save-before-update" ? 1 : 0, updater.Preparations);
            Assert.Equal(scenario is "discard-launch-failure" or "save-before-update" ? 1 : 0, updater.Launches);
            Assert.Equal(initialOperation, page.Operation);
            Assert.Equal(edit, title.Text);
            Assert.Equal(!saving, page.IsDirty);
            Assert.False(form.IsDisposed);

            page.Operation = Operation.None;
            using var discard = new System.Windows.Forms.Timer { Interval = 20 };
            discard.Tick += (_, _) =>
            {
                if (Application.OpenForms.OfType<CloseDialog>().FirstOrDefault() is { } prompt)
                    prompt.DialogResult = DialogResult.No;
            };
            discard.Start();
            button("Close").PerformClick();
            Assert.True(tab.IsDisposed);
        }, updater: () => updater);
    }
}
