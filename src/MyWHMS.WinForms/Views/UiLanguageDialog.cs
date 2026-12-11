using System.Drawing;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Bootstrap;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class UiLanguageDialog : AppForm
{
    private readonly KryptonComboBox choice = new()
    {
        Name = "uiLanguageChoice", DropDownStyle = ComboBoxStyle.DropDownList,
        AccessibleName = T("UiLanguageChoice"), Dock = DockStyle.Top
    };
    private readonly KryptonWrapLabel feedback = new()
    {
        Name = "uiLanguageFeedback", AutoSize = true, Dock = DockStyle.Fill
    };

    internal UiLanguageDialog(UiLanguageContext language)
    {
        Text = T("UiLanguage");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(460, 330);
        AutoValidate = AutoValidate.Disable;

        var panel = new KryptonPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var table = new KryptonTableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.Controls.Add(table);
        Controls.Add(panel);

        void Row(Control control, SizeType size = SizeType.AutoSize)
        {
            var index = table.RowCount++;
            table.RowStyles.Add(new RowStyle(size, size == SizeType.Percent ? 100 : 0));
            table.Controls.Add(control, 0, index);
        }
        void Label(string name, string text) => Row(new KryptonLabel
        {
            Name = name, Text = text, AutoSize = true, Margin = new Padding(3, 3, 3, 6)
        });

        var saved = language.Store.Load(out bool recovered);
        Label("uiLanguageActive", T("UiLanguageActive", DisplayName(language.ActiveCultureName)));
        Label("uiLanguageSaved", T("UiLanguageSaved", DisplayName(saved)));
        Label("uiLanguageChoiceLabel", T("UiLanguageChoice"));
        choice.Items.AddRange([DisplayName(UiLanguagePreferenceStore.Vietnamese), DisplayName(UiLanguagePreferenceStore.English)]);
        choice.SelectedIndex = saved == UiLanguagePreferenceStore.English ? 1 : 0;
        choice.Enabled = language.Store.IsAvailable;
        Row(choice);
        Row(new KryptonWrapLabel
        {
            Text = T("UiLanguageNextStart"), Dock = DockStyle.Fill, Margin = new Padding(3, 8, 3, 4)
        });
        feedback.Text = !language.Store.IsAvailable ? T("UiLanguageUnavailable") :
            recovered ? T("UiLanguageSavedRecovered") : string.Empty;
        Row(feedback, SizeType.Percent);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent, Dock = DockStyle.Fill
        };
        var cancel = new KryptonButton { Name = "uiLanguageCancel", Text = T("Cancel"), DialogResult = DialogResult.Cancel };
        var save = new KryptonButton { Name = "uiLanguageSave", Text = T("SaveChoice"), Enabled = language.Store.IsAvailable };
        save.Click += (_, _) =>
        {
            var token = choice.SelectedIndex == 1 ? UiLanguagePreferenceStore.English : UiLanguagePreferenceStore.Vietnamese;
            if (!language.Store.TrySave(token))
            {
                feedback.Text = T("UiLanguageWriteFailed");
                return;
            }
            SavedCultureName = token;
            DialogResult = DialogResult.OK;
        };
        actions.Controls.Add(cancel);
        actions.Controls.Add(save);
        Row(actions);
        CancelButton = cancel;
        AcceptButton = save;
        ActiveControl = choice.Enabled ? choice : cancel;
    }

    internal string? SavedCultureName { get; private set; }

    internal static string DisplayName(string cultureName) =>
        cultureName == UiLanguagePreferenceStore.English ? "English" : "Tiếng Việt";
}
