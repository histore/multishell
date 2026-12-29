using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MultiShell.Models;
using MultiShell.Services;
using Xunit;

namespace MultiShell.Tests;

public class TerminalProfileServiceTests : IDisposable
{
    private readonly string _tempFile;

    public TerminalProfileServiceTests()
    {
        _tempFile = Path.Combine(Path.GetTempPath(), $"multishell_profiles_test_{Guid.NewGuid():N}.json");
    }

    public void Dispose()
    {
        if (File.Exists(_tempFile))
        {
            try { File.Delete(_tempFile); } catch { }
        }
    }

    [Fact]
    public async Task LoadProfilesAsync_WhenFileDoesNotExist_InitializesDefaults()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);

        // Act
        await service.LoadProfilesAsync();
        var profiles = service.GetProfiles();

        // Assert
        Assert.NotEmpty(profiles);
        Assert.Contains(profiles, p => p.ShellType == ShellType.PowerShell);
    }

    [Fact]
    public async Task AddProfileAsync_AddsProfileAndPersists()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        await service.LoadProfilesAsync();
        var initialCount = service.GetProfiles().Count;

        var customProfile = new TerminalProfile(
            Guid.NewGuid(),
            "Git Bash",
            @"C:\Program Files\Git\bin\bash.exe",
            Arguments: "--login -i",
            IconTag: "GIT",
            ShellType: ShellType.PowerShell,
            IsBuiltIn: false);

        // Act
        await service.AddProfileAsync(customProfile);

        // Assert
        var updated = service.GetProfiles();
        Assert.Equal(initialCount + 1, updated.Count);
        var added = service.GetProfile(customProfile.Id);
        Assert.NotNull(added);
        Assert.Equal("Git Bash", added.Name);
        Assert.Equal(@"C:\Program Files\Git\bin\bash.exe", added.ExecutablePath);
        Assert.Equal("--login -i", added.Arguments);
        Assert.Equal("GIT", added.IconTag);

        // Reload fresh from file
        var reloadedService = new TerminalProfileService(_tempFile);
        await reloadedService.LoadProfilesAsync();
        var reloadedProfile = reloadedService.GetProfile(customProfile.Id);
        Assert.NotNull(reloadedProfile);
        Assert.Equal("Git Bash", reloadedProfile.Name);
    }

    [Fact]
    public async Task UpdateProfileAsync_ModifiesExistingProfileAndPersists()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        await service.LoadProfilesAsync();
        var profile = service.GetProfiles().First();

        var updated = profile with { Name = "Renamed Shell", ExecutablePath = @"C:\custom\shell.exe" };

        // Act
        await service.UpdateProfileAsync(updated);

        // Assert
        var fetched = service.GetProfile(profile.Id);
        Assert.NotNull(fetched);
        Assert.Equal("Renamed Shell", fetched.Name);
        Assert.Equal(@"C:\custom\shell.exe", fetched.ExecutablePath);
    }

    [Fact]
    public async Task DeleteProfileAsync_RemovesProfileAndPersists()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        await service.LoadProfilesAsync();

        var customProfile = new TerminalProfile(
            Guid.NewGuid(),
            "Temp Shell",
            "cmd.exe",
            IconTag: "TMP",
            ShellType: ShellType.CMD);
        await service.AddProfileAsync(customProfile);

        // Act
        var deleted = await service.DeleteProfileAsync(customProfile.Id);

        // Assert
        Assert.True(deleted);
        Assert.Null(service.GetProfile(customProfile.Id));
    }

    [Fact]
    public async Task ResetToDefaultsAsync_RestoresDefaultProfiles()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        await service.LoadProfilesAsync();

        var customProfile = new TerminalProfile(Guid.NewGuid(), "Custom", "pwsh.exe");
        await service.AddProfileAsync(customProfile);

        // Act
        await service.ResetToDefaultsAsync();

        // Assert
        Assert.Null(service.GetProfile(customProfile.Id));
        var defaults = service.GetProfiles();
        Assert.NotEmpty(defaults);
        Assert.All(defaults, p => Assert.True(p.IsBuiltIn));
    }

    [Fact]
    public async Task DefaultProfiles_HaveUserDirectoryAsWorkingDirectory()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);

        // Act
        await service.LoadProfilesAsync();
        var profiles = service.GetProfiles();

        // Assert
        var expectedUserDir = TerminalProfileService.GetDefaultWorkingDirectory();
        Assert.NotEmpty(profiles);
        Assert.All(profiles, p => Assert.Equal(expectedUserDir, p.WorkingDirectory));
    }

    [Fact]
    public async Task AddProfileAsync_WithCustomWorkingDirectory_PersistsAndLoadsCorrectly()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        await service.LoadProfilesAsync();

        var customDir = Path.Combine(Path.GetTempPath(), "CustomWorkDir");
        var customProfile = new TerminalProfile(
            Guid.NewGuid(),
            "Project Shell",
            "pwsh.exe",
            Arguments: "-NoProfile",
            WorkingDirectory: customDir,
            IconTag: "PRJ",
            ShellType: ShellType.PowerShell);

        // Act
        await service.AddProfileAsync(customProfile);

        // Assert
        var added = service.GetProfile(customProfile.Id);
        Assert.NotNull(added);
        Assert.Equal(customDir, added.WorkingDirectory);

        // Reload fresh from file
        var reloadedService = new TerminalProfileService(_tempFile);
        await reloadedService.LoadProfilesAsync();
        var reloadedProfile = reloadedService.GetProfile(customProfile.Id);
        Assert.NotNull(reloadedProfile);
        Assert.Equal(customDir, reloadedProfile.WorkingDirectory);
    }

    [Fact]
    public async Task LoadProfilesAsync_WhenWorkingDirectoryIsNull_NormalizesToUserDirectory()
    {
        // Arrange: Write profile JSON missing WorkingDirectory
        var jsonWithNullDir = """
        [
          {
            "Id": "99999999-9999-9999-9999-999999999999",
            "Name": "Legacy Shell",
            "ExecutablePath": "cmd.exe",
            "Arguments": null,
            "WorkingDirectory": null,
            "IconTag": "LEG",
            "ShellType": 3,
            "IsBuiltIn": false
          }
        ]
        """;
        await File.WriteAllTextAsync(_tempFile, jsonWithNullDir);

        var service = new TerminalProfileService(_tempFile);

        // Act
        await service.LoadProfilesAsync();

        // Assert
        var legacy = service.GetProfile(Guid.Parse("99999999-9999-9999-9999-999999999999"));
        Assert.NotNull(legacy);
        Assert.Equal(TerminalProfileService.GetDefaultWorkingDirectory(), legacy.WorkingDirectory);
    }

    [Fact]
    public async Task AddProfileAsync_WithCancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        var profile = new TerminalProfile(Guid.NewGuid(), "Test", "pwsh.exe", "", "C:\\", "PS", ShellType.PowerShell);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.AddProfileAsync(profile, cts.Token));
    }

    [Fact]
    public async Task LoadProfilesAsync_WithCancelledToken_ThrowsOperationCanceledException()
    {
        // Arrange
        var service = new TerminalProfileService(_tempFile);
        await File.WriteAllTextAsync(_tempFile, "[]");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.LoadProfilesAsync(cts.Token));
    }

    [Fact]
    public async Task LoadProfilesAsync_WhenJsonIsCorrupt_HandlesErrorGracefullyAndPreservesDefaults()
    {
        await File.WriteAllTextAsync(_tempFile, "{ invalid json !!!");
        var service = new TerminalProfileService(_tempFile);
        bool profilesChangedFired = false;
        service.ProfilesChanged += () => profilesChangedFired = true;

        var ex = await Record.ExceptionAsync(() => service.LoadProfilesAsync());

        Assert.Null(ex);
        Assert.False(profilesChangedFired);
        Assert.NotEmpty(service.GetProfiles());
    }

    [Fact]
    public async Task LoadProfiles_WhenJsonContainsNullEntries_IgnoresNullAndDoesNotThrow()
    {
        await File.WriteAllTextAsync(_tempFile, "[null]");
        using var service = new TerminalProfileService(_tempFile);

        Assert.NotEmpty(service.GetProfiles());
        await service.LoadProfilesAsync();
        Assert.NotEmpty(service.GetProfiles());
    }

    [Fact]
    public async Task UpdateProfileAsync_UnknownId_DoesNotSaveOrFireProfilesChanged()
    {
        using var service = new TerminalProfileService(_tempFile);
        bool changed = false;
        service.ProfilesChanged += () => changed = true;

        var unknown = new TerminalProfile(Guid.NewGuid(), "Ghost", "cmd.exe");
        await service.UpdateProfileAsync(unknown);

        Assert.False(changed);
        Assert.False(File.Exists(_tempFile));
    }

    [Fact]
    public async Task AddProfileAsync_WhenPersistenceFails_DoesNotCommitInMemoryOrFireProfilesChanged()
    {
        var blockingDir = Path.Combine(Path.GetTempPath(), $"MultiShell_ProfileBlockDir_{Guid.NewGuid():N}");
        Directory.CreateDirectory(blockingDir);
        try
        {
            using var service = new TerminalProfileService(blockingDir);
            int initialCount = service.GetProfiles().Count;
            bool changed = false;
            service.ProfilesChanged += () => changed = true;

            var newProfile = new TerminalProfile(Guid.NewGuid(), "ShouldNotCommit", "cmd.exe");
            await service.AddProfileAsync(newProfile);

            Assert.False(changed);
            Assert.Equal(initialCount, service.GetProfiles().Count);
            Assert.DoesNotContain(service.GetProfiles(), p => p.Id == newProfile.Id);
        }
        finally
        {
            if (Directory.Exists(blockingDir))
            {
                Directory.Delete(blockingDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task TryAddAndUpdateProfileAsync_WhenPersistenceFails_ReturnFalse()
    {
        var blockingDir = Path.Combine(Path.GetTempPath(), $"MultiShell_ProfileTryBlockDir_{Guid.NewGuid():N}");
        Directory.CreateDirectory(blockingDir);
        try
        {
            using var service = new TerminalProfileService(blockingDir);
            var existing = service.GetProfiles().First();

            var addSaved = await service.TryAddProfileAsync(new TerminalProfile(Guid.NewGuid(), "NewFail", "cmd.exe"));
            var updateSaved = await service.TryUpdateProfileAsync(existing with { Name = "UpdateFail" });

            Assert.False(addSaved);
            Assert.False(updateSaved);
        }
        finally
        {
            if (Directory.Exists(blockingDir))
            {
                Directory.Delete(blockingDir, recursive: true);
            }
        }
    }
}
