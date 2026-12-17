using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Persists and loads workspace tab states using JSON files in local app data.
/// Thread-safe and atomic to preserve exact tab order across parallel events and restarts.
/// </summary>
public class TabStatePersistenceService : ITabStatePersistenceService, IDisposable
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private int _disposed;
    private int _activeOperations;
    private int _semaphoreDisposed;

    public TabStatePersistenceService(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = customFilePath;
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var appDir = Path.Combine(localAppData, "MultiShell");
            _filePath = Path.Combine(appDir, "tabs_state.json");
        }
    }

    public async Task SaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default)
    {
        BeginOperation();
        var acquired = false;
        try
        {
            await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            var json = JsonSerializer.Serialize(state, MultiShellJsonSerializerContext.Default.WorkspaceState);
            await AtomicFileHelper.WriteAllTextAtomicAsync(_filePath, json, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save tab state: {ex.Message}");
        }
        finally
        {
            EndOperation(acquired);
        }
    }

    public async Task<WorkspaceState?> LoadStateAsync(CancellationToken cancellationToken = default)
    {
        BeginOperation();
        var acquired = false;
        try
        {
            await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var json = await AtomicFileHelper.ReadAllTextSharedAsync(_filePath, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            return JsonSerializer.Deserialize(json, MultiShellJsonSerializerContext.Default.WorkspaceState);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to load tab state: {ex.Message}");
            return null;
        }
        finally
        {
            EndOperation(acquired);
        }
    }

    private void BeginOperation()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        Interlocked.Increment(ref _activeOperations);
        if (Volatile.Read(ref _disposed) != 0)
        {
            EndOperation(acquired: false);
            throw new ObjectDisposedException(nameof(TabStatePersistenceService));
        }
    }

    private void EndOperation(bool acquired)
    {
        if (acquired)
        {
            _semaphore.Release();
        }
        if (Interlocked.Decrement(ref _activeOperations) == 0 && Volatile.Read(ref _disposed) != 0)
        {
            TryDisposeSemaphore();
        }
    }

    private void TryDisposeSemaphore()
    {
        if (Interlocked.Exchange(ref _semaphoreDisposed, 1) == 0)
        {
            _semaphore.Dispose();
        }
    }

    /// <summary>
    /// Releases internal synchronization primitives once all in-flight operations finish.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (Volatile.Read(ref _activeOperations) == 0)
        {
            TryDisposeSemaphore();
        }
    }
}
