using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class BindingLifecycleTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitCancelSuppressesLateSuccessAndFaultUntilSettlement(bool fault)
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var session = new PageSession("trial", 0);
            var loader = new ControlledLoader();
            using var view = Host(shell, session, loader.Load);
            var input = Find<KryptonTextBox>(view, "bindingInput");
            input.Text = "  1, ";
            var load = Find<KryptonButton>(view, "bindingLoad");
            var cancel = Find<KryptonButton>(view, "bindingCancel");
            var model = view.ViewModel;
            load.PerformClick();
            var operation = model.LoadCommand.ExecutionTask!;
            Assert.False(load.Enabled);
            Assert.True(cancel.Enabled);
            cancel.PerformClick();
            Assert.True(loader.Token.IsCancellationRequested);
            Assert.False(cancel.Enabled);
            Assert.False(model.LoadCommand.CanExecute("A"));
            view.LoadUiCommand.PerformExecute();
            Assert.Equal(1, loader.Calls);
            loader.Settle(fault);
            await operation;
            Assert.Empty(model.ResultText);
            Assert.Empty(model.ErrorText);
            Assert.Equal("  1, ", input.Text);
            Assert.True(load.Enabled);
            load.PerformClick();
            loader.Settle(false, "retry");
            await model.LoadCommand.ExecutionTask!;
            Assert.Equal("retry", Find<KryptonLabel>(view, "bindingResult").Text);
            Assert.Equal(2, loader.Calls);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void IgnoringCancellationCannotOverwriteNewSelectionOrContext(bool changeContext, bool lateFault)
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var session = new PageSession("trial", 0);
            var loader = new ControlledLoader();
            using var view = Host(shell, session, loader.Load);
            var model = view.ViewModel;
            var load = Find<KryptonButton>(view, "bindingLoad");
            load.PerformClick();
            var first = model.LoadCommand.ExecutionTask!;
            if (changeContext) model.ChangeContext("context 2");
            else Find<KryptonComboBox>(view, "bindingSelection").SelectedIndex = 1;
            Assert.True(loader.Token.IsCancellationRequested);
            Assert.False(load.Enabled);
            view.LoadUiCommand.PerformExecute();
            Assert.Equal(1, loader.Calls);
            loader.Settle(lateFault, "obsolete A");
            await first;
            Assert.Empty(model.ResultText);
            Assert.Empty(model.ErrorText);
            Find<KryptonComboBox>(view, "bindingSelection").SelectedIndex = 1;
            Assert.True(load.Enabled);
            load.PerformClick();
            Assert.Equal("B", loader.Key);
            loader.Settle(false, "current B");
            await model.LoadCommand.ExecutionTask!;
            Assert.Equal("current B", model.ResultText);
            Assert.Empty(model.ErrorText);
            Assert.Equal(2, loader.Calls);
        });
    }

    [Fact]
    public void TokenRespectingLoaderAndCurrentFailureRecover()
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var session = new PageSession("trial", 0);
            int calls = 0;
            async Task<string> Load(string key, CancellationToken token)
            {
                if (++calls == 1) await Task.Delay(Timeout.Infinite, token);
                if (calls == 2) throw new InvalidOperationException();
                return key;
            }

            using var view = Host(shell, session, Load);
            var model = view.ViewModel;
            var input = Find<KryptonTextBox>(view, "bindingInput");
            input.Text = "1, ";
            var load = Find<KryptonButton>(view, "bindingLoad");
            load.PerformClick();
            Find<KryptonButton>(view, "bindingCancel").PerformClick();
            await model.LoadCommand.ExecutionTask!;
            Assert.Empty(model.ErrorText);
            int errors = 0;
            model.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(model.ErrorText) && model.ErrorText.Length > 0) errors++;
            };
            load.PerformClick();
            await model.LoadCommand.ExecutionTask!;
            Assert.NotEmpty(Find<KryptonLabel>(view, "bindingError").Text);
            Assert.Equal(1, errors);
            Assert.Equal("1, ", input.Text);
            load.PerformClick();
            await model.LoadCommand.ExecutionTask!;
            Assert.Equal("A", model.ResultText);
            Assert.Empty(model.ErrorText);
            Assert.Equal(1, errors);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosedAndReopenedSameRecordRejectsOldCompletion(bool fault)
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var workspace = new Workspace("trial", "local");
            var first = workspace.Open("trial", 0);
            var loader = new ControlledLoader();
            using var old = Host(shell, first, loader.Load);
            var oldModel = old.ViewModel;
            Find<KryptonButton>(old, "bindingLoad").PerformClick();
            var task = oldModel.LoadCommand.ExecutionTask!;
            workspace.Close(first);
            old.Dispose();
            Assert.True(loader.Token.IsCancellationRequested);
            var second = workspace.Open("trial", 0);
            Assert.Equal(first.Id, second.Id);
            Assert.NotEqual(first.Key, second.Key);
            using var reopened = Host(shell, second, (_, _) => Task.FromResult("replacement"));
            var text = Find<KryptonTextBox>(reopened, "bindingInput");
            text.Text = "new input";
            Find<KryptonButton>(reopened, "bindingLoad").PerformClick();
            await reopened.ViewModel.LoadCommand.ExecutionTask!;
            loader.Settle(fault);
            await task;
            Assert.Empty(oldModel.ResultText);
            Assert.Empty(oldModel.ErrorText);
            Assert.Equal("new input", text.Text);
            Assert.Equal("replacement", reopened.ViewModel.ResultText);
            Assert.Empty(reopened.ViewModel.ErrorText);
        });
    }

    [Fact]
    public void TwentyDisposeCyclesDetachLiveSources()
    {
        ShellTests.RunShell((shell, _, _, _) =>
        {
            var model = new ViewBindingTests.TextSource();
            var toolkit = new CountingCommand();
            using var source = new KryptonCommand();
            var modelBaseline = model.Subscribers;
            var commandBaseline = toolkit.Subscribers;
            for (int i = 0; i < 20; i++)
            {
                using var input = new KryptonTextBox();
                using var label = new KryptonLabel();
                shell.Controls.Add(input);
                using (var bindings = ViewBindingTests.Create(shell))
                {
                    bindings.BindLabel(label, model, nameof(model.Text));
                    bindings.BindText(input, model, nameof(model.Text));
                    bindings.BindCommand(source, toolkit, () => null);
                    input.Text = $"  {i}, ";
                    Assert.Equal(input.Text, label.Text);
                    Assert.Equal(2 * i + 1, model.Writes);
                    source.PerformExecute();
                    Assert.Equal(i + 1, toolkit.Calls);
                }
                Assert.Equal(modelBaseline, model.Subscribers);
                Assert.Equal(commandBaseline, toolkit.Subscribers);
                source.PerformExecute();
                model.Text += "detached";
                Assert.DoesNotContain("detached", label.Text);
                Assert.DoesNotContain("detached", input.Text);
                Assert.Equal(i + 1, toolkit.Calls);
                // Count the independent model edit as well as each in-view edit.
                Assert.Equal(2 * (i + 1), model.Writes);
            }
        });
    }

    [Fact]
    public void HandleRecreationReprojectsWithoutRestartingOrDuplicatingCallbacks()
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            var loader = new ControlledLoader();
            using var session = new PageSession("trial", 0);
            using var view = Host(shell, session, loader.Load);
            var model = view.ViewModel;
            Find<KryptonButton>(view, "bindingLoad").PerformClick();
            var pending = model.LoadCommand.ExecutionTask!;
            typeof(Control).GetMethod("RecreateHandle", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(view, null);
            Assert.False(loader.Token.IsCancellationRequested);
            Assert.False(Find<KryptonButton>(view, "bindingLoad").Enabled);
            Assert.Equal(1, loader.Calls);
            var label = Find<KryptonLabel>(view, "bindingResult");
            int projections = 0;
            label.TextChanged += (_, _) => projections++;
            loader.Settle(false, "current");
            await pending;
            Assert.Equal("current", label.Text);
            Assert.Equal(1, projections);
            Find<KryptonButton>(view, "bindingLoad").PerformClick();
            Assert.Equal(2, loader.Calls);
            loader.Settle(false, "next");
            await model.LoadCommand.ExecutionTask!;
            Assert.Equal(2, projections);
        });
    }

    [Fact]
    public void TwoTrialPagesKeepCommandsAndInputIndependent()
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var firstPage = new PageSession("BindingNative", 1);
            using var secondPage = new PageSession("BindingNative", 2);
            using var first = Host(shell, firstPage, (_, _) => Task.FromResult("first"));
            using var second = Host(shell, secondPage, (_, _) => Task.FromResult("second"));
            Find<KryptonTextBox>(first, "bindingInput").Text = "first 1,";
            Find<KryptonTextBox>(second, "bindingInput").Text = "  second  ";
            Find<KryptonButton>(second, "bindingLoad").PerformClick();
            await second.ViewModel.LoadCommand.ExecutionTask!;
            Assert.Null(first.ViewModel.LoadCommand.ExecutionTask);
            Assert.Null(first.LoadRibbonCommand.ImageSmall);
            Assert.Equal("first 1,", first.ViewModel.InputText);
            Assert.Equal("  second  ", second.ViewModel.InputText);
            Assert.Equal("second", second.ViewModel.ResultText);
        });
    }

    [Fact]
    public void SwitchingActiveTrialPageDisconnectsOldRibbonCommand()
    {
        ShellTests.RunShellAsync(async (_, _, tabs, button) =>
        {
            var load = button("BindingRibbonLoad");
            Assert.False(load.Enabled);
            button("BindingNative").PerformClick();
            var first = (BindingPreviewView)tabs.SelectedPage!.Controls[0];
            Assert.Same(first.LoadRibbonCommand, load.KryptonCommand);
            var loadButton = Find<KryptonButton>(first, "bindingLoad");
            Assert.True(loadButton.Visible);
            var originalIcon = Assert.IsType<System.Drawing.Bitmap>(load.KryptonCommand!.ImageSmall);
            Assert.Null(first.LoadUiCommand.ImageSmall);
            button("Dark").PerformClick();
            var darkIcon = Assert.IsType<System.Drawing.Bitmap>(load.KryptonCommand!.ImageSmall);
            Assert.NotSame(originalIcon, darkIcon);
            Assert.Same(load.ImageSmall, darkIcon);
            var bounds = loadButton.RectangleToScreen(loadButton.ClientRectangle);
            for (Control? parent = loadButton.Parent; parent != null; parent = parent.Parent)
                bounds.Intersect(parent.RectangleToScreen(parent.ClientRectangle));
            Assert.True(bounds.Height >= 24, $"The visible trial Load button is clipped to {bounds.Height}px.");
            Assert.False(button("Save").Enabled);

            button("Documents").PerformClick();
            Assert.Null(load.KryptonCommand);
            Assert.False(load.Enabled);
            load.PerformClick();
            Assert.Null(first.ViewModel.LoadCommand.ExecutionTask);
            Assert.Null(first.LoadRibbonCommand.ImageSmall);

            button("BindingNative").PerformClick();
            Assert.Same(first, tabs.SelectedPage!.Controls[0]);
            Assert.Same(first.LoadRibbonCommand, load.KryptonCommand);
            int calls = 0;
            first.LoadRibbonCommand.Execute += (_, _) => calls++;
            load.PerformClick();
            await first.ViewModel.LoadCommand.ExecutionTask!;
            Assert.Equal(1, calls);
            button("Close").PerformClick();
            Assert.True(first.IsDisposed);
            Assert.Null(load.KryptonCommand);
            Assert.False(load.Enabled);
        });
    }

    private static BindingPreviewView Host(Form shell, PageSession page,
        Func<string, CancellationToken, Task<string>> load)
    {
        var view = new BindingPreviewView(page, load);
        shell.Controls.Add(view);
        view.BringToFront();
        return view;
    }

    private static T Find<T>(Control root, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(root.Controls.Find(name, true)));

    private sealed class ControlledLoader
    {
        private TaskCompletionSource<string> pending = null!;
        internal int Calls { get; private set; }
        internal string? Key { get; private set; }
        internal CancellationToken Token { get; private set; }

        internal Task<string> Load(string key, CancellationToken token)
        {
            Calls++;
            Key = key;
            Token = token;
            pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            return pending.Task;
        }

        internal void Settle(bool fault, string value = "late")
        {
            if (fault) pending.SetException(new InvalidOperationException("fixture failure"));
            else pending.SetResult(value);
        }
    }

    private sealed class CountingCommand : System.Windows.Input.ICommand
    {
        private EventHandler? changed;
        public event EventHandler? CanExecuteChanged
        {
            add => changed += value;
            remove => changed -= value;
        }

        internal int Subscribers => changed?.GetInvocationList().Length ?? 0;
        internal int Calls { get; private set; }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Calls++;
    }
}
