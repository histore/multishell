using System;
using System.IO;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MultiShell.Models;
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

    internal static async void HandleCapturedGesture(MainViewModel vm, KeyGestureSpec captured)
    {
        try
        {
            await vm.HandleCapturedKeyGestureAsync(captured);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ObjectDisposedException or InvalidOperationException or NotSupportedException or OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[KeybindingsModalView.HandleCapturedGesture] Failed: {ex.Message}");
        }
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
        HandleCapturedGesture(vm, captured);
        e.Handled = true;
    }
}
