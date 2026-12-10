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
    }

    // The pinned KryptonForm.Font setter is a no-op. Expose the shared ambient
    // font to native descendants while the global palette owns Krypton rendering.
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public override Font Font => bodyFont ?? base.Font;

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            bodyFont.Dispose();
        }
    }
}
