# Feature Concept: `FEAT-SET-002` (Custom Keybindings & Collision Bypass)

> **Requirement Reference**: [`[REQ-SET-002]`](../requirements/modules/profiles-and-configuration.md#req-set-002-custom-keybinding-configuration--json-keymap-overrides) (Erweiterung)  
> **Module**: `Profiles & Configuration` (`SET` / `UI`)  
> **Target Release**: `v1.3.0`  
> **Status**: `IMPLEMENTED`  
> **Architecture Reference**: [`docs/architecture/modules/profiles-and-configuration.md`](../architecture/modules/profiles-and-configuration.md)  
> **Governance Standard**: [`AGENTS.md`](../../AGENTS.md)

---

## 1. Motivation & Problemstellung

In MultiShell sind Tastenkürzel derzeit statisch an mehreren Stellen implementiert:
1. Deklarativ in [`Views/MainWindow.axaml`](../../Views/MainWindow.axaml#L24-L38) über `<Window.KeyBindings>` (z. B. `Ctrl+Shift+T`, `Ctrl+Shift+D`, `Ctrl+Shift+U`, `Ctrl+Shift+W`, `Ctrl+Shift+F4`, `Alt+Shift+Right/Down/V/H/Z`, `F6`, `Shift+F6`).
2. Imperativ in [`Views/MainWindow.Keyboard.cs`](../../Views/MainWindow.Keyboard.cs) (`OnWindowKeyDown`: Tab-Switcher, `Ctrl+Shift+H/L/P/O/B/E/F/C/V`, `Ctrl+Tab`, `Ctrl+PageUp/PageDown`, `Ctrl+1..9`, Zoom `Ctrl++/-/0`, `Ctrl+Shift+F1..F4` via [`FunctionKeyRouting`](../../Views/FunctionKeyRouting.cs)).
3. Imperativ im aktiven Terminal-Pane in [`Views/TerminalPaneView.Keyboard.cs`](../../Views/TerminalPaneView.Keyboard.cs) (`Ctrl+C`, `Ctrl+V`, `Shift+Insert`, `Ctrl+Enter`/`Shift+Enter`, `PageUp`/`PageDown`, `Alt+Arrow`, `Ctrl+Alt+Arrow`, `Alt+Shift+V/H/Z`, `F6`, `Ctrl+Shift+F`, plus `AltGr`-Schutz).

### Typische Kollisionen im Alltag
- **WSL / Linux-TUIs** (`vim`, `tmux`, `emacs`, `nano`, `lazygit`, `htop`): `Alt+Left/Right/Up/Down`, `Alt+Shift+V/H/Z`, `F6`, `Ctrl+V` (Block-Selection / Literal Insert), `Ctrl+Shift+P/F` oder `PageUp`/`PageDown` kollidieren mit Shell- oder Editor-Shortcuts.
- **NuShell / Reedline & PowerShell / PSReadLine**: Alt- und Ctrl-Kombinationen für Cursor-Navigation oder History-Suche werden von statischen App-Bindings abgefangen, bevor ConPTY sie erhält.
- **Unterschiedlicher Bedarf je Shell-Typ**: Eine Umbelegung oder Freigabe, die in `WSL` nötig ist (z. B. `Alt+Left` an `tmux`/`zsh` durchreichen), soll in `PowerShell` oder `CMD` nicht zwingend verloren gehen.

Statische `<Window.KeyBindings>` greifen bereits vor dem Terminal-Control und lassen sich weder pro Terminaltyp umschalten noch gezielt deaktivieren.

---

## 2. Konzeptziele

1. **Kollisionsumgehung auf zwei Arten**:
   - **Rebind (Umbelegen)**: Einer App-Funktion wird eine andere, konfliktfreie Tastenkombination zugewiesen.
   - **Passthrough / Unbind (Durchreichen)**: Eine App-Bindung wird explizit abgeschaltet, sodass der Tastendruck **ungefiltert an das Terminal / ConPTY** durchgereicht wird.
2. **Flexible Gültigkeitsbereiche (Scopes)**:
   - **Global**: Gilt als Standard-Override in allen Fenstern und Terminals.
   - **Ein oder mehrere Terminaltypen (`1..N` aus `ShellType`)**: Eine Regel kann für einen einzelnen Terminaltyp (z. B. `WSL`) oder gebündelt für mehrere Terminaltypen (z. B. `[WSL, NuShell]`) definiert werden, ohne Regeln zu duplizieren.
3. **Clean Architecture & NativeAOT**:
   - Domain-Modelle und Keybinding-Auflösung in `Models/` und `Services/` bleiben **frei von Avalonia-Typen** (konsistent zu `BL-ARCH-001`).
   - JSON-Serialisierung nutzt ausschließlich [`MultiShellJsonSerializerContext`](../../Models/MultiShellJsonSerializerContext.cs) (vollständig AOT-sicher ohne Reflection).
4. **Dynamische UI-Konsistenz**:
   - Kontextmenüs, Tooltips und die `F1`-Hilfe zeigen automatisch die für den aktiven Kontext tatsächlich gültigen Gesten (bzw. „Durchgereicht“) an.

---

## 3. Scope- & Auflösungsmodell (Precedence)

In MultiShell können innerhalb eines Tabs mehrere Split-Panes mit unterschiedlichen Shell-Typen laufen. Maßgeblich für die Scope-Auswertung ist daher immer der `ShellType` des **aktuell fokussierten aktiven Panes** (nicht nur der des Tabs).

```mermaid
flowchart TD
    K["KeyDown Event (Taste + Modifier)"] --> G1{"Modale / Guard / TextBox aktiv?\n(AltGr, Tab-Rename, Modal-Dialog,\nTab-Switcher, History-Drawer,\nSearchInputBox / fokussierte TextBox)"}
    G1 -- Ja --> M["Bestehende Modal-/Guard-/TextBox-Logik\n(nicht überschreibbar)"]
    G1 -- Nein --> F{"Aktives Terminal-Pane\nfokussiert?"}
    F -- Nein --> GL["Globale User-Regel -> Default"]
    F -- Ja --> T1{"Regel für aktiven ShellType\n(PowerShell / NuShell / WSL / CMD)\nvorhanden?"}
    T1 -- "Ja (Passthrough)" --> PT["e.Handled = false\nDirekt an Terminal / ConPTY"]
    T1 -- "Ja (Bind)" --> EX["App-Action ausführen\n(e.Handled = true)"]
    T1 -- Nein --> T2{"Globale User-Regel\noder Built-in Default?"}
    T2 -- "Passthrough" --> PT
    T2 -- "Bind / Default" --> EX
    T2 -- "Keine Bindung" --> PT
```

### Auflösungs-Priorität (von hoch nach niedrig)
1. **Unantastbare Guards, Modals & Texteingaben**:
   - `AltGr`-Schutz (`IsAltGrActive` in `TerminalPaneView.Keyboard.cs`)
   - Fokussierte `TextBox`-Eingaben (`IsSourceInsideTextBox(e.Source)`), insbesondere `SearchInputBox` bei geöffneter In-Terminal-Suche (`IsSearchOpen`), Inline-Tab-Umbenennung (`IsRenaming`) sowie Filter-/Formularfelder in Drawer und Modals
   - Geöffnete Modals (`HelpModal`, `AboutModal`, `ProfilesModal`, `CloseConfirmModal`, Keybinding-Editor) und geöffneter `HistoryDrawer` / `TabSwitcher`
   - *Grund*: Der Nutzer darf sich nicht durch ein Fehl-Binding aus Dialogen, Such-/Eingabefeldern (`Ctrl+C`/`Ctrl+V`) oder internationaler Zeicheneingabe (`@`, `{`, `}`, `\`, `|`) aussperren.
2. **Terminaltyp-spezifische User-Regel (`ShellTypes` enthält aktiven `ShellType`)**:
   - `Passthrough` (optional auf `TargetGesture` eingegrenzt) unterdrückt an dieser Stelle sowohl globale User-Regeln als auch Built-in-Defaults für die betroffene Taste bzw. Action.
   - `Bind` überschreibt die Tastenbelegung für alle in `ShellTypes` gelisteten Terminaltypen.
3. **Globale User-Regel (`ShellTypes == null` oder leer)**.
4. **Built-in Default** aus dem zentralen Action-Katalog.

### Optionale Bedingung: Alternate Screen Buffer (`OnlyWhenAlternateBuffer`)
Über `TerminalPaneViewModel.TerminalModel.IsAlternateBufferActive` lässt sich optional pro Override festlegen, dass eine Umgehung (vor allem `Passthrough`) nur aktiv wird, wenn im Terminal eine Vollbild-TUI (z. B. `vim`, `tmux`, `htop`) läuft, während in der normalen Shell-Eingabezeile das gewohnte MultiShell-Kürzel erhalten bleibt.

---

## 4. Aktions-Katalog (Auszug bestehender Shortcuts)

Jede belegbare Funktion erhält eine stabile `ActionId`:

| Kategorie | `ActionId` | Aktueller Standard | Besonderheiten / Hinweise |
| :--- | :--- | :--- | :--- |
| **Tabs** | `tab.new` | `Ctrl+Shift+T` | Globale Fensteraktion |
| **Tabs** | `tab.duplicate` | `Ctrl+Shift+D` | — |
| **Tabs** | `tab.undock` | `Ctrl+Shift+U` | — |
| **Tabs** | `tab.closePaneOrTab` | `Ctrl+Shift+W`, `Ctrl+Shift+F4` | Schließt aktives Pane oder Tab |
| **Tabs** | `tab.rename` | `Ctrl+Shift+F2` | — |
| **Tabs** | `tab.switcherNext` / `tab.switcherPrev` | `Ctrl+Tab` / `Ctrl+Shift+Tab` | — |
| **Tabs** | `tab.cycleNext` / `tab.cyclePrev` | `Ctrl+PageDown` / `Ctrl+PageUp` | — |
| **Tabs** | `tab.moveLeft` / `tab.moveRight` | `Ctrl+Shift+PageUp` / `Ctrl+Shift+PageDown` | — |
| **Tabs** | `tab.selectIndex1..8` / `tab.selectLast` | `Ctrl+1..8` / `Ctrl+9` | Optional als Gruppe umbelegbar/abschaltbar |
| **Panes** | `pane.splitRight` | `Alt+Shift+Right`, `Alt+Shift+V` | Kollisionskandidat in TUI/Emacs/tmux |
| **Panes** | `pane.splitDown` | `Alt+Shift+Down`, `Alt+Shift+H` | Kollisionskandidat in TUI/tmux |
| **Panes** | `pane.toggleZoom` | `Alt+Shift+Z` | — |
| **Panes** | `pane.focusNext` / `pane.focusPrev` | `F6` / `Shift+F6` | Häufige Kollision in `mc` / TUI-Tools |
| **Panes** | `pane.navigateLeft/Right/Up/Down` | `Alt+Left/Right/Up/Down` | Starke Kollision mit `zsh`/`bash`/Editoren |
| **Panes** | `pane.resizeLeft/Right/Up/Down` | `Ctrl+Alt+Left/Right/Up/Down` | — |
| **Terminal** | `terminal.smartCopyOrInterrupt` | `Ctrl+C` | Kopiert bei Selektion, sonst `SIGINT (0x03)` |
| **Terminal** | `terminal.copy` | `Ctrl+Shift+C` | — |
| **Terminal** | `terminal.paste` | `Ctrl+V`, `Ctrl+Shift+V`, `Shift+Insert` | `Ctrl+V` kollidiert in `vim`/Linux-Shells (per `TargetGesture` einzeln durchreichbar) |
| **Terminal** | `terminal.insertLineFeed` | `Shift+Enter`, `Ctrl+Enter` | Sendet `0x0A` ohne Submit |
| **Terminal** | `terminal.clearBuffer` | `Ctrl+Shift+K` | Leert aktuellen Terminal-Puffer |
| **Terminal** | `terminal.search` | `Ctrl+Shift+F` | Öffnet In-Terminal-Suche |
| **Terminal** | `terminal.searchNext` | `Ctrl+Shift+F3` | Springt bei geöffneter Suche zum nächsten Treffer |
| **Terminal** | `terminal.pageUp` / `terminal.pageDown` | `(Shift+/Alt+)PageUp` / `(Shift+/Alt+)PageDown` | AltBuffer-aware |
| **Drawer** | `drawer.historyCmd` / `drawer.historyDir` / `drawer.actions` | `Ctrl+Shift+H` / `Ctrl+Shift+L` / `Ctrl+Shift+P` | — |
| **Drawer** | `drawer.pickFile` / `drawer.pickFolder` / `drawer.openExplorer` | `Ctrl+Shift+O` / `Ctrl+Shift+B` / `Ctrl+Shift+E` | — |
| **Fenster** | `window.help` | `Ctrl+Shift+F1` | Via `FunctionKeyRouting` |
| **Fenster** | `window.fontIncrease` / `Decrease` / `Reset` | `Ctrl++` / `Ctrl+-` / `Ctrl+0` | — |

---

## 5. Domain-Modell & JSON-Persistenz

### 5.1 Domain-Typen (`Models/KeybindingModels.cs`)

```csharp
namespace MultiShell.Models;

[JsonConverter(typeof(JsonStringEnumConverter<KeybindingBehavior>))]
public enum KeybindingBehavior
{
    Bind,
    Passthrough
}

public record KeyGestureSpec(
    string Key,
    bool Ctrl = false,
    bool Shift = false,
    bool Alt = false);

public record KeybindingOverride(
    string ActionId,
    KeybindingBehavior Behavior,
    List<KeyGestureSpec>? Gestures = null,
    KeyGestureSpec? TargetGesture = null,
    [property: JsonConverter(typeof(ShellTypeListJsonConverter))] List<ShellType>? ShellTypes = null,
    bool OnlyWhenAlternateBuffer = false);

public record KeybindingsConfig(
    int Version = 1,
    List<KeybindingOverride>? Overrides = null);
```

> **Hinweis zur NativeAOT-Serialisierung**: `KeybindingBehavior` nutzt den generischen Source-Generated-Converter `JsonStringEnumConverter<KeybindingBehavior>`. `ShellTypes` verwendet einen dedizierten `ShellTypeListJsonConverter` auf der Property statt eines globalen Enum-Converters auf `ShellType`, damit bestehende `tabs_state.json`- und `terminal_profiles.json`-Dateien vollständig abwärtskompatibel bleiben.  
> **Hinweis zur Gestengranularität**: Über `TargetGesture` kann `Passthrough` gezielt eine einzelne Standard-Taste einer Multi-Gesten-Action durchreichen (z. B. `Ctrl+V` bei `terminal.paste`), während `Ctrl+Shift+V` und `Shift+Insert` aktiv bleiben (`TargetGesture == null` betrifft alle Gesten der Action).

### 5.2 JSON-Format (`%LocalAppData%\MultiShell\keybindings.json`)

```json
{
  "version": 1,
  "overrides": [
    {
      "actionId": "pane.navigateLeft",
      "behavior": "Bind",
      "gestures": [{ "key": "Left", "ctrl": true, "shift": false, "alt": true }],
      "shellTypes": ["WSL", "NuShell"],
      "onlyWhenAlternateBuffer": false
    },
    {
      "actionId": "terminal.paste",
      "behavior": "Passthrough",
      "targetGesture": { "key": "V", "ctrl": true, "shift": false, "alt": false },
      "shellTypes": ["WSL"],
      "onlyWhenAlternateBuffer": false
    },
    {
      "actionId": "drawer.actions",
      "behavior": "Bind",
      "gestures": [{ "key": "A", "ctrl": true, "shift": true, "alt": false }],
      "shellTypes": null
    }
  ]
}
```

### 5.3 Speicher- und Ladeverhalten
- Dedizierter Service `KeybindingPersistenceService` (analog zu [`TabStatePersistenceService`](../../Services/TabStatePersistenceService.cs)) mit `SemaphoreSlim`, `.tmp`-Write und `File.Move(..., overwrite: true)`.
- Registrierung aller Records in [`MultiShellJsonSerializerContext`](../../Models/MultiShellJsonSerializerContext.cs).
- Bei ungültigem JSON oder unbekannten `ActionId`s: fehlerhafte Einträge sicher ignorieren, Warnung diagnostisch protokollieren und auf sichere Defaults zurückfallen (kein App-Startabbruch).

---

## 6. Architektur & Routing-Änderungen

### 6.1 Zentraler Keybinding-Router statt `<Window.KeyBindings>`
Statische `<Window.KeyBindings>` in [`Views/MainWindow.axaml`](../../Views/MainWindow.axaml#L24-L38) können nicht dynamisch pro aktivem `ShellType` deaktiviert werden. Deshalb gilt:
- `<Window.KeyBindings>` aus `MainWindow.axaml` entfernen und zentral über den `KeybindingRouter` in `MainWindow.Keyboard.cs` / `TerminalPaneView.Keyboard.cs` auswerten (unter Beachtung von `IsSourceInsideTextBox` für `SearchInputBox` / `TabRenameBox` / Modals).
- `MenuItem.InputGesture` in Context-Menüs besitzt in Avalonia den Typ `KeyGesture?` (nicht `string`) und registriert/interpretiert Gesten aktiv. Statische `InputGesture`-Attribute in `MainWindow.axaml` werden daher entfernt und stattdessen über einen rechtsbündigen Shortcut-`TextBlock` (bzw. `ToolTip`) an die dynamisch aufgelösten Anzeige-Strings gebunden (inkl. „Durchgereicht“). Ebenso wird der statische Shortcut-Text in [`SettingsMenuButton.axaml`](../../Views/Controls/SettingsMenuButton.axaml#L189) (`Ctrl+Shift+F1`) dynamisch gebunden.
- Ein kleiner Adapter `AvaloniaKeyGestureMapper` in `Views/` übersetzt `Avalonia.Input.Key` + `KeyModifiers` ↔ `KeyGestureSpec`, sodass `Services/` und `ViewModels/` komplett Avalonia-frei bleiben.

### 6.2 Konflikt- & Risiko-Erkennung (`IKeybindingService.AnalyzeConflicts`)
1. **Scope-Kollision**:
   - Zwei `Bind`-Regeln mit identischem `KeyGestureSpec` im gleichen Scope (`Global` ↔ `Global`, `WSL` ↔ `WSL`) oder sich überschneidenden `ShellTypes`-Mengen (`[WSL, NuShell]` ↔ `[WSL]`) werden als Konflikt markiert.
   - Überlappung `Global` ↔ `ShellType` ist erlaubt (spezifisch überschreibt global), wird im Editor aber informativ angezeigt.
2. **Tastaturlayout- & Terminal-Warnungen**:
   - `Ctrl+Alt+<Buchstabe/Ziffer>`: Hinweis auf `AltGr`-Kollision bei deutschen/internationalen Tastaturen.
   - Reine Tasten ohne Modifier (oder `F1..F12` ohne `Ctrl+Shift`): Warnung, dass Terminal-/TUI-Eingaben beeinträchtigt werden können.

---

## 7. UI-/UX-Konzept (Keybinding-Editor)

Aufruf über das Zahnrad-Menü ([`SettingsMenuButton`](../../Views/Controls/SettingsMenuButton.axaml)) → **„Tastenkürzel / Keybindings…“**.

### Layout-Skizze
- **Kopfzeile (Scope-Auswahl)**:
  - Toggle: **`Global (Alle Terminals)`** | **`Bestimmte Terminaltypen`**
  - Bei **`Bestimmte Terminaltypen`**: Multi-Select-Chips `[ PowerShell ] [ NuShell ] [ WSL ] [ CMD ]` (`1..N` Typen aktivierbar).
  - Schnelle Filter: Suchfeld (Name oder Taste), Kategorie-Dropdown, Checkbox *„Nur geänderte / durchgereichte anzeigen“*.
- **Aktionsliste**:
  - Spalten: `Kategorie & Aktion` | `Effektive Taste` | `Scope-Badge` | `Aktionen`
  - **Aktionen pro Zeile**:
    1. **Ändern**: Startet „Taste drücken…“-Capture-Modus (`Esc` bricht ab).
    2. **Durchreichen (`Passthrough`)**: Schaltet das App-Binding für den gewählten Scope aus, sodass die Kombination an die Shell geht.
    3. **Zurücksetzen**: Entfernt den Override im aktuellen Scope.
- **Konflikt-Banner**:
  - Bei belegter Taste sofortige Rückmeldung mit Aktion: *„Bereits belegt durch ‚<Aktion>‘ im Scope <Scope>. [Überschreiben] [Abbrechen]“*.
- **Internationalisierung (`REQ-LOC-001`)**:
  - Alle Labels, Kategorien, Warnungen und Tooltips werden vollständig über [`ILocalizationService`](../../Services/ILocalizationService.cs) in allen 6 Sprachen (`de`, `en`, `fr`, `es`, `it`, `pt`) gepflegt.

---

## 8. Akzeptanzkriterien (Given-When-Then)

- [x] **AC-1 (Globales Umbelegen)**: **Given** eine Standard-Tastenbindung (z. B. `Ctrl+Shift+F` für Suche), **When** der Nutzer sie global auf `Ctrl+Shift+K` ändert, **Then** öffnet `Ctrl+Shift+K` die Suche in allen Tabs und `Ctrl+Shift+F` wird an die aktive Shell weitergereicht.
- [x] **AC-2 (Passthrough für einzelnen Terminaltyp)**: **Given** `terminal.paste` belegt `Ctrl+V`, `Ctrl+Shift+V` und `Shift+Insert`, **When** der Nutzer für `[WSL]` `Passthrough` auf `TargetGesture = Ctrl+V` aktiviert, **Then** wird `Ctrl+V` in `WSL`-Panes unverändert an ConPTY durchgereicht, während `Ctrl+Shift+V`/`Shift+Insert` in `WSL` und `Ctrl+V` in `PowerShell`-Panes weiterhin einfügen.
- [x] **AC-3 (Multi-Terminaltyp-Regel)**: **Given** ein Nutzer wählt `[WSL, NuShell]` als Ziel-Scope, **When** er `pane.splitRight` umbelegt oder deaktiviert, **Then** gilt diese Regel gleichermaßen in `WSL`- und `NuShell`-Panes, während `PowerShell` und `CMD` unverändert bleiben.
- [x] **AC-4 (Gemischte Split-Panes)**: **Given** ein Tab enthält links ein `PowerShell`-Pane und rechts ein `WSL`-Pane, **When** der Fokus zwischen den Panes wechselt, **Then** gelten sofort die für den jeweiligen aktiven Pane-`ShellType` aufgelösten Keybindings.
- [x] **AC-5 (Konflikterkennung & Schutz-Guards)**: **When** eine bereits im selben Scope belegte Tastenkombination oder eine `Ctrl+Alt`-Kombination zugewiesen wird, **Then** zeigt der Editor eine verständliche Warnung bzw. Konfliktauflösung; modale Dialoge und `AltGr` bleiben jederzeit funktionsfähig.
- [x] **AC-6 (Persistenz & AOT)**: **When** Keybindings geändert und MultiShell neu gestartet wird, **Then** werden alle globalen und terminaltyp-spezifischen Regeln aus `keybindings.json` AOT-sicher wiederhergestellt.

---

## 9. Vorgeschlagene Umsetzungsphasen

1. **Phase 1 — Domain, Service & Zentrales Routing**:
   - `Models/KeybindingModels.cs`, `IKeybindingService` / `KeybindingService`, Built-in-Katalog, Ablösung der statischen `<Window.KeyBindings>` in `MainWindow.axaml`, Unit-Tests für `Global` / `1..N ShellTypes` / `Passthrough` / gemischte Panes.
2. **Phase 2 — JSON-Persistenz & Konfliktanalyse**:
   - `KeybindingPersistenceService` (`keybindings.json`), `MultiShellJsonSerializerContext`-Erweiterung, `AnalyzeConflicts`, Tests für Serialisierung und Fehlertoleranz.
3. **Phase 3 — Keybinding-Editor UI & Dynamische Hilfe**:
   - Editor-Modal im `SettingsMenuButton`, dynamische Shortcut-Anzeige in `HelpModalView`, `SettingsMenuButton` und Kontextmenüs, i18n-Schlüssel in allen 6 Sprachdateien, Sync mit [`REQUIREMENTS.md`](../../REQUIREMENTS.md) & `ARCHITECTURE.md`.
