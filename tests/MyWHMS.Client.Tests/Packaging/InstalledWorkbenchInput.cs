using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Xunit;

namespace MyWHMS.Client.Tests.Packaging;

// The Krypton Ribbon on net48 does not expose these buttons as invokable UI Automation elements.
// Scope keyboard input to the foreground trial window and pointer messages to the trial's own controls.
internal static class InstalledWorkbenchInput
{
    internal static void NewDocument(IntPtr workbench) => Press(workbench, 0x11, 0x4e);
    internal static void CheckForUpdate(IntPtr workbench) => Press(workbench, 0x11, 0x10, 0x55);
    internal static void Confirm(IntPtr dialog) => Press(dialog, 0x0d);
    internal static void Discard(IntPtr dialog)
    {
        // The shared dirty-close dialog has one row of three equal-height controls in Save, Discard, Cancel order.
        var row = Assert.Single(Children(dialog).Select(window =>
        {
            Assert.True(GetWindowRect(window, out var bounds));
            return (Window: window, Bounds: bounds);
        }).Where(entry => entry.Bounds.Right > entry.Bounds.Left && entry.Bounds.Bottom > entry.Bounds.Top)
            .GroupBy(entry => (GetParent(entry.Window), entry.Bounds.Top, entry.Bounds.Bottom))
            .Where(group => group.Count() == 3));
        var discard = row.OrderBy(entry => entry.Bounds.Left).ElementAt(1);
        var clickPoint = new IntPtr(((discard.Bounds.Bottom - discard.Bounds.Top) / 2 << 16)
            | (discard.Bounds.Right - discard.Bounds.Left) / 2);
        Assert.True(PostMessage(discard.Window, 0x0201, new IntPtr(1), clickPoint));
        Assert.True(PostMessage(discard.Window, 0x0202, IntPtr.Zero, clickPoint));
    }

    internal static HashSet<IntPtr> VisibleEdits(IntPtr workbench) =>
        new(Children(workbench).Where(window =>
        {
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            return name.ToString().StartsWith("WindowsForms10.EDIT.", StringComparison.Ordinal);
        }));

    internal static bool EnterDraftText(IntPtr workbench, HashSet<IntPtr> originalEditors, string text)
    {
        var editor = VisibleEdits(workbench).FirstOrDefault(window => !originalEditors.Contains(window));
        return editor != IntPtr.Zero && SendMessageTimeout(editor, 0x000c, IntPtr.Zero, text, 2, 2000, out var written)
            != IntPtr.Zero && written != IntPtr.Zero;
    }

    private static List<IntPtr> Children(IntPtr parent)
    {
        var windows = new List<IntPtr>();
        EnumChildWindows(parent, (window, _) =>
        {
            if (IsWindowVisible(window)) windows.Add(window);
            return true;
        }, IntPtr.Zero);
        return windows;
    }

    internal static IntPtr FindDialog(Process process, string title)
    {
        IntPtr match = IntPtr.Zero;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var owner);
            if (owner != process.Id || !IsWindowVisible(window)) return true;
            var caption = new StringBuilder(128);
            GetWindowText(window, caption, caption.Capacity);
            if (caption.ToString() != title) return true;
            match = window;
            return false;
        }, IntPtr.Zero);
        return match;
    }

    private static void Press(IntPtr window, params byte[] keys)
    {
        for (int attempt = 0; attempt < 20 && GetForegroundWindow() != window; attempt++)
        {
            SetForegroundWindow(window);
            Thread.Sleep(25);
        }
        Assert.Equal(window, GetForegroundWindow());
        foreach (var key in keys) keybd_event(key, 0, 0, UIntPtr.Zero);
        for (int index = keys.Length - 1; index >= 0; index--)
            keybd_event(keys[index], 0, 2, UIntPtr.Zero);
    }

    private delegate bool EnumerateWindow(IntPtr window, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowBounds { internal int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumerateWindow callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumerateWindow callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out WindowBounds bounds);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, string text,
        uint flags, uint milliseconds, out IntPtr result);
    [DllImport("user32.dll")] private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);
}
