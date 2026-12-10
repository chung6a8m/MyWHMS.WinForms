using System.Drawing;
using System.Windows.Forms;
using Krypton.Toolkit;

namespace MyWHMS.WinForms.Views;

public class AppForm : KryptonForm
{
    private readonly Font bodyFont;

    public AppForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        bodyFont = ClientTheme.CreateBodyFont();
        Font = bodyFont;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            bodyFont.Dispose();
        }
    }
}
