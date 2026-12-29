using System;
using System.IO;
using System.Threading.Tasks;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using Xunit;

namespace MultiShell.Tests;

public class WindowCoordinatorServiceTests
{
    private class MockShellSession : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title { get; set; } = "TestSession";
        public string? WorkingDirectory { get; set; } = @"C:\Test";
        public ShellType ShellType => ShellType.PowerShell;
        public bool IsRunning { get; set; } = true;
        public bool IsDisposed { get; private set; }

        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<int>? Exited { add { } remove { } }
        public event Action<string>? WorkingDirectoryChanged { add { } remove { } }
        public event Action<string>? CommandExecuted { add { } remove { } }
        public event Action<int>? CommandCompleted { add { } remove { } }

        public void Start() { }
        public void Send(byte[] input) { }
        public void Resize(int cols, int rows) { }
        public void Dispose()
        {
            IsDisposed = true;
            IsRunning = false;
        }
    }

    private class MockShellProcessService : IShellProcessService
    {
        public IShellSession CreateSession(string title, string? workingDirectory, ShellType shellType, string? customExecutable = null, string? customArguments = null)
        {
            return new MockShellSession { Title = title, WorkingDirectory = workingDirectory };
        }
    }

    private class MockTabStatePersistenceService : ITabStatePersistenceService
    {
        public Task SaveStateAsync(WorkspaceState state, System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default) => Task.FromResult<WorkspaceState?>(null);
    }

    private class MockThemeService : IThemeService
    {
        public bool IsDarkAppTheme { get; private set; } = true;
        public bool IsDarkTerminalTheme { get; private set; } = true;
        public event Action<bool>? AppThemeChanged;
        public event Action<bool>? TerminalThemeChanged;
        public void SetAppTheme(bool isDark) { IsDarkAppTheme = isDark; AppThemeChanged?.Invoke(isDark); }
        public void SetTerminalTheme(bool isDark) { IsDarkTerminalTheme = isDark; TerminalThemeChanged?.Invoke(isDark); }
        public void ToggleAppTheme() => SetAppTheme(!IsDarkAppTheme);
        public void ToggleTerminalTheme() => SetTerminalTheme(!IsDarkTerminalTheme);
    }

    private static MainViewModel CreateTestViewModel(IWindowCoordinatorService coordinator)
    {
        return new MainViewModel(
            new MockShellProcessService(),
            new MockTabStatePersistenceService(),
            new MockThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator);
    }

    [Fact]
    public void RegisterWindow_FirstWindow_IsPrimaryAndNumberOne()
    {
        var coordinator = new WindowCoordinatorService();
        using var vm = CreateTestViewModel(coordinator);

        coordinator.RegisterWindow(vm);

        Assert.True(vm.IsPrimary);
        Assert.Equal(1, vm.WindowNumber);
        Assert.Same(vm, coordinator.PrimaryWindow);
        Assert.Single(coordinator.Windows);
    }

    [Fact]
    public void RegisterWindow_SecondWindow_IsSecondaryAndNumberTwo()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        using var secondary = CreateTestViewModel(coordinator);

        coordinator.RegisterWindow(primary);
        coordinator.RegisterWindow(secondary);

        Assert.True(primary.IsPrimary);
        Assert.Equal(1, primary.WindowNumber);

        Assert.False(secondary.IsPrimary);
        Assert.Equal(2, secondary.WindowNumber);
        Assert.Equal(2, coordinator.Windows.Count);
    }

    [Fact]
    public void UnregisterWindow_RemovesWindowFromCollection()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        using var secondary = CreateTestViewModel(coordinator);

        coordinator.RegisterWindow(primary);
        coordinator.RegisterWindow(secondary);
        Assert.Equal(2, coordinator.Windows.Count);

        coordinator.UnregisterWindow(secondary);
        Assert.Single(coordinator.Windows);
        Assert.DoesNotContain(secondary, coordinator.Windows);
    }

    [Fact]
    public async Task UndockTabAsync_MovesTabToNewSecondaryWindow_ZeroPtyRestart()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary);

        primary.AddNewTab();
        Assert.Equal(2, primary.Tabs.Count);

        var tabToUndock = primary.Tabs[1];
        var session = (MockShellSession)tabToUndock.Session;

        ICoordinatedWindow? openedViewModel = null;
        coordinator.WindowOpenRequested += (_, args) =>
        {
            openedViewModel = args.ViewModel;
        };

        var newVm = (MainViewModel)await coordinator.UndockTabAsync(primary, tabToUndock);

        Assert.Single(primary.Tabs);
        Assert.DoesNotContain(tabToUndock, primary.Tabs);

        Assert.NotNull(openedViewModel);
        Assert.Same(newVm, openedViewModel);
        Assert.False(newVm.IsPrimary);
        Assert.Equal(2, newVm.WindowNumber);
        Assert.Single(newVm.Tabs);
        Assert.Same(tabToUndock, newVm.Tabs[0]);
        Assert.Same(tabToUndock, newVm.SelectedTab);

        Assert.False(session.IsDisposed);
    }

    [Fact]
    public async Task DockBackTabAsync_MovesTabBackToPrimaryWindow_AndClosesEmptySecondaryWindow()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary);

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);

        var tabToDockBack = secondary.Tabs[0];

        ICoordinatedWindow? closedVm = null;
        coordinator.WindowCloseRequested += (_, args) =>
        {
            closedVm = args.ViewModel;
        };

        await coordinator.DockBackTabAsync(secondary, tabToDockBack);

        Assert.Empty(secondary.Tabs);
        Assert.Contains(tabToDockBack, primary.Tabs);
        Assert.Same(tabToDockBack, primary.SelectedTab);

        Assert.Same(secondary, closedVm);
    }

    [Fact]
    public async Task CloseWindowAsync_SecondaryWindow_ArchivesTabsAndKeepsPrimaryOpen()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary);

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);
        var tabTitle = secondary.Tabs[0].Title;

        bool shutdownRequested = false;
        coordinator.ApplicationShutdownRequested += (_, _) => shutdownRequested = true;

        ICoordinatedWindow? closedVm = null;
        coordinator.WindowCloseRequested += (_, args) => closedVm = args.ViewModel;

        await coordinator.CloseWindowAsync(secondary);

        Assert.Same(secondary, closedVm);
        Assert.False(shutdownRequested);

        Assert.Single(primary.ClosedTabs);
        Assert.Equal(tabTitle, primary.ClosedTabs[0].Title);
    }

    [Fact]
    public async Task CloseWindowAsync_SecondaryWindowCalledTwice_ArchivesTabsOnlyOnce()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary);

        var tab = primary.Tabs[0];
        var secondary = (MainViewModel)await coordinator.UndockTabAsync(primary, tab);

        int closeRequestedCount = 0;
        coordinator.WindowCloseRequested += (_, _) => closeRequestedCount++;

        // Simulate re-entrancy: CloseWindowAsync command triggers Window.Close -> Window.Closing -> CloseWindowAsync
        await coordinator.CloseWindowAsync(secondary);
        await coordinator.CloseWindowAsync(secondary);

        Assert.Equal(1, closeRequestedCount);
        Assert.Single(primary.ClosedTabs);
        secondary.Dispose();
    }

    private sealed class TrackingDispatcherService : IDispatcherService
    {
        public int RunOnUiCount { get; private set; }
        public bool IsAvailable => true;
        public bool CheckAccess() => true;
        public void Post(Action action) => action();
        public void RunOnUi(Action action) { RunOnUiCount++; action(); }
        public Task InvokeAsync(Func<Task> action) => action();
        public IDispatcherTimer? CreateTimer(TimeSpan interval, Action tickHandler) => null;
    }

    [Fact]
    public void CreateSatelliteViewModel_ForwardsCustomDispatcherAndTerminalModelFactory()
    {
        var coordinator = new WindowCoordinatorService();
        var customDispatcher = new TrackingDispatcherService();
        using var primary = new MainViewModel(
            new MockShellProcessService(),
            new MockTabStatePersistenceService(),
            new MockThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator,
            dispatcherService: customDispatcher);

        using var satellite = primary.CreateSatelliteViewModel();
        var countBefore = customDispatcher.RunOnUiCount;
        satellite.AddNewTab();

        Assert.True(customDispatcher.RunOnUiCount > countBefore);
    }

    [Fact]
    public async Task ThemeChanges_InPrimaryWindow_PropagateToSatelliteWindowsAndTabs()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary);

        primary.AddNewTab();
        var secondary = (MainViewModel)await coordinator.UndockTabAsync(primary, primary.Tabs[1]);
        using (secondary)
        {
            Assert.True(secondary.IsDarkAppTheme);
            Assert.True(secondary.IsDarkTerminalTheme);
            Assert.True(secondary.Tabs[0].IsDarkTerminalTheme);

            primary.SetAppTheme(false);
            primary.SetTerminalTheme(false);

            Assert.False(secondary.IsDarkAppTheme);
            Assert.False(secondary.IsDarkTerminalTheme);
            Assert.False(secondary.Tabs[0].IsDarkTerminalTheme);
        }
    }

    [Fact]
    public async Task CloseWindowAsync_PrimaryWindow_SignalsApplicationShutdownAndClosesSecondaries()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary);

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);

        bool shutdownRequested = false;
        coordinator.ApplicationShutdownRequested += (_, _) => shutdownRequested = true;

        ICoordinatedWindow? closedSecondary = null;
        int closeEventCount = 0;
        coordinator.WindowCloseRequested += (_, args) =>
        {
            closeEventCount++;
            closedSecondary = args.ViewModel;
            // Simulate UI Window.Closing handler re-entering CloseWindowAsync for the secondary window
            _ = coordinator.CloseWindowAsync(args.ViewModel);
        };

        await coordinator.CloseWindowAsync(primary);

        Assert.True(shutdownRequested);
        Assert.Same(secondary, closedSecondary);
        Assert.Equal(1, closeEventCount);
        Assert.Empty(primary.ClosedTabs);
    }

    [Fact]
    public void WindowTitle_FormattedWithLocalizedSecondaryPrefix_WhenNotPrimary()
    {
        var coordinator = new WindowCoordinatorService();
        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);

        Assert.False(secondary.IsPrimary);
        Assert.StartsWith("[Window 2 ⧉] MultiShell", secondary.WindowTitle);

        secondary.Loc.SetLanguage("de");
        Assert.StartsWith("[Fenster 2 ⧉] MultiShell", secondary.WindowTitle);

        secondary.Loc.SetLanguage("fr");
        Assert.StartsWith("[Fenêtre 2 ⧉] MultiShell", secondary.WindowTitle);
    }

    private class MockPreloadedPersistenceService : ITabStatePersistenceService
    {
        private readonly WorkspaceState _state;
        public MockPreloadedPersistenceService(WorkspaceState state) => _state = state;
        public Task SaveStateAsync(WorkspaceState state, System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default) => Task.FromResult<WorkspaceState?>(_state);
    }

    [Fact]
    public async Task InitializeWorkspaceAsync_RestoresPrimaryAndSecondaryWindows_FromState()
    {
        var coordinator = new WindowCoordinatorService();

        var state = new WorkspaceState(
            new List<TabState> { new("PrimaryTab", @"C:\primary") },
            0,
            Version: 2,
            SecondaryWindows: new List<WindowWorkspaceState>
            {
                new(2, new List<TabState> { new("SecondaryTab", @"C:\secondary") }, 0)
            });

        MainViewModel? openedSecondary = null;
        coordinator.WindowOpenRequested += (_, args) =>
        {
            openedSecondary = args.ViewModel as MainViewModel;
        };

        using var primary = new MainViewModel(
            new MockShellProcessService(),
            new MockPreloadedPersistenceService(state),
            new MockThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator);

        coordinator.RegisterWindow(primary, isPrimary: true);
        await primary.InitializeWorkspaceAsync();

        Assert.Single(primary.Tabs);
        Assert.Equal(@"C:\primary", primary.Tabs[0].WorkingDirectory);

        Assert.NotNull(openedSecondary);
        Assert.False(openedSecondary.IsPrimary);
        Assert.Equal(2, openedSecondary.WindowNumber);
        Assert.Single(openedSecondary.Tabs);
        Assert.Equal(@"C:\secondary", openedSecondary.Tabs[0].WorkingDirectory);
    }

    [Fact]
    public void TransferTab_MovesTabFromSourceToTarget_AtSpecifiedIndex_ZeroPtyRestart()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);
        primary.AddNewTab();

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);

        var tabToTransfer = primary.Tabs[1];
        var session = (MockShellSession)tabToTransfer.Session;

        coordinator.TransferTab(primary, secondary, tabToTransfer, insertIndex: 0);

        Assert.Single(primary.Tabs);
        Assert.DoesNotContain(tabToTransfer, primary.Tabs);

        Assert.Equal(2, secondary.Tabs.Count);
        Assert.Same(tabToTransfer, secondary.Tabs[0]);
        Assert.Same(tabToTransfer, secondary.SelectedTab);

        Assert.False(session.IsDisposed);
    }

    [Fact]
    public void TransferTab_FromSecondaryToPrimary_ClosesSecondaryWhenEmpty()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);

        var tabToTransfer = secondary.Tabs[0];

        ICoordinatedWindow? closedVm = null;
        coordinator.WindowCloseRequested += (_, args) => closedVm = args.ViewModel;

        coordinator.TransferTab(secondary, primary, tabToTransfer);

        Assert.Empty(secondary.Tabs);
        Assert.Contains(tabToTransfer, primary.Tabs);
        Assert.Same(tabToTransfer, primary.SelectedTab);
        Assert.Same(secondary, closedVm);
    }

    [Fact]
    public async Task UndockTabAsync_FromSecondaryWithSingleTab_DoesNothing()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);

        int openCount = 0;
        coordinator.WindowOpenRequested += (_, _) => openCount++;

        await secondary.UndockTabAsync(secondary.Tabs[0]);

        Assert.Single(secondary.Tabs);
        Assert.Equal(0, openCount);
    }

    [Fact]
    public void CloseTab_WhenTabNotInWindow_IsSafeNoOp()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        using var other = CreateTestViewModel(coordinator);
        var foreignTab = other.Tabs[0];

        var ex = Record.Exception(() => primary.CloseTab(foreignTab));

        Assert.Null(ex);
        Assert.Single(primary.Tabs);
        Assert.Empty(primary.ClosedTabs);
    }

    [Fact]
    public void CloseTab_InSecondaryWindow_ForwardsClosedTabToPrimaryWindow()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);

        using var secondary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(secondary, isPrimary: false);
        secondary.AddNewTab();

        var closedTab = secondary.Tabs[0];
        secondary.CloseTab(closedTab);

        Assert.Single(secondary.Tabs);
        Assert.Empty(secondary.ClosedTabs);
        Assert.Single(primary.ClosedTabs);
        Assert.Equal(closedTab.WorkingDirectory, primary.ClosedTabs[0].WorkingDirectory);
    }

    private sealed class DeferredPersistenceService : ITabStatePersistenceService
    {
        private readonly TaskCompletionSource<WorkspaceState?> _loadTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void CompleteLoad(WorkspaceState? state) => _loadTcs.TrySetResult(state);
        public Task SaveStateAsync(WorkspaceState state, System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default) => _loadTcs.Task;
    }

    [Fact]
    public async Task Dispose_BeforeLoadStateCompletes_DoesNotCreateTabsOrSecondaryWindows()
    {
        var coordinator = new WindowCoordinatorService();
        var persistence = new DeferredPersistenceService();
        int windowOpenCount = 0;
        coordinator.WindowOpenRequested += (_, _) => windowOpenCount++;

        var vm = new MainViewModel(
            new MockShellProcessService(),
            persistence,
            new MockThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator,
            dispatcherService: new TrackingDispatcherService());
        coordinator.RegisterWindow(vm, isPrimary: true);

        vm.Dispose();

        var state = new WorkspaceState(
            new List<TabState> { new("Primary", Environment.CurrentDirectory) },
            0,
            Version: 2,
            SecondaryWindows: new List<WindowWorkspaceState>
            {
                new(2, new List<TabState> { new("Secondary", Environment.CurrentDirectory) }, 0)
            });
        persistence.CompleteLoad(state);
        await vm.InitializeWorkspaceAsync();

        Assert.Empty(vm.Tabs);
        Assert.Equal(0, windowOpenCount);
    }

    private sealed class ThrowingAttachWindow : ICoordinatedWindow
    {
        public bool IsPrimary { get; set; }
        public int WindowNumber { get; set; }
        public int TabCount => 0;
        public void DetachTab(ICoordinatedTab tab) { }
        public void AttachTab(ICoordinatedTab tab, int? insertIndex = null) => throw new InvalidOperationException("Attach failed");
        public ICoordinatedWindow CreateSatelliteWindow() => throw new NotSupportedException();
        public void ArchiveTabsTo(ICoordinatedWindow targetWindow) { }
        public void PushClosedTabState(TabState closedTabState) { }
        public WindowWorkspaceState ExportWorkspaceState() => new(WindowNumber, [], 0);
        public void TriggerSaveState() { }
    }

    [Fact]
    public void TransferTab_WhenTargetAttachThrows_RollsBackToSourceWindow()
    {
        var coordinator = new WindowCoordinatorService();
        using var primary = CreateTestViewModel(coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);

        using var secondary = primary.CreateSatelliteViewModel();
        coordinator.RegisterWindow(secondary, isPrimary: false);
        var tab = primary.Tabs[0];
        primary.DetachTab(tab);
        secondary.AttachTab(tab);

        int closeRequestedCount = 0;
        coordinator.WindowCloseRequested += (_, _) => closeRequestedCount++;

        var failingTarget = new ThrowingAttachWindow();
        Assert.Throws<InvalidOperationException>(() => coordinator.TransferTab(secondary, failingTarget, tab));

        Assert.Equal(0, closeRequestedCount);
        Assert.Single(secondary.Tabs);
        Assert.Same(tab, secondary.Tabs[0]);
    }

    [Fact]
    public async Task InitializeWorkspaceAsync_SecondaryWindowWithOnlyNullTabs_DoesNotOpenGhostWindow()
    {
        var coordinator = new WindowCoordinatorService();
        var state = new WorkspaceState(
            new List<TabState> { new("Primary", Environment.CurrentDirectory) },
            0,
            Version: 2,
            SecondaryWindows: new List<WindowWorkspaceState>
            {
                new(2, new List<TabState> { null! }, 0)
            });

        int openCount = 0;
        coordinator.WindowOpenRequested += (_, _) => openCount++;

        using var primary = new MainViewModel(
            new MockShellProcessService(),
            new MockPreloadedPersistenceService(state),
            new MockThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);

        await primary.InitializeWorkspaceAsync();

        Assert.Equal(0, openCount);
        Assert.Single(coordinator.Windows);
    }

    [Fact]
    public void MainViewModel_OwnsAndDisposesDefaultToastNotificationService()
    {
        var coordinator = new WindowCoordinatorService();
        var vm = CreateTestViewModel(coordinator);

        Assert.Contains(vm.OwnedDisposables, d => d is WindowsToastNotificationService);

        var toastService = (WindowsToastNotificationService)System.Linq.Enumerable.First(vm.OwnedDisposables, d => d is WindowsToastNotificationService);
        vm.Dispose();

        Assert.Equal(Guid.Empty, toastService.RegisterPendingActivation(() => { }));
    }

    [Fact]
    public void RegisterWindow_NewPrimary_DemotesPreviousPrimary()
    {
        var coordinator = new WindowCoordinatorService();
        using var first = CreateTestViewModel(coordinator);
        using var second = CreateTestViewModel(coordinator);

        coordinator.RegisterWindow(first, isPrimary: true);
        coordinator.RegisterWindow(second, isPrimary: true);

        Assert.False(first.IsPrimary);
        Assert.True(second.IsPrimary);
        Assert.Same(second, coordinator.PrimaryWindow);
    }

    private sealed class DelayedKeybindingPersistenceService(TaskCompletionSource<KeybindingsConfig?> loadTcs) : IKeybindingPersistenceService
    {
        public Task SaveConfigAsync(KeybindingsConfig config, System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<KeybindingsConfig?> LoadConfigAsync(System.Threading.CancellationToken cancellationToken = default) => loadTcs.Task;
    }

    private sealed class RecordingWorkspacePersistenceService(WorkspaceState initialState) : ITabStatePersistenceService
    {
        public System.Collections.Generic.List<WorkspaceState> SavedStates { get; } = new();
        public Task SaveStateAsync(WorkspaceState state, System.Threading.CancellationToken cancellationToken = default)
        {
            SavedStates.Add(state);
            return Task.CompletedTask;
        }
        public Task<WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default)
            => Task.FromResult<WorkspaceState?>(initialState);
    }

    [Fact]
    public async Task InitializeWorkspaceAsync_DoesNotDropSecondaryWindowsOrDelayKeybindingsDuringAsyncStartup()
    {
        var coordinator = new WindowCoordinatorService();
        var initialState = new WorkspaceState(
            new System.Collections.Generic.List<TabState> { new("Primary 1", Environment.CurrentDirectory) },
            0,
            Version: 2,
            SecondaryWindows: new System.Collections.Generic.List<WindowWorkspaceState>
            {
                new(2, new System.Collections.Generic.List<TabState> { new("Satellite 1", Environment.CurrentDirectory) }, 0)
            });

        var persistence = new RecordingWorkspacePersistenceService(initialState);
        var kbLoadTcs = new TaskCompletionSource<KeybindingsConfig?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var kbPersistence = new DelayedKeybindingPersistenceService(kbLoadTcs);
        var kbService = new KeybindingService();

        using var primary = new MainViewModel(
            new MockShellProcessService(),
            persistence,
            new MockThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator,
            dispatcherService: new TrackingDispatcherService(),
            keybindingService: kbService,
            keybindingPersistenceService: kbPersistence);
        coordinator.RegisterWindow(primary, isPrimary: true);

        // Even while async keybindings are still loading, secondary windows must already be registered
        // so TriggerSaveState never persists a truncated state without SecondaryWindows.
        Assert.Equal(2, coordinator.Windows.Count);
        Assert.Single(primary.Tabs);
        primary.TriggerSaveState();
        await Task.Delay(180);
        Assert.All(persistence.SavedStates, saved =>
        {
            Assert.NotNull(saved.SecondaryWindows);
            Assert.Single(saved.SecondaryWindows!);
        });

        kbLoadTcs.SetResult(new KeybindingsConfig(
            1,
            [new KeybindingOverride(KeybindingActions.WindowHelp, KeybindingBehavior.Bind, Gestures: [new KeyGestureSpec("F10", Ctrl: true, Shift: true)])]));

        await primary.InitializeWorkspaceAsync();

        Assert.Equal("Ctrl+Shift+F10", primary.ShortcutWindowHelp);
        Assert.Equal(2, coordinator.Windows.Count);

        primary.SaveCurrentStateSynchronously();
        var finalSaved = persistence.SavedStates[^1];
        Assert.NotNull(finalSaved.SecondaryWindows);
        Assert.Single(finalSaved.SecondaryWindows!);
    }
}
