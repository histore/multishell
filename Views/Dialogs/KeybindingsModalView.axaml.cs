using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MultiShell.ViewModels;

namespace MultiShell.Views.Dialogs;

public partial class KeybindingsModalView : UserControl
{
    public KeybindingsModalView()
    {
        InitializeComponent();

        if (KeybindingsModalOverlay != null)
        {
            KeybindingsModalOverlay.PointerPressed += (_, e) =>
            {
                if (e.Source == KeybindingsModalOverlay && DataContext is MainViewModel vm)
                {
                    vm.CloseKeybindingsModal();
                }
            };
        }

        AddHandler(InputElement.KeyDownEvent, OnModalKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnModalKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm || !vm.IsCapturingKeybinding)
        {
            return;
        }

        if (AvaloniaKeyGestureMapper.IsModifierKey(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            vm.CancelCaptureKeybinding();
            e.Handled = true;
            return;
        }

        var captured = AvaloniaKeyGestureMapper.FromKeyEventArgs(e);
        _ = vm.HandleCapturedKeyGestureAsync(captured);
        e.Handled = true;
    }
}
