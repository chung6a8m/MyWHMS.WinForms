using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal sealed class UpdateProgressDialog : AppForm
{
    private bool settled;

    private UpdateProgressDialog(string message, CancellationTokenSource cancellation)
    {
        Text = T("UpdateTitle");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = MinimizeBox = MaximizeBox = false;
        ClientSize = new Size(450, 116);
        var panel = new KryptonPanel { Dock = DockStyle.Fill, Padding = new Padding(16) };
        var cancel = new KryptonButton { Text = T("Cancel"), Dock = DockStyle.Bottom, AutoSize = true };
        cancel.Click += (_, _) => Close();
        CancelButton = cancel;
        panel.Controls.Add(new KryptonWrapLabel { Text = message, Dock = DockStyle.Top, AutoSize = true });
        panel.Controls.Add(cancel);
        Controls.Add(panel);
        FormClosing += (_, args) =>
        {
            if (settled) return;
            args.Cancel = true;
            cancel.Enabled = false;
            cancellation.Cancel();
        };
    }

    internal static T? Run<T>(IWin32Window owner, string message, Func<CancellationToken, Task<T?>> operation) where T : class
    {
        using var cancellation = new CancellationTokenSource();
        using var dialog = new UpdateProgressDialog(message, cancellation);
        T? result = null;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
        dialog.Shown += async (_, _) =>
        {
            try
            {
                result = await Task.Run(() => operation(cancellation.Token), cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
            }
            catch (Exception error) { failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error); }
            finally
            {
                dialog.settled = true;
                dialog.Close();
            }
        };
        dialog.ShowDialog(owner);
        failure?.Throw();
        return result;
    }
}
