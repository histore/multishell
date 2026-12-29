# Workspace State Persistence

## 1. Overview & Purpose
The Workspace State Persistence module provides reliable, atomic serialization and deserialization of the MultiShell workspace session. When enabled, open tabs, their associated profiles, titles, and last-known working directories are saved so the user's workspace is seamlessly restored upon application launch.

## 2. Models & Contracts

### 2.1 Models (`Models/TabState.cs`)
* **`TabState`**:
  * Immutable record representing a single tab snapshot:
    * `Title`: Dynamic or fallback tab title.
    * `CustomTitle`: User-assigned custom title (`string?`), overriding dynamic title when non-empty.
    * `TabColor`: Hex color code (`string?`) for the tab's accent indicator bar.
    * `WorkingDirectory`: Working directory path at the moment of persistence.
    * `CommandHistory`: List of recent commands (retained for backward compatibility).
    * `DirectoryHistory`: List of visited directories.
    * `ShellType`: Shell executable type (`PowerShell`, `NuShell`, `WSL`, `CMD`).
* **`WindowWorkspaceState`**:
  * Immutable record capturing per-window snapshot (`WindowNumber`, `Tabs`, `SelectedIndex`, `Bounds`).
* **`WorkspaceState`**:
  * Immutable record representing overall workspace state:
    * `Tabs`: List of `TabState` entries (primary window compatibility).
    * `SelectedIndex`: Index of the currently focused tab.
    * `SavedLanguage`: Persisted language code (`en`, `de`, `fr`, `es`, `it`, `pt`).
    * `AppFontSizeLevel` / `TerminalFontSizeLevel`: Configured 7-level font size scale indices (Default: 4).
    * `IsDarkAppTheme` / `IsDarkTerminalTheme`: Independent persisted theme preferences (`bool?`) for application UI and terminal emulator shells.
    * `DefaultShellType`: Selected default launch shell type.
    * `ClosedTabs`: List of recently closed tabs available for restoration.
    * `PathCommandHistory`: Dictionary mapping normalized filesystem paths to lists of recent commands (`Dictionary<string, List<string>>`).
    * `SharedDirectoryHistory`: List of recently visited directories shared across all tabs (`List<string>`).
    * `Version`: Schema version (`2` for multi-window persistence).
    * `PrimaryWindow` / `SecondaryWindows`: Structured `WindowWorkspaceState` snapshots for restoring primary and secondary satellite windows (`REQ-TAB-026`).

### 2.2 Contracts (`Services/ITabStatePersistenceService.cs`)
* **`SaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default)`**:
  * Serializes and writes workspace snapshot to disk atomically (delegates to `TrySaveStateAsync`).
* **`TrySaveStateAsync(WorkspaceState state, CancellationToken cancellationToken = default)`** (`FEAT-PERSIST-001`):
  * Returns `Task<bool>` (`false` on IO/ACL/JSON failure; `OperationCanceledException` propagates). Backed by a backward-compatible default interface implementation.
* **`LoadStateAsync(CancellationToken cancellationToken = default)`**:
  * Reads and deserializes saved workspace snapshot; returns `null` if the file does not exist or is corrupted.
* **`Services/AsyncOperationGate.cs`**:
  * Shared `IDisposable` helper used by `TabStatePersistenceService`, `KeybindingPersistenceService`, and `TerminalProfileService` to serialize async file operations and defer `SemaphoreSlim` disposal until all in-flight calls complete.
* **Error State (`MainViewModel.HasPersistenceError`)**:
  * Deduplicated, throttled flag updated by `SaveStateDebouncedAsync` (on `false` or caught persistence exception), `SaveCurrentStateSynchronously` (only when the bounded 2s wait completes), and `MainViewModel.Keybindings.CommitOverridesAsync` (on failed keybinding save, alongside `Keybindings_SaveFailed_Error` in the editor warning banner). Bound in `Views/Controls/StatusBarView.axaml` to the localized non-blocking `Status_PersistenceError_Badge` indicator.

## 3. High-Performance AOT Serialization
* **`MultiShellJsonSerializerContext.cs`**:
  * Implements `System.Text.Json.Serialization.JsonSerializerContext`.
  * Configured with `[JsonSerializable(typeof(WorkspaceState))]`, `[JsonSerializable(typeof(TerminalProfile))]`, `[JsonSerializable(typeof(Dictionary<string, List<string>>))]`, and collection types.
  * Generates metadata at compile-time, eliminating runtime reflection for Native AOT readiness, fast startup time, and zero startup warmup penalty.

## 4. Resilience & Atomic Swap Strategy
To prevent data corruption caused by application crash or power interruption during write operations:
1. Data is serialized into memory using `MultiShellJsonSerializerContext`.
2. Written via `AtomicFileHelper` to a GUID-unique temporary file in the target directory (`{filePath}.{Guid.NewGuid():N}.tmp`).
3. Atomically moved over `tabs_state.json` via `File.Move(tempPath, filePath, overwrite: true)` with a `finally` block cleaning up any leftover `.tmp` file.
4. If deserialization fails (e.g. invalid JSON from an external edit), `TabStatePersistenceService` logs a diagnostic message and safely returns `null` so the application boots with a clean default workspace.

## 5. Theme & Settings Lifecycle
* **Hydration on Startup**:
  * `MainViewModel.InitializeWorkspaceAsync` checks `WorkspaceState.IsDarkAppTheme` and `WorkspaceState.IsDarkTerminalTheme`.
  * If non-null, applies values via `IThemeService.SetAppTheme(isDark)` and `IThemeService.SetTerminalTheme(isDark)`.
  * Open tabs synchronize their terminal shell theme during initialization (`tabVm.UpdateTheme(IsDarkTerminalTheme)`).
* **Dehydration on Change & Shutdown**:
  * Any user-driven theme toggle (`ToggleAppTheme`, `ToggleTerminalTheme`, `SetAppTheme`, `SetTerminalTheme`) immediately triggers debounced state persistence via `TriggerSaveState()`.
  * Synchronous save (`SaveCurrentStateSynchronously()`) executes on window closing to guarantee zero-loss state capture.
