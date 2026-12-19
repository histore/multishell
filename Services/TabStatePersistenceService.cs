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
    private readonly AsyncOperationGate _gate = new(nameof(TabStatePersistenceService));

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
        await TrySaveStateAsync(state, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> TrySaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default)
    {
        try
        {
            using var _ = await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
            var json = JsonSerializer.Serialize(state, MultiShellJsonSerializerContext.Default.WorkspaceState);
            await AtomicFileHelper.WriteAllTextAtomicAsync(_filePath, json, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save tab state: {ex.Message}");
            return false;
        }
    }

    public async Task<WorkspaceState?> LoadStateAsync(CancellationToken cancellationToken = default)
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
    }

    /// <summary>
    /// Releases internal synchronization primitives once all in-flight operations finish.
    /// </summary>
    public void Dispose() => _gate.Dispose();
}
