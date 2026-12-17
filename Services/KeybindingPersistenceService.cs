using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Thread-safe, NativeAOT-compatible atomic JSON persistence for custom keybindings (%LocalAppData%\MultiShell\keybindings.json).
/// </summary>
public sealed class KeybindingPersistenceService : IKeybindingPersistenceService, IDisposable
{
    /// <summary>
    /// Shared process-wide instance targeting the default user keybindings file.
    /// </summary>
    public static KeybindingPersistenceService Default { get; } = new(isSingleton: true);

    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private readonly bool _isSingleton;
    private int _disposed;
    private int _activeOperations;
    private int _semaphoreDisposed;

    public KeybindingPersistenceService(string? customFilePath = null) : this(customFilePath, isSingleton: false)
    {
    }

    private KeybindingPersistenceService(string? customFilePath = null, bool isSingleton = false)
    {
        _isSingleton = isSingleton;
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = customFilePath;
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var appDir = Path.Combine(localAppData, "MultiShell");
            _filePath = Path.Combine(appDir, "keybindings.json");
        }
    }

    public async Task SaveConfigAsync(KeybindingsConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        BeginOperation();
        var acquired = false;
        try
        {
            await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            var json = JsonSerializer.Serialize(config, MultiShellJsonSerializerContext.Default.KeybindingsConfig);
            await AtomicFileHelper.WriteAllTextAtomicAsync(_filePath, json, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"[KeybindingPersistenceService.SaveConfigAsync] Failed to save keybindings to '{_filePath}': {ex.Message}");
        }
        finally
        {
            EndOperation(acquired);
        }
    }

    public async Task<KeybindingsConfig?> LoadConfigAsync(CancellationToken cancellationToken = default)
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

            return JsonSerializer.Deserialize(json, MultiShellJsonSerializerContext.Default.KeybindingsConfig);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"[KeybindingPersistenceService.LoadConfigAsync] Failed to load keybindings from '{_filePath}': {ex.Message}");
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
            throw new ObjectDisposedException(nameof(KeybindingPersistenceService));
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

    public void Dispose()
    {
        if (_isSingleton || Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        if (Volatile.Read(ref _activeOperations) == 0)
        {
            TryDisposeSemaphore();
        }
    }
}
