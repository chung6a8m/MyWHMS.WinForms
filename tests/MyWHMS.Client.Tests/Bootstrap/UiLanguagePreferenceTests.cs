using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MyWHMS.WinForms.Bootstrap;
using Xunit;

namespace MyWHMS.Client.Tests.Bootstrap;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class UiLanguagePreferenceTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "MyWHMS-language-" + Guid.NewGuid().ToString("N"));
    private string Preference => Path.Combine(root, UiLanguagePreferenceStore.FileName);
    private UiLanguagePreferenceStore Store => new(root);

    [Fact]
    public void MissingPreferenceLeavesTheAccountDirectoryUntouched()
    {
        Assert.Equal("vi-VN", Store.Load(out bool recovered));
        Assert.False(recovered);
        Assert.False(Directory.Exists(root));
    }

    [Theory]
    [InlineData("vi-VN", "vi-VN")]
    [InlineData("en-US", "en-US")]
    [InlineData("en-US\r\n", "en-US")]
    [InlineData("\ufeffen-US\n", "en-US")]
    [InlineData(" en-US", null)]
    [InlineData("en-US ", null)]
    [InlineData("EN-US", null)]
    [InlineData("en-US\n\n", null)]
    [InlineData("en-US\r", null)]
    [InlineData("fr-FR", null)]
    [InlineData("", null)]
    public void ReaderAcceptsOnlyTheTwoTokens(string contents, string? expected)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Preference, contents, new UTF8Encoding(false));
        Assert.Equal(expected ?? "vi-VN", Store.Load(out bool recovered));
        Assert.Equal(expected == null, recovered);
        Assert.Equal(contents, Encoding.UTF8.GetString(File.ReadAllBytes(Preference)));
    }

    [Fact]
    public void InvalidUtf8AndOversizedFileRecoverWithoutOverwriting()
    {
        Directory.CreateDirectory(root);
        foreach (var data in new[] { new byte[] { 0xff, 0xfe, 0x65 }, new byte[65] })
        {
            File.WriteAllBytes(Preference, data);
            Assert.Equal("vi-VN", Store.Load(out bool recovered));
            Assert.True(recovered);
            Assert.Equal(data, File.ReadAllBytes(Preference));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("relative")]
    [InlineData("C:relative")]
    [InlineData("\\rooted-on-current-drive")]
    public void UnavailableUserDirectoryDoesNotReadOrWriteRelativeToTheProcess(string? directory)
    {
        var preference = UiLanguageStartup.StoreForLocalApplicationData(directory);
        Assert.False(preference.IsAvailable);
        Assert.Equal("vi-VN", preference.Load(out bool recovered));
        Assert.True(recovered);
        Assert.False(preference.TrySave("en-US"));
    }

    [Fact]
    public void AnUnreadablePreferenceRecoversAndFailedReplacementRetainsThePreviousToken()
    {
        Assert.True(Store.TrySave("en-US"));
        Assert.Equal(Encoding.ASCII.GetBytes("en-US"), File.ReadAllBytes(Preference));
        using (File.Open(Preference, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal("vi-VN", Store.Load(out bool recovered));
            Assert.True(recovered);
            Assert.False(Store.TrySave("vi-VN"));
        }
        Assert.False(Store.TrySave("fr-FR"));
        Assert.Equal("en-US", Store.Load(out _));
        Assert.True(Store.TrySave("vi-VN"));
        Assert.Equal(new[] { Preference }, Directory.GetFiles(root));
        Assert.Equal(Encoding.ASCII.GetBytes("vi-VN"), File.ReadAllBytes(Preference));
    }

    [Theory]
    [InlineData("vi-VN", "en-US")]
    [InlineData("en-US", "vi-VN")]
    public async Task StartupSetsOnlyUiCultureForThisProcessAndFutureThreads(string active, string next)
    {
        var originalUi = CultureInfo.CurrentUICulture;
        var originalDefaultUi = CultureInfo.DefaultThreadCurrentUICulture;
        var originalRegional = CultureInfo.CurrentCulture;
        var originalDefaultRegional = CultureInfo.DefaultThreadCurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.True(Store.TrySave(active));
            var context = UiLanguageStartup.Initialize(Store);
            Assert.False(context.Recovered);
            Assert.Equal(active, context.ActiveCultureName);
            Assert.Equal(active, CultureInfo.CurrentUICulture.Name);
            Assert.Equal(active, CultureInfo.DefaultThreadCurrentUICulture!.Name);
            Assert.True(context.Store.TrySave(next));
            Assert.Equal(next, context.Store.Load(out _));

            string? workerCulture = null;
            var worker = new Thread(() => workerCulture = CultureInfo.CurrentUICulture.Name);
            using (ExecutionContext.SuppressFlow()) worker.Start();
            Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
            Assert.Equal(active, workerCulture);
            await Task.Yield();
            Assert.Equal(active, CultureInfo.CurrentUICulture.Name);
            Assert.Equal(active, CultureInfo.DefaultThreadCurrentUICulture!.Name);
            Assert.Equal("fr-FR", CultureInfo.CurrentCulture.Name);
            Assert.Same(originalDefaultRegional, CultureInfo.DefaultThreadCurrentCulture);
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUi;
            CultureInfo.DefaultThreadCurrentCulture = originalDefaultRegional;
            CultureInfo.CurrentUICulture = originalUi;
            CultureInfo.CurrentCulture = originalRegional;
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
