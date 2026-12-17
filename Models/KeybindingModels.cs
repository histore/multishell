using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MultiShell.Models;

/// <summary>
/// Defines whether a keybinding rule executes an application action or passes the keystroke through to ConPTY.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<KeybindingBehavior>))]
public enum KeybindingBehavior
{
    Bind,
    Passthrough
}

/// <summary>
/// Logical categories for organizing actions in the keybinding catalog and editor.
/// </summary>
public enum KeybindingCategory
{
    Tabs,
    Panes,
    Terminal,
    Drawer,
    Window
}

/// <summary>
/// Evaluation scope of an action during keyboard routing.
/// </summary>
public enum KeybindingScope
{
    Window,
    Terminal
}

/// <summary>
/// Well-known action identifiers in the MultiShell keybinding catalog.
/// </summary>
public static class KeybindingActions
{
    public const string TabNew = "tab.new";
    public const string TabDuplicate = "tab.duplicate";
    public const string TabUndock = "tab.undock";
    public const string TabClosePaneOrTab = "tab.closePaneOrTab";
    public const string TabRename = "tab.rename";
    public const string TabSwitcherNext = "tab.switcherNext";
    public const string TabSwitcherPrev = "tab.switcherPrev";
    public const string TabCycleNext = "tab.cycleNext";
    public const string TabCyclePrev = "tab.cyclePrev";
    public const string TabMoveLeft = "tab.moveLeft";
    public const string TabMoveRight = "tab.moveRight";
    public const string TabSelectIndex1 = "tab.selectIndex1";
    public const string TabSelectIndex2 = "tab.selectIndex2";
    public const string TabSelectIndex3 = "tab.selectIndex3";
    public const string TabSelectIndex4 = "tab.selectIndex4";
    public const string TabSelectIndex5 = "tab.selectIndex5";
    public const string TabSelectIndex6 = "tab.selectIndex6";
    public const string TabSelectIndex7 = "tab.selectIndex7";
    public const string TabSelectIndex8 = "tab.selectIndex8";
    public const string TabSelectLast = "tab.selectLast";

    public const string PaneSplitRight = "pane.splitRight";
    public const string PaneSplitDown = "pane.splitDown";
    public const string PaneToggleZoom = "pane.toggleZoom";
    public const string PaneFocusNext = "pane.focusNext";
    public const string PaneFocusPrev = "pane.focusPrev";
    public const string PaneNavigateLeft = "pane.navigateLeft";
    public const string PaneNavigateRight = "pane.navigateRight";
    public const string PaneNavigateUp = "pane.navigateUp";
    public const string PaneNavigateDown = "pane.navigateDown";
    public const string PaneResizeLeft = "pane.resizeLeft";
    public const string PaneResizeRight = "pane.resizeRight";
    public const string PaneResizeUp = "pane.resizeUp";
    public const string PaneResizeDown = "pane.resizeDown";

    public const string TerminalSmartCopyOrInterrupt = "terminal.smartCopyOrInterrupt";
    public const string TerminalCopy = "terminal.copy";
    public const string TerminalPaste = "terminal.paste";
    public const string TerminalInsertLineFeed = "terminal.insertLineFeed";
    public const string TerminalClearBuffer = "terminal.clearBuffer";
    public const string TerminalSearch = "terminal.search";
    public const string TerminalSearchNext = "terminal.searchNext";
    public const string TerminalPageUp = "terminal.pageUp";
    public const string TerminalPageDown = "terminal.pageDown";

    public const string DrawerHistoryCmd = "drawer.historyCmd";
    public const string DrawerHistoryDir = "drawer.historyDir";
    public const string DrawerActions = "drawer.actions";
    public const string DrawerPickFile = "drawer.pickFile";
    public const string DrawerPickFolder = "drawer.pickFolder";
    public const string DrawerOpenExplorer = "drawer.openExplorer";

    public const string WindowHelp = "window.help";
    public const string WindowFontIncrease = "window.fontIncrease";
    public const string WindowFontDecrease = "window.fontDecrease";
    public const string WindowFontReset = "window.fontReset";
}

/// <summary>
/// UI-agnostic representation of a keyboard gesture with case-insensitive normalized key matching.
/// </summary>
public sealed record KeyGestureSpec(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("ctrl")] bool Ctrl = false,
    [property: JsonPropertyName("shift")] bool Shift = false,
    [property: JsonPropertyName("alt")] bool Alt = false)
{
    /// <summary>
    /// Normalizes common key name aliases (e.g. Return -> Enter, Prior -> PageUp, Next -> PageDown).
    /// </summary>
    public static string NormalizeKeyName(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return string.Empty;
        }

        var trimmed = key.Trim();
        return trimmed.ToUpperInvariant() switch
        {
            "RETURN" => "Enter",
            "PRIOR" => "PageUp",
            "NEXT" => "PageDown",
            "CAPITAL" => "CapsLock",
            _ => trimmed
        };
    }

    /// <summary>
    /// Returns a copy with canonical key naming.
    /// </summary>
    public KeyGestureSpec Normalize() => this with { Key = NormalizeKeyName(Key) };

    public bool Equals(KeyGestureSpec? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return Ctrl == other.Ctrl
            && Shift == other.Shift
            && Alt == other.Alt
            && string.Equals(NormalizeKeyName(Key), NormalizeKeyName(other.Key), StringComparison.OrdinalIgnoreCase);
    }

    public override int GetHashCode()
    {
        var normalized = NormalizeKeyName(Key);
        return HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(normalized),
            Ctrl,
            Shift,
            Alt);
    }
}

/// <summary>
/// User-configured override or collision-bypass rule for an action in a global or shell-type scope.
/// </summary>
public sealed record KeybindingOverride(
    [property: JsonPropertyName("actionId")] string ActionId,
    [property: JsonPropertyName("behavior")] KeybindingBehavior Behavior,
    [property: JsonPropertyName("gestures")] List<KeyGestureSpec>? Gestures = null,
    [property: JsonPropertyName("targetGesture")] KeyGestureSpec? TargetGesture = null,
    [property: JsonPropertyName("shellTypes"), JsonConverter(typeof(ShellTypeListJsonConverter))] List<ShellType>? ShellTypes = null,
    [property: JsonPropertyName("onlyWhenAlternateBuffer")] bool OnlyWhenAlternateBuffer = false);

/// <summary>
/// Root persistence schema for custom keybindings (%LocalAppData%\MultiShell\keybindings.json).
/// </summary>
public sealed record KeybindingsConfig(
    [property: JsonPropertyName("version")] int Version = 1,
    [property: JsonPropertyName("overrides")] List<KeybindingOverride>? Overrides = null);

/// <summary>
/// Classifies keybinding collisions detected during conflict analysis.
/// </summary>
public enum KeybindingConflictKind
{
    ScopeCollision,
    GlobalShadowedByShellOverride
}

/// <summary>
/// Classifies layout or terminal-input risks on user-configured keybindings.
/// </summary>
public enum KeybindingWarningKind
{
    AltGrCollisionRisk,
    TerminalInputShadowing
}

/// <summary>
/// Represents a gesture collision or scope-shadowing relationship between two actions.
/// </summary>
public sealed record KeybindingConflict(
    string ActionId,
    string ConflictingActionId,
    KeyGestureSpec Gesture,
    IReadOnlyList<ShellType>? OverlappingShellTypes,
    KeybindingConflictKind Kind);

/// <summary>
/// Represents a keyboard-layout or terminal-input warning for a user-assigned gesture.
/// </summary>
public sealed record KeybindingWarning(
    string ActionId,
    KeyGestureSpec Gesture,
    KeybindingWarningKind Kind);

/// <summary>
/// Aggregated result of keybinding conflict and risk analysis.
/// </summary>
public sealed record KeybindingAnalysisResult(
    IReadOnlyList<KeybindingConflict> Conflicts,
    IReadOnlyList<KeybindingWarning> Warnings)
{
    public bool HasConflicts => Conflicts.Count > 0;
    public bool HasWarnings => Warnings.Count > 0;
}

/// <summary>
/// Static catalog definition for a bindable MultiShell action.
/// </summary>
public sealed record KeybindingActionDefinition(
    string ActionId,
    KeybindingCategory Category,
    KeybindingScope Scope,
    IReadOnlyList<KeyGestureSpec> DefaultGestures,
    string LocalizationKey);

/// <summary>
/// Active terminal/window state evaluated when resolving a keybinding.
/// </summary>
public readonly record struct KeybindingContext(
    ShellType? ActiveShellType,
    bool IsPaneFocused,
    bool IsAlternateBufferActive);

/// <summary>
/// NativeAOT-compatible converter serializing <see cref="ShellType"/> lists as string names
/// without changing integer serialization on legacy models such as <see cref="TabState"/>.
/// </summary>
public sealed class ShellTypeListJsonConverter : JsonConverter<List<ShellType>?>
{
    public override List<ShellType>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected JSON array for shellTypes.");
        }

        var result = new List<ShellType>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
            {
                return result;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                var raw = reader.GetString();
                if (!string.IsNullOrWhiteSpace(raw) && Enum.TryParse<ShellType>(raw, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
                {
                    result.Add(parsed);
                }
            }
            else if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int num))
            {
                var parsed = (ShellType)num;
                if (Enum.IsDefined(parsed))
                {
                    result.Add(parsed);
                }
            }
            else if (reader.TokenType is JsonTokenType.StartArray or JsonTokenType.StartObject)
            {
                reader.Skip();
            }
        }

        throw new JsonException("Unexpected end of JSON array for shellTypes.");
    }

    public override void Write(Utf8JsonWriter writer, List<ShellType>? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        foreach (var shellType in value)
        {
            writer.WriteStringValue(shellType.ToString());
        }
        writer.WriteEndArray();
    }
}
