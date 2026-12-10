using System.Drawing;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.ViewModels;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class CloseDialog : AppForm
{
    internal CloseDialog(string pages)
    {
        Text = T("PromptTitle");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(520, 245);
        var panel = new KryptonPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var message = new KryptonPanel { Dock = DockStyle.Fill, AutoScroll = true };
        message.Controls.Add(new KryptonWrapLabel { Text = T("Prompt") + "\r\n\r\n" + pages, Dock = DockStyle.Top, AutoSize = true });
        var actions = new KryptonTableLayoutPanel { Dock = DockStyle.Bottom, ColumnCount = 3, AutoSize = true };
        KryptonButton Button(string key, DialogResult result)
        {
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3));
            var button = new KryptonButton { Text = T(key), AutoSize = true, Dock = DockStyle.Fill, DialogResult = result };
            actions.Controls.Add(button);
            return button;
        }
        Button("SaveChoice", DialogResult.Yes);
        Button("Discard", DialogResult.No);
        CancelButton = Button("Cancel", DialogResult.Cancel);
        panel.Controls.Add(message);
        panel.Controls.Add(actions);
        Controls.Add(panel);
        ActiveControl = (Control)CancelButton;
    }

    internal CloseChoice Ask(IWin32Window owner) => ShowDialog(owner) switch
    {
        DialogResult.Yes => CloseChoice.Save,
        DialogResult.No => CloseChoice.Discard,
        _ => CloseChoice.Cancel
    };
}
