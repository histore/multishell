using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views;
using Xunit;

namespace MultiShell.Tests;

public class DeepReviewRegressionTests
{
    private sealed class StubSession(string title, string? workingDir = null) : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title { get; } = title;
        public string? WorkingDirectory { get; } = workingDir ?? @"C:\projekte";
        public ShellType ShellType => ShellType.PowerShell;
        public bool IsRunning { get; private set; }
        public bool StartCalled { get; private set; }

        public event Action<ReadOnlyMemory<byte>>? DataReceived;
#pragma warning disable CS0067
        public event Action<int>? Exited;
        public event Action<string>? WorkingDirectoryChanged;
        public event Action<string>? CommandExecuted;
        public event Action<int>? CommandCompleted;
#pragma warning restore CS0067

        public void Start()
        {
            StartCalled = true;
            IsRunning = true;
        }

        public void Send(byte[] input) { }
        public void Resize(int cols, int rows) { }
        public void Dispose() => IsRunning = false;

        public void EmitData(byte[] bytes) => DataReceived?.Invoke(bytes);
    }

    private sealed class StubProcessService : IShellProcessService
    {
        public List<StubSession> CreatedSessions { get; } = [];

        public IShellSession CreateSession(
            string title,
            string? workingDirectory = null,
            ShellType shellType = ShellType.PowerShell,
            string? customExecutable = null,
            string? customArguments = null)
        {
            var session = new StubSession(title, workingDirectory);
            CreatedSessions.Add(session);
            return session;
        }
    }

    private sealed class PreloadedPersistenceService(WorkspaceState state) : ITabStatePersistenceService
    {
        public Task SaveStateAsync(WorkspaceState stateToSave, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WorkspaceState?> LoadStateAsync(CancellationToken cancellationToken = default) => Task.FromResult<WorkspaceState?>(state);
    }

    private sealed class StubThemeService : IThemeService
    {
        public bool IsDarkAppTheme => true;
        public bool IsDarkTerminalTheme => true;
#pragma warning disable CS0067
        public event Action<bool>? AppThemeChanged;
        public event Action<bool>? TerminalThemeChanged;
#pragma warning restore CS0067
        public void SetAppTheme(bool isDark) { }
        public void SetTerminalTheme(bool isDark) { }
        public void ToggleAppTheme() { }
        public void ToggleTerminalTheme() { }
    }

    private sealed class QueuedDispatcherService : IDispatcherService
    {
        private readonly Queue<Action> _queue = new();
        public int RunOnUiCallCount { get; private set; }
        public bool IsAvailable => true;
        public bool CheckAccess() => false;

        public void Post(Action action) => _queue.Enqueue(action);

        public void RunOnUi(Action action)
        {
            RunOnUiCallCount++;
            _queue.Enqueue(action);
        }

        public Task InvokeAsync(Func<Task> action) => action();
        public IDispatcherTimer? CreateTimer(TimeSpan interval, Action tickHandler) => null;

        public void Drain()
        {
            while (_queue.Count > 0)
            {
                _queue.Dequeue().Invoke();
            }
        }
    }

    private sealed class StubSingleInstanceService : ISingleInstanceService
    {
        public bool IsFirstInstance => true;
        public event Action<string?>? DirectoryOpenRequested;
        public int SubscriberCount => DirectoryOpenRequested?.GetInvocationList().Length ?? 0;

        public void StartServer() { }
        public Task<bool> SendArgsToFirstInstanceAsync(string[] args, string clientCurrentDirectory, int timeoutMs = 2000, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public void RaiseDirectoryOpenRequested(string? path) => DirectoryOpenRequested?.Invoke(path);
        public void Dispose() { }
    }

    [Fact]
    public async Task InitializeWorkspaceAsync_WithNullEntriesInPersistedCollections_RestoresValidEntriesSafely()
    {
        // Arrange: simulate corrupted JSON containing null array entries alongside valid entries
        var tabs = new List<TabState>
        {
            null!,
            new("ValidTab", @"C:\projekte", CommandHistory: ["git status"], CustomTitle: "ValidTab")
        };
        var closedTabs = new List<TabState>
        {
            null!,
            new("ClosedValid", @"C:\projekte")
        };
        var secondaryWindows = new List<WindowWorkspaceState>
        {
            null!,
            new(2, [null!, new("SatelliteValid", @"C:\projekte")], 0)
        };

        var state = new WorkspaceState(
            tabs,
            SelectedIndex: 0,
            ClosedTabs: closedTabs,
            Version: 2,
            SecondaryWindows: secondaryWindows);

        var coordinator = new WindowCoordinatorService();
        using var primary = new MainViewModel(
            new StubProcessService(),
            new PreloadedPersistenceService(state),
            new StubThemeService(),
            new LocalizationService("en"),
            new FontSizeService(),
            windowCoordinator: coordinator);
        coordinator.RegisterWindow(primary, isPrimary: true);

        // Act
        await primary.InitializeWorkspaceAsync();

        // Assert: valid entries across Tabs, ClosedTabs, and SecondaryWindows must be restored
        Assert.Single(primary.Tabs);
        Assert.Equal("ValidTab", primary.Tabs[0].CustomTitle);
        Assert.Equal(@"C:\projekte", primary.Tabs[0].WorkingDirectory);
        Assert.Single(primary.ClosedTabs);
        Assert.Equal("ClosedValid", primary.ClosedTabs[0].Title);
        Assert.Equal(2, coordinator.Windows.Count);
    }

    [Fact]
    public void AddNewTabWithDirectory_AfterDispose_DoesNotCreateTabsOrSpawnSessions()
    {
        // Arrange
        var processService = new StubProcessService();
        using var vm = new MainViewModel(
            processService,
            new PreloadedPersistenceService(new WorkspaceState([], 0)),
            new StubThemeService(),
            new LocalizationService("en"),
            new FontSizeService());

        int sessionsBeforeDispose = processService.CreatedSessions.Count;
        vm.Dispose();

        // Act
        vm.AddNewTabWithDirectory(@"C:\projekte", ShellType.PowerShell);

        // Assert
        Assert.True(vm.IsDisposed);
        Assert.Empty(vm.Tabs);
        Assert.Equal(sessionsBeforeDispose, processService.CreatedSessions.Count);
    }

    [Fact]
    public void OnSessionDataReceived_BurstChunks_CoalescesPulseOutputActivityDispatches()
    {
        // Arrange
        var dispatcher = new QueuedDispatcherService();
        var session = new StubSession("Burst");
        session.Start();
        using var tab = new TerminalTabViewModel(session, dispatcherService: dispatcher);
        tab.MarkCommandStarted("dir /s");
        dispatcher.Drain();

        int runOnUiBeforeBurst = dispatcher.RunOnUiCallCount;
        byte[] chunk = System.Text.Encoding.UTF8.GetBytes("line of output\r\n");

        // Act: send 200 rapid chunks before UI thread drains
        for (int i = 0; i < 200; i++)
        {
            session.EmitData(chunk);
        }

        int dispatchesQueuedForBurst = dispatcher.RunOnUiCallCount - runOnUiBeforeBurst;

        // Assert: both pane and tab pulse dispatches must be coalesced (at most 2 total, not 400)
        Assert.InRange(dispatchesQueuedForBurst, 1, 2);

        // After draining, a subsequent chunk can schedule another pulse cleanly
        dispatcher.Drain();
        int runOnUiAfterDrain = dispatcher.RunOnUiCallCount;
        session.EmitData(chunk);
        Assert.True(dispatcher.RunOnUiCallCount > runOnUiAfterDrain);
    }

    [Collection("HeadlessUI")]
    public class HeadlessFocusAndLifecycleTests
    {
        [Fact]
        public async Task CloseTabFromSwitcher_WhileSwitcherRemainsOpen_DoesNotStealFocusToTerminal()
        {
            await HeadlessTestSession.DispatchAsync(() =>
            {
                var processService = new StubProcessService();
                var persistenceService = new PreloadedPersistenceService(new WorkspaceState([], 0));
                using var vm = new MainViewModel(
                    processService,
                    persistenceService,
                    new StubThemeService(),
                    new LocalizationService("en"),
                    new FontSizeService());

                vm.AddNewTabWithDirectory(@"C:\projekte");
                vm.SelectedTab = vm.Tabs[0];

                var window = new MainWindow { DataContext = vm, Width = 900, Height = 600 };
                window.Show();
                Dispatcher.UIThread.RunJobs();

                try
                {
                    // Open Tab Switcher overlay and focus a non-terminal control (e.g. TabSwitcherListBox)
                    vm.ShowTabSwitcher(forward: false, isKeyboardTriggered: false);
                    Dispatcher.UIThread.RunJobs();

                    var listBox = window.FindControl<Views.Dialogs.TabSwitcherOverlayView>("TabSwitcherOverlay")
                        ?.FindControl<ListBox>("TabSwitcherListBox");
                    Assert.NotNull(listBox);
                    listBox!.Focus();
                    Dispatcher.UIThread.RunJobs();

                    // Close the currently selected tab from the switcher while switcher stays open
                    vm.CloseTabFromSwitcher(vm.Tabs[0]);
                    Dispatcher.UIThread.RunJobs();

                    var activeTerminal = window.GetActiveTerminalControl();
                    Assert.True(vm.IsTabSwitcherOpen);
                    Assert.False(activeTerminal?.IsFocused ?? false);
                }
                finally
                {
                    window.Close();
                    Dispatcher.UIThread.RunJobs();
                }
            });
        }

        [Fact]
        public async Task WireSingleInstance_UnsubscribesOnWindowClose_AndIgnoresLateRequestsAfterDispose()
        {
            await HeadlessTestSession.DispatchAsync(() =>
            {
                var singleInstance = new StubSingleInstanceService();
                var previous = App.SingleInstance;
                App.SingleInstance = singleInstance;

                var processService = new StubProcessService();
                var persistenceService = new PreloadedPersistenceService(new WorkspaceState([], 0));
                using var vm = new MainViewModel(
                    processService,
                    persistenceService,
                    new StubThemeService(),
                    new LocalizationService("en"),
                    new FontSizeService());

                var window = new MainWindow { DataContext = vm, Width = 800, Height = 500 };

                try
                {
                    var wireMethod = typeof(App).GetMethod(
                        "WireSingleInstance",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    Assert.NotNull(wireMethod);
                    wireMethod!.Invoke(null, [window, vm]);

                    Assert.Equal(1, singleInstance.SubscriberCount);

                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    window.Close();
                    Dispatcher.UIThread.RunJobs();

                    Assert.Equal(0, singleInstance.SubscriberCount);

                    int sessionsAfterClose = processService.CreatedSessions.Count;
                    singleInstance.RaiseDirectoryOpenRequested(@"C:\projekte");
                    Dispatcher.UIThread.RunJobs();

                    Assert.Equal(sessionsAfterClose, processService.CreatedSessions.Count);
                }
                finally
                {
                    App.SingleInstance = previous;
                }
            });
        }

        [Fact]
        public void WindowsToastNotificationService_BuildToastInvocation_FormatsSubMinuteDurationProperly()
        {
            var (encodedScript, _) = WindowsToastNotificationService.BuildToastInvocation(
                "Tab",
                "echo hi",
                TimeSpan.FromSeconds(12.34),
                0);

            var decoded = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(encodedScript));
            var matches = System.Text.RegularExpressions.Regex.Matches(decoded, @"FromBase64String\('([^']+)'\)");
            Assert.True(matches.Count >= 2);
            var body = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(matches[1].Groups[1].Value));
            Assert.Contains("12.3s", body);
            Assert.DoesNotContain("12.1s", body);
        }

        [Fact]
        public void AnsiStreamProcessor_FindIncompleteEscapeSequenceIndex_RetainsUnclosedOscBeforeCompleteCsi()
        {
            const string input = "\x1b]0;title\x1b[31m";

            int index = AnsiStreamProcessor.FindIncompleteEscapeSequenceIndex(input);

            Assert.Equal(0, index);
        }

        [Fact]
        public void ShellSession_BuildWslCommandLine_InsertsSeparatorWhenExtraArgsLackLeadingSpace()
        {
            var commandLine = ShellSession.BuildWslCommandLine("wsl.exe", "/home/user", "--exec bash");

            Assert.Equal("\"wsl.exe\" --cd \"/home/user\" --exec bash", commandLine);
        }
    }
}
