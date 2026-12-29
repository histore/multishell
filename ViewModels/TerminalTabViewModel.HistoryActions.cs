using System;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.Input;
using MultiShell.Models;

namespace MultiShell.ViewModels;

/// <summary>
/// Partial class exposing history execution, insertion, directory navigation, and deletion commands.
/// </summary>
public partial class TerminalTabViewModel
{
    [RelayCommand]
    public void ExecuteHistoryCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return;

        var clean = command.Trim();
        var pane = ActivePane;
        var activeDir = !string.IsNullOrWhiteSpace(pane?.WorkingDirectory) ? pane.WorkingDirectory : WorkingDirectory;
        var activeShell = pane?.ShellType ?? ShellType;
        // Only PowerShell emits OSC 133;D completion hooks; avoid leaving non-integrated shells stuck in Running (REQ-UI-011).
        if (activeShell == ShellType.PowerShell)
        {
            MarkCommandStarted(clean, pane);
        }
        if (pane != null)
        {
            pane.PendingCommandDirectory = activeDir;
        }
        if (pane == null || ReferenceEquals(pane, _initialPane))
        {
            _pendingCommandDirectory = activeDir;
        }
        if (activeShell != ShellType.PowerShell)
        {
            if (pane != null && !ReferenceEquals(pane, _initialPane))
            {
                HandlePaneCommandExecuted(pane, clean);
            }
            else
            {
                OnSessionCommandExecuted(clean);
            }
            CheckForDirectoryChangeCommand(clean, pane);
        }

        var commandWithEnter = clean.EndsWith('\r') || clean.EndsWith('\n') ? clean : clean + "\r";
        var bytes = Encoding.UTF8.GetBytes(commandWithEnter);
        TrySendToActiveSession(bytes);
    }

    /// <summary>
    /// Inserts the history command into the active terminal prompt without executing it.
    /// </summary>
    [RelayCommand]
    public void PasteHistoryCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return;

        var clean = SanitizeSingleLineInputPayload(command.Trim());
        if (string.IsNullOrWhiteSpace(clean)) return;
        var bytes = Encoding.UTF8.GetBytes(clean);
        if (TrySendToActiveSession(bytes))
        {
            TrackInputBuffer(bytes);
        }
    }

    [RelayCommand]
    public void NavigateToHistoryDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;

        string command = BuildDirectoryNavigationCommand(directory, appendSubmitNewline: true);
        var pane = ActivePane;
        var activeShell = pane?.ShellType ?? ShellType;
        if (activeShell != ShellType.PowerShell)
        {
            CheckForDirectoryChangeCommand(command.Trim(), pane);
        }

        TrySendToActiveSession(Encoding.UTF8.GetBytes(command));
    }

    /// <summary>
    /// Inserts the directory navigation command into the active terminal prompt without executing it.
    /// </summary>
    [RelayCommand]
    public void PasteHistoryDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;

        string command = BuildDirectoryNavigationCommand(directory, appendSubmitNewline: false);
        var bytes = Encoding.UTF8.GetBytes(command);
        if (TrySendToActiveSession(bytes))
        {
            TrackInputBuffer(bytes);
        }
    }

    private bool TrySendToActiveSession(byte[] bytes)
    {
        var session = ActiveSession;
        if (session == null) return false;

        try
        {
            session.Send(bytes);
            return true;
        }
        catch (Exception ex) when (ex is IOException or System.ObjectDisposedException or System.InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"[TerminalTabViewModel.HistoryActions] ActiveSession.Send ignored: {ex.Message}");
            return false;
        }
    }

    private static string SanitizeSingleLineInputPayload(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (ch is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029')
            {
                continue;
            }
            if (!char.IsControl(ch))
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    private string BuildDirectoryNavigationCommand(string directory, bool appendSubmitNewline)
    {
        var cleanDir = Path.TrimEndingDirectorySeparator(SanitizeSingleLineInputPayload(directory.Trim()));
        string baseCommand = ShellType switch
        {
            ShellType.CMD => $"cd /d \"{cleanDir.Replace("\"", string.Empty)}\"",
            ShellType.WSL => $"cd \"{cleanDir.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("$", "\\$").Replace("`", "\\`")}\"",
            ShellType.NuShell => $"cd \"{cleanDir.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"",
            _ => $"Set-Location -LiteralPath \"{EscapePowerShellDoubleQuoted(cleanDir)}\""
        };

        if (!appendSubmitNewline)
        {
            return baseCommand;
        }

        return ShellType == ShellType.WSL ? baseCommand + "\n" : baseCommand + "\r";
    }

    private static string EscapePowerShellDoubleQuoted(string value)
    {
        return value
            .Replace("`", "``")
            .Replace("\"", "`\"")
            .Replace("$", "`$")
            .Replace("\u201C", "`\u201C")
            .Replace("\u201D", "`\u201D")
            .Replace("\u201E", "`\u201E");
    }

    [RelayCommand]
    public void NavigateToDirectory(string? directory) => NavigateToHistoryDirectory(directory);

    [RelayCommand]
    public void ExecuteGlobalItem(GlobalHistoryItem? item)
    {
        if (item == null) return;
        if (item.IsCommand)
        {
            ExecuteHistoryCommand(item.Text);
        }
        else
        {
            NavigateToHistoryDirectory(item.Text);
        }
    }

    [RelayCommand]
    public void PasteGlobalItem(GlobalHistoryItem? item)
    {
        if (item == null) return;
        if (item.IsCommand)
        {
            PasteHistoryCommand(item.Text);
        }
        else
        {
            PasteHistoryDirectory(item.Text);
        }
    }

    private static readonly char[] ShellMetacharacters =
        [' ', '\t', ';', '&', '|', '<', '>', '(', ')', '$', '`', '\'', '^', '%', '"'];

    /// <summary>
    /// Inserts a file or folder path into the active terminal prompt without a newline,
    /// automatically quoting the path if it contains spaces or shell metacharacters.
    /// </summary>
    [RelayCommand]
    public void InsertPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        var clean = SanitizeSingleLineInputPayload(path.Trim());
        if (string.IsNullOrWhiteSpace(clean)) return;

        var alreadyWrapped = clean.Length >= 2 && clean.StartsWith('"') && clean.EndsWith('"');
        var inner = alreadyWrapped ? clean[1..^1] : clean;
        string formatted;
        if (alreadyWrapped || inner.IndexOfAny(ShellMetacharacters) >= 0)
        {
            formatted = ShellType switch
            {
                ShellType.CMD => $"\"{inner.Replace("\"", string.Empty)}\"",
                ShellType.WSL => $"\"{inner.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("$", "\\$").Replace("`", "\\`")}\"",
                ShellType.NuShell => $"\"{inner.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"",
                _ => $"\"{EscapePowerShellDoubleQuoted(inner)}\""
            };
        }
        else
        {
            formatted = clean;
        }

        var bytes = Encoding.UTF8.GetBytes(formatted);
        if (TrySendToActiveSession(bytes))
        {
            TrackInputBuffer(bytes);
        }
        FocusTerminalRequested?.Invoke();
    }

    /// <summary>
    /// Deletes a recorded command from the current working directory's command history.
    /// </summary>
    [RelayCommand]
    public void DeleteCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return;
        _pathCommandHistoryService.RemoveCommand(WorkingDirectory, command);
    }

    /// <summary>
    /// Deletes a recorded directory from the shared visited directory history.
    /// </summary>
    [RelayCommand]
    public void DeleteDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory)) return;
        _directoryHistoryService.RemoveDirectory(directory);
    }

    /// <summary>
    /// Prunes directories that no longer exist on the local filesystem from the shared directory history.
    /// </summary>
    [RelayCommand]
    public void PruneDirectoryHistory()
    {
        _directoryHistoryService.PruneNonExistentDirectories();
    }

    /// <summary>
    /// Deletes a global history item (command across all paths, or directory from visited directories).
    /// </summary>
    [RelayCommand]
    public void DeleteGlobalItem(GlobalHistoryItem? item)
    {
        if (item == null) return;
        if (item.IsCommand)
        {
            _pathCommandHistoryService.RemoveFromAllPaths(item.Text);
        }
        else
        {
            _directoryHistoryService.RemoveDirectory(item.Text);
        }
    }
}
