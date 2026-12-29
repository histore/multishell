# Presentation & MVVM Architecture

## 1. Overview & Purpose
The Presentation layer is built on **Avalonia UI 12.2** and **CommunityToolkit.Mvvm**, implementing strict separation between UI visual rendering (XAML Views) and reactive application state (ViewModels). It uses compiled bindings (`x:DataType`), modular partial classes for complex ViewModel management, and decoupled event handling for responsive terminal interactions.

## 2. Component Structure

```
Models/
├── CommandExecutionResult.cs          # Execution exit code and duration model (REQ-TERM-012)
├── PaneNavigationDirection.cs         # Left, Right, Up, Down directional focus (REQ-UI-006)
├── PaneSplitDirection.cs              # Vertical and Horizontal split orientation (REQ-UI-006)
├── PathBreadcrumbSegment.cs           # Interactive status bar breadcrumb segment (REQ-UI-010)
├── PathColorStripe.cs                 # Deterministic folder path color stripe model (REQ-TAB-025)
└── ProcessExecutionState.cs           # Idle, Running, Success, Failed state enum (REQ-TERM-012)

Services/
├── IWindowCoordinatorService.cs       # Multi-window coordination contracts (ICoordinatedWindow, ICoordinatedTab, REQ-TAB-026)
├── WindowCoordinatorService.cs        # Thread-safe window registry, tab undocking/redocking & cross-window transfers
├── IPathColorCodingService.cs         # Path color stripe computation contract (REQ-TAB-025)
├── PathColorCodingService.cs          # Deterministic folder color coding with Padovan scaling
├── IToastNotificationService.cs       # Platform toast notification contract (REQ-TERM-012)
├── WindowsToastNotificationService.cs # Native Windows toast notification dispatcher
├── PathBreadcrumbParser.cs            # Breadcrumb segment extraction from directory paths (REQ-UI-010)
├── IDispatcherService.cs              # UI-thread marshaling & timer abstraction (BL-ARCH-001)
├── AvaloniaDispatcherService.cs       # Avalonia Dispatcher.UIThread adapter
├── ITerminalModelAdapter.cs           # Terminal model & factory abstraction (BL-ARCH-001)
├── AvaloniaTerminalModelAdapter.cs    # SvcSystems.UI.Terminal model adapter
├── TerminalUiFeedCoordinator.cs       # Shared ANSI streaming, OSC color & batched UI feed (BL-QUAL-003)
├── UiServiceDefaults.cs               # Composition-root defaults for ViewModels (BL-MED-007)
├── UiFrameworkInfo.cs                 # UI framework metadata & hex color validation
├── TerminalTextFormatter.cs           # Path middle-ellipsis truncation & clipboard text cleaning
├── KeyboardStateHelper.cs             # Native Windows keyboard state reader (CapsLock, etc.)
├── IPlatformService.cs                # Platform integration abstraction (CapsLock, foreground window, URL launch)
├── WindowsPlatformService.cs          # Default Windows/cross-platform IPlatformService implementation
└── FileBrowserHelper.cs               # Platform-native file manager launcher (Windows Explorer, Finder, xdg-open)

ViewModels/
├── ViewModelBase.cs                   # Base ObservableObject
├── MainViewModel.cs                   # Root orchestrator & dependency wiring
├── MainViewModel.Persistence.cs       # Workspace initialization, multi-window restoration & persistence
├── MainViewModel.MultiWindow.cs       # Multi-window coordination, undocking/redocking & ICoordinatedWindow
├── MainViewModel.Tabs.cs              # Tab collection & lifecycle management
├── MainViewModel.TabNavigation.cs     # Tab selection, cycling, indexed switching & reordering
├── MainViewModel.Panes.cs             # Split-pane delegation commands for the active tab
├── MainViewModel.ClosedTabs.cs        # Recently closed tab history & restore commands
├── MainViewModel.Profiles.cs          # Shell profile selection & management
├── MainViewModel.Keybindings.cs       # Keybinding editor state, conflict handling & dynamic shortcuts (REQ-SET-002)
├── MainViewModel.Settings.cs          # Theme, font, language, and modal states
├── MainViewModel.CloseConfirmation.cs # Active-process exit confirmation dialog state & commands (REQ-UI-011)
├── MainViewModel.TabSwitcher.cs       # Quick tab switcher (Ctrl+Tab)
├── ActiveProcessTabItem.cs            # Active-process tab entry for close confirmation modal (REQ-UI-011)
├── Panes/
│   ├── IPaneNodeViewModel.cs          # Binary tree node contract (IsLeaf, GetLeaves, FindParent, FindLeaf)
│   ├── LeafPaneNodeViewModel.cs       # Leaf node wrapping TerminalPaneViewModel
│   ├── SplitPaneNodeViewModel.cs      # Binary split container (direction, ratio, child nodes)
│   ├── TerminalPaneViewModel.cs       # Independent pane session & lifecycle
│   ├── TerminalPaneViewModel.Streaming.cs # Per-pane PTY streaming, batching & activity status
│   └── TerminalPaneViewModel.Search.cs # Per-pane in-terminal search state & commands
├── TerminalTabViewModel.cs            # Tab state, title coordination & delegation to active pane
├── TerminalTabViewModel.Navigation.cs # Buffer scrolling/clearing & path breadcrumb navigation
├── TerminalTabViewModel.Panes.cs      # Binary tree split operations, directional navigation, focus & zoom
├── TerminalTabViewModel.ExecutionState.cs # Process status, activity timers, badges & toast notifications
├── TerminalTabViewModel.Streaming.cs  # Output batching & ANSI buffer streaming
├── TerminalTabViewModel.History.cs    # Path & directory history synchronization
├── TerminalTabViewModel.HistoryActions.cs # History command execution, insertion & deletion commands
├── TerminalTabViewModel.Search.cs     # Tab-level search state & active-pane delegation (REQ-TERM-006)
├── TerminalTabViewModel.Renaming.cs   # Custom renaming & color palette tagging
├── ClosedTabItemViewModel.cs          # Reopenable closed tab history item
├── GlobalHistoryItem.cs               # Unified command/directory item for the History Overlay
├── KeybindingEditorItemViewModel.cs   # Row model for keybinding editor actions (REQ-SET-002)
└── TerminalProfileItemViewModel.cs    # Selectable profile item in UI

Views/
├── MainWindow.axaml                   # Root window XAML layout
├── MainWindow.axaml.cs                # Window lifecycle, breadcrumb folder picker & backdrop setup
├── MainWindow.Tabs.cs                 # Tab drag-and-drop & header interaction
├── MainWindow.TabDropAndRename.cs     # Drag-and-drop navigation & inline tab renaming
├── MainWindow.Keyboard.cs             # Global keyboard shortcut routing via KeybindingRouter
├── KeybindingRouter.cs                # Centralized keybinding resolution & action dispatcher (REQ-SET-002)
├── AvaloniaKeyGestureMapper.cs        # Avalonia Key/KeyModifiers <-> KeyGestureSpec adapter (REQ-SET-002)
├── MainWindow.HistoryDrawer.cs        # Centered History Overlay toggle & events
├── SplitPaneContainerControl.cs       # Dynamic recursive renderer with Grid & GridSplitter + View Cache
├── TerminalPaneView.axaml             # Individual pane control with terminal, active border & mini toolbar
├── TerminalPaneView.axaml.cs          # Pane lifecycle & focus handling
├── TerminalPaneView.Keyboard.cs       # Terminal keyboard shortcuts, AltGr, clipboard & pane routing
├── TerminalPaneView.Links.cs          # Per-pane pointer link & hover detection, Ctrl+wheel zoom
├── TerminalTabView.axaml              # Tab host containing SplitPaneContainerControl
├── TerminalTabView.axaml.cs           # SplitPaneContainerControl data binding
├── TerminalFocusHelper.cs             # Active terminal focus resolution & restoration
├── FunctionKeyRouting.cs              # Terminal vs. app function key routing policy
├── StoragePickerHelper.cs             # Shared Avalonia IStorageProvider file/folder picker helper (BL-LOW-005)
├── ClipboardHelper.cs                 # Shared defensive clipboard read/write & paste helper (BL-LOW-005)
├── ShellTypeToIntConverter.cs         # AOT-safe ComboBox index <-> ShellType converter
├── Controls/
│   ├── SettingsMenuButton.axaml       # Settings flyout menu button (theme, language, font size, modals)
│   ├── SettingsMenuButton.axaml.cs    # Settings menu navigation event bridge
│   ├── StatusBarView.axaml            # Bottom status bar (process activity, breadcrumbs, zoom/caps/shell)
│   └── StatusBarView.axaml.cs         # StatusBarView UserControl code-behind
└── Dialogs/                           # Modal overlay & empty-state views (Profiles, About, Help, HistoryDrawer, Welcome)
    ├── AboutModalView.axaml           # About dialog layout
    ├── AboutModalView.axaml.cs        # About dialog code-behind
    ├── CloseConfirmModalView.axaml    # Active-process close confirmation modal layout (REQ-UI-011)
    ├── CloseConfirmModalView.axaml.cs # Close confirmation modal focus & keyboard/pointer handling
    ├── HelpModalView.axaml            # Keyboard shortcuts & help modal layout
    ├── HelpModalView.axaml.cs         # Help modal code-behind
    ├── KeybindingsModalView.axaml     # Custom keybinding editor & collision bypass modal (REQ-SET-002)
    ├── KeybindingsModalView.axaml.cs  # Key capture & modal backdrop interaction (REQ-SET-002)
    ├── ProfilesModalView.axaml        # Terminal profiles manager modal layout
    ├── ProfilesModalView.axaml.cs     # Terminal profiles manager modal code-behind
    ├── HistoryDrawerView.axaml        # History Drawer overlay layout
    ├── HistoryDrawerView.axaml.cs     # Drawer open/toggle & filter selection sync
    ├── HistoryDrawerView.Keyboard.cs  # Drawer arrow navigation & tab cycling
    ├── HistoryDrawerView.Actions.cs   # Drawer command/directory execute & paste
    ├── TabSwitcherOverlayView.axaml   # Quick tab switcher HUD overlay layout (REQ-TAB-019, REQ-TAB-027)
    ├── TabSwitcherOverlayView.axaml.cs # Quick tab switcher HUD overlay code-behind
    ├── WelcomeDashboardView.axaml     # Empty-state welcome dashboard & quick-launch profile cards
    └── WelcomeDashboardView.axaml.cs  # WelcomeDashboardView UserControl code-behind
```

## 3. Core ViewModels

### 3.1 `MainViewModel` (Partial Composition)
To avoid monolithic classes, `MainViewModel` is divided across functional partial files:
* **`MainViewModel.cs`**:
  * Root properties: active tab reference, window title resolution, status indicators.
  * Dependency injection constructor accepting services (`IShellProcessService`, `ITerminalProfileService`, `IThemeService`, `ILocalizationService`, `ITabStatePersistenceService`, `IFontSizeService`, `IPathCommandHistoryService`, `IDirectoryHistoryService`, `IPathColorCodingService`, `IToastNotificationService`, `IWindowCoordinatorService`, `IDispatcherService`, `ITerminalModelFactory`).
  * Manages path command history lifecycle: migrates legacy tab command histories on load and invokes `_pathCommandHistoryService.PruneNonExistentPaths()` prior to saving state on application shutdown.
* **`MainViewModel.Tabs.cs`**:
  * Manages `ObservableCollection<TerminalTabViewModel> Tabs` and implements `ICoordinatedWindow` for multi-window orchestration (`REQ-TAB-026`).
  * Commands: `NewTabCommand`, `CloseTabCommand`, `CloseSelectedTabCommand` (`Ctrl+Shift+W` / `Ctrl+F4`), `CloseOtherTabsCommand`, `CloseTabsToRightCommand`, `ReopenClosedTabCommand`, `DuplicateTabCommand`, `MoveTabCommand`, `UndockTabCommand` (`Ctrl+Shift+U`), `DockBackTabCommand`, `CloseWindowCommand`.
  * Supports Zero-PTY-Restart `DetachTab` / `AttachTab` and `CreateSatelliteViewModel()` for transferring running `TerminalTabViewModel` instances across primary and secondary windows via `IWindowCoordinatorService`.
  * `AddNewTabWithDirectory` supports explicit index placement via an optional `insertIndex` parameter.
  * `DuplicateTabCommand` calculates `insertIndex = targetIndex + 1`, placing newly duplicated tabs directly to the right of the active tab.
  * `OpenDirectoryFromDrop` handles file/folder drop navigation into the active or target tab, or creates a new tab when `openInNewTab` (Shift key) is active or when 0 tabs exist.
  * Maintains `ClosedTabs` history with preserved `CustomTitle` and `TabColor` for restoring recently closed tabs.
  * Path Color Stripes Coordination: listens to `PropertyChanged` on tabs; recalculates `PathColorStripes` on `WorkingDirectory` changes via `UpdateTabPathColorStripes(tab)`.
* **`MainViewModel.Profiles.cs`**:
  * Profile selection dropdown list and default launch profile selection.
  * Commands for creating, editing, and deleting custom terminal profiles.
* **`MainViewModel.Settings.cs`**:
  * Manages settings drawer/overlay visibility, language selection (`SelectedLanguage` two-way bound to `ComboBox`, `AvailableLanguages`, language flags `IsGerman`, `IsEnglish`, `IsFrench`, `IsSpanish`, `IsItalian`, `IsPortuguese`), independent application and terminal theme toggling (`ToggleAppTheme`, `ToggleTerminalTheme`, `SetAppTheme`, `SetTerminalTheme` with automatic debounced `TriggerSaveState()` persistence), and global font sizing.
* **`MainViewModel.TabSwitcher.cs` (`REQ-TAB-019`, `REQ-TAB-027`)**:
  * Quick switcher model backing `Ctrl+Tab` navigation with MRU (Most Recently Used) and index ordering.
  * Visual parity with tab headers: binds real-time process execution states (`IsRunning`, `ExecutionState`, `StatusGlyph`, `StatusColor`, `LastExitCode`), output activity pulse, Padovan path color stripes, and tab accent colors to switcher rows.
  * Direct tab closure via row hover close button (`CloseTabCommand`).

### 3.2 `TerminalTabViewModel`
Backs an individual terminal tab instance and coordinates multiple split panes via modular partial classes:
* **`TerminalTabViewModel.cs`**:
  * Tab lifecycle orchestrator, window title coordination, and delegator to the active `TerminalPaneViewModel`.
  * Manages active pane reference (`ActivePane`), tab-level focus requests, and pane hierarchy root node (`DisplayRootNode`).
  * `OpenInFileBrowserCommand`: Launches the platform-native file browser (`FileBrowserHelper`) for the active pane's current `WorkingDirectory` with user profile fallback.
* **`TerminalTabViewModel.Panes.cs`**:
  * Binary tree split operations (`SplitVerticalCommand`, `SplitHorizontalCommand`, `CloseActivePaneCommand`, `ToggleZoomCommand`).
  * Directional pane focus navigation (`NavigatePane`) and tree traversal.
  * Handles auto-collapse on pane shell exit.
* **`TerminalTabViewModel.ExecutionState.cs` (`REQ-TERM-012`, `REQ-UI-010`)**:
  * Tracks shell process execution states (`ProcessExecutionState`: `Idle`, `Running`, `Success`, `Failed`).
  * Dynamic status indicator glyphs, activity timer, and tooltips displaying last exit code and command execution duration.
  * Native desktop toast notifications (`IToastNotificationService` / `WindowsToastNotificationService`) for long-running commands (>= 10s) completing while the tab or window is in the background.
  * Parses interactive status bar breadcrumbs (`PathBreadcrumbs`) via `PathBreadcrumbParser`, disabling ancestor segments during active running commands to prevent illegal concurrent directory changes.
* **`TerminalTabViewModel.Streaming.cs`**:
  * Zero-allocation ANSI stream processing via `AnsiStreamProcessor` and batched UI thread flushing (`FlushPendingUiFeed`).
* **`TerminalTabViewModel.History.cs`**:
  * Injected with `IPathCommandHistoryService` and `IDirectoryHistoryService`.
  * Binds `CommandHistory` dynamically to the active pane's current `WorkingDirectory`.
  * Synchronizes path history changes in real time across tabs sharing the directory.
  * Records commands under their originating directory (tracking pending directory changes before OSC updates).
  * Exposes filtered collections (`FilteredCommandHistory`, `FilteredDirectoryHistory`, `FilteredGlobalHistory`).
  * Commands for executing, pasting, and navigating history entries (`ExecuteHistoryCommand`, `PasteHistoryCommand`, `NavigateToHistoryDirectory`, `PasteHistoryDirectory`, `InsertPath`).
* **`TerminalTabViewModel.Renaming.cs` (`REQ-TAB-020`)**:
  * Custom Tab Renaming & Tab Color Palette Tagging.
  * Exposes `CustomTitle`, `TabColor`, `IsRenaming`, `RenameBuffer`, `HasCustomTitle`, `HasTabColor`, `TabColorBrush`.
  * `DisplayTitle` returns user-assigned custom title when set, falling back to dynamic middle-ellipsis formatted path/title.
  * Commands: `StartRenamingCommand`, `CommitRenamingCommand`, `CancelRenamingCommand`, `ResetCustomTitleCommand`, `SetTabColorCommand`.
  * Event: `FocusRenameBoxRequested` dispatched to view to select and focus the inline `TextBox`.
* **Deterministic Folder Path Color Stripes (`REQ-TAB-025`)**:
  * Exposes `PathColorStripes` collection (`IReadOnlyList<PathColorStripe>`) and `HasPathColorStripes` boolean indicator.
  * Populated with deterministic color stripes representing each directory depth level from left to right (up to 16 visible stripes).
  * Color stripes use Padovan sequence width multipliers (1, 2, 3, 4, 5, 7, 9, 12, 16, 21, 28, 37) and golden-ratio hue distribution for distinct, aesthetically harmonious identification.
* **`TerminalPaneViewModel`**:
  * Encapsulates an independent `IShellSession`, `TerminalControlModel`, `AnsiStreamProcessor`, in-terminal search, and active focus border state.
  * Exposes in-terminal search state (`REQ-TERM-006`): `IsSearchOpen`, `SearchQuery`, `SearchResultCount`, `CurrentSearchResultIndex`, and `SearchMatchSummary` (`"m/n"` or `"No results"`).
  * Commands: `OpenSearchCommand`, `CloseSearchCommand`, `ToggleSearchCommand`, `SearchNextCommand`, `SearchPreviousCommand`.

### 3.3 Split Pane Tree Architecture (`REQ-UI-006`)
* **Binary Tree Representation (`ViewModels/Panes/`)**:
  * An individual tab manages a recursive binary tree of `IPaneNodeViewModel` nodes (`LeafPaneNodeViewModel` and `SplitPaneNodeViewModel`).
  * `TerminalPaneViewModel`: Encapsulates an independent `IShellSession`, `TerminalControlModel`, `AnsiStreamProcessor`, execution state, in-terminal search, and active focus state.
  * Tree operations (`Split`, `Close`, `Navigate`, `Zoom`, `Resize`):
    * `SplitActivePane(direction)`: Replaces the target leaf with a new `SplitPaneNodeViewModel` containing the original leaf and a freshly spawned sibling leaf sharing the working directory.
    * `ClosePane(pane)`: Collapses the split node, lifting the surviving sibling up to replace the parent split node.
    * Auto-collapse on exit: When a shell session inside a pane terminates, `PaneExited` automatically removes the pane and collapses the parent split.
    * Directional navigation: `NavigatePane(direction)` cycles focus across active split panes (`Left`/`Up` to previous pane, `Right`/`Down` to next pane) via `Alt+ArrowKeys` or `F6`/`Shift+F6`.
    * Zoom/Maximize: `ToggleZoom()` isolates the active leaf node in the visual tree without destroying the underlying binary tree state (`Alt+Shift+Z`).
* **Zero-Reallocation Recursive View Host (`SplitPaneContainerControl.cs`)**:
  * Dynamically maps `SplitPaneNodeViewModel` to an Avalonia `Grid` with star row/column definitions and interactive `GridSplitter`.
  * Implements `_viewCache` dictionary reusing existing `TerminalPaneView` instances across tree reorganizations, preventing control recreation, input lag, or terminal disconnects.

## 4. UI Rendering & Views

### 4.1 `MainWindow.axaml` Layout
* **Top Header / Draggable Tab Bar**:
  * Custom 30px draggable title bar integrating window controls (minimize, maximize, close).
  * `ItemsControl` bound to `Tabs` with custom tab items supporting double-click or `Ctrl+Shift+F2` inline renaming (`TextBox.tabRenameBox`), top deterministic folder path color stripes (`ItemsControl` bound to `PathStripes`, REQ-TAB-025), bottom accent indicator bar (`TabColorBrush`), process status badge (`REQ-TERM-012`), right-click `ContextMenu` (Rename `Ctrl+Shift+F2`, Reset Name, 9-color Palette submenu, Duplicate `Ctrl+Shift+D`, Close `Ctrl+Shift+W` / `Ctrl+Shift+F4`, Close Other Tabs, Close Tabs to Right), and active selection indication.
  * Drag-and-drop support (`DragDrop.AllowDrop="True"`): dragging over tab items dynamically activates the hovered tab, and dropping files navigates or opens a new tab.
  * Drag hover auto-scrolling: hovering over overflow scroll arrow buttons (`‹` / `›`) during any active drag operation (external files or tab drag) automatically scrolls the tab bar sequentially (250ms dwell, then 320ms per tab step) to reveal hidden tabs.
* **Window KeyBindings & Keyboard Routing (`MainWindow.Keyboard.cs` & `FunctionKeyRouting.cs`)**:
  * Declarative `<Window.KeyBindings>` for quick tab actions: `Ctrl+Shift+T` (New Tab), `Ctrl+Shift+D` (Duplicate Tab), `Ctrl+Shift+W` and `Ctrl+Shift+F4` (Close Active Tab).
  * Function keys (`F1`..`F24`) are fundamentally passed through to the underlying terminal control to prevent collisions with CLI tools (Midnight Commander, htop, vim, Far Manager). MultiShell intercepts function keys strictly when pressed with `Ctrl+Shift` (`Ctrl+Shift+F1` Help Modal, `Ctrl+Shift+F2` Inline Rename, `Ctrl+Shift+F3` Search Navigation, `Ctrl+Shift+F4` Close Active Tab).
  * Tunnel preview event handler `OnWindowKeyDown` intercepts global shortcuts before the terminal emulator control consumes them, routing tab switching (`Ctrl+Tab`, `Ctrl+PageUp`/`PageDown`), tab reordering (`Ctrl+Shift+PageUp`/`PageDown`), and tab closing (`Ctrl+Shift+W`, `Ctrl+Shift+F4`).
* **Main Terminal Host Panel**:
  * Persistent tab hosting via `Panel` with `IsVisible="{Binding IsSelected}"` binding. This retains ConPTY streams, terminal ANSI buffers, and scrollback without unmounting controls upon tab switching.
  * Drag-and-drop surface (`TerminalContentArea`): dropping folders or files navigates the active terminal (or containing folder for files), and holding `Shift` opens a new tab.
* **Bottom Status Bar**:
  * Left: Process execution status glyph and live activity text (`SelectedTab.ExecutionStatusGlyph`, `SelectedTab.ProcessActivityText`).
  * Center: Interactive Path Breadcrumbs (`REQ-UI-010`, `SelectedTab.PathBreadcrumbs`). Clicking any ancestor breadcrumb navigates the active shell (`cd <path>`). Clicking the current folder segment or dropdown opens a native folder picker dialog (`ShowFolderPickerForBreadcrumbAsync`).
  * Right: Maximized Pane restore button (`SelectedTab.ToggleZoomCommand`), Persistence Error badge (`HasPersistenceError`, `FEAT-PERSIST-001`), Caps Lock amber badge (`KeyboardStateHelper`), Insert/Overwrite mode indicator, UTF-8 codepage badge, and active Shell Type badge.
* **Centered History Overlay**:
  * Floating centered modal overlay displaying searchable command, directory, and global history.
* **Quick Tab Switcher Overlay**:
  * Modal HUD overlay displayed during `Ctrl+Tab` navigation.
* **Active-Process Close Confirmation Modal (`CloseConfirmModalView`, `REQ-UI-011`)**:
  * Intercepts primary window close when active processes are running (`MainViewModel.CloseConfirmation.cs`), cancels any active Tab Switcher or inline tab rename, isolates modal keyboard routing in `MainWindow.Keyboard.cs`, and validates target tabs/secondary windows in `SwitchToActiveProcessTab`.

### 4.2 `TerminalTabView.axaml` & `TerminalPaneView.axaml`
* **`TerminalTabView.axaml`**: Hosts `SplitPaneContainerControl`, dynamically rendering the tab's recursive pane hierarchy (`DisplayRootNode`).
* **`TerminalPaneView.axaml`**: Hosts `SvcSystems.UI.Terminal.TerminalControl`, active pane border (`BorderBrush`/`BorderThickness`), floating top-right hover mini toolbar (split vertical/horizontal, zoom toggle, close pane), floating `SearchOverlay` border (search input box, match count summary, navigation and close buttons), and link hover adorner (`HoverLinkBorder`).
* Maps application themes (Xterm 16 colors and 24-bit TrueColor) to terminal color palettes. `ApplyTerminalTheme` updates `TerminalScope.Resources`, flushes `Terminal.ClearFormattedTextCache()`, and invalidates visual tree elements (`Terminal`, visual children, and `TerminalSurface`) to guarantee immediate redraw.
* Intercepts pointer events for link opening, right-click paste/copy, and focus transfer.

### 4.3 Terminal Focus Management & Restoration (`TerminalFocusHelper`)
* Solves focus loss when dismissing overlays (History Drawer, Settings modal, Profile dialog) or switching tabs.
* Traverses the visual tree to resolve the active `TerminalControl` matching the selected `TerminalTabViewModel`.
* Prevents accidentally targeting hidden/background tabs when multiple tab views exist simultaneously in the visual panel.
* Leverages `ResolveActiveControl` with `IsEffectivelyVisible` validation, falling back gracefully to the first visible terminal instance if no direct match is found.

## 5. View Resolution & Native AOT Compatibility
* **[`ViewLocator`](../../../ViewLocator.cs)** implements Avalonia's `IDataTemplate`.
* Explicitly maps known ViewModel types (`TerminalTabViewModel` -> `TerminalTabView`) without reflection scanning, ensuring compatibility with Native AOT compilation.

## 6. Startup, Single-Instance & CLI Integration
* **`Program.cs`, `ISingleInstanceService` / `SingleInstanceService` & `IStartupPathResolver` / `StartupPathResolver`**:
  * On launch, verifies `SingleInstanceService.IsFirstInstance` using `Local\MultiShell_SingleInstance_Mutex` unless `--multi-instance`, `--new-instance`, or `-m` is passed.
  * If a secondary instance is detected, it resolves CLI arguments via `IStartupPathResolver` / `StartupPathResolver` (converting folders or file paths into target working directories) and transmits the path through the user-isolated pipe (`MultiShell_IPC_Pipe_<UserName>`) with backward-compatibility fallback to `MultiShell_IPC_Pipe` via `SendArgsToFirstInstanceAsync`, exiting immediately (ExitCode 0).
  * If the first instance, it starts the background Named Pipe server (`StartServer()`) and passes any initial directory into `App` / `MainViewModel`.
* **`App.axaml.cs`**:
  * Subscribes to `SingleInstanceService.DirectoryOpenRequested`.
  * Dispatches incoming path requests to the UI thread, bringing `MainWindow` to the foreground via `BringToForeground()` (including Win32 `SetForegroundWindow` fallback) and invoking `MainViewModel.AddNewTabWithDirectory(...)`.
