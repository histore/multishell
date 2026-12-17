using System.Threading.Tasks;
using Avalonia.Input;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;

namespace MultiShell.Views;

/// <summary>
/// Centralizes keybinding resolution and action dispatch for <see cref="MainWindow"/> and <see cref="TerminalPaneView"/>.
/// </summary>
internal static class KeybindingRouter
{
    /// <summary>
    /// Resolves the action ID for an Avalonia key event within the active terminal/window context.
    /// </summary>
    public static string? ResolveAction(
        IKeybindingService keybindingService,
        KeyEventArgs e,
        ShellType? activeShellType,
        bool isPaneFocused,
        bool isAlternateBufferActive)
    {
        var gesture = AvaloniaKeyGestureMapper.FromKeyEventArgs(e);
        var context = new KeybindingContext(activeShellType, isPaneFocused, isAlternateBufferActive);
        return keybindingService.ResolveAction(gesture, context);
    }

    /// <summary>
    /// Executes a terminal-pane-scoped action on the specified <see cref="TerminalPaneViewModel"/>.
    /// Returns true if the action was handled.
    /// </summary>
    public static bool TryExecutePaneAction(
        string actionId,
        TerminalPaneViewModel vm,
        bool hasSelection,
        System.Action copySelectionAction,
        System.Action pasteAction,
        bool isAltModifier = false)
    {
        switch (actionId)
        {
            case KeybindingActions.TerminalPageUp:
                if (vm.TerminalModel.IsAlternateBufferActive || isAltModifier)
                {
                    vm.SendPageUp(alt: isAltModifier);
                }
                else
                {
                    vm.PageUp();
                }
                return true;

            case KeybindingActions.TerminalPageDown:
                if (vm.TerminalModel.IsAlternateBufferActive || isAltModifier)
                {
                    vm.SendPageDown(alt: isAltModifier);
                }
                else
                {
                    vm.PageDown();
                }
                return true;

            case KeybindingActions.TerminalCopy:
                copySelectionAction();
                return true;

            case KeybindingActions.TerminalSmartCopyOrInterrupt:
                if (hasSelection)
                {
                    copySelectionAction();
                }
                else
                {
                    vm.SendInput([0x03]);
                }
                return true;

            case KeybindingActions.TerminalPaste:
                pasteAction();
                return true;

            case KeybindingActions.TerminalInsertLineFeed:
                if (vm.IsRunning)
                {
                    vm.SendInput([0x0A]);
                }
                return true;

            case KeybindingActions.TerminalSearch:
                vm.OpenSearch();
                return true;

            case KeybindingActions.TerminalSearchNext:
                if (vm.IsSearchOpen)
                {
                    vm.Tab.SearchNext();
                    return true;
                }
                return false;

            case KeybindingActions.TerminalClearBuffer:
                vm.Tab.ClearBuffer();
                return true;

            case KeybindingActions.PaneSplitRight:
                vm.Tab.SplitRight();
                return true;

            case KeybindingActions.PaneSplitDown:
                vm.Tab.SplitDown();
                return true;

            case KeybindingActions.PaneToggleZoom:
                vm.Tab.ToggleZoom();
                return true;

            case KeybindingActions.PaneFocusNext:
                vm.Tab.FocusNextPane();
                return true;

            case KeybindingActions.PaneFocusPrev:
                vm.Tab.FocusPreviousPane();
                return true;

            case KeybindingActions.PaneNavigateLeft:
                vm.Tab.NavigatePane(PaneNavigationDirection.Left);
                return true;

            case KeybindingActions.PaneNavigateRight:
                vm.Tab.NavigatePane(PaneNavigationDirection.Right);
                return true;

            case KeybindingActions.PaneNavigateUp:
                vm.Tab.NavigatePane(PaneNavigationDirection.Up);
                return true;

            case KeybindingActions.PaneNavigateDown:
                vm.Tab.NavigatePane(PaneNavigationDirection.Down);
                return true;

            case KeybindingActions.PaneResizeLeft:
                vm.Tab.ResizeActivePane(PaneNavigationDirection.Left);
                return true;

            case KeybindingActions.PaneResizeRight:
                vm.Tab.ResizeActivePane(PaneNavigationDirection.Right);
                return true;

            case KeybindingActions.PaneResizeUp:
                vm.Tab.ResizeActivePane(PaneNavigationDirection.Up);
                return true;

            case KeybindingActions.PaneResizeDown:
                vm.Tab.ResizeActivePane(PaneNavigationDirection.Down);
                return true;

            case KeybindingActions.TabClosePaneOrTab:
                if (vm.Tab.HasMultiplePanes)
                {
                    vm.Tab.CloseActivePane();
                    return true;
                }
                return false;

            default:
                return false;
        }
    }
}
