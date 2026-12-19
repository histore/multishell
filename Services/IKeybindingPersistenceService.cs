using System.Threading;
using System.Threading.Tasks;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Persists and loads user keybinding overrides from %LocalAppData%\MultiShell\keybindings.json.
/// </summary>
public interface IKeybindingPersistenceService
{
    /// <summary>
    /// Loads the persisted keybindings configuration, or returns null when absent or invalid.
    /// </summary>
    Task<KeybindingsConfig?> LoadConfigAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the keybindings configuration atomically to disk.
    /// </summary>
    Task SaveConfigAsync(KeybindingsConfig config, CancellationToken cancellationToken = default);

    /// <summary>
    /// Attempts to save the keybindings configuration and returns whether the write succeeded.
    /// </summary>
    async Task<bool> TrySaveConfigAsync(KeybindingsConfig config, CancellationToken cancellationToken = default)
    {
        await SaveConfigAsync(config, cancellationToken).ConfigureAwait(false);
        return true;
    }
}
