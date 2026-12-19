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
    private readonly AsyncOperationGate _gate = new(nameof(KeybindingPersistenceService));
    private readonly bool _isSingleton;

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
        await TrySaveConfigAsync(config, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> TrySaveConfigAsync(KeybindingsConfig config, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);
        try
        {
            using var _ = await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
            var json = JsonSerializer.Serialize(config, MultiShellJsonSerializerContext.Default.KeybindingsConfig);
            await AtomicFileHelper.WriteAllTextAtomicAsync(_filePath, json, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"[KeybindingPersistenceService.SaveConfigAsync] Failed to save keybindings to '{_filePath}': {ex.Message}");
            return false;
        }
    }

    public async Task<KeybindingsConfig?> LoadConfigAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var _ = await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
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
    }

    public void Dispose()
    {
        if (_isSingleton)
        {
            return;
        }

        _gate.Dispose();
    }
}
