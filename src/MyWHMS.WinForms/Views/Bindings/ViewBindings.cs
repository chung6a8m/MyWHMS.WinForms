using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Input;
using Krypton.Toolkit;
using KGyBindings = KGySoft.ComponentModel.CommandBindingsCollection;

namespace MyWHMS.WinForms.Views.Bindings;

internal enum ViewBindingMode { Native, KGySoft }

internal sealed class ViewBindings : IDisposable
{
    private readonly CancellationTokenSource scope;
    private readonly WinFormsDispatcher dispatcher;
    private readonly ViewBindingMode mode;
    private readonly Action<Exception> reportError;
    // Each supported target has exactly one bound property or event.
    private readonly Dictionary<object, Action> detach = new();
    private bool disposed;

    internal ViewBindings(Control owner, CancellationToken lifetime, ViewBindingMode mode, Action<Exception> reportError)
    {
        if (!owner.IsHandleCreated || owner.InvokeRequired)
            throw new InvalidOperationException("View bindings require a handle on the UI thread.");
        scope = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        dispatcher = new WinFormsDispatcher(owner, scope.Token);
        this.mode = mode;
        this.reportError = reportError;
    }

    internal void BindText(KryptonTextBox control, INotifyPropertyChanged source, string propertyName)
    {
        RemoveBinding(control);
        if (mode == ViewBindingMode.KGySoft)
        {
            var property = StringProperty(source, propertyName);
            var bindings = new KGyBindings();
            try { bindings.AddTwoWayPropertyBinding(source, propertyName, control, nameof(control.Text)); }
            catch { bindings.Dispose(); throw; }
            detach.Add(control, OnChange(source, args =>
            {
                if (string.IsNullOrEmpty(args.PropertyName)) control.Text = Read(property, source);
            }, bindings.Dispose));
            return;
        }

        StringProperty(source, propertyName);
        // Own the one-item list so removing the binding can also release its item notifications.
        var data = new BindingSource();
        data.Add(source);
        try
        {
            var binding = control.DataBindings.Add(nameof(control.Text), data, propertyName,
                true, DataSourceUpdateMode.OnPropertyChanged);
            binding.ReadValue();
            detach.Add(control, OnChange(source, args =>
            {
                if (string.IsNullOrEmpty(args.PropertyName)) binding.ReadValue();
            }, () =>
            {
                control.DataBindings.Remove(binding);
                data.Clear();
                data.Dispose();
            }));
        }
        catch
        {
            data.Clear();
            data.Dispose();
            throw;
        }
    }

    internal void BindLabel(KryptonLabel control, INotifyPropertyChanged source, string propertyName)
    {
        RemoveBinding(control);
        var property = StringProperty(source, propertyName);
        if (mode == ViewBindingMode.KGySoft)
        {
            var bindings = new KGyBindings();
            try { bindings.AddPropertyBinding(source, propertyName, nameof(control.Text), control); }
            catch { bindings.Dispose(); throw; }
            detach.Add(control, OnChange(source, args =>
            {
                if (string.IsNullOrEmpty(args.PropertyName)) control.Text = Read(property, source);
            }, bindings.Dispose));
            return;
        }

        control.Text = Read(property, source);
        detach.Add(control, OnChange(source, args =>
        {
            if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == propertyName)
                control.Text = Read(property, source);
        }));
    }

    internal ToolkitCommandBinding BindCommand(KryptonCommand source, ICommand command, Func<object?> parameter)
    {
        RemoveBinding(source);
        var binding = new ToolkitCommandBinding(source, command, parameter, dispatcher, reportError,
            execute => SubscribeExecute(source, execute));
        detach.Add(source, binding.Dispose);
        binding.Refresh();
        return binding;
    }

    private Action SubscribeExecute(KryptonCommand source, Action execute)
    {
        if (mode == ViewBindingMode.KGySoft)
        {
            var bindings = new KGyBindings();
            try { bindings.Add(execute).AddSource(source, nameof(source.Execute)); }
            catch { bindings.Dispose(); throw; }
            return bindings.Dispose;
        }

        void Execute(object? sender, EventArgs e) => execute();
        source.Execute += Execute;
        return () => source.Execute -= Execute;
    }

    private Action OnChange(INotifyPropertyChanged source, Action<PropertyChangedEventArgs> update, Action? cleanup = null)
    {
        void Changed(object? sender, PropertyChangedEventArgs args)
        {
            if (!dispatcher.IsLive) return;
            try { update(args); }
            catch (Exception error) { reportError(error); }
        }

        source.PropertyChanged += Changed;
        return () =>
        {
            source.PropertyChanged -= Changed;
            cleanup?.Invoke();
        };
    }

    private static PropertyDescriptor StringProperty(object source, string propertyName)
    {
        var property = TypeDescriptor.GetProperties(source)[propertyName];
        if (property?.PropertyType != typeof(string))
            throw new ArgumentException($"Expected a string property '{propertyName}' on {source.GetType().Name}.", nameof(propertyName));
        return property;
    }

    private static string Read(PropertyDescriptor property, object source) => (string?)property.GetValue(source) ?? "";

    private void RemoveBinding(object target)
    {
        if (disposed) throw new ObjectDisposedException(nameof(ViewBindings));
        if (!detach.TryGetValue(target, out var release)) return;
        detach.Remove(target);
        release();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        scope.Cancel();
        foreach (var release in detach.Values) release();
        detach.Clear();
        scope.Dispose();
    }
}
