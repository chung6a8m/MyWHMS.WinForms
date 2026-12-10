using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Input;
using Krypton.Toolkit;

namespace MyWHMS.WinForms.Views.Bindings;

internal sealed class ViewBindings : IDisposable
{
    private readonly CancellationTokenSource scope;
    private readonly WinFormsDispatcher dispatcher;
    private readonly Action<Exception> reportError;
    // Each supported target has exactly one bound property or event.
    private readonly Dictionary<object, Action> detach = new();
    private bool disposed;

    internal ViewBindings(Control owner, CancellationToken lifetime, Action<Exception> reportError)
    {
        if (!owner.IsHandleCreated || owner.InvokeRequired)
            throw new InvalidOperationException("View bindings require a handle on the UI thread.");
        scope = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        dispatcher = new WinFormsDispatcher(owner, scope.Token);
        this.reportError = reportError;
    }

    internal void BindText(KryptonTextBox control, INotifyPropertyChanged source, string propertyName)
    {
        RemoveBinding(control);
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
        var binding = new ToolkitCommandBinding(source, command, parameter, dispatcher, reportError);
        detach.Add(source, binding.Dispose);
        binding.Refresh();
        return binding;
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
