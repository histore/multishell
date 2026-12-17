using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views;
using MultiShell.Views.Dialogs;
using Xunit;

namespace MultiShell.Tests;

[Collection("HeadlessUI")]
public class ViewLifecycleLeakTests
{
    private sealed class StubSession : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title => "Stub";
        public string? WorkingDirectory => @"C:\";
        public ShellType ShellType => ShellType.PowerShell;
        public bool IsRunning { get; private set; } = true;

#pragma warning disable CS0067
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<int>? Exited;
        public event Action<string>? WorkingDirectoryChanged;
        public event Action<string>? CommandExecuted;
        public event Action<int>? CommandCompleted;
#pragma warning restore CS0067

        public void Start() => IsRunning = true;
        public void Send(byte[] input) { }
        public void Resize(int cols, int rows) { }
        public void Dispose() => IsRunning = false;
    }

    [Fact]
    public async Task SplitPaneContainerControl_RebuildAndDetach_DoesNotLeakSplitHandlersAndReattachesCleanly()
    {
        await HeadlessTestSession.DispatchAsync(() =>
        {
            using var tab = new TerminalTabViewModel(new StubSession());
            var splitPane = tab.SplitPane(tab.ActivePane, PaneSplitDirection.Vertical, new StubSession());

            var container = new SplitPaneContainerControl { DataContext = tab };
            var hostWindow = new Window { Content = container, Width = 800, Height = 500 };
            hostWindow.Show();

            try
            {
                Assert.True(container.IsSubscribedToTabLayout);
                Assert.Equal(1, container.ActiveSplitSubscriptionCount);
                Assert.Equal(2, container.CachedViewCount);

                // Rebuilding repeatedly must replace, not accumulate, SplitRatio subscriptions
                container.RebuildVisualTree();
                container.RebuildVisualTree();
                Assert.Equal(1, container.ActiveSplitSubscriptionCount);

                // Closing a pane must evict its cached view and clear DataContext
                tab.ClosePane(splitPane);
                container.RebuildVisualTree();
                Assert.Equal(0, container.ActiveSplitSubscriptionCount);
                Assert.Equal(1, container.CachedViewCount);

                // Detach from visual tree must clear layout and split subscriptions
                hostWindow.Content = null;
                Assert.False(container.IsSubscribedToTabLayout);
                Assert.Equal(0, container.ActiveSplitSubscriptionCount);

                // Re-attaching must restore LayoutChanged subscription
                hostWindow.Content = container;
                Assert.True(container.IsSubscribedToTabLayout);
            }
            finally
            {
                hostWindow.Close();
            }
        });
    }

    [Fact]
    public async Task HelpModalView_DocumentsAllActiveKeyboardShortcuts()
    {
        await HeadlessTestSession.DispatchAsync(() =>
        {
            var helpView = new HelpModalView();
            var hostWindow = new Window { Content = helpView, Width = 700, Height = 600 };
            hostWindow.Show();

            try
            {
                var texts = helpView.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Select(t => t.Text)
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .ToList();

                Assert.Contains(texts, t => t!.Contains("Ctrl + PgUp / PgDn", StringComparison.Ordinal));
                Assert.Contains(texts, t => t!.Contains("Ctrl + Shift + F3", StringComparison.Ordinal));
                Assert.Contains(texts, t => t!.Contains("F6 / Shift + F6", StringComparison.Ordinal));
                Assert.Contains(texts, t => t!.Contains("Alt +", StringComparison.Ordinal));
                Assert.Contains(texts, t => t!.Contains("Ctrl + Alt +", StringComparison.Ordinal));
            }
            finally
            {
                hostWindow.Close();
            }
        });
    }

    [Theory]
    [InlineData(KeyModifiers.Control)]
    [InlineData(KeyModifiers.Alt)]
    [InlineData(KeyModifiers.Control | KeyModifiers.Shift)]
    public async Task TerminalPaneView_F6WithControlOrAlt_PassesThroughWithoutSwitchingPane(KeyModifiers modifiers)
    {
        await HeadlessTestSession.DispatchAsync(() =>
        {
            using var tab = new TerminalTabViewModel(new StubSession());
            var firstPane = tab.ActivePane;
            var secondPane = tab.SplitPane(firstPane, PaneSplitDirection.Vertical, new StubSession());
            Assert.Same(secondPane, tab.ActivePane);

            var view = new TerminalPaneView { DataContext = secondPane };
            var onKeyDown = typeof(TerminalPaneView).GetMethod("OnTerminalKeyDown", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.NotNull(onKeyDown);

            var modifiedF6 = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.F6,
                KeyModifiers = modifiers
            };
            onKeyDown!.Invoke(view, new object[] { view, modifiedF6 });

            Assert.False(modifiedF6.Handled);
            Assert.Same(secondPane, tab.ActivePane);

            var plainF6 = new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.F6,
                KeyModifiers = KeyModifiers.None
            };
            onKeyDown.Invoke(view, new object[] { view, plainF6 });

            Assert.True(plainF6.Handled);
            Assert.Same(firstPane, tab.ActivePane);
        });
    }

    private sealed class StubProcessService : IShellProcessService
    {
        public IShellSession CreateSession(string title, string? workingDirectory = null, ShellType shellType = ShellType.PowerShell, string? customExecutable = null, string? customArguments = null)
            => new StubSession();
    }

    private sealed class StubPersistenceService : ITabStatePersistenceService
    {
        public System.Threading.Tasks.Task SaveStateAsync(WorkspaceState state, System.Threading.CancellationToken cancellationToken = default) => System.Threading.Tasks.Task.CompletedTask;
        public System.Threading.Tasks.Task<WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default) => System.Threading.Tasks.Task.FromResult<WorkspaceState?>(null);
    }

    [Fact]
    public async Task MainWindow_HelpAndAboutModals_AllowEnterOnOkButtonAndBlockExternalInput()
    {
        await HeadlessTestSession.DispatchAsync(async () =>
        {
            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubPersistenceService(),
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService());
            await vm.InitializeWorkspaceAsync();

            var window = new MainWindow { DataContext = vm };
            window.Show();
            try
            {
                var onWindowKeyDown = typeof(MainWindow).GetMethod("OnWindowKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!;

                // 1. HelpModal: internal button receives Enter; external source is blocked
                window.ShowHelpModal();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var helpModal = window.FindControl<HelpModalView>("HelpModal")!;
                var okHelpBtn = helpModal.FindControl<Button>("OkHelpModalButton")!;
                Assert.True(helpModal.IsVisible);

                var externalHelpArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.A,
                    Source = window
                };
                onWindowKeyDown.Invoke(window, new object[] { window, externalHelpArgs });
                Assert.True(externalHelpArgs.Handled);

                var internalHelpArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Enter,
                    Source = okHelpBtn
                };
                onWindowKeyDown.Invoke(window, new object[] { window, internalHelpArgs });
                Assert.False(internalHelpArgs.Handled);

                window.HideHelpModal();
                Assert.False(helpModal.IsVisible);

                // 2. AboutModal: internal button receives Enter; external source is blocked
                window.ShowAboutModal();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var aboutModal = window.FindControl<AboutModalView>("AboutModal")!;
                var okAboutBtn = aboutModal.FindControl<Button>("OkAboutModalButton")!;
                Assert.True(aboutModal.IsVisible);

                var externalAboutArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.A,
                    Source = window
                };
                onWindowKeyDown.Invoke(window, new object[] { window, externalAboutArgs });
                Assert.True(externalAboutArgs.Handled);

                var internalAboutArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Enter,
                    Source = okAboutBtn
                };
                onWindowKeyDown.Invoke(window, new object[] { window, internalAboutArgs });
                Assert.False(internalAboutArgs.Handled);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
