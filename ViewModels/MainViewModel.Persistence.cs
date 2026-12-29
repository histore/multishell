using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MultiShell.Models;

namespace MultiShell.ViewModels;

/// <summary>
/// Partial class managing workspace initialization, multi-window state restoration, and persistence.
/// </summary>
public partial class MainViewModel
{
    private const int SaveStateDebounceDelayMs = 120;
    private Task? _initTask;
    private CancellationTokenSource? _saveDebounceCts;
    private readonly Lock _saveDebounceLock = new();

    /// <summary>
    /// Loads persisted workspace state once and restores tabs, settings, history, and secondary windows.
    /// </summary>
    public Task InitializeWorkspaceAsync()
    {
        if (_initTask != null) return _initTask;
        _initTask = DoInitializeWorkspaceAsync();
        return _initTask;
    }

    private async Task DoInitializeWorkspaceAsync()
    {
        var stateTask = _persistenceService.LoadStateAsync();
        var keybindingsTask = _keybindingPersistenceService.LoadConfigAsync();

        var state = await stateTask;
        if (_isDisposed) return;

        KeybindingsConfig? keybindingsConfig = null;
        var keybindingsReady = keybindingsTask.IsCompletedSuccessfully;
        if (keybindingsReady)
        {
            keybindingsConfig = await keybindingsTask;
            if (_isDisposed) return;
        }

        await RunOnUiThreadAsync(() =>
        {
            if (_isDisposed) return;
            _isApplyingLoadedTabs = true;
            try
            {
                ApplyRestoredSettingsAndHistories(state);
                if (keybindingsConfig != null)
                {
                    _keybindingService.ApplyConfig(keybindingsConfig);
                }
                ApplyLoadedTabsCore(state);
                if (state?.SecondaryWindows is { Count: > 0 } && _windowCoordinator != null)
                {
                    RestoreSecondaryWindows(state.SecondaryWindows);
                }
                _isInitialized = true;
            }
            finally
            {
                _isApplyingLoadedTabs = false;
            }
        });

        if (!keybindingsReady)
        {
            var deferredConfig = await LoadKeybindingsSafelyAsync(keybindingsTask);
            if (_isDisposed || deferredConfig == null) return;

            await RunOnUiThreadAsync(() =>
            {
                if (_isDisposed) return;
                _keybindingService.ApplyConfig(deferredConfig);
            });
        }
    }

    private static async Task<KeybindingsConfig?> LoadKeybindingsSafelyAsync(Task<KeybindingsConfig?> keybindingsTask)
    {
        try
        {
            return await keybindingsTask;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MainViewModel] Failed to load keybindings config: {ex}");
            return null;
        }
    }

    private void ApplyRestoredSettingsAndHistories(WorkspaceState? state)
    {
        if (!string.IsNullOrWhiteSpace(state?.SavedLanguage))
        {
            _localizationService.SetLanguage(state.SavedLanguage, isUserSelection: true);
        }

        if (state == null) return;

        if (state.IsDarkAppTheme.HasValue)
        {
            SetAppTheme(state.IsDarkAppTheme.Value);
        }
        if (state.IsDarkTerminalTheme.HasValue)
        {
            SetTerminalTheme(state.IsDarkTerminalTheme.Value);
        }

        _fontSizeService.SetAppFontSizeLevel(state.AppFontSizeLevel);
        _fontSizeService.SetTerminalFontSizeLevel(state.TerminalFontSizeLevel);
        DefaultShellType = state.DefaultShellType;

        ImportRestoredHistories(state);
    }

    private void ImportRestoredHistories(WorkspaceState state)
    {
        if (state.PathCommandHistory is { Count: > 0 })
        {
            _pathCommandHistoryService.ImportAll(state.PathCommandHistory);
        }
        else if (state.Tabs != null)
        {
            // Backwards compatibility migration from legacy tab CommandHistory
            foreach (var tabState in state.Tabs)
            {
                if (tabState == null || tabState.CommandHistory == null || string.IsNullOrWhiteSpace(tabState.WorkingDirectory)) continue;
                foreach (var cmd in tabState.CommandHistory)
                {
                    _pathCommandHistoryService.RecordCommand(tabState.WorkingDirectory, cmd);
                }
            }
        }

        if (state.SharedDirectoryHistory is { Count: > 0 })
        {
            _directoryHistoryService.ImportAll(state.SharedDirectoryHistory);
        }
        else if (state.Tabs != null)
        {
            // Backwards compatibility migration from legacy tab DirectoryHistory
            foreach (var tabState in state.Tabs)
            {
                if (tabState?.DirectoryHistory != null)
                {
                    _directoryHistoryService.ImportAll(tabState.DirectoryHistory);
                }
            }
        }
    }

    private void ApplyLoadedTabs(WorkspaceState? state)
    {
        _isApplyingLoadedTabs = true;
        try
        {
            ApplyLoadedTabsCore(state);
            _isInitialized = true;
        }
        finally
        {
            _isApplyingLoadedTabs = false;
        }
    }

    private void ApplyLoadedTabsCore(WorkspaceState? state)
    {
        foreach (var tab in Tabs.ToList())
        {
            if (tab == null) continue;
            UnregisterTabEvents(tab);
            tab.Dispose();
        }
        Tabs.Clear();
        _tabCounter = 0;

        if (state != null && state.Tabs is { Count: > 0 })
        {
            foreach (var tabState in state.Tabs.Take(MaxRestoreTabsLimit))
            {
                if (tabState == null) continue;
                _tabCounter++;
                var tabVm = CreateRestoredTabViewModel(tabState, _tabCounter);
                RegisterTabEvents(tabVm);
                Tabs.Add(tabVm);
            }

            int selectIndex = Math.Clamp(state.SelectedIndex, 0, Tabs.Count - 1);
            SelectedTab = Tabs[selectIndex];

            if (!string.IsNullOrWhiteSpace(_initialDirectory))
            {
                AddNewTabWithDirectory(_initialDirectory, DefaultShellType);
            }
        }
        else if (!string.IsNullOrWhiteSpace(_initialDirectory))
        {
            AddNewTabWithDirectory(_initialDirectory, DefaultShellType);
        }
        else
        {
            AddNewTab();
        }

        if (state?.ClosedTabs is { Count: > 0 })
        {
            ClosedTabs.Clear();
            foreach (var closedState in state.ClosedTabs.Take(MaxClosedTabsCount))
            {
                if (closedState == null) continue;
                ClosedTabs.Add(ClosedTabItemViewModel.FromTabState(closedState));
            }
        }
    }

    private void RestoreSecondaryWindows(IReadOnlyList<WindowWorkspaceState> secondaryWindows)
    {
        foreach (var secState in secondaryWindows)
        {
            if (secState == null || secState.Tabs == null || secState.Tabs.Count == 0) continue;

            var satelliteVm = CreateSatelliteViewModel();
            satelliteVm.WindowNumber = secState.WindowNumber;
            _windowCoordinator.RegisterWindow(satelliteVm, isPrimary: false);

            foreach (var tabState in secState.Tabs.Take(MaxRestoreTabsLimit))
            {
                if (tabState == null) continue;
                var tabVm = CreateRestoredTabViewModel(tabState, satelliteVm.Tabs.Count + 1);
                satelliteVm.AttachTab(tabVm);
            }

            if (satelliteVm.Tabs.Count == 0)
            {
                _windowCoordinator.UnregisterWindow(satelliteVm);
                satelliteVm.Dispose();
                continue;
            }

            int secSelect = Math.Clamp(secState.SelectedIndex, 0, satelliteVm.Tabs.Count - 1);
            satelliteVm.SelectedTab = satelliteVm.Tabs[secSelect];

            _windowCoordinator.TriggerWindowOpenRequested(satelliteVm);
        }
    }

    private TerminalTabViewModel CreateRestoredTabViewModel(TabState tabState, int fallbackIndex)
    {
        var title = string.IsNullOrWhiteSpace(tabState.Title)
            ? GetDefaultTitle(tabState.ShellType, fallbackIndex)
            : tabState.Title;

        var (resolvedDir, customExe, customArgs) = ResolveProfileLaunchParameters(tabState.ShellType, tabState.WorkingDirectory);
        var session = _shellProcessService.CreateSession(title, resolvedDir, tabState.ShellType, customExe, customArgs);
        var tabVm = new TerminalTabViewModel(
            session,
            pathCommandHistoryService: _pathCommandHistoryService,
            directoryHistoryService: _directoryHistoryService,
            localizationService: _localizationService,
            dispatcherService: _dispatcherService,
            terminalModelFactory: _terminalModelFactory);

        tabVm.RestoreHistory(tabState.CommandHistory, tabState.DirectoryHistory);
        tabVm.CustomTitle = tabState.CustomTitle;
        tabVm.TabColor = tabState.TabColor;
        tabVm.UpdateTheme(IsDarkTerminalTheme);
        return tabVm;
    }

    private Task RunOnUiThreadAsync(Action action) =>
        _dispatcherService.InvokeAsync(() =>
        {
            action();
            return Task.CompletedTask;
        });

    private WorkspaceState BuildWorkspaceState()
    {
        var tabStates = Tabs
            .Where(t => t != null)
            .Select(t => t.ToTabState())
            .ToList();
        var closedTabStates = ClosedTabs.Select(c => c.ToTabState()).ToList();
        var selectedIndex = SelectedTab != null ? Math.Max(0, Tabs.IndexOf(SelectedTab)) : 0;
        var savedLanguage = _localizationService.IsCustomLanguageSelected ? _localizationService.CurrentLanguage : null;
        var pathHistories = _pathCommandHistoryService.ExportAll();
        var sharedDirectories = _directoryHistoryService.ExportAll();

        WindowWorkspaceState primaryWindowState = new(1, tabStates, selectedIndex);
        var secondaryStates = _windowCoordinator != null
            ? _windowCoordinator.Windows.Where(w => !w.IsPrimary).Select(sec => sec.ExportWorkspaceState()).ToList()
            : new List<WindowWorkspaceState>();

        return new WorkspaceState(
            tabStates,
            selectedIndex,
            savedLanguage,
            AppFontSizeLevel,
            TerminalFontSizeLevel,
            DefaultShellType,
            closedTabStates,
            pathHistories,
            sharedDirectories,
            IsDarkAppTheme,
            IsDarkTerminalTheme,
            Version: 2,
            PrimaryWindow: primaryWindowState,
            SecondaryWindows: secondaryStates.Count > 0 ? secondaryStates : null);
    }

    /// <summary>
    /// Persists the current workspace state asynchronously via the primary window anchor,
    /// coalescing rapid consecutive triggers with a short debounce window.
    /// </summary>
    public void TriggerSaveState()
    {
        if (_isDisposed || !_isInitialized || _isApplyingLoadedTabs) return;

        // If this is a secondary window, delegate save to primary window coordinator
        if (!IsPrimary)
        {
            _windowCoordinator?.PrimaryWindow?.TriggerSaveState();
            return;
        }

        CancellationToken token;
        lock (_saveDebounceLock)
        {
            if (_isDisposed) return;
            _saveDebounceCts?.Cancel();
            _saveDebounceCts?.Dispose();
            _saveDebounceCts = new CancellationTokenSource();
            token = _saveDebounceCts.Token;
        }

        _ = SaveStateDebouncedAsync(token);
    }

    private async Task SaveStateDebouncedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(SaveStateDebounceDelayMs, cancellationToken).ConfigureAwait(false);
            if (_isDisposed || cancellationToken.IsCancellationRequested) return;

            WorkspaceState? snapshot = null;
            await _dispatcherService.InvokeAsync(() =>
            {
                if (!_isDisposed && !cancellationToken.IsCancellationRequested)
                {
                    snapshot = BuildWorkspaceState();
                }
                return Task.CompletedTask;
            }).ConfigureAwait(false);

            if (snapshot != null && !_isDisposed && !cancellationToken.IsCancellationRequested)
            {
                bool saved = await _persistenceService.TrySaveStateAsync(snapshot, cancellationToken).ConfigureAwait(false);
                UpdatePersistenceErrorState(!saved);
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer TriggerSaveState() or synchronous shutdown save
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException or ObjectDisposedException)
        {
            System.Diagnostics.Debug.WriteLine($"[MainViewModel.Persistence] Debounced save failed: {ex.Message}");
            UpdatePersistenceErrorState(hasError: true);
        }
    }

    internal void CancelPendingDebouncedSave()
    {
        lock (_saveDebounceLock)
        {
            _saveDebounceCts?.Cancel();
            _saveDebounceCts?.Dispose();
            _saveDebounceCts = null;
        }
    }

    /// <summary>
    /// Flushes workspace persistence synchronously on application shutdown.
    /// </summary>
    public void SaveCurrentStateSynchronously()
    {
        if (_isDisposed || !_isInitialized || !IsPrimary) return;

        CancelPendingDebouncedSave();

        try
        {
            // Prune non-existent paths for command history on application exit per REQ-HIST-003
            // inside a bounded wait so a stalled mapped drive cannot hang shutdown indefinitely.
            Task.Run(() => _pathCommandHistoryService.PruneNonExistentPaths())
                .Wait(TimeSpan.FromSeconds(1));
        }
        catch (Exception ex) when (ex is AggregateException or OperationCanceledException or System.IO.IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"[MainViewModel.Persistence] Exit history pruning failed: {ex.Message}");
        }

        var workspaceState = BuildWorkspaceState();

        try
        {
            bool saved = false;
            bool completed = Task.Run(async () => saved = await _persistenceService.TrySaveStateAsync(workspaceState).ConfigureAwait(false))
                .Wait(TimeSpan.FromSeconds(2));
            if (completed)
            {
                UpdatePersistenceErrorState(!saved);
            }
        }
        catch (Exception ex) when (ex is AggregateException or OperationCanceledException or System.IO.IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"[MainViewModel.Persistence] Synchronous exit save failed: {ex.Message}");
            UpdatePersistenceErrorState(hasError: true);
        }
    }

    private int _hasPersistenceError;

    /// <summary>
    /// Indicates whether the most recent workspace persistence attempt failed.
    /// </summary>
    public bool HasPersistenceError => System.Threading.Volatile.Read(ref _hasPersistenceError) != 0;

    private void UpdatePersistenceErrorState(bool hasError)
    {
        int next = hasError ? 1 : 0;
        if (System.Threading.Interlocked.Exchange(ref _hasPersistenceError, next) == next)
        {
            return;
        }

        if (hasError)
        {
            System.Diagnostics.Debug.WriteLine("[MainViewModel.Persistence] Workspace save reported failure.");
        }
        _dispatcherService.RunOnUi(() =>
        {
            if (!_isDisposed)
            {
                OnPropertyChanged(nameof(HasPersistenceError));
            }
        });
    }
}
