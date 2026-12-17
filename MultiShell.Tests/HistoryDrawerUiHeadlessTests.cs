using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views.Dialogs;
using Xunit;

namespace MultiShell.Tests;

[CollectionDefinition("HeadlessUI", DisableParallelization = true)]
public class HeadlessUiTestCollection { }

[Collection("HeadlessUI")]
public class HistoryDrawerUiHeadlessTests
{
    [Fact]
    public async Task HistoryDrawerView_WhenOpenedWithExistingSearchText_SelectsAllText()
    {
        await HeadlessTestSession.DispatchAsync(() =>
        {
            // Arrange
            var view = new HistoryDrawerView();
            var searchBox = view.FindControl<TextBox>("CommandHistorySearchBox");
            Assert.NotNull(searchBox);

            searchBox.Text = "docker ps";

            // Act - Show drawer which focuses and selects text
            view.ShowHistoryDrawer();

            // Process dispatcher queue (both Input and Loaded priority)
            Dispatcher.UIThread.RunJobs();

            // Assert
            Assert.Equal("docker ps", searchBox.Text);
            Assert.Equal(0, searchBox.SelectionStart);
            Assert.Equal(searchBox.Text!.Length, searchBox.SelectionEnd);
        });
    }

    [Fact]
    public async Task HistoryDrawerView_WhenViewModelRequestsFocusAndSelect_SelectsAllText()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            // Arrange
            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            using var mainVm = new MainViewModel(processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService());
            await mainVm.InitializeWorkspaceAsync();

            var tab = mainVm.SelectedTab;
            Assert.NotNull(tab);
            tab.CommandFilterQuery = "git status";

            var view = new HistoryDrawerView
            {
                DataContext = mainVm
            };
            view.ShowHistoryDrawer();
            Dispatcher.UIThread.RunJobs();

            // Act - trigger from ViewModel intent
            tab.RequestFocusAndSelectHistorySearch();
            Dispatcher.UIThread.RunJobs();

            // Assert
            var searchBox = view.FindControl<TextBox>("CommandHistorySearchBox");
            Assert.NotNull(searchBox);
            Assert.Equal("git status", searchBox.Text);
            Assert.Equal(0, searchBox.SelectionStart);
            Assert.Equal(searchBox.Text!.Length, searchBox.SelectionEnd);
        });
    }

    [Fact]
    public async Task HistoryDrawerView_WhenSwitchingTabsRepeatedly_DoesNotAccumulatePropertyChangedHandlers()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            // Arrange
            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            using var mainVm = new MainViewModel(processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService());
            await mainVm.InitializeWorkspaceAsync();
            mainVm.AddNewTab();

            var view = new HistoryDrawerView { DataContext = mainVm };
            var baseline = CountPropertyChangedHandlers(mainVm);

            // Act
            for (var i = 0; i < 10; i++)
            {
                mainVm.SelectedTab = mainVm.Tabs[i % 2];
            }

            // Assert
            Assert.Equal(baseline, CountPropertyChangedHandlers(mainVm));
            GC.KeepAlive(view);
        });
    }

    private static int CountPropertyChangedHandlers(MainViewModel vm)
    {
        var field = typeof(CommunityToolkit.Mvvm.ComponentModel.ObservableObject)
            .GetField("PropertyChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(field);
        var handler = (System.ComponentModel.PropertyChangedEventHandler?)field.GetValue(vm);
        return handler?.GetInvocationList().Length ?? 0;
    }

    [Fact]
    public async Task HistoryDrawerView_WhenArrowKeyNavigates_ClearsSearchBoxSelection()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            // Arrange
            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            using var mainVm = new MainViewModel(processService, persistenceService, new ThemeService(), new LocalizationService(), new FontSizeService());
            await mainVm.InitializeWorkspaceAsync();

            var tab = mainVm.SelectedTab;
            Assert.NotNull(tab);
            tab.CommandHistory.Add("cmd1");
            tab.CommandHistory.Add("cmd2");
            tab.FilteredCommandHistory.Add("cmd1");
            tab.FilteredCommandHistory.Add("cmd2");

            var view = new HistoryDrawerView
            {
                DataContext = mainVm
            };

            var searchBox = view.FindControl<TextBox>("CommandHistorySearchBox");
            Assert.NotNull(searchBox);
            searchBox.Text = "cmd";

            view.ShowHistoryDrawer();
            Dispatcher.UIThread.RunJobs();

            // Initially selected
            Assert.Equal(0, searchBox.SelectionStart);
            Assert.Equal(searchBox.Text!.Length, searchBox.SelectionEnd);

            // Act - Press Down key to navigate list
            var keyEventArgs = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Down
            };
            view.HandleKeyDown(keyEventArgs);
            Dispatcher.UIThread.RunJobs();

            // Assert: selection is cleared, caret is at end
            Assert.Equal(searchBox.CaretIndex, searchBox.SelectionStart);
            Assert.Equal(searchBox.CaretIndex, searchBox.SelectionEnd);
        });
    }

    [Fact]
    public void TerminalTabViewModel_RequestFocusAndSelectHistorySearch_InvokesEvent()
    {
        // Arrange
        var session = new MockShellSession();
        var tab = new TerminalTabViewModel(session);
        var eventRaised = false;
        tab.FocusAndSelectHistorySearchRequested += () => eventRaised = true;

        // Act
        tab.RequestFocusAndSelectHistorySearch();

        // Assert
        Assert.True(eventRaised);
    }

    [Fact]
    public async Task HistoryDrawerView_WhenOpeningDirectoryTab_PrunesNonExistentDirectories()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            // Arrange
            var dirService = new DirectoryHistoryService();
            var existingDir = System.AppContext.BaseDirectory;
            var fakeDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));

            dirService.RecordDirectory(existingDir);
            dirService.RecordDirectory(fakeDir);

            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            using var mainVm = new MainViewModel(
                processService,
                persistenceService,
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService(),
                directoryHistoryService: dirService);

            await mainVm.InitializeWorkspaceAsync();

            var tab = mainVm.SelectedTab;
            Assert.NotNull(tab);

            var view = new HistoryDrawerView
            {
                DataContext = mainVm
            };

            // Before opening directory tab, fake directory exists in service and tab
            Assert.Contains(fakeDir, dirService.GetHistory());
            Assert.Contains(fakeDir, tab.DirectoryHistory);

            // Act: Open directory drawer (index 1 = Pfade)
            view.OpenOrToggleHistoryDrawer(1);
            Dispatcher.UIThread.RunJobs();

            // Assert: fakeDir was pruned on opening, existingDir remains
            Assert.DoesNotContain(fakeDir, dirService.GetHistory());
            Assert.DoesNotContain(fakeDir, tab.DirectoryHistory);
            Assert.Contains(DirectoryHistoryService.NormalizePath(existingDir), tab.DirectoryHistory);
        });
    }

    [Fact]
    public async Task HistoryDrawerView_PointerPressedOnNonItemVisual_DoesNotSwallowScrollBarInput()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            using var mainVm = new MainViewModel(
                processService,
                persistenceService,
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService());
            await mainVm.InitializeWorkspaceAsync();

            var view = new HistoryDrawerView { DataContext = mainVm };
            var listBox = view.FindControl<Avalonia.Controls.ListBox>("CommandHistoryListBox")!;
            var handler = typeof(HistoryDrawerView).GetMethod(
                "OnHistoryListBoxPointerPressed",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

            var scrollBarVisual = new Avalonia.Controls.Primitives.ScrollBar();
            var pointer = new Avalonia.Input.Pointer(1, Avalonia.Input.PointerType.Mouse, true);
            var point = new Avalonia.Input.PointerPoint(
                pointer,
                new Avalonia.Point(5, 5),
                new Avalonia.Input.PointerPointProperties(Avalonia.Input.RawInputModifiers.LeftMouseButton, Avalonia.Input.PointerUpdateKind.LeftButtonPressed));
            var args = new Avalonia.Input.PointerPressedEventArgs(
                listBox,
                pointer,
                listBox,
                new Avalonia.Point(5, 5),
                0,
                point.Properties,
                Avalonia.Input.KeyModifiers.None)
            {
                Source = scrollBarVisual
            };

            handler.Invoke(view, new object[] { listBox, args });
            Assert.False(args.Handled);
        });
    }

    [Fact]
    public async Task HistoryDrawerView_WhenSwitchingToGlobalTab_PrunesNonExistentDirectories()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            // Arrange
            var dirService = new DirectoryHistoryService();
            var existingDir = System.AppContext.BaseDirectory;
            var fakeDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), System.Guid.NewGuid().ToString("N"));

            dirService.RecordDirectory(existingDir);
            dirService.RecordDirectory(fakeDir);

            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            using var mainVm = new MainViewModel(
                processService,
                persistenceService,
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService(),
                directoryHistoryService: dirService);

            await mainVm.InitializeWorkspaceAsync();

            var tab = mainVm.SelectedTab;
            Assert.NotNull(tab);

            var view = new HistoryDrawerView
            {
                DataContext = mainVm
            };

            // Open Command tab first (index 0)
            view.OpenOrToggleHistoryDrawer(0);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(fakeDir, dirService.GetHistory());

            // Act: Switch to Global tab (index 2)
            view.OpenOrToggleHistoryDrawer(2);
            Dispatcher.UIThread.RunJobs();

            // Assert: fakeDir was pruned when switching to global tab
            Assert.DoesNotContain(fakeDir, dirService.GetHistory());
            Assert.DoesNotContain(fakeDir, tab.DirectoryHistory);
        });
    }

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    [InlineData("fr")]
    [InlineData("es")]
    [InlineData("it")]
    [InlineData("pt")]
    public async Task HistoryDrawerView_HintText_DoesNotOverlapCloseButton_AcrossAllLanguages(string langCode)
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var processService = new MockShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            var loc = new LocalizationService(langCode, isUserSelection: true);
            using var mainVm = new MainViewModel(
                processService,
                persistenceService,
                new ThemeService(),
                loc,
                new FontSizeService());

            await mainVm.InitializeWorkspaceAsync();

            var view = new HistoryDrawerView
            {
                DataContext = mainVm
            };

            var window = new Window
            {
                Width = 900,
                Height = 700,
                Content = view
            };

            view.OpenOrToggleHistoryDrawer(0);
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var closeButton = view.FindControl<Button>("CloseHistoryButton");
            var hintText = view.FindControl<TextBlock>("DrawerHintTextBlock");

            Assert.NotNull(closeButton);
            Assert.NotNull(hintText);
            Assert.Equal(Avalonia.Media.TextWrapping.Wrap, hintText.TextWrapping);

            var closeOrigin = closeButton.TranslatePoint(new Point(0, 0), window);
            var hintOrigin = hintText.TranslatePoint(new Point(0, 0), window);

            Assert.NotNull(closeOrigin);
            Assert.NotNull(hintOrigin);

            var closeRect = new Rect(closeOrigin.Value, closeButton.Bounds.Size);
            var hintRect = new Rect(hintOrigin.Value, hintText.Bounds.Size);

            Assert.False(closeRect.Intersects(hintRect),
                $"Drawer hint text ({hintRect}) overlapped close button ({closeRect}) for language '{langCode}'.");

            window.Close();
        });
    }

    private sealed class RecordingShellSession : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title { get; } = "Test";
        public string? WorkingDirectory { get; set; } = @"C:\Test";
        public ShellType ShellType => ShellType.PowerShell;
        public bool IsRunning { get; set; } = true;
        public System.Collections.Generic.List<byte[]> SentInputs { get; } = new();

#pragma warning disable CS0067
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<int>? Exited;
        public event Action<string>? WorkingDirectoryChanged;
        public event Action<string>? CommandExecuted;
        public event Action<int>? CommandCompleted;
#pragma warning restore CS0067

        public void Start() { }
        public void Send(byte[] input) => SentInputs.Add(input);
        public void Resize(int cols, int rows) { }
        public void Dispose() { }
    }

    private sealed class RecordingShellProcessService : IShellProcessService
    {
        public System.Collections.Generic.List<RecordingShellSession> Sessions { get; } = new();

        public IShellSession CreateSession(string title, string? workingDirectory = null, ShellType shellType = ShellType.PowerShell, string? customExecutable = null, string? customArguments = null)
        {
            var s = new RecordingShellSession { WorkingDirectory = workingDirectory };
            Sessions.Add(s);
            return s;
        }
    }

    [Fact]
    public async Task HistoryDrawerView_EnterWithNonMatchingFilter_DoesNotExecuteUnrelatedCommand()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            var processService = new RecordingShellProcessService();
            var persistenceService = new MockTabStatePersistenceService();
            var pathHistory = new PathCommandHistoryService();
            pathHistory.RecordCommand(@"C:\Test", "echo dangerous");

            using var mainVm = new MainViewModel(
                processService,
                persistenceService,
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                pathCommandHistoryService: pathHistory);
            await mainVm.InitializeWorkspaceAsync();

            var tab = mainVm.SelectedTab!;
            Assert.Single(tab.CommandHistory);

            var view = new HistoryDrawerView { DataContext = mainVm };
            view.OpenOrToggleHistoryDrawer(0);
            Dispatcher.UIThread.RunJobs();

            tab.CommandFilterQuery = "nonexistent_filter_xyz";
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(tab.FilteredCommandHistory);

            var enterArgs = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Enter
            };
            view.HandleKeyDown(enterArgs);
            Dispatcher.UIThread.RunJobs();

            Assert.All(processService.Sessions, s => Assert.Empty(s.SentInputs));
        });
    }

    private class MockShellProcessService : IShellProcessService
    {
        public IShellSession CreateSession(string title, string? workingDirectory = null, ShellType shellType = ShellType.PowerShell, string? customExecutable = null, string? customArguments = null)
            => new MockShellSession { WorkingDirectory = workingDirectory };
    }

    private class MockTabStatePersistenceService : ITabStatePersistenceService
    {
        public Task SaveStateAsync(Models.WorkspaceState state, System.Threading.CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<Models.WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default) => Task.FromResult<Models.WorkspaceState?>(null);
    }

    private class MockShellSession : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title { get; } = "Test";
        public string? WorkingDirectory { get; set; } = @"C:\Test";
        public ShellType ShellType => ShellType.PowerShell;
        public bool IsRunning { get; set; } = true;

        public event Action<ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
        public event Action<int>? Exited { add { } remove { } }
        public event Action<string>? WorkingDirectoryChanged { add { } remove { } }
        public event Action<string>? CommandExecuted { add { } remove { } }
        public event Action<int>? CommandCompleted { add { } remove { } }

        public void Start() { }
        public void Send(byte[] input) { }
        public void Resize(int cols, int rows) { }
        public void Dispose() { }
    }
}
