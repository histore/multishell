using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiShell.Models;
using MultiShell.Services;

namespace MultiShell.ViewModels;

/// <summary>
/// Partial class managing Keybinding Editor UI state, conflict confirmation, persistence, and dynamic shortcut labels.
/// </summary>
public partial class MainViewModel
{
    [ObservableProperty]
    private bool _isKeybindingsModalOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShellTypeScopeSelected))]
    private bool _isGlobalScopeSelected = true;

    public bool IsShellTypeScopeSelected => !IsGlobalScopeSelected;

    [ObservableProperty]
    private bool _isScopePowerShell = true;

    [ObservableProperty]
    private bool _isScopeNuShell;

    [ObservableProperty]
    private bool _isScopeWSL;

    [ObservableProperty]
    private bool _isScopeCMD;

    [ObservableProperty]
    private bool _onlyWhenAlternateBuffer;

    [ObservableProperty]
    private string _keybindingSearchQuery = string.Empty;

    [ObservableProperty]
    private int _selectedKeybindingCategoryIndex;

    [ObservableProperty]
    private bool _showOnlyModifiedKeybindings;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCapturingKeybinding))]
    private string? _capturingActionId;

    public bool IsCapturingKeybinding => !string.IsNullOrEmpty(CapturingActionId);

    [ObservableProperty]
    private bool _hasPendingKeybindingConflict;

    [ObservableProperty]
    private string _pendingConflictMessage = string.Empty;

    [ObservableProperty]
    private bool _hasKeybindingWarningBanner;

    [ObservableProperty]
    private string _keybindingWarningBannerText = string.Empty;

    [ObservableProperty]
    private string _scopeSelectionError = string.Empty;

    public bool HasScopeSelectionError => !string.IsNullOrEmpty(ScopeSelectionError);

    partial void OnScopeSelectionErrorChanged(string value) => OnPropertyChanged(nameof(HasScopeSelectionError));

    private string? _pendingConflictActionId;
    private KeyGestureSpec? _pendingConflictGesture;
    private List<string> _pendingConflictingActionIds = [];
    private List<ShellType>? _pendingConflictScopeShells;
    private bool _pendingConflictAltBuffer;

    public ObservableCollection<KeybindingEditorItemViewModel> FilteredKeybindingActions { get; } = new();

    public IReadOnlyList<string> KeybindingCategoryFilterOptions =>
    [
        _localizationService["Keybindings_Filter_AllCategories"],
        _localizationService["Keybindings_Cat_Tabs"],
        _localizationService["Keybindings_Cat_Panes"],
        _localizationService["Keybindings_Cat_Terminal"],
        _localizationService["Keybindings_Cat_Drawer"],
        _localizationService["Keybindings_Cat_Window"]
    ];

    // Dynamic shortcut strings for Context Menus, SettingsMenuButton, and HelpModalView
    [ObservableProperty] private string _shortcutTabRename = "Ctrl+Shift+F2";
    [ObservableProperty] private string _shortcutTabDuplicate = "Ctrl+Shift+D";
    [ObservableProperty] private string _shortcutOpenInExplorer = "Ctrl+Shift+E";
    [ObservableProperty] private string _shortcutTabUndock = "Ctrl+Shift+U";
    [ObservableProperty] private string _shortcutPaneSplitRight = "Alt+Shift+➔";
    [ObservableProperty] private string _shortcutPaneSplitDown = "Alt+Shift+⬇";
    [ObservableProperty] private string _shortcutPaneToggleZoom = "Alt+Shift+Z";
    [ObservableProperty] private string _shortcutTabClose = "Ctrl+Shift+W";
    [ObservableProperty] private string _shortcutWindowHelp = "Ctrl+Shift+F1";

    [ObservableProperty] private string _helpShortcutTabNew = "Ctrl + Shift + T";
    [ObservableProperty] private string _helpShortcutTabDup = "Ctrl + Shift + D";
    [ObservableProperty] private string _helpShortcutTabSwitcher = "Ctrl + Tab / Shift+Tab";
    [ObservableProperty] private string _helpShortcutTabCycle = "Ctrl + PgUp / PgDn";
    [ObservableProperty] private string _helpShortcutTabJump = "Ctrl + 1..8 / Ctrl+9";
    [ObservableProperty] private string _helpShortcutTabClose = "Ctrl + Shift + W / Ctrl + Shift + F4";
    [ObservableProperty] private string _helpShortcutTabMove = "Ctrl + Shift + PgUp/Dn";
    [ObservableProperty] private string _helpShortcutZoom = "Ctrl + + / - / 0";
    [ObservableProperty] private string _helpShortcutScroll = "PgUp / PgDn / Shift+PgUp/Dn";
    [ObservableProperty] private string _helpShortcutBufferClear = "Ctrl + Shift + K";
    [ObservableProperty] private string _helpShortcutCopyPaste = "Ctrl + (Shift+)C / V / Shift+Ins";
    [ObservableProperty] private string _helpShortcutNewline = "Ctrl+Enter / Shift+Enter";
    [ObservableProperty] private string _helpShortcutHistCmd = "Ctrl + Shift + H";
    [ObservableProperty] private string _helpShortcutHistDir = "Ctrl + Shift + L";
    [ObservableProperty] private string _helpShortcutHistGlobal = "Ctrl + Shift + P";
    [ObservableProperty] private string _helpShortcutSearch = "Ctrl + Shift + F";
    [ObservableProperty] private string _helpShortcutSearchNext = "Ctrl + Shift + F3";
    [ObservableProperty] private string _helpShortcutPickFile = "Ctrl + Shift + O";
    [ObservableProperty] private string _helpShortcutPickFolder = "Ctrl + Shift + B";
    [ObservableProperty] private string _helpShortcutExplorer = "Ctrl + Shift + E";
    [ObservableProperty] private string _helpShortcutHelp = "Ctrl + Shift + F1";
    [ObservableProperty] private string _helpShortcutRename = "Ctrl + Shift + F2";
    [ObservableProperty] private string _helpShortcutUndock = "Ctrl + Shift + U";
    [ObservableProperty] private string _helpShortcutSplitRight = "Alt + Shift + ➔ / V";
    [ObservableProperty] private string _helpShortcutSplitDown = "Alt + Shift + ⬇ / H";
    [ObservableProperty] private string _helpShortcutToggleZoom = "Alt + Shift + Z";
    [ObservableProperty] private string _helpShortcutPaneCycle = "F6 / Shift + F6";
    [ObservableProperty] private string _helpShortcutPaneNav = "Alt + ⬅ / ⬆ / ➔ / ⬇";
    [ObservableProperty] private string _helpShortcutPaneResize = "Ctrl + Alt + ⬅ / ⬆ / ➔ / ⬇";

    partial void OnIsGlobalScopeSelectedChanged(bool value)
    {
        CancelPendingConflict();
        RefreshKeybindingEditorItems();
    }
    partial void OnIsScopePowerShellChanged(bool value)
    {
        CancelPendingConflict();
        RefreshKeybindingEditorItems();
    }
    partial void OnIsScopeNuShellChanged(bool value)
    {
        CancelPendingConflict();
        RefreshKeybindingEditorItems();
    }
    partial void OnIsScopeWSLChanged(bool value)
    {
        CancelPendingConflict();
        RefreshKeybindingEditorItems();
    }
    partial void OnIsScopeCMDChanged(bool value)
    {
        CancelPendingConflict();
        RefreshKeybindingEditorItems();
    }
    partial void OnOnlyWhenAlternateBufferChanged(bool value)
    {
        CancelPendingConflict();
        RefreshKeybindingEditorItems();
    }
    partial void OnKeybindingSearchQueryChanged(string value) => RefreshKeybindingEditorItems();
    partial void OnSelectedKeybindingCategoryIndexChanged(int value) => RefreshKeybindingEditorItems();
    partial void OnShowOnlyModifiedKeybindingsChanged(bool value) => RefreshKeybindingEditorItems();

    private KeybindingContext GetActiveShortcutDisplayContext()
    {
        var activePane = SelectedTab?.ActivePane;
        return new KeybindingContext(
            activePane?.ShellType ?? SelectedTab?.ShellType,
            IsPaneFocused: true,
            IsAlternateBufferActive: activePane?.TerminalModel.IsAlternateBufferActive ?? false);
    }

    internal void RefreshDynamicShortcutLabels()
    {
        var ctx = GetActiveShortcutDisplayContext();
        var passthrough = _localizationService["Keybindings_Passthrough_Badge"];

        ShortcutTabRename = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.TabRename, ctx, passthrough);
        ShortcutTabDuplicate = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.TabDuplicate, ctx, passthrough);
        ShortcutOpenInExplorer = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.DrawerOpenExplorer, ctx, passthrough);
        ShortcutTabUndock = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.TabUndock, ctx, passthrough);
        ShortcutPaneSplitRight = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.PaneSplitRight, ctx, passthrough);
        ShortcutPaneSplitDown = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.PaneSplitDown, ctx, passthrough);
        ShortcutPaneToggleZoom = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.PaneToggleZoom, ctx, passthrough);
        ShortcutTabClose = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.TabClosePaneOrTab, ctx, passthrough);
        ShortcutWindowHelp = KeyGestureFormatter.FormatCompact(_keybindingService, KeybindingActions.WindowHelp, ctx, passthrough);

        HelpShortcutTabNew = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TabNew, ctx, passthrough);
        HelpShortcutTabDup = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TabDuplicate, ctx, passthrough);
        HelpShortcutTabSwitcher = FormatCombinedActions(ctx, passthrough, KeybindingActions.TabSwitcherNext, KeybindingActions.TabSwitcherPrev);
        HelpShortcutTabCycle = FormatCombinedActions(ctx, passthrough, KeybindingActions.TabCyclePrev, KeybindingActions.TabCycleNext);
        HelpShortcutTabJump = FormatTabJumpSummary(ctx, passthrough);
        HelpShortcutTabClose = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TabClosePaneOrTab, ctx, passthrough);
        HelpShortcutTabMove = FormatCombinedActions(ctx, passthrough, KeybindingActions.TabMoveLeft, KeybindingActions.TabMoveRight);
        HelpShortcutZoom = FormatCombinedActions(ctx, passthrough, KeybindingActions.WindowFontIncrease, KeybindingActions.WindowFontDecrease, KeybindingActions.WindowFontReset);
        HelpShortcutScroll = FormatCombinedActions(ctx, passthrough, KeybindingActions.TerminalPageUp, KeybindingActions.TerminalPageDown);
        HelpShortcutBufferClear = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TerminalClearBuffer, ctx, passthrough);
        HelpShortcutCopyPaste = FormatCombinedActions(ctx, passthrough, KeybindingActions.TerminalSmartCopyOrInterrupt, KeybindingActions.TerminalCopy, KeybindingActions.TerminalPaste);
        HelpShortcutNewline = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TerminalInsertLineFeed, ctx, passthrough);
        HelpShortcutHistCmd = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.DrawerHistoryCmd, ctx, passthrough);
        HelpShortcutHistDir = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.DrawerHistoryDir, ctx, passthrough);
        HelpShortcutHistGlobal = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.DrawerActions, ctx, passthrough);
        HelpShortcutSearch = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TerminalSearch, ctx, passthrough);
        HelpShortcutSearchNext = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TerminalSearchNext, ctx, passthrough);
        HelpShortcutPickFile = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.DrawerPickFile, ctx, passthrough);
        HelpShortcutPickFolder = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.DrawerPickFolder, ctx, passthrough);
        HelpShortcutExplorer = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.DrawerOpenExplorer, ctx, passthrough);
        HelpShortcutHelp = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.WindowHelp, ctx, passthrough);
        HelpShortcutRename = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TabRename, ctx, passthrough);
        HelpShortcutUndock = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.TabUndock, ctx, passthrough);
        HelpShortcutSplitRight = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.PaneSplitRight, ctx, passthrough);
        HelpShortcutSplitDown = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.PaneSplitDown, ctx, passthrough);
        HelpShortcutToggleZoom = KeyGestureFormatter.FormatActionGestures(_keybindingService, KeybindingActions.PaneToggleZoom, ctx, passthrough);
        HelpShortcutPaneCycle = FormatCombinedActions(ctx, passthrough, KeybindingActions.PaneFocusNext, KeybindingActions.PaneFocusPrev);
        HelpShortcutPaneNav = FormatCombinedActions(ctx, passthrough, KeybindingActions.PaneNavigateLeft, KeybindingActions.PaneNavigateUp, KeybindingActions.PaneNavigateRight, KeybindingActions.PaneNavigateDown);
        HelpShortcutPaneResize = FormatCombinedActions(ctx, passthrough, KeybindingActions.PaneResizeLeft, KeybindingActions.PaneResizeUp, KeybindingActions.PaneResizeRight, KeybindingActions.PaneResizeDown);

        OnPropertyChanged(nameof(KeybindingCategoryFilterOptions));
        if (IsKeybindingsModalOpen)
        {
            RefreshKeybindingEditorItems();
        }
    }

    private string FormatCombinedActions(KeybindingContext ctx, string passthroughLabel, params string[] actionIds)
    {
        var parts = new List<string>();
        bool allPassthrough = true;
        foreach (var id in actionIds)
        {
            if (!_keybindingService.IsPassthrough(id, ctx))
            {
                allPassthrough = false;
                var gestures = _keybindingService.GetEffectiveGestures(id, ctx);
                foreach (var g in gestures)
                {
                    var formatted = KeyGestureFormatter.FormatGesture(g);
                    if (!parts.Contains(formatted))
                    {
                        parts.Add(formatted);
                    }
                }
            }
        }

        if (allPassthrough || parts.Count == 0)
        {
            return passthroughLabel;
        }

        return parts.Count <= 6
            ? string.Join(" / ", parts)
            : $"{parts[0]} … {parts[^1]}";
    }

    private string FormatTabJumpSummary(KeybindingContext ctx, string passthroughLabel)
    {
        if (_keybindingService.IsPassthrough(KeybindingActions.TabSelectIndex1, ctx) &&
            _keybindingService.IsPassthrough(KeybindingActions.TabSelectLast, ctx))
        {
            return passthroughLabel;
        }

        var first = _keybindingService.GetEffectiveGestures(KeybindingActions.TabSelectIndex1, ctx).FirstOrDefault();
        var last = _keybindingService.GetEffectiveGestures(KeybindingActions.TabSelectLast, ctx).FirstOrDefault();
        if (first != null && last != null &&
            first.Equals(new KeyGestureSpec("D1", Ctrl: true)) &&
            last.Equals(new KeyGestureSpec("D9", Ctrl: true)))
        {
            return "Ctrl + 1..8 / Ctrl + 9";
        }

        return FormatCombinedActions(ctx, passthroughLabel, KeybindingActions.TabSelectIndex1, KeybindingActions.TabSelectLast);
    }

    [RelayCommand]
    public void OpenKeybindingsModal()
    {
        CancelCaptureKeybinding();
        CancelPendingConflict();
        ScopeSelectionError = string.Empty;
        IsKeybindingsModalOpen = true;
        RefreshKeybindingEditorItems();
    }

    [RelayCommand]
    public void CloseKeybindingsModal()
    {
        CancelCaptureKeybinding();
        CancelPendingConflict();
        IsKeybindingsModalOpen = false;
    }

    [RelayCommand]
    public void SelectGlobalScope()
    {
        CancelPendingConflict();
        IsGlobalScopeSelected = true;
        ScopeSelectionError = string.Empty;
    }

    [RelayCommand]
    public void SelectShellTypesScope()
    {
        CancelPendingConflict();
        IsGlobalScopeSelected = false;
        if (GetSelectedTargetShellTypes() is not { Count: > 0 })
        {
            IsScopeWSL = true;
        }
    }

    [RelayCommand]
    public void StartCaptureKeybinding(KeybindingEditorItemViewModel? item)
    {
        if (item == null) return;
        CancelPendingConflict();
        CapturingActionId = item.ActionId;
        UpdateCapturingFlags();
    }

    public void CancelCaptureKeybinding()
    {
        CapturingActionId = null;
        UpdateCapturingFlags();
    }

    private void UpdateCapturingFlags()
    {
        foreach (var row in FilteredKeybindingActions)
        {
            row.IsCapturingKey = string.Equals(row.ActionId, CapturingActionId, StringComparison.OrdinalIgnoreCase);
        }
    }

    public async Task HandleCapturedKeyGestureAsync(KeyGestureSpec gesture, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(CapturingActionId) || gesture == null || string.IsNullOrWhiteSpace(gesture.Key))
        {
            CancelCaptureKeybinding();
            return;
        }

        var actionId = CapturingActionId;
        CancelCaptureKeybinding();

        if (!TryGetTargetShellTypes(out var targetShells))
        {
            return;
        }

        var normalizedGesture = gesture.Normalize();
        var candidateOverrides = BuildUpdatedOverrideList(
            actionId,
            KeybindingBehavior.Bind,
            [normalizedGesture],
            targetShells,
            OnlyWhenAlternateBuffer);

        var analysis = _keybindingService.AnalyzeConflicts(new KeybindingsConfig(1, candidateOverrides));
        var scopeCollisions = analysis.Conflicts
            .Where(c => c.Kind == KeybindingConflictKind.ScopeCollision &&
                        c.Gesture.Equals(normalizedGesture) &&
                        (string.Equals(c.ActionId, actionId, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(c.ConflictingActionId, actionId, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (scopeCollisions.Count > 0)
        {
            var conflictingIds = scopeCollisions
                .Select(c => string.Equals(c.ActionId, actionId, StringComparison.OrdinalIgnoreCase) ? c.ConflictingActionId : c.ActionId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var firstConflictingDef = _keybindingService.GetActionDefinition(conflictingIds[0]);
            var conflictingName = firstConflictingDef != null ? _localizationService[firstConflictingDef.LocalizationKey] : conflictingIds[0];
            var scopeDisplay = FormatScopeLabel(targetShells);

            _pendingConflictActionId = actionId;
            _pendingConflictGesture = normalizedGesture;
            _pendingConflictingActionIds = conflictingIds;
            _pendingConflictScopeShells = targetShells;
            _pendingConflictAltBuffer = OnlyWhenAlternateBuffer;
            PendingConflictMessage = string.Format(_localizationService["Keybindings_Conflict_Format"], conflictingName, scopeDisplay);
            HasPendingKeybindingConflict = true;
            return;
        }

        await CommitOverridesAsync(candidateOverrides, cancellationToken);
    }

    [RelayCommand]
    public async Task ConfirmOverwriteConflictAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(_pendingConflictActionId) || _pendingConflictGesture == null)
        {
            CancelPendingConflict();
            return;
        }

        var list = BuildUpdatedOverrideList(
            _pendingConflictActionId,
            KeybindingBehavior.Bind,
            [_pendingConflictGesture],
            _pendingConflictScopeShells,
            _pendingConflictAltBuffer);

        // Unbind/passthrough the conflicting gesture from the displaced actions in the same scope
        foreach (var displacedId in _pendingConflictingActionIds)
        {
            list = DisplaceGestureFromActionInScope(
                list,
                displacedId,
                _pendingConflictGesture,
                _pendingConflictScopeShells,
                _pendingConflictAltBuffer);
        }

        CancelPendingConflict();
        await CommitOverridesAsync(list, cancellationToken);
    }

    [RelayCommand]
    public void CancelPendingConflict()
    {
        HasPendingKeybindingConflict = false;
        PendingConflictMessage = string.Empty;
        _pendingConflictActionId = null;
        _pendingConflictGesture = null;
        _pendingConflictingActionIds = [];
        _pendingConflictScopeShells = null;
    }

    [RelayCommand]
    public async Task SetActionPassthroughAsync(KeybindingEditorItemViewModel? item, CancellationToken cancellationToken = default)
    {
        if (item == null) return;
        CancelCaptureKeybinding();
        CancelPendingConflict();

        if (!TryGetTargetShellTypes(out var targetShells))
        {
            return;
        }

        var updated = BuildUpdatedOverrideList(
            item.ActionId,
            KeybindingBehavior.Passthrough,
            gestures: null,
            targetShells,
            OnlyWhenAlternateBuffer);

        await CommitOverridesAsync(updated, cancellationToken);
    }

    [RelayCommand]
    public async Task ResetActionOverrideAsync(KeybindingEditorItemViewModel? item, CancellationToken cancellationToken = default)
    {
        if (item == null) return;
        CancelCaptureKeybinding();
        CancelPendingConflict();

        if (!TryGetTargetShellTypes(out var targetShells))
        {
            return;
        }

        var current = _keybindingService.GetOverrides();
        var updated = new List<KeybindingOverride>(current.Count);

        foreach (var ov in current)
        {
            if (!string.Equals(ov.ActionId, item.ActionId, StringComparison.OrdinalIgnoreCase) ||
                ov.OnlyWhenAlternateBuffer != OnlyWhenAlternateBuffer)
            {
                updated.Add(ov);
                continue;
            }

            if (targetShells == null)
            {
                if (ov.ShellTypes is { Count: > 0 })
                {
                    updated.Add(ov);
                }
                continue;
            }

            if (ov.ShellTypes is not { Count: > 0 })
            {
                updated.Add(ov);
                continue;
            }

            var remainingShells = ov.ShellTypes.Where(s => !targetShells.Contains(s)).ToList();
            if (remainingShells.Count > 0)
            {
                updated.Add(ov with { ShellTypes = remainingShells });
            }
        }

        await CommitOverridesAsync(updated, cancellationToken);
    }

    [RelayCommand]
    public async Task ResetAllKeybindingsAsync(CancellationToken cancellationToken = default)
    {
        CancelCaptureKeybinding();
        CancelPendingConflict();
        await CommitOverridesAsync([], cancellationToken);
    }

    private bool TryGetTargetShellTypes(out List<ShellType>? targetShells)
    {
        if (IsGlobalScopeSelected)
        {
            ScopeSelectionError = string.Empty;
            targetShells = null;
            return true;
        }

        targetShells = GetSelectedTargetShellTypes();
        if (targetShells.Count == 0)
        {
            ScopeSelectionError = _localizationService["Keybindings_NoShellSelected_Error"];
            return false;
        }

        ScopeSelectionError = string.Empty;
        return true;
    }

    private List<ShellType> GetSelectedTargetShellTypes()
    {
        var list = new List<ShellType>();
        if (IsScopePowerShell) list.Add(ShellType.PowerShell);
        if (IsScopeNuShell) list.Add(ShellType.NuShell);
        if (IsScopeWSL) list.Add(ShellType.WSL);
        if (IsScopeCMD) list.Add(ShellType.CMD);
        return list;
    }

    private List<KeybindingOverride> BuildUpdatedOverrideList(
        string actionId,
        KeybindingBehavior behavior,
        List<KeyGestureSpec>? gestures,
        List<ShellType>? targetShells,
        bool onlyWhenAltBuffer)
    {
        var list = _keybindingService.GetOverrides().ToList();
        return UpsertOverrideInList(
            list,
            new KeybindingOverride(
                actionId,
                behavior,
                Gestures: gestures,
                TargetGesture: null,
                ShellTypes: targetShells,
                OnlyWhenAlternateBuffer: onlyWhenAltBuffer));
    }

    private static List<KeybindingOverride> DisplaceGestureFromActionInScope(
        List<KeybindingOverride> list,
        string displacedActionId,
        KeyGestureSpec gesture,
        List<ShellType>? scopeShells,
        bool altBufferOnly)
    {
        var result = new List<KeybindingOverride>(list.Count + 1);
        bool updatedExistingBind = false;

        foreach (var ov in list)
        {
            if (string.Equals(ov.ActionId, displacedActionId, StringComparison.OrdinalIgnoreCase) &&
                ScopesEqual(ov.ShellTypes, scopeShells) &&
                ov.OnlyWhenAlternateBuffer == altBufferOnly &&
                ov.Behavior == KeybindingBehavior.Bind &&
                ov.Gestures != null)
            {
                var remaining = ov.Gestures.Where(g => !g.Equals(gesture)).ToList();
                updatedExistingBind = true;
                if (remaining.Count > 0)
                {
                    result.Add(ov with { Gestures = remaining });
                }
                else
                {
                    result.Add(new KeybindingOverride(
                        displacedActionId,
                        KeybindingBehavior.Passthrough,
                        TargetGesture: null,
                        ShellTypes: scopeShells,
                        OnlyWhenAlternateBuffer: altBufferOnly));
                }
                continue;
            }

            result.Add(ov);
        }

        if (!updatedExistingBind)
        {
            result = UpsertOverrideInList(
                result,
                new KeybindingOverride(
                    displacedActionId,
                    KeybindingBehavior.Passthrough,
                    TargetGesture: gesture,
                    ShellTypes: scopeShells,
                    OnlyWhenAlternateBuffer: altBufferOnly));
        }

        return result;
    }

    private static List<KeybindingOverride> UpsertOverrideInList(List<KeybindingOverride> list, KeybindingOverride newOverride)
    {
        var result = new List<KeybindingOverride>(list.Count + 1);
        bool isFullShellScopeUpdate = newOverride.TargetGesture == null && newOverride.ShellTypes is { Count: > 0 };

        foreach (var ov in list)
        {
            if (!string.Equals(ov.ActionId, newOverride.ActionId, StringComparison.OrdinalIgnoreCase) ||
                ov.OnlyWhenAlternateBuffer != newOverride.OnlyWhenAlternateBuffer)
            {
                result.Add(ov);
                continue;
            }

            if (isFullShellScopeUpdate && ov.ShellTypes is { Count: > 0 })
            {
                var remainingShells = ov.ShellTypes.Where(s => !newOverride.ShellTypes!.Contains(s)).ToList();
                if (remainingShells.Count > 0)
                {
                    result.Add(ov with { ShellTypes = remainingShells });
                }
                continue;
            }

            if (ScopesEqual(ov.ShellTypes, newOverride.ShellTypes) &&
                (newOverride.TargetGesture == null || Equals(ov.TargetGesture, newOverride.TargetGesture)))
            {
                continue;
            }

            result.Add(ov);
        }

        result.Add(newOverride);
        return result;
    }

    private static bool ScopesEqual(List<ShellType>? left, List<ShellType>? right)
    {
        bool leftEmpty = left == null || left.Count == 0;
        bool rightEmpty = right == null || right.Count == 0;
        if (leftEmpty && rightEmpty) return true;
        if (leftEmpty || rightEmpty) return false;
        return left!.Count == right!.Count && !left.Except(right).Any();
    }

    private async Task CommitOverridesAsync(List<KeybindingOverride> overrides, CancellationToken cancellationToken)
    {
        var previousConfig = new KeybindingsConfig(1, _keybindingService.GetOverrides().ToList());
        var config = new KeybindingsConfig(1, overrides);
        bool wasModalOpen = IsKeybindingsModalOpen;
        _keybindingService.ApplyConfig(config);
        if (!wasModalOpen)
        {
            RefreshKeybindingEditorItems();
        }

        try
        {
            bool saved = await _keybindingPersistenceService.TrySaveConfigAsync(config, cancellationToken);
            if (!saved)
            {
                throw new System.IO.IOException("Failed to persist keybindings configuration.");
            }

            UpdatePersistenceErrorState(hasError: false);
            _dispatcherService.RunOnUi(() =>
            {
                if (!_isDisposed && string.Equals(KeybindingWarningBannerText, _localizationService["Keybindings_SaveFailed_Error"], StringComparison.Ordinal))
                {
                    HasKeybindingWarningBanner = false;
                    KeybindingWarningBannerText = string.Empty;
                }
            });
        }
        catch
        {
            RollbackOverrides(previousConfig);
            UpdatePersistenceErrorState(hasError: true);
            _dispatcherService.RunOnUi(() =>
            {
                if (!_isDisposed)
                {
                    HasKeybindingWarningBanner = true;
                    KeybindingWarningBannerText = _localizationService["Keybindings_SaveFailed_Error"];
                }
            });
            throw;
        }
    }

    private void RollbackOverrides(KeybindingsConfig previousConfig)
    {
        _keybindingService.ApplyConfig(previousConfig);
        if (!IsKeybindingsModalOpen)
        {
            RefreshKeybindingEditorItems();
        }
    }

    public void RefreshKeybindingEditorItems()
    {
        var targetShells = IsGlobalScopeSelected ? null : GetSelectedTargetShellTypes();
        if (!IsGlobalScopeSelected && targetShells!.Count == 0)
        {
            ScopeSelectionError = _localizationService["Keybindings_NoShellSelected_Error"];
        }
        else
        {
            ScopeSelectionError = string.Empty;
        }

        var previewContexts = targetShells is { Count: > 0 }
            ? targetShells.Select(s => (Shell: (ShellType?)s, Context: new KeybindingContext(s, IsPaneFocused: true, IsAlternateBufferActive: OnlyWhenAlternateBuffer))).ToList()
            : [(Shell: (ShellType?)null, Context: new KeybindingContext(null, IsPaneFocused: true, IsAlternateBufferActive: OnlyWhenAlternateBuffer))];
        var overrides = _keybindingService.GetOverrides();
        var analysis = _keybindingService.AnalyzeConflicts();
        var passthroughLabel = _localizationService["Keybindings_Passthrough_Badge"];
        var defaultBadge = _localizationService["Keybindings_Scope_DefaultBadge"];

        var query = KeybindingSearchQuery?.Trim() ?? string.Empty;
        var filterCategory = SelectedKeybindingCategoryIndex switch
        {
            1 => (KeybindingCategory?)KeybindingCategory.Tabs,
            2 => KeybindingCategory.Panes,
            3 => KeybindingCategory.Terminal,
            4 => KeybindingCategory.Drawer,
            5 => KeybindingCategory.Window,
            _ => null
        };

        var relevantShadows = analysis.Conflicts
            .Where(c => c.Kind == KeybindingConflictKind.GlobalShadowedByShellOverride &&
                        (targetShells == null || (c.OverlappingShellTypes != null && c.OverlappingShellTypes.Any(s => targetShells.Contains(s)))))
            .ToList();

        FilteredKeybindingActions.Clear();
        foreach (var def in _keybindingService.GetActionCatalog())
        {
            if (filterCategory.HasValue && def.Category != filterCategory.Value)
            {
                continue;
            }

            var resolvedPreviews = previewContexts
                .Select(p => (
                    p.Shell,
                    IsPassthrough: _keybindingService.IsPassthrough(def.ActionId, p.Context),
                    Text: KeyGestureFormatter.FormatActionGestures(_keybindingService, def.ActionId, p.Context, passthroughLabel)))
                .ToList();

            bool isPassthrough = resolvedPreviews.All(p => p.IsPassthrough);
            var distinctTexts = resolvedPreviews.Select(p => p.Text).Distinct(StringComparer.Ordinal).ToList();
            var effectiveText = distinctTexts.Count == 1
                ? distinctTexts[0]
                : string.Join(" | ", resolvedPreviews.Select(p => $"{p.Shell}: {p.Text}"));

            var matchingOverrides = overrides
                .Where(ov => string.Equals(ov.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase) &&
                             ov.OnlyWhenAlternateBuffer == OnlyWhenAlternateBuffer &&
                             (targetShells == null
                                 ? (ov.ShellTypes == null || ov.ShellTypes.Count == 0)
                                 : (ov.ShellTypes != null && targetShells.Any(s => ov.ShellTypes.Contains(s)))))
                .ToList();

            var inheritedGlobalOverrides = targetShells != null
                ? overrides
                    .Where(ov => string.Equals(ov.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase) &&
                                 (ov.ShellTypes == null || ov.ShellTypes.Count == 0) &&
                                 (!ov.OnlyWhenAlternateBuffer || OnlyWhenAlternateBuffer))
                    .ToList()
                : [];

            bool isCustomized = matchingOverrides.Count > 0;
            if (ShowOnlyModifiedKeybindings && !isCustomized && !isPassthrough && inheritedGlobalOverrides.Count == 0)
            {
                continue;
            }

            var catLabel = GetLocalizedCategoryName(def.Category);
            var actionLabel = _localizationService[def.LocalizationKey];

            if (!string.IsNullOrEmpty(query) &&
                !actionLabel.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !def.ActionId.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !effectiveText.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                !catLabel.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rowWarnings = analysis.Warnings
                .Where(w => string.Equals(w.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var rowShadows = relevantShadows
                .Where(c => string.Equals(c.ActionId, def.ActionId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            string scopeBadge = ResolveRowScopeBadge(matchingOverrides, inheritedGlobalOverrides, targetShells, isPassthrough, defaultBadge);

            string rowWarningText = string.Empty;
            if (rowWarnings.Count > 0)
            {
                rowWarningText = FormatWarningMessage(rowWarnings[0].Kind);
            }
            else if (rowShadows.Count > 0)
            {
                rowWarningText = FormatShadowInfoMessage(rowShadows[0]);
            }

            var row = new KeybindingEditorItemViewModel(def.ActionId, def.Category)
            {
                CategoryLabel = catLabel,
                ActionLabel = actionLabel,
                EffectiveGestureText = effectiveText,
                ScopeBadgeText = scopeBadge,
                IsCustomized = isCustomized,
                IsPassthrough = isPassthrough,
                IsCapturingKey = string.Equals(def.ActionId, CapturingActionId, StringComparison.OrdinalIgnoreCase),
                HasWarning = !string.IsNullOrEmpty(rowWarningText),
                WarningText = rowWarningText
            };

            FilteredKeybindingActions.Add(row);
        }

        if (analysis.HasWarnings)
        {
            HasKeybindingWarningBanner = true;
            KeybindingWarningBannerText = FormatWarningMessage(analysis.Warnings[0].Kind);
        }
        else if (relevantShadows.Count > 0)
        {
            HasKeybindingWarningBanner = true;
            KeybindingWarningBannerText = FormatShadowInfoMessage(relevantShadows[0]);
        }
        else
        {
            HasKeybindingWarningBanner = false;
            KeybindingWarningBannerText = string.Empty;
        }
    }

    private string ResolveRowScopeBadge(
        List<KeybindingOverride> matchingOverrides,
        List<KeybindingOverride> inheritedGlobalOverrides,
        List<ShellType>? targetShells,
        bool isPassthrough,
        string defaultBadge)
    {
        if (matchingOverrides.Count > 0)
        {
            if (targetShells != null)
            {
                var combinedShells = matchingOverrides
                    .Where(ov => ov.ShellTypes != null)
                    .SelectMany(ov => ov.ShellTypes!)
                    .Where(s => targetShells.Contains(s))
                    .Distinct()
                    .ToList();
                return FormatScopeLabel(combinedShells.Count > 0 ? combinedShells : matchingOverrides[^1].ShellTypes, OnlyWhenAlternateBuffer);
            }

            return FormatScopeLabel(null, OnlyWhenAlternateBuffer);
        }

        if (targetShells != null && (inheritedGlobalOverrides.Count > 0 || isPassthrough))
        {
            bool inheritedAltBuffer = inheritedGlobalOverrides.Count > 0 && inheritedGlobalOverrides[^1].OnlyWhenAlternateBuffer;
            return FormatScopeLabel(null, inheritedAltBuffer);
        }

        return defaultBadge;
    }

    private string FormatShadowInfoMessage(KeybindingConflict shadow)
    {
        var shadowedDef = _keybindingService.GetActionDefinition(shadow.ConflictingActionId);
        var shadowedName = shadowedDef != null ? _localizationService[shadowedDef.LocalizationKey] : shadow.ConflictingActionId;
        var scopeDisplay = FormatScopeLabel(shadow.OverlappingShellTypes?.ToList());
        return string.Format(_localizationService["Keybindings_Info_GlobalShadowedByShell_Format"], shadowedName, scopeDisplay);
    }

    private string GetLocalizedCategoryName(KeybindingCategory category) => category switch
    {
        KeybindingCategory.Tabs => _localizationService["Keybindings_Cat_Tabs"],
        KeybindingCategory.Panes => _localizationService["Keybindings_Cat_Panes"],
        KeybindingCategory.Terminal => _localizationService["Keybindings_Cat_Terminal"],
        KeybindingCategory.Drawer => _localizationService["Keybindings_Cat_Drawer"],
        KeybindingCategory.Window => _localizationService["Keybindings_Cat_Window"],
        _ => category.ToString()
    };

    private string FormatScopeLabel(List<ShellType>? shells, bool altBufferOnly = false)
    {
        var baseScope = shells is { Count: > 0 }
            ? string.Join(", ", shells)
            : _localizationService["Keybindings_Scope_GlobalBadge"];
        return altBufferOnly
            ? $"{baseScope} ({_localizationService["Keybindings_Scope_AltBufferBadge"]})"
            : baseScope;
    }

    private string FormatWarningMessage(KeybindingWarningKind kind) => kind switch
    {
        KeybindingWarningKind.AltGrCollisionRisk => _localizationService["Keybindings_Warning_AltGr"],
        KeybindingWarningKind.TerminalInputShadowing => _localizationService["Keybindings_Warning_TerminalShadowing"],
        _ => string.Empty
    };
}
