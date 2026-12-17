using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MultiShell.Services;
using Xunit;

namespace MultiShell.Tests;

public class LinkDetectionHelperTests
{
    [Theory]
    [InlineData("https://github.com/histore/multishell", "https://github.com/histore/multishell")]
    [InlineData("http://localhost:8080/api/v1?query=test#hash", "http://localhost:8080/api/v1?query=test#hash")]
    [InlineData("See https://dot.net/ for info.", "https://dot.net/")]
    [InlineData("Check (https://example.com/test), please", "https://example.com/test")]
    [InlineData("Visit [https://example.com/readme] now", "https://example.com/readme")]
    public void ExtractAllLinks_ExtractsAndCleansWebUrls(string input, string expectedUrl)
    {
        // Act
        var links = LinkDetectionHelper.ExtractAllLinks(input);

        // Assert
        Assert.Contains(links, l => l.IsUrl && l.ResolvedTarget == expectedUrl);
    }

    [Fact]
    public void ExtractLinkAtColumn_HitTestsCorrectLink()
    {
        // Arrange
        var line = "Prefix https://github.com/histore/multishell suffix https://google.com end";

        // Act 1: Click inside first link (index 10)
        var hit1 = LinkDetectionHelper.ExtractLinkAtColumn(line, 10);
        Assert.NotNull(hit1);
        Assert.Equal("https://github.com/histore/multishell", hit1!.ResolvedTarget);

        // Act 2: Click on prefix (index 2) -> null
        var hit2 = LinkDetectionHelper.ExtractLinkAtColumn(line, 2);
        Assert.Null(hit2);

        // Act 3: Click inside second link (index 56)
        var hit3 = LinkDetectionHelper.ExtractLinkAtColumn(line, 56);
        Assert.NotNull(hit3);
        Assert.Equal("https://google.com", hit3!.ResolvedTarget);
    }

    [Fact]
    public void TryResolveFilePath_ResolvesExistingFile_RelativeToWorkingDirectory()
    {
        // Arrange
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var testFile = Path.Combine(tempDir, "config.json");
        File.WriteAllText(testFile, "{}");

        try
        {
            // Act 1: Direct relative path
            var success1 = LinkDetectionHelper.TryResolveFilePath("config.json", tempDir, out var resolvedPath1);
            Assert.True(success1);
            Assert.Equal(Path.GetFullPath(testFile), resolvedPath1);

            // Act 2: With line number suffix :42
            var success2 = LinkDetectionHelper.TryResolveFilePath("config.json:42", tempDir, out var resolvedPath2);
            Assert.True(success2);
            Assert.Equal(Path.GetFullPath(testFile), resolvedPath2);

            // Act 3: Non-existent file
            var success3 = LinkDetectionHelper.TryResolveFilePath("non_existent_file.xyz", tempDir, out _);
            Assert.False(success3);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("Program.cs:42", "Program.cs")]
    [InlineData("Services/Test.cs:100:5", "Services/Test.cs")]
    [InlineData("Services/Test.cs(100,5)", "Services/Test.cs")]
    [InlineData(@"C:\Repo\Program.cs(42,15", @"C:\Repo\Program.cs")]
    [InlineData(@"C:\Repo\File.txt", @"C:\Repo\File.txt")]
    public void StripLineNumberSuffix_StripsOffsetsCorrectly(string input, string expected)
    {
        var actual = LinkDetectionHelper.StripLineNumberSuffix(input);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ExtractAllLinks_DetectsExistingRelativeFiles()
    {
        // Arrange
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var testFile = Path.Combine(tempDir, "build.ps1");
        File.WriteAllText(testFile, "# test");

        try
        {
            var line = "Execute ./build.ps1 or build.ps1:10 to start";

            // Act
            var links = LinkDetectionHelper.ExtractAllLinks(line, tempDir);

            // Assert
            Assert.NotEmpty(links);
            Assert.Contains(links, l => !l.IsUrl && l.ResolvedTarget.EndsWith("build.ps1"));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void OpenTarget_UnverifiedNonExistentFileOrBinary_ReturnsFalse()
    {
        // Act
        var result = LinkDetectionHelper.OpenTarget("malicious_command.exe");

        // Assert - Disallows launching unverified arbitrary binaries
        Assert.False(result);
    }

    [Fact]
    public void OpenTarget_EmptyOrWhitespace_ReturnsFalse()
    {
        Assert.False(LinkDetectionHelper.OpenTarget(""));
        Assert.False(LinkDetectionHelper.OpenTarget("   "));
    }

    [Theory]
    [InlineData("script.ps1")]
    [InlineData("app.hta")]
    [InlineData("config.reg")]
    [InlineData("shortcut.lnk")]
    [InlineData("batch.cmd")]
    [InlineData("payload.vbs")]
    [InlineData("link.url")]
    [InlineData("help.chm")]
    [InlineData("exploit.scf")]
    [InlineData("runner.py")]
    [InlineData("package.msix")]
    [InlineData("disk.iso")]
    public void OpenTarget_DangerousScriptOrExecutable_OpensInNotepad(string fileName)
    {
        // Arrange
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var testFile = Path.Combine(tempDir, fileName);
        File.WriteAllText(testFile, "content");

        ProcessStartInfo? capturedPsi = null;
        LinkDetectionHelper.ProcessLauncher = psi =>
        {
            capturedPsi = psi;
            return true;
        };

        try
        {
            // Act
            var success = LinkDetectionHelper.OpenTarget(fileName, tempDir);

            // Assert
            Assert.True(success);
            Assert.NotNull(capturedPsi);
            Assert.EndsWith("notepad.exe", capturedPsi.FileName, StringComparison.OrdinalIgnoreCase);
            Assert.False(capturedPsi.UseShellExecute);
            Assert.Equal(string.Empty, capturedPsi.Arguments);
            var arg = Assert.Single(capturedPsi.ArgumentList);
            Assert.Contains(fileName, arg);
        }
        finally
        {
            LinkDetectionHelper.ProcessLauncher = null;
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(@"\\evil-server\share\file.txt", false)]
    [InlineData(@"\\192.168.1.100\payload.ps1", false)]
    [InlineData(@"//evil-server/share/file.txt", false)]
    [InlineData(@"\/evil-server\share\file.txt", false)]
    [InlineData(@"/\evil-server/share/file.txt", false)]
    [InlineData(@"\\?\UNC\evil-server\share\file.txt", false)]
    [InlineData(@"\\wsl$\Ubuntu\etc\hosts", true)]
    [InlineData(@"//wsl$/Ubuntu/etc/hosts", true)]
    [InlineData(@"\\wsl.localhost\Debian\home", true)]
    [InlineData(@"//wsl.localhost/Debian/home", true)]
    [InlineData(@"C:\Projects\app\main.cs", true)]
    [InlineData(@"./relative/path.txt", true)]
    public void IsSafeLocalPath_DistinguishesBetweenLocalAndRemoteUnc(string path, bool expectedSafe)
    {
        // Act
        var isSafe = LinkDetectionHelper.IsSafeLocalPath(path);

        // Assert
        Assert.Equal(expectedSafe, isSafe);
    }

    [Fact]
    public void TryResolveFilePath_PrefersTabWorkingDirectoryOverProcessCurrentDirectory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var hostFile = Directory.GetFiles(Environment.CurrentDirectory).FirstOrDefault();
        Assert.NotNull(hostFile);

        var fileName = Path.GetFileName(hostFile!);
        var tabFile = Path.Combine(tempDir, fileName);
        File.WriteAllText(tabFile, "tab copy");

        try
        {
            var resolved = LinkDetectionHelper.TryResolveFilePath(fileName, tempDir, out var fullPath);
            Assert.True(resolved);
            Assert.Equal(Path.GetFullPath(tabFile), fullPath);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void OpenTarget_LocalFileUri_ResolvesSafelyAndBlocksRemoteFileUri()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var scriptFile = Path.Combine(tempDir, "demo.ps1");
        File.WriteAllText(scriptFile, "Write-Host hi");

        ProcessStartInfo? capturedPsi = null;
        LinkDetectionHelper.ProcessLauncher = psi =>
        {
            capturedPsi = psi;
            return true;
        };

        try
        {
            var fileUri = new Uri(scriptFile).AbsoluteUri;
            Assert.True(LinkDetectionHelper.OpenTarget(fileUri));
            Assert.NotNull(capturedPsi);
            Assert.EndsWith("notepad.exe", capturedPsi!.FileName, StringComparison.OrdinalIgnoreCase);

            capturedPsi = null;
            Assert.False(LinkDetectionHelper.OpenTarget("file://evil-server/share/payload.exe"));
            Assert.Null(capturedPsi);

            // ExtractAllLinks must highlight verified local file:// URIs and MSBuild (line,col) paths,
            // while ignoring remote or non-existent file:// URIs.
            Assert.Empty(LinkDetectionHelper.ExtractAllLinks("file://evil-server/share/payload.exe"));
            Assert.Empty(LinkDetectionHelper.ExtractAllLinks("file:///C:/non_existent_multishell_file_12345.txt"));
            Assert.Single(LinkDetectionHelper.ExtractAllLinks($"See {fileUri} for details"));
            Assert.Single(LinkDetectionHelper.ExtractAllLinks($"{scriptFile}(12,4): warning CS0168"));
        }
        finally
        {
            LinkDetectionHelper.ProcessLauncher = null;
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void TryResolveFilePath_WithExplicitTabWorkingDirectory_DoesNotFallbackToProcessCwd()
    {
        var hostFile = Path.Combine(Environment.CurrentDirectory, $"multishell_host_only_{Guid.NewGuid():N}.txt");
        var tabDir = Path.Combine(Path.GetTempPath(), $"multishell_tab_empty_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tabDir);
        File.WriteAllText(hostFile, "host");

        try
        {
            var fileName = Path.GetFileName(hostFile);
            Assert.False(LinkDetectionHelper.TryResolveFilePath(fileName, tabDir, out _));
            Assert.True(LinkDetectionHelper.TryResolveFilePath(fileName, null, out _));
        }
        finally
        {
            if (File.Exists(hostFile)) File.Delete(hostFile);
            if (Directory.Exists(tabDir)) Directory.Delete(tabDir, true);
        }
    }
}
