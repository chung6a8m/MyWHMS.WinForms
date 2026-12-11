using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyWHMS.WinForms.Integration;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.ViewModels;

internal sealed class PurchasingMasterEditor : ObservableObject
{
    private readonly SessionBinding owner;
    private readonly IClientSession session;
    private readonly IPurchasingMasterApi api;
    private readonly CancellationToken lifetime;
    private readonly Dictionary<string, object?> values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> labels = new(StringComparer.Ordinal);
    private MasterRow? saved;
    private MasterChange? unresolved;
    private bool hasEditor;
    private bool reading;
    private bool awaitingWarehouseCreateScope;
    private string message = "";

    internal PurchasingMasterEditor(MasterDefinition definition, SessionBinding owner, IClientSession session,
        IPurchasingMasterApi api, CancellationToken lifetime)
    {
        Definition = definition;
        this.owner = owner;
        this.session = session;
        this.api = api;
        this.lifetime = lifetime;
        Save = new AsyncRelayCommand(SaveCoreAsync, () => CanSave);
        Save.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Save.IsRunning) && !lifetime.IsCancellationRequested)
                OnPropertyChanged(nameof(CanSave));
        };
    }

    internal MasterDefinition Definition { get; }
    internal SessionContext? Context => session.Context is { } context && ReferenceEquals(context.Binding, owner) &&
        !lifetime.IsCancellationRequested ? context : null;
    internal IAsyncRelayCommand Save { get; }
    internal int? Id { get; private set; }
    internal Operation Submission { get; private set; }
    internal bool NeedsRefresh { get; private set; }
    internal int SaveVersion { get; private set; }
    internal string? ErrorField { get; private set; }
    internal bool IsDirty => hasEditor && !NeedsRefresh &&
        (Id == null || Definition.Fields.Any(Changed));
    internal bool BlocksClose => Submission is Operation.InFlight or Operation.OutcomeUnknown or Operation.Reconciling;
    internal bool CanBrowse => Definition.CanList(Context);
    internal bool CanShowEditor => hasEditor && CanBrowse && (Id is not int id || Definition.CanRetrieve(Context, id));
    internal bool CanStart => !BlocksClose && !reading && Definition.CanSave(Context, null);
    internal bool CanSelect => CanBrowse && !reading && !BlocksClose;
    internal bool CanCheckOutcome => CanShowEditor && Submission == Operation.OutcomeUnknown &&
        unresolved?.Id is int id && Definition.CanRetrieve(Context, id);
    internal bool CanEdit => CanShowEditor && !BlocksClose && !reading && !NeedsRefresh && Definition.CanSave(Context, Id);
    internal bool CanSave => CanEdit && IsDirty;
    internal string Message
    {
        get
        {
            string? restriction = !CanBrowse ? T(Context == null ? "MasterSessionRequired" : "SessionDenied")
                : hasEditor && !CanShowEditor ? T("SessionDenied") : null;
            if (Submission == Operation.OutcomeUnknown)
                return WithDetail(T(unresolved?.Id.HasValue == true ? "MasterUnknownUpdate" : "MasterUnknownCreate"),
                    restriction ?? message);
            if (NeedsRefresh) return WithDetail(T("MasterSavedNeedsRefresh"), restriction);
            return restriction ?? (message.Length != 0 ? message
                : !hasEditor ? T("MasterSelectRecord")
                : !BlocksClose && !Definition.CanSave(Context, Id) ? T("MasterReadOnly") : "");
        }
    }

    internal object? Value(string field) => values.TryGetValue(field, out var value) ? value : null;
    internal string? Label(string field) => labels.TryGetValue(field, out var label) ? label : null;
    private static string WithDetail(string status, string? detail) =>
        string.IsNullOrEmpty(detail) ? status : status + Environment.NewLine + detail;

    internal void Edit(string name, object? input, string? label = null)
    {
        var field = Definition.Fields.First(f => f.Name == name);
        if (!CanEdit || !field.CanWrite(Id == null) || Equals(Value(name), input)) return;
        values[name] = input;
        if (field.Kind == MasterFieldKind.Reference) labels[name] = label ?? "";
        message = "";
        ErrorField = null;
        Notify();
    }

    internal bool BeginNew()
    {
        if (!CanStart) return false;
        Adopt(null);
        if (Definition.IsWarehouse) message = T("MasterWarehouseCreateScope");
        Notify();
        return true;
    }

    internal async Task<bool> SelectAsync(int id)
    {
        if (!CanSelect || Context is not { } context) return false;
        reading = true;
        message = "";
        ErrorField = null;
        Notify();
        try
        {
            context = await RefreshNewWarehouseScopeAsync(context, id);
            if (!IsCurrent(context)) return false;
            var row = await api.RetrieveAsync(context, Definition, id, lifetime);
            if (!IsCurrent(context)) return false;
            Adopt(row);
            return true;
        }
        catch (BackendException error)
        {
            ReportError(error);
            return false;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            reading = false;
            Notify();
        }
    }

    internal async Task<bool> TrySaveAsync()
    {
        if (!CanSave || Save.IsRunning) return false;
        await Save.ExecuteAsync(null);
        return !lifetime.IsCancellationRequested && !IsDirty && !BlocksClose;
    }

    // The native master endpoints do not correlate a read to a specific submitted write.
    // This read reports the current server values while retaining the original command.
    internal async Task<string?> CheckOutcomeAsync()
    {
        if (!CanCheckOutcome || Context is not { } context || unresolved?.Id is not int id) return null;
        Submission = Operation.Reconciling;
        message = "";
        Notify();
        try
        {
            var row = await api.RetrieveAsync(context, Definition, id, lifetime);
            if (!IsCurrent(context)) return null;
            return string.Join(Environment.NewLine, Definition.Fields.Where(field => unresolved.Fields.ContainsKey(field.Name))
                .Select(field => T("MasterOutcomeField", T("MasterField" + field.Name),
                    Convert.ToString(unresolved.Fields[field.Name], CultureInfo.CurrentCulture) ?? "",
                    Convert.ToString(field.Read(row), CultureInfo.CurrentCulture) ?? "")));
        }
        catch (BackendException error)
        {
            ReportError(error);
            return null;
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            Submission = Operation.OutcomeUnknown;
            Notify();
        }
    }

    internal void SessionChanged() => Notify();

    private async Task SaveCoreAsync()
    {
        if (!CanSave || Context is not { } context) return;
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in Definition.Fields.Where(field => field.CanWrite(Id == null) && (Id == null || Changed(field))))
        {
            if (!field.TryValue(Value(field.Name), out var wire))
            {
                message = T("MasterFieldInvalid", T("MasterField" + field.Name));
                ErrorField = field.Name;
                Notify();
                return;
            }
            fields[field.Name] = wire;
        }
        var change = new MasterChange(Id, fields);
        bool acknowledged = false;
        Submission = Operation.InFlight;
        ErrorField = null;
        message = T("MasterSaving");
        Notify();

        try
        {
            int id = await api.SaveAsync(context, Definition, change, lifetime);
            if (lifetime.IsCancellationRequested) return;
            Id = id;
            acknowledged = true;
            // Record acknowledgement before any separate read can fail or become obsolete.
            NeedsRefresh = true;
            awaitingWarehouseCreateScope = Definition.IsWarehouse && change.Id == null;
            reading = true;
            Submission = Operation.Resolved;
            message = T("MasterSavedNeedsRefresh");
            Notify();
            if (Context is not { } latest) return;
            latest = await RefreshNewWarehouseScopeAsync(latest, id);
            if (!IsCurrent(latest) || !Definition.CanList(latest) || !Definition.CanRetrieve(latest, id)) return;
            var row = await api.RetrieveAsync(latest, Definition, id, lifetime);
            if (!IsCurrent(latest)) return;
            Adopt(row);
            message = T("MasterSavedServer");
        }
        catch (MasterOutcomeUnknownException)
        {
            unresolved = change;
            Submission = Operation.OutcomeUnknown;
            message = "";
        }
        catch (BackendException error)
        {
            if (NeedsRefresh)
                message = T("MasterSavedNeedsRefresh");
            else
            {
                Submission = Operation.None;
                ReportError(error);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        finally
        {
            reading = false;
            if (acknowledged) SaveVersion++;
            if (Submission == Operation.InFlight) Submission = Operation.None;
            Notify();
        }
    }

    private async Task<SessionContext> RefreshNewWarehouseScopeAsync(SessionContext context, int id)
    {
        if (awaitingWarehouseCreateScope && Id == id && !Definition.InScope(context, id) && IsCurrent(context))
            return await session.RefreshAsync(true, lifetime);
        return context;
    }

    private bool Changed(MasterField field) => field.CanWrite(Id == null) &&
        !Equals(Value(field.Name), saved != null ? Input(field, field.Read(saved)) : field.Initial);

    private static object? Input(MasterField field, object? value) =>
        field.Kind == MasterFieldKind.Integer ? Convert.ToString(value, CultureInfo.InvariantCulture) : value;

    private void Adopt(MasterRow? row)
    {
        Id = row?.Id;
        saved = row;
        hasEditor = true;
        NeedsRefresh = false;
        awaitingWarehouseCreateScope = false;
        Submission = Operation.None;
        unresolved = null;
        ErrorField = null;
        values.Clear();
        labels.Clear();
        foreach (var field in Definition.Fields)
        {
            values.Add(field.Name, row != null ? Input(field, field.Read(row)) : field.Initial);
            if (row != null && field.Label != null) labels.Add(field.Name, field.Label(row) ?? "");
        }
    }

    private bool IsCurrent(SessionContext context) => ReferenceEquals(context, Context);

    internal void ReportError(Exception error)
    {
        ErrorField = (error as BackendException)?.Code switch
        {
            "InventoryCurrencyLocked" or "CurrencyCode" => nameof(MasterRow.BaseCurrency),
            "InventoryTimeZoneLocked" or "TimeZone" => nameof(MasterRow.BusinessTimeZone),
            "InventoryBaseUnitLocked" or "BaseUnitChange" => nameof(MasterRow.BaseUnitMeasureId),
            "InventoryPhysicalLocked" => nameof(MasterRow.Physical),
            "BaseUnitConversion" => nameof(MasterRow.UnitMeasureId),
            "DisplayPrecision" => nameof(MasterRow.DisplayDecimals),
            _ => null
        };
        message = T(error is BackendException backend
            ? backend.Code switch
            {
                "InventoryCurrencyLocked" => "MasterCurrencyLocked",
                "InventoryTimeZoneLocked" => "MasterTimeZoneLocked",
                "InventoryBaseUnitLocked" => "MasterBaseUnitLocked",
                "InventoryPhysicalLocked" => "MasterPhysicalLocked",
                "BaseUnitChange" => "MasterBaseUnitChange",
                "BaseUnitConversion" => "MasterBaseUnitConversion",
                "CurrencyCode" => "MasterCurrencyCode",
                "TimeZone" => "MasterTimeZoneInvalid",
                _ => "Session" + backend.Failure
            }
            : "SessionProtocol");
        Notify();
    }

    private void Notify()
    {
        if (lifetime.IsCancellationRequested) return;
        OnPropertyChanged(string.Empty);
        Save.NotifyCanExecuteChanged();
    }
}
