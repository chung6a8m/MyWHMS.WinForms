using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.Client.Tests.Binding;
using MyWHMS.WinForms.Views;
using Xunit;

namespace MyWHMS.Client.Tests.Integration;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class SessionDialogTests
{
    [Fact]
    public void RibbonSignInDisplaysVerifiedWarehouseAndKeepsCatalogueDraftInMemory()
    {
        using var http = new HttpFixture();
        NativeSessionTests.Login(http);
        ShellTests.RunShellAsync((shell, root, tabs, button) =>
        {
            Assert.IsType<KryptonButton>(Assert.Single(tabs.SelectedPage!.Controls.Find("openRecord", true))).PerformClick();
            var draft = Assert.IsType<KryptonTextBox>(Assert.Single(tabs.SelectedPage!.Controls.Find("documentTitle", true)));
            var originalTitle = draft.Text;
            draft.Text = "unsaved-session-check";
            Exception? dialogFailure = null;
            using var inspect = new System.Windows.Forms.Timer { Interval = 30 };
            inspect.Tick += async (_, _) =>
            {
                var dialog = Application.OpenForms.OfType<SessionDialog>().SingleOrDefault();
                if (dialog == null) return;
                inspect.Stop();
                Control Find(string name) => Assert.Single(dialog.Controls.Find(name, true));
                try
                {
                    var login = Assert.IsType<KryptonButton>(Find("sessionSignIn"));
                    var password = Assert.IsType<KryptonTextBox>(Find("sessionPassword"));
                    Assert.True(password.UseSystemPasswordChar);
                    Assert.False(login.Enabled);
                    Find("sessionUsername").Text = "fixture";
                    password.Text = "test-only";
                    Assert.True(login.Enabled);
                    login.PerformClick();
                    var scope = Assert.IsType<KryptonComboBox>(Find("sessionWarehouses"));
                    for (int attempts = 0; scope.Items.Count == 0 && attempts < 100; attempts++)
                        await Task.Delay(30);
                    Assert.Contains("Đặng An", Find("sessionState").Text);
                    Assert.Single(scope.Items.Cast<object>());
                    Assert.Equal("Kho Hà Nội", scope.Text);
                    Assert.Empty(password.Text);
                }
                catch (Exception error) { dialogFailure = error; }
                finally { dialog.Close(); }
            };
            inspect.Start();
            button("SessionTitle").PerformClick();
            if (dialogFailure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(dialogFailure).Throw();
            Assert.Contains("Đặng An", Assert.Single(shell.Controls.Find("shellSessionStatus", true)).Text);
            Assert.Equal("unsaved-session-check", draft.Text);
            Assert.All(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories), file =>
            {
                using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                var contents = reader.ReadToEnd();
                Assert.DoesNotContain("test-only", contents);
                Assert.DoesNotContain("fixture-ticket", contents);
                Assert.DoesNotContain("unsaved-session-check", contents);
            });
            draft.Text = originalTitle;
            Assert.False(button("Save").Enabled);
            return Task.CompletedTask;
        }, server: http.Address);
    }
}
