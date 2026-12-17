using System.Collections.Generic;
using System.Linq;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Formats <see cref="KeyGestureSpec"/> instances and resolved action shortcuts into localized display strings.
/// </summary>
public static class KeyGestureFormatter
{
    /// <summary>
    /// Formats a single <see cref="KeyGestureSpec"/> into a concise display label (e.g. "Ctrl + Shift + F").
    /// </summary>
    public static string FormatGesture(KeyGestureSpec gesture)
    {
        if (gesture == null || string.IsNullOrWhiteSpace(gesture.Key))
        {
            return string.Empty;
        }

        var parts = new List<string>(4);
        if (gesture.Ctrl) parts.Add("Ctrl");
        if (gesture.Alt) parts.Add("Alt");
        if (gesture.Shift) parts.Add("Shift");
        parts.Add(FormatKeyName(gesture.Key));
        return string.Join(" + ", parts);
    }

    /// <summary>
    /// Formats a list of gestures joined with " / ", or returns <paramref name="passthroughLabel"/> when passed through.
    /// </summary>
    public static string FormatActionGestures(
        IKeybindingService keybindingService,
        string actionId,
        KeybindingContext context,
        string passthroughLabel)
    {
        if (keybindingService.IsPassthrough(actionId, context))
        {
            return passthroughLabel;
        }

        var gestures = keybindingService.GetEffectiveGestures(actionId, context);
        if (gestures.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(" / ", gestures.Select(FormatGesture));
    }

    /// <summary>
    /// Formats a compact single-gesture label (no spaces around '+') suitable for menu items and buttons.
    /// </summary>
    public static string FormatCompact(
        IKeybindingService keybindingService,
        string actionId,
        KeybindingContext context,
        string passthroughLabel)
    {
        if (keybindingService.IsPassthrough(actionId, context))
        {
            return passthroughLabel;
        }

        var gestures = keybindingService.GetEffectiveGestures(actionId, context);
        if (gestures.Count == 0)
        {
            return string.Empty;
        }

        var g = gestures[0];
        var parts = new List<string>(4);
        if (g.Ctrl) parts.Add("Ctrl");
        if (g.Alt) parts.Add("Alt");
        if (g.Shift) parts.Add("Shift");
        parts.Add(FormatKeyName(g.Key));
        return string.Join("+", parts);
    }

    private static string FormatKeyName(string rawKey)
    {
        var normalized = KeyGestureSpec.NormalizeKeyName(rawKey);
        return normalized.ToUpperInvariant() switch
        {
            "PAGEUP" => "PgUp",
            "PAGEDOWN" => "PgDn",
            "INSERT" => "Ins",
            "OEMPLUS" or "ADD" => "+",
            "OEMMINUS" or "SUBTRACT" => "-",
            "D0" or "NUMPAD0" => "0",
            "D1" or "NUMPAD1" => "1",
            "D2" or "NUMPAD2" => "2",
            "D3" or "NUMPAD3" => "3",
            "D4" or "NUMPAD4" => "4",
            "D5" or "NUMPAD5" => "5",
            "D6" or "NUMPAD6" => "6",
            "D7" or "NUMPAD7" => "7",
            "D8" or "NUMPAD8" => "8",
            "D9" or "NUMPAD9" => "9",
            "RIGHT" => "➔",
            "LEFT" => "⬅",
            "UP" => "⬆",
            "DOWN" => "⬇",
            _ => normalized.Length == 1 ? normalized.ToUpperInvariant() : normalized
        };
    }
}
