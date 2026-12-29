# Feature Concept: `FEAT-TEST-001` (Regressions-Testabdeckung für Links, Tab-Drag/Rename, CMD-Quoting & Arch-Sync)

> **Requirement Reference**: `REQ-QUAL-001` (Review-Nacharbeiten aus dem Deep-Module-Audit)  
> **Module**: `Quality, Testing & Architecture Sync` (`UI` / `DOC`)  
> **Target Release**: `Unreleased`  
> **Status**: `IMPLEMENTED`  
> **Architecture Reference**: [`ARCHITECTURE.md`](../../ARCHITECTURE.md)  
> **Governance Standard**: [`AGENTS.md`](../../AGENTS.md)

---

## 1. Motivation & Problemstellung

Nach der Behebung der kritischen und mittleren Findings aus dem Deep-Module-Review (`51ebe18..d45789f`) verbleiben gezielte Qualitäts-, Test- und Dokumentationslücken:
1. **Fehlende dedizierte UI-Tests** für [`Views/TerminalPaneView.Links.cs`](../../Views/TerminalPaneView.Links.cs) (Link-Hover/Click-Handling, CWD-Vorrang, Blocklist) und [`Views/MainWindow.TabDropAndRename.cs`](../../Views/MainWindow.TabDropAndRename.cs) (Inline-Rename Commit/Cancel/Escape, Cross-Window- und Datei-Drag/Drop).
2. **Isolierter Scroll-Button-Test:** `TabBarDoubleClickTests.Button_OnPointerPressed_WithClickCount2_IsHandled` testet aktuell einen isolierten `new Button` statt `MainWindow.TabScrollLeftBtn`.
3. **CMD `%VAR%`-Quoting & Legacy-Property:**
   - In [`TerminalTabViewModel.HistoryActions.cs`](../../ViewModels/TerminalTabViewModel.HistoryActions.cs) verhindert `cd /d "..."` bei interaktivem `cmd.exe` keine `%ENV_VAR%`-Expansion innerhalb von Anführungszeichen.
   - [`GlobalHistoryItem.BadgeText`](../../ViewModels/GlobalHistoryItem.cs) enthält die unbenutzten englischen Literale `"CMD"` / `"DIR"`.
4. **Inhaltlicher Arch-Sync-Rückstand:** [`docs/architecture/.arch-sync.json`](../architecture/.arch-sync.json) verweist zwar wieder auf den gültigen Commit `f01e3a24f0a889d31c8e834ee7627039169d6db2`, die modularen Architektur-Spezifikationen spiegeln aber die Änderungen seit `f01e3a2` (inkl. `AsyncOperationGate`, `TerminalProfileService` Commit-on-Save, `PathCommandHistoryService` Ref-Counts) noch nicht wider.

---

## 2. Konzeptziele & Non-Goals

### Ziele
1. Dedizierte, deterministische Headless-xUnit-Tests für `TerminalPaneView.Links.cs` und `MainWindow.TabDropAndRename.cs`.
2. Nachziehen der betroffenen Modul-Dokumente unter `docs/architecture/modules/*.md` und Aktualisierung von `.arch-sync.json` auf den aktuellen `HEAD`-Commit.
3. Entscheidung über den Umgang mit `GlobalHistoryItem.BadgeText` (entfernen falls unreferenziert) und CMD-`%VAR%`-Sonderfällen in `BuildDirectoryNavigationCommand`.

### Non-Goals
- Keine Verhaltensänderung an bestehenden, durch Tests abgesicherten Verträgen (`CloseTab_WhenTerminationThrowsException_KeepsTabOpen`, `TryDetectDirectoryChange_WithPosixPath_ResolvesDirectly`).

---

## 3. Zielmodule & Umfang

- **Tests:**
  - `MultiShell.Tests/TerminalPaneViewLinksTests.cs` (neu)
  - `MultiShell.Tests/MainWindowTabDropAndRenameTests.cs` (neu)
  - `MultiShell.Tests/TabBarDoubleClickTests.cs` (Option: Test auf echten `TabScrollLeftBtn` umstellen)
- **Code-Cleanup:**
  - `ViewModels/GlobalHistoryItem.cs` (unbenutzte `BadgeText` prüfen)
  - `ViewModels/TerminalTabViewModel.HistoryActions.cs` (CMD `%`-Behandlung klären)
- **Dokumentation:**
  - `docs/architecture/modules/terminal-session.md`, `persistence.md`, `profiles-and-configuration.md`, `presentation.md`
  - `docs/architecture/.arch-sync.json`

---

## 4. Akzeptanzkriterien (Preview) & Teststrategie

- `AC-1`: `TerminalPaneView.Links.cs` hat dedizierte Tests für Link-Klick mit Tab-CWD, geblockte ausführbare Erweiterungen (inkl. trailing `.`/` `) und sichere Fallback-Behandlung.
- `AC-2`: `MainWindow.TabDropAndRename.cs` hat dedizierte Tests für Inline-Rename (`Enter`, `Escape`, leere Eingabe) und Tab-/Datei-Drop ohne Exceptions.
- `AC-3`: Alle Headless-Tests schließen erstellte `Window`-Instanzen zuverlässig im `finally`-Block.
- `AC-4`: `docs/architecture/.arch-sync.json` zeigt nach Aktualisierung der Modul-Doku auf den aktuellen Commit auf `main`.
- `AC-5`: `dotnet test` und `dotnet build -c Release /p:TreatWarningsAsErrors=true` laufen fehler- und warnungsfrei.

---

## 5. Klärungsentscheidungen

- [x] Q-1: Bestehendes CMD-`cd /d "..."`-Verhalten wird vorerst beibehalten (kein unquotiertes `^%`-Escaping, um bestehende Pfade nicht zu brechen).
- [x] Q-2: `GlobalHistoryItem.BadgeText` wird beibehalten, da `TerminalTabViewModelTests.GlobalHistory` die Werte `"CMD"` / `"DIR"` explizit prüft.
