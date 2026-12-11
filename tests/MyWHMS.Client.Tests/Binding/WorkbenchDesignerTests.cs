using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Navigator;
using Krypton.Toolkit;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class WorkbenchDesignerTests
{
    private const string Unconfigured = "Chưa cấu hình máy chủ. Bạn vẫn có thể thử các điều khiển bên dưới.";
    private const string Configured = "Đã có cấu hình máy chủ. Mẫu giao diện này không kết nối hoặc gửi dữ liệu.";

    [Fact]
    public void Preview_ConstructorsRenderExpectedLocalState()
    {
        ShellTests.RunShell((shell, root, _, _) =>
        {
            using var designer = new WorkbenchForm();
            var list = Control<KryptonListView>(designer, "sampleList");
            foreach (ListViewItem row in list.Items)
            {
                foreach (ListViewItem.ListViewSubItem cell in row.SubItems)
                {
                    Assert.Equal(list.ListView.Font, cell.Font);
                    Assert.Equal(list.ListView.ForeColor, cell.ForeColor);
                    Assert.Equal(list.ListView.BackColor, cell.BackColor);
                }
            }

            designer.Show(shell);
            AssertPreview(designer, Unconfigured);
            Assert.False(Control<KryptonButton>(designer, "resetButton").Enabled);
            designer.Close();

            var configuration = ClientConfiguration.Load(root, root);
            Assert.Null(configuration.ServerBaseUri);
            using var unconfigured = new WorkbenchForm(new FoundationPreviewViewModel(), configuration);
            unconfigured.Show(shell);
            AssertPreview(unconfigured, Unconfigured);
            unconfigured.Close();

            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "client.settings.json"),
                "{\"Server\":{\"BaseUrl\":\"https://preview.example.invalid/\"}}");
            configuration = ClientConfiguration.Load(root, root);
            Assert.NotNull(configuration.ServerBaseUri);
            using var configured = new WorkbenchForm(new FoundationPreviewViewModel(), configuration);
            configured.Show(shell);
            AssertPreview(configured, Configured);
        });
    }

    [Fact]
    public void Preview_ResetAndDisposePreserveBindingLifetime()
    {
        ShellTests.RunShell((shell, root, _, _) =>
        {
            var model = new FoundationPreviewViewModel();
            using var preview = new WorkbenchForm(model, ClientConfiguration.Load(root, root));
            preview.Show(shell);
            var textBox = Control<KryptonTextBox>(preview, "sampleTextBox");
            var reset = Control<KryptonButton>(preview, "resetButton");

            textBox.Text = "Thử nhập tiếng Việt";
            Assert.Equal("Thử nhập tiếng Việt", model.SampleText);
            Assert.True(reset.Enabled);
            reset.PerformClick();
            Assert.Empty(model.SampleText);
            Assert.Empty(textBox.Text);

            preview.Dispose();
            Assert.True(textBox.IsDisposed);
            Assert.True(reset.IsDisposed);
            Assert.Empty(textBox.DataBindings);
            var disposedText = textBox.Text;
            var disposedEnabled = reset.Enabled;
            model.SampleText = "Sau khi đóng";
            model.ResetSampleTextCommand.NotifyCanExecuteChanged();
            Assert.Equal(disposedText, textBox.Text);
            Assert.Equal(disposedEnabled, reset.Enabled);
        });
    }

    [Fact]
    public void EnglishPreviewLoadsDesignerCaptionsAndCollectionItems() =>
        ShellTests.RunShellAsync((shell, _, _, _) =>
        {
            using var preview = new WorkbenchForm();
            preview.Show(shell);
            Assert.Equal("MyWHMS — Interface preview", preview.Text);
            Assert.Equal(AutoScaleMode.Dpi, preview.AutoScaleMode);
            Assert.Equal(10.5F, preview.Font.SizeInPoints);
            Assert.Equal("Sample text", Control<KryptonTextBox>(preview, "sampleTextBox").AccessibleName);
            Assert.Equal("No server is configured. You can still try the controls below.",
                Control<KryptonWrapLabel>(preview, "configurationStatus").Text);
            Assert.Equal(new[] { "First choice", "Second choice" },
                Control<KryptonComboBox>(preview, "sampleSelection").Items.Cast<string>());
            var list = Control<KryptonListView>(preview, "sampleList");
            Assert.Equal(new[] { "Control", "How to try it" }, list.Columns.Cast<ColumnHeader>().Select(column => column.Text));
            Assert.Collection(list.Items.Cast<ListViewItem>(),
                row => AssertRow(row, "Text", "Enter text and try the clear button"),
                row => AssertRow(row, "Decimal number", "Use the arrow keys or enter a sample number"),
                row => AssertRow(row, "Choice", "Use the keyboard to select a sample option"));
            return Task.CompletedTask;
        }, uiCulture: "en-US");

    private static void AssertPreview(WorkbenchForm form, string status)
    {
        Assert.Equal("MyWHMS — Mẫu giao diện", form.Text);
        Assert.Equal(AutoScaleMode.Dpi, form.AutoScaleMode);
        Assert.Equal("Segoe UI", form.Font.Name);
        Assert.Equal(10.5F, form.Font.SizeInPoints);
        Assert.True(Control<KryptonPanel>(form, "inputScrollHost").AutoScroll);
        var label = Control<KryptonWrapLabel>(form, "configurationStatus");
        Assert.True(label.Visible);
        Assert.Equal(status, label.Text);

        var panel = Control<KryptonPanel>(form, "contentPanel");
        var navigator = Assert.Single(panel.Controls.OfType<KryptonNavigator>());
        Assert.Equal(new[] { "Mẫu điều khiển", "Thông tin" }, navigator.Pages.Cast<KryptonPage>().Select(page => page.Text));
        Assert.Equal("&Văn bản mẫu", Control<KryptonLabel>(form, "sampleTextLabel").Values.Text);
        Assert.Equal("Văn bản mẫu", Control<KryptonTextBox>(form, "sampleTextBox").AccessibleName);
        var combo = Control<KryptonComboBox>(form, "sampleSelection");
        Assert.Equal("Lựa chọn mẫu", combo.AccessibleName);
        Assert.Equal(ComboBoxStyle.DropDownList, combo.DropDownStyle);
        Assert.Equal(new[] { "Lựa chọn thứ nhất", "Lựa chọn thứ hai" }, combo.Items.Cast<string>());

        var list = Control<KryptonListView>(form, "sampleList");
        Assert.Equal("Danh sách điều khiển mẫu, chỉ đọc", list.AccessibleName);
        Assert.Equal(View.Details, list.View);
        Assert.False(list.LabelEdit);
        Assert.Collection(list.Items.Cast<ListViewItem>(),
            row => AssertRow(row, "Văn bản", "Nhập chữ tiếng Việt và thử nút xóa"),
            row => AssertRow(row, "Số thập phân", "Dùng phím mũi tên hoặc nhập số mẫu"),
            row => AssertRow(row, "Lựa chọn", "Dùng bàn phím để chọn một mục mẫu"));
    }

    private static void AssertRow(ListViewItem row, string label, string purpose) =>
        Assert.Equal(new[] { label, purpose }, row.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(item => item.Text));

    private static T Control<T>(Form form, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(form.Controls.Find(name, searchAllChildren: true)));
}
