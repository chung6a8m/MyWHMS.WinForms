using System;
using System.Globalization;
using System.Windows.Forms;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.WinForms.Integration;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;

namespace MyWHMS.WinForms.Bootstrap;

public sealed class ClientBootstrapper : IDisposable
{
    private readonly ClientLogging logging;
    private readonly ClientTheme theme;
    private readonly ServiceProvider services;
    private readonly UpdateInstallation? installation;
    private bool disposed;

    public ClientBootstrapper(string installationDirectory, string userDataDirectory)
        : this(installationDirectory, userDataDirectory, new UiLanguageContext(
            CultureInfo.CurrentUICulture.Name == UiLanguagePreferenceStore.English
                ? UiLanguagePreferenceStore.English : UiLanguagePreferenceStore.Vietnamese,
            new UiLanguagePreferenceStore(userDataDirectory), false)) { }

    internal ClientBootstrapper(string installationDirectory, string userDataDirectory, UiLanguageContext language,
        UpdateInstallation? installation = null,
        Func<IApplicationUpdater>? updater = null)
    {
        this.installation = installation;
        logging = ClientLogging.Create(installationDirectory, userDataDirectory);
        try
        {
            var configuration = ClientConfiguration.Load(installationDirectory, userDataDirectory);
            KryptonLocalization.Apply();
            theme = new ClientTheme();

            var registrations = new ServiceCollection();
            registrations.AddSingleton(configuration);
            registrations.AddSingleton(theme);
            registrations.AddSingleton(language);
            registrations.AddSingleton(new LayoutStore(userDataDirectory));
            registrations.AddSingleton(_ => new NativeSession(configuration.ServerBaseUri));
            registrations.AddSingleton<IClientSession>(provider => provider.GetRequiredService<NativeSession>());
            registrations.AddSingleton<IPurchasingReads, PurchasingReads>();
            registrations.AddSingleton<DocumentExports>();
            registrations.AddSingleton<IAttachmentsApi, AttachmentsApi>();
            registrations.AddSingleton<PersonalApi>();
            registrations.AddSingleton<AccessAssignments>();
            registrations.AddSingleton<LocalizationAdmin>();
            registrations.AddSingleton<IPurchasingMasterApi, PurchasingMasterApi>();
            registrations.AddSingleton<IPurchasingDocuments, PurchasingDocuments>();
            registrations.AddSingleton<IWarehouseDocuments, WarehouseDocuments>();
            registrations.AddSingleton<DocumentCatalog>();
            registrations.AddSingleton(new MasterCatalog(ShellText.T("Warehouse1"), ShellText.T("Warehouse2"), ShellText.T("Warehouse3")));
            registrations.AddScoped<PageContent>();
            if (updater != null) registrations.AddSingleton<IApplicationUpdater>(_ => updater());
            else if (installation != null)
                registrations.AddSingleton<IApplicationUpdater>(_ => new OnovaApplicationUpdater(installation, userDataDirectory));
            registrations.AddSingleton<UiIcons>();
            registrations.AddSingleton<ShellForm>();
            services = registrations.BuildServiceProvider();
        }
        catch (ClientConfigurationException)
        {
            logging.Write(ClientLogEvent.ConfigurationRejected, ClientLogCode.InvalidConfiguration);
            theme?.Dispose();
            logging.Dispose();
            throw;
        }
        catch (Exception)
        {
            logging.Write(ClientLogEvent.StartupFailure, ClientLogCode.UnexpectedFailure);
            theme?.Dispose();
            logging.Dispose();
            throw;
        }
    }

    public void Run()
    {
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(ClientBootstrapper));
        }

        try
        {
            logging.Write(ClientLogEvent.Startup);
            var shell = services.GetRequiredService<ShellForm>();
            if (installation?.IsStartingUpdate == true)
                shell.Shown += (_, _) => installation.AcceptStartedRelease();
            Application.Run(shell);
        }
        catch (Exception)
        {
            logging.Write(ClientLogEvent.StartupFailure, ClientLogCode.UnexpectedFailure);
            throw;
        }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        try
        {
            services.Dispose();
        }
        finally
        {
            try
            {
                theme.Dispose();
                logging.Write(ClientLogEvent.Shutdown);
            }
            finally
            {
                logging.Dispose();
            }
        }
    }
}
