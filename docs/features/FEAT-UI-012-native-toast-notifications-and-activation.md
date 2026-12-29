# Feature Concept: `FEAT-UI-012` (Native Windows Toast Notifications & Click-to-Focus Activation)

> **Requirement Reference**: `REQ-UI-012` (Erweiterung von `IToastNotificationService` / `WindowsToastNotificationService`)  
> **Module**: `Terminal Session & Notifications` (`UI` / `SRV`)  
> **Target Release**: `Unreleased`  
> **Status**: `IN_PROGRESS`  
> **Architecture Reference**: [`docs/architecture/modules/terminal-session.md`](../architecture/modules/terminal-session.md)  
> **Governance Standard**: [`AGENTS.md`](../../AGENTS.md)

---

## 1. Motivation & Problemstellung

Der aktuelle [`WindowsToastNotificationService`](../../Services/WindowsToastNotificationService.cs) weist zwei strukturelle Einschränkungen auf:
1. **Hoher Prozess-Overhead pro Benachrichtigung:** Für jeden Toast wird ein vollständiger `powershell.exe`-Prozess gestartet, um per Base64-enkodiertem Skript `ToastNotificationManager` aufzurufen. Das verursacht spürbare CPU- und Startlatenz bei häufigen Benachrichtigungen.
2. **Ignorierter `onActivated`-Callback:** Die Methode akzeptiert `Action? onActivated = null` über das Interface `IToastNotificationService`, ruft den Callback beim Klick auf die Benachrichtigung aber nicht auf.

---

## 2. Konzeptziele & Non-Goals

### Ziele
1. **Prozessfreier Versand auf Windows:** Ablösung des `powershell.exe`-Spawns durch native Windows-API-Aufrufe bzw. einen leichtgewichtigen, NativeAOT-kompatiblen Adapter.
2. **Funktionierende Click-to-Focus-Aktivierung:** Bei Klick auf einen Toast wird der zugehörige `onActivated`-Callback auf dem UI-Thread ausgelöst (z. B. Fenster in den Vordergrund bringen und betroffenen Tab/Pane aktivieren).
3. **Einhaltung der NativeAOT-/Trimming-Garantien:** Vollständig kompatibel mit `<PublishAot>true</PublishAot>` und `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.

### Non-Goals
- Keine Unterstützung für plattformübergreifende Linux/macOS-Benachrichtigungen in dieser Iteration (Windows-only; Nicht-Windows bleibt ein sauberer No-Op).
- Keine benutzerdefinierten Aktionsbuttons oder Inline-Antworten innerhalb des Toasts.

---

## 3. Verträge & Schnittstellen

- Bestehendes Interface `IToastNotificationService` bleibt signaturkompatibel.
- Interner Zustands-Speicher für ausstehende `onActivated`-Callbacks (mit TTL/Eviction und Aufräumen bei `Dispose()`), damit geschlossene Tabs/Fenster nicht im Speicher verbleiben.
- `BuildToastInvocation` (falls für Fallback/Tests beibehalten) bleibt deterministisch mit `CultureInfo.InvariantCulture`.

---

## 4. Fehler-, Grenz- & Concurrency-Regeln

- Benachrichtigungsfehler (z. B. deaktivierte Windows-Toasts, fehlende AppUserModelID) dürfen den Hintergrund-Thread oder die UI nicht abstürzen lassen (`Debug.WriteLine`-Diagnose).
- Wird ein Toast erst angeklickt, nachdem der zugehörige Tab/das Fenster bereits geschlossen oder disposed wurde, ist der Callback sicher zu verwerfen (kein `ObjectDisposedException`).
- Mehrfaches Auslösen desselben Toasts wird über ein eindeutiges Token verhindert (One-Shot-Removal).

---

## 5. Abhängigkeiten & Zielmodule

- **Zielmodule:** `Services/WindowsToastNotificationService.cs`, ggf. `Services/IToastNotificationService.cs`, `App.axaml.cs` (AppUserModelID / COM-Aktivierung), `MultiShell.csproj`.
- **Tests:** `MultiShell.Tests/WindowsToastNotificationServiceTests.cs`.

---

## 6. Akzeptanzkriterien (Preview) & Teststrategie

- [ ] `AC-1`: Kein `powershell.exe`-Prozessstart mehr beim regulären Toast-Versand auf unterstützten Windows-Systemen *(Seam `NativeNotifier` vorhanden; Produktiv-Presenter steht noch aus)*.
- [ ] `AC-2`: Ein Klick auf einen Toast löst den registrierten `onActivated`-Callback genau einmal auf dem UI-Dispatcher aus *(One-Shot-Registry implementiert und per Unit-Test abgesichert; Produktiv-COM-/AUMID-Aktivierung steht noch aus)*.
- [x] `AC-3`: Abgelaufene oder geschlossene Ziel-Tabs verursachen bei späterer Toast-Aktivierung keinen Fehler und kein Memory-Leak.
- [x] `AC-4`: `dotnet build -c Release` (inkl. NativeAOT-Check) und `dotnet test` laufen mit 0 Warnungen/Fehlern.

---

## 7. Klärungsentscheidungen

- [x] Q-1: NativeAOT-sicherer, abhängigkeitsfreier Adapter über `NativeNotifier`-Seam + One-Shot-Aktivierungsregistry (`ConcurrentDictionary<Guid, ...>` mit TTL & `IDisposable`) umgesetzt; keine neue `CsWinRT`-Abhängigkeit nötig.
- [x] Q-2: Bisherige `powershell.exe`-Implementierung bleibt als Fallback aktiv, bis ein produktiver `NativeNotifier` (inkl. COM-/AUMID-Aktivierung) registriert wird.
