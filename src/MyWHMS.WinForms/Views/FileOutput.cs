using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Krypton.Toolkit;
using MyWHMS.WinForms.Integration;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal static class FileOutput
{
    internal static async Task<byte[]> ReadLocalAsync(string path, int maximum, CancellationToken token)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, useAsync: true);
        if (stream.Length <= 0 || stream.Length > maximum) throw new BackendException(BackendFailure.Validation);
        var content = new byte[(int)stream.Length];
        int position = 0;
        while (position < content.Length)
        {
            int count = await stream.ReadAsync(content, position, content.Length - position, token);
            if (count == 0) throw new EndOfStreamException();
            position += count;
        }
        return content;
    }

    internal static async Task<bool> SaveAsync(IWin32Window? owner, BackendFile file, Func<bool> current, CancellationToken token)
    {
        if (owner == null || !current()) return false;
        bool excel = file.MediaType == NativeTransport.ExcelType;
        using var save = new SaveFileDialog
        {
            Title = T(excel ? "MasterExport" : "OutputDownload"),
            Filter = T(excel ? "MasterExcelFilter" : "OutputFiles"),
            DefaultExt = excel ? "xlsx" : Path.GetExtension(file.FileName).TrimStart('.'),
            AddExtension = true, FileName = file.FileName, OverwritePrompt = false, RestoreDirectory = true
        };
        if (save.ShowDialog(owner) != DialogResult.OK || !current()) return false;
        string destination = save.FileName;
        bool overwrite = File.Exists(destination);
        if (overwrite && KryptonMessageBox.Show(owner, T("MasterConfirmOverwrite", Path.GetFileName(destination)),
                T(excel ? "MasterExport" : "OutputDownload"), KryptonMessageBoxButtons.YesNo, KryptonMessageBoxIcon.Warning,
                KryptonMessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
        if (!current()) return false;
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, Guid.NewGuid().ToString("N") + ".tmp");
        bool owned = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 8192, useAsync: true))
            {
                owned = true;
                await stream.WriteAsync(file.Content, 0, file.Content.Length, token);
            }
            if (!current() || token.IsCancellationRequested) return false;
            if (overwrite) File.Replace(temporary, destination, null);
            else File.Move(temporary, destination);
            return true;
        }
        finally { if (owned) File.Delete(temporary); }
    }
}
