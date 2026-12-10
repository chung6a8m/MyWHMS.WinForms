using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Krypton.Ribbon;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CommunityToolkit.Mvvm.Input;
using Krypton.Toolkit;
using MyWHMS.WinForms.Views.Bindings;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class ViewBindingTests
{
    internal sealed class TextSource : INotifyPropertyChanged
    {
        private PropertyChangedEventHandler? changed;
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add => changed += value;
            remove => changed -= value;
        }

        internal int Subscribers => changed?.GetInvocationList().Length ?? 0;
        internal int Writes { get; private set; }
        internal string Value = "Đơn mua 01";
        public string Text
        {
            get => Value;
            set
            {
                if (Value == value) return;
                Value = value;
                Writes++;
                Notify(nameof(Text));
            }
        }

        internal void Notify(string? name) => changed?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    [Fact]
    public void InitialTextAndRoundTripPreserveVerbatimInput()
    {
        ShellTests.RunShell((shell, _, _, _) =>
        {
            using var text = new KryptonTextBox { Text = "old control" };
            shell.Controls.Add(text);
            using var bindings = Create(shell);
            var model = new TextSource();
            bindings.BindText(text, model, nameof(model.Text));
            Assert.Equal("Đơn mua 01", text.Text);
            Assert.Equal(0, model.Writes);
            text.Text = "1,";
            Assert.Equal("1,", model.Text);
            text.Text = "   ";
            Assert.Equal("   ", model.Text);
            Assert.Equal(2, model.Writes);
            model.Value = "  Đơn  ";
            model.Notify(null);
            Assert.Equal("  Đơn  ", text.Text);
            Assert.Equal(2, model.Writes);
        });
    }

    [Fact]
    public void NamedAndGlobalNotificationsRefreshOnlyTheBoundView()
    {
        ShellTests.RunShell((shell, _, _, _) =>
        {
            using var label = new KryptonLabel();
            using var unrelated = new KryptonLabel { Text = "unrelated" };
            using var bindings = Create(shell);
            var model = new TextSource();
            int changes = 0;
            label.TextChanged += (_, _) => changes++;
            bindings.BindLabel(label, model, nameof(model.Text));
            Assert.Equal("Đơn mua 01", label.Text);
            model.Value = "named";
            model.Notify("Unrelated");
            Assert.Equal("Đơn mua 01", label.Text);
            model.Notify(nameof(model.Text));
            Assert.Equal("named", label.Text);
            model.Value = "global";
            model.Notify("");
            Assert.Equal("global", label.Text);
            model.Value = "null";
            model.Notify(null);
            Assert.Equal("null", label.Text);
            Assert.Equal("unrelated", unrelated.Text);
            Assert.Equal(4, changes);
        });
    }

    [Fact]
    public void RebindingDetachesThePreviousSource()
    {
        ShellTests.RunShell((shell, _, _, _) =>
        {
            using var label = new KryptonLabel();
            using var text = new KryptonTextBox();
            shell.Controls.Add(text);
            using var bindings = Create(shell);
            var old = new TextSource();
            var next = new TextSource { Value = "new" };
            bindings.BindLabel(label, old, nameof(old.Text));
            bindings.BindText(text, old, nameof(old.Text));
            bindings.BindText(text, next, nameof(next.Text));
            old.Text = "independent";
            Assert.Equal("independent", label.Text);
            Assert.Equal("new", text.Text);
            text.Text = "  1, ";
            Assert.Equal("  1, ", next.Text);
            Assert.Equal("independent", old.Text);
        });
    }

    [Fact]
    public void SharedCommandSourcesRefreshAndRecheckEligibility()
    {
        ShellTests.RunShell((shell, _, _, _) =>
        {
            using var source = new KryptonCommand();
            using var button = new KryptonButton { KryptonCommand = source };
            shell.Controls.Add(button);
            var ribbon = Assert.Single(shell.Controls.OfType<KryptonRibbon>());
            var group = new KryptonRibbonGroup();
            var items = new KryptonRibbonGroupTriple();
            var item = new KryptonRibbonGroupButton { KryptonCommand = source };
            items.Items!.Add(item);
            group.Items.Add(items);
            ribbon.RibbonTabs[0].Groups.Add(group);
            ribbon.PerformLayout();
            ribbon.Update();
            using var bindings = Create(shell);
            var seen = new List<string?>();
            bool allowed = false;
            string? parameter = "A";
            var command = new RelayCommand<string>(seen.Add, key => allowed && key != null);
            var projection = bindings.BindCommand(source, command, () => parameter);
            Assert.False(button.Enabled);
            // The Ribbon renderer reads the attached command's Enabled, while the item keeps its local Enabled.
            Assert.False(item.KryptonCommand!.Enabled);
            allowed = true;
            command.NotifyCanExecuteChanged();
            Assert.True(button.Enabled);
            Assert.True(item.KryptonCommand!.Enabled);
            button.PerformClick();
            parameter = "B";
            projection.Refresh();
            item.PerformClick();
            parameter = null;
            projection.Refresh();
            Assert.False(button.Enabled);
            parameter = "A";
            projection.Refresh();
            allowed = false;
            item.PerformClick();
            Assert.Equal(new[] { "A", "B" }, seen);
            item.KryptonCommand = null;
        });
    }

    [Theory]
    [InlineData("fault")]
    [InlineData("cancellation fault")]
    [InlineData("canceled")]
    public void AsyncSettlementReportsOnlyFaultsAndAllowsExplicitRetry(string outcome)
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var source = new KryptonCommand();
            using var text = new KryptonTextBox();
            shell.Controls.Add(text);
            var errors = new List<Exception>();
            using var bindings = Create(shell, errors.Add);
            var model = new TextSource { Value = " 1, " };
            bindings.BindText(text, model, nameof(model.Text));
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            int calls = 0;
            var projection = bindings.BindCommand(source, new AsyncRelayCommand(() =>
                ++calls == 1 ? pending.Task : Task.CompletedTask), () => null);
            var first = projection.ExecuteAsync();
            Assert.False(source.Enabled);
            await projection.ExecuteAsync();
            Assert.Equal(1, calls);
            Exception? expectedError = outcome switch
            {
                "fault" => new InvalidOperationException("controlled failure"),
                "cancellation fault" => new OperationCanceledException("controlled fault"),
                "canceled" => null,
                _ => throw new ArgumentOutOfRangeException(nameof(outcome))
            };
            if (expectedError == null)
                pending.SetCanceled();
            else
                pending.SetException(expectedError);
            await first;
            Assert.True(source.Enabled);
            Assert.Equal(" 1, ", text.Text);
            await projection.ExecuteAsync();
            Assert.Equal(2, calls);
            if (expectedError == null)
                Assert.Empty(errors);
            else
                Assert.Same(expectedError, Assert.Single(errors));
        });
    }

    [Fact]
    public void CancellationExceptionResolvingParameterReportsOnceAndAllowsExplicitRetry()
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var source = new KryptonCommand();
            var errors = new List<Exception>();
            using var bindings = Create(shell, errors.Add);
            var fault = new OperationCanceledException("parameter resolution failed");
            bool failParameter = false;
            var parameters = new List<string?>();
            var command = new AsyncRelayCommand<string>(value =>
            {
                parameters.Add(value);
                return Task.CompletedTask;
            });
            var projection = bindings.BindCommand(source, command, () => failParameter ? throw fault : "A");

            failParameter = true;
            await projection.ExecuteAsync();
            Assert.Empty(parameters);
            Assert.Same(fault, Assert.Single(errors));

            failParameter = false;
            projection.Refresh();
            Assert.True(source.Enabled);
            await projection.ExecuteAsync();
            Assert.Equal("A", Assert.Single(parameters));
            Assert.Same(fault, Assert.Single(errors));
        });
    }

    [Fact]
    public void WorkerNotificationAndQueuedCallbackRespectUiLifetime()
    {
        ShellTests.RunShellAsync(async (shell, _, _, _) =>
        {
            using var source = new KryptonCommand();
            using var button = new KryptonButton { KryptonCommand = source };
            shell.Controls.Add(button);
            using var bindings = Create(shell);
            using var lifetime = new CancellationTokenSource();
            var dispatcher = new WinFormsDispatcher(shell, lifetime.Token);
            int owner = Thread.CurrentThread.ManagedThreadId;
            var canRun = false;
            var workerCommand = new RelayCommand(() => { }, () => canRun);
            bindings.BindCommand(source, workerCommand, () => null);
            var enabledAgain = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            button.EnabledChanged += (_, _) =>
            {
                if (button.Enabled) enabledAgain.TrySetResult(Thread.CurrentThread.ManagedThreadId);
            };
            await Task.Run(() => { canRun = true; workerCommand.NotifyCanExecuteChanged(); });
            Assert.Equal(owner, await enabledAgain.Task);
            int late = 0;
            Assert.True(dispatcher.TryPost(() => late++));
            lifetime.Cancel();
            bindings.Dispose();
            await Task.Yield();
            Assert.Equal(0, late);
            Assert.False(dispatcher.TryPost(() => late++));
        });
    }

    [Fact]
    public void InvalidPropertyNamesIdentifyTheSourceAndProperty()
    {
        ShellTests.RunShell((shell, _, _, _) =>
        {
            using var bindings = Create(shell);
            using var label = new KryptonLabel();
            using var text = new KryptonTextBox();
            var model = new TextSource();
            var read = Assert.Throws<ArgumentException>(() => bindings.BindLabel(label, model, "MissingResult"));
            var write = Assert.Throws<ArgumentException>(() => bindings.BindText(text, model, "MissingInput"));
            Assert.Contains("MissingResult", read.Message);
            Assert.Contains("MissingInput", write.Message);
            Assert.Contains(nameof(TextSource), read.Message);
            Assert.Contains(nameof(TextSource), write.Message);
            Assert.Equal(0, model.Subscribers);
        });
    }

    internal static ViewBindings Create(Control owner, Action<Exception>? report = null) =>
        new(owner, CancellationToken.None,
            report ?? (error => throw new InvalidOperationException("Unexpected binding failure", error)));
}
