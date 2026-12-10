using System;
using System.Threading;
using System.Windows.Forms;

namespace MyWHMS.WinForms.Views.Bindings;

internal sealed class WinFormsDispatcher(Control owner, CancellationToken lifetime)
{
    private readonly int uiThreadId = Thread.CurrentThread.ManagedThreadId;

    internal bool IsLive => !lifetime.IsCancellationRequested && !owner.IsDisposed &&
        !owner.Disposing && owner.IsHandleCreated;
    internal bool IsUiThread => Thread.CurrentThread.ManagedThreadId == uiThreadId;

    internal bool TryPost(Action update)
    {
        if (!IsLive) return false;
        try
        {
            owner.BeginInvoke(new Action(() =>
            {
                if (IsLive) update();
            }));
            return true;
        }
        catch (InvalidOperationException) when (!IsLive)
        {
            return false;
        }
    }
}
