using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MultiShell.Models;

namespace MultiShell.Services;

/// <summary>
/// Implements persistent terminal profile management.
/// </summary>
public class TerminalProfileService : ITerminalProfileService, IDisposable
{
    private readonly string _filePath;
    private readonly AsyncOperationGate _gate = new(nameof(TerminalProfileService));
    private readonly List<TerminalProfile> _profiles = new();
    private readonly Lock _profilesLock = new();
    private readonly ILocalizationService? _localizationService;

    public event Action? ProfilesChanged;

    public TerminalProfileService(string? customFilePath = null, ILocalizationService? localizationService = null)
    {
        _localizationService = localizationService;
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = customFilePath;
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var appDir = Path.Combine(localAppData, "MultiShell");
            _filePath = Path.Combine(appDir, "terminal_profiles.json");
        }

        LoadProfilesSynchronously();

        if (_localizationService != null)
        {
            _localizationService.LanguageChanged += OnLanguageChanged;
        }
    }

    private void OnLanguageChanged(string _)
    {
        if (_localizationService == null) return;

        bool updated = false;
        var localizedCmdName = _localizationService["Shell_CMD"];
        var builtInCmdId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        lock (_profilesLock)
        {
            for (int i = 0; i < _profiles.Count; i++)
            {
                var p = _profiles[i];
                if (p.IsBuiltIn && p.Id == builtInCmdId && !string.Equals(p.Name, localizedCmdName, StringComparison.Ordinal))
                {
                    _profiles[i] = p with { Name = localizedCmdName };
                    updated = true;
                }
            }
        }

        if (updated)
        {
            ProfilesChanged?.Invoke();
        }
    }

    private void LoadProfilesSynchronously()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                var json = reader.ReadToEnd();
                if (TryApplyLoadedProfiles(json))
                {
                    return;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"[TerminalProfileService.LoadProfilesSynchronously] Failed to load profiles from '{_filePath}': {ex.Message}");
        }

        var defaults = CreateDefaultProfiles();
        ReplaceProfiles(defaults);
    }

    private bool TryApplyLoadedProfiles(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;

        var loaded = JsonSerializer.Deserialize(json, MultiShellJsonSerializerContext.Default.ListTerminalProfile);
        if (loaded == null || loaded.Count == 0) return false;

        var validProfiles = loaded.Where(p => p != null).Select(NormalizeProfile).ToList();
        if (validProfiles.Count == 0) return false;

        ReplaceProfiles(validProfiles);
        return true;
    }

    private void ReplaceProfiles(IEnumerable<TerminalProfile> profiles)
    {
        lock (_profilesLock)
        {
            _profiles.Clear();
            _profiles.AddRange(profiles);
        }
    }

    public IReadOnlyList<TerminalProfile> GetProfiles()
    {
        lock (_profilesLock)
        {
            return _profiles.ToList();
        }
    }

    public TerminalProfile? GetProfile(Guid id)
    {
        lock (_profilesLock)
        {
            return _profiles.FirstOrDefault(p => p.Id == id);
        }
    }

    public async Task AddProfileAsync(TerminalProfile profile, CancellationToken cancellationToken = default)
    {
        await TryAddProfileAsync(profile, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> TryAddProfileAsync(TerminalProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var normalized = NormalizeProfile(profile);
        bool saved;
        using (await _gate.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            List<TerminalProfile> nextProfiles;
            lock (_profilesLock)
            {
                if (_profiles.Any(p => p.Id == normalized.Id))
                {
                    throw new InvalidOperationException($"A profile with ID '{normalized.Id}' already exists.");
                }
                nextProfiles = [.. _profiles, normalized];
            }
            saved = await SaveSnapshotAsync(nextProfiles, cancellationToken).ConfigureAwait(false);
            if (saved)
            {
                ReplaceProfiles(nextProfiles);
            }
        }
        if (saved)
        {
            ProfilesChanged?.Invoke();
        }
        return saved;
    }

    public async Task UpdateProfileAsync(TerminalProfile profile, CancellationToken cancellationToken = default)
    {
        await TryUpdateProfileAsync(profile, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> TryUpdateProfileAsync(TerminalProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var normalized = NormalizeProfile(profile);
        bool found = false;
        bool saved = false;
        using (await _gate.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            List<TerminalProfile>? nextProfiles = null;
            lock (_profilesLock)
            {
                var index = _profiles.FindIndex(p => p.Id == normalized.Id);
                if (index >= 0)
                {
                    nextProfiles = _profiles.ToList();
                    nextProfiles[index] = normalized;
                    found = true;
                }
            }
            if (found && nextProfiles != null)
            {
                saved = await SaveSnapshotAsync(nextProfiles, cancellationToken).ConfigureAwait(false);
                if (saved)
                {
                    ReplaceProfiles(nextProfiles);
                }
            }
        }
        if (saved)
        {
            ProfilesChanged?.Invoke();
        }
        return saved;
    }

    public async Task<bool> DeleteProfileAsync(Guid id, CancellationToken cancellationToken = default)
    {
        bool removed = false;
        using (await _gate.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            List<TerminalProfile>? nextProfiles = null;
            lock (_profilesLock)
            {
                var index = _profiles.FindIndex(p => p.Id == id);
                if (index >= 0)
                {
                    nextProfiles = _profiles.ToList();
                    nextProfiles.RemoveAt(index);
                    removed = true;
                }
            }
            if (removed && nextProfiles != null)
            {
                removed = await SaveSnapshotAsync(nextProfiles, cancellationToken).ConfigureAwait(false);
                if (removed)
                {
                    ReplaceProfiles(nextProfiles);
                }
            }
        }
        if (removed)
        {
            ProfilesChanged?.Invoke();
        }
        return removed;
    }

    public async Task ResetToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        bool saved;
        using (await _gate.EnterAsync(cancellationToken).ConfigureAwait(false))
        {
            var defaults = CreateDefaultProfiles();
            saved = await SaveSnapshotAsync(defaults, cancellationToken).ConfigureAwait(false);
            if (saved)
            {
                ReplaceProfiles(defaults);
            }
        }
        if (saved)
        {
            ProfilesChanged?.Invoke();
        }
    }

    public async Task LoadProfilesAsync(CancellationToken cancellationToken = default)
    {
        bool loaded = false;
        try
        {
            using var _ = await _gate.EnterAsync(cancellationToken).ConfigureAwait(false);
            if (!File.Exists(_filePath))
            {
                return;
            }

            var json = await AtomicFileHelper.ReadAllTextSharedAsync(_filePath, cancellationToken).ConfigureAwait(false);
            loaded = TryApplyLoadedProfiles(json);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"[TerminalProfileService.LoadProfilesAsync] Failed to load profiles from '{_filePath}': {ex.Message}");
            return;
        }

        if (loaded)
        {
            ProfilesChanged?.Invoke();
        }
    }

    public static string GetDefaultWorkingDirectory()
    {
        var userDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return !string.IsNullOrWhiteSpace(userDir) ? userDir : Environment.CurrentDirectory;
    }

    private static TerminalProfile NormalizeProfile(TerminalProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.WorkingDirectory))
        {
            return profile with { WorkingDirectory = GetDefaultWorkingDirectory() };
        }
        return profile;
    }

    internal static string? GetDefaultBuiltInExecutable(ShellType shellType) => shellType switch
    {
        ShellType.PowerShell => ShellDiscoveryService.ResolveExecutable("pwsh.exe")
            ?? ShellDiscoveryService.ResolveExecutable("powershell.exe")
            ?? "powershell.exe",
        ShellType.CMD => ShellDiscoveryService.ResolveExecutable("cmd.exe") ?? "cmd.exe",
        ShellType.WSL => ShellDiscoveryService.ResolveExecutable("wsl.exe"),
        ShellType.NuShell => ShellDiscoveryService.ResolveExecutable("nu.exe"),
        _ => null
    };

    internal static string? GetDefaultBuiltInArguments(ShellType shellType) => shellType switch
    {
        ShellType.PowerShell => "-NoLogo",
        _ => null
    };

    private List<TerminalProfile> CreateDefaultProfiles()
    {
        var defaultDir = GetDefaultWorkingDirectory();
        var pwshPath = ShellDiscoveryService.ResolveExecutable("pwsh.exe");
        var psExe = GetDefaultBuiltInExecutable(ShellType.PowerShell)!;
        var cmdExe = GetDefaultBuiltInExecutable(ShellType.CMD)!;

        var list = new List<TerminalProfile>
        {
            new(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                pwshPath != null ? "PowerShell 7" : "Windows PowerShell",
                psExe,
                Arguments: GetDefaultBuiltInArguments(ShellType.PowerShell),
                WorkingDirectory: defaultDir,
                IconTag: "PS",
                ShellType: ShellType.PowerShell,
                IsBuiltIn: true),
            new(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                _localizationService?["Shell_CMD"] ?? "Command Prompt",
                cmdExe,
                Arguments: GetDefaultBuiltInArguments(ShellType.CMD),
                WorkingDirectory: defaultDir,
                IconTag: "CMD",
                ShellType: ShellType.CMD,
                IsBuiltIn: true)
        };

        TryAddOptionalProfile(list, "33333333-3333-3333-3333-333333333333", "WSL (Linux)", "WSL", ShellType.WSL, defaultDir);
        TryAddOptionalProfile(list, "44444444-4444-4444-4444-444444444444", "NuShell", "NU", ShellType.NuShell, defaultDir);

        return list;
    }

    private static void TryAddOptionalProfile(
        List<TerminalProfile> profiles,
        string id,
        string name,
        string iconTag,
        ShellType shellType,
        string defaultDir)
    {
        var resolvedPath = GetDefaultBuiltInExecutable(shellType);
        if (resolvedPath == null) return;

        profiles.Add(new TerminalProfile(
            Guid.Parse(id),
            name,
            resolvedPath,
            Arguments: GetDefaultBuiltInArguments(shellType),
            WorkingDirectory: defaultDir,
            IconTag: iconTag,
            ShellType: shellType,
            IsBuiltIn: true));
    }

    private async Task<bool> SaveSnapshotAsync(List<TerminalProfile> profilesSnapshot, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(profilesSnapshot, MultiShellJsonSerializerContext.Default.ListTerminalProfile);
            await AtomicFileHelper.WriteAllTextAtomicAsync(_filePath, json, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to save terminal profiles: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Releases event subscriptions and internal synchronization primitives once all in-flight operations finish.
    /// </summary>
    public void Dispose()
    {
        if (_localizationService != null)
        {
            _localizationService.LanguageChanged -= OnLanguageChanged;
        }

        _gate.Dispose();
    }
}
