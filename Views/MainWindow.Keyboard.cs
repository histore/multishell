using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using MultiShell.Models;
using MultiShell.ViewModels;
using SvcSystems.UI.Terminal;

namespace MultiShell.Views;

public partial class MainWindow
{
    private bool IsAnyModalOpen()
        => HelpModal?.IsVisible == true
        || AboutModal?.IsVisible == true
        || ProfilesModal?.IsVisible == true
        || KeybindingsModal?.IsVisible == true
        || CloseConfirmModal?.IsVisible == true;

    internal static bool IsWindowKeyBindingGesture(KeyEventArgs e)
    {
        var isAlt = (e.KeyModifiers & KeyModifiers.Alt) != 0;
        var isCtrl = (e.KeyModifiers & KeyModifiers.Control) != 0;
        var isShift = (e.KeyModifiers & KeyModifiers.Shift) != 0;
        if (!isAlt && isCtrl && isShift && e.Key is Key.T or Key.D or Key.U or Key.W or Key.F4 or Key.K)
        {
            return true;
        }
        if (!isCtrl && isAlt && isShift && e.Key is Key.Right or Key.V or Key.Down or Key.H or Key.Z)
        {
            return true;
        }
        return !isCtrl && !isAlt && e.Key == Key.F6;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (CloseConfirmModal?.IsVisible == true)
        {
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && TryHandleEscapeKeyDown())
            {
                e.Handled = true;
                return;
            }
            if (e.Source is not Visual confirmVisual ||
                !CloseConfirmModal.IsVisualAncestorOf(confirmVisual))
            {
                e.Handled = true;
            }
            return;
        }

        if (TryHandleTabSwitcherKeyDown(e)) return;
        if (DataContext is MainViewModel switcherCheckVm && switcherCheckVm.IsTabSwitcherOpen)
        {
            e.Handled = true;
            return;
        }

        if (TryHandleActiveTabRenameKeyDown(e)) return;
        if (DataContext is MainViewModel renameCheckVm && renameCheckVm.SelectedTab?.IsRenaming == true)
        {
            return;
        }

        if (IsAnyModalOpen())
        {
            if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && TryHandleEscapeKeyDown())
            {
                e.Handled = true;
                return;
            }

            if (KeybindingsModal?.IsVisible == true && DataContext is MainViewModel kbVm && kbVm.IsCapturingKeybinding)
            {
                if (e.Source is not Visual kbCaptureVisual || !KeybindingsModal.IsVisualAncestorOf(kbCaptureVisual))
                {
                    if (!AvaloniaKeyGestureMapper.IsModifierKey(e.Key))
                    {
                        var captured = AvaloniaKeyGestureMapper.FromKeyEventArgs(e);
                        Dialogs.KeybindingsModalView.HandleCapturedGesture(kbVm, captured);
                    }
                    e.Handled = true;
                }
                return;
            }

            if (HelpModal?.IsVisible == true ||
                AboutModal?.IsVisible == true ||
                (ProfilesModal?.IsVisible == true && (e.Source is not Visual sourceVisual || !ProfilesModal.IsVisualAncestorOf(sourceVisual))) ||
                (KeybindingsModal?.IsVisible == true && (e.Source is not Visual kbVisual || !KeybindingsModal.IsVisualAncestorOf(kbVisual))))
            {
                e.Handled = true;
            }
            return;
        }

        if (HistoryDrawer?.IsDrawerOpen == true)
        {
            if (TryDispatchDrawerToggleKeybinding(e))
            {
                return;
            }

            HistoryDrawer.HandleKeyDown(e);
            return;
        }

        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && TryHandleEscapeKeyDown())
        {
            e.Handled = true;
            return;
        }

        if (AvaloniaKeyGestureMapper.IsAltGrTextKey(e))
        {
            return;
        }

        TryDispatchWindowKeybinding(e);
    }

    private bool TryDispatchDrawerToggleKeybinding(KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return false;
        var activeShellType = vm.SelectedTab?.ActivePane?.ShellType ?? vm.SelectedTab?.ShellType;
        var isAltBuffer = vm.SelectedTab?.ActivePane?.TerminalModel.IsAlternateBufferActive ?? false;
        var actionId = KeybindingRouter.ResolveAction(vm.KeybindingService, e, activeShellType, isPaneFocused: false, isAltBuffer);
        if (actionId is not (KeybindingActions.DrawerHistoryCmd or KeybindingActions.DrawerHistoryDir or KeybindingActions.DrawerActions))
        {
            return false;
        }

        return TryExecuteWindowAction(vm, actionId, e);
    }

    private bool TryDispatchWindowKeybinding(KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return false;

        var isInsideTextBox = IsSourceInsideTextBox(e.Source);
        var isPaneFocused = !isInsideTextBox && IsSourceInsideTerminalControl(e.Source);
        var activeShellType = vm.SelectedTab?.ActivePane?.ShellType ?? vm.SelectedTab?.ShellType;
        var isAltBuffer = vm.SelectedTab?.ActivePane?.TerminalModel.IsAlternateBufferActive ?? false;

        var actionId = KeybindingRouter.ResolveAction(vm.KeybindingService, e, activeShellType, isPaneFocused, isAltBuffer);
        if (actionId == null && !isInsideTextBox && !isPaneFocused &&
            ((e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt)) != 0 ||
             (e.KeyModifiers == KeyModifiers.Shift && e.Key == Key.Insert)))
        {
            var probeAction = KeybindingRouter.ResolveAction(vm.KeybindingService, e, activeShellType, isPaneFocused: true, isAltBuffer);
            if (probeAction == KeybindingActions.TerminalPaste)
            {
                actionId = probeAction;
            }
        }

        if (actionId == null) return false;

        var definition = vm.KeybindingService.GetActionDefinition(actionId);
        if (definition == null) return false;

        if (definition.Scope == KeybindingScope.Terminal)
        {
            if (isPaneFocused || isInsideTextBox)
            {
                return false;
            }

            return actionId == KeybindingActions.TerminalPaste && TryHandleCtrlShiftPasteKeyDown(e);
        }

        if (isInsideTextBox)
        {
            if (actionId == KeybindingActions.TerminalCopy || IsStandardTextBoxEditingGesture(e))
            {
                return false;
            }

            var hasCtrlOrAlt = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Alt)) != 0;
            if (!hasCtrlOrAlt && !FunctionKeyRouting.IsFunctionKey(e.Key))
            {
                return false;
            }
        }

        return TryExecuteWindowAction(vm, actionId, e);
    }

    private bool TryExecuteWindowAction(MainViewModel vm, string actionId, KeyEventArgs e)
    {
        switch (actionId)
        {
            case KeybindingActions.TabNew: vm.AddNewTab(); break;
            case KeybindingActions.TabDuplicate: vm.DuplicateTab(); break;
            case KeybindingActions.TabUndock: _ = vm.UndockTabAsync(); break;
            case KeybindingActions.TabClosePaneOrTab: vm.CloseActivePaneOrTab(); break;
            case KeybindingActions.TabRename:
                if (vm.SelectedTab == null) return false;
                vm.SelectedTab.StartRenaming();
                break;
            case KeybindingActions.TabSwitcherNext: vm.ShowTabSwitcher(forward: true, isKeyboardTriggered: true); break;
            case KeybindingActions.TabSwitcherPrev: vm.ShowTabSwitcher(forward: false, isKeyboardTriggered: true); break;
            case KeybindingActions.TabCycleNext: vm.CycleNextTab(); break;
            case KeybindingActions.TabCyclePrev: vm.CyclePreviousTab(); break;
            case KeybindingActions.TabMoveLeft: vm.MoveSelectedTab(-1); break;
            case KeybindingActions.TabMoveRight: vm.MoveSelectedTab(1); break;
            case KeybindingActions.TabSelectIndex1: vm.SelectTabByIndex(0); break;
            case KeybindingActions.TabSelectIndex2: vm.SelectTabByIndex(1); break;
            case KeybindingActions.TabSelectIndex3: vm.SelectTabByIndex(2); break;
            case KeybindingActions.TabSelectIndex4: vm.SelectTabByIndex(3); break;
            case KeybindingActions.TabSelectIndex5: vm.SelectTabByIndex(4); break;
            case KeybindingActions.TabSelectIndex6: vm.SelectTabByIndex(5); break;
            case KeybindingActions.TabSelectIndex7: vm.SelectTabByIndex(6); break;
            case KeybindingActions.TabSelectIndex8: vm.SelectTabByIndex(7); break;
            case KeybindingActions.TabSelectLast: vm.SelectTabByIndex(-1); break;

            case KeybindingActions.PaneSplitRight: vm.SplitActiveTabRight(); break;
            case KeybindingActions.PaneSplitDown: vm.SplitActiveTabDown(); break;
            case KeybindingActions.PaneToggleZoom: vm.ToggleZoomActiveTab(); break;
            case KeybindingActions.PaneFocusNext: vm.FocusNextPaneActiveTab(); break;
            case KeybindingActions.PaneFocusPrev: vm.FocusPreviousPaneActiveTab(); break;

            case KeybindingActions.TerminalCopy: return TryHandleCtrlShiftCopyKeyDown(e);
            case KeybindingActions.TerminalPaste: return TryHandleCtrlShiftPasteKeyDown(e);
            case KeybindingActions.TerminalClearBuffer:
                if (vm.SelectedTab == null) return false;
                vm.ClearActiveTabBuffer();
                break;
            case KeybindingActions.TerminalSearch:
                if (vm.SelectedTab == null) return false;
                vm.SelectedTab.OpenSearch();
                break;
            case KeybindingActions.TerminalSearchNext:
                if (vm.SelectedTab == null || !(vm.SelectedTab.ActivePane?.IsSearchOpen ?? vm.SelectedTab.IsSearchOpen))
                {
                    return false;
                }
                vm.SelectedTab.SearchNext();
                break;

            case KeybindingActions.DrawerHistoryCmd: OpenOrToggleHistoryDrawer(0); break;
            case KeybindingActions.DrawerHistoryDir: OpenOrToggleHistoryDrawer(1); break;
            case KeybindingActions.DrawerActions: OpenOrToggleHistoryDrawer(2); break;
            case KeybindingActions.DrawerPickFile: _ = PickAndInsertFileAsync(); break;
            case KeybindingActions.DrawerPickFolder: _ = PickAndInsertFolderAsync(); break;
            case KeybindingActions.DrawerOpenExplorer: OpenActiveTabInFileBrowser(); break;

            case KeybindingActions.WindowHelp: ShowHelpModal(); break;
            case KeybindingActions.WindowFontIncrease: vm.IncreaseTerminalFontSize(); break;
            case KeybindingActions.WindowFontDecrease: vm.DecreaseTerminalFontSize(); break;
            case KeybindingActions.WindowFontReset: vm.ResetTerminalFontSize(); break;

            default: return false;
        }

        e.Handled = true;
        return true;
    }

    private bool TryHandleTabSwitcherKeyDown(KeyEventArgs e)
    {
        if (DataContext is not MainViewModel switcherVm || !switcherVm.IsTabSwitcherOpen) return false;
        var isShift = (e.KeyModifiers & KeyModifiers.Shift) != 0;

        switch (e.Key)
        {
            case Key.Tab or Key.PageDown or Key.Down:
                switcherVm.AdvanceTabSwitcher(forward: !isShift);
                break;
            case Key.PageUp or Key.Up:
                switcherVm.AdvanceTabSwitcher(forward: false);
                break;
            case Key.Enter:
                switcherVm.CommitTabSwitcher();
                FocusActiveTerminal();
                break;
            case Key.Escape:
                switcherVm.CancelTabSwitcher();
                FocusActiveTerminal();
                break;
            default:
                return false;
        }

        e.Handled = true;
        return true;
    }

    private bool TryHandleCtrlShiftCopyKeyDown(KeyEventArgs e)
    {
        if (IsSourceInsideTextBox(e.Source)) return false;
        if (DataContext is not MainViewModel cVm || cVm.SelectedTab?.ActivePane == null) return false;
        var pane = cVm.SelectedTab.ActivePane;
        var term = GetActiveTerminalControl();
        var hasSelection = (term?.HasSelection == true) || pane.TerminalModel.HasSelection;
        if (!hasSelection) return false;

        var rawText = (term != null && !string.IsNullOrEmpty(term.SelectedText)) ? term.SelectedText : pane.TerminalModel.SelectedText;
        var text = TerminalTabViewModel.CleanSelectedTerminalText(rawText);
        if (!string.IsNullOrEmpty(text) && Clipboard != null)
        {
            _ = SetClipboardTextSafeAsync(text);
            pane.TerminalModel.ClearSelection();
        }
        e.Handled = true;
        return true;
    }

    private bool TryHandleCtrlShiftPasteKeyDown(KeyEventArgs e)
    {
        if (IsSourceInsideTextBox(e.Source)) return false;
        if (DataContext is not MainViewModel pVm || pVm.SelectedTab?.ActivePane == null) return false;
        var pane = pVm.SelectedTab.ActivePane;
        if (Clipboard == null || !pane.IsRunning) return false;

        _ = PasteToPaneAsync(pane);
        e.Handled = true;
        return true;
    }

    private bool TryHandleActiveTabRenameKeyDown(KeyEventArgs e)
    {
        if (DataContext is not MainViewModel rVm || rVm.SelectedTab?.IsRenaming != true) return false;
        if (e.Key == Key.Enter)
        {
            rVm.SelectedTab.CommitRenaming();
            FocusActiveTerminal();
            e.Handled = true;
            return true;
        }
        if (e.Key == Key.Escape)
        {
            rVm.SelectedTab.CancelRenaming();
            FocusActiveTerminal();
            e.Handled = true;
            return true;
        }
        return false;
    }

    private bool TryHandleEscapeKeyDown()
    {
        if (DataContext is MainViewModel dvm && dvm.IsTabSwitcherOpen)
        {
            dvm.CancelTabSwitcher();
            FocusActiveTerminal();
            return true;
        }
        if (HelpModal?.IsVisible == true) { HideHelpModal(); return true; }
        if (AboutModal?.IsVisible == true) { HideAboutModal(); return true; }
        if (CloseConfirmModal?.IsVisible == true && DataContext is MainViewModel cvm)
        {
            cvm.CancelCloseConfirmation();
            return true;
        }
        if (ProfilesModal?.IsVisible == true && DataContext is MainViewModel pvm)
        {
            if (pvm.IsEditingProfile)
            {
                pvm.CancelEditProfile();
            }
            else
            {
                pvm.CloseProfilesModal();
                FocusActiveTerminal();
            }
            return true;
        }
        if (KeybindingsModal?.IsVisible == true && DataContext is MainViewModel kvm)
        {
            if (kvm.IsCapturingKeybinding)
            {
                kvm.CancelCaptureKeybinding();
            }
            else if (kvm.HasPendingKeybindingConflict)
            {
                kvm.CancelPendingConflict();
            }
            else
            {
                kvm.CloseKeybindingsModal();
                FocusActiveTerminal();
            }
            return true;
        }
        if (HistoryDrawer?.IsDrawerOpen == true) { HideHistoryDrawerAndFocusTerminal(); return true; }
        if (DataContext is MainViewModel tvm && tvm.SelectedTab != null &&
            (tvm.SelectedTab.ActivePane?.IsSearchOpen ?? tvm.SelectedTab.IsSearchOpen))
        {
            tvm.SelectedTab.CloseSearch();
            FocusActiveTerminal();
            return true;
        }
        return false;
    }

    private void OnWindowKeyUp(object? sender, KeyEventArgs e)
    {
        if (DataContext is MainViewModel vm && vm.IsTabSwitcherOpen && vm.TabSwitcherIsKeyboardTriggered)
        {
            // When Ctrl key is released (or Ctrl is no longer present in modifier flags), commit tab switch
            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl || (e.KeyModifiers & KeyModifiers.Control) == 0)
            {
                vm.CommitTabSwitcher();
                FocusActiveTerminal();
                e.Handled = true;
            }
        }
    }

    private static bool IsSourceInsideTextBox(object? source)
    {
        return source is Visual visual && (visual is TextBox || visual.FindAncestorOfType<TextBox>() != null);
    }

    private static bool IsStandardTextBoxEditingGesture(KeyEventArgs e)
    {
        var modifiers = e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt);
        if (modifiers == KeyModifiers.Control)
        {
            return e.Key is Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y
                or Key.Insert or Key.Back or Key.Delete or Key.Home or Key.End or Key.Left or Key.Right;
        }

        if (modifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            return e.Key is Key.Left or Key.Right or Key.Home or Key.End or Key.Z;
        }

        return modifiers == KeyModifiers.Shift && e.Key is Key.Insert or Key.Delete;
    }

    private static bool IsSourceInsideTerminalControl(object? source)
    {
        return source is Visual visual && (visual is TerminalControl || visual.FindAncestorOfType<TerminalControl>() != null);
    }

    private async Task PickAndInsertFileAsync()
    {
        await PickAndInsertPathAsync(isFolder: false);
    }

    private async Task PickAndInsertFolderAsync()
    {
        await PickAndInsertPathAsync(isFolder: true);
    }

    private async Task PickAndInsertPathAsync(bool isFolder)
    {
        if (DataContext is not MainViewModel vm || vm.SelectedTab == null) return;

        try
        {
            string? path = isFolder
                ? await StoragePickerHelper.PickSingleFolderAsync(
                    this,
                    vm.Loc["Dialog_PickFolder_Title"],
                    vm.SelectedTab.WorkingDirectory,
                    "MainWindow.Keyboard")
                : await StoragePickerHelper.PickSingleFileAsync(
                    this,
                    vm.Loc["Dialog_PickFile_Title"],
                    vm.SelectedTab.WorkingDirectory,
                    logContext: "MainWindow.Keyboard");

            if (!string.IsNullOrWhiteSpace(path))
            {
                vm.SelectedTab.InsertPath(path);
            }
        }
        finally
        {
            FocusActiveTerminal();
        }
    }

    private void OpenActiveTabInFileBrowser()
    {
        if (DataContext is MainViewModel vm && vm.SelectedTab != null)
        {
            vm.SelectedTab.OpenInFileBrowser();
        }
    }

    private Task SetClipboardTextSafeAsync(string text) =>
        ClipboardHelper.TrySetTextAsync(Clipboard, text, "MainWindow.Keyboard");

    private Task PasteToPaneAsync(TerminalPaneViewModel pane) =>
        ClipboardHelper.PasteToPaneAsync(
            pane,
            () => ClipboardHelper.TryGetTextAsync(Clipboard, "MainWindow.Keyboard"),
            "MainWindow.Keyboard");
}
