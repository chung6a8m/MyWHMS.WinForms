using System;
using System.Drawing;
using System.IO;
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

internal sealed class PersonalProfileView : AppUserControl, IAsyncEditor
{
    private readonly PageSession page;
    private readonly SessionBinding binding;
    private readonly IClientSession session;
    private readonly PersonalApi api;
    private readonly KryptonTextBox first = new() { Dock = DockStyle.Top, MaxLength = 100 };
    private readonly KryptonTextBox last = new() { Dock = DockStyle.Top, MaxLength = 100 };
    private readonly KryptonTextBox company = new() { Dock = DockStyle.Top, MaxLength = 200 };
    private readonly PictureBox avatar = new() { Dock = DockStyle.Top, Height = 120, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly KryptonButton save = Button("Save");
    private readonly KryptonButton export = Button("MasterExport");
    private readonly KryptonButton upload = Button("ProfileUploadAvatar");
    private readonly KryptonButton inspect = Button("OutputInspect");
    private readonly KryptonButton reload = Button("Refresh");
    private readonly KryptonWrapLabel status = new() { Dock = DockStyle.Top };
    private readonly Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private WinFormsDispatcher? dispatcher;
    private SessionContext? observed;
    private ProfileDetails? saved;
    private ProfileInput? pendingEdit;
    private (string Name, byte[] Bytes)? pendingAvatar;
    private bool projecting;
    private bool busy;

    internal PersonalProfileView(PageSession page, SessionBinding binding, IClientSession session, PersonalApi api)
    {
        this.page = page;
        this.binding = binding;
        this.session = session;
        this.api = api;
        var body = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 1, Padding = new Padding(8) };
        foreach (var (key, input) in new[] { ("ProfileFirstName", first), ("ProfileLastName", last), ("ProfileCompany", company) })
        {
            input.AccessibleName = T(key);
            input.TextChanged += (_, _) => { if (!projecting) Project(); };
            body.Controls.Add(new KryptonLabel { Text = T(key) });
            body.Controls.Add(input);
        }
        body.Controls.Add(Strip(save, export, upload, inspect));
        avatar.AccessibleName = T("ProfileAvatar");
        body.Controls.Add(avatar);
        scroll.Controls.Add(body);
        Controls.Add(scroll);
        Controls.Add(Strip(reload, status));
        save.Click += async (_, _) => await TrySaveAsync();
        export.Click += async (_, _) => await RunAsync(async context =>
        {
            var file = await api.ExportProfileAsync(context, page.Lifetime);
            if (await FileOutput.SaveAsync(FindForm(), file, () => Current(context), page.Lifetime))
                status.Text = T("MasterExportSaved");
        });
        upload.Click += async (_, _) => await ChooseAvatarAsync();
        reload.Click += async (_, _) => await RunAsync(LoadProfileAsync);
        inspect.Click += async (_, _) => await InspectAsync();
        Project();
    }

    internal event EventHandler? Changed;
    private ProfileInput Draft => new(first.Text, last.Text, company.Text);
    public bool IsDirty => saved != null && (first.Text != (saved.FirstName ?? "") ||
        last.Text != (saved.LastName ?? "") || company.Text != (saved.CompanyLabel ?? ""));
    public bool BlocksClose => pendingEdit != null || pendingAvatar.HasValue || page.Operation == Operation.InFlight;
    public bool CanSave => !busy && !BlocksClose && saved != null && IsDirty &&
        Current(Context) && PersonalApi.ProfileAllows(Context, "Update");
    private SessionContext? Context => session.Context is { } context && ReferenceEquals(binding, context.Binding) &&
        PersonalApi.ProfileAllows(context, "Retrieve") ? context : null;
    private bool Current(SessionContext? context) => context != null && !IsDisposed && IsHandleCreated &&
        !page.Lifetime.IsCancellationRequested && ReferenceEquals(Context, context) && ReferenceEquals(observed, context);

    public async Task<bool> TrySaveAsync()
    {
        if (!CanSave) return !IsDirty;
        var input = Draft;
        if (!input.IsValid)
        {
            status.Text = T("SessionValidation");
            return false;
        }
        bool accepted = false;
        await RunAsync(async context =>
        {
            pendingEdit = input;
            await SubmitAsync(context, async () =>
            {
                var result = await api.UpdateProfileAsync(context, input, page.Lifetime);
                Apply(result);
                accepted = true;
            });
        });
        return accepted;
    }

    private Task ChooseAvatarAsync() => RunAsync(async context =>
    {
        using var picker = new OpenFileDialog { Filter = T("ProfileImageTypes"), RestoreDirectory = true };
        if (picker.ShowDialog(FindForm()) != DialogResult.OK || !Current(context)) return;
        var content = await FileOutput.ReadLocalAsync(picker.FileName, PersonalApi.MaxAvatarBytes, page.Lifetime);
        if (!Current(context)) return;
        string name = Path.GetFileName(picker.FileName);
        pendingAvatar = (name, content);
        await SubmitAsync(context, () => api.UploadAvatarAsync(context, name, content, page.Lifetime));
        if (Current(context) && pendingAvatar == null) await LoadAvatarAsync(context);
    });

    private async Task SubmitAsync(SessionContext context, Func<Task> send)
    {
        page.Operation = Operation.InFlight;
        Project();
        try
        {
            await send();
            Finish();
            if (Current(context)) status.Text = T("MasterSavedServer");
        }
        catch (SupportOutcomeUnknownException)
        {
            page.Operation = Operation.OutcomeUnknown;
            if (Current(context)) status.Text = T("PersonalUnknown");
        }
        catch
        {
            Finish();
            throw;
        }
    }

    private void Finish()
    {
        pendingEdit = null;
        pendingAvatar = null;
        page.Operation = Operation.Resolved;
    }

    private Task InspectAsync() => RunAsync(async context =>
    {
        if (pendingEdit is { } input)
        {
            var row = await api.ProfileAsync(context, page.Lifetime);
            if (!Current(context)) return;
            if (input.Matches(row))
            {
                Apply(row);
                Finish();
            }
        }
        else if (pendingAvatar is { } image)
        {
            var result = await api.AvatarAsync(context, page.Lifetime);
            if (!Current(context)) return;
            if (image.Bytes.SequenceEqual(result.Content))
            {
                ProjectAvatar(result);
                Finish();
            }
        }
        status.Text = T(BlocksClose ? "PersonalUnknown" : "PersonalCurrentMatch");
    }, allowPending: true);

    private async Task LoadProfileAsync(SessionContext context)
    {
        var result = await api.ProfileAsync(context, page.Lifetime);
        if (!Current(context)) return;
        if (!IsDirty) Apply(result);
        if (result.HasAvatar == true && PersonalApi.ProfileAllows(context, "Avatar")) await LoadAvatarAsync(context);
        else ClearAvatar();
    }

    private async Task LoadAvatarAsync(SessionContext context)
    {
        var file = await api.AvatarAsync(context, page.Lifetime);
        if (Current(context)) ProjectAvatar(file);
    }

    private void Apply(ProfileDetails row)
    {
        saved = row;
        projecting = true;
        first.Text = row.FirstName ?? "";
        last.Text = row.LastName ?? "";
        company.Text = row.CompanyLabel ?? "";
        projecting = false;
    }

    private void ProjectAvatar(BackendFile file)
    {
        using var stream = new MemoryStream(file.Content, writable: false);
        using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
        ClearAvatar();
        avatar.Image = new Bitmap(image);
    }

    private void ClearAvatar()
    {
        var image = avatar.Image;
        avatar.Image = null;
        image?.Dispose();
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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            if (Current(context)) status.Text = T("OutputFileFailed");
        }
        finally
        {
            busy = false;
            if (!IsDisposed) Project();
        }
        if (Current(Context) && !ReferenceEquals(context, Context) && !BlocksClose) await RunAsync(LoadProfileAsync);
    }

    private void Project()
    {
        bool ready = Current(Context);
        bool readable = ready && saved != null;
        scroll.Visible = readable;
        first.ReadOnly = last.ReadOnly = company.ReadOnly = !readable || busy || BlocksClose ||
            !PersonalApi.ProfileAllows(Context, "Update");
        save.Enabled = CanSave;
        export.Enabled = readable && !busy && !BlocksClose && PersonalApi.ProfileAllows(Context, "Export");
        upload.Enabled = readable && !busy && !BlocksClose && PersonalApi.ProfileAllows(Context, "UploadAvatar");
        inspect.Enabled = ready && !busy && BlocksClose;
        reload.Enabled = ready && !busy && !BlocksClose;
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
        if (ReferenceEquals(observed, Context)) return;
        observed = Context;
        ClearAvatar();
        Project();
        if (BlocksClose) status.Text = T("PersonalUnknown");
        else if (Context != null) await RunAsync(LoadProfileAsync);
    });

    protected override void OnHandleDestroyed(EventArgs e)
    {
        session.StateChanged -= SessionChanged;
        dispatcher = null;
        observed = null;
        ClearAvatar();
        base.OnHandleDestroyed(e);
    }
}
