using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using MultiShell.Views;
using MultiShell.Views.Controls;
using MultiShell.Views.Dialogs;
using Xunit;

namespace MultiShell.Tests;

[Collection("HeadlessUI")]
public class KeybindingEditorUiTests
{
    private sealed class StubShellSession(ShellType shellType) : IShellSession
    {
        public Guid SessionId { get; } = Guid.NewGuid();
        public string Title => shellType.ToString();
        public string? WorkingDirectory => @"C:\projekte";
        public ShellType ShellType => shellType;
        public bool IsRunning => true;

#pragma warning disable CS0067
        public event Action<ReadOnlyMemory<byte>>? DataReceived;
        public event Action<int>? Exited;
        public event Action<string>? WorkingDirectoryChanged;
        public event Action<string>? CommandExecuted;
        public event Action<int>? CommandCompleted;
#pragma warning restore CS0067

        public void Start() { }
        public void Send(byte[] input) { }
        public void Resize(int cols, int rows) { }
        public void Dispose() { }
    }

    private sealed class StubProcessService : IShellProcessService
    {
        public IShellSession CreateSession(string title, string? workingDirectory = null, ShellType shellType = ShellType.PowerShell, string? customExecutable = null, string? customArguments = null)
            => new StubShellSession(shellType);
    }

    private sealed class StubWorkspacePersistenceService : ITabStatePersistenceService
    {
        public Task SaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<WorkspaceState?> LoadStateAsync(CancellationToken cancellationToken = default) => Task.FromResult<WorkspaceState?>(null);
    }

    [Fact]
    public async Task KeybindingEditor_GlobalRebind_UpdatesDynamicHelpAndPersistsConfig()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_kb_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            Assert.True(vm.IsKeybindingsModalOpen);
            Assert.NotEmpty(vm.FilteredKeybindingActions);

            var helpRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.WindowHelp);
            vm.StartCaptureKeybinding(helpRow);
            Assert.True(vm.IsCapturingKeybinding);

            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("F10", Ctrl: true, Shift: true));
            Assert.False(vm.IsCapturingKeybinding);
            Assert.False(vm.HasPendingKeybindingConflict);
            Assert.Equal("Ctrl+Shift+F10", vm.ShortcutWindowHelp);
            Assert.Equal("Ctrl + Shift + F10", vm.HelpShortcutHelp);

            var reloaded = await kbPersistence.LoadConfigAsync();
            Assert.NotNull(reloaded);
            Assert.Contains(reloaded!.Overrides!, ov =>
                ov.ActionId == KeybindingActions.WindowHelp &&
                ov.Gestures != null &&
                ov.Gestures.Contains(new KeyGestureSpec("F10", Ctrl: true, Shift: true)));
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_ConflictAndOverwrite_DisplacesExistingActionInSameScope()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_conflict_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_conflict_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("de"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            var actionsRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions);
            vm.StartCaptureKeybinding(actionsRow);

            // Ctrl+Shift+K collides with built-in terminal.clearBuffer
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("K", Ctrl: true, Shift: true));
            Assert.True(vm.HasPendingKeybindingConflict);
            Assert.NotEmpty(vm.PendingConflictMessage);

            await vm.ConfirmOverwriteConflictAsync();
            Assert.False(vm.HasPendingKeybindingConflict);

            var ctx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);
            Assert.Equal(KeybindingActions.DrawerActions, vm.KeybindingService.ResolveAction(new KeyGestureSpec("K", Ctrl: true, Shift: true), ctx));
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_ShellPassthrough_UpdatesDynamicHelpToLocalizedPassthrough()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_pt_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_pt_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("de"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.AddNewTabWithShell(ShellType.WSL);
            vm.OpenKeybindingsModal();
            vm.SelectShellTypesScope();
            vm.IsScopePowerShell = false;
            vm.IsScopeWSL = true;

            var navLeftRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            await vm.SetActionPassthroughAsync(navLeftRow);

            var updatedRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            Assert.True(updatedRow.IsPassthrough);
            Assert.Equal("Durchgereicht", updatedRow.EffectiveGestureText);

            var ctxWsl = new KeybindingContext(ShellType.WSL, IsPaneFocused: true, IsAlternateBufferActive: false);
            Assert.Null(vm.KeybindingService.ResolveAction(new KeyGestureSpec("Left", Alt: true), ctxWsl));
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingsModalView_And_SettingsMenuButton_RenderDynamicBindingsInHeadlessUi()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_ui_kb_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_ui_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            await HeadlessTestSession.DispatchAsync(() =>
            {
                using var vm = new MainViewModel(
                    new StubProcessService(),
                    new StubWorkspacePersistenceService(),
                    new ThemeService(),
                    new LocalizationService("en"),
                    new FontSizeService(),
                    terminalProfileService: profileService,
                    keybindingService: keybindingService,
                    keybindingPersistenceService: kbPersistence);

                var modal = new KeybindingsModalView { DataContext = vm };
                var settingsBtn = new SettingsMenuButton { DataContext = vm };
                var host = new Window
                {
                    Content = new StackPanel { Children = { settingsBtn, modal } },
                    Width = 900,
                    Height = 700
                };
                host.Show();

                try
                {
                    vm.OpenKeybindingsModal();
                    var helpRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.WindowHelp);
                    vm.StartCaptureKeybinding(helpRow);

                    var onModalKeyDown = typeof(KeybindingsModalView).GetMethod("OnModalKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!;

                    // Escape cancels capture mode
                    var escArgs = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, KeyModifiers = KeyModifiers.None };
                    onModalKeyDown.Invoke(modal, new object[] { modal, escArgs });
                    Assert.True(escArgs.Handled);
                    Assert.False(vm.IsCapturingKeybinding);

                    Assert.NotNull(settingsBtn.FindControl<Button>("SettingsKeybindingsMenuItem"));
                    Assert.Equal("Ctrl+Shift+F1", vm.ShortcutWindowHelp);
                }
                finally
                {
                    host.Close();
                }
            });
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task MainWindowTunnel_AllowsCapturingFormerWindowGesturesAndCtrlEscape_WhileProtectingTextBoxEditing()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_tunnel_kb_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_tunnel_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            await HeadlessTestSession.DispatchAsync(() =>
            {
                using var vm = new MainViewModel(
                    new StubProcessService(),
                    new StubWorkspacePersistenceService(),
                    new ThemeService(),
                    new LocalizationService("en"),
                    new FontSizeService(),
                    terminalProfileService: profileService,
                    keybindingService: keybindingService,
                    keybindingPersistenceService: kbPersistence);

                var window = new MainWindow { DataContext = vm };
                window.Show();

                try
                {
                    vm.OpenKeybindingsModal();
                    var modal = window.FindControl<KeybindingsModalView>("KeybindingsModal")!;
                    var helpRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.WindowHelp);

                    // 1. Former static Window.KeyBinding gesture (F6) must reach modal capture via Tunnel routing
                    vm.StartCaptureKeybinding(helpRow);
                    var f6Args = new KeyEventArgs
                    {
                        RoutedEvent = InputElement.KeyDownEvent,
                        Key = Key.F6,
                        KeyModifiers = KeyModifiers.None,
                        Source = modal
                    };
                    modal.RaiseEvent(f6Args);
                    Assert.True(f6Args.Handled);
                    Assert.False(vm.IsCapturingKeybinding);
                    Assert.True(vm.HasPendingKeybindingConflict);

                    vm.CancelPendingConflict();

                    // 2. Modified Escape (Ctrl+Escape) must be captured rather than cancelling capture
                    vm.StartCaptureKeybinding(helpRow);
                    var ctrlEscArgs = new KeyEventArgs
                    {
                        RoutedEvent = InputElement.KeyDownEvent,
                        Key = Key.Escape,
                        KeyModifiers = KeyModifiers.Control,
                        Source = modal
                    };
                    modal.RaiseEvent(ctrlEscArgs);
                    Assert.True(ctrlEscArgs.Handled);
                    Assert.False(vm.IsCapturingKeybinding);
                    Assert.Equal("Ctrl+Escape", vm.ShortcutWindowHelp);

                    // 3. Rebinding Window action to Ctrl+A must not hijack standard TextBox editing
                    vm.CloseKeybindingsModal();
                    keybindingService.ApplyConfig(new KeybindingsConfig(
                        Overrides:
                        [
                            new KeybindingOverride(
                                KeybindingActions.WindowHelp,
                                KeybindingBehavior.Bind,
                                Gestures: [new KeyGestureSpec("A", Ctrl: true)])
                        ]));

                    var textBox = new TextBox();
                    var onWindowKeyDown = typeof(MainWindow).GetMethod("OnWindowKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!;
                    var ctrlAArgs = new KeyEventArgs
                    {
                        RoutedEvent = InputElement.KeyDownEvent,
                        Key = Key.A,
                        KeyModifiers = KeyModifiers.Control,
                        Source = textBox
                    };
                    onWindowKeyDown.Invoke(window, new object[] { window, ctrlAArgs });
                    Assert.False(ctrlAArgs.Handled);
                }
                finally
                {
                    window.Close();
                }
            });
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_MultiShellPartialReset_AltBufferFilter_And_ConflictDisplaceWorkConsistently()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_reset_kb_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_reset_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            // Default Copy/Paste help summary must not hide Ctrl+V / Ctrl+Shift+C
            Assert.Contains("Ctrl + Shift + C", vm.HelpShortcutCopyPaste);
            Assert.Contains("Ctrl + V", vm.HelpShortcutCopyPaste);

            // 1. Multi-shell [WSL, NuShell] override partially reset from [WSL] view preserves [NuShell]
            vm.OpenKeybindingsModal();
            vm.SelectShellTypesScope();
            vm.IsScopePowerShell = false;
            vm.IsScopeWSL = true;
            vm.IsScopeNuShell = true;

            var navLeft = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            await vm.SetActionPassthroughAsync(navLeft);

            vm.IsScopeNuShell = false; // Now only WSL is selected
            var navLeftWsl = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            Assert.True(navLeftWsl.IsCustomized);

            await vm.ResetActionOverrideAsync(navLeftWsl);
            navLeftWsl = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            Assert.False(navLeftWsl.IsCustomized);
            Assert.False(vm.KeybindingService.IsPassthrough(KeybindingActions.PaneNavigateLeft, new KeybindingContext(ShellType.WSL, true, false)));
            Assert.True(vm.KeybindingService.IsPassthrough(KeybindingActions.PaneNavigateLeft, new KeybindingContext(ShellType.NuShell, true, false)));

            // 2. AltBuffer-only override is only marked customized when OnlyWhenAlternateBuffer is enabled
            vm.OnlyWhenAlternateBuffer = true;
            var pageUpRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.TerminalPageUp);
            await vm.SetActionPassthroughAsync(pageUpRow);
            Assert.True(vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.TerminalPageUp).IsCustomized);

            vm.OnlyWhenAlternateBuffer = false;
            Assert.False(vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.TerminalPageUp).IsCustomized);

            // 3. Overwriting a user-bound action in the same scope cleanly displaces the previous Bind override
            vm.SelectGlobalScope();
            var tabNewRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.TabNew);
            vm.StartCaptureKeybinding(tabNewRow);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("Y", Ctrl: true, Shift: true));

            var actionsRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions);
            vm.StartCaptureKeybinding(actionsRow);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("Y", Ctrl: true, Shift: true));
            Assert.True(vm.HasPendingKeybindingConflict);

            await vm.ConfirmOverwriteConflictAsync();
            var overrides = vm.KeybindingService.GetOverrides();
            Assert.DoesNotContain(overrides, ov => ov.ActionId == KeybindingActions.TabNew && ov.Behavior == KeybindingBehavior.Bind);
            Assert.Contains(overrides, ov => ov.ActionId == KeybindingActions.TabNew && ov.Behavior == KeybindingBehavior.Passthrough);
            Assert.Equal(
                KeybindingActions.DrawerActions,
                vm.KeybindingService.ResolveAction(new KeyGestureSpec("Y", Ctrl: true, Shift: true), new KeybindingContext(ShellType.PowerShell, true, false)));
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_GlobalPassthroughViewedInShellScope_IsNotResettableAndShowsGlobalBadge()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_global_pt_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_global_pt_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            var navLeftGlobal = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            await vm.SetActionPassthroughAsync(navLeftGlobal);

            vm.SelectShellTypesScope();
            vm.IsScopePowerShell = false;
            vm.IsScopeWSL = true;

            var navLeftWsl = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            Assert.True(navLeftWsl.IsPassthrough);
            Assert.False(navLeftWsl.IsCustomized);
            Assert.Equal("Global", navLeftWsl.ScopeBadgeText);

            vm.ShowOnlyModifiedKeybindings = true;
            Assert.Contains(vm.FilteredKeybindingActions, r => r.ActionId == KeybindingActions.PaneNavigateLeft);
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_OverlappingMultiShellOverrides_SplitsSubsetWithoutStaleDuplicates()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_multishell_upsert_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_multishell_upsert_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            vm.SelectShellTypesScope();
            vm.IsScopePowerShell = false;
            vm.IsScopeWSL = true;
            vm.IsScopeNuShell = true;

            var navLeft = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            vm.StartCaptureKeybinding(navLeft);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("H", Ctrl: true, Alt: true));

            // Narrow to [WSL] only and rebind to Ctrl+Alt+J -> [WSL, NuShell] must shrink to [NuShell]
            vm.IsScopeNuShell = false;
            navLeft = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            vm.StartCaptureKeybinding(navLeft);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("J", Ctrl: true, Alt: true));

            var overrides = vm.KeybindingService.GetOverrides();
            Assert.Equal(2, overrides.Count);
            Assert.Contains(overrides, ov => ov.ShellTypes != null && ov.ShellTypes.SequenceEqual([ShellType.NuShell]) && ov.Gestures!.Contains(new KeyGestureSpec("H", Ctrl: true, Alt: true)));
            Assert.Contains(overrides, ov => ov.ShellTypes != null && ov.ShellTypes.SequenceEqual([ShellType.WSL]) && ov.Gestures!.Contains(new KeyGestureSpec("J", Ctrl: true, Alt: true)));

            // Broaden back to [WSL, NuShell] and set Passthrough -> replaces both subsets cleanly
            vm.IsScopeNuShell = true;
            navLeft = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.PaneNavigateLeft);
            await vm.SetActionPassthroughAsync(navLeft);

            overrides = vm.KeybindingService.GetOverrides();
            Assert.Single(overrides);
            Assert.Equal([ShellType.NuShell, ShellType.WSL], overrides[0].ShellTypes);
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_ShellOverrideShadowingGlobalDefault_DisplaysInformativeWarningWithoutConflictPrompt()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_shadow_info_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_shadow_info_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            vm.SelectShellTypesScope();
            vm.IsScopePowerShell = false;
            vm.IsScopeWSL = true;

            var actionsRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions);
            vm.StartCaptureKeybinding(actionsRow);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("T", Ctrl: true, Shift: true));

            Assert.False(vm.HasPendingKeybindingConflict);
            var updatedRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions);
            Assert.True(updatedRow.HasWarning);
            Assert.Contains("WSL", updatedRow.WarningText, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public async Task KeybindingEditor_SwitchingScopeClearsPendingConflict_AndLanguageChangeRefreshesBadges()
    {
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_scope_clear_kb_{Guid.NewGuid():N}.json");
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_scope_clear_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();
            var loc = new LocalizationService("en");

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                loc,
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            var actionsRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions);
            await vm.SetActionPassthroughAsync(actionsRow);
            Assert.Equal("Passthrough", vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions).EffectiveGestureText);

            // Runtime language switch must update Passthrough badge & category options immediately
            loc.SetLanguage("de", isUserSelection: true);
            Assert.Equal("Durchgereicht", vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.DrawerActions).EffectiveGestureText);

            // Triggering a conflict and switching scope must cancel stale pending conflict
            var helpRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.WindowHelp);
            vm.StartCaptureKeybinding(helpRow);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("K", Ctrl: true, Shift: true));
            Assert.True(vm.HasPendingKeybindingConflict);

            vm.SelectShellTypesScope();
            Assert.False(vm.HasPendingKeybindingConflict);
        }
        finally
        {
            if (File.Exists(kbPath)) File.Delete(kbPath);
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    private sealed class FailingKeybindingPersistenceService : IKeybindingPersistenceService
    {
        public bool ShouldSucceed { get; set; }
        public Task SaveConfigAsync(KeybindingsConfig config, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> TrySaveConfigAsync(KeybindingsConfig config, CancellationToken cancellationToken = default) => Task.FromResult(ShouldSucceed);
        public Task<KeybindingsConfig?> LoadConfigAsync(CancellationToken cancellationToken = default) => Task.FromResult<KeybindingsConfig?>(null);
    }

    private sealed class ToggleableWorkspacePersistenceService : ITabStatePersistenceService
    {
        public bool ShouldSucceed { get; set; } = true;
        public Task SaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<bool> TrySaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default) => Task.FromResult(ShouldSucceed);
        public Task<WorkspaceState?> LoadStateAsync(CancellationToken cancellationToken = default) => Task.FromResult<WorkspaceState?>(null);
    }

    [Fact]
    public async Task KeybindingEditor_WhenSaveFails_SetsPersistenceErrorBannerAndRollsBack()
    {
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_editor_fail_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var profileService = new TerminalProfileService(profPath);
            var keybindingService = new KeybindingService();
            var loc = new LocalizationService("en");
            var workspacePersistence = new ToggleableWorkspacePersistenceService();
            var kbPersistence = new FailingKeybindingPersistenceService { ShouldSucceed = false };

            using var vm = new MainViewModel(
                new StubProcessService(),
                workspacePersistence,
                new ThemeService(),
                loc,
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            vm.OpenKeybindingsModal();
            var helpRow = vm.FilteredKeybindingActions.First(r => r.ActionId == KeybindingActions.WindowHelp);
            vm.StartCaptureKeybinding(helpRow);

            await Assert.ThrowsAsync<IOException>(() =>
                vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("F10", Ctrl: true, Shift: true)));

            Assert.True(vm.HasPersistenceError);
            Assert.True(vm.HasKeybindingWarningBanner);
            Assert.Equal(loc["Keybindings_SaveFailed_Error"], vm.KeybindingWarningBannerText);
            Assert.Empty(keybindingService.GetOverrides());

            // Subsequent successful keybinding save must clear HasPersistenceError and the save-failed banner
            kbPersistence.ShouldSucceed = true;
            vm.StartCaptureKeybinding(helpRow);
            await vm.HandleCapturedKeyGestureAsync(new KeyGestureSpec("F10", Ctrl: true, Shift: true));

            Assert.False(vm.HasPersistenceError);
            Assert.False(vm.HasKeybindingWarningBanner);
            Assert.Equal(string.Empty, vm.KeybindingWarningBannerText);
            Assert.Single(keybindingService.GetOverrides());
        }
        finally
        {
            if (File.Exists(profPath)) File.Delete(profPath);
        }
    }

    [Fact]
    public void WorkspacePersistence_SaveCurrentStateSynchronously_TogglesAndClearsHasPersistenceError()
    {
        var profPath = Path.Combine(Path.GetTempPath(), $"multishell_ws_fail_prof_{Guid.NewGuid():N}.json");
        var kbPath = Path.Combine(Path.GetTempPath(), $"multishell_ws_fail_kb_{Guid.NewGuid():N}.json");
        try
        {
            using var profileService = new TerminalProfileService(profPath);
            using var kbPersistence = new KeybindingPersistenceService(kbPath);
            var workspacePersistence = new ToggleableWorkspacePersistenceService { ShouldSucceed = false };

            using var vm = new MainViewModel(
                new StubProcessService(),
                workspacePersistence,
                new ThemeService(),
                new LocalizationService("en"),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: new KeybindingService(),
                keybindingPersistenceService: kbPersistence);

            vm.SaveCurrentStateSynchronously();
            Assert.True(vm.HasPersistenceError);

            workspacePersistence.ShouldSucceed = true;
            vm.SaveCurrentStateSynchronously();
            Assert.False(vm.HasPersistenceError);
        }
        finally
        {
            if (File.Exists(profPath)) File.Delete(profPath);
            if (File.Exists(kbPath)) File.Delete(kbPath);
        }
    }
}
