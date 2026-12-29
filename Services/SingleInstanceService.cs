using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MultiShell.Services;

/// <summary>
/// Manages application single-instance enforcement using a system Mutex
/// and cross-process argument forwarding via asynchronous Named Pipes.
/// </summary>
public class SingleInstanceService : ISingleInstanceService
{
    public const string DefaultMutexName = @"Local\MultiShell_SingleInstance_Mutex";
    public const string DefaultPipeNamePrefix = "MultiShell_IPC_Pipe";
    internal static readonly UTF8Encoding IpcEncoding = new(encoderShouldEmitUTF8Identifier: false);

    public static string DefaultPipeName => $"{DefaultPipeNamePrefix}_{Environment.UserName.Replace('\\', '_')}";

    private readonly string _mutexName;
    private readonly string _pipeName;
    private readonly IStartupPathResolver _pathResolver;
    private readonly Mutex? _mutex;
    private readonly int _mutexOwnerThreadId;
    private readonly CancellationTokenSource _cts = new();
    private readonly Lock _pipeLock = new();
    private NamedPipeServerStream? _currentServer;
    private Task? _serverTask;
    private int _disposed;

    public bool IsFirstInstance { get; }

    public event Action<string?>? DirectoryOpenRequested;

    public SingleInstanceService(
        string? mutexName = null,
        string? pipeName = null,
        IStartupPathResolver? pathResolver = null)
    {
        _mutexName = !string.IsNullOrWhiteSpace(mutexName) ? mutexName : DefaultMutexName;
        _pipeName = !string.IsNullOrWhiteSpace(pipeName) ? pipeName : DefaultPipeName;
        _pathResolver = pathResolver ?? new StartupPathResolver();

        try
        {
            _mutex = new Mutex(true, _mutexName, out bool createdNew);
            IsFirstInstance = createdNew;
            if (createdNew)
            {
                _mutexOwnerThreadId = Environment.CurrentManagedThreadId;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or ApplicationException or WaitHandleCannotBeOpenedException)
        {
            // If mutex creation fails (e.g. access denied), treat as secondary instance
            System.Diagnostics.Debug.WriteLine($"[SingleInstanceService] Mutex creation failed: {ex.Message}");
            IsFirstInstance = false;
        }
    }

    private int _serverStarted;

    public void StartServer()
    {
        if (!IsFirstInstance || Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        if (Interlocked.Exchange(ref _serverStarted, 1) != 0)
        {
            return;
        }

        _serverTask = Task.Run(RunServerLoopAsync);
    }

    private const int MaxPipePayloadChars = 32768;

    private async Task RunServerLoopAsync()
    {
        try
        {
            while (Volatile.Read(ref _disposed) == 0 && !_cts.IsCancellationRequested)
            {
                if (!await AcceptNextConnectionAsync().ConfigureAwait(false))
                {
                    break;
                }
            }
        }
        catch (ObjectDisposedException)
        {
            // Shutdown disposed CancellationTokenSource concurrently
        }
    }

    private async Task<bool> AcceptNextConnectionAsync()
    {
        NamedPipeServerStream? server = null;
        try
        {
            server = new NamedPipeServerStream(
                _pipeName,
                PipeDirection.In,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

            if (!TrySetCurrentServer(server))
            {
                server.Dispose();
                return false;
            }

            await server.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);
            var targetDirectory = await ReadTargetDirectoryAsync(server).ConfigureAwait(false);
            try
            {
                DirectoryOpenRequested?.Invoke(targetDirectory);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SingleInstanceService] DirectoryOpenRequested subscriber failed: {ex.Message}");
            }
            return true;
        }
        catch (OperationCanceledException)
        {
            // Only stop the server loop when the service itself is shutting down/disposed;
            // a client read timeout (readCts) must not terminate the IPC server.
            return Volatile.Read(ref _disposed) == 0 && !_cts.IsCancellationRequested;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"[SingleInstanceService] Pipe accept error: {ex.Message}");
            return await DelayAfterPipeErrorAsync().ConfigureAwait(false);
        }
        finally
        {
            ClearCurrentServer(server);
            server?.Dispose();
        }
    }

    private bool TrySetCurrentServer(NamedPipeServerStream server)
    {
        lock (_pipeLock)
        {
            if (Volatile.Read(ref _disposed) != 0 || _cts.IsCancellationRequested) return false;
            _currentServer = server;
            return true;
        }
    }

    private void ClearCurrentServer(NamedPipeServerStream? server)
    {
        lock (_pipeLock)
        {
            if (_currentServer == server)
            {
                _currentServer = null;
            }
        }
    }

    private async Task<string?> ReadTargetDirectoryAsync(NamedPipeServerStream server)
    {
        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
        readCts.CancelAfter(TimeSpan.FromSeconds(5));

        using var reader = new StreamReader(server, IpcEncoding, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
        var builder = new StringBuilder();
        var buffer = new char[1024];

        while (builder.Length < MaxPipePayloadChars)
        {
            int maxToRead = Math.Min(buffer.Length, MaxPipePayloadChars - builder.Length);
            int charsRead = await reader.ReadAsync(buffer.AsMemory(0, maxToRead), readCts.Token).ConfigureAwait(false);
            if (charsRead == 0)
            {
                break;
            }
            builder.Append(buffer, 0, charsRead);
        }

        if (builder.Length >= MaxPipePayloadChars)
        {
            int extraRead = await reader.ReadAsync(buffer.AsMemory(0, 1), readCts.Token).ConfigureAwait(false);
            if (extraRead > 0)
            {
                System.Diagnostics.Debug.WriteLine($"[SingleInstanceService] Rejected oversized IPC payload (>{MaxPipePayloadChars} chars).");
                return null;
            }
        }

        var message = builder.ToString().TrimStart('\uFEFF').Trim();
        return string.IsNullOrWhiteSpace(message)
            ? null
            : _pathResolver.ResolveWorkingDirectory(message);
    }

    private async Task<bool> DelayAfterPipeErrorAsync()
    {
        if (Volatile.Read(ref _disposed) != 0 || _cts.IsCancellationRequested) return false;
        try
        {
            await Task.Delay(100, _cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            return false;
        }
    }

    public async Task<bool> SendArgsToFirstInstanceAsync(
        string[] args,
        string clientCurrentDirectory,
        int timeoutMs = 2000,
        CancellationToken cancellationToken = default)
    {
        var resolvedPath = _pathResolver.ResolveFromArgs(args, clientCurrentDirectory);
        bool allowLegacyFallback = string.Equals(_pipeName, DefaultPipeName, StringComparison.Ordinal);
        int clampedTimeout = Math.Max(1, timeoutMs);
        int primaryTimeout = allowLegacyFallback ? Math.Max(1, clampedTimeout / 2) : clampedTimeout;

        if (await TrySendToPipeAsync(_pipeName, resolvedPath, primaryTimeout, cancellationToken).ConfigureAwait(false))
        {
            return true;
        }

        // Backward compatibility fallback: only for the default user-isolated pipe, try legacy global pipe
        if (allowLegacyFallback)
        {
            int fallbackTimeout = Math.Max(1, clampedTimeout - primaryTimeout);
            return await TrySendToPipeAsync(DefaultPipeNamePrefix, resolvedPath, fallbackTimeout, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static async Task<bool> TrySendToPipeAsync(string pipeName, string? message, int timeoutMs, CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".",
                pipeName,
                PipeDirection.Out,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await client.ConnectAsync(timeoutMs, cancellationToken).ConfigureAwait(false);

            using var writer = new StreamWriter(client, IpcEncoding);
            await writer.WriteAsync((message ?? string.Empty).AsMemory(), cancellationToken).ConfigureAwait(false);
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"[SingleInstanceService] Failed to send args to pipe '{pipeName}': {ex.Message}");
            return false;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Ignore cancellation disposal errors
        }

        lock (_pipeLock)
        {
            try
            {
                _currentServer?.Dispose();
                _currentServer = null;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                System.Diagnostics.Debug.WriteLine($"[SingleInstanceService.Dispose] Pipe disposal ignored: {ex.Message}");
            }
        }

        if (_serverTask != null)
        {
            try
            {
                _serverTask.Wait(TimeSpan.FromMilliseconds(500));
            }
            catch (Exception ex) when (ex is AggregateException or OperationCanceledException or ObjectDisposedException)
            {
                System.Diagnostics.Debug.WriteLine($"[SingleInstanceService.Dispose] Server task wait ignored: {ex.Message}");
            }
        }

        if (IsFirstInstance && _mutex != null && Environment.CurrentManagedThreadId == _mutexOwnerThreadId)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (Exception ex) when (ex is ApplicationException or ObjectDisposedException)
            {
                // Mutex might not be held or already abandoned
                System.Diagnostics.Debug.WriteLine($"[SingleInstanceService.Dispose] Mutex release ignored: {ex.Message}");
            }
        }

        _mutex?.Dispose();
        if (_serverTask == null || _serverTask.IsCompleted)
        {
            _cts.Dispose();
        }
        else
        {
            _ = _serverTask.ContinueWith(
                static (_, state) => ((CancellationTokenSource)state!).Dispose(),
                _cts,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }
}
