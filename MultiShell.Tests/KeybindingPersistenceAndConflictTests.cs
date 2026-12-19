using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MultiShell.Models;
using MultiShell.Services;
using MultiShell.ViewModels;
using Xunit;

namespace MultiShell.Tests;

public class KeybindingPersistenceAndConflictTests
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
    public async Task SaveAndLoadConfigAsync_RoundTripsAotJsonWithStringEnums()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"multishell_kb_{Guid.NewGuid():N}.json");
        try
        {
            using var service = new KeybindingPersistenceService(tempPath);
            var config = new KeybindingsConfig(
                Version: 1,
                Overrides:
                [
                    new KeybindingOverride(
                        KeybindingActions.PaneNavigateLeft,
                        KeybindingBehavior.Bind,
                        Gestures: [new KeyGestureSpec("Left", Ctrl: true, Alt: true)],
                        ShellTypes: [ShellType.WSL, ShellType.NuShell]),
                    new KeybindingOverride(
                        KeybindingActions.TerminalPaste,
                        KeybindingBehavior.Passthrough,
                        TargetGesture: new KeyGestureSpec("V", Ctrl: true),
                        ShellTypes: [ShellType.WSL],
                        OnlyWhenAlternateBuffer: true)
                ]);

            await service.SaveConfigAsync(config);
            var rawJson = await File.ReadAllTextAsync(tempPath);

            Assert.Contains("\"behavior\": \"Bind\"", rawJson, StringComparison.Ordinal);
            Assert.Contains("\"behavior\": \"Passthrough\"", rawJson, StringComparison.Ordinal);
            Assert.Contains("\"WSL\"", rawJson, StringComparison.Ordinal);
            Assert.Contains("\"NuShell\"", rawJson, StringComparison.Ordinal);

            var loaded = await service.LoadConfigAsync();
            Assert.NotNull(loaded);
            Assert.Equal(1, loaded!.Version);
            Assert.NotNull(loaded.Overrides);
            Assert.Equal(2, loaded.Overrides!.Count);
            Assert.Equal(KeybindingActions.PaneNavigateLeft, loaded.Overrides[0].ActionId);
            Assert.Equal([ShellType.WSL, ShellType.NuShell], loaded.Overrides[0].ShellTypes);
            Assert.True(loaded.Overrides[1].OnlyWhenAlternateBuffer);
            Assert.Equal(new KeyGestureSpec("V", Ctrl: true), loaded.Overrides[1].TargetGesture);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public async Task LoadConfigAsync_WhenFileMissingEmptyOrCorrupt_ReturnsNullSafely()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"multishell_kb_corrupt_{Guid.NewGuid():N}.json");
        try
        {
            using var service = new KeybindingPersistenceService(tempPath);

            Assert.Null(await service.LoadConfigAsync());

            await File.WriteAllTextAsync(tempPath, "   ");
            Assert.Null(await service.LoadConfigAsync());

            await File.WriteAllTextAsync(tempPath, "{ invalid json !!!");
            Assert.Null(await service.LoadConfigAsync());
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public async Task LoadAndApplyConfig_IgnoresUnknownActionIdsAndUnknownShellTypes()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"multishell_kb_unknown_{Guid.NewGuid():N}.json");
        try
        {
            const string json = """
                {
                  "version": 1,
                  "overrides": [
                    {
                      "actionId": "nonexistent.action",
                      "behavior": "Passthrough"
                    },
                    {
                      "actionId": "terminal.paste",
                      "behavior": "Passthrough",
                      "targetGesture": { "key": "V", "ctrl": true },
                      "shellTypes": ["WSL", "UnknownShellType"]
                    }
                  ]
                }
                """;
            await File.WriteAllTextAsync(tempPath, json);

            using var persistence = new KeybindingPersistenceService(tempPath);
            var loaded = await persistence.LoadConfigAsync();
            Assert.NotNull(loaded);

            var service = new KeybindingService();
            service.ApplyConfig(loaded!);

            var overrides = service.GetOverrides();
            Assert.Single(overrides);
            Assert.Equal([ShellType.WSL], overrides[0].ShellTypes);
            Assert.Null(service.ResolveAction(new KeyGestureSpec("V", Ctrl: true), new KeybindingContext(ShellType.WSL, true, false)));
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void AnalyzeConflicts_DetectsSameScopeAndOverlappingShellTypeCollisions()
    {
        var service = new KeybindingService();
        var config = new KeybindingsConfig(
            Overrides:
            [
                // Global collision with built-in terminal.clearBuffer (Ctrl+Shift+K)
                new KeybindingOverride(
                    KeybindingActions.DrawerActions,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("K", Ctrl: true, Shift: true)]),
                // Overlapping shell types [WSL, NuShell] vs [WSL] on Ctrl+Alt+Right
                new KeybindingOverride(
                    KeybindingActions.TabNew,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("F10", Ctrl: true, Shift: true)],
                    ShellTypes: [ShellType.WSL, ShellType.NuShell]),
                new KeybindingOverride(
                    KeybindingActions.TabDuplicate,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("F10", Ctrl: true, Shift: true)],
                    ShellTypes: [ShellType.WSL])
            ]);

        var analysis = service.AnalyzeConflicts(config);

        Assert.True(analysis.HasConflicts);
        Assert.Contains(analysis.Conflicts, c =>
            c.Kind == KeybindingConflictKind.ScopeCollision &&
            c.OverlappingShellTypes == null &&
            c.Gesture.Equals(new KeyGestureSpec("K", Ctrl: true, Shift: true)) &&
            ((c.ActionId == KeybindingActions.DrawerActions && c.ConflictingActionId == KeybindingActions.TerminalClearBuffer) ||
             (c.ActionId == KeybindingActions.TerminalClearBuffer && c.ConflictingActionId == KeybindingActions.DrawerActions)));

        Assert.Contains(analysis.Conflicts, c =>
            c.Kind == KeybindingConflictKind.ScopeCollision &&
            c.OverlappingShellTypes != null &&
            c.OverlappingShellTypes.SequenceEqual([ShellType.WSL]) &&
            c.Gesture.Equals(new KeyGestureSpec("F10", Ctrl: true, Shift: true)));
    }

    [Fact]
    public void AnalyzeConflicts_MarksGlobalVsShellOverlapAsShadowInfoNotSameScopeCollision()
    {
        var service = new KeybindingService();
        var config = new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.DrawerActions,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("T", Ctrl: true, Shift: true)],
                    ShellTypes: [ShellType.WSL])
            ]);

        var analysis = service.AnalyzeConflicts(config);

        Assert.DoesNotContain(analysis.Conflicts, c => c.Kind == KeybindingConflictKind.ScopeCollision);
        Assert.Contains(analysis.Conflicts, c =>
            c.Kind == KeybindingConflictKind.GlobalShadowedByShellOverride &&
            c.ActionId == KeybindingActions.DrawerActions &&
            c.ConflictingActionId == KeybindingActions.TabNew &&
            c.OverlappingShellTypes != null &&
            c.OverlappingShellTypes.SequenceEqual([ShellType.WSL]));
    }

    [Fact]
    public void AnalyzeConflicts_EmitsAltGrAndTerminalShadowingWarnings()
    {
        var service = new KeybindingService();
        var config = new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.TabNew,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("Q", Ctrl: true, Alt: true)]),
                new KeybindingOverride(
                    KeybindingActions.TerminalSearch,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("K")]),
                new KeybindingOverride(
                    KeybindingActions.WindowHelp,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("F5")])
            ]);

        var analysis = service.AnalyzeConflicts(config);

        Assert.True(analysis.HasWarnings);
        Assert.Contains(analysis.Warnings, w => w.ActionId == KeybindingActions.TabNew && w.Kind == KeybindingWarningKind.AltGrCollisionRisk);
        Assert.Contains(analysis.Warnings, w => w.ActionId == KeybindingActions.TerminalSearch && w.Kind == KeybindingWarningKind.TerminalInputShadowing);
        Assert.Contains(analysis.Warnings, w => w.ActionId == KeybindingActions.WindowHelp && w.Kind == KeybindingWarningKind.TerminalInputShadowing);
    }

    [Fact]
    public async Task MainViewModel_InitializeWorkspaceAsync_LoadsPersistedKeybindings()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"multishell_vm_kb_{Guid.NewGuid():N}.json");
        var tempProfilesPath = Path.Combine(Path.GetTempPath(), $"multishell_vm_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(tempPath);
            await kbPersistence.SaveConfigAsync(new KeybindingsConfig(
                Overrides:
                [
                    new KeybindingOverride(
                        KeybindingActions.TerminalSearch,
                        KeybindingBehavior.Bind,
                        Gestures: [new KeyGestureSpec("Y", Ctrl: true, Shift: true)])
                ]));

            using var profileService = new TerminalProfileService(tempProfilesPath);
            var keybindingService = new KeybindingService();

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService(),
                terminalProfileService: profileService,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            await vm.InitializeWorkspaceAsync();

            var ctx = new KeybindingContext(ShellType.PowerShell, IsPaneFocused: true, IsAlternateBufferActive: false);
            Assert.Equal(KeybindingActions.TerminalSearch, vm.KeybindingService.ResolveAction(new KeyGestureSpec("Y", Ctrl: true, Shift: true), ctx));
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempProfilesPath)) File.Delete(tempProfilesPath);
        }
    }

    private sealed class SpyDispatcherService : IDispatcherService
    {
        public bool IsAvailable => true;
        public bool IsInsideInvokeAsync { get; private set; }
        public bool CheckAccess() => IsInsideInvokeAsync;
        public void Post(Action action) => action();
        public void RunOnUi(Action action) => action();

        public async Task InvokeAsync(Func<Task> action)
        {
            IsInsideInvokeAsync = true;
            try
            {
                await action();
            }
            finally
            {
                IsInsideInvokeAsync = false;
            }
        }

        public IDispatcherTimer? CreateTimer(TimeSpan interval, Action tickHandler) => null;
    }

    [Fact]
    public async Task MainViewModel_InitializeWorkspaceAsync_AppliesKeybindingsOnUiDispatcher()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"multishell_vm_dispatch_kb_{Guid.NewGuid():N}.json");
        var tempProfilesPath = Path.Combine(Path.GetTempPath(), $"multishell_vm_dispatch_prof_{Guid.NewGuid():N}.json");
        try
        {
            using var kbPersistence = new KeybindingPersistenceService(tempPath);
            await kbPersistence.SaveConfigAsync(new KeybindingsConfig(
                Overrides:
                [
                    new KeybindingOverride(
                        KeybindingActions.TerminalSearch,
                        KeybindingBehavior.Bind,
                        Gestures: [new KeyGestureSpec("Y", Ctrl: true, Shift: true)])
                ]));

            using var profileService = new TerminalProfileService(tempProfilesPath);
            var keybindingService = new KeybindingService();
            var spyDispatcher = new SpyDispatcherService();
            bool? appliedInsideDispatcher = null;
            keybindingService.KeybindingsChanged += () => appliedInsideDispatcher = spyDispatcher.IsInsideInvokeAsync;

            using var vm = new MainViewModel(
                new StubProcessService(),
                new StubWorkspacePersistenceService(),
                new ThemeService(),
                new LocalizationService(),
                new FontSizeService(),
                terminalProfileService: profileService,
                dispatcherService: spyDispatcher,
                keybindingService: keybindingService,
                keybindingPersistenceService: kbPersistence);

            await vm.InitializeWorkspaceAsync();

            Assert.True(appliedInsideDispatcher);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            if (File.Exists(tempProfilesPath)) File.Delete(tempProfilesPath);
        }
    }

    [Fact]
    public async Task LoadConfigAsync_WithNestedArrayInShellTypes_SkipsGracefullyWithoutCorruptingReader()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"multishell_kb_nested_{Guid.NewGuid():N}.json");
        try
        {
            const string json = """
                {
                  "version": 1,
                  "overrides": [
                    {
                      "actionId": "terminal.paste",
                      "behavior": "Passthrough",
                      "shellTypes": [["PowerShell"], {"nested": true}, "WSL"]
                    }
                  ]
                }
                """;
            await File.WriteAllTextAsync(tempPath, json);

            using var persistence = new KeybindingPersistenceService(tempPath);
            var loaded = await persistence.LoadConfigAsync();
            Assert.NotNull(loaded);
            Assert.Single(loaded!.Overrides!);
            Assert.Equal([ShellType.WSL], loaded.Overrides![0].ShellTypes);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void AnalyzeConflicts_ShiftOnlyPrintableKey_EmitsTerminalShadowingWarning()
    {
        var service = new KeybindingService();
        var config = new KeybindingsConfig(
            Overrides:
            [
                new KeybindingOverride(
                    KeybindingActions.TabNew,
                    KeybindingBehavior.Bind,
                    Gestures: [new KeyGestureSpec("A", Shift: true)])
            ]);

        var analysis = service.AnalyzeConflicts(config);
        Assert.Contains(analysis.Warnings, w =>
            w.ActionId == KeybindingActions.TabNew &&
            w.Kind == KeybindingWarningKind.TerminalInputShadowing);
    }

    [Fact]
    public async Task TrySaveConfigAsync_WhenTargetIsDirectory_ReturnsFalse()
    {
        var blockingDir = Path.Combine(Path.GetTempPath(), $"MultiShell_KeyBlockDir_{Guid.NewGuid():N}");
        Directory.CreateDirectory(blockingDir);
        try
        {
            using var service = new KeybindingPersistenceService(blockingDir);
            var saved = await service.TrySaveConfigAsync(new KeybindingsConfig(Overrides: []));

            Assert.False(saved);
        }
        finally
        {
            if (Directory.Exists(blockingDir)) Directory.Delete(blockingDir, recursive: true);
        }
    }
}
