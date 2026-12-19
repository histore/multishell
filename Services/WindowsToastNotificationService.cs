using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MultiShell.Services;

/// <summary>
/// Platform-native desktop notification service for Windows (REQ-TERM-012, FEAT-UI-012).
/// Dispatches toast notifications for long-running processes with one-shot activation tracking.
/// </summary>
public sealed class WindowsToastNotificationService : IToastNotificationService, IDisposable
{
    private const long ActivationTtlMs = 300_000;

    private readonly ILocalizationService? _localizationService;
    private readonly ConcurrentDictionary<Guid, (Action Callback, long CreatedAtTick)> _pendingActivations = new();
    private int _disposed;

    internal Func<ProcessStartInfo, Process?>? ProcessStarter { get; set; }

    /// <summary>
    /// Optional native notification presenter invoked before the PowerShell fallback.
    /// Parameters: title, body, exitCode, oneShotActivationCallback. Return true if handled.
    /// </summary>
    internal Func<string, string, int, Action?, bool>? NativeNotifier { get; set; }

    public WindowsToastNotificationService(ILocalizationService? localizationService = null)
    {
        _localizationService = localizationService;
    }

    /// <inheritdoc />
    public void ShowProcessCompletionNotification(
        string tabTitle,
        string command,
        TimeSpan duration,
        int exitCode,
        Action? onActivated = null)
    {
        if (Volatile.Read(ref _disposed) != 0) return;

        var (titleText, bodyText) = BuildNotificationText(
            tabTitle ?? string.Empty,
            command ?? string.Empty,
            duration,
            exitCode,
            _localizationService?["Process_Activity_Success"] ?? "Success",
            _localizationService?["Process_Activity_Failed"] ?? "Failed",
            _localizationService?["Process_Notification_ExitCode"] ?? "{0} (Exit code {1})");

        // Prefer native presenter (zero powershell.exe spawn) when configured/available.
        // Only register pending activation callbacks when a native presenter can actually invoke them.
        if (NativeNotifier != null)
        {
            var token = RegisterPendingActivation(onActivated);
            Action? oneShotActivation = token == Guid.Empty ? null : () => TryTriggerActivation(token);
            try
            {
                if (NativeNotifier(titleText, bodyText, exitCode, oneShotActivation))
                {
                    return;
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or ObjectDisposedException or ArgumentException or NotSupportedException)
            {
                System.Diagnostics.Debug.WriteLine($"[WindowsToastNotificationService] Native notifier failed, falling back: {ex.Message}");
            }

            if (token != Guid.Empty)
            {
                _pendingActivations.TryRemove(token, out _);
            }
        }

        _ = Task.Run(() =>
        {
            try
            {
                if (Volatile.Read(ref _disposed) == 0 && RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                {
                    ShowWindowsToast(tabTitle ?? string.Empty, command ?? string.Empty, duration, exitCode);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or ObjectDisposedException or ArgumentException or NotSupportedException or FormatException)
            {
                // Non-critical: failure to display a desktop toast should never crash the terminal
                System.Diagnostics.Debug.WriteLine($"[WindowsToastNotificationService] Failed to show toast: {ex.Message}");
            }
        });
    }

    internal Guid RegisterPendingActivation(Action? onActivated)
    {
        if (onActivated == null || Volatile.Read(ref _disposed) != 0)
        {
            return Guid.Empty;
        }

        var now = Environment.TickCount64;
        PruneExpiredActivations(now);

        var token = Guid.NewGuid();
        _pendingActivations[token] = (onActivated, now);
        return token;
    }

    internal bool TryTriggerActivation(Guid token)
    {
        if (token == Guid.Empty || Volatile.Read(ref _disposed) != 0)
        {
            return false;
        }

        if (!_pendingActivations.TryRemove(token, out var entry))
        {
            return false;
        }

        if (Environment.TickCount64 - entry.CreatedAtTick > ActivationTtlMs)
        {
            return false;
        }

        var dispatcher = UiServiceDefaults.DispatcherService;
        if (dispatcher != null)
        {
            dispatcher.RunOnUi(() =>
            {
                if (Volatile.Read(ref _disposed) == 0)
                {
                    entry.Callback();
                }
            });
        }
        else
        {
            entry.Callback();
        }
        return true;
    }

    internal int PendingActivationCount => _pendingActivations.Count;

    private void PruneExpiredActivations(long nowTick)
    {
        foreach (var kvp in _pendingActivations)
        {
            if (nowTick - kvp.Value.CreatedAtTick > ActivationTtlMs)
            {
                _pendingActivations.TryRemove(kvp.Key, out _);
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _pendingActivations.Clear();
    }

    internal void ShowWindowsToast(string tabTitle, string command, TimeSpan duration, int exitCode)
    {
        var successLabel = _localizationService?["Process_Activity_Success"] ?? "Success";
        var failedLabel = _localizationService?["Process_Activity_Failed"] ?? "Failed";
        var failedWithExitCodeFormat = _localizationService?["Process_Notification_ExitCode"] ?? "{0} (Exit code {1})";

        var (encodedScript, powerShellPath) = BuildToastInvocation(tabTitle, command, duration, exitCode, successLabel, failedLabel, failedWithExitCodeFormat);

        var psi = new ProcessStartInfo(powerShellPath, $"-NoProfile -NonInteractive -EncodedCommand {encodedScript}")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        if (ProcessStarter != null)
        {
            using var customProc = ProcessStarter(psi);
            return;
        }

        using var proc = Process.Start(psi);
    }

    internal static (string Title, string Body) BuildNotificationText(
        string tabTitle,
        string command,
        TimeSpan duration,
        int exitCode,
        string successLabel = "Success",
        string failedLabel = "Failed",
        string failedWithExitCodeFormat = "{0} (Exit code {1})")
    {
        command ??= string.Empty;
        tabTitle ??= string.Empty;
        var status = exitCode == 0 ? successLabel : string.Format(failedWithExitCodeFormat, failedLabel, exitCode);
        var truncatedCmd = command.Length > 60 ? command[..57] + "..." : command;
        var durationText = duration.TotalSeconds >= 60
            ? $"{(int)duration.TotalMinutes}m {duration.Seconds}s"
            : $"{duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s";

        return ($"MultiShell: {tabTitle} ({status})", $"\"{truncatedCmd}\" ({durationText})");
    }

    internal static (string EncodedScript, string PowerShellPath) BuildToastInvocation(
        string tabTitle,
        string command,
        TimeSpan duration,
        int exitCode,
        string successLabel = "Success",
        string failedLabel = "Failed",
        string failedWithExitCodeFormat = "{0} (Exit code {1})")
    {
        var (titleText, bodyText) = BuildNotificationText(
            tabTitle, command, duration, exitCode, successLabel, failedLabel, failedWithExitCodeFormat);

        // Encode title and body as UTF-8 Base64 strings to guarantee immune encapsulation
        // against arbitrary quote breakout, PowerShell injection (CWE-94 / CWE-88), or special characters.
        var titleBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(titleText));
        var bodyBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(bodyText));

        var script = $$"""
            try {
                [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
                $title = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('{{titleBase64}}'))
                $body = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String('{{bodyBase64}}'))
                $template = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)
                $textNodes = $template.GetElementsByTagName('text')
                $textNodes.Item(0).InnerText = $title
                $textNodes.Item(1).InnerText = $body
                $toast = [Windows.UI.Notifications.ToastNotification]::new($template)
                [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('MultiShell').Show($toast)
            } catch { }
            """;

        var encodedScript = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

        var sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var winPowerShell = Path.Combine(sysDir, "WindowsPowerShell", "v1.0", "powershell.exe");
        var powerShellPath = File.Exists(winPowerShell) ? winPowerShell : "powershell.exe";

        return (encodedScript, powerShellPath);
    }
}
