using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiShell.Models;
using MultiShell.Services;

namespace MultiShell.ViewModels;

public partial class TerminalTabViewModel
{
    private readonly ObservableCollection<TerminalPaneViewModel> _panes = new();
    private TerminalPaneViewModel? _initialPane;

    /// <summary>
    /// Gets the collection of all terminal panes currently open in this tab.
    /// </summary>
    public ReadOnlyObservableCollection<TerminalPaneViewModel> Panes { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayRootNode))]
    private IPaneNodeViewModel _rootPaneNode = null!;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayRootNode))]
    private TerminalPaneViewModel _activePane = null!;

    private LeafPaneNodeViewModel? _zoomedPaneNode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayRootNode))]
    [NotifyPropertyChangedFor(nameof(DisplayTitle))]
    private bool _isZoomed;

    partial void OnActivePaneChanged(TerminalPaneViewModel value) => RefreshZoomedPaneNode();

    partial void OnIsZoomedChanged(bool value) => RefreshZoomedPaneNode();

    private void RefreshZoomedPaneNode()
    {
        if (IsZoomed && ActivePane != null)
        {
            if (_zoomedPaneNode == null || !ReferenceEquals(_zoomedPaneNode.Pane, ActivePane))
            {
                _zoomedPaneNode = new LeafPaneNodeViewModel(ActivePane);
            }
        }
        else
        {
            _zoomedPaneNode = null;
        }
    }

    /// <summary>
    /// Raised whenever the split pane tree structure, count, or zoom state changes (REQ-UI-006).
    /// </summary>
    public event Action? LayoutChanged;

    /// <summary>
    /// Gets whether this tab currently contains more than one pane (REQ-UI-006).
    /// </summary>
    public bool HasMultiplePanes => _panes.Count > 1;

    /// <summary>
    /// Gets the total number of panes in this tab.
    /// </summary>
    public int PaneCount => _panes.Count;

    /// <summary>
    /// Gets the node tree to be rendered by the UI: either the single zoomed pane or the complete split tree.
    /// </summary>
    public IPaneNodeViewModel DisplayRootNode =>
        IsZoomed && _zoomedPaneNode != null
            ? _zoomedPaneNode
            : RootPaneNode;

    /// <summary>
    /// Optional factory delegate used to instantiate new ConPTY sessions when splitting panes.
    /// If null, a session using the same shell type and working directory will be requested from the UI/service coordinator.
    /// </summary>
    public Func<string?, ShellType, IShellSession>? SessionFactory { get; set; }

    /// <summary>
    /// Optional profile-aware factory delegate used when splitting panes so custom executable and arguments are preserved.
    /// </summary>
    public Func<string?, ShellType, string?, string?, IShellSession>? ProfileSessionFactory { get; set; }

    /// <summary>
    /// Initializes split pane tree tracking for the initial primary pane.
    /// </summary>
    private void InitializeSplitPanes(TerminalPaneViewModel initialPane)
    {
        _panes.Add(initialPane);
        ActivePane = initialPane;
        ActivePane.IsActive = true;
        RootPaneNode = new LeafPaneNodeViewModel(initialPane);
    }

    /// <summary>
    /// Sets the focused active pane within this tab and updates visual border highlights (REQ-UI-006).
    /// </summary>
    public void SetActivePane(TerminalPaneViewModel pane)
    {
        if (pane == null || ActivePane == pane) return;

        foreach (var p in _panes)
        {
            p.IsActive = p == pane;
        }

        ActivePane = pane;
        SyncSearchStateFromPane(pane);
        SyncExecutionAndDraftStateFromPane(pane);

        // Synchronize tab working directory, title, and path-bound command history from newly focused pane
        if (!string.IsNullOrWhiteSpace(pane.WorkingDirectory))
        {
            WorkingDirectory = pane.WorkingDirectory;
            Title = pane.WorkingDirectory;
            SyncCommandHistoryFromPath();
            DirectoryChanged?.Invoke(this, pane.WorkingDirectory);
        }

        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(ShellType));
        OnPropertyChanged(nameof(ShellIconTag));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(TabTooltip));
    }

    /// <summary>
    /// Splits the specified target pane in the given direction (Vertical = right, Horizontal = down) (REQ-UI-006).
    /// Inherits working directory and shell type from the target pane.
    /// </summary>
    public TerminalPaneViewModel SplitPane(
        TerminalPaneViewModel targetPane,
        PaneSplitDirection direction,
        IShellSession? customSession = null)
    {
        if (targetPane == null) throw new ArgumentNullException(nameof(targetPane));

        var leaf = RootPaneNode.FindLeaf(targetPane);
        if (leaf == null) throw new InvalidOperationException("Target pane was not found in layout tree.");

        IShellSession newSession = customSession ?? CreateSessionForSplit(targetPane);
        var newPane = new TerminalPaneViewModel(
            this,
            newSession,
            IsDarkTerminalTheme,
            TerminalFontSize,
            TerminalFontFamily,
            dispatcherService: _dispatcherService,
            terminalModelFactory: _terminalModelFactory);

        _panes.Add(newPane);

        var parent = RootPaneNode.FindParent(leaf);
        var newLeaf = new LeafPaneNodeViewModel(newPane);
        var splitNode = new SplitPaneNodeViewModel(direction, leaf, newLeaf, 0.5);

        if (parent is SplitPaneNodeViewModel splitParent)
        {
            if (splitParent.FirstChild == leaf)
            {
                splitParent.FirstChild = splitNode;
            }
            else
            {
                splitParent.SecondChild = splitNode;
            }
        }
        else
        {
            // leaf was the root node
            RootPaneNode = splitNode;
        }

        SetActivePane(newPane);
        newPane.StartSession();

        OnPropertyChanged(nameof(HasMultiplePanes));
        OnPropertyChanged(nameof(PaneCount));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DisplayRootNode));
        LayoutChanged?.Invoke();

        return newPane;
    }

    /// <summary>
    /// Splits the currently active pane in the specified direction.
    /// </summary>
    public TerminalPaneViewModel SplitActivePane(PaneSplitDirection direction) =>
        SplitPane(ActivePane, direction);

    [RelayCommand]
    public void SplitRight() => SplitActivePane(PaneSplitDirection.Vertical);

    [RelayCommand]
    public void SplitDown() => SplitActivePane(PaneSplitDirection.Horizontal);

    /// <summary>
    /// Closes a specific terminal pane and gracefully collapses remaining panes (REQ-UI-006).
    /// If the last pane closes, the entire tab closes.
    /// </summary>
    public void ClosePane(TerminalPaneViewModel paneToClose)
    {
        if (paneToClose == null || !_panes.Contains(paneToClose)) return;

        var leaf = RootPaneNode.FindLeaf(paneToClose);
        if (leaf == null) return;

        bool isInitialSessionPane = ReferenceEquals(paneToClose.Session, _session);
        if (isInitialSessionPane)
        {
            DetachInitialSessionHandlers();
            _initialPane = null;
        }

        paneToClose.Dispose();
        _panes.Remove(paneToClose);

        if (_panes.Count == 0)
        {
            OnPropertyChanged(nameof(IsRunning));
            RequestClose();
            return;
        }

        var parent = RootPaneNode.FindParent(leaf);
        if (parent is SplitPaneNodeViewModel splitParent)
        {
            var survivingSibling = splitParent.FirstChild == leaf
                ? splitParent.SecondChild
                : splitParent.FirstChild;

            var grandParent = RootPaneNode.FindParent(splitParent);
            if (grandParent is SplitPaneNodeViewModel grandSplit)
            {
                if (grandSplit.FirstChild == splitParent)
                {
                    grandSplit.FirstChild = survivingSibling;
                }
                else
                {
                    grandSplit.SecondChild = survivingSibling;
                }
            }
            else
            {
                RootPaneNode = survivingSibling;
            }
        }

        if (ActivePane == paneToClose || !ActivePane.IsActive)
        {
            SetActivePane(_panes[0]);
        }

        if (IsZoomed && _panes.Count <= 1)
        {
            IsZoomed = false;
        }

        OnPropertyChanged(nameof(HasMultiplePanes));
        OnPropertyChanged(nameof(PaneCount));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DisplayRootNode));
        LayoutChanged?.Invoke();
    }

    [RelayCommand]
    public void CloseActivePane() => ClosePane(ActivePane);

    [RelayCommand]
    public void ToggleZoom()
    {
        if (_panes.Count <= 1)
        {
            IsZoomed = false;
            return;
        }

        IsZoomed = !IsZoomed;
        OnPropertyChanged(nameof(DisplayRootNode));
        LayoutChanged?.Invoke();
    }

    [RelayCommand]
    public void FocusNextPane()
    {
        if (_panes.Count <= 1) return;
        var orderedPanes = RootPaneNode.GetLeaves().ToList();
        if (orderedPanes.Count <= 1) return;
        var currentIndex = orderedPanes.IndexOf(ActivePane);
        var nextIndex = currentIndex >= 0 ? (currentIndex + 1) % orderedPanes.Count : 0;
        SetActivePane(orderedPanes[nextIndex]);
    }

    [RelayCommand]
    public void FocusPreviousPane()
    {
        if (_panes.Count <= 1) return;
        var orderedPanes = RootPaneNode.GetLeaves().ToList();
        if (orderedPanes.Count <= 1) return;
        var currentIndex = orderedPanes.IndexOf(ActivePane);
        var prevIndex = currentIndex >= 0 ? (currentIndex - 1 + orderedPanes.Count) % orderedPanes.Count : 0;
        SetActivePane(orderedPanes[prevIndex]);
    }

    /// <summary>
    /// Navigates focus to the adjacent pane in the specified direction (Alt + ArrowKeys) (REQ-UI-006).
    /// </summary>
    public void NavigatePane(PaneNavigationDirection direction)
    {
        if (_panes.Count <= 1 || ActivePane == null) return;

        // In a flat list of panes, Left/Up moves backward, Right/Down moves forward
        if (direction is PaneNavigationDirection.Left or PaneNavigationDirection.Up)
        {
            FocusPreviousPane();
        }
        else
        {
            FocusNextPane();
        }
    }

    /// <summary>
    /// Resizes the split boundary adjacent to the active pane in the specified direction (Ctrl + Alt + ArrowKeys).
    /// </summary>
    public void ResizeActivePane(PaneNavigationDirection direction, double delta = 0.05)
    {
        if (_panes.Count <= 1 || ActivePane == null) return;

        var leaf = RootPaneNode.FindLeaf(ActivePane);
        if (leaf == null) return;

        var desiredOrientation = direction is PaneNavigationDirection.Left or PaneNavigationDirection.Right
            ? PaneSplitDirection.Vertical
            : PaneSplitDirection.Horizontal;

        IPaneNodeViewModel? current = leaf;
        while (current != null)
        {
            var parent = RootPaneNode.FindParent(current);
            if (parent is not SplitPaneNodeViewModel split)
            {
                break;
            }

            if (split.Orientation == desiredOrientation)
            {
                double signedDelta = direction is PaneNavigationDirection.Left or PaneNavigationDirection.Up
                    ? -delta
                    : delta;
                split.SplitRatio = Math.Clamp(split.SplitRatio + signedDelta, 0.1, 0.9);
                return;
            }

            current = split;
        }
    }

    private IShellSession CreateSessionForSplit(TerminalPaneViewModel sourcePane)
    {
        var targetDir = !string.IsNullOrWhiteSpace(sourcePane.WorkingDirectory)
            ? sourcePane.WorkingDirectory
            : WorkingDirectory;

        if (ProfileSessionFactory != null)
        {
            return ProfileSessionFactory(
                targetDir,
                sourcePane.ShellType,
                sourcePane.Session.CustomExecutable,
                sourcePane.Session.CustomArguments);
        }

        if (SessionFactory != null)
        {
            return SessionFactory(targetDir, sourcePane.ShellType);
        }

        // Fallback: create local session if factory is not set
        return new ShellSession(
            $"{sourcePane.Title} (Split)",
            targetDir,
            sourcePane.ShellType,
            sourcePane.Session.CustomExecutable,
            sourcePane.Session.CustomArguments);
    }

    /// <summary>
    /// Coordinates shell process exit for a pane: updates execution state, prints exit summary,
    /// and collapses the pane (closing the tab only when the last pane exits).
    /// </summary>
    internal void HandlePaneSessionExited(TerminalPaneViewModel pane, int exitCode)
    {
        if (_isDisposed) return;

        void HandleExit()
        {
            if (_isDisposed) return;

            OnPropertyChanged(nameof(IsRunning));
            if (exitCode != 0 && (ReferenceEquals(pane, ActivePane) || _panes.Count <= 1))
            {
                ExecutionState = ProcessExecutionState.Failed;
                LastExitCode = exitCode;
            }

            if (!pane.IsDisposed)
            {
                pane.TerminalModel.Feed($"\r\n{string.Format(Loc["Terminal_Process_Exited"], exitCode)}\r\n");
            }

            pane.RaiseCloseRequested();
            ClosePane(pane);
        }

        _dispatcherService.RunOnUi(HandleExit);
    }
}
