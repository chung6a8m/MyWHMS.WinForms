using System.Globalization;
using System.Resources;
using MyWHMS.WinForms;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.Resources;
using Xunit;

namespace MyWHMS.Client.Tests.Bootstrap;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class ApplicationResourceTests
{
    private const string BaseName = "MyWHMS.WinForms.Resources.ApplicationStrings";

    [Fact]
    public void RequiredMessages_AreEmbeddedAndPreserveValues()
    {
        var assembly = typeof(Program).Assembly;
        Assert.Contains(BaseName + ".resources", assembly.GetManifestResourceNames());
        var resources = new ResourceManager(BaseName, assembly);
        var formResources = new ResourceManager("MyWHMS.WinForms.Views.WorkbenchForm", assembly);
        foreach (var (key, expected) in ExpectedMessages)
        {
            var actual = resources.GetString(key, CultureInfo.InvariantCulture);
            Assert.True(actual != null, $"The embedded application string '{key}' is missing.");
            Assert.Equal(expected, actual);
            Assert.Null(formResources.GetString(key, CultureInfo.InvariantCulture));
        }
    }

    [Theory]
    [InlineData("vi-VN")]
    [InlineData("fr-FR")]
    public void UiCultureFallback_PreservesDefaultMessages(string culture)
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            foreach (var (key, expected) in ExpectedMessages)
            {
                Assert.Equal(expected, ApplicationText.Get(key));
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Fact]
    public void EnglishCulture_UsesActualEnglishAtRuntime()
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal("No server is configured. You can still try the controls below.", ApplicationText.Get("UnconfiguredStatus"));
            Assert.Equal("The application check could not finish. Check the required files and write permissions for the report.",
                ApplicationText.Get("ProbeFailure"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    [Theory]
    [InlineData(ClientConfigurationError.InvalidJson, "Sửa cú pháp JSON")]
    [InlineData(ClientConfigurationError.InvalidEndpoint, "Nhập địa chỉ HTTP hoặc HTTPS đầy đủ")]
    [InlineData(ClientConfigurationError.TooLarge, "vượt giới hạn 64 KiB")]
    [InlineData(ClientConfigurationError.Unreadable, "Kiểm tra quyền đọc")]
    public void ConfigurationErrors_FormatSourceKeyAndGuidance(ClientConfigurationError error, string guidance)
    {
        var original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("vi-VN");
            var message = Program.FormatConfigurationError(new ClientConfigurationException(ConfigurationSource.User, error));
            Assert.Contains("client.settings.json", message);
            Assert.Contains("Server:BaseUrl", message);
            Assert.Contains(guidance, message);
            Assert.DoesNotContain("{0}", message);
            Assert.DoesNotContain("{1}", message);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }

    private static readonly (string Key, string Value)[] ExpectedMessages =
    [
        ("UnconfiguredStatus", "Chưa cấu hình máy chủ. Bạn vẫn có thể thử các điều khiển bên dưới."),
        ("ConfiguredStatus", "Đã có cấu hình máy chủ. Mẫu giao diện này không kết nối hoặc gửi dữ liệu."),
        ("InvalidArguments", "Tham số khởi động không hợp lệ. Dùng: MyWHMS.WinForms.exe --probe-output <đường-dẫn-tệp>."),
        ("ProbeFailure", "Không thể hoàn tất kiểm tra ứng dụng. Kiểm tra các tệp phụ thuộc và quyền ghi tệp báo cáo."),
        ("StartupFailure", "Không thể khởi động ứng dụng. Kiểm tra các tệp cài đặt, cấu hình và quyền ghi thư mục dữ liệu người dùng."),
        ("StartupErrorTitle", "MyWHMS — Không thể khởi động"),
        ("ConfigurationInvalidJson", "Không thể đọc cấu hình trong {0}. Sửa cú pháp JSON, kiểm tra mục {1}, rồi mở lại ứng dụng."),
        ("ConfigurationInvalidEndpoint", "Địa chỉ máy chủ tại mục {1} trong {0} không hợp lệ. Nhập địa chỉ HTTP hoặc HTTPS đầy đủ, không chứa tên đăng nhập, mật khẩu, chuỗi truy vấn (?) hoặc đoạn neo (#); hoặc bỏ mục này để thử giao diện khi chưa cấu hình."),
        ("ConfigurationTooLarge", "Tệp {0} vượt giới hạn 64 KiB của cấu hình. Chỉ giữ các thiết lập cần thiết, kiểm tra mục {1}, rồi mở lại ứng dụng."),
        ("ConfigurationUnreadable", "Không thể đọc tệp {0}. Kiểm tra quyền đọc và mục cấu hình {1}, rồi mở lại ứng dụng.")
    ];
}
