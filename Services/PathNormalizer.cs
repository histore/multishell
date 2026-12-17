using System;
using System.Collections.Generic;
using System.IO;

namespace MultiShell.Services;

/// <summary>
/// Provides unified path normalization, case-sensitivity-aware comparison, and timestamp helpers across all services.
/// </summary>
public static class PathNormalizer
{
    /// <summary>
    /// Comparer treating POSIX/WSL '/' paths as case-sensitive (Ordinal) and Windows paths as case-insensitive (OrdinalIgnoreCase).
    /// </summary>
    public static IEqualityComparer<string> PathComparer { get; } = new PathCaseAwareComparer();

    /// <summary>
    /// Determines whether a path represents a POSIX-style root/absolute path (not a forward-slash UNC //server/share).
    /// </summary>
    public static bool IsPosixPath(string? path)
        => !string.IsNullOrWhiteSpace(path) && path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal);

    /// <summary>
    /// Compares two normalized paths with POSIX case sensitivity and Windows case insensitivity.
    /// </summary>
    public static bool PathsEqual(string? left, string? right)
        => PathComparer.Equals(left ?? string.Empty, right ?? string.Empty);

    /// <summary>
    /// Generates a strictly monotonic UTC timestamp to ensure sequential history ordering.
    /// </summary>
    internal static DateTime NextMonotonicTimestamp(ref DateTime lastTimestamp)
    {
        var now = DateTime.UtcNow;
        if (now <= lastTimestamp)
        {
            now = lastTimestamp.AddTicks(1);
        }
        lastTimestamp = now;
        return now;
    }

    private sealed class PathCaseAwareComparer : IEqualityComparer<string>
    {
        public bool Equals(string? x, string? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null) return false;
            var comparison = (IsPosixPath(x) || IsPosixPath(y))
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;
            return string.Equals(x, y, comparison);
        }

        public int GetHashCode(string obj)
            => IsPosixPath(obj)
                ? StringComparer.Ordinal.GetHashCode(obj)
                : StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }
    /// <summary>
    /// Normalizes a directory path for consistent comparison and display.
    /// Resolves full paths where possible, trims whitespace, and strips non-root trailing directory separators.
    /// If <paramref name="fallbackToCurrentDirectory"/> is true and path is null/whitespace, returns the normalized current working directory.
    /// Otherwise returns string.Empty.
    /// </summary>
    public static string Normalize(string? path, bool fallbackToCurrentDirectory = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            if (!fallbackToCurrentDirectory)
            {
                return string.Empty;
            }

            var current = Directory.GetCurrentDirectory();
            var currentRoot = Path.GetPathRoot(current);
            if (!string.Equals(current, currentRoot, StringComparison.OrdinalIgnoreCase))
            {
                current = current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            return current;
        }

        var trimmed = path.Trim();
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            var normalizedPosix = trimmed.TrimEnd('/');
            return string.IsNullOrEmpty(normalizedPosix) ? "/" : normalizedPosix;
        }

        try
        {
            var fullPath = Path.GetFullPath(trimmed);
            var root = Path.GetPathRoot(fullPath);
            if (!string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase))
            {
                fullPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            return fullPath;
        }
        catch (Exception ex) when (ex is ArgumentException or PathTooLongException or NotSupportedException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            System.Diagnostics.Debug.WriteLine($"[PathNormalizer.Normalize] Normalization failed for '{path}': {ex.Message}");
            return trimmed.TrimEnd('\\', '/');
        }
    }

    /// <summary>
    /// Checks if a directory path exists on disk, or if it represents a POSIX or WSL path that cannot be resolved via standard Windows filesystem APIs.
    /// </summary>
    public static bool DirectoryExistsOrNonWindows(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        // Do not prune POSIX / WSL paths on Windows (reject forward-slash UNC //server/share)
        if ((path.StartsWith('/') && !path.StartsWith("//", StringComparison.Ordinal)) ||
            path.StartsWith(@"\\wsl$\", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(@"\\wsl.localhost\", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!LinkDetectionHelper.IsSafeLocalPath(path))
        {
            return false;
        }

        return Directory.Exists(path);
    }
}
