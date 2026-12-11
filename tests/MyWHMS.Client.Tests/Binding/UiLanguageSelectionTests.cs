using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Ribbon;
using Krypton.Toolkit;
using MyWHMS.WinForms.Bootstrap;
using MyWHMS.WinForms.ViewModels;
using MyWHMS.WinForms.Views;
using Xunit;

namespace MyWHMS.Client.Tests.Binding;

[Collection("Desktop")]
[Trait("Suite", "Unit")]
public sealed class UiLanguageSelectionTests
{
    [Theory]
    [InlineData("vi-VN", "en-US", "MyWHMS · Chưa đăng nhập", "Đã lưu English cho lần mở sau.")]
    [InlineData("en-US", "vi-VN", "MyWHMS · Signed out", "Tiếng Việt saved for next start.")]
    public void SignedOutSelectionChangesOnlyTheNextStart(string active, string next, string signedOut, string confirmation)
    {
        ShellTests.RunShellAsync((shell, root, tabs, button) =>
        {
            var page = tabs.SelectedPage;
            var title = shell.Text;
            var preference = new UiLanguagePreferenceStore(root);
            Assert.True(preference.TrySave(active));
            Assert.Equal(signedOut, Find<KryptonLabel>(shell, "shellSessionStatus").Text);
            Assert.Equal(active == "vi-VN" ? "&Di chuyển" : "&Move",
                KryptonGlobalToolkitStrings.Win32SystemMenuStrings.Move);
            var selector = button("UiLanguage");
            Assert.True(selector.Enabled);
            var activeLabel = active == "vi-VN" ? "Ngôn ngữ đang dùng: Tiếng Việt" : "Current language: English";
            var nextLabel = active == "vi-VN" ? "Đã lưu cho lần mở sau: English" : "Saved for next start: Tiếng Việt";
            var nextIndex = next == "en-US" ? 1 : 0;

            Open(shell, selector, dialog =>
            {
                Assert.Equal(activeLabel, Find<KryptonLabel>(dialog, "uiLanguageActive").Text);
                var choice = Find<KryptonComboBox>(dialog, "uiLanguageChoice");
                Assert.Equal(["Tiếng Việt", "English"], choice.Items.Cast<string>());
                choice.SelectedIndex = nextIndex;
                Find<KryptonButton>(dialog, "uiLanguageCancel").PerformClick();
            });
            Assert.Equal(active, preference.Load(out _));

            Open(shell, selector, dialog => SelectAndSave(dialog, nextIndex));
            Assert.Equal(next, preference.Load(out _));
            Assert.Equal(confirmation, Find<KryptonLabel>(shell, "shellStatus").Text);
            Assert.Equal(active, CultureInfo.CurrentUICulture.Name);
            Assert.Equal(title, shell.Text);
            Assert.Same(page, tabs.SelectedPage);
            Assert.Equal(signedOut, Find<KryptonLabel>(shell, "shellSessionStatus").Text);

            Open(shell, selector, dialog =>
            {
                Assert.Equal(activeLabel, Find<KryptonLabel>(dialog, "uiLanguageActive").Text);
                Assert.Equal(nextLabel, Find<KryptonLabel>(dialog, "uiLanguageSaved").Text);
                using (File.Open(Path.Combine(root, UiLanguagePreferenceStore.FileName), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    SelectAndSave(dialog, 1 - nextIndex);
                    Assert.True(dialog.Visible);
                    Assert.Equal(nextLabel, Find<KryptonLabel>(dialog, "uiLanguageSaved").Text);
                    Assert.Contains(active == "vi-VN" ? "Không thể lưu ngôn ngữ" : "Could not save the language",
                        Find<KryptonWrapLabel>(dialog, "uiLanguageFeedback").Text);
                }
                Assert.Equal(next, preference.Load(out _));
                SelectAndSave(dialog, 1 - nextIndex);
            });
            Assert.Equal(active, preference.Load(out _));
            return Task.CompletedTask;
        }, server: new Uri("https://language.example.invalid/"), uiCulture: active);
    }

    [Fact]
    public void SelectingLanguageRetainsPartialCellInputAndOrdinaryCloseGuards()
    {
        ShellTests.RunShell((shell, _, tabs, button) =>
        {
            var list = tabs.SelectedPage!;
            var records = Find<KryptonListView>(list, "records");
            records.Items[0].Selected = true;
            Find<KryptonButton>(list, "openRecord").PerformClick();
            var page = tabs.SelectedPage!;
            var session = Assert.IsType<PageSession>(page.Tag);
            var title = Find<KryptonTextBox>(page, "documentTitle");
            title.Text = "unsaved header";
            var grid = Find<DocumentGrid>(page, "documentLines");
            var line = Assert.IsType<DocumentLine>(grid.Rows[0].Tag);
            var originalQuantity = line.Quantity;
            grid.EditField(line.Id, DocumentField.Quantity);
            var edit = Assert.IsAssignableFrom<KryptonTextBox>(grid.EditingControl);
            edit.Text = "1,";
            edit.Select(2, 0);
            var cell = grid.CurrentCell;

            Open(shell, button("UiLanguage"), dialog => SelectAndSave(dialog, 1));

            Assert.Same(page, tabs.SelectedPage);
            Assert.Same(session, page.Tag);
            Assert.Same(cell, grid.CurrentCell);
            Assert.Same(edit, grid.EditingControl);
            Assert.True(grid.IsCurrentCellInEditMode);
            Assert.Equal("1,", edit.Text);
            Assert.Equal(2, edit.SelectionStart);
            Assert.Equal(originalQuantity, line.Quantity);
            Assert.Equal("unsaved header", title.Text);
            Assert.True(session.IsDirty);

            CloseTab(shell, button("Close"), DialogResult.Cancel);
            Assert.Same(page, tabs.SelectedPage);
            CloseTab(shell, button("Close"), DialogResult.Yes);
            Assert.Same(page, tabs.SelectedPage);
            Assert.Equal("1,", grid.EditingControl.Text);
            CloseTab(shell, button("Close"), DialogResult.No);
            Assert.True(page.IsDisposed);
        });
    }

    private static void SelectAndSave(UiLanguageDialog dialog, int index)
    {
        Find<KryptonComboBox>(dialog, "uiLanguageChoice").SelectedIndex = index;
        Find<KryptonButton>(dialog, "uiLanguageSave").PerformClick();
    }

    internal static void SaveEnglish(Form shell, KryptonRibbonGroupButton command) =>
        Open(shell, command, dialog => SelectAndSave(dialog, 1));

    private static void Open(Form shell, KryptonRibbonGroupButton command, Action<UiLanguageDialog> inspect)
    {
        Exception? error = null;
        bool opened = false;
        shell.BeginInvoke(new Action(() =>
        {
            var dialog = Application.OpenForms.OfType<UiLanguageDialog>().SingleOrDefault();
            if (dialog == null) return;
            opened = true;
            try { inspect(dialog); }
            catch (Exception failure) { error = failure; }
            finally { if (dialog.Visible) dialog.Close(); }
        }));
        command.PerformClick();
        Assert.Null(error);
        Assert.True(opened);
    }

    private static void CloseTab(Form shell, KryptonRibbonGroupButton command, DialogResult answer)
    {
        bool opened = false;
        shell.BeginInvoke(new Action(() =>
        {
            var prompt = Application.OpenForms.OfType<CloseDialog>().SingleOrDefault();
            if (prompt == null) return;
            opened = true;
            prompt.DialogResult = answer;
        }));
        command.PerformClick();
        Assert.True(opened);
    }

    private static T Find<T>(Control parent, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(parent.Controls.Find(name, true)));
}
