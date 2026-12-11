using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views.Bindings;
using static MyWHMS.WinForms.Views.ShellText;
using static MyWHMS.WinForms.Views.WarehouseBrowseView;
using Operation = MyWHMS.WinForms.ViewModels.Operation;

namespace MyWHMS.WinForms.Views;

internal sealed class LocalizationView : AppUserControl, IAsyncEditor
{
    private readonly PageSession page;
    private readonly bool translations;
    private readonly SessionBinding binding;
    private readonly IClientSession session;
    private readonly LocalizationAdmin api;
    private readonly KryptonComboBox languages = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 185 };
    private readonly KryptonTextBox search = new() { Dock = DockStyle.Top, AccessibleName = T("Search"), MaxLength = 150 };
    private readonly KryptonTextBox code = new() { Dock = DockStyle.Top, MaxLength = 10, AccessibleName = T("AdminLanguageCode") };
    private readonly KryptonTextBox name = new() { Dock = DockStyle.Top };
    private readonly KryptonListView rows = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false };
    private readonly KryptonWrapLabel original = new() { Dock = DockStyle.Top };
    private readonly KryptonButton load = Button("Refresh");
    private readonly KryptonButton open = Button("PurchaseOpen");
    private readonly KryptonButton create = Button("New");
    private readonly KryptonButton save = Button("Save");
    private readonly KryptonButton delete = Button("MasterDelete");
    private readonly KryptonButton inspect = Button("OutputInspect");
    private readonly KryptonWrapLabel status = new() { Dock = DockStyle.Fill };
    private readonly TableLayoutPanel fields = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1 };
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observed;
    private LanguageEntry[] knownLanguages = [];
    private TranslationEntry[] entries = [];
    private LanguageEntry? selectedLanguage;
    private TranslationEntry? selectedText;
    private string? target;
    private Func<SessionContext, Task<bool>>? verify;
    private bool adding;
    private bool busy;
    private bool loading;

    internal LocalizationView(PageSession page, bool translations, SessionBinding binding, IClientSession session, LocalizationAdmin api)
    {
        this.page = page;
        this.translations = translations;
        this.binding = binding;
        this.session = session;
        this.api = api;
        name.AccessibleName = T(translations ? "AdminCustomText" : "MasterFieldName");
        name.MaxLength = translations ? 20000 : 50;
        name.Multiline = translations;
        if (translations) name.Height = 100;
        rows.Columns.Add(T(translations ? "AdminTranslationKey" : "MasterFieldName"), 260);
        rows.Columns.Add(T(translations ? "AdminCustomText" : "AdminLanguageCode"), 180);
        var grid = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(6) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var toolbar = translations ? Strip(languages, load, open) : Strip(load, open, create);
        languages.AccessibleName = T("AdminLanguageCode");
        grid.Controls.Add(toolbar, 0, 0);
        grid.Controls.Add(translations ? Strip(save, inspect) : Strip(save, delete, inspect), 1, 0);
        var browser = new KryptonPanel { Dock = DockStyle.Fill };
        browser.Controls.Add(rows);
        browser.Controls.Add(search);
        grid.Controls.Add(browser, 0, 1);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        if (translations) fields.Controls.Add(original);
        else
        {
            fields.Controls.Add(new KryptonLabel { Text = T("AdminLanguageCode") });
            fields.Controls.Add(code);
        }
        fields.Controls.Add(new KryptonLabel { Text = name.AccessibleName });
        fields.Controls.Add(name);
        scroll.Controls.Add(fields);
        grid.Controls.Add(scroll, 1, 1);
        grid.Controls.Add(status, 0, 2);
        grid.SetColumnSpan(status, 2);
        Controls.Add(grid);

        search.TextChanged += (_, _) => Render();
        name.TextChanged += (_, _) => { if (!loading) Project(); };
        code.TextChanged += (_, _) => { if (!loading) Project(); };
        rows.SelectedIndexChanged += (_, _) => Project();
        load.Click += async (_, _) => await LoadAsync();
        open.Click += async (_, _) => await OpenAsync();
        rows.ItemActivate += async (_, _) => await OpenAsync();
        create.Click += async (_, _) => { if (await ResolveAsync() && Current(Context)) Select(null, null, isNew: true); };
        save.Click += async (_, _) => await TrySaveAsync();
        delete.Click += async (_, _) => await DeleteAsync();
        inspect.Click += async (_, _) => await InspectAsync();
        Project();
    }

    internal event EventHandler? Changed;
    public bool IsDirty => adding || (selectedLanguage != null && name.Text != selectedLanguage.LanguageName) ||
        (selectedText != null && name.Text != (selectedText.CustomText ?? ""));
    public bool BlocksClose => verify != null || page.Operation == Operation.InFlight;
    public bool CanSave => IsDirty && Editable;
    private bool HasEditor => adding || selectedText != null || selectedLanguage != null;
    private string Resource => translations ? "Translation" : "Language";
    private bool Editable => Current(Context) && !busy && !BlocksClose && HasEditor &&
        LocalizationAdmin.Allows(Context, Resource, adding ? "Create" : "Update");
    private SessionContext? Context => session.Context is { } current && ReferenceEquals(current.Binding, binding) &&
        LocalizationAdmin.Allows(current, Resource, "List") && LocalizationAdmin.Allows(current, "Language", "List") ? current : null;
    private bool Current(SessionContext? context) => context != null && !IsDisposed && IsHandleCreated &&
        !page.Lifetime.IsCancellationRequested && ReferenceEquals(Context, context) && ReferenceEquals(observed, context);
    private object? Selected => rows.SelectedItems.Count == 1 ? rows.SelectedItems[0].Tag : null;

    private async Task<bool> ResolveAsync()
    {
        if (busy || BlocksClose || !Current(Context)) return false;
        if (!IsDirty) return true;
        using var prompt = new CloseDialog(T(Resource));
        return prompt.Ask(FindForm()) switch
        {
            CloseChoice.Discard => true,
            CloseChoice.Save => await TrySaveAsync(),
            _ => false
        };
    }

    private async Task LoadAsync()
    {
        string? selectedCode = (languages.SelectedItem as LanguageEntry)?.LanguageId;
        if (!await ResolveAsync()) return;
        await RunAsync(async context =>
        {
            var available = await api.LanguagesAsync(context, page.Lifetime);
            if (!Current(context)) return;
            knownLanguages = available;
            if (translations)
            {
                languages.Items.Clear();
                languages.Items.AddRange(available.Where(row => LocalizationAdmin.CanTranslate(row.LanguageId)).ToArray());
                languages.SelectedItem = languages.Items.Cast<LanguageEntry>().FirstOrDefault(row => row.LanguageId == selectedCode);
                if (languages.SelectedIndex < 0 && languages.Items.Count > 0) languages.SelectedIndex = 0;
                var selected = (LanguageEntry?)languages.SelectedItem;
                var received = selected == null ? [] : await api.LoadAsync(context, selected.LanguageId, page.Lifetime);
                if (!Current(context)) return;
                entries = received;
                target = selected?.LanguageId;
            }
            Select(null, null);
            Render();
        });
    }

    private async Task OpenAsync()
    {
        object? selected = Selected;
        if (!await ResolveAsync() || !Current(Context)) return;
        if (selected is LanguageEntry language) Select(language, null);
        if (selected is TranslationEntry entry) Select(null, entry);
    }

    private void Select(LanguageEntry? language, TranslationEntry? entry, bool isNew = false)
    {
        loading = true;
        adding = isNew;
        selectedLanguage = language;
        selectedText = entry;
        code.Text = language?.LanguageId ?? "";
        name.Text = language?.LanguageName ?? entry?.CustomText ?? "";
        original.Text = entry == null ? "" : T("AdminOriginalText", entry.Key, entry.SourceText ?? "—", entry.TargetText ?? "—");
        loading = false;
        Project();
    }

    public async Task<bool> TrySaveAsync()
    {
        if (!CanSave) return !IsDirty;
        string text = name.Text;
        bool accepted = false;
        string language = code.Text.Trim();
        bool createLanguage = adding;
        await RunAsync(async context =>
        {
            if (selectedText is { } entry && target is { } targetCode)
            {
                accepted = await SubmitAsync(context,
                    () => api.UpdateAsync(context, targetCode, entry, text, page.Lifetime),
                    async latest => (await api.LoadAsync(latest, targetCode, page.Lifetime)).Any(row =>
                        row.Key == entry.Key && (row.CustomText ?? "") == text));
                if (accepted)
                {
                    entry.CustomText = text;
                    if (Current(context)) Render();
                }
            }
            else if (!translations)
            {
                text = text.Trim();
                accepted = await SubmitAsync(context,
                    () => api.SaveLanguageAsync(context, language, text, createLanguage, page.Lifetime),
                    async latest => (await api.LanguagesAsync(latest, page.Lifetime)).Any(row =>
                        row.LanguageId == language && row.LanguageName == text));
                if (accepted) Select(new LanguageEntry { LanguageId = language, LanguageName = text }, null);
                if (accepted && Current(context))
                {
                    var available = await api.LanguagesAsync(context, page.Lifetime);
                    if (Current(context))
                    {
                        knownLanguages = available;
                        Render();
                    }
                }
            }
        });
        return accepted;
    }

    private Task DeleteAsync() => selectedLanguage is { } language && !IsDirty ? RunAsync(async context =>
    {
        if (KryptonMessageBox.Show(FindForm(), T("MasterConfirmDelete", language.LanguageName, language.LanguageId),
            T("MasterDelete"), KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Warning,
            KryptonMessageBoxDefaultButton.Button2) != DialogResult.Yes || !Current(context)) return;
        if (await SubmitAsync(context, () => api.DeleteLanguageAsync(context, language.LanguageId, page.Lifetime),
            async latest => (await api.LanguagesAsync(latest, page.Lifetime)).All(row => row.LanguageId != language.LanguageId)))
        {
            Select(null, null);
            knownLanguages = knownLanguages.Where(row => row.LanguageId != language.LanguageId).ToArray();
            if (Current(context)) Render();
        }
    }) : Task.CompletedTask;

    private async Task<bool> SubmitAsync(SessionContext context, Func<Task> send, Func<SessionContext, Task<bool>> check)
    {
        verify = check;
        page.Operation = Operation.InFlight;
        Project();
        try
        {
            await send();
            Finish();
            if (Current(context)) status.Text = T("Saved");
            return true;
        }
        catch (SupportOutcomeUnknownException)
        {
            page.Operation = Operation.OutcomeUnknown;
            if (Current(context)) status.Text = T("PersonalUnknown");
            return false;
        }
        catch
        {
            Finish();
            throw;
        }
    }

    private Task InspectAsync() => RunAsync(async context =>
    {
        if (verify == null || !await verify(context) || !Current(context))
        {
            if (Current(context)) status.Text = T("PersonalUnknown");
            return;
        }
        Finish();
        var available = await api.LanguagesAsync(context, page.Lifetime);
        var localized = target == null ? [] : await api.LoadAsync(context, target, page.Lifetime);
        if (!Current(context)) return;
        knownLanguages = available;
        entries = localized;
        Select(null, null);
        Render();
        status.Text = T("PersonalCurrentMatch");
    }, allowPending: true);

    private void Finish()
    {
        verify = null;
        page.Operation = Operation.Resolved;
    }

    private void Render()
    {
        rows.Items.Clear();
        if (!Current(Context)) return;
        string term = search.Text.Trim();
        bool Match(string? value) => value != null && value.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0;
        if (translations)
            rows.Items.AddRange(entries.Where(row => Match(row.Key) || Match(row.SourceText) || Match(row.CustomText))
                .Select(row => new ListViewItem([row.Key, row.CustomText ?? row.TargetText ?? "—"]) { Tag = row }).ToArray());
        else
            rows.Items.AddRange(knownLanguages.Where(row => Match(row.LanguageId) || Match(row.LanguageName))
                .Select(row => new ListViewItem([row.LanguageName, row.LanguageId]) { Tag = row }).ToArray());
        Project();
    }

    private async Task RunAsync(Func<SessionContext, Task> action, bool allowPending = false)
    {
        if (busy || !Current(Context) || BlocksClose && !allowPending) return;
        var context = Context!;
        busy = true;
        status.Text = T("MasterLoading");
        Project();
        try
        {
            await action(context);
            if (Current(context) && status.Text == T("MasterLoading")) status.Text = "";
        }
        catch (BackendException error) { if (Current(context)) status.Text = T("Session" + error.Failure); }
        catch (OperationCanceledException) when (page.Lifetime.IsCancellationRequested) { }
        finally
        {
            busy = false;
            if (!IsDisposed) Project();
        }
    }

    private void Project()
    {
        bool ready = Current(Context);
        bool idle = ready && !busy && !BlocksClose;
        rows.Visible = ready;
        fields.Visible = ready && HasEditor;
        load.Enabled = open.Enabled = idle;
        open.Enabled = idle && Selected != null;
        languages.Enabled = idle;
        create.Enabled = idle && LocalizationAdmin.Allows(Context, "Language", "Create");
        code.ReadOnly = !Editable || !adding;
        name.ReadOnly = !Editable;
        delete.Enabled = idle && selectedLanguage != null && !IsDirty && LocalizationAdmin.Allows(Context, "Language", "Delete");
        save.Enabled = CanSave;
        inspect.Enabled = ready && !busy && BlocksClose;
        if (!ready) status.Text = T(BlocksClose ? "PersonalUnknown" : "MasterSessionRequired");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        dispatcher = new WinFormsDispatcher(this, page.Lifetime);
        session.StateChanged += SessionChanged;
        SessionChanged(this, EventArgs.Empty);
    }

    private void SessionChanged(object? sender, EventArgs e) => dispatcher?.TryPost(async () =>
    {
        if (ReferenceEquals(Context, observed)) return;
        observed = Context;
        rows.Items.Clear();
        Project();
        if (BlocksClose) status.Text = T("PersonalUnknown");
        else if (Current(Context) && !IsDirty) await LoadAsync();
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        observed = null;
        base.OnHandleDestroyed(e);
    }
}
