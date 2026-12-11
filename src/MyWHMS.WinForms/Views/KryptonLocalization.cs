using Krypton.Toolkit;
using static MyWHMS.WinForms.Views.ShellText;

namespace MyWHMS.WinForms.Views;

internal static class KryptonLocalization
{
    internal static void Apply()
    {
        var common = KryptonGlobalToolkitStrings.GeneralToolkitStrings;
        common.UseOSStrings = false;
        common.OK = T("ToolkitOk");
        common.Yes = T("ToolkitYes");
        common.No = T("ToolkitNo");
        common.Cancel = T("Cancel");
        common.Close = T("CloseWindow");
        common.Today = T("ToolkitToday");
        common.Help = T("ToolkitHelp");
        common.Cut = T("ToolkitCut");
        common.Copy = T("ToolkitCopy");
        common.Paste = T("ToolkitPaste");
        common.SelectAll = T("ToolkitSelectAll");

        var edit = KryptonGlobalToolkitStrings.CustomToolkitStrings;
        edit.Cut = common.Cut;
        edit.Copy = common.Copy;
        edit.Paste = common.Paste;
        edit.SelectAll = common.SelectAll;

        var controlBox = KryptonGlobalToolkitStrings.ControlBoxStrings;
        controlBox.UseOSStrings = false;
        controlBox.Minimize = T("ToolkitMinimize");
        controlBox.Maximize = T("ToolkitMaximize");
        controlBox.Restore = T("ToolkitRestore");
        controlBox.RestoreUp = T("ToolkitRestore");
        controlBox.Close = T("CloseWindow");
        controlBox.Help = T("ToolkitHelp");

        var systemMenu = KryptonGlobalToolkitStrings.Win32SystemMenuStrings;
        systemMenu.Restore = T("SystemMenuRestore");
        systemMenu.Move = T("SystemMenuMove");
        systemMenu.Size = T("SystemMenuSize");
        systemMenu.Minimize = T("SystemMenuMinimize");
        systemMenu.Maximize = T("SystemMenuMaximize");
        systemMenu.Close = T("SystemMenuClose");

        var ribbon = KryptonGlobalToolkitStrings.GeneralRibbonStrings;
        ribbon.Minimize = T("RibbonMinimize");
        ribbon.CustomizeQuickAccessToolbar = T("RibbonCustomizeToolbar");
        ribbon.ShowAboveRibbon = ribbon.ShowQATAboveRibbon = T("RibbonToolbarAbove");
        ribbon.ShowBelowRibbon = ribbon.ShowQATBelowRibbon = T("RibbonToolbarBelow");
    }
}
