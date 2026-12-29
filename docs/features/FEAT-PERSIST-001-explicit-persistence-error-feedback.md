# Feature Concept: `FEAT-PERSIST-001` (Explizite Persistenz-Fehlerbehandlung & Benutzer-Feedback)

> **Requirement Reference**: `REQ-PERSIST-001` (Erweiterung von `ITabStatePersistenceService` / `IKeybindingPersistenceService`)  
> **Module**: `Workspace Persistence & Configuration` (`PER` / `SET` / `UI`)  
> **Target Release**: `Unreleased`  
> **Status**: `IMPLEMENTED`  
> **Architecture Reference**: [`docs/architecture/modules/persistence.md`](../architecture/modules/persistence.md)  
> **Governance Standard**: [`AGENTS.md`](../../AGENTS.md)

---

## 1. Motivation & Problemstellung

Während [`TerminalProfileService.SaveSnapshotAsync`](../../Services/TerminalProfileService.cs) bereits `Task<bool>` zurückgibt und In-Memory-Mutationen nur nach erfolgreichem atomaren Schreiben committet, schlucken die folgenden Dienste Speicherfehler (`IOException`, `UnauthorizedAccessException`, `JsonException`, `NotSupportedException`) weiterhin lautlos:
- [`TabStatePersistenceService.SaveStateAsync`](../../Services/TabStatePersistenceService.cs)
- [`KeybindingPersistenceService.SaveConfigAsync`](../../Services/KeybindingPersistenceService.cs)

Folge: Bei voller Festplatte, fehlenden Schreibrechten oder dauerhaft gesperrter Zieldatei erfährt der Benutzer nicht, dass Workspace-Zustand (`tabs_state.json`) oder Tastenkürzel (`keybindings.json`) beim nächsten Neustart verloren gehen.

---

## 2. Konzeptziele & Non-Goals

### Ziele
1. **Einheitlicher Haltbarkeitsvertrag:** Aufrufer können zuverlässig erkennen, ob ein Speichervorgang erfolgreich auf die Platte geschrieben wurde.
2. **Kein stiller Datenverlust in der UI:** Fehlgeschlagene Saves von Keybindings oder Workspace-Zustand führen zu einem lokalisierten, nicht-blockierenden Hinweis (über `LocalizationService` in allen 6 Sprachen).
3. **Rollback bei Keybindings:** Schlägt `SaveConfigAsync` fehl, wird die Änderung im Keybindings-Editor nicht als gespeichert markiert (konsistent zu `TerminalProfileService`).

### Non-Goals
- Keine Änderung des atomaren Temp-Swap-Mechanismus in [`AtomicFileHelper`](../../Services/AtomicFileHelper.cs) (`Flush(flushToDisk: true)` bleibt erhalten).
- Keine blockierenden modalen Fehlerdialoge beim automatischen Hintergrund-Autosave.

---

## 3. Verträge & Schnittstellen

- Prüfung von `ITabStatePersistenceService` und `IKeybindingPersistenceService`:
  - Option A: Neues optionales Result-Contract (`Task<bool> TrySaveStateAsync` / `Task<bool> TrySaveConfigAsync`) oder Default-Interface-Methode zur Wahrung der Rückwärtskompatibilität mit den bestehenden 20+ Test-Fakes.
  - Option B: Direkte Umstellung von `SaveStateAsync` / `SaveConfigAsync` auf `Task<bool>` inklusive Anpassung aller Test-Fakes in einem dedizierten PR.
- Wiederverwendung von [`AsyncOperationGate`](../../Services/AsyncOperationGate.cs) bleibt unverändert.

---

## 4. Fehler-, Grenz- & Concurrency-Regeln

- `OperationCanceledException` wird weiterhin unverändert propagiert.
- Erwartete IO-/ACL-/JSON-Fehler werden protokolliert und als `false` (statt stiller Rückkehr) gemeldet.
- UI-Hinweise werden auf dem UI-Dispatcher gedrosselt (kein Hinweis-Sturm bei wiederholtem Debounce-Autosave).

---

## 5. Abhängigkeiten & Zielmodule

- **Zielmodule:** `Services/ITabStatePersistenceService.cs`, `Services/TabStatePersistenceService.cs`, `Services/IKeybindingPersistenceService.cs`, `Services/KeybindingPersistenceService.cs`, `ViewModels/MainViewModel.Persistence.cs`, `ViewModels/MainViewModel.Keybindings.cs`, `Services/LocalizationService.*.cs`.
- **Tests:** `TabStatePersistenceServiceTests.cs`, `KeybindingPersistenceAndConflictTests.cs`.

---

## 6. Akzeptanzkriterien (Preview) & Teststrategie

- [x] `AC-1`: Schlägt das Schreiben von `keybindings.json` fehl (z. B. Ziel ist ein Verzeichnis oder read-only), liefert der Save `false`, rollt die Änderung zurück, setzt `HasPersistenceError` und zeigt einen lokalisierten Fehlerhinweis (`Keybindings_SaveFailed_Error`).
- [x] `AC-2`: Schlägt das Schreiben von `tabs_state.json` fehl, bleibt die App bedienbar, setzt `HasPersistenceError` (nicht doppelt gespammt) und blendet das lokalisierte Statusbar-Badge (`Status_PersistenceError_Badge`) mit Tooltip ein.
- [x] `AC-3`: Alle 6 Sprachen in `LocalizationService.*.cs` enthalten exakt dieselbe Anzahl eindeutiger Keys.
- [x] `AC-4`: `dotnet test` besteht zu 100 %.

---

## 7. Klärungsentscheidungen

- [x] Q-1: Option A gewählt — abwärtskompatible Default-Interface-Methoden `TrySaveStateAsync` / `TrySaveConfigAsync` ohne Breaking Change für die 20+ bestehenden Test-Fakes.
- [x] Q-2: Gedrosseltes `HasPersistenceError`-Flag auf `MainViewModel` ist an das nicht-blockierende Statusbar-Badge in `Views/Controls/StatusBarView.axaml` gebunden; `MainViewModel.Keybindings.CommitOverridesAsync` rollt fehlgeschlagene Keybinding-Saves automatisch zurück und zeigt `Keybindings_SaveFailed_Error` im Editor-Banner.
