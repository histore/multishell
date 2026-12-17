using CommunityToolkit.Mvvm.ComponentModel;
using MultiShell.Models;

namespace MultiShell.ViewModels;

/// <summary>
/// Presentation row model for a single bindable action inside the Keybinding Editor modal.
/// </summary>
public partial class KeybindingEditorItemViewModel : ObservableObject
{
    public string ActionId { get; }
    public KeybindingCategory Category { get; }

    [ObservableProperty]
    private string _categoryLabel = string.Empty;

    [ObservableProperty]
    private string _actionLabel = string.Empty;

    [ObservableProperty]
    private string _effectiveGestureText = string.Empty;

    [ObservableProperty]
    private string _scopeBadgeText = string.Empty;

    [ObservableProperty]
    private bool _isCustomized;

    [ObservableProperty]
    private bool _isPassthrough;

    [ObservableProperty]
    private bool _isCapturingKey;

    [ObservableProperty]
    private bool _hasWarning;

    [ObservableProperty]
    private string _warningText = string.Empty;

    public KeybindingEditorItemViewModel(string actionId, KeybindingCategory category)
    {
        ActionId = actionId;
        Category = category;
    }
}
