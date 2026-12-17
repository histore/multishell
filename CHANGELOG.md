# Changelog

All notable changes to this project will be documented in this file.

## [Unreleased]

### Fixed
- **ConPTY, Streaming & Dispatcher**: Capture immediate child exit codes via `GetExitCodeProcess` and offload `WaitForExitAsync` outside `_syncRoot`; sanitize `WorkingDirectoryChanged` payloads and order `OSC 9;9` / `OSC 7` directory updates by stream offset; support 8-bit C1 sequences (`\u009d` / `\u009c`), preserve valid prefixes/color queries on overflow, and add plain-text fast-path in `AnsiStreamProcessor`; recognize unambiguous PowerShell command flag prefixes (`-enc`, `-co`, `-fi`); dispatch `TerminalUiFeedCoordinator.Flush` outside `_pendingUiFeedLock` to avoid shutdown `LockRecursionException`.
- **Security, Path Validation & IPC**: Reject forward-slash UNC paths (`//server/share`) and `cd /?` in `PathNormalizer` and `ShellDirectoryChangeDetector`, support POSIX `cd ..`, prevent relative link fallback to MultiShell's process CWD when a tab CWD is provided, mask single-dash PowerShell credential flags and empty-username URLs in `ShellCommandFilter`, restrict `StartupPathResolver` parent fallback to explicit path inputs, validate `ShellDiscoveryService.ResolveExecutable` against path traversal, and enforce `timeoutMs` / legacy fallback isolation in `SingleInstanceService`.
- **Persistence, JSON, History & Theme**: Add `WriteThrough`/`Flush(flushToDisk: true)` and `FileShare.Delete` shared reads in `AtomicFileHelper`, protect `SemaphoreSlim` disposal against in-flight saves (and no-op `Dispose()` on `KeybindingPersistenceService.Default`), filter `[null]` profile entries and persist profile mutations before memory commit, guard null `WorkspaceState.Tabs` and nested JSON containers in `ShellTypeListJsonConverter`, compare POSIX history paths case-sensitively with off-lock pruning, and prevent off-UI theme races in `ThemeService`.
- **Keybindings, UI, Split Panes & Multi-Window**: Resolve keybinding tiers per gesture, emit `TerminalInputShadowing` for `Shift`-only printable keys, normalize lowercase key formatting, refresh dynamic shortcut badges on language switch, clear stale pending conflicts on scope change, roll back failed keybinding saves, prevent `HistoryDrawerView` from swallowing scrollbar clicks, clamp `TabSwitcherSelectedIndex == -1`, localize global history badges and keybinding shell chips across all 6 languages, use AOT-safe `ShellTypeToIntConverter` in `ProfilesModalView`, walk ancestor splits in `ResizeActivePane`, cycle panes in visual tree order, guard disposed `RunOnUi` callbacks, coalesce `SplitPaneContainerControl` rebuilds, and add transfer rollback + in-window drag-drop handling in `WindowCoordinatorService` / `MainWindow`.

## [v0.33.0] - 2026-12-17

### Added
- Implement Custom Keybindings & Collision Bypass (`REQ-SET-002`, `FEAT-SET-002`):
  - Domain models (`KeybindingModels.cs`), `IKeybindingService` / `KeybindingService`, and central `KeybindingRouter` / `AvaloniaKeyGestureMapper` replacing static `<Window.KeyBindings>` in `MainWindow.axaml` (`4d649bf`).
  - Global and per-`ShellType` (`1..N`) overrides, gesture-granular `TargetGesture` `Passthrough` bypass, `OnlyWhenAlternateBuffer` TUI condition, and AltGr / TextBox / modal protection guards (`4d649bf`).
  - NativeAOT-compatible atomic JSON persistence (`KeybindingPersistenceService` at `%LocalAppData%\MultiShell\keybindings.json`) and conflict/risk analysis (`AnalyzeConflicts`) (`f01e3a2`).
  - Keybinding Editor modal (`KeybindingsModalView`) in `SettingsMenuButton` with key capture, conflict overwrite banner, and dynamic shortcut display across `HelpModalView`, `SettingsMenuButton`, and tab context menus in all 6 languages (`b832803`).

### Fixed
- Restrict `TerminalPaneView` `F6` pane cycling to unmodified/`Shift`-only `F6`, exclude `Control` from `Alt+Shift` window gesture checks, preserve `CustomExecutable` and `CustomArguments` in `MainViewModel.DuplicateTab` for custom profiles, and align `HelpModalView` / `Help_Search_Terminal` shortcut descriptions (`e04a775`).

## [v0.32.3] - 2026-12-03

### Fixed
- Forward customized executable paths and arguments from edited built-in profiles in `ResolveProfileLaunchParameters` across tab creation, duplication, and restore, add missing active shortcuts (`Ctrl+PgUp/PgDn`, `Ctrl+Shift+F3`, `F6/Shift+F6`, `Alt+Arrows`, `Ctrl+Alt+Arrows`, `Shift+Ins`) to `HelpModalView` in all 6 languages, remove unused `ShellSession.Native` declarations, narrow `F6` modal guard, and route `SetWindowForeground` via `IPlatformService` (`4b92b10`).

## [v0.32.2] - 2026-11-29

### Changed
- Update `CHANGELOG.md`, `README.md` shortcuts, and architecture sync checkpoint (`35d4051`).

## [v0.32.1] - 2026-11-27

### Changed
- Upgrade GitHub Actions workflows (`ci.yml`, `release.yml`) to `actions/checkout@v7` and `actions/setup-dotnet@v6` (`f8c05c7`).

### Fixed
- Cancel active Tab Switcher and inline tab renaming before opening `CloseConfirmModalView`, prioritize modal keyboard routing in `MainWindow.Keyboard.cs`, validate active-process target tabs/windows in `SwitchToActiveProcessTab`, and prevent stealing focus back to the primary window when activating a secondary window (`48421d2`).

## [v0.32.0] - 2026-11-26

### Added
- Add active-process confirmation modal (`CloseConfirmModalView`, `REQ-UI-011`) when closing the primary window while commands are running across tabs, background split panes, or secondary windows, with localized strings across all 6 languages (`90851d4`).

## [v0.31.1] - 2026-11-26

### Changed
- Track and dispose internally created persistence and profile services in `MainViewModel.Dispose` without disposing caller-injected or satellite-shared instances, and exclude `AvaloniaUI.DiagnosticsSupport` from non-Debug builds while keeping unconditional package restore (`2cad122`).

## [v0.31.0] - 2026-11-25

### Changed
- Update Avalonia packages from `12.1.1` to `12.2.0` and `SvcSystems.UI.Terminal` from `1.1.3` to `2.3.5` (`e8a7919`).

## [v0.30.3] - 2026-11-24

### Changed
- Propagate `CancellationToken` across IPC/profile/navigation workflows and tighten exception filters (`605bc40`).

## [v0.30.2] - 2026-11-21

### Fixed
- Keep `SingleInstanceService` pipe server alive after 5s client read timeouts, route `Ctrl+Shift+T/D/U` before `TerminalControl`, reset `IsAltGrActive` on modifier `KeyUp`, block background terminal keystrokes behind modals/tab switcher, fix duplicate tab-bar wheel and `Ctrl+wheel` zoom events, forward closed tabs from secondary windows to `PrimaryWindow.ClosedTabs`, and guard `DoInitializeWorkspaceAsync` against concurrent disposal (`f2900a8`).

## [v0.30.1] - 2026-11-20

### Fixed
- Configure symbol, emoji, and international `FontManagerOptions.FontFallbacks` in `Program.cs` (`AppMonoFontFamily` resource) and move History Drawer shortcut hints to the footer to prevent close-button overlap across all languages (`e2e4980`).

## [v0.30.0] - 2026-11-20

### Changed
- **Wave 2 & Wave 3**: Propagate split-pane session events and input buffering per pane (`BL-HIGH-008`, `BL-MED-021`), consolidate terminal color palettes (`BL-MED-022`), forward custom NuShell/WSL profile arguments and split-pane profile settings (`BL-MED-023`), implement `IDisposable` on `TerminalProfileService` and `TabStatePersistenceService` (`BL-LOW-013`), and align cross-platform Win32 guards (`BL-LOW-014`).
- **Wave 4**: Guard `FileBrowserHelper`, `ShellSession.ResolveEffectiveWorkingDirectories`, and `ShellDirectoryChangeDetector` against UNC/SMB leaks (`BL-HIGH-015`), clear `_viewCache` on `SplitPaneContainerControl` detach (`BL-HIGH-016`), gate initial pane session events behind `ActivePane` (`BL-HIGH-017`), prevent `SearchOverlay` focus stealing (`BL-HIGH-018`), block background shortcuts when modals or text boxes are active (`BL-HIGH-019`), fix `CloseTab` zombie tab ordering (`BL-HIGH-020`), harden service concurrency/disposal (`BL-MED-024`), parse quoted `_customArguments` (`BL-MED-025`), coalesce visual-tree rebuilds (`BL-MED-026`), extract `IPlatformService` (`BL-MED-027`), and enable `TreatWarningsAsErrors` / `EnableTrimAnalyzer` / `IsAotCompatible` (`BL-MED-028`).
- **Wave 5 & Post-Review Hardening**: Initialize `UiFeedCoordinator` eagerly, track `_initialPane` safely without background `_panes[0]` indexing, fix multi-pane command/directory attribution and `ShellSession.Resize` caching, block `Window.KeyBindings` behind modals and `HistoryDrawer`, guard `SplitPaneContainerControl` against detached rebuilds, preserve `IsBuiltIn` when editing built-in profiles, guard secondary single-tab undock, preserve restored `WindowNumber` and custom profile launch params, and add `AtomicFileHelperTests` (`0a0e8f1`, `4f89fcd`, `aa1bead`).

### Security
- Harden OSC 133;E / 9;9 / 7 control-character and UNC sanitization, iterative bracketed-paste breakout stripping (including leading-zero CSI variants and raw C0/C1 controls), directory-navigation quote/expansion escaping, `AnsiStreamProcessor` C1/embedded-ESC stripping, UNC/SMB `IsSafeLocalPath` guards (`TerminalProfileItemViewModel`, `ShellDiscoveryService`, `StoragePickerHelper`), executable denylist extensions, and fix `ResolveProfileLaunchParameters` tuple unpacking on workspace/closed-tab restore (`ddca9fa`).

## [v0.28.0] - 2026-11-19

### Added
- Add Italian (`it`) and Portuguese (`pt`) installer languages to `installer.iss` (`BL-LOW-003`).
- Package `LICENSE` and `THIRD_PARTY_NOTICES.md` into build output and publish archives (`BL-MED-006`), and publish framework-dependent single-file zip archive in `release.yml` (`REQ-REL-003`, `BL-HIGH-007`).

### Changed
- Migrate all remaining Win32 P/Invoke declarations to `[LibraryImport]`, decouple `ThemeService`, and centralize UI service composition defaults (`BL-MED-007`).
- Migrate hot-path OSC, ANSI, and URL regexes to source-generated `[GeneratedRegex]` and add an ESC-free fast-path in `ShellSession.Streams` (`BL-LOW-001`).
- Extract shared `StoragePickerHelper` and `ClipboardHelper` in `Views/` and deduplicate string-history filtering in `TerminalTabViewModel.History.cs` (`BL-LOW-005`).

### Fixed
- Fix split-pane initial session lifecycle and disposal leak (`BL-CRIT-001`) and route in-terminal search overlay commands to the active split pane (`BL-CRIT-002`).
- Fix `ShellSession` ConPTY handle leaks, disposal races, and locked OSC callback invocations (`BL-HIGH-002`), and marshal execution state updates to the UI thread (`BL-HIGH-003`).
- Prevent event and visual-tree leaks across tab and split-pane re-attachment (`BL-HIGH-004`), guard `async void` UI handlers, prevent duplicate tab archiving, and forward satellite window DI dependencies (`BL-HIGH-005`).
- Preserve reflected `SvcSystems.UI.Terminal` and `XTerm.NET` members for NativeAOT trimming (`BL-HIGH-006`) and define missing theme resources and localized secondary window titles (`BL-HIGH-007`).
- Prevent persistence `.tmp` file collisions, debounce workspace saves, and guard async profile loading (`BL-MED-001`).
- Prune evicted commands from global history (`BL-MED-004`), define `Button.tabMenuItemBtn` style, localize remaining UI strings (`BL-MED-005`), and replace bare catch blocks with targeted exception filters (`BL-MED-008`).
- Dispose `Process.Start` handles, resolve `explorer.exe` via `%SystemRoot%` (`BL-LOW-002`), prune 16 unused i18n keys, and harmonize localized modifier names (`BL-LOW-003`).
- Use monotonic `_tabCounter` for new tab titles and cache zoomed `LeafPaneNodeViewModel` in `DisplayRootNode` (`BL-LOW-006`).

### Security
- Harden UNC link validation, tab CWD priority, `file://` URI handling, and bracketed paste sanitization (`BL-HIGH-001`).
- Harden `SingleInstanceService` named-pipe framing, client ACL/impersonation security, and shutdown ordering (`BL-MED-002`).
- Prioritize `System32` for built-in shells and apply Win32 argument escaping to custom executables (`BL-MED-003`).

## [v0.27.4] - 2026-11-13

### Changed
- Decouple ViewModels from Avalonia and `TerminalControlModel` via `IDispatcherService` and `ITerminalModelAdapter` (`BL-ARCH-001`).
- Replace broad silent catch blocks with targeted exception filters (`BL-QUAL-001`), use `ProcessStartInfo.ArgumentList` in `LinkDetectionHelper` (`BL-QUAL-002`), and consolidate streaming/UI-feed buffering via `TerminalUiFeedCoordinator` (`BL-QUAL-003`).

## [v0.27.3] - 2026-11-12

### Fixed
- Enforce UI-thread marshaling, timer reuse, and Win32 quote escaping across ViewModels and Services.

## [v0.27.2] - 2026-11-12

### Fixed
- Fix event subscription leaks, WSL root directory quoting, and localized execution status badges.

## [v0.27.1] - 2026-11-12

### Changed
- Decouple `PathColorCodingService` from Avalonia types, modularize ViewModels and Views under 500 lines, and enforce C# 13 `Lock` primitives.

## [v0.27.0] - 2026-11-10

### Added
- Multi-window tab undocking (`Ctrl+Shift+U`), cross-window tab drag & drop, and primary/secondary window lifecycle coordination (`REQ-TAB-026`).

## [v0.26.1] - 2026-11-02

### Fixed
- Align terminal link and file path hover highlight precisely to text glyph metrics, correcting upward vertical drift and leftward side-bearing offset (`REQ-TERM-005`).

## [v0.26.0] - 2026-10-31

### Added
- Multi-instance CLI support (`--multi-instance`, `-m`) and legacy named pipe fallback for single-instance IPC.

### Security
- Mask sensitive credentials in shell command history before storage (`QLT-02`).
- Prevent binary planting and handle trailing backslash quote escaping in shell launches (`SEC-04`, `SEC-05`).
- Harden single-instance IPC with user isolation and server-side path validation (`SEC-03`).
- Harden link detection against dangerous script execution and UNC abuse (`SEC-02`).
- Prevent PowerShell code injection in toast notifications (`SEC-01`).

## [v0.25.3] - 2026-10-28

### Fixed
- Prevent rapid clicks on overflow scroll buttons from triggering empty-space tab creation (`REQ-TAB-022`, `REQ-TAB-014`).

## [v0.25.2] - 2026-10-23

### Added
- Real-time process execution status in Tab Switcher overlay (`REQ-TAB-027`), displaying dynamic shell profile icons, process state glyphs (running, waiting for input, completed/failed exit code), and output activity pulse with tab accent and Padovan color stripe visual parity.

## [v0.25.1] - 2026-10-21

### Fixed
- Resolve IL2075 AOT trimming warnings in `SuppressMouseTrackingMode`.

## [v0.25.0] - 2026-10-21

### Added
- 7-level font scaling (10pt to 22pt with 14pt default) configurable via Settings and keyboard shortcuts (`Ctrl++`, `Ctrl+-`, `Ctrl+0`).
- Independent App UI (Dark / Light) and Terminal Shell (Dark / Light) theme switching.

## [v0.24.6] - 2026-10-21

### Fixed
- Support PageUp/PageDown buffer scrolling and multiline Shift+Enter / Ctrl+Enter routing in terminal split panes.

## [v0.24.5] - 2026-10-20

### Documentation
- Synchronize modular architecture specifications and contracts with repository HEAD.

## [v0.24.4] - 2026-10-20

### Fixed
- Allow deleting individual items from the History Drawer and auto-prune non-existent directories on drawer open.

## [v0.24.3] - 2026-10-20

### Fixed
- Prioritize newer entries on equal match quality in fuzzy history search and fix history restoration ordering.

## [v0.24.2] - 2026-10-20

### Fixed
- Ensure active input focus on tab switch and add bracketed paste mode support in Copilot CLI.

## [v0.24.1] - 2026-10-19

### Fixed
- Fix AltGr key handling on international keyboards, clipboard shortcuts, and shift-selection bypass in TUI full-screen mode.

## [v0.24.0] - 2026-10-18

### Added
- Terminal Split Panes (`REQ-UI-006`) with horizontal and vertical splits, draggable splitters, recursive binary-tree pane nodes, and Native AOT packaging support.

## [v0.23.2] - 2026-10-14

### Fixed
- Resolve i18n key gaps, ConPTY lifecycle disposal leak prevention, and zero-allocation stream buffer pooling (`ArrayPool<byte>.Shared`).

## [v0.23.1] - 2026-10-14

### Fixed
- Resolve persistent failed status indicator on tab headers after subsequent successful commands.

## [v0.23.0] - 2026-10-12

### Added
- Disable parent breadcrumbs during active processes and add orange waiting indicator for interactive prompts.

## [v0.22.0] - 2026-10-10

### Added
- Desktop toast notifications on completion of long-running background tasks (`REQ-TERM-012`).
- Status bar outside terminal area with native Caps Lock indicator and interactive breadcrumbs.

## [v0.21.1] - 2026-10-09

### Fixed
- Normalize file browser paths and sanitize argument quoting for Windows File Explorer.

## [v0.21.0] - 2026-10-09

### Added
- Shortcut (`Ctrl+Shift+E`) and tab context menu action to open current tab working directory in Windows File Explorer.

## [v0.20.6] - 2026-10-08

### Fixed
- Resolve exponential `PropertyChanged` event subscription leak in `HistoryDrawerView`.

## [v0.20.5] - 2026-10-08

### Fixed
- Resolve memory spike on tab switch and memory leak on tab close; switch PTY chunk UI dispatch priority to Normal and trim StringBuilder buffer after bursts.

## [v0.20.4] - 2026-10-07

### Added
- Headless UI tests and ViewModel history search intent.

## [v0.20.3] - 2026-10-07

### Refactor
- Modularize localization dictionaries (DE, EN, FR, ES, IT, PT), modular shell session, and synchronize architecture specifications.

## [v0.20.2] - 2026-10-07

### Fixed
- Restore auto-select of search query input when opening history drawer.

## [v0.20.1] - 2026-10-07

### Maintenance & Chores
- Clean Code modular refactoring and CI two-stage quality gates integration.

## [v0.20.0] - 2026-10-07

### Added
- Padovan sequence path color stripe coding along tab headers for deterministic directory depth identification (`REQ-TAB-025`).

## [v0.19.0] - 2026-10-06

### Added
- auto-select search query on opening history drawer and cancel selection on arrow keys
- sort global search by MRU recency for equal match scores

### Maintenance & Chores
- update _agents submodule with standardized script resolution
