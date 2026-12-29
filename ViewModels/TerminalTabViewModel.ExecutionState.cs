using System;
using System.Diagnostics;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using MultiShell.Models;
using MultiShell.Services;

namespace MultiShell.ViewModels;

public partial class TerminalTabViewModel
{
    public const string RunningActiveDarkBrush = "#7DCFFF";
    public const string RunningActiveLightBrush = "#0284C7";
    public const string RunningWaitingDarkBrush = "#FF9E64";
    public const string RunningWaitingLightBrush = "#E65100";
    public const string FailedStatusBrush = "#F7768E";
    public const string SuccessStatusBrush = "#9ECE6A";
    public const string IdleStatusBrush = "#757D96";

    private long _commandStartTimestamp;
    private long _lastCooldownRestartTick;
    private int _pulseUiPending;
    private IDispatcherTimer? _activityCooldownTimer;

    internal TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Configurable threshold duration for identifying long-running commands (default: 10 seconds per REQ-TERM-012).
    /// </summary>
    public TimeSpan LongRunningThreshold { get; set; } = TimeSpan.FromSeconds(10);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProcessStatus))]
    [NotifyPropertyChangedFor(nameof(IsProcessRunning))]
    [NotifyPropertyChangedFor(nameof(IsProcessHudVisible))]
    [NotifyPropertyChangedFor(nameof(HasProcessError))]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusGlyph))]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusForeground))]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusTooltip))]
    [NotifyPropertyChangedFor(nameof(ProcessActivityText))]
    private ProcessExecutionState _executionState = ProcessExecutionState.Idle;

    partial void OnExecutionStateChanged(ProcessExecutionState oldValue, ProcessExecutionState newValue)
    {
        UpdateBreadcrumbs();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProcessError))]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusTooltip))]
    private int? _lastExitCode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusTooltip))]
    private TimeSpan _lastExecutionDuration = TimeSpan.Zero;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusGlyph))]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusForeground))]
    [NotifyPropertyChangedFor(nameof(ExecutionStatusTooltip))]
    [NotifyPropertyChangedFor(nameof(ProcessActivityText))]
    private bool _isOutputActive;

    [ObservableProperty]
    private double _outputActivityOpacity = 1.0;

    [ObservableProperty]
    private string? _lastExecutedCommand;

    /// <summary>
    /// Gets whether this tab currently has an active, failed, or completed process status to display.
    /// </summary>
    public bool HasProcessStatus => ExecutionState != ProcessExecutionState.Idle;

    /// <summary>
    /// Gets whether a process/command is currently actively executing in this tab.
    /// </summary>
    public bool IsProcessRunning => ExecutionState == ProcessExecutionState.Running;

    /// <summary>
    /// Gets whether this tab or any of its split panes currently has an actively running process (REQ-UI-011).
    /// Only shells emitting OSC 133;D completion signals (PowerShell) are reported to avoid false-positive
    /// close confirmations after completed commands in CMD/WSL/NuShell.
    /// </summary>
    public bool HasActiveProcess
    {
        get
        {
            if (_panes == null || _panes.Count == 0)
            {
                return IsProcessRunning && ShellType == ShellType.PowerShell;
            }
            for (int i = 0; i < _panes.Count; i++)
            {
                if (_panes[i].ShellType == ShellType.PowerShell &&
                    _panes[i].PaneExecutionState == ProcessExecutionState.Running)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Returns the first split pane with an active running process, or <see cref="ActivePane"/> if none.
    /// </summary>
    internal TerminalPaneViewModel? FindActiveProcessPane()
    {
        if (_panes != null)
        {
            for (int i = 0; i < _panes.Count; i++)
            {
                if (_panes[i].PaneExecutionState == ProcessExecutionState.Running)
                {
                    return _panes[i];
                }
            }
        }
        return ActivePane;
    }

    /// <summary>
    /// Gets whether the floating in-terminal activity HUD pill should be displayed.
    /// </summary>
    public bool IsProcessHudVisible => IsProcessRunning;

    /// <summary>
    /// Gets whether the last executed process ended with a non-zero exit code.
    /// </summary>
    public bool HasProcessError => ExecutionState == ProcessExecutionState.Failed;

    /// <summary>
    /// Static glyph representing the current state: ● for actively outputting, ○ for waiting for input, ✕ for Failed, ✓ for Success.
    /// </summary>
    public string ExecutionStatusGlyph => ExecutionState switch
    {
        ProcessExecutionState.Running => IsOutputActive ? "●" : "○",
        ProcessExecutionState.Failed => "✕",
        ProcessExecutionState.Success => "✓",
        ProcessExecutionState.Idle => "●",
        _ => string.Empty
    };

    /// <summary>
    /// Foreground color hex for the status indicator badge and floating HUD pill.
    /// When waiting for input, uses striking theme-aware orange (e.g. #FF9E64 in dark themes, #E65100 in light themes).
    /// </summary>
    public string ExecutionStatusForeground => ExecutionState switch
    {
        ProcessExecutionState.Running => IsOutputActive
            ? (IsDarkTerminalTheme ? RunningActiveDarkBrush : RunningActiveLightBrush)
            : (IsDarkTerminalTheme ? RunningWaitingDarkBrush : RunningWaitingLightBrush),
        ProcessExecutionState.Failed => FailedStatusBrush,
        ProcessExecutionState.Success => SuccessStatusBrush,
        _ => IdleStatusBrush
    };

    /// <summary>
    /// Short localized text for the terminal status bar (e.g. "Active", "Waiting for input", "Ready").
    /// </summary>
    public string ProcessActivityText => ExecutionState switch
    {
        ProcessExecutionState.Running => IsOutputActive
            ? Loc["Process_Activity_Active"]
            : Loc["Process_Activity_Waiting"],
        ProcessExecutionState.Failed => LastExitCode.HasValue
            ? $"{Loc["Process_Activity_Failed"]} ({LastExitCode.Value})"
            : Loc["Process_Activity_Failed"],
        ProcessExecutionState.Success => Loc["Process_Activity_Success"],
        ProcessExecutionState.Idle => Loc["Process_Activity_Ready"],
        _ => string.Empty
    };

    /// <summary>
    /// Detailed localized tooltip describing current execution state and duration.
    /// </summary>
    public string ExecutionStatusTooltip => ExecutionState switch
    {
        ProcessExecutionState.Running => IsOutputActive
            ? Loc["Process_Status_Active_Tooltip"]
            : Loc["Process_Status_Waiting_Tooltip"],
        ProcessExecutionState.Failed => string.Format(
            Loc["Process_Status_Failed_Tooltip"],
            LastExitCode ?? -1,
            LastExecutionDuration.TotalSeconds),
        ProcessExecutionState.Success => string.Format(
            Loc["Process_Status_Success_Tooltip"],
            LastExecutionDuration.TotalSeconds),
        _ => string.Empty
    };

    /// <summary>
    /// Event fired when a long-running command completes in this tab (REQ-TERM-012).
    /// </summary>
    public event Action<TerminalTabViewModel, CommandExecutionResult>? CommandExecutionCompleted;

    /// <summary>
    /// Marks the start of a command execution, transitioning state to Running and starting duration timer.
    /// </summary>
    public void MarkCommandStarted(string command) => MarkCommandStarted(command, ActivePane);

    internal void MarkCommandStarted(string command, TerminalPaneViewModel? sourcePane)
    {
        if (_isDisposed || string.IsNullOrWhiteSpace(command)) return;

        var trimmed = command.Trim();
        var now = TimeProvider.GetTimestamp();
        var pane = sourcePane ?? ActivePane;

        if (pane != null)
        {
            Interlocked.Exchange(ref pane.PaneCommandStartTimestamp, now);
        }
        if (pane == null || ReferenceEquals(pane, ActivePane))
        {
            Interlocked.Exchange(ref _commandStartTimestamp, now);
        }

        _dispatcherService.RunOnUi(() =>
        {
            if (_isDisposed) return;

            if (pane != null)
            {
                pane.PaneLastExecutedCommand = trimmed;
                pane.PaneLastExitCode = null;
                pane.PaneIsOutputActive = true;
                pane.PaneExecutionState = ProcessExecutionState.Running;
            }

            if (pane == null || ReferenceEquals(pane, ActivePane))
            {
                LastExecutedCommand = trimmed;
                LastExitCode = null;
                OutputActivityOpacity = 1.0;
                IsOutputActive = true;
                ExecutionState = ProcessExecutionState.Running;

                RestartCooldownTimer();
            }
        });
    }

    /// <summary>
    /// Triggered when the shell session reports command completion (e.g. via OSC 133;D).
    /// </summary>
    public void OnSessionCommandCompleted(int exitCode)
        => HandlePaneCommandCompleted(_initialPane, exitCode);

    internal void HandlePaneCommandCompleted(TerminalPaneViewModel? pane, int exitCode)
    {
        if (_isDisposed) return;

        long startTimestamp = pane != null
            ? Interlocked.Exchange(ref pane.PaneCommandStartTimestamp, 0)
            : 0;
        if (startTimestamp == 0 && (pane == null || ReferenceEquals(pane, ActivePane)))
        {
            startTimestamp = Interlocked.Exchange(ref _commandStartTimestamp, 0);
        }

        var duration = startTimestamp > 0
            ? TimeProvider.GetElapsedTime(startTimestamp)
            : TimeSpan.Zero;

        var completedState = exitCode != 0 ? ProcessExecutionState.Failed : ProcessExecutionState.Success;

        _dispatcherService.RunOnUi(() =>
        {
            if (_isDisposed) return;

            if (pane != null)
            {
                pane.PaneLastExecutionDuration = duration;
                pane.PaneLastExitCode = exitCode;
                pane.PaneExecutionState = completedState;
                pane.PaneIsOutputActive = false;
            }

            if (pane == null || ReferenceEquals(pane, ActivePane))
            {
                LastExecutionDuration = duration;
                LastExitCode = exitCode;
                ExecutionState = completedState;
                OutputActivityOpacity = 1.0;
                IsOutputActive = false;

                _activityCooldownTimer?.Stop();
            }

            if (duration >= LongRunningThreshold)
            {
                var commandText = pane?.PaneLastExecutedCommand ?? LastExecutedCommand ?? Title;
                var result = new CommandExecutionResult(
                    commandText,
                    exitCode,
                    duration,
                    completedState);
                CommandExecutionCompleted?.Invoke(this, result);
            }
        });
    }

    internal void SyncExecutionAndDraftStateFromPane(TerminalPaneViewModel pane)
    {
        LastExecutedCommand = pane.PaneLastExecutedCommand;
        LastExecutionDuration = pane.PaneLastExecutionDuration;
        LastExitCode = pane.PaneLastExitCode;
        ExecutionState = pane.PaneExecutionState;
        IsOutputActive = pane.PaneIsOutputActive;
        OutputActivityOpacity = 1.0;
        HasDraftCommand = pane.HasDraftCommand;

        if (pane.PaneExecutionState == ProcessExecutionState.Running && pane.PaneIsOutputActive)
        {
            RestartCooldownTimer();
        }
        else
        {
            _activityCooldownTimer?.Stop();
        }
    }

    /// <summary>
    /// Pulses the output activity indicator when new stream bytes arrive, fading back to calm waiting state after 1.5s cooldown.
    /// </summary>
    public void PulseOutputActivity()
    {
        if (_isDisposed) return;

        if (Interlocked.CompareExchange(ref _pulseUiPending, 1, 0) != 0)
        {
            return;
        }

        _dispatcherService.RunOnUi(() =>
        {
            Interlocked.Exchange(ref _pulseUiPending, 0);
            if (!_isDisposed)
            {
                PulseOutputActivityCore();
            }
        });
    }

    private void PulseOutputActivityCore()
    {
        if (ExecutionState != ProcessExecutionState.Running) return;

        if (!IsOutputActive)
        {
            OutputActivityOpacity = 1.0;
            IsOutputActive = true;
            RestartCooldownTimer();
            return;
        }

        var nowTick = Environment.TickCount64;
        if (nowTick - _lastCooldownRestartTick >= 200)
        {
            RestartCooldownTimer();
        }
    }

    internal void StopActivityCooldownTimer()
    {
        if (_activityCooldownTimer == null) return;

        var timer = _activityCooldownTimer;
        _activityCooldownTimer = null;
        _dispatcherService.RunOnUi(() =>
        {
            timer.Stop();
            timer.Dispose();
        });
    }

    private void RestartCooldownTimer()
    {
        if (!_dispatcherService.IsAvailable) return;

        if (_activityCooldownTimer == null)
        {
            _activityCooldownTimer = _dispatcherService.CreateTimer(
                TimeSpan.FromMilliseconds(1500),
                () =>
                {
                    _activityCooldownTimer?.Stop();
                    if (ExecutionState == ProcessExecutionState.Running)
                    {
                        OutputActivityOpacity = 1.0;
                        IsOutputActive = false;
                        if (ActivePane != null)
                        {
                            ActivePane.PaneIsOutputActive = false;
                        }
                    }
                });
        }

        if (_activityCooldownTimer == null) return;

        _lastCooldownRestartTick = Environment.TickCount64;
        _activityCooldownTimer.Stop();
        _activityCooldownTimer.Start();
    }

    /// <summary>
    /// Simulates the 1.5-second cooldown timer expiration for deterministic unit test execution.
    /// </summary>
    internal void SimulateActivityCooldownTick()
    {
        if (ExecutionState == ProcessExecutionState.Running)
        {
            OutputActivityOpacity = 1.0;
            IsOutputActive = false;
            if (ActivePane != null)
            {
                ActivePane.PaneIsOutputActive = false;
            }
        }
    }

    /// <summary>
    /// Resets the process status to Idle (e.g. on new user interaction or clearing).
    /// </summary>
    public void ResetProcessStatus()
    {
        Interlocked.Exchange(ref _commandStartTimestamp, 0);
        _activityCooldownTimer?.Stop();
        if (ActivePane != null)
        {
            Interlocked.Exchange(ref ActivePane.PaneCommandStartTimestamp, 0);
            ActivePane.PaneExecutionState = ProcessExecutionState.Idle;
            ActivePane.PaneLastExitCode = null;
            ActivePane.PaneLastExecutionDuration = TimeSpan.Zero;
            ActivePane.PaneIsOutputActive = false;
            ActivePane.PaneLastExecutedCommand = null;
        }
        ExecutionState = ProcessExecutionState.Idle;
        LastExitCode = null;
        LastExecutionDuration = TimeSpan.Zero;
        LastExecutedCommand = null;
        OutputActivityOpacity = 1.0;
        IsOutputActive = false;
    }
}
