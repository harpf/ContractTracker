# Versionen und Releases

## Repositories

- **Internes Repository (privat):** Hauptquelle mit ganzer Historie und interner
  Dokumentation.
- **Öffentliches Repository:** https://github.com/harpf/ContractTracker. Enthält einen
  bereinigten Auszug mit eigener Historie. Der Auszug wird zuerst in ein zweites,
  ebenfalls selbst betriebenes Repository geschrieben, das ihn per Push-Mirror zu GitHub
  spiegelt; GitHub-Zugangsdaten liegen nur in dessen Mirror-Einstellungen. Interne Ordner (`.claude/`, `.openhands/`,
  `.forgejo/`, `internal/`, `docs/01-umgebung.md`) werden nie übertragen; eine Sperrliste
  bricht den Export ab, wenn Hostnamen, interne IP-Adressen, Kundennamen oder Schlüssel
  auftauchen.

## Version

- Semantic Versioning: `MAJOR.MINOR.PATCH`. Bis 0.5 galt `0.x`; mit 1.0.0 (2026-12-30)
  hat der Auftraggeber die App als Vollversion freigegeben.
- Einzige Stelle: `<Version>` in `Directory.Build.props`. Die App zeigt sie in der
  Seitenleiste und in den Einstellungen.
- Jede Version bekommt einen Abschnitt in `CHANGELOG.md`; daraus entstehen die
  Versionshinweise des Releases.

## Ablauf eines Releases

1. `Directory.Build.props` auf die neue Version setzen und `CHANGELOG.md` ergänzen.
2. Build und Tests: `dotnet build ContractTracker.slnx` und `dotnet test ContractTracker.slnx`.
3. Im internen Repository committen und pushen.
4. Das Spiegel-Repository frisch klonen, den Auszug erstellen und durchsehen:
   `internal/public-export.sh <Klon des Spiegel-Repositorys>`
5. Im Klon pushen und taggen: `git push origin main` und
   `git tag vX.Y.Z && git push origin vX.Y.Z`. Der Push-Mirror überträgt beides zu GitHub.
6. Der Workflow `.github/workflows/release.yml` prüft, dass Tag und Version
   übereinstimmen, testet, baut auf Windows, erstellt mit Velopack Setup und
   Update-Pakete und veröffentlicht das GitHub Release.

## Installation, Update, Deinstallation (Windows)

- **Installieren:** `LevITec.ContractTracker-win-Setup.exe` aus dem GitHub Release. Pro
  Benutzer, ohne Administratorrechte, nach `%LocalAppData%\LevITec.ContractTracker`.
- **Aktualisieren:** Die App prüft beim Start die GitHub Releases und meldet neue
  Versionen; installiert wird nur nach Bestätigung, ungespeicherte Änderungen müssen
  vorher gespeichert werden. Ohne Token gilt das GitHub-Limit von 60 Abfragen pro Stunde
  und IP-Adresse.
- **Deinstallieren:** Windows-Einstellungen → Apps. Entfernt wird nur
  `%LocalAppData%\LevITec.ContractTracker`. Arbeitsbereich und Anhänge (frei gewählter
  Ordner) sowie die Einstellungen (`%LocalAppData%\ContractTracker`) bleiben erhalten.

## Offen

- Code-Signing (E-14): Pakete sind unsigniert; Windows zeigt eine SmartScreen-Warnung.
- macOS-Pakete können nur auf macOS gebaut werden (Velopack); folgt später.
