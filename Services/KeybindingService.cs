using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Thread-safe keybinding catalog and scope-precedence resolver supporting global overrides,
/// multi-shell-type scopes, gesture-granular passthrough, and alternate-buffer conditions.
/// </summary>
public sealed class KeybindingService : IKeybindingService
{
    private static readonly IReadOnlyList<ShellType> s_allShellTypes =
        [ShellType.PowerShell, ShellType.NuShell, ShellType.WSL, ShellType.CMD];
    private static readonly IReadOnlyList<KeybindingActionDefinition> s_catalog = BuildCatalog();
    private static readonly Dictionary<string, KeybindingActionDefinition> s_catalogMap =
        s_catalog.ToDictionary(a => a.ActionId, StringComparer.OrdinalIgnoreCase);

    private readonly Lock _lock = new();
    private List<KeybindingOverride> _overrides = [];

    /// <summary>
    /// Shared fallback instance for standalone views/tests when no explicit service is injected.
    /// </summary>
    public static KeybindingService Default { get; } = new();

    public event Action? KeybindingsChanged;

    public KeybindingService(KeybindingsConfig? initialConfig = null)
    {
        if (initialConfig != null)
        {
            ApplyConfig(initialConfig);
        }
    }

    public IReadOnlyList<KeybindingActionDefinition> GetActionCatalog() => s_catalog;

    public KeybindingActionDefinition? GetActionDefinition(string actionId) =>
        !string.IsNullOrWhiteSpace(actionId) && s_catalogMap.TryGetValue(actionId, out var def)
            ? def
            : null;

    public IReadOnlyList<KeybindingOverride> GetOverrides()
    {
        lock (_lock)
        {
            return _overrides.ToList();
        }
    }

    public void ApplyConfig(KeybindingsConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var sanitized = SanitizeOverrides(config.Overrides);

        lock (_lock)
        {
            _overrides = sanitized;
        }

        KeybindingsChanged?.Invoke();
    }

    private static List<KeybindingOverride> SanitizeOverrides(List<KeybindingOverride>? overrides)
    {
        var sanitized = new List<KeybindingOverride>();
        if (overrides == null)
        {
            return sanitized;
        }

        foreach (var entry in overrides)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.ActionId))
            {
                System.Diagnostics.Debug.WriteLine("[KeybindingService.SanitizeOverrides] Ignored keybinding override with empty actionId.");
                continue;
            }

            if (!s_catalogMap.TryGetValue(entry.ActionId, out var def))
            {
                System.Diagnostics.Debug.WriteLine($"[KeybindingService.SanitizeOverrides] Ignored unknown actionId '{entry.ActionId}'.");
                continue;
            }

            var normalizedGestures = entry.Gestures?
                .Where(g => g != null && !string.IsNullOrWhiteSpace(g.Key))
                .Select(g => g.Normalize())
                .Distinct()
                .ToList();

            var normalizedTarget = entry.TargetGesture != null && !string.IsNullOrWhiteSpace(entry.TargetGesture.Key)
                ? entry.TargetGesture.Normalize()
                : null;

            var normalizedShells = entry.ShellTypes is { Count: > 0 }
                ? entry.ShellTypes.Distinct().ToList()
                : null;

            sanitized.Add(entry with
            {
                ActionId = def.ActionId,
                Gestures = normalizedGestures,
                TargetGesture = normalizedTarget,
                ShellTypes = normalizedShells
            });
        }

        return sanitized;
    }

    public string? ResolveAction(KeyGestureSpec gesture, KeybindingContext context)
    {
        if (gesture == null || string.IsNullOrWhiteSpace(gesture.Key))
        {
            return null;
        }

        var normalizedGesture = gesture.Normalize();
        List<KeybindingOverride> snapshot;
        lock (_lock)
        {
            snapshot = _overrides;
        }

        string? shellOverrideMatch = null;
        string? globalOverrideMatch = null;
        string? defaultMatch = null;

        foreach (var def in s_catalog)
        {
            if (def.Scope == KeybindingScope.Terminal && !context.IsPaneFocused)
            {
                continue;
            }

            // Fast path when no custom overrides are configured: avoid per-keystroke list allocations.
            if (snapshot.Count == 0)
            {
                if (defaultMatch == null)
                {
                    foreach (var defaultGesture in def.DefaultGestures)
                    {
                        if (defaultGesture.Normalize().Equals(normalizedGesture))
                        {
                            defaultMatch = def.ActionId;
                            break;
                        }
                    }
                }
                continue;
            }

            var resolved = ResolveEffectiveGesturesInternal(def, snapshot, context);
            foreach (var entry in resolved.Entries)
            {
                if (!entry.Gesture.Equals(normalizedGesture))
                {
                    continue;
                }

                switch (entry.Tier)
                {
                    case ResolutionTier.ShellOverride when shellOverrideMatch == null:
                        shellOverrideMatch = def.ActionId;
                        break;
                    case ResolutionTier.GlobalOverride when globalOverrideMatch == null:
                        globalOverrideMatch = def.ActionId;
                        break;
                    case ResolutionTier.BuiltInDefault when defaultMatch == null:
                        defaultMatch = def.ActionId;
                        break;
                }
            }
        }

        return shellOverrideMatch ?? globalOverrideMatch ?? defaultMatch;
    }

    public IReadOnlyList<KeyGestureSpec> GetEffectiveGestures(string actionId, KeybindingContext context)
    {
        if (!s_catalogMap.TryGetValue(actionId, out var def))
        {
            return Array.Empty<KeyGestureSpec>();
        }

        List<KeybindingOverride> snapshot;
        lock (_lock)
        {
            snapshot = _overrides;
        }

        return ResolveEffectiveGesturesInternal(def, snapshot, context).Gestures;
    }

    public bool IsPassthrough(string actionId, KeybindingContext context)
    {
        if (!s_catalogMap.TryGetValue(actionId, out var def))
        {
            return false;
        }

        List<KeybindingOverride> snapshot;
        lock (_lock)
        {
            snapshot = _overrides;
        }

        var resolved = ResolveEffectiveGesturesInternal(def, snapshot, context);
        return resolved.WasPassthroughApplied && resolved.Gestures.Count == 0;
    }

    public KeybindingAnalysisResult AnalyzeConflicts(KeybindingsConfig? config = null)
    {
        List<KeybindingOverride> overrides;
        if (config != null)
        {
            overrides = SanitizeOverrides(config.Overrides);
        }
        else
        {
            lock (_lock)
            {
                overrides = _overrides.ToList();
            }
        }

        var conflicts = new List<KeybindingConflict>();
        var globalCollisionKeys = new HashSet<(string A, string B, KeyGestureSpec Gesture)>();

        // 1. Global-scope collisions (evaluated for both normal and alternate buffer states)
        foreach (bool altBuffer in new[] { false, true })
        {
            var globalCtx = new KeybindingContext(null, IsPaneFocused: true, IsAlternateBufferActive: altBuffer);
            var globalByGesture = CollectBindingsByGesture(overrides, globalCtx);

            foreach (var (gesture, entries) in globalByGesture)
            {
                if (entries.Count < 2) continue;

                for (int i = 0; i < entries.Count; i++)
                {
                    for (int j = i + 1; j < entries.Count; j++)
                    {
                        var (a, b) = OrderPair(entries[i].ActionId, entries[j].ActionId);
                        if (globalCollisionKeys.Add((a, b, gesture)))
                        {
                            conflicts.Add(new KeybindingConflict(a, b, gesture, null, KeybindingConflictKind.ScopeCollision));
                        }
                    }
                }
            }
        }

        // 2. Shell-type-specific collisions and global-vs-shell shadowing
        var shellGrouped = new Dictionary<(string A, string B, KeyGestureSpec Gesture, KeybindingConflictKind Kind), List<ShellType>>();

        foreach (var shellType in s_allShellTypes)
        {
            foreach (bool altBuffer in new[] { false, true })
            {
                var shellCtx = new KeybindingContext(shellType, IsPaneFocused: true, IsAlternateBufferActive: altBuffer);
                var shellByGesture = CollectBindingsByGesture(overrides, shellCtx);

                foreach (var (gesture, entries) in shellByGesture)
                {
                    if (entries.Count < 2) continue;

                    for (int i = 0; i < entries.Count; i++)
                    {
                        for (int j = i + 1; j < entries.Count; j++)
                        {
                            var left = entries[i];
                            var right = entries[j];

                            if (left.Tier != ResolutionTier.ShellOverride && right.Tier != ResolutionTier.ShellOverride)
                            {
                                continue;
                            }

                            var kind = left.Tier == ResolutionTier.ShellOverride && right.Tier == ResolutionTier.ShellOverride
                                ? KeybindingConflictKind.ScopeCollision
                                : KeybindingConflictKind.GlobalShadowedByShellOverride;

                            string primaryId;
                            string secondaryId;
                            if (kind == KeybindingConflictKind.GlobalShadowedByShellOverride)
                            {
                                primaryId = left.Tier == ResolutionTier.ShellOverride ? left.ActionId : right.ActionId;
                                secondaryId = left.Tier == ResolutionTier.ShellOverride ? right.ActionId : left.ActionId;
                            }
                            else
                            {
                                (primaryId, secondaryId) = OrderPair(left.ActionId, right.ActionId);
                            }

                            var key = (primaryId, secondaryId, gesture, kind);
                            if (!shellGrouped.TryGetValue(key, out var shellList))
                            {
                                shellList = [];
                                shellGrouped[key] = shellList;
                            }

                            if (!shellList.Contains(shellType))
                            {
                                shellList.Add(shellType);
                            }
                        }
                    }
                }
            }
        }

        foreach (var ((actionA, actionB, gesture, kind), shells) in shellGrouped)
        {
            conflicts.Add(new KeybindingConflict(actionA, actionB, gesture, shells, kind));
        }

        // 3. Layout & terminal-input risk warnings on user Bind overrides
        var warnings = AnalyzeWarnings(overrides);
        return new KeybindingAnalysisResult(conflicts, warnings);
    }

    private static Dictionary<KeyGestureSpec, List<(string ActionId, ResolutionTier Tier)>> CollectBindingsByGesture(
        List<KeybindingOverride> overrides,
        KeybindingContext context)
    {
        var map = new Dictionary<KeyGestureSpec, List<(string ActionId, ResolutionTier Tier)>>();
        foreach (var def in s_catalog)
        {
            var resolved = ResolveEffectiveGesturesInternal(def, overrides, context);
            foreach (var entry in resolved.Entries)
            {
                if (!map.TryGetValue(entry.Gesture, out var list))
                {
                    list = [];
                    map[entry.Gesture] = list;
                }

                if (!list.Any(e => string.Equals(e.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add((def.ActionId, entry.Tier));
                }
            }
        }
        return map;
    }

    private static (string A, string B) OrderPair(string first, string second) =>
        string.Compare(first, second, StringComparison.OrdinalIgnoreCase) <= 0
            ? (first, second)
            : (second, first);

    private static List<KeybindingWarning> AnalyzeWarnings(List<KeybindingOverride> overrides)
    {
        var warnings = new List<KeybindingWarning>();
        var seen = new HashSet<(string ActionId, KeyGestureSpec Gesture, KeybindingWarningKind Kind)>();

        foreach (var ov in overrides)
        {
            if (ov.Behavior != KeybindingBehavior.Bind || ov.Gestures == null) continue;

            foreach (var gesture in ov.Gestures)
            {
                if (IsAltGrRiskGesture(gesture) && seen.Add((ov.ActionId, gesture, KeybindingWarningKind.AltGrCollisionRisk)))
                {
                    warnings.Add(new KeybindingWarning(ov.ActionId, gesture, KeybindingWarningKind.AltGrCollisionRisk));
                }

                if (IsTerminalShadowingGesture(gesture) && seen.Add((ov.ActionId, gesture, KeybindingWarningKind.TerminalInputShadowing)))
                {
                    warnings.Add(new KeybindingWarning(ov.ActionId, gesture, KeybindingWarningKind.TerminalInputShadowing));
                }
            }
        }

        return warnings;
    }

    private static bool IsAltGrRiskGesture(KeyGestureSpec gesture)
    {
        if (!gesture.Ctrl || !gesture.Alt) return false;
        var key = KeyGestureSpec.NormalizeKeyName(gesture.Key);
        if (key.Length == 1 && char.IsLetter(key[0])) return true;
        if (key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1])) return true;
        return key.StartsWith("Oem", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTerminalShadowingGesture(KeyGestureSpec gesture)
    {
        if (!gesture.Ctrl && !gesture.Alt)
        {
            if (!gesture.Shift)
            {
                return true;
            }

            var normalized = KeyGestureSpec.NormalizeKeyName(gesture.Key);
            bool isAllowedShiftTerminalGesture =
                string.Equals(normalized, "Insert", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "PageUp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "PageDown", StringComparison.OrdinalIgnoreCase) ||
                IsFunctionKeyName(normalized);
            if (!isAllowedShiftTerminalGesture)
            {
                return true;
            }
        }

        return IsFunctionKeyName(gesture.Key) && !(gesture.Ctrl && gesture.Shift);
    }

    private static bool IsFunctionKeyName(string? key)
    {
        var normalized = KeyGestureSpec.NormalizeKeyName(key);
        return normalized.Length is >= 2 and <= 3
            && (normalized[0] == 'F' || normalized[0] == 'f')
            && int.TryParse(normalized.AsSpan(1), out int number)
            && number is >= 1 and <= 24;
    }

    private enum ResolutionTier
    {
        BuiltInDefault,
        GlobalOverride,
        ShellOverride
    }

    private readonly record struct ResolvedGestureEntry(
        KeyGestureSpec Gesture,
        ResolutionTier Tier);

    private readonly record struct ResolvedActionGestures(
        List<ResolvedGestureEntry> Entries,
        bool WasPassthroughApplied)
    {
        public IReadOnlyList<KeyGestureSpec> Gestures => Entries.Select(e => e.Gesture).ToList();
    }

    private static ResolvedActionGestures ResolveEffectiveGesturesInternal(
        KeybindingActionDefinition def,
        List<KeybindingOverride> overrides,
        KeybindingContext context)
    {
        var entries = def.DefaultGestures
            .Select(g => new ResolvedGestureEntry(g, ResolutionTier.BuiltInDefault))
            .ToList();
        var passthroughApplied = false;

        if (overrides.Count == 0)
        {
            return new ResolvedActionGestures(entries, passthroughApplied);
        }

        // 1. Apply global overrides first (ShellTypes == null or empty)
        foreach (var ov in overrides)
        {
            if (!string.Equals(ov.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase)) continue;
            if (ov.ShellTypes is { Count: > 0 }) continue;
            if (ov.OnlyWhenAlternateBuffer && !context.IsAlternateBufferActive) continue;

            ApplyOverrideToGestureList(ov, entries, ResolutionTier.GlobalOverride, ref passthroughApplied);
        }

        // 2. Apply shell-type-specific overrides when a matching pane is focused
        if (context.IsPaneFocused && context.ActiveShellType.HasValue)
        {
            var activeShell = context.ActiveShellType.Value;
            foreach (var ov in overrides)
            {
                if (!string.Equals(ov.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase)) continue;
                if (ov.ShellTypes is not { Count: > 0 } || !ov.ShellTypes.Contains(activeShell)) continue;
                if (ov.OnlyWhenAlternateBuffer && !context.IsAlternateBufferActive) continue;

                ApplyOverrideToGestureList(ov, entries, ResolutionTier.ShellOverride, ref passthroughApplied);
            }
        }

        return new ResolvedActionGestures(entries, passthroughApplied);
    }

    private static void ApplyOverrideToGestureList(
        KeybindingOverride ov,
        List<ResolvedGestureEntry> entries,
        ResolutionTier overrideTier,
        ref bool passthroughApplied)
    {
        if (ov.Behavior == KeybindingBehavior.Passthrough)
        {
            passthroughApplied = true;
            if (ov.TargetGesture != null)
            {
                entries.RemoveAll(e => e.Gesture.Equals(ov.TargetGesture));
            }
            else
            {
                entries.Clear();
            }
            return;
        }

        var replacements = ov.Gestures ?? [];
        if (ov.TargetGesture != null)
        {
            entries.RemoveAll(e => e.Gesture.Equals(ov.TargetGesture));
        }
        else
        {
            entries.Clear();
        }

        foreach (var replacement in replacements)
        {
            if (!entries.Any(e => e.Gesture.Equals(replacement)))
            {
                entries.Add(new ResolvedGestureEntry(replacement, overrideTier));
            }
        }
    }

    private static KeyGestureSpec G(string key, bool ctrl = false, bool shift = false, bool alt = false) =>
        new(key, ctrl, shift, alt);

    private static IReadOnlyList<KeybindingActionDefinition> BuildCatalog() =>
    [
        // Tabs
        new(KeybindingActions.TabNew, KeybindingCategory.Tabs, KeybindingScope.Window, [G("T", ctrl: true, shift: true)], "Help_Tab_New"),
        new(KeybindingActions.TabDuplicate, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D", ctrl: true, shift: true)], "Help_Tab_Dup"),
        new(KeybindingActions.TabUndock, KeybindingCategory.Tabs, KeybindingScope.Window, [G("U", ctrl: true, shift: true)], "Menu_Tab_Undock"),
        new(KeybindingActions.TabClosePaneOrTab, KeybindingCategory.Tabs, KeybindingScope.Window, [G("W", ctrl: true, shift: true), G("F4", ctrl: true, shift: true)], "Help_Tab_Close"),
        new(KeybindingActions.TabRename, KeybindingCategory.Tabs, KeybindingScope.Window, [G("F2", ctrl: true, shift: true)], "Menu_Tab_Rename"),
        new(KeybindingActions.TabSwitcherNext, KeybindingCategory.Tabs, KeybindingScope.Window, [G("Tab", ctrl: true)], "Help_Tab_Next_Prev"),
        new(KeybindingActions.TabSwitcherPrev, KeybindingCategory.Tabs, KeybindingScope.Window, [G("Tab", ctrl: true, shift: true)], "Help_Tab_Next_Prev"),
        new(KeybindingActions.TabCycleNext, KeybindingCategory.Tabs, KeybindingScope.Window, [G("PageDown", ctrl: true)], "Help_Tab_Cycle_Direct"),
        new(KeybindingActions.TabCyclePrev, KeybindingCategory.Tabs, KeybindingScope.Window, [G("PageUp", ctrl: true)], "Help_Tab_Cycle_Direct"),
        new(KeybindingActions.TabMoveLeft, KeybindingCategory.Tabs, KeybindingScope.Window, [G("PageUp", ctrl: true, shift: true)], "Help_Tab_Move"),
        new(KeybindingActions.TabMoveRight, KeybindingCategory.Tabs, KeybindingScope.Window, [G("PageDown", ctrl: true, shift: true)], "Help_Tab_Move"),
        new(KeybindingActions.TabSelectIndex1, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D1", ctrl: true), G("NumPad1", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex2, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D2", ctrl: true), G("NumPad2", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex3, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D3", ctrl: true), G("NumPad3", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex4, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D4", ctrl: true), G("NumPad4", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex5, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D5", ctrl: true), G("NumPad5", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex6, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D6", ctrl: true), G("NumPad6", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex7, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D7", ctrl: true), G("NumPad7", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectIndex8, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D8", ctrl: true), G("NumPad8", ctrl: true)], "Help_Tab_Jump"),
        new(KeybindingActions.TabSelectLast, KeybindingCategory.Tabs, KeybindingScope.Window, [G("D9", ctrl: true), G("NumPad9", ctrl: true)], "Help_Tab_Jump"),

        // Panes
        new(KeybindingActions.PaneSplitRight, KeybindingCategory.Panes, KeybindingScope.Window, [G("Right", shift: true, alt: true), G("V", shift: true, alt: true)], "Menu_Pane_SplitRight"),
        new(KeybindingActions.PaneSplitDown, KeybindingCategory.Panes, KeybindingScope.Window, [G("Down", shift: true, alt: true), G("H", shift: true, alt: true)], "Menu_Pane_SplitDown"),
        new(KeybindingActions.PaneToggleZoom, KeybindingCategory.Panes, KeybindingScope.Window, [G("Z", shift: true, alt: true)], "Menu_Pane_ToggleZoom"),
        new(KeybindingActions.PaneFocusNext, KeybindingCategory.Panes, KeybindingScope.Window, [G("F6")], "Help_Pane_Cycle"),
        new(KeybindingActions.PaneFocusPrev, KeybindingCategory.Panes, KeybindingScope.Window, [G("F6", shift: true)], "Help_Pane_Cycle"),
        new(KeybindingActions.PaneNavigateLeft, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Left", alt: true)], "Help_Pane_Navigate"),
        new(KeybindingActions.PaneNavigateRight, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Right", alt: true)], "Help_Pane_Navigate"),
        new(KeybindingActions.PaneNavigateUp, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Up", alt: true)], "Help_Pane_Navigate"),
        new(KeybindingActions.PaneNavigateDown, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Down", alt: true)], "Help_Pane_Navigate"),
        new(KeybindingActions.PaneResizeLeft, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Left", ctrl: true, alt: true)], "Help_Pane_Resize"),
        new(KeybindingActions.PaneResizeRight, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Right", ctrl: true, alt: true)], "Help_Pane_Resize"),
        new(KeybindingActions.PaneResizeUp, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Up", ctrl: true, alt: true)], "Help_Pane_Resize"),
        new(KeybindingActions.PaneResizeDown, KeybindingCategory.Panes, KeybindingScope.Terminal, [G("Down", ctrl: true, alt: true)], "Help_Pane_Resize"),

        // Terminal
        new(KeybindingActions.TerminalSmartCopyOrInterrupt, KeybindingCategory.Terminal, KeybindingScope.Terminal, [G("C", ctrl: true)], "Help_Copy_Paste"),
        new(KeybindingActions.TerminalCopy, KeybindingCategory.Terminal, KeybindingScope.Window, [G("C", ctrl: true, shift: true)], "Help_Copy_Paste"),
        new(KeybindingActions.TerminalPaste, KeybindingCategory.Terminal, KeybindingScope.Terminal, [G("V", ctrl: true), G("V", ctrl: true, shift: true), G("Insert", shift: true)], "Help_Copy_Paste"),
        new(KeybindingActions.TerminalInsertLineFeed, KeybindingCategory.Terminal, KeybindingScope.Terminal, [G("Enter", shift: true), G("Enter", ctrl: true)], "Help_Term_Newline"),
        new(KeybindingActions.TerminalClearBuffer, KeybindingCategory.Terminal, KeybindingScope.Window, [G("K", ctrl: true, shift: true)], "Help_Buffer_Clear"),
        new(KeybindingActions.TerminalSearch, KeybindingCategory.Terminal, KeybindingScope.Window, [G("F", ctrl: true, shift: true)], "Help_Search_Terminal"),
        new(KeybindingActions.TerminalSearchNext, KeybindingCategory.Terminal, KeybindingScope.Window, [G("F3", ctrl: true, shift: true)], "Help_Search_Next"),
        new(KeybindingActions.TerminalPageUp, KeybindingCategory.Terminal, KeybindingScope.Terminal, [G("PageUp"), G("PageUp", shift: true), G("PageUp", alt: true)], "Help_Scroll_Shortcuts"),
        new(KeybindingActions.TerminalPageDown, KeybindingCategory.Terminal, KeybindingScope.Terminal, [G("PageDown"), G("PageDown", shift: true), G("PageDown", alt: true)], "Help_Scroll_Shortcuts"),

        // Drawer
        new(KeybindingActions.DrawerHistoryCmd, KeybindingCategory.Drawer, KeybindingScope.Window, [G("H", ctrl: true, shift: true)], "Help_Hist_Commands"),
        new(KeybindingActions.DrawerHistoryDir, KeybindingCategory.Drawer, KeybindingScope.Window, [G("L", ctrl: true, shift: true)], "Help_Hist_Directories"),
        new(KeybindingActions.DrawerActions, KeybindingCategory.Drawer, KeybindingScope.Window, [G("P", ctrl: true, shift: true)], "Help_Hist_Global"),
        new(KeybindingActions.DrawerPickFile, KeybindingCategory.Drawer, KeybindingScope.Window, [G("O", ctrl: true, shift: true)], "Help_Pick_File"),
        new(KeybindingActions.DrawerPickFolder, KeybindingCategory.Drawer, KeybindingScope.Window, [G("B", ctrl: true, shift: true)], "Help_Pick_Folder"),
        new(KeybindingActions.DrawerOpenExplorer, KeybindingCategory.Drawer, KeybindingScope.Window, [G("E", ctrl: true, shift: true)], "Help_Open_Explorer"),

        // Window
        new(KeybindingActions.WindowHelp, KeybindingCategory.Window, KeybindingScope.Window, [G("F1", ctrl: true, shift: true)], "Help_Nav_F1"),
        new(KeybindingActions.WindowFontIncrease, KeybindingCategory.Window, KeybindingScope.Window, [G("OemPlus", ctrl: true), G("Add", ctrl: true)], "Help_Zoom_Shortcuts"),
        new(KeybindingActions.WindowFontDecrease, KeybindingCategory.Window, KeybindingScope.Window, [G("OemMinus", ctrl: true), G("Subtract", ctrl: true)], "Help_Zoom_Shortcuts"),
        new(KeybindingActions.WindowFontReset, KeybindingCategory.Window, KeybindingScope.Window, [G("D0", ctrl: true), G("NumPad0", ctrl: true)], "Help_Zoom_Shortcuts")
    ];
}
