using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using MyWHMS.WinForms.ViewModels;

[assembly: InternalsVisibleTo("MyWHMS.Client.Tests")]

namespace MyWHMS.WinForms.Views;

internal interface IEditorView : IEditor
{
    event EventHandler? Changed;
}

internal class AppUserControl : UserControl
{
    private readonly Font body = ClientTheme.CreateBodyFont();

    public AppUserControl()
    {
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = body;
        Dock = DockStyle.Fill;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) body.Dispose();
    }
}
