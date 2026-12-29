# Module Requirements: Presentation & User Interface

> **Specification Path**: `docs/requirements/modules/presentation.md`  
> **Parent Hub**: [`REQUIREMENTS.md`](../../../REQUIREMENTS.md)

This document defines the functional and non-functional requirements specific to the **Presentation, User Interface, and Window Interaction** subsystem of MultiShell. It covers the tab strip, drag-and-drop mechanics, tab switching overlays, keyboard navigation, dialogs, empty-state dashboard, and future split panes.

---

## Module Overview
- **Module Name**: Presentation & User Interface
- **Scope Identifier**: `UI` / `TAB`
- **Architecture Contract**: [`docs/architecture/modules/presentation.md`](../../architecture/modules/presentation.md)
- **Primary Domain Specialist**: `UIDesigner`

---

## Requirements

### `[REQ-TAB-001]` Tabbed User Interface & Dynamic Tab Creation

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to see an intuitive tab bar at the top of the window and open new tabs via an Add Tab button (`+`) or `Ctrl+Shift+T`, each running an isolated shell instance with its own output view.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** the application is running, **Then** a tab bar is rendered at the top of the window displaying all active tabs.
- [x] **AC-2**: **When** the user clicks the `+` button in the tab bar or presses `Ctrl+Shift+T`, **Then** a new tab is created with a unique title (e.g. `PowerShell 1`, `PowerShell 2`).
- [x] **AC-3**: **Then** the newly created tab becomes the active/selected tab immediately.
- [x] **AC-4**: **When** switching between tabs, **Then** the terminal view switches instantly without losing running process state, scrollback, or output.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/MainViewModelTests.cs`

---

### `[REQ-TAB-010]` Tab Keyboard Shortcuts (`Ctrl+Shift+T` / `Ctrl+Shift+D`)

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to duplicate the active tab with identical working directory using `Ctrl+Shift+D` and open new tabs via `Ctrl+Shift+T`.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** an active tab with working directory `D:\project`, **When** the user presses `Ctrl+Shift+D`, **Then** a new tab is created in `D:\project` and placed directly to the right of the active tab.
- [x] **AC-2**: **When** pressing `Ctrl+Shift+T`, **Then** a new tab is created using the default profile and selected.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/MainViewModelTests.cs`

---

### `[REQ-TAB-011]` Tab Drag & Drop Reordering

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to reorder tabs by clicking and dragging a tab header horizontally to a new position in the tab strip.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** multiple open tabs, **When** dragging a tab header past another tab, **Then** the tabs swap positions in real time.
- [x] **AC-2**: **When** releasing the mouse button, **Then** the new order is finalized and preserved.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-TAB-014]` Tab Bar Overflow Visualization & Quick Tab Navigation

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user with many tabs open,  
> **I want** subtle gradient fade indicators and scroll arrow buttons when tabs overflow the window width, along with a quick tab menu button (`≡ ▾`) to see and jump to any tab.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** tabs exceeding visible width, **Then** left and right edge gradient indicators and navigation buttons (`‹` / `›`) appear.
- [x] **AC-2**: **When** clicking `‹` or `›`, **Then** the tab bar scrolls horizontally to reveal clipped tabs.
- [x] **AC-3**: **When** selecting a tab outside the viewport, **Then** it automatically scrolls into full view.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-TAB-016]` Tab Navigation & Cycling via Mouse Wheel over Tab Bar

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to cycle through open tabs by rotating the mouse wheel over the tab bar area.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** multiple open tabs, **When** the user rotates the mouse wheel upwards over the tab bar, **Then** the previous tab is selected.
- [x] **AC-2**: **When** rotating downwards, **Then** the next tab is selected.
- [x] **AC-3**: **Then** the tab bar automatically scrolls to keep the selected tab in view.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-TAB-018]` Comprehensive Tab Keyboard Navigation & Reordering Shortcuts

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** keyboard shortcuts to cycle tabs (`Ctrl+Tab`, `Ctrl+Shift+Tab`, `Ctrl+PageDown`, `Ctrl+PageUp`), jump to numbered tabs (`Ctrl+1`..`8`, `Ctrl+9`), close active tab (`Ctrl+Shift+W` / `Ctrl+Shift+F4`), and move tabs left/right (`Ctrl+Shift+PageUp`/`PageDown`).

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: `Ctrl+Tab` / `Ctrl+PageDown` selects the next tab (cyclic wrap-around).
- [x] **AC-2**: `Ctrl+Shift+Tab` / `Ctrl+PageUp` selects the previous tab (cyclic wrap-around).
- [x] **AC-3**: `Ctrl+1`..`8` jumps to the 1st through 8th tab; `Ctrl+9` jumps to the last tab.
- [x] **AC-4**: `Ctrl+Shift+W` or `Ctrl+Shift+F4` closes the active tab.
- [x] **AC-5**: `Ctrl+Shift+PageUp` / `Ctrl+Shift+PageDown` moves the tab left / right.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/MainViewModelTests.cs`

---

### `[REQ-TAB-019]` Unified Interactive Tab Switcher Overlay (`Ctrl+Tab` & Tab Bar Menu Button)

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** a unified Tab Switcher HUD overlay triggered via keyboard (`Ctrl+Tab`) or tab menu button (`≡ ▾`) to preview and switch between all open terminal tabs.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **When** pressing `Ctrl+Tab`, **Then** a centered floating Quick Tab Switcher HUD appears showing open tabs with shell badges and directories.
- [x] **AC-2**: **When** repeatedly pressing `Tab` while holding `Ctrl`, **Then** selection cycles forward; with `Shift`, it cycles backward.
- [x] **AC-3**: **When** releasing `Ctrl`, **Then** the selected tab is activated and the terminal receives focus.
- [x] **AC-4**: **When** pressing `Escape`, **Then** the overlay closes without changing the active tab.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/MainViewModelTabTests.SwitcherAndCycling.cs`

---

### `[REQ-TAB-020]` Custom Tab Renaming & Tab Color Palette Tagging

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to rename terminal tabs with custom titles (via double-click or context menu) and assign colored accent tags so that I can easily identify and organize parallel workspaces.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** an open tab, **When** double-clicking the tab header title or selecting `Rename Tab` (`Ctrl+Shift+F2`), **Then** an inline edit box opens to edit the custom title.
- [x] **AC-2**: **When** confirming the new name (pressing `Enter` or clicking outside), **Then** the tab displays the custom title.
- [x] **AC-3**: **When** the custom title is cleared or reset, **Then** the tab falls back to dynamic directory/process naming.
- [x] **AC-4**: **When** right-clicking a tab and selecting a color from the 9-color palette submenu, **Then** an accent color indicator bar is rendered on the tab header.
- [x] **AC-5**: **When** MultiShell restarts, **Then** custom tab titles and assigned colors are persisted and restored from `tabs_state.json`.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/TabRenamingAndColorTests.cs`

---

### `[REQ-TAB-022]` Dynamic Tab Creation via Double-Click on Empty Tab Bar Area

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to double-click in the empty area of the tab bar to quickly open a new terminal tab.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** MultiShell running with tabs, **When** double-clicking in the empty space of the tab bar, **Then** a new tab is created and selected.
- [x] **AC-2**: **When** double-clicking directly on interactive controls (tab button, scroll buttons), **Then** empty-space tab creation does not fire.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-TAB-023]` Tab Switcher Direct Tab Closure via Hover Close Button

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user with multiple tabs open in the Tab Switcher overlay,  
> **I want** to hover over any tab entry to see an "✕" close button at the right edge and click it to directly close that tab while keeping the Tab Switcher overlay open.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **When** hovering over a row in the switcher list, **Then** an "✕" close button becomes smoothly visible (`Opacity = 0.6`, `1.0` on direct hover).
- [x] **AC-2**: **When** clicking "✕", **Then** the tab is closed and added to `ClosedTabs`, and the switcher remains open with updated count.
- [x] **AC-3**: **When** the last remaining tab in the switcher is closed, **Then** the switcher closes and the empty dashboard displays.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-TAB-024]` File & Folder Drag-and-Drop Navigation, Shift-Tab Creation & Tab Bar Drag-Over Activation

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to drag files or folders onto the terminal surface to navigate the active shell, hold `Shift` while dropping to create a new tab in that directory, and have tabs in the tab bar activate automatically when dragging over them.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Dropping a directory onto the terminal surface navigates the active terminal to that directory (`cd`).
- [x] **AC-2**: Dropping a file onto the terminal navigates to its parent directory.
- [x] **AC-3**: Dropping with `Shift` held creates a new tab initialized to that folder.
- [x] **AC-4**: Dragging over a tab header immediately activates that tab.
- [x] **AC-5**: Hovering over overflow scroll arrows (`‹` / `›`) during active drag auto-scrolls the tab bar sequentially (250ms dwell, then 320ms per step).

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/StartupPathResolverTests.cs`

---

### `[REQ-TAB-025]` Tab Path Color Stripes Coding (All Folders & Deterministic Padovan Width)

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user working across multiple repositories or sibling directories,  
> **I want** each folder level in the working directory path to receive a deterministic color segment arranged horizontally across a fixed-height top bar on the tab, displaying all folders statically without dynamic cross-tab omission or jumping,  
> **so that** related tabs are instantly recognized by their characteristic color pattern while the tab display remains calm and stable.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Each folder segment in a tab's working directory receives a deterministic, aesthetically pleasing color based on case-insensitive FNV-1a hashing and HSL color distribution.
- [x] **AC-2**: Color segments have a fixed base size (`BaseWidth = 9px`, `Height = 3px`), growing horizontally side-by-side from left to right.
- [x] **AC-3**: Width of each folder block scales with strictly increasing Padovan sequence multipliers (`[1, 2, 3, 4, 5, 7, 9, 12, 16, 21, 28, 37]`), giving higher directory levels smaller blocks and deeper levels wider blocks.
- [x] **AC-4**: All folder levels of the directory path are displayed statically; no dynamic cross-tab omission occurs, preventing jumping or shifting of stripes when other tabs are opened, closed, or navigated.
- [x] **AC-5**: Drive root indicators (e.g. `C:`) are omitted so that the color stripes focus on actual directories.
- [x] **AC-6**: When tabs reside in subfolders of a shared structure (e.g. `C:\dt\project\Services` and `C:\dt\project\Core`), they naturally share identical color blocks from left to right for shared ancestors (`dt`, `project`).
- [x] **AC-7**: The width of the tab is strictly determined by its content (icon, title, close button) and never expanded by the color bar. When the unscaled length of the color blocks reaches or exceeds the tab's available width, the entire bar scales down proportionally preserving the relative widths of all blocks (`Viewbox Stretch="Fill" StretchDirection="DownOnly"` constrained by `MaxWidth="{Binding #TabContentPanel.Bounds.Width}"`).

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/PathColorCodingServiceTests.cs`, `MultiShell.Tests/TabPathColorCodingIntegrationTests.cs`

---

### `[REQ-UI-001]` Modern UI Theme, Header Toolbar & Visual Polish

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** a sleek modern dark interface with a top toolbar featuring brand identity, smooth tabs, and quick action buttons.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Top toolbar displays brand logo, title, tab bar, and quick-action buttons (`📜 History`, `⚙ Settings`).

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-UI-002]` Interactive Help & Keyboard Shortcuts Guide

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** an interactive Help modal (accessible via `Ctrl+Shift+F1` or settings menu) showing all keyboard shortcuts and feature explanations.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Pressing `Ctrl+Shift+F1` opens a modal dialog displaying shortcuts and guides.
- [x] **AC-2**: Pressing `Escape` or clicking `✕` closes the modal.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-UI-003]` About Dialog & Technology Information

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** an About dialog displaying version information, architecture overview, and technology stack.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Dialog displays semantic version, tech stack (.NET 10, Avalonia 12, ConPTY), and third-party notices.
- [x] **AC-2**: Pressing `Escape` or clicking `✕` closes the modal.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-UI-004]` 7-Level Font Size Settings for App and Terminal

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** to adjust the font size of both the application UI and the terminal independently across 7 distinct levels, with persistent storage across sessions.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: 7 selectable levels (1 to 7; default level 4) for App Font Size (`0.80x` to `1.30x`) and Terminal Font Size (`10.0pt` to `21.0pt`).
- [x] **AC-2**: Preferences are loaded and restored from `WorkspaceState`.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/FontSizeServiceTests.cs`

---

### `[REQ-UI-005]` Zoom & Font-Size Keyboard & Mouse Wheel Shortcuts

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user,  
> **I want** quick zoom shortcuts (`Ctrl++`, `Ctrl+-`, `Ctrl+0`, `Ctrl+MouseWheel`) to dynamically adjust font sizes.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: `Ctrl++` / `Ctrl+NumpadPlus` increments font size level.
- [x] **AC-2**: `Ctrl+-` / `Ctrl+NumpadMinus` decrements font size level.
- [x] **AC-3**: `Ctrl+0` / `Ctrl+Numpad0` resets to standard default Level 4 (14pt).
- [x] **AC-4**: `Ctrl+MouseWheel` over terminal zooms font size.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-UI-008]` Empty State Welcome & Terminal Profile Selector Dashboard

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.1.0`

#### User Story
> **As a** user, when all terminal tabs are closed,  
> **I want** an attractive welcome dashboard with instructions and interactive quick-launch cards for all available terminal profiles.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: When `Tabs.Count == 0`, the empty state dashboard displays logo, title, and quick-launch profile cards.
- [x] **AC-2**: Clicking a profile card or pressing `Ctrl+Shift+T` opens a new tab and dismisses the dashboard.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-UI-006]` Split Panes (Horizontal & Vertical Session Splits within Tab)

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v1.1.0`

#### User Story
> **As a** power user,  
> **I want** to split an active tab into horizontal or vertical panes (`Alt+Shift+➔` / `Alt+Shift+V` and `Alt+Shift+⬇` / `Alt+Shift+H`), navigating between them with `Alt+ArrowKeys` (or `F6`/`Shift+F6`) and resizing separators with the mouse or `Ctrl+Alt+ArrowKeys`.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** an active tab, **When** triggering vertical split (`Alt+Shift+➔` or `Alt+Shift+V`), **Then** the tab view divides vertically into two side-by-side panes with the same profile and working directory.
- [x] **AC-2**: **When** triggering horizontal split (`Alt+Shift+⬇` or `Alt+Shift+H`), **Then** the focused pane divides into two stacked panes.
- [x] **AC-3**: **When** typing keyboard inputs, **Then** only the currently focused pane receives keystrokes, indicated by an active border highlight.
- [x] **AC-4**: **When** pressing `Alt+ArrowKeys` (or `F6`/`Shift+F6`), **Then** focus navigates to the adjacent pane in that direction.
- [x] **AC-5**: **When** a shell process inside a pane exits or the user closes the pane (`Ctrl+Shift+W`), **Then** that pane collapses and remaining panes expand.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/SplitPaneTreeTests.cs`, `MultiShell.Tests/SplitPaneTabIntegrationTests.cs`

---

### `[REQ-SNIP-001]` Customizable Snippet & Quick Command Launcher

- **Status**: `DEPRECATED`
- **Type**: `Functional`
- **Target Release**: `v1.2.0`
- **Superseded By**: [`REQ-HIST-005`](search-and-drawer.md#req-hist-005-global-panel-actions-commands--snippets-integration) (Global Panel Actions, Commands & Snippets Integration)

#### User Story
> **As a** developer,  
> **I want** a quick snippet drawer or overlay with tagged PowerShell scripts and Docker/Git commands that can be inserted or executed with a single click.

#### Deprecation Note
> Deprecated by user instruction: There will be no separate snippet drawer or separate command palette. Snippets and quick scripts are integrated directly as a tab/feed in the unified Global Overlay Panel (`REQ-HIST-005` in `search-and-drawer.md`).

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Superseded and integrated into the unified Global Overlay Panel (`REQ-HIST-005`).

---

### `[REQ-AI-001]` Context-Aware AI Command Generator & Auto-Suggest

- **Status**: `BACKLOG`
- **Type**: `Functional`
- **Target Release**: `v1.3.0`

#### User Story
> **As a** terminal user,  
> **I want** an integrated AI assistant overlay (`Ctrl+I` / `Ctrl+K`) that translates natural language requests into contextual PowerShell commands using local LLMs (Ollama) or Cloud APIs (OpenAI/Gemini).

#### Acceptance Criteria (Given-When-Then)
- [ ] **AC-1**: Pressing `Ctrl+I` opens a prompt overlay generating commands from natural language input.
- [ ] **AC-2**: `Enter` executes the command; `Tab` pastes into terminal prompt; `Escape` cancels.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`

---

### `[REQ-LNC-001]` Launcher Search & Item Filtering

- **Status**: `DEPRECATED`
- **Type**: `Functional`
- **Target Release**: `v1.3.0`
- **Superseded By**: [`REQ-HIST-005`](search-and-drawer.md#req-hist-005-global-panel-actions-commands--snippets-integration) (Global Panel Actions, Commands & Snippets Integration; `REQ-UI-009` is also deprecated)

#### User Story
> **As a** user,  
> **I want** a quick launcher search box to filter across all available commands, profiles, and history items.

#### Deprecation Note
> Deprecated by user instruction: Replaced and superseded by the Centered History & Directory Overlay (`Ctrl+Shift+H` / `Ctrl+Shift+L` / `Ctrl+Shift+MiddleClick`, `REQ-TAB-012`) and the unified Global Overlay Panel (`REQ-HIST-005`; the previously planned separate `REQ-UI-009` Command Palette is also deprecated).

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Superseded and covered by `REQ-TAB-012` and `REQ-HIST-005`.

---

### `[REQ-UI-009]` Modal Command Palette (`Ctrl+Shift+P`)

- **Status**: `DEPRECATED`
- **Type**: `Functional`
- **Target Release**: `v1.2.0`
- **Superseded By**: [`REQ-HIST-005`](search-and-drawer.md#req-hist-005-global-panel-actions-commands--snippets-integration) (Global Panel Actions, Commands & Snippets Integration)

#### User Story
> **As a** keyboard-centric developer,  
> **I want** a quick command palette overlay invoked via `Ctrl+Shift+P`,  
> **so that** I can trigger any MultiShell action, setting, profile launch, or view toggle purely via fuzzy-typed keyboard input without touching the mouse.

#### Deprecation Note
> Deprecated by user instruction: There will be no separate modal command palette. Application actions, settings toggles, profile launches, and commands are integrated directly into the unified Global Overlay Panel (`REQ-HIST-005` in `search-and-drawer.md`).

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: Superseded and integrated into the unified Global Overlay Panel (`REQ-HIST-005`).

---

### `[REQ-TAB-026]` Detachable Window Undocking & Redocking for Multi-Monitor Workflows

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v0.30.0`
- **Feature Specification**: [`docs/features/FEAT-TAB-026-multi-window-undocking.md`](../../features/FEAT-TAB-026-multi-window-undocking.md)

#### User Story
> **As a** multi-monitor user,  
> **I want** to drag a tab outside the main application window or select "Detach Tab" (`Ctrl+Shift+U`) from the tab context menu,  
> **so that** the terminal session continues running uninterrupted in a standalone secondary window and can be docked back into the primary window,  
> **and I want** a clear distinction between the Primary (Anchor) window and Secondary windows so that closing the Primary window cleanly saves and closes the entire workspace, while closing a Secondary window only closes that specific window.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** an open tab, **When** dragging the tab header beyond the MultiShell window boundary or selecting `Detach Tab` (`Ctrl+Shift+U`), **Then** a new independent MultiShell window spawns hosting that tab session without PTY restart.
- [x] **AC-2**: **When** dragging a detached tab back onto the tab bar of the primary window, **Then** it seamlessly re-integrates into the primary tab strip and closes the secondary window if it was its last tab.
- [x] **AC-3**: **When** clicking `[ ⇲ Zurück ins Hauptfenster ]` in a secondary window header, **Then** its active tab merges back into the primary window and the secondary window closes when no tabs remain.
- [x] **AC-4**: **When** closing a secondary window via `✕`, **Then** only that secondary window closes, its tabs are archived into `ClosedTabs`, and the primary window and other windows remain active.
- [x] **AC-5**: **When** closing the primary window via `✕` or `Alt+F4`, **Then** the entire multi-window workspace (primary and secondary window tab collections and active indices) is atomically persisted to `tabs_state.json` and all windows close cleanly without leaving orphaned PTY handles.
- [x] **AC-6**: **When** launching MultiShell after closing the primary window, **Then** the multi-window workspace is restored with original tab configurations.
- [x] **AC-7**: **Given** multi-window mode, **Then** secondary windows are visually distinguished via a header badge (`[Fenster 2 ⧉]`), quick dock-back button, and context-sensitive close button tooltips.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Feature Specification**: `docs/features/FEAT-TAB-026-multi-window-undocking.md`

### `[REQ-TAB-027]` Tab Switcher Overlay Real-Time Process & Tab Status Visual Parity

- **Status**: `IMPLEMENTED`
- **Type**: `Functional`
- **Target Release**: `v1.2.0`

#### User Story
> **As a** developer navigating between multiple parallel shell sessions using the Tab Switcher overlay (`Ctrl+Tab` or the tab menu button `≡ ▾`),  
> **I want** the Tab Switcher overlay items to reflect the exact current execution status and visual indicators as shown on the tab headers,  
> **so that** I can instantly recognize which background tasks are actively running, waiting for input, completed successfully, or failed without having to cycle through all tabs or inspect the top tab strip.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** an open tab running a specific shell profile, **When** opening the Tab Switcher overlay, **Then** the badge icon in each row displays the dynamic profile tag (`ShellIconTag`) instead of a hardcoded generic symbol.
- [x] **AC-2**: **Given** a command running or recently executed in a tab (`HasProcessStatus == true`), **When** the Tab Switcher overlay is displayed, **Then** each tab row renders the process status badge with matching glyph (`ExecutionStatusGlyph`) and theme-aware foreground brush (`ExecutionStatusForeground`): `●` (Streaming active output, Cyan/Blue), `○` (Waiting for input / silent after 1.5s, Striking Orange), `✓` (Process completed with exit code 0, Green), `✕` (Process failed with non-zero exit code, Red).
- [x] **AC-3**: **Given** a tab whose last process failed with an error exit code, **When** inspecting that tab in the Tab Switcher overlay, **Then** the numeric exit code (`LastExitCode`) is displayed beside the error glyph `✕`, matching the tab header badge.
- [x] **AC-4**: **Given** terminal output actively streaming in a background tab, **When** viewing the Tab Switcher overlay, **Then** the status badge reflects output activity transitions (`OutputActivityOpacity`) in real time without lag.
- [x] **AC-5**: **Given** a tab row in the Tab Switcher, **When** hovering over the process status badge, **Then** the detailed execution tooltip (`ExecutionStatusTooltip`) displays the duration and localized state description.
- [x] **AC-6**: **Given** a tab assigned a custom color (`HasTabColor == true`), **When** viewed in the Tab Switcher, **Then** an accent border or color stripe indicator (`TabColorBrush`) is visible on the row.
- [x] **AC-7**: **Given** multiple tabs in the Tab Switcher, **Then** the currently active tab retains its distinct selected indicator badge (`IsSelected`).

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/MainViewModelTabTests.SwitcherAndCycling.cs`

---

## Requirements Index

| ID | Title | Type | Status | Target Release |
| :--- | :--- | :--- | :--- | :--- |
| `REQ-TAB-001` | Tabbed User Interface & Dynamic Tab Creation | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-010` | Tab Keyboard Shortcuts (`Ctrl+Shift+T` / `Ctrl+Shift+D`) | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-011` | Tab Drag & Drop Reordering | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-014` | Tab Bar Overflow Visualization & Navigation | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-016` | Tab Navigation via Mouse Wheel | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-018` | Tab Keyboard Navigation & Reordering Shortcuts | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-019` | Unified Tab Switcher Overlay (`Ctrl+Tab`) | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-020` | Custom Tab Renaming & Tab Color Palette Tagging | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-022` | Tab Creation via Double-Click on Empty Tab Bar | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-023` | Tab Switcher Direct Tab Closure via Hover Button | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-024` | File & Folder Drag-Drop, Shift-Tab & Tab Drag-Over | Functional | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-025` | Tab Path Color Stripes Coding (All Folders & Deterministic Padovan Width) | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-TAB-026` | Detachable Window Undocking & Redocking for Multi-Monitor Workflows | Functional | IMPLEMENTED | `v0.30.0` |
| `REQ-TAB-027` | Tab Switcher Overlay Real-Time Process & Tab Status Visual Parity | Functional | IMPLEMENTED | `v1.2.0` |
| `REQ-UI-001` | Modern UI Theme, Header Toolbar & Visual Polish | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-UI-002` | Interactive Help & Keyboard Shortcuts Guide (`Ctrl+Shift+F1`) | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-UI-003` | About Dialog & Technology Information | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-UI-004` | 7-Level Font Size Settings for App and Terminal | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-UI-005` | Zoom & Font-Size Keyboard & Wheel Shortcuts | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-UI-008` | Empty State Welcome & Profile Selector Dashboard | UI/UX | IMPLEMENTED | `v0.1.0` |
| `REQ-UI-006` | Split Panes (Horizontal & Vertical Session Splits) | Functional | IMPLEMENTED | `v1.1.0` |
| `REQ-UI-010` | Interactive Status Bar Path Breadcrumbs & Folder Picker | UI/UX | IMPLEMENTED | `v1.2.0` |
| `REQ-UI-011` | Main Window Close Confirmation for Active Processes | UI/UX | IMPLEMENTED | `v0.32.0` |
| `REQ-UI-012` | Native Windows Toast Notifications & Click-to-Focus Activation | UI/UX | IN_PROGRESS | `Unreleased` |
| `REQ-SNIP-001` | Customizable Snippet & Quick Command Launcher | Functional | DEPRECATED | `v1.2.0` |
| `REQ-AI-001` | Context-Aware AI Command Generator & Auto-Suggest | Functional | BACKLOG | `v1.3.0` |
| `REQ-LNC-001` | Launcher Search & Item Filtering | Functional | DEPRECATED | `v1.3.0` |
| `REQ-UI-009` | Modal Command Palette (`Ctrl+Shift+P`) | Functional | DEPRECATED | `v1.2.0` |

---

### `[REQ-UI-010]` Interactive Status Bar Path Breadcrumbs & Folder Picker

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v1.2.0`

#### User Story
> **As a** user,  
> **I want** clickable directory breadcrumb segments in the status bar with a native folder picker on the current directory segment,  
> **so that** I can quickly navigate to ancestor directories or insert folder paths into draft commands.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** a valid Windows, UNC, or POSIX working directory, **When** rendered in the status bar, **Then** `PathBreadcrumbParser` splits the path into interactive segments with localized tooltips.
- [x] **AC-2**: **When** clicking an ancestor segment while idle and without a draft command, **Then** the active shell changes directory (`cd` / `Set-Location`); if a draft command is present, the path is inserted instead.
- [x] **AC-3**: **When** a command is actively running, **Then** ancestor navigation segments are disabled while the current segment opens the native folder picker to insert a path.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/StatusBreadcrumbNavigationTests.cs`

---

### `[REQ-UI-011]` Main Window Close Confirmation for Active Processes

- **Status**: `IMPLEMENTED`
- **Type**: `UI/UX`
- **Target Release**: `v0.32.0`

#### User Story
> **As a** user closing the main MultiShell window,  
> **I want** a confirmation dialog whenever one or more tabs still have actively running processes, offering options to exit MultiShell, switch to the affected tab, or cancel closing (with Cancel pre-selected),  
> **so that** I do not accidentally terminate running commands or builds.

#### Acceptance Criteria (Given-When-Then)
- [x] **AC-1**: **Given** the primary main window is closing and at least one tab (including split panes or coordinated secondary windows) has an active running process (`HasActiveProcess == true`), **When** closing is requested, **Then** window closure is cancelled and the confirmation dialog opens listing affected tabs.
- [x] **AC-2**: **Given** no tab has an active running process, **When** closing the primary main window, **Then** the application closes immediately without showing a confirmation dialog.
- [x] **AC-3**: **When** selecting `Exit MultiShell`, **Then** the application proceeds to save workspace state and terminate cleanly without re-prompting.
- [x] **AC-4**: **When** selecting `Switch to Tab`, **Then** the confirmation dialog closes, MultiShell stays open, and the selected affected tab (and its active running split pane) receives focus.
- [x] **AC-5**: **When** the confirmation dialog opens, **Then** the `Cancel` option (last option) is pre-selected/focused by default, and confirming it or pressing `Escape` aborts exit and returns focus to the terminal.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/presentation.md`
- **Test Suite**: `MultiShell.Tests/MainViewModelCloseConfirmationTests.cs`

---

### `[REQ-UI-012]` Native Windows Toast Notifications & Click-to-Focus Activation

- **Status**: `IN_PROGRESS`
- **Type**: `UI/UX`
- **Target Release**: `Unreleased`
- **Feature Specification**: [`docs/features/FEAT-UI-012-native-toast-notifications-and-activation.md`](../../features/FEAT-UI-012-native-toast-notifications-and-activation.md)

#### User Story
> **As a** developer receiving process completion alerts,  
> **I want** desktop toast notifications dispatched without spawning `powershell.exe` and clicking a toast to focus the originating tab once on the UI thread,  
> **so that** alerts are low-overhead and actionable while remaining NativeAOT-compatible.

#### Acceptance Criteria (Given-When-Then)
- [ ] **AC-1**: Regular toast dispatch uses a production native notifier without spawning `powershell.exe` *(seam implemented; production presenter pending)*.
- [ ] **AC-2**: Clicking a toast invokes `onActivated` once on the UI dispatcher *(one-shot TTL registry implemented and tested; production COM/AUMID activation pending)*.
- [x] **AC-3**: Expired or disposed activations are pruned cleanly without leaks or exceptions.

#### Traceability & Verification
- **Architecture Contract**: `docs/architecture/modules/terminal-session.md`
- **Test Suite**: `MultiShell.Tests/WindowsToastNotificationServiceTests.cs`
