using System;
using System.Globalization;
using System.IO;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Bootstrap;

namespace MyWHMS.WinForms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        StartupOptions options;
        try
        {
            options = StartupOptions.Parse(args);
        }
        catch (ArgumentException)
        {
            WriteSafeError("InvalidArguments");
            return 64;
        }

        // Keep dependency-bearing methods out of the entry-point JIT path. Invalid arguments
        // must return 64 even when a package is incomplete, without creating a blocking dialog.
        if (options.ProbeOutputPath != null)
        {
            try
            {
                RunProbe(options.ProbeOutputPath);
                return 0;
            }
            catch (Exception)
            {
                WriteSafeError("ProbeFailure");
                return 1;
            }
        }

        try
        {
            return RunInteractive();
        }
        catch (Exception)
        {
            // Covers failures before WinForms/Krypton/configuration dependencies can initialize.
            WriteSafeError("StartupFailure");
            return 1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunProbe(string outputPath)
    {
        DependencyProbe.Write(outputPath);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int RunInteractive()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        try
        {
            var userDataDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MyWHMS.WinForms");
            var binaryDirectory = AppDomain.CurrentDomain.BaseDirectory;
            using (var installation = OpenInstallation(binaryDirectory))
            using (var bootstrapper = new ClientBootstrapper(binaryDirectory,
                installation?.GetUserDataDirectory(userDataDirectory) ?? userDataDirectory, installation))
            {
                bootstrapper.Run();
            }

            return 0;
        }
        catch (ClientConfigurationException exception)
        {
            // This typed boundary contains only an allowlisted source/key and corrective action.
            ShowStartupError(FormatConfigurationError(exception));
            return 1;
        }
        catch (ManagedStartupException)
        {
            ShowStartupError(Views.ShellText.T("UpdateStartupBlocked"));
            return 1;
        }
        catch (Exception)
        {
            ShowStartupError(ReadMessage("StartupFailure"));
            return 1;
        }
    }

    private static UpdateInstallation? OpenInstallation(string binaryDirectory)
    {
        try { return UpdateInstallation.Open(binaryDirectory); }
        catch (Exception error) { throw new ManagedStartupException(error); }
    }

    private sealed class ManagedStartupException(Exception cause) : Exception("Managed application startup failed.", cause);

    private static string FormatConfigurationError(ClientConfigurationException exception)
    {
        var resourceKey = exception.Error switch
        {
            ClientConfigurationError.InvalidJson => "ConfigurationInvalidJson",
            ClientConfigurationError.InvalidEndpoint => "ConfigurationInvalidEndpoint",
            ClientConfigurationError.TooLarge => "ConfigurationTooLarge",
            _ => "ConfigurationUnreadable"
        };

        return string.Format(CultureInfo.CurrentUICulture, ReadMessage(resourceKey), exception.SourceFile, exception.ConfigurationKey);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ShowStartupError(string message)
    {
        KryptonMessageBox.Show(message, ReadMessage("StartupErrorTitle"), KryptonMessageBoxButtons.OK, KryptonMessageBoxIcon.Error);
    }

    private static string ReadMessage(string key)
    {
        var resources = new ResourceManager("MyWHMS.WinForms.Views.WorkbenchForm", typeof(Program).Assembly);
        return resources.GetString(key, CultureInfo.CurrentUICulture) ?? string.Empty;
    }

    private static void WriteSafeError(string resourceKey)
    {
        try
        {
            Console.Error.WriteLine(ReadMessage(resourceKey));
        }
        catch (Exception)
        {
            // Diagnostic formatting is best-effort and cannot change the promised exit code.
        }
    }
}
