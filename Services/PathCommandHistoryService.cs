using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace MultiShell.Services;

/// <summary>
/// Thread-safe in-memory service maintaining command history grouped by normalized directory paths.
/// Enforces a maximum of 100 entries per path with FIFO pruning, immediate MRU deduplication,
/// and exit-time validation against the local filesystem.
/// </summary>
public class PathCommandHistoryService : IPathCommandHistoryService
{
    public const int MaxHistoryPerPath = 100;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, List<string>> _pathHistories = new(PathNormalizer.PathComparer);
    private readonly List<string> _globalCommands = new();
    private readonly Dictionary<string, DateTime> _commandTimestamps = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _commandRefCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _pathVersions = new(PathNormalizer.PathComparer);
    private long _nextPathVersion;
    private DateTime _lastRecordedTimestamp = DateTime.MinValue;

    /// <inheritdoc />
    public event Action<string>? HistoryChangedForPath;

    private DateTime GetMonotonicTimestamp() => PathNormalizer.NextMonotonicTimestamp(ref _lastRecordedTimestamp);

    /// <summary>
    /// Normalizes a directory path for consistent lookups across shells and platforms.
    /// Resolves full paths, normalizes directory separators, and strips non-root trailing separators.
    /// </summary>
    public static string NormalizePath(string? path) => PathNormalizer.Normalize(path, fallbackToCurrentDirectory: true);

    /// <inheritdoc />
    public IReadOnlyList<string> GetHistory(string? path)
    {
        var normalizedPath = NormalizePath(path);
        if (string.IsNullOrEmpty(normalizedPath))
        {
            return Array.Empty<string>();
        }

        lock (_lock)
        {
            if (_pathHistories.TryGetValue(normalizedPath, out var list))
            {
                return list.ToArray();
            }
        }

        return Array.Empty<string>();
    }

    /// <inheritdoc />
    public IReadOnlyList<(string Command, DateTime LastUsedAt)> GetHistoryWithTimestamps(string? path)
    {
        var normalizedPath = NormalizePath(path);
        if (string.IsNullOrEmpty(normalizedPath))
        {
            return Array.Empty<(string, DateTime)>();
        }

        lock (_lock)
        {
            if (_pathHistories.TryGetValue(normalizedPath, out var list))
            {
                var result = new List<(string Command, DateTime LastUsedAt)>(list.Count);
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    var cmd = list[i];
                    var time = _commandTimestamps.TryGetValue(cmd, out var dt) ? dt : DateTime.MinValue;
                    result.Add((cmd, time));
                }
                return result;
            }
        }

        return Array.Empty<(string, DateTime)>();
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetAllCommands()
    {
        lock (_lock)
        {
            var result = new List<string>(_globalCommands.Count);
            for (var i = _globalCommands.Count - 1; i >= 0; i--)
            {
                result.Add(_globalCommands[i]);
            }
            return result;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<(string Command, DateTime LastUsedAt)> GetAllCommandsWithTimestamps()
    {
        lock (_lock)
        {
            var result = new List<(string Command, DateTime LastUsedAt)>(_globalCommands.Count);
            for (var i = _globalCommands.Count - 1; i >= 0; i--)
            {
                var cmd = _globalCommands[i];
                var time = _commandTimestamps.TryGetValue(cmd, out var dt) ? dt : DateTime.MinValue;
                result.Add((cmd, time));
            }
            return result;
        }
    }

    /// <inheritdoc />
    public void RecordCommand(string? path, string command)
    {
        if (string.IsNullOrWhiteSpace(command) || ShellCommandFilter.IsInternalConfigurationCommand(command))
        {
            return;
        }

        var normalizedPath = NormalizePath(path);
        if (string.IsNullOrEmpty(normalizedPath))
        {
            return;
        }

        var sanitizedCommand = ShellCommandFilter.SanitizeCommandForHistory(command);
        if (string.IsNullOrWhiteSpace(sanitizedCommand))
        {
            return;
        }

        lock (_lock)
        {
            if (!_pathHistories.TryGetValue(normalizedPath, out var list))
            {
                list = new List<string>();
                _pathHistories[normalizedPath] = list;
            }

            AppendCommandLocked(list, sanitizedCommand);
            _pathVersions[normalizedPath] = ++_nextPathVersion;
        }

        // Notify subscribers outside lock to avoid deadlocks
        HistoryChangedForPath?.Invoke(normalizedPath);
    }

    private void AppendCommandLocked(List<string> list, string command)
    {
        // Remove existing instance to push this entry to the newest position (MRU)
        bool alreadyInPath = list.Remove(command);
        list.Add(command);
        if (!alreadyInPath)
        {
            _commandRefCounts[command] = _commandRefCounts.GetValueOrDefault(command) + 1;
        }

        _globalCommands.Remove(command);
        _globalCommands.Add(command);
        _commandTimestamps[command] = GetMonotonicTimestamp();

        // Cap at MaxHistoryPerPath (FIFO pruning: oldest entries are removed first)
        while (list.Count > MaxHistoryPerPath)
        {
            var evicted = list[0];
            list.RemoveAt(0);
            RemoveFromGlobalIfUnusedLocked(evicted);
        }
    }

    private void RemoveFromGlobalIfUnusedLocked(string command)
    {
        if (!_commandRefCounts.TryGetValue(command, out int count))
        {
            return;
        }

        if (count <= 1)
        {
            _commandRefCounts.Remove(command);
            _globalCommands.Remove(command);
            _commandTimestamps.Remove(command);
        }
        else
        {
            _commandRefCounts[command] = count - 1;
        }
    }

    /// <inheritdoc />
    public void PruneNonExistentPaths() => PruneNonExistentPaths(DirectoryHistoryService.DirectoryExistsOrNonWindows);

    internal void PruneNonExistentPaths(Func<string, bool> directoryExists)
    {
        List<(string Key, long Version)> candidateKeys;
        lock (_lock)
        {
            candidateKeys = new List<(string Key, long Version)>(_pathHistories.Count);
            foreach (var key in _pathHistories.Keys)
            {
                candidateKeys.Add((key, _pathVersions.GetValueOrDefault(key)));
            }
        }

        // Perform filesystem Directory.Exists checks outside the lock to prevent stalling on slow/disconnected drives
        var keysToRemove = candidateKeys
            .Where(entry => string.IsNullOrWhiteSpace(entry.Key) || !directoryExists(entry.Key))
            .ToList();

        if (keysToRemove.Count == 0)
        {
            return;
        }

        lock (_lock)
        {
            foreach (var (key, snapshotVersion) in keysToRemove)
            {
                // Skip keys updated concurrently after the snapshot so newly recorded commands are never lost
                if (_pathVersions.GetValueOrDefault(key) != snapshotVersion)
                {
                    continue;
                }

                if (_pathHistories.Remove(key, out var removedList))
                {
                    _pathVersions.Remove(key);
                    foreach (var cmd in removedList)
                    {
                        RemoveFromGlobalIfUnusedLocked(cmd);
                    }
                }
            }
        }
    }

    /// <inheritdoc />
    public bool RemoveCommand(string? path, string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;

        var normalizedPath = NormalizePath(path);
        if (string.IsNullOrEmpty(normalizedPath)) return false;

        bool removed = false;
        lock (_lock)
        {
            if (_pathHistories.TryGetValue(normalizedPath, out var list))
            {
                removed = list.Remove(command);
                if (list.Count == 0)
                {
                    _pathHistories.Remove(normalizedPath);
                }
            }

            if (removed)
            {
                RemoveFromGlobalIfUnusedLocked(command);
            }
        }

        if (removed)
        {
            HistoryChangedForPath?.Invoke(normalizedPath);
        }

        return removed;
    }

    /// <inheritdoc />
    public bool RemoveFromAllPaths(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;

        var affectedPaths = new List<string>();
        bool removedAny = false;

        lock (_lock)
        {
            foreach (var (path, list) in _pathHistories)
            {
                if (list.Remove(command))
                {
                    affectedPaths.Add(path);
                    removedAny = true;
                }
            }

            foreach (var path in affectedPaths)
            {
                if (_pathHistories.TryGetValue(path, out var list) && list.Count == 0)
                {
                    _pathHistories.Remove(path);
                }
            }

            if (_globalCommands.Remove(command))
            {
                removedAny = true;
            }
            _commandTimestamps.Remove(command);
            _commandRefCounts.Remove(command);
        }

        if (removedAny && affectedPaths.Count > 0)
        {
            foreach (var path in affectedPaths)
            {
                HistoryChangedForPath?.Invoke(path);
            }
        }

        return removedAny;
    }

    /// <inheritdoc />
    public Dictionary<string, List<string>> ExportAll()
    {
        lock (_lock)
        {
            var export = new Dictionary<string, List<string>>(_pathHistories.Count, PathNormalizer.PathComparer);
            foreach (var (key, list) in _pathHistories)
            {
                export[key] = new List<string>(list);
            }
            return export;
        }
    }

    /// <inheritdoc />
    public void ImportAll(IDictionary<string, List<string>>? data)
    {
        if (data == null || data.Count == 0)
        {
            return;
        }

        var importedPaths = new List<string>();
        lock (_lock)
        {
            foreach (var (path, commands) in data)
            {
                var normalizedPath = NormalizePath(path);
                ImportCommandsForPath(path, commands);
                if (!string.IsNullOrEmpty(normalizedPath) && commands != null)
                {
                    _pathVersions[normalizedPath] = ++_nextPathVersion;
                    importedPaths.Add(normalizedPath);
                }
            }
        }

        foreach (var path in importedPaths)
        {
            HistoryChangedForPath?.Invoke(path);
        }
    }

    private void ImportCommandsForPath(string path, List<string>? commands)
    {
        var normalizedPath = NormalizePath(path);
        if (string.IsNullOrEmpty(normalizedPath) || commands == null)
        {
            return;
        }

        if (!_pathHistories.TryGetValue(normalizedPath, out var list))
        {
            list = new List<string>();
            _pathHistories[normalizedPath] = list;
        }

        foreach (var cmd in commands)
        {
            if (string.IsNullOrWhiteSpace(cmd) || ShellCommandFilter.IsInternalConfigurationCommand(cmd))
            {
                continue;
            }

            var sanitizedCmd = ShellCommandFilter.SanitizeCommandForHistory(cmd);
            if (!string.IsNullOrWhiteSpace(sanitizedCmd))
            {
                AppendCommandLocked(list, sanitizedCmd);
            }
        }
    }
}
