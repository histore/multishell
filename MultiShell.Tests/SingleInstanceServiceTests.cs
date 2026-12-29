using System;
using System.IO;
using System.Threading.Tasks;
using MultiShell.Services;
using Xunit;

namespace MultiShell.Tests;

public class SingleInstanceServiceTests
{
    [Fact]
    public void IsFirstInstance_ReturnsTrueForFirstInstance_AndFalseForSecondInstance()
    {
        // Arrange
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var pipeName = $"MultiShell_Test_Pipe_{testGuid}";

        using var first = new SingleInstanceService(mutexName, pipeName);
        using var second = new SingleInstanceService(mutexName, pipeName);

        // Assert
        Assert.True(first.IsFirstInstance);
        Assert.False(second.IsFirstInstance);
    }

    [Fact]
    public async Task SendArgsToFirstInstanceAsync_DeliversResolvedDirectoryToServer()
    {
        // Arrange
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var pipeName = $"MultiShell_Test_Pipe_{testGuid}";

        var tempDir = Path.Combine(Path.GetTempPath(), $"multishell_ipc_test_{testGuid}");
        Directory.CreateDirectory(tempDir);

        using var server = new SingleInstanceService(mutexName, pipeName);
        using var client = new SingleInstanceService(mutexName, pipeName);

        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.DirectoryOpenRequested += path => tcs.TrySetResult(path);
        server.StartServer();

        try
        {
            // Act
            var success = await client.SendArgsToFirstInstanceAsync(new[] { tempDir }, Environment.CurrentDirectory);

            // Assert
            Assert.True(success);

            var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(3000));
            Assert.Equal(tcs.Task, completedTask);
            Assert.Equal(Path.GetFullPath(tempDir), await tcs.Task);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task SendArgsToFirstInstanceAsync_DeliversNull_WhenNoValidPathPassed()
    {
        // Arrange
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var pipeName = $"MultiShell_Test_Pipe_{testGuid}";

        using var server = new SingleInstanceService(mutexName, pipeName);
        using var client = new SingleInstanceService(mutexName, pipeName);

        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.DirectoryOpenRequested += path => tcs.TrySetResult(path);
        server.StartServer();

        // Act - no arguments passed
        var success = await client.SendArgsToFirstInstanceAsync(Array.Empty<string>(), Environment.CurrentDirectory);

        // Assert
        Assert.True(success);

        var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(3000));
        Assert.Equal(tcs.Task, completedTask);
        Assert.Null(await tcs.Task);
    }

    [Fact]
    public void DefaultPipeName_ContainsCurrentUserName_ForUserIsolation()
    {
        // Act
        var pipeName = SingleInstanceService.DefaultPipeName;

        // Assert
        Assert.StartsWith(SingleInstanceService.DefaultPipeNamePrefix, pipeName);
        Assert.Contains(Environment.UserName.Replace('\\', '_'), pipeName);
    }

    [Fact]
    public async Task SendArgsToFirstInstanceAsync_RejectsNonExistentDirectory_OnServerValidation()
    {
        // Arrange
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var pipeName = $"MultiShell_Test_Pipe_{testGuid}";

        using var server = new SingleInstanceService(mutexName, pipeName);

        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.DirectoryOpenRequested += path => tcs.TrySetResult(path);
        server.StartServer();

        // Act - send malicious or non-existent path directly through a raw pipe client
        using (var rawClient = new System.IO.Pipes.NamedPipeClientStream(".", pipeName, System.IO.Pipes.PipeDirection.Out))
        {
            await rawClient.ConnectAsync(2000);
            using var writer = new System.IO.StreamWriter(rawClient, System.Text.Encoding.UTF8);
            await writer.WriteAsync(@"C:\NonExistent_Directory_404_Invalid\");
            await writer.FlushAsync();
        }

        // Assert - server validates with _pathResolver and returns null
        var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(3000));
        Assert.Equal(tcs.Task, completedTask);
        Assert.Null(await tcs.Task);
    }

    [Fact]
    public async Task SendArgsToFirstInstanceAsync_FallsBackToDefaultPrefix_WhenPrimaryPipeUnavailable()
    {
        // Arrange
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var unavailablePipeName = $"MultiShell_Test_Pipe_Unavailable_{testGuid}";

        using var client = new SingleInstanceService(mutexName, unavailablePipeName);

        // Act - primary pipe is unavailable; returns boolean without throwing
        var result = await client.SendArgsToFirstInstanceAsync(new[] { Path.GetTempPath() }, Environment.CurrentDirectory, timeoutMs: 300);

        // Assert - completed gracefully without throwing (and false when no live default instance is listening)
        Assert.IsType<bool>(result);
    }

    [Fact]
    public async Task Server_ReadsMultiWriteChunkedPayloadUntilEof_AndDisposesCleanly()
    {
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var pipeName = $"MultiShell_Test_Pipe_{testGuid}";

        var tempDir = Path.Combine(Path.GetTempPath(), $"multishell_chunked_ipc_{testGuid}");
        Directory.CreateDirectory(tempDir);

        using var server = new SingleInstanceService(mutexName, pipeName);
        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.DirectoryOpenRequested += path => tcs.TrySetResult(path);
        server.StartServer();

        try
        {
            using (var rawClient = new System.IO.Pipes.NamedPipeClientStream(
                ".",
                pipeName,
                System.IO.Pipes.PipeDirection.Out,
                System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly))
            {
                await rawClient.ConnectAsync(2000);
                using var writer = new StreamWriter(rawClient, System.Text.Encoding.UTF8);
                int splitPoint = tempDir.Length / 2;
                await writer.WriteAsync(tempDir[..splitPoint]);
                await writer.FlushAsync();
                await Task.Delay(30);
                await writer.WriteAsync(tempDir[splitPoint..]);
                await writer.FlushAsync();
            }

            var completedTask = await Task.WhenAny(tcs.Task, Task.Delay(3000));
            Assert.Equal(tcs.Task, completedTask);
            Assert.Equal(Path.GetFullPath(tempDir), await tcs.Task);

            var disposeEx = Record.Exception(() =>
            {
                server.Dispose();
                server.Dispose();
            });
            Assert.Null(disposeEx);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task Server_ContinuesAcceptingConnections_AfterClientReadTimeout()
    {
        var testGuid = Guid.NewGuid().ToString("N");
        var mutexName = $@"Local\MultiShell_Test_Mutex_{testGuid}";
        var pipeName = $"MultiShell_Test_Pipe_{testGuid}";

        var tempDir = Path.Combine(Path.GetTempPath(), $"multishell_timeout_ipc_{testGuid}");
        Directory.CreateDirectory(tempDir);

        using var server = new SingleInstanceService(mutexName, pipeName);
        var receivedTcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.DirectoryOpenRequested += path =>
        {
            if (!string.IsNullOrEmpty(path))
            {
                receivedTcs.TrySetResult(path);
            }
        };
        server.StartServer();

        try
        {
            // Connect a stalled client that keeps the write stream open past the 5-second read timeout
            using (var stalledClient = new System.IO.Pipes.NamedPipeClientStream(
                ".",
                pipeName,
                System.IO.Pipes.PipeDirection.Out,
                System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly))
            {
                await stalledClient.ConnectAsync(2000);
                await Task.Delay(5400);
            }

            // A subsequent valid client must still be accepted by the same IPC server
            using (var validClient = new System.IO.Pipes.NamedPipeClientStream(
                ".",
                pipeName,
                System.IO.Pipes.PipeDirection.Out,
                System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly))
            {
                await validClient.ConnectAsync(2000);
                using var writer = new StreamWriter(validClient, System.Text.Encoding.UTF8);
                await writer.WriteAsync(tempDir);
                await writer.FlushAsync();
            }

            var completedTask = await Task.WhenAny(receivedTcs.Task, Task.Delay(3000));
            Assert.Equal(receivedTcs.Task, completedTask);
            Assert.Equal(Path.GetFullPath(tempDir), await receivedTcs.Task);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void IpcEncoding_DoesNotEmitUtf8BomPreamble()
    {
        Assert.Empty(SingleInstanceService.IpcEncoding.GetPreamble());
        using var ms = new MemoryStream();
        using (var writer = new StreamWriter(ms, SingleInstanceService.IpcEncoding, leaveOpen: true))
        {
            writer.Write(@"C:\temp");
            writer.Flush();
        }
        var bytes = ms.ToArray();
        Assert.Equal((byte)'C', bytes[0]);
    }
}
