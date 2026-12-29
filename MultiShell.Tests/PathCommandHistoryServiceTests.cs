using System;
using System.IO;
using System.Linq;
using MultiShell.Services;
using Xunit;

namespace MultiShell.Tests;

public class PathCommandHistoryServiceTests : IDisposable
{
    private readonly string _testTempDir;

    public PathCommandHistoryServiceTests()
    {
        _testTempDir = Path.Combine(Path.GetTempPath(), $"multishell_hist_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testTempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testTempDir))
            {
                Directory.Delete(_testTempDir, recursive: true);
            }
        }
        catch
        {
        }
    }

    [Fact]
    public void NormalizePath_StandardizesPathsCorrectly()
    {
        // Trailing slashes
        var p1 = PathCommandHistoryService.NormalizePath(_testTempDir + @"\");
        var p2 = PathCommandHistoryService.NormalizePath(_testTempDir);
        Assert.Equal(p1, p2, ignoreCase: true);

        // Relative path resolution
        var relative = Path.Combine(_testTempDir, "sub", "..");
        var normalizedRelative = PathCommandHistoryService.NormalizePath(relative);
        Assert.Equal(p2, normalizedRelative, ignoreCase: true);

        // Null / whitespace handling
        var expectedCurrent = PathCommandHistoryService.NormalizePath(Directory.GetCurrentDirectory());
        Assert.Equal(expectedCurrent, PathCommandHistoryService.NormalizePath(null));
        Assert.Equal(expectedCurrent, PathCommandHistoryService.NormalizePath("   "));
    }

    [Fact]
    public void RecordCommand_AddsAndRetrievesHistory_CaseAndSlashInsensitive()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        var dirLower = _testTempDir.ToLowerInvariant();
        var dirUpperWithSlash = _testTempDir.ToUpperInvariant() + @"\";

        // Act
        service.RecordCommand(dirLower, "git status");
        service.RecordCommand(dirUpperWithSlash, "dotnet build");

        // Assert
        var history = service.GetHistory(_testTempDir);
        Assert.Equal(2, history.Count);
        Assert.Equal("git status", history[0]);
        Assert.Equal("dotnet build", history[1]);
    }

    [Fact]
    public void RecordCommand_ExistingCommand_MovesToEndWithoutDuplicates()
    {
        // Arrange
        var service = new PathCommandHistoryService();

        // Act - execute A, B, A
        service.RecordCommand(_testTempDir, "git status");
        service.RecordCommand(_testTempDir, "npm test");
        service.RecordCommand(_testTempDir, "git status");

        // Assert
        var history = service.GetHistory(_testTempDir);
        Assert.Equal(2, history.Count);
        Assert.Equal("npm test", history[0]);
        Assert.Equal("git status", history[1]);
    }

    [Fact]
    public void RecordCommand_Exceeding100Entries_PrunesOldestFifo()
    {
        // Arrange
        var service = new PathCommandHistoryService();

        // Act - add 105 distinct commands
        for (int i = 1; i <= 105; i++)
        {
            service.RecordCommand(_testTempDir, $"cmd-{i}");
        }

        // Assert - exactly 100 entries, cmd-1 to cmd-5 dropped
        var history = service.GetHistory(_testTempDir);
        Assert.Equal(100, history.Count);
        Assert.Equal("cmd-6", history[0]);
        Assert.Equal("cmd-105", history[^1]);
        Assert.DoesNotContain("cmd-1", history);
        Assert.DoesNotContain("cmd-5", history);
    }

    [Fact]
    public void RecordCommand_IgnoresInternalAndWhitespaceCommands()
    {
        // Arrange
        var service = new PathCommandHistoryService();

        // Act
        service.RecordCommand(_testTempDir, "");
        service.RecordCommand(_testTempDir, "   ");
        service.RecordCommand(_testTempDir, "chcp 65001");
        service.RecordCommand(_testTempDir, "$OutputEncoding = [System.Text.Encoding]::UTF8");
        service.RecordCommand(_testTempDir, "__multishell_internal");
        service.RecordCommand(_testTempDir, "valid-command");

        // Assert
        var history = service.GetHistory(_testTempDir);
        Assert.Single(history);
        Assert.Equal("valid-command", history[0]);
    }

    [Fact]
    public void RecordCommand_FiresHistoryChangedForPath_WithNormalizedPath()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        string? notifiedPath = null;
        service.HistoryChangedForPath += path => notifiedPath = path;

        // Act
        service.RecordCommand(_testTempDir + @"\", "ls");

        // Assert
        Assert.NotNull(notifiedPath);
        Assert.Equal(PathCommandHistoryService.NormalizePath(_testTempDir), notifiedPath, ignoreCase: true);
    }

    [Fact]
    public void PruneNonExistentPaths_RemovesDeletedDirectoriesOnly()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        var dir1 = Path.Combine(_testTempDir, "dir1");
        var dir2 = Path.Combine(_testTempDir, "dir2");
        Directory.CreateDirectory(dir1);
        Directory.CreateDirectory(dir2);

        service.RecordCommand(dir1, "cmd-in-dir1");
        service.RecordCommand(dir2, "cmd-in-dir2");

        // Delete dir1 from filesystem
        Directory.Delete(dir1, recursive: true);

        // Act
        service.PruneNonExistentPaths();

        // Assert
        Assert.Empty(service.GetHistory(dir1));
        var dir2History = service.GetHistory(dir2);
        Assert.Single(dir2History);
        Assert.Equal("cmd-in-dir2", dir2History[0]);
    }

    [Fact]
    public void ExportAll_And_ImportAll_PreservesStateAndLimits()
    {
        // Arrange
        var service1 = new PathCommandHistoryService();
        service1.RecordCommand(_testTempDir, "step 1");
        service1.RecordCommand(_testTempDir, "step 2");

        // Act
        var exported = service1.ExportAll();
        var service2 = new PathCommandHistoryService();
        service2.ImportAll(exported);

        // Assert
        var importedHistory = service2.GetHistory(_testTempDir);
        Assert.Equal(2, importedHistory.Count);
        Assert.Equal("step 1", importedHistory[0]);
        Assert.Equal("step 2", importedHistory[1]);
    }

    [Fact]
    public void PruneNonExistentPaths_PreservesWslPosixPaths()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        service.RecordCommand("/home/user/project", "cargo build");
        service.RecordCommand(@"\\wsl$\Ubuntu\var\log", "cat syslog");

        // Act
        service.PruneNonExistentPaths();

        // Assert
        var wslHistory = service.GetHistory("/home/user/project");
        Assert.Single(wslHistory);
        Assert.Equal("cargo build", wslHistory[0]);

        var uncWslHistory = service.GetHistory(@"\\wsl$\Ubuntu\var\log");
        Assert.Single(uncWslHistory);
        Assert.Equal("cat syslog", uncWslHistory[0]);
    }

    [Fact]
    public void GetAllCommands_ReturnsDeduplicatedCommandsAcrossPaths_InReverseChronologicalOrder()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        var dirA = Path.Combine(_testTempDir, "dirA");
        var dirB = Path.Combine(_testTempDir, "dirB");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        // Record commands in sequence
        service.RecordCommand(dirA, "git status");
        service.RecordCommand(dirB, "npm test");
        service.RecordCommand(dirA, "dotnet build");
        service.RecordCommand(dirB, "git status"); // Duplicate of dirA's command, but more recent in dirB

        // Act
        var allCommands = service.GetAllCommands();

        // Assert: 3 distinct commands, most recent recent first: "git status", "dotnet build", "npm test"
        Assert.Equal(3, allCommands.Count);
        Assert.Equal("git status", allCommands[0]);
        Assert.Contains("dotnet build", allCommands);
        Assert.Contains("npm test", allCommands);
    }

    [Fact]
    public void GetAllCommandsWithTimestamps_ReturnsCommandsWithUpdatedTimestamps_InReverseChronologicalOrder()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        var dirA = Path.Combine(_testTempDir, "dirA");
        Directory.CreateDirectory(dirA);

        service.RecordCommand(dirA, "cmd1");
        service.RecordCommand(dirA, "cmd2");
        service.RecordCommand(dirA, "cmd3");

        // Act
        var result = service.GetAllCommandsWithTimestamps();

        // Assert
        Assert.Equal(3, result.Count);
        Assert.Equal("cmd3", result[0].Command);
        Assert.Equal("cmd2", result[1].Command);
        Assert.Equal("cmd1", result[2].Command);
        Assert.True(result[0].LastUsedAt >= result[1].LastUsedAt);
        Assert.True(result[1].LastUsedAt >= result[2].LastUsedAt);
    }

    [Fact]
    public void RemoveCommand_RemovesFromSpecificPath_AndEvictsFromGlobalWhenNotUsedElsewhere()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        var dirA = Path.Combine(_testTempDir, "dirA");
        var dirB = Path.Combine(_testTempDir, "dirB");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        service.RecordCommand(dirA, "dotnet test");
        service.RecordCommand(dirA, "git status");
        service.RecordCommand(dirB, "git status");

        string? notifiedPath = null;
        service.HistoryChangedForPath += p => notifiedPath = p;

        // Act 1: Remove "dotnet test" from dirA (only dirA has it)
        var removed = service.RemoveCommand(dirA, "dotnet test");

        // Assert 1
        Assert.True(removed);
        Assert.Equal(PathCommandHistoryService.NormalizePath(dirA), notifiedPath);
        var dirAHistory = service.GetHistory(dirA);
        Assert.Single(dirAHistory);
        Assert.Equal("git status", dirAHistory[0]);
        Assert.DoesNotContain("dotnet test", service.GetAllCommands());

        // Act 2: Remove "git status" from dirA (dirB still has it)
        notifiedPath = null;
        removed = service.RemoveCommand(dirA, "git status");

        // Assert 2
        Assert.True(removed);
        Assert.Empty(service.GetHistory(dirA));
        Assert.Single(service.GetHistory(dirB));
        Assert.Contains("git status", service.GetAllCommands());

        // Act 3: Remove "git status" from dirB (now nowhere)
        removed = service.RemoveCommand(dirB, "git status");
        Assert.True(removed);
        Assert.Empty(service.GetHistory(dirB));
        Assert.Empty(service.GetAllCommands());
    }

    [Fact]
    public void RemoveCommand_NonExistentOrInvalid_ReturnsFalse()
    {
        // Arrange
        var service = new PathCommandHistoryService();

        // Act & Assert
        Assert.False(service.RemoveCommand(null, "git status"));
        Assert.False(service.RemoveCommand("  ", "git status"));
        Assert.False(service.RemoveCommand(_testTempDir, ""));
        Assert.False(service.RemoveCommand(_testTempDir, "non_existent_command"));
    }

    [Fact]
    public void RemoveFromAllPaths_RemovesCommandAcrossAllPathsAndGlobal()
    {
        // Arrange
        var service = new PathCommandHistoryService();
        var dirA = Path.Combine(_testTempDir, "dirA");
        var dirB = Path.Combine(_testTempDir, "dirB");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        service.RecordCommand(dirA, "shared_cmd");
        service.RecordCommand(dirA, "cmdA");
        service.RecordCommand(dirB, "shared_cmd");
        service.RecordCommand(dirB, "cmdB");

        var notifiedPaths = new List<string>();
        service.HistoryChangedForPath += p => notifiedPaths.Add(p);

        // Act
        var removed = service.RemoveFromAllPaths("shared_cmd");

        // Assert
        Assert.True(removed);
        Assert.Equal(2, notifiedPaths.Count);
        Assert.DoesNotContain("shared_cmd", service.GetHistory(dirA));
        Assert.DoesNotContain("shared_cmd", service.GetHistory(dirB));
        Assert.DoesNotContain("shared_cmd", service.GetAllCommands());
        Assert.Contains("cmdA", service.GetHistory(dirA));
        Assert.Contains("cmdB", service.GetHistory(dirB));
    }

    [Fact]
    public void RecordCommand_EvictingOldestCommand_PrunesGlobalOnlyWhenUnusedElsewhere()
    {
        var service = new PathCommandHistoryService();
        var dirA = Path.Combine(_testTempDir, "dirA");
        var dirB = Path.Combine(_testTempDir, "dirB");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        // Shared command also present in dirB must survive eviction from dirA
        service.RecordCommand(dirB, "shared-cmd");
        service.RecordCommand(dirA, "shared-cmd");
        service.RecordCommand(dirA, "evicted-only-a");

        for (int i = 1; i <= PathCommandHistoryService.MaxHistoryPerPath; i++)
        {
            service.RecordCommand(dirA, $"fill-{i}");
        }

        var allCommands = service.GetAllCommands();
        Assert.DoesNotContain("evicted-only-a", allCommands);
        Assert.Contains("shared-cmd", allCommands);
        Assert.Equal(PathCommandHistoryService.MaxHistoryPerPath + 1, allCommands.Count);
    }

    [Fact]
    public void RecordCommand_AndImportAll_MaskCredentialsAndSingleQuotedSecrets()
    {
        var service = new PathCommandHistoryService();

        service.RecordCommand(_testTempDir, "cli login --password 'my secret'");
        service.ImportAll(new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>
        {
            [_testTempDir] = new() { "curl -H \"Authorization: Bearer 'tok 123'\" https://user:pass@example.com" }
        });

        var history = service.GetHistory(_testTempDir);
        Assert.Contains("cli login --password ******", history);
        Assert.DoesNotContain(history, h => h.Contains("my secret") || h.Contains("******'") || h.Contains("tok 123") || h.Contains("pass@"));
    }

    [Fact]
    public void RecordCommand_PreservesDistinctCaseForPosixPaths()
    {
        var service = new PathCommandHistoryService();
        service.RecordCommand("/home/user/Build", "cargo build");
        service.RecordCommand("/home/user/build", "make all");

        Assert.Equal(["cargo build"], service.GetHistory("/home/user/Build"));
        Assert.Equal(["make all"], service.GetHistory("/home/user/build"));
    }

    [Fact]
    public void PruneNonExistentPaths_DoesNotDiscardCommandRecordedAfterSnapshot()
    {
        var service = new PathCommandHistoryService();
        var dir = Path.Combine(_testTempDir, "raced-dir");
        service.RecordCommand(dir, "old-cmd");

        service.PruneNonExistentPaths(path =>
        {
            // Simulate a concurrent RecordCommand arriving while filesystem check runs outside the lock
            service.RecordCommand(path, "new-cmd");
            return false;
        });

        var history = service.GetHistory(dir);
        Assert.Contains("new-cmd", history);
        Assert.Equal(2, history.Count);
    }
}
