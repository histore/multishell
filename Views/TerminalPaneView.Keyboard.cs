using System.Text;
using Avalonia.Input;
using MultiShell.Models;
using MultiShell.ViewModels;

namespace MultiShell.Views;

/// <summary>
/// Partial class handling terminal keyboard input, AltGr workaround, clipboard shortcuts,
/// scrollback PageUp/PageDown routing, and split-pane navigation shortcuts.
/// </summary>
public partial class TerminalPaneView
{
    private void ResetAltGrState()
    {
        if (DataContext is TerminalPaneViewModel pane)
        {
            pane.Tab.IsAltGrActive = false;
        }
    }

    private void OnTerminalKeyUp(object? sender, KeyEventArgs e)
    {
        // AltGr is reported as Ctrl+Alt; clear once either modifier is released
        // (including when the modifier key itself is released).
        var modifiers = e.KeyModifiers;
        var stillAltGr = (modifiers & KeyModifiers.Control) != 0 && (modifiers & KeyModifiers.Alt) != 0;
        if (!stillAltGr)
        {
            ResetAltGrState();
        }

        // Standalone modifier keys: mark handled so terminal control doesn't misprocess
        if (AvaloniaKeyGestureMapper.IsModifierKey(e.Key))
        {
            e.Handled = true;
        }
    }

    private void OnTerminalKeyDown(object? sender, KeyEventArgs e)
    {
        // Prevent standalone modifier keys (Ctrl, Shift, Alt, Meta) from destroying active text selection
        if (AvaloniaKeyGestureMapper.IsModifierKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (DataContext is not TerminalPaneViewModel vm) return;

        var isAlt = (e.KeyModifiers & KeyModifiers.Alt) != 0;
        var isCtrl = (e.KeyModifiers & KeyModifiers.Control) != 0;

        // AltGr (e.g. AltGr+Q = '@' on German layouts) arrives as Ctrl+Alt. Flag it so the
        // terminal control's bogus Ctrl+<letter> control byte is dropped and only the text input passes.
        vm.Tab.IsAltGrActive = isCtrl && isAlt;
        if (AvaloniaKeyGestureMapper.IsAltGrTextKey(e))
        {
            e.Handled = true;
            if (vm.IsRunning)
            {
                vm.SendInput(Encoding.UTF8.GetBytes(e.KeySymbol!));
            }
            return;
        }

        var actionId = KeybindingRouter.ResolveAction(
            vm.Tab.KeybindingService,
            e,
            vm.ShellType,
            isPaneFocused: true,
            vm.TerminalModel.IsAlternateBufferActive);

        if (actionId == null) return;

        var hasSelection = vm.TerminalModel.HasSelection || Terminal.HasSelection;
        if (KeybindingRouter.TryExecutePaneAction(
            actionId,
            vm,
            hasSelection,
            () => _ = TryCopySelectionAsync(vm),
            () => _ = PasteFromClipboardAsync(vm),
            isAltModifier: isAlt))
        {
            e.Handled = true;
        }
    }
}
