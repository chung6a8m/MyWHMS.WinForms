using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace MyWHMS.Client.Tests.Packaging;

// The Krypton Ribbon on net48 does not expose these buttons as invokable UI Automation elements.
// Send the documented keyboard shortcuts only to a verified foreground trial window.
internal static class InstalledWorkbenchInput
{
    internal static void NewDocument(IntPtr workbench) => Press(workbench, 0x11, 0x4e);
    internal static void CheckForUpdate(IntPtr workbench) => Press(workbench, 0x11, 0x10, 0x55);
    internal static void Confirm(IntPtr dialog) => Press(dialog, 0x0d);
    internal static void Discard(IntPtr dialog)
    {
        // The dirty-close dialog starts on Cancel. Its cyclic order is Save, Discard, Cancel.
        Press(dialog, 0x09);
        Press(dialog, 0x09);
        Confirm(dialog);
    }

    internal static bool EnterDraftText(IntPtr workbench, string text)
    {
        IntPtr editor = IntPtr.Zero;
        EnumChildWindows(workbench, (window, _) =>
        {
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            if (!name.ToString().StartsWith("WindowsForms10.EDIT.", StringComparison.Ordinal) || !IsWindowVisible(window))
                return true;
            editor = window;
            return false;
        }, IntPtr.Zero);
        return editor != IntPtr.Zero && SendMessageTimeout(editor, 0x000c, IntPtr.Zero, text, 2, 2000, out var written)
            != IntPtr.Zero && written != IntPtr.Zero;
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
        if (GetForegroundWindow() != window) SetForegroundWindow(window);
        Assert.Equal(window, GetForegroundWindow());
        foreach (var key in keys) keybd_event(key, 0, 0, UIntPtr.Zero);
        for (int index = keys.Length - 1; index >= 0; index--)
            keybd_event(keys[index], 0, 2, UIntPtr.Zero);
    }

    private delegate bool EnumerateWindow(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumerateWindow callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumerateWindow callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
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
