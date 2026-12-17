using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views;
using Xunit;

namespace MultiShell.Tests;

[Collection("HeadlessUI")]
public class KeybindingServiceTests
{
    private sealed class StubShellSession : IShellSession
    {
        public StubShellSession(ShellType shellType)
        {
            ShellType = shellType;
        }

        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title => ShellType.ToString();
        public string? WorkingDirectory => @"C:\projekte";
        public ShellType ShellType { get; }
        public bool IsRunning { get; private set; } = true;
        public List<byte[]> SentInputs { get; } = [];

#pragma warning disable CS0067
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<int>? Exited;
        public event Action<string>? WorkingDirectoryChanged;
        public event Action<string>? CommandExecuted;
        public event Action<int>? CommandCompleted;
#pragma warning restore CS0067

        public void Start() => IsRunning = true;
        public void Send(byte[] input) => SentInputs.Add(input);
        public void Resize(int cols, int rows) { }
        public void Dispose() => IsRunning = false;
    }

    private sealed class StubProcessService : IShellProcessService
    {
        public IShellSession CreateSession(string title, string? workingDirectory = null, ShellType shellType = ShellType.PowerShell, string? customExecutable = null, string? customArguments = null)
            => new StubShellSession(shellType);
    }

    private sealed class StubPersistenceService : ITabStatePersistenceService
    {
        public System.Threading.Tasks.Task SaveStateAsync(WorkspaceState state, System.Threading.CancellationToken cancellationToken = default)
            => System.Threading.Tasks.Task.CompletedTask;

        public System.Threading.Tasks.Task<WorkspaceState?> LoadStateAsync(System.Threading.CancellationToken cancellationToken = default)
            => System.Threading.Tasks.Task.FromResult<WorkspaceState?>(null);
    }

    private sealed class StubKeybindingPersistenceService : IKeybindingPersistenceService
    {
        public System.Threading.Tasks.Task<KeybindingsConfig?> LoadConfigAsync(System.Threading.CancellationToken cancellationToken = default)
            => System.Threading.Tasks.Task.FromResult<KeybindingsConfig?>(null);

        public System.Threading.Tasks.Task SaveConfigAsync(KeybindingsConfig config, System.Threading.CancellationToken cancellationToken = default)
            => System.Threading.Tasks.Task.CompletedTask;
    }

    [Fact]
    public void BuiltInCatalog_ContainsExpectedActionsWithUniqueIds()
    {
        var service = new KeybindingService();
        var catalog = service.GetActionCatalog();

        Assert.NotEmpty(catalog);
        Assert.Equal(catalog.Count, new HashSet<string>(System.Linq.Enumerable.Select(catalog, a => a.ActionId), StringComparer.OrdinalIgnoreCase).Count);
        Assert.NotNull(service.GetActionDefinition(KeybindingActions.TerminalClearBuffer));
        Assert.NotNull(service.GetActionDefinition(KeybindingActions.TerminalSearchNext));
        Assert.NotNull(service.GetActionDefinition(KeybindingActions.TerminalPaste));
        Assert.NotNull(service.GetActionDefinition(KeybindingActions.PaneNavigateLeft));
    }

    [Fact]
    public void GlobalRebind_MovesShortcutAndFreesOriginalGesture()
    {
        var service = new KeybindingService(new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.TerminalSearch,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("K", Ctrl: true, Shift: true)])
            ]));

        var ctx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);

        // New gesture wins over built-in default (terminal.clearBuffer)
        Assert.Equal(KeybindingActions.TerminalSearch, service.ResolveAction(new KeyGestureSpec("K", Ctrl: true, Shift: true), ctx));
        // Original gesture is now unbound (passthrough to shell)
        Assert.Null(service.ResolveAction(new KeyGestureSpec("F", Ctrl: true, Shift: true), ctx));
    }

    [Fact]
    public void TargetGesturePassthrough_InWsl_PassesThroughCtrlVWhileKeepingAltPasteGestures()
    {
        var service = new KeybindingService(new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.TerminalPaste,
                    KeybindingBehavior.Passthrough,
                    TargetGesture: new KeyGestureSpec("V", Ctrl: true),
                    ShellTypes: [ShellType.WSL])
            ]));

        var wslCtx = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: false);
        var psCtx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);

        Assert.Null(service.ResolveAction(new KeyGestureSpec("V", Ctrl: true), wslCtx));
        Assert.Equal(KeybindingActions.TerminalPaste, service.ResolveAction(new KeyGestureSpec("V", Ctrl: true, Shift: true), wslCtx));
        Assert.Equal(KeybindingActions.TerminalPaste, service.ResolveAction(new KeyGestureSpec("Insert", Shift: true), wslCtx));

        Assert.Equal(KeybindingActions.TerminalPaste, service.ResolveAction(new KeyGestureSpec("V", Ctrl: true), psCtx));
    }

    [Fact]
    public void MultiShellTypeRule_AppliesToAllListedShellTypesAndIgnoresOthers()
    {
        var service = new KeybindingService(new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.PaneSplitRight,
                    KeybindingBehavior.Passthrough,
                    ShellTypes: [ShellType.WSL, ShellType.NuShell])
            ]));

        var wslCtx = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: false);
        var nuCtx = new KeybindingContext(ShellType.NuShell, IsPaneFocused: true, IsAlternateBufferActive: false);
        var psCtx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);
        var cmdCtx = new KeybindingContext(ShellType.CMD, IsPaneFocused: true, IsAlternateBufferActive: false);

        var splitGesture = new KeyGestureSpec("Right", Shift: true, Alt: true);
        Assert.Null(service.ResolveAction(splitGesture, wslCtx));
        Assert.Null(service.ResolveAction(splitGesture, nuCtx));
        Assert.True(service.IsPassthrough(KeybindingActions.PaneSplitRight, wslCtx));
        Assert.True(service.IsPassthrough(KeybindingActions.PaneSplitRight, nuCtx));

        Assert.Equal(KeybindingActions.PaneSplitRight, service.ResolveAction(splitGesture, psCtx));
        Assert.Equal(KeybindingActions.PaneSplitRight, service.ResolveAction(splitGesture, cmdCtx));
    }

    [Fact]
    public void ShellSpecificRule_OverridesGlobalRule()
    {
        var service = new KeybindingService(new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.PaneNavigateLeft,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("H", Ctrl: true, Alt: true)]),
                new KeybindingOverride(
                    KeybindingActions.PaneNavigateLeft,
                    KeybindingBehavior.Passthrough,
                    ShellTypes: [ShellType.WSL])
            ]));

        var psCtx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);
        var wslCtx = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: false);

        Assert.Equal(KeybindingActions.PaneNavigateLeft, service.ResolveAction(new KeyGestureSpec("H", Ctrl: true, Alt: true), psCtx));
        Assert.Null(service.ResolveAction(new KeyGestureSpec("H", Ctrl: true, Alt: true), wslCtx));
        Assert.Null(service.ResolveAction(new KeyGestureSpec("Left", Alt: true), wslCtx));
    }

    [Fact]
    public void OnlyWhenAlternateBuffer_AppliesRuleStrictlyInAlternateBuffer()
    {
        var service = new KeybindingService(new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.TerminalPageUp,
                    KeybindingBehavior.Passthrough,
                    ShellTypes: [ShellType.WSL],
                    OnlyWhenAlternateBuffer: true)
            ]));

        var normalWsl = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: false);
        var altWsl = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: true);

        Assert.Equal(KeybindingActions.TerminalPageUp, service.ResolveAction(new KeyGestureSpec("PageUp"), normalWsl));
        Assert.Null(service.ResolveAction(new KeyGestureSpec("PageUp"), altWsl));
    }

    [Fact]
    public void ApplyConfig_IgnoresUnknownActionIdsAndNormalizesKeyAliases()
    {
        var service = new KeybindingService();
        int changedCount = 0;
        service.KeybindingsChanged += () => changedCount++;

        service.ApplyConfig(new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride("unknown.action", KeybindingBehavior.Passthrough),
                new KeybindingOverride(
                    KeybindingActions.TerminalInsertLineFeed,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("return", Ctrl: true)])
            ]));

        Assert.Equal(1, changedCount);
        Assert.Single(service.GetOverrides());

        var ctx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);
        Assert.Equal(KeybindingActions.TerminalInsertLineFeed, service.ResolveAction(new KeyGestureSpec("Enter", Ctrl: true), ctx));
        Assert.Equal(KeybindingActions.TerminalInsertLineFeed, service.ResolveAction(new KeyGestureSpec("RETURN", Ctrl: true), ctx));
    }

    [Fact]
    public async Task MixedSplitPanes_ResolveOverridesPerActivePaneShellType()
    {
        await HeadlessTestSession.DispatchAsync(() =>
        {
            var keybindingService = new KeybindingService(new KeybindingsConfig(
                Overrides:
                [
                    new KeybindingOverride(
                        KeybindingActions.PaneNavigateLeft,
                        KeybindingBehavior.Passthrough,
                        ShellTypes: [ShellType.WSL])
                ]));

            using var tab = new TerminalTabViewModel(new StubShellSession(ShellType.PowerShell))
            {
                KeybindingService = keybindingService
            };
            var psPane = tab.ActivePane;
            var wslPane = tab.SplitPane(psPane, PaneSplitDirection.Vertical, new StubShellSession(ShellType.WSL));
            Assert.Same(wslPane, tab.ActivePane);

            var onKeyDown = typeof(TerminalPaneView).GetMethod("OnTerminalKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!;

            // Focused WSL pane passes Alt+Left through to ConPTY
            var wslView = new TerminalPaneView { DataContext = wslPane };
            var wslArgs = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left, KeyModifiers = KeyModifiers.Alt };
            onKeyDown.Invoke(wslView, new object[] { wslView, wslArgs });
            Assert.False(wslArgs.Handled);
            Assert.Same(wslPane, tab.ActivePane);

            // Switch focus to PowerShell pane -> Alt+Left navigates back to WSL pane
            tab.SetActivePane(psPane);
            var psView = new TerminalPaneView { DataContext = psPane };
            var psArgs = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left, KeyModifiers = KeyModifiers.Alt };
            onKeyDown.Invoke(psView, new object[] { psView, psArgs });
            Assert.True(psArgs.Handled);
            Assert.Same(wslPane, tab.ActivePane);
        });
    }

    [Fact]
    public async Task MainWindowKeybindingRouting_ProtectsAltGrAndSearchInputTextBox()
    {
        await HeadlessTestSession.DispatchAsync(() =>
        {
            var keybindingService = new KeybindingService(new KeybindingsConfig(
                Overrides:
                [
                    new KeybindingOverride(
                        KeybindingActions.TabNew,
                        KeybindingBehavior.Bind,
                        Gestures: [new KeyGestureSpec("Q", Ctrl: true, Alt: true)]),
                    new KeybindingOverride(
                        KeybindingActions.DrawerActions,
                        KeybindingBehavior.Bind,
                        Gestures: [new KeyGestureSpec("A")])
                ]));

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubPersistenceService(),
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService(),
                keybindingService: keybindingService,
                keybindingPersistenceService: new StubKeybindingPersistenceService());
            var initialTabCount = vm.Tabs.Count;

            var window = new MainWindow { DataContext = vm };
            var onWindowKeyDown = typeof(MainWindow).GetMethod("OnWindowKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!;

            try
            {
                // AltGr+Q ('@') must never be intercepted by Ctrl+Alt+Q tab.new binding
                var altGrArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Q,
                    KeyModifiers = KeyModifiers.Control | KeyModifiers.Alt,
                    KeySymbol = "@"
                };
                onWindowKeyDown.Invoke(window, new object[] { window, altGrArgs });
                Assert.False(altGrArgs.Handled);
                Assert.Equal(initialTabCount, vm.Tabs.Count);

                // Non-AltGr Ctrl+Alt+Q (no printable KeySymbol) executes the rebound tab.new action
                var reboundArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.Q,
                    KeyModifiers = KeyModifiers.Control | KeyModifiers.Alt
                };
                onWindowKeyDown.Invoke(window, new object[] { window, reboundArgs });
                Assert.True(reboundArgs.Handled);
                Assert.Equal(initialTabCount + 1, vm.Tabs.Count);

                // Single-key global override ('A') inside a TextBox must not hijack typing
                var textBox = new TextBox();
                var textBoxArgs = new KeyEventArgs
                {
                    RoutedEvent = InputElement.KeyDownEvent,
                    Key = Key.A,
                    KeyModifiers = KeyModifiers.None,
                    Source = textBox
                };
                onWindowKeyDown.Invoke(window, new object[] { window, textBoxArgs });
                Assert.False(textBoxArgs.Handled);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ResolveAction_PartialShellOverrideWithTargetGesture_DoesNotPromoteLeftoverDefaultOverGlobalOverride()
    {
        var service = new KeybindingService(new KeybindingsConfig(
            Overrides:
            [
                // Action A (PaneSplitRight) defaults: [Alt+Shift+Right, Alt+Shift+V]
                // Partial Shell override replaces only Alt+Shift+Right -> Alt+Shift+V remains BuiltInDefault
                new KeybindingOverride(
                    KeybindingActions.PaneSplitRight,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("B", Ctrl: true, Shift: true)],
                    TargetGesture: new KeyGestureSpec("Right", Shift: true, Alt: true),
                    ShellTypes: [ShellType.WSL]),
                // Action B (DrawerActions) explicitly binds Alt+Shift+V globally
                new KeybindingOverride(
                    KeybindingActions.DrawerActions,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("V", Shift: true, Alt: true)])
            ]));

        var wslCtx = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: false);
        Assert.Equal(KeybindingActions.DrawerActions, service.ResolveAction(new KeyGestureSpec("V", Shift: true, Alt: true), wslCtx));
        Assert.Equal(KeybindingActions.PaneSplitRight, service.ResolveAction(new KeyGestureSpec("B", Ctrl: true, Shift: true), wslCtx));
    }

    [Fact]
    public void KeyGestureFormatter_HandlesLowercaseKeyNamesConsistently()
    {
        Assert.Equal("Ctrl + PgUp", KeyGestureFormatter.FormatGesture(new KeyGestureSpec("pageup", Ctrl: true)));
        Assert.Equal("Ctrl + +", KeyGestureFormatter.FormatGesture(new KeyGestureSpec("oemplus", Ctrl: true)));
    }
}
