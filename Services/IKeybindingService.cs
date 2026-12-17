using System;
using System.Collections.Generic;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Resolves effective keybindings and collision-bypass (passthrough) rules across global and shell-type scopes.
/// </summary>
public interface IKeybindingService
{
    /// <summary>
    /// Raised whenever active keybinding overrides change.
    /// </summary>
    event Action? KeybindingsChanged;

    /// <summary>
    /// Returns the complete built-in action catalog.
    /// </summary>
    IReadOnlyList<KeybindingActionDefinition> GetActionCatalog();

    /// <summary>
    /// Looks up a single action definition by <paramref name="actionId"/>.
    /// </summary>
    KeybindingActionDefinition? GetActionDefinition(string actionId);

    /// <summary>
    /// Returns a snapshot of currently active user overrides.
    /// </summary>
    IReadOnlyList<KeybindingOverride> GetOverrides();

    /// <summary>
    /// Replaces active overrides from the supplied configuration, ignoring unknown action IDs or invalid entries.
    /// </summary>
    void ApplyConfig(KeybindingsConfig config);

    /// <summary>
    /// Resolves the action ID bound to <paramref name="gesture"/> in the given <paramref name="context"/>,
    /// or returns <c>null</c> when unbound or bypassed via <see cref="KeybindingBehavior.Passthrough"/>.
    /// </summary>
    string? ResolveAction(KeyGestureSpec gesture, KeybindingContext context);

    /// <summary>
    /// Returns the currently active gestures for <paramref name="actionId"/> in the given <paramref name="context"/>.
    /// </summary>
    IReadOnlyList<KeyGestureSpec> GetEffectiveGestures(string actionId, KeybindingContext context);

    /// <summary>
    /// Returns true if <paramref name="actionId"/> has no active gestures in <paramref name="context"/>
    /// due to a matching <see cref="KeybindingBehavior.Passthrough"/> rule.
    /// </summary>
    bool IsPassthrough(string actionId, KeybindingContext context);

    /// <summary>
    /// Analyzes the supplied configuration (or active overrides when null) for same-scope collisions,
    /// global-vs-shell-type shadowing, and keyboard-layout or terminal-input risks.
    /// </summary>
    KeybindingAnalysisResult AnalyzeConflicts(KeybindingsConfig? config = null);
}
