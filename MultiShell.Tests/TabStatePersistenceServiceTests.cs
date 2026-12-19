using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MultiShell.Models;
using MultiShell.Services;
using Xunit;

namespace MultiShell.Tests;

public class TabStatePersistenceServiceTests : IDisposable
{
    private readonly string _tempFile;

    public TabStatePersistenceServiceTests()
    {
        _tempFile = Path.Combine(Path.GetTempPath(), $"sharplauncher_test_{Guid.NewGuid():N}.json");
    }

    public void Dispose()
    {
        if (File.Exists(_tempFile))
        {
            try { File.Delete(_tempFile); } catch { }
        }
    }

    [Fact]
    public async Task LoadStateAsync_WhenFileDoesNotExist_ReturnsNull()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);

        // Act
        var state = await service.LoadStateAsync();

        // Assert
        Assert.Null(state);
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesTabsAndDirectory()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var originalState = new WorkspaceState(
            new List<TabState>
            {
                new("quicklaunch", @"C:\projekte\quicklaunch"),
                new("docs", @"C:\projekte\docs")
            },
            1);

        // Act
        await service.SaveStateAsync(originalState);
        var loadedState = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loadedState);
        Assert.Equal(2, loadedState.Tabs.Count);
        Assert.Equal("quicklaunch", loadedState.Tabs[0].Title);
        Assert.Equal(@"C:\projekte\quicklaunch", loadedState.Tabs[0].WorkingDirectory);
        Assert.Equal("docs", loadedState.Tabs[1].Title);
        Assert.Equal(@"C:\projekte\docs", loadedState.Tabs[1].WorkingDirectory);
        Assert.Equal(1, loadedState.SelectedIndex);
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesCommandAndDirectoryHistories()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var originalState = new WorkspaceState(
            new List<TabState>
            {
                new(
                    "Tab 1",
                    @"C:\projekte\repo",
                    new List<string> { "git status", "dotnet build", "dotnet test" },
                    new List<string> { @"C:\projekte", @"C:\projekte\repo" })
            },
            0);

        // Act
        await service.SaveStateAsync(originalState);
        var loadedState = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loadedState);
        Assert.Single(loadedState.Tabs);
        var tab = loadedState.Tabs[0];
        Assert.NotNull(tab.CommandHistory);
        Assert.Equal(new[] { "git status", "dotnet build", "dotnet test" }, tab.CommandHistory);
        Assert.NotNull(tab.DirectoryHistory);
        Assert.Equal(new[] { @"C:\projekte", @"C:\projekte\repo" }, tab.DirectoryHistory);
    }

    [Fact]
    public async Task LoadStateAsync_WhenFileCorrupt_ReturnsNullGracefully()
    {
        // Arrange
        await File.WriteAllTextAsync(_tempFile, "{ this is not valid json }");
        var service = new TabStatePersistenceService(_tempFile);

        // Act
        var state = await service.LoadStateAsync();

        // Assert
        Assert.Null(state);
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesFontSizeLevels()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var originalState = new WorkspaceState(
            new List<TabState> { new("Tab 1", @"C:\projekte") },
            0,
            SavedLanguage: "de",
            AppFontSizeLevel: 4,
            TerminalFontSizeLevel: 2);

        // Act
        await service.SaveStateAsync(originalState);
        var loadedState = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loadedState);
        Assert.Equal(4, loadedState.AppFontSizeLevel);
        Assert.Equal(2, loadedState.TerminalFontSizeLevel);
        Assert.Equal("de", loadedState.SavedLanguage);
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesShellTypes()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var originalState = new WorkspaceState(
            new List<TabState>
            {
                new("PS Tab", @"C:\projekte", ShellType: ShellType.PowerShell),
                new("Nu Tab", @"C:\nu", ShellType: ShellType.NuShell),
                new("WSL Tab", @"/home/user", ShellType: ShellType.WSL),
                new("CMD Tab", @"C:\cmd", ShellType: ShellType.CMD)
            },
            1);

        // Act
        await service.SaveStateAsync(originalState);
        var loadedState = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loadedState);
        Assert.Equal(4, loadedState.Tabs.Count);
        Assert.Equal(ShellType.PowerShell, loadedState.Tabs[0].ShellType);
        Assert.Equal(ShellType.NuShell, loadedState.Tabs[1].ShellType);
        Assert.Equal(ShellType.WSL, loadedState.Tabs[2].ShellType);
        Assert.Equal(ShellType.CMD, loadedState.Tabs[3].ShellType);
    }

    [Fact]
    public async Task LoadStateAsync_LegacyJsonWithoutShellType_DefaultsToPowerShell()
    {
        // Arrange
        var legacyJson = @"{
            ""Tabs"": [
                { ""Title"": ""Legacy Tab"", ""WorkingDirectory"": ""C:\\legacy"" }
            ],
            ""SelectedIndex"": 0
        }";
        await File.WriteAllTextAsync(_tempFile, legacyJson);
        var service = new TabStatePersistenceService(_tempFile);

        // Act
        var loadedState = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loadedState);
        Assert.Single(loadedState.Tabs);
        Assert.Equal(ShellType.PowerShell, loadedState.Tabs[0].ShellType);
        Assert.Equal(ShellType.PowerShell, loadedState.DefaultShellType);
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesDefaultShellType()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var originalState = new WorkspaceState(
            new List<TabState> { new("CMD Tab", @"C:\cmd", ShellType: ShellType.CMD) },
            0,
            DefaultShellType: ShellType.CMD);

        // Act
        await service.SaveStateAsync(originalState);
        var loadedState = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loadedState);
        Assert.Equal(ShellType.CMD, loadedState.DefaultShellType);
    }

    [Fact]
    public async Task SaveStateAsync_WithCancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var state = new WorkspaceState(new List<TabState>(), 0);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.SaveStateAsync(state, cts.Token));
    }

    [Fact]
    public async Task LoadStateAsync_WithCancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.LoadStateAsync(cts.Token));
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesThemeSettings()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var state = new WorkspaceState(
            new List<TabState>(),
            0,
            IsDarkAppTheme: false,
            IsDarkTerminalTheme: false);

        // Act
        await service.SaveStateAsync(state);
        var loaded = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loaded);
        Assert.False(loaded.IsDarkAppTheme);
        Assert.False(loaded.IsDarkTerminalTheme);
    }

    [Fact]
    public async Task SaveStateAsync_And_LoadStateAsync_PreservesVersion2MultiWindowState()
    {
        // Arrange
        var service = new TabStatePersistenceService(_tempFile);
        var primaryWindow = new WindowWorkspaceState(
            1,
            new List<TabState>
            {
                new("MainTab", @"C:\main")
            },
            0,
            new WindowBoundsState(100, 100, 1280, 800, false));

        var secondaryWindows = new List<WindowWorkspaceState>
        {
            new(
                2,
                new List<TabState>
                {
                    new("SatelliteTab", @"C:\satellite")
                },
                0,
                new WindowBoundsState(1920, 100, 1024, 768, false))
        };

        var state = new WorkspaceState(
            new List<TabState> { new("MainTab", @"C:\main") },
            0,
            Version: 2,
            PrimaryWindow: primaryWindow,
            SecondaryWindows: secondaryWindows);

        // Act
        await service.SaveStateAsync(state);
        var loaded = await service.LoadStateAsync();

        // Assert
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Version);
        Assert.NotNull(loaded.PrimaryWindow);
        Assert.Equal(1, loaded.PrimaryWindow.WindowNumber);
        Assert.Single(loaded.PrimaryWindow.Tabs);
        Assert.Equal("MainTab", loaded.PrimaryWindow.Tabs[0].Title);

        Assert.NotNull(loaded.SecondaryWindows);
        Assert.Single(loaded.SecondaryWindows);
        Assert.Equal(2, loaded.SecondaryWindows[0].WindowNumber);
        Assert.Single(loaded.SecondaryWindows[0].Tabs);
        Assert.Equal("SatelliteTab", loaded.SecondaryWindows[0].Tabs[0].Title);
        Assert.Equal(@"C:\satellite", loaded.SecondaryWindows[0].Tabs[0].WorkingDirectory);
    }

    [Fact]
    public async Task SaveStateAsync_ConcurrentSaves_NeverLeaveTempFilesOrThrow()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"multishell_concurrent_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var targetFile = Path.Combine(tempDir, "tabs_state.json");

        try
        {
            var serviceA = new TabStatePersistenceService(targetFile);
            var serviceB = new TabStatePersistenceService(targetFile);

            var tasks = Enumerable.Range(0, 12).Select(i =>
            {
                var svc = i % 2 == 0 ? serviceA : serviceB;
                var state = new WorkspaceState(new List<TabState> { new($"Tab {i}", @"C:\work") }, 0);
                return svc.SaveStateAsync(state);
            });

            await Task.WhenAll(tasks);

            Assert.True(File.Exists(targetFile));
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));
            var loaded = await serviceA.LoadStateAsync();
            Assert.NotNull(loaded);
            Assert.Single(loaded!.Tabs);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task LoadStateAsync_WithNullTabsJson_DoesNotThrowInMainViewModelInitialization()
    {
        await File.WriteAllTextAsync(_tempFile, "{\"version\":2,\"tabs\":null}");
        using var service = new TabStatePersistenceService(_tempFile);

        var loaded = await service.LoadStateAsync();
        Assert.NotNull(loaded);
        Assert.Null(loaded!.Tabs);
    }

    [Fact]
    public async Task Dispose_WhileSaveStateAsyncInProgress_DoesNotThrowObjectDisposedException()
    {
        using var service = new TabStatePersistenceService(_tempFile);
        var state = new WorkspaceState([new TabState("Tab 1", @"C:\work")], 0);
        var saveTask = service.SaveStateAsync(state);
        service.Dispose();

        var ex = await Record.ExceptionAsync(() => saveTask);
        Assert.Null(ex);
    }

    [Fact]
    public async Task TrySaveStateAsync_WhenTargetIsDirectory_ReturnsFalse()
    {
        var blockingDir = Path.Combine(Path.GetTempPath(), $"MultiShell_TabBlockDir_{Guid.NewGuid():N}");
        Directory.CreateDirectory(blockingDir);
        try
        {
            using var service = new TabStatePersistenceService(blockingDir);
            var saved = await service.TrySaveStateAsync(new WorkspaceState([new TabState("Tab 1", @"C:\work")], 0));

            Assert.False(saved);
        }
        finally
        {
            if (Directory.Exists(blockingDir)) Directory.Delete(blockingDir, recursive: true);
        }
    }
}

