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
    public static KeybindingPersistenceService Default { get; } = new();

    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private int _disposed;

    public KeybindingPersistenceService(string? customFilePath = null)
    {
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
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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
            _semaphore.Release();
        }
    }

    public async Task<KeybindingsConfig?> LoadConfigAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var json = await File.ReadAllTextAsync(_filePath, cancellationToken).ConfigureAwait(false);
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
            _semaphore.Release();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _semaphore.Dispose();
    }
}
