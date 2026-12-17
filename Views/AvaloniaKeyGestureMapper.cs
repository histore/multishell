using Avalonia.Input;
using MultiShell.Models;

namespace MultiShell.Views;

/// <summary>
/// Translates Avalonia keyboard events and gestures to/from UI-agnostic <see cref="KeyGestureSpec"/> models.
/// </summary>
public static class AvaloniaKeyGestureMapper
{
    /// <summary>
    /// Converts an Avalonia <see cref="KeyEventArgs"/> into a normalized <see cref="KeyGestureSpec"/>.
    /// </summary>
    public static KeyGestureSpec FromKeyEventArgs(KeyEventArgs e)
    {
        var modifiers = e.KeyModifiers;
        var isCtrl = (modifiers & KeyModifiers.Control) != 0;
        var isShift = (modifiers & KeyModifiers.Shift) != 0;
        var isAlt = (modifiers & KeyModifiers.Alt) != 0;

        var normalizedKey = KeyGestureSpec.NormalizeKeyName(e.Key.ToString());
        return new KeyGestureSpec(normalizedKey, isCtrl, isShift, isAlt);
    }

    /// <summary>
    /// Returns true if the key is a standalone modifier key (Ctrl, Shift, Alt, Win).
    /// </summary>
    public static bool IsModifierKey(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    /// <summary>
    /// Returns true when Ctrl+Alt produces a printable character (AltGr on German/international layouts).
    /// </summary>
    public static bool IsAltGrTextKey(KeyEventArgs e)
    {
        var isCtrl = (e.KeyModifiers & KeyModifiers.Control) != 0;
        var isAlt = (e.KeyModifiers & KeyModifiers.Alt) != 0;
        return isCtrl && isAlt && !string.IsNullOrEmpty(e.KeySymbol) && !char.IsControl(e.KeySymbol[0]);
    }
}
