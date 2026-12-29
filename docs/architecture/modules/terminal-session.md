# Terminal Session & ConPTY Engine

## 1. Overview & Purpose
The Terminal Session module encapsulates low-level operating system process management, Win32 PseudoConsole (ConPTY) virtualization, asynchronous I/O streaming, stateful UTF-8 decoding, and terminal escape sequence parsing. It isolates the rest of the application from native P/Invoke handles and external shell processes.

## 2. Core Components & Contracts

### 2.1 Contracts (`Services/`)
* **[`IShellSession`](../../../Services/IShellSession.cs)**:
  * Public abstraction exposing stream events (`DataReceived`, `Exited`, `WorkingDirectoryChanged`, `CommandExecuted`, `CommandCompleted`).
  * Provides control APIs: `Send(byte[] data)`, `Resize(int columns, int rows)`, and `Dispose()`.
* **[`IShellProcessService`](../../../Services/IShellProcessService.cs)**:
  * Factory interface for instantiating concrete `IShellSession` sessions based on requested profiles and working directories.
* **[`IShellDiscoveryService`](../../../Services/IShellDiscoveryService.cs)**:
  * Enumerates available shell executables across the host environment.

### 2.2 Implementations
* **[`ShellSession`](../../../Services/ShellSession.cs)**:
  * Structured into 4 modular partial files:
    * `ShellSession.cs`: Core session lifecycle, start, input sending, resizing, and clean teardown.
    * `ShellSession.Process.cs`: Process initialization, ConPTY attribute attachments, and shell command-line resolution.
    * `ShellSession.Streams.cs`: Background output pump loop with `ArrayPool<byte>.Shared` buffer pooling, stateful UTF-8 decoding, and OSC sequence parsing (OSC 7, 9;9, 133;E, 133;D).
    * `ShellSession.Native.cs`: Win32 P/Invoke interop (`kernel32.dll`) and safe handle wrappers (`WindowsPseudoConsoleSafeHandle`).
* **[`ShellProcessService`](../../../Services/ShellProcessService.cs)**:
  * Concrete factory constructing `ShellSession` instances with initial buffer dimensions and environment configurations.
* **[`ShellDiscoveryService`](../../../Services/ShellDiscoveryService.cs)**:
  * Auto-discovers PowerShell 7 (`pwsh.exe`), Windows PowerShell (`powershell.exe`), Command Prompt (`cmd.exe`), WSL distributions (`wsl.exe`), and NuShell (`nu.exe`).
* **[`TerminalUiFeedCoordinator`](../../../Services/TerminalUiFeedCoordinator.cs)** & **[`ITerminalModelAdapter`](../../../Services/ITerminalModelAdapter.cs)**:
  * Coordinates `AnsiStreamProcessor` UTF-8/VT chunk sanitization, OSC 10/11 theme color query responses, and coalesced UI-thread `ITerminalModelAdapter.Feed(...)` batching shared across tabs and split panes.

## 3. Data Flow & Streaming Sequence

```mermaid
sequenceDiagram
    participant UI as TerminalPaneView (Avalonia)
    participant VM as TerminalPaneViewModel / TabVM
    participant FC as TerminalUiFeedCoordinator
    participant SS as ShellSession (ConPTY)
    participant Pipe as Named/Anonymous Pipe
    participant Shell as pwsh.exe / wsl.exe

    UI->>VM: User Input (Key / Paste Bytes)
    VM->>SS: Send(byte[] data)
    SS->>Pipe: Write to InPipe (stdin)
    Pipe->>Shell: Shell Input Buffer

    Shell->>Pipe: Shell Output Buffer (VT/ANSI/OSC)
    Pipe->>SS: Read from OutPipe (stdout)
    SS->>SS: CheckForOscSequences (OSC 7 / 9;9 / 133;E / 133;D)
    opt OSC Sequence Detected
        SS-->>VM: WorkingDirectoryChanged / CommandExecuted / CommandCompleted
    end
    SS->>VM: DataReceived (raw chunk bytes)
    VM->>FC: ProcessAndFeed(span, isDarkTheme, session, adapter, dispatcher)
    FC->>UI: ITerminalModelAdapter.Feed(sanitizedBatch)
```

## 4. Key Implementation Details & Invariants

### 4.1 Stateful UTF-8 Decoding
ConPTY streaming delivers arbitrary byte buffers over anonymous pipes. Multi-byte UTF-8 sequences (such as emoji or accented characters) may be split across buffer boundaries. `ShellSession` and `TerminalTabViewModel` use persistent `System.Text.Decoder` instances across reads rather than `Encoding.UTF8.GetString(...)` to prevent replacement characters (`U+FFFD`) or character corruption.

### 4.2 Shell Integration (OSC Sequences)
* **OSC 9;9 (`\x1b]9;9;"<path>"\x07`)**: Working directory notification emitted by PowerShell profile hooks.
* **OSC 7 (`\x1b]7;file://<host>/<path>\x07`)**: Standard POSIX/WSL working directory escape sequence.
* **OSC 133;E (`\x1b]133;E;<base64-command>\x07`)**: Execution notification capturing the exact command line executed by the shell.
* **OSC 133;D (`\x1b]133;D;<exit-code>\x07`)**: Execution completion notification capturing the process exit status code. Dispatches `CommandCompleted` event to update status glyphs, badges, and trigger toast notifications for long-running operations.
* **Evaluation Order & Origin Directory Attribution**: In `ShellSession.CheckForOscSequences`, `OSC 133;E` is evaluated before `OSC 9;9` / `OSC 7`. This ensures that directory navigation commands (`cd <path>`) trigger `CommandExecuted` while the pending origin directory is preserved, preventing commands from being misattributed to their destination directory.

### 4.3 Safe Disposal, Launch Hardening & Leak-Free Teardown
* **Process Launch Hardening**: Resolves absolute shell executable paths to prevent binary planting, checks `GetExitCodeProcess` while `processHandle` pins `dwProcessId`, handles PowerShell colon-syntax flags and backslash parity, guarantees separator spacing in `BuildWslCommandLine`, and escapes trailing backslashes safely before quoting command-line arguments (`SEC-04`, `SEC-05`).
* **Notifications (`WindowsToastNotificationService`, `FEAT-UI-012` — `IN_PROGRESS`)**: Provides a NativeAOT-safe `NativeNotifier` seam ahead of the sanitized PowerShell toast fallback (`SEC-01`), with a TTL-bounded one-shot `ConcurrentDictionary<Guid, ...>` activation registry (registered only when `NativeNotifier != null` and cleared on fallback failure or `Dispose()`). No production `NativeNotifier` or COM/AUMID activator is registered yet, so regular runtime dispatch currently uses the sanitized PowerShell fallback without click activation.
On tab closure or application exit:
1. ConPTY pseudo console is released via `ClosePseudoConsole`; `Resize` caches dimensions only after `HRESULT == 0`.
2. Asynchronous pipe cancellation tokens are triggered and output callbacks guard on `Volatile.Read(ref _disposed)`.
3. Pipe stream handles (`SafeFileHandle`) are explicitly disposed.
4. `TerminalUiFeedCoordinator` enforces strict `_feedSyncLock -> _pendingUiFeedLock` lock ordering across `ProcessAndFeed`, `Flush`, and `Dispose`.
5. The underlying process and any child processes are terminated cleanly to avoid orphan background processes.

### 4.4 Zero-Allocation Stream Buffer Pooling
In `ShellSession.Streams.cs`, ConPTY standard output reading rents temporary byte buffers via `ArrayPool<byte>.Shared.Rent(4096)` and guarantees their return via a `finally` block upon read completion. This prevents continuous Gen0/Gen1 garbage collection thrashing during sustained high-throughput console streaming (e.g., large test runs or build outputs).
