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
}
