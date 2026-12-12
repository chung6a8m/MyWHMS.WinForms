using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Ribbon;
using Krypton.Navigator;
using Krypton.Toolkit;
using MyWHMS.WinForms.Views;
using static MyWHMS.WinForms.Views.ShellText;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[CollectionDefinition("Desktop", DisableParallelization = true)]
public sealed class DesktopCollection { }

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class ShellTests
{
    private static void CheckPanelModes(Form shell)
    {
        using var host = new KryptonPanel { Dock = DockStyle.Fill };
        shell.Controls.Add(host);
        host.BringToFront();
        using var icons = new UiIcons();
        using var pane = new NavigationPane(shell, host, _ => { }, icons);
        var area = Screen.FromControl(shell).WorkingArea;
        foreach (var mode in new[] { "hidden", "floating", "docked" })
        {
            var expected = new Layout { Edge = "Right", Mode = mode, Size = 254 };
            pane.Restore(expected, new[] { area });
            var captured = new Layout();
            pane.Capture(captured);
            if (mode != "hidden")
            {
                Control owner = mode == "floating" ? Application.OpenForms.Cast<Form>().Single(form =>
                    form != shell && form.Controls.Find("navigationTree", true).Length == 1) : host;
                var current = Assert.IsType<KryptonTreeView>(Assert.Single(owner.Controls.Find("navigationTree", true)));
                Assert.Equal("Catalogue", current.Nodes[0].ImageKey);
                Assert.Equal(current.Nodes[0].ImageKey, current.Nodes[0].SelectedImageKey);
                Assert.True(current.ImageList!.Images.ContainsKey(current.Nodes[0].ImageKey));
            }
            Assert.Equal(mode, captured.Mode);
            if (mode == "floating") Assert.True(area.Contains(captured.Floating));
            else
            {
                Assert.Equal("Right", captured.Edge);
                Assert.Equal(254, captured.Size);
                if (mode == "hidden")
                {
                    pane.Show();
                    var tree = Assert.Single(host.Controls.Find("navigationTree", true));
                    Assert.True(tree.Visible);
                    Assert.NotNull(Assert.IsType<KryptonTreeView>(tree).ImageList);
                }
            }
        }
    }

    [Fact]
    public void InteractiveStartupOpensAWorkbenchWithActionsAndNavigation()
    {
        RunShell((shell, root, tabs, Button) =>
        {
            var list = tabs.SelectedPage!;
            var open = Assert.IsType<KryptonButton>(Assert.Single(list.Controls.Find("openRecord", true)));
            Assert.True(open.Enabled);
            var footer = shell.Controls.Find("shellStatus", true).Single();
            Assert.True(open.PointToScreen(new System.Drawing.Point(0, open.Height)).Y <= footer.PointToScreen(System.Drawing.Point.Empty).Y,
                $"Open action extends behind footer: {open.RectangleToScreen(open.ClientRectangle)}, {footer.RectangleToScreen(footer.ClientRectangle)}");
            open.PerformClick();
            Assert.Equal(2, tabs.Pages.Count);
            var first = tabs.SelectedPage!;
            var title = Assert.Single(first.Controls.Find("documentTitle", true));
            var original = title.Text;
            title.Text = "unsaved-unique-marker";
            Assert.True(Button("Save").Enabled);
            Button("Documents").PerformClick();
            Assert.Same(list, tabs.SelectedPage);
            Assert.False(Button("Save").Enabled);
            open.PerformClick();
            Assert.Same(first, tabs.SelectedPage);
            Assert.Equal("unsaved-unique-marker", title.Text);
            Button("Dark").PerformClick();
            Assert.Equal(PaletteMode.SparkleBlue, KryptonManager.CurrentGlobalPaletteMode);
            Button("LayoutSave").PerformClick();
            Assert.DoesNotContain(title.Text, File.ReadAllText(Path.Combine(root, "catalogue.layout.json")));
            Button("Reset").PerformClick();
            Assert.Equal("unsaved-unique-marker", title.Text);
            Assert.Single(shell.Controls.Find("navigationTree", true));
            title.Text = original;
            Assert.False(Button("Save").Enabled);
            for (int i = 0; i < 3; i++)
            {
                Button("New").PerformClick();
                var draft = tabs.SelectedPage!;
                Assert.NotSame(first, draft);
                Button("Close").PerformClick();
                Assert.True(draft.IsDisposed);
            }
            Button("Master").PerformClick();
            var field = Assert.Single(tabs.SelectedPage!.Controls.Find("masterField0", true));
            Assert.True(field.Visible && shell.RectangleToScreen(shell.ClientRectangle).Contains(field.RectangleToScreen(field.ClientRectangle)),
                $"Editor not visible: {field.RectangleToScreen(field.ClientRectangle)} in {shell.Bounds}");
            var master = (MasterView)tabs.SelectedPage.Controls[0];
            var search = Assert.Single(master.Controls.Find("search", true));
            var masterList = (KryptonListView)Assert.Single(master.Controls.Find("records", true));
            search.Text = "3";
            Assert.Single(masterList.Items.Cast<ListViewItem>());
            search.Text = "";
            Assert.Equal(1, Assert.Single(masterList.SelectedItems.Cast<ListViewItem>()).Tag);
            field.Text = " ";
            Button("Save").PerformClick();
            master.Controls.Find("masterField1", true).Single().Text = "A";
            Assert.Equal(T("MasterError"), master.Controls.Find("masterFeedback", true).Single().Text);
            field.Text = "Kho mẫu";
            search.Text = "3";
            using (var cancel = new System.Windows.Forms.Timer { Interval = 20 })
            {
                cancel.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CloseDialog>().FirstOrDefault() is not { } prompt) return;
                    cancel.Stop();
                    prompt.DialogResult = DialogResult.Cancel;
                };
                cancel.Start();
                masterList.Items[0].Selected = true;
                Application.DoEvents();
                Assert.False(cancel.Enabled);
            }
            Assert.Equal("Kho mẫu", field.Text);
            Assert.Equal(1, Assert.Single(masterList.SelectedItems.Cast<ListViewItem>()).Tag);
            Assert.Equal("3", search.Text);
            search.Text = "";
            Assert.True(Button("Save").Enabled);
            Button("Save").PerformClick();
            Assert.False(Button("Save").Enabled);
            Assert.Equal(3, tabs.Pages.Count);
            Assert.Equal("Kho mẫu", masterList.Items[0].SubItems[1].Text);
            var date = first.Controls.Find("documentDate", true).Single();
            var originalDate = date.Text;
            date.Text = "31/02/2026";
            Button("Documents").PerformClick();
            using (var answer = new System.Windows.Forms.Timer { Interval = 20 })
            {
                answer.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CloseDialog>().FirstOrDefault() is not { } prompt) return;
                    answer.Stop();
                    prompt.DialogResult = DialogResult.Yes;
                };
                answer.Start();
                shell.Close();
            }
            Assert.False(shell.IsDisposed);
            Assert.Same(first, tabs.SelectedPage);
            Assert.True(date.ContainsFocus);
            title.Text = "Kho";
            var feedback = first.Controls.Find("validation", true).Single();
            Assert.Contains(MyWHMS.WinForms.ViewModels.DocumentSample.Text("DateError"), feedback.Text);
            title.Text = "";
            Assert.Contains(MyWHMS.WinForms.ViewModels.DocumentSample.Text("TitleError"), feedback.Text);
            Assert.Contains("2", feedback.Text);
            title.Text = original;
            date.Text = originalDate;
            Button("Documents").PerformClick();
            Button("Close").PerformClick();
            Button("Documents").PerformClick();
            Assert.NotSame(list, tabs.SelectedPage);
            Assert.True(list.IsDisposed);
            var grid = (DocumentGrid)first.Controls.Find("documentLines", true).Single();
            var fonts = new[] { shell.Font, ((KryptonForm)shell).Font, ((KryptonTextBox)field).TextBox.Font,
                masterList.ListView.Font, grid.DefaultCellStyle.Font, grid.Font };
            Assert.True(fonts.All(f => f?.SizeInPoints == 10.5F),
                string.Join(", ", fonts.Select(f => f == null ? "null" : f.Name + " " + f.SizeInPoints)));
            Assert.DoesNotContain(tabs.Pages.Cast<KryptonPage>(), p => p.Text.EndsWith("*", StringComparison.Ordinal));
            CheckPanelModes(shell);
        });
    }

    [Fact]
    public void AwaitedStaFailureReachesTheRunner()
    {
        var expected = new InvalidOperationException("failure after await");
        var actual = Assert.Throws<InvalidOperationException>(() => RunShellAsync(async (_, _, _, _) =>
        {
            await Task.Yield();
            throw expected;
        }));
        Assert.Same(expected, actual);
    }

    [Fact]
    public void PendingStaCallbackTimeoutDisposesFixtureAndExitsThread()
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Form? fixture = null;
        Thread? sta = null;
        Assert.Throws<TimeoutException>(() => RunShellAsync(async (form, _, _, _) =>
        {
            fixture = form;
            sta = Thread.CurrentThread;
            await pending.Task;
        }, TimeSpan.FromSeconds(2)));
        Assert.True(fixture?.IsDisposed);
        Assert.False(sta?.IsAlive);
        pending.SetResult(true);
    }

    [Fact]
    public void ClosingShellBeforeAwaitedInspectionCompletesFailsTheHarness()
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.Throws<InvalidOperationException>(() => RunShellAsync(async (form, _, _, _) =>
        {
            form.Close();
            await pending.Task;
        }));
    }

    internal static void RunShell(Action<Form, string, KryptonNavigator, Func<string, KryptonRibbonGroupButton>> inspect) =>
        RunShellAsync((form, root, tabs, button) =>
        {
            inspect(form, root, tabs, button);
            return Task.CompletedTask;
        });

    internal static void RunShellAsync(
        Func<Form, string, KryptonNavigator, Func<string, KryptonRibbonGroupButton>, Task> inspect,
        TimeSpan? timeout = null, Uri? server = null, Func<MyWHMS.WinForms.ViewModels.IApplicationUpdater>? updater = null,
        string uiCulture = UiLanguagePreferenceStore.Vietnamese)
    {
        var bound = timeout ?? TimeSpan.FromSeconds(30);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, true);
                Application.EnableVisualStyles();
                if (server != null)
                {
                    Directory.CreateDirectory(root);
                    File.WriteAllText(Path.Combine(root, "client.settings.json"),
                        System.Text.Json.JsonSerializer.Serialize(new { Server = new { BaseUrl = server.AbsoluteUri } }));
                }
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(uiCulture);
                var preference = new UiLanguagePreferenceStore(root);
                var language = new UiLanguageContext(uiCulture, preference, false);
                using var client = new ClientBootstrapper(AppDomain.CurrentDomain.BaseDirectory, root, language, null, updater);
                using var timer = new System.Windows.Forms.Timer { Interval = (int)bound.TotalMilliseconds };
                bool finished = false;
                ShellForm? fixture = null;

                void Finish(Exception? error)
                {
                    if (finished) return;
                    finished = true;
                    timer.Stop();
                    Application.Idle -= Inspect;
                    failure = error;
                    if (failure == null)
                    {
                        try
                        {
                            fixture!.Close();
                            if (!fixture.IsDisposed)
                                throw new InvalidOperationException("Workbench did not close after inspection.");
                        }
                        catch (Exception closeError) { failure = closeError; }
                    }

                    if (failure != null)
                    {
                        try { (fixture ?? Application.OpenForms.OfType<ShellForm>().SingleOrDefault())?.Dispose(); }
                        finally { Application.ExitThread(); }
                    }
                }

                async void Inspect(object? sender, EventArgs e)
                {
                    Application.Idle -= Inspect;
                    try
                    {
                        fixture = Application.OpenForms.OfType<ShellForm>().Single();
                        var ribbon = Assert.Single(fixture.Controls.OfType<KryptonRibbon>());
                        Assert.Single(fixture.Controls.Find("navigationTree", true));
                        var tabs = Assert.IsType<KryptonNavigator>(Assert.Single(fixture.Controls.Find("workspace", true)));
                        KryptonRibbonGroupButton Button(string key)
                        {
                            if (finished || fixture.IsDisposed)
                                throw new ObjectDisposedException(nameof(ShellForm));
                            return ribbon.RibbonTabs[0].Groups.Cast<KryptonRibbonGroup>()
                                .SelectMany(g => g.Items.Cast<KryptonRibbonGroupTriple>())
                                .SelectMany(g => g.Items!.Cast<KryptonRibbonGroupButton>())
                                .Single(b => b.TextLine1 == T(key));
                        }

                        await inspect(fixture, root, tabs, Button);
                        Finish(null);
                    }
                    catch (Exception ex) { Finish(ex); }
                }

                timer.Tick += (_, _) => Finish(new TimeoutException($"Workbench inspection exceeded {bound}."));
                Application.Idle += Inspect;
                timer.Start();
                try
                {
                    client.Run();
                    if (!finished)
                        throw new InvalidOperationException("Workbench exited before the inspection task completed.");
                }
                finally
                {
                    finished = true;
                    timer.Stop();
                    Application.Idle -= Inspect;
                }
            }
            catch (Exception ex) { failure ??= ex; }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (Exception ex) { failure ??= ex; }
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(bound + TimeSpan.FromSeconds(5)),
            "Workbench STA did not exit within the inspection and cleanup allowance. Its message pump may be blocked.");
        if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
