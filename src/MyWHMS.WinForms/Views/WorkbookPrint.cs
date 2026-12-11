using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MiniExcelLib;
using MiniExcelLib.OpenXml;
using MyWHMS.WinForms.Integration;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal static class WorkbookPrint
{
    internal static async Task PreviewAsync(Form? owner, BackendFile file, Func<bool> current, CancellationToken token)
    {
        if (owner == null || !current()) return;
        var lines = await Task.Run(() => ReadLines(file, token), token);
        if (!current()) return;
        using var font = ClientTheme.CreateBodyFont();
        using var heading = new Font(font, FontStyle.Bold);
        using var document = new PrintDocument { DocumentName = Path.GetFileNameWithoutExtension(file.FileName) };
        int index = 0;
        string? continuation = null;
        document.BeginPrint += (_, e) =>
        {
            e.Cancel = !current();
            index = 0;
            continuation = null;
        };
        document.PrintPage += (_, e) =>
        {
            if (!current())
            {
                e.Cancel = true;
                return;
            }
            var graphics = e.Graphics!;
            float lineHeight = font.GetHeight(graphics);
            var margin = e.MarginBounds;
            graphics.DrawString(document.DocumentName, heading, Brushes.Black, margin.Left, margin.Top);
            float y = margin.Top + 2 * lineHeight;
            using var format = new StringFormat { FormatFlags = StringFormatFlags.LineLimit };
            while (index < lines.Length && y + lineHeight <= margin.Bottom)
            {
                var text = continuation ?? lines[index];
                var bounds = new RectangleF(margin.Left, y, margin.Width, margin.Bottom - y);
                graphics.MeasureString(text, font, bounds.Size, format, out int fitted, out int lineCount);
                if (fitted == 0 && text.Length != 0)
                {
                    e.Cancel = true;
                    return;
                }
                graphics.DrawString(text.Substring(0, fitted), font, Brushes.Black, bounds, format);
                y += Math.Max(1, lineCount) * lineHeight;
                if (fitted < text.Length)
                {
                    continuation = text.Substring(fitted);
                    break;
                }
                continuation = null;
                index++;
            }
            e.HasMorePages = index < lines.Length && y > margin.Top + 2 * lineHeight;
        };
        using var preview = new PrintPreviewDialog { Document = document, Text = T("OutputTabularPreview"), Width = 980, Height = 720 };
        using var access = new System.Windows.Forms.Timer { Interval = 150 };
        access.Tick += (_, _) => { if (!current()) preview.Close(); };
        access.Start();
        if (current()) preview.ShowDialog(owner);
    }

    // All server report and document workbook columns are declared as string cells.
    internal static string[] ReadLines(BackendFile file, CancellationToken token)
    {
        try
        {
            using var stream = new MemoryStream(file.Content, writable: false);
            var importer = MiniExcelV2.Importers.GetOpenXmlImporter();
            using var rows = importer.Query(stream).GetEnumerator();
            if (!rows.MoveNext() || rows.Current is not IDictionary<string, object> first) throw new InvalidDataException();
            var headings = first.Where(pair => pair.Value != null).OrderBy(pair => pair.Key.Length)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
            if (headings.Length == 0 || headings.Any(pair => pair.Value is not string)) throw new InvalidDataException();
            var lines = new List<string>();
            while (rows.MoveNext())
            {
                token.ThrowIfCancellationRequested();
                if (rows.Current is not IDictionary<string, object> cells) throw new InvalidDataException();
                foreach (var heading in headings)
                {
                    cells.TryGetValue(heading.Key, out var cell);
                    if (cell is not (string or null)) throw new InvalidDataException();
                    lines.Add(string.Format(CultureInfo.CurrentCulture, "{0}  {1}", heading.Value, cell ?? "—"));
                }
                lines.Add("");
            }
            return lines.Count == 0 ? [T("MasterNoRows")] : lines.ToArray();
        }
        catch (Exception error) when (error is IOException or ArgumentException or InvalidOperationException or FormatException)
        {
            throw new BackendException(BackendFailure.Protocol);
        }
    }
}
