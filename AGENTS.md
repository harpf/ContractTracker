# Hinweise für Agenten

Die vollständige Arbeitsanweisung steht in `CLAUDE.md`. Hier das Nötigste in Kurzform.

## Lage

**ContractTracker** — Vertragsverwaltung und Fristenüberwachung für LevITec by Zauner.
ADR 0002 legt .NET 10, C#, Avalonia UI und SQLite für Windows 11 und macOS 14+ fest.
Verträge mit Fristberechnung, Änderungsprotokoll, Kostenpositionen und ICS-Export sind
mit deutscher und englischer Oberfläche umgesetzt und werden im SQLCipher-Arbeitsbereich gespeichert. Abonnemente, Dokumente,
Konfliktschutz und geprüfte Sicherungen sind ebenfalls umgesetzt; Benachrichtigungen fehlen noch.

Schema-Änderungen nur als neue Stufe in
`src/ContractTracker.Infrastructure/Workspaces/SchemaMigrations.cs` anhängen; bestehende
Stufen nie verändern.

## Bauen und Testen

```bash
dotnet build ContractTracker.slnx
dotnet test ContractTracker.slnx
```

Warnungen gelten als Fehler (`Directory.Build.props`). Paketversionen stehen zentral in
`Directory.Packages.props`, die SDK-Version in `global.json`.

## Die vier Regeln

1. **Nichts erfinden.** Keine Fristen, Beträge, Vertragsnummern oder Partner ausdenken.
   Eine falsche Frist ist schlimmer als eine fehlende — die fehlende sieht man, die
   falsche glaubt man.
2. **Belegpflicht.** Jede Aussage über einen Ist-Zustand braucht die Befehlsausgabe.
   Geht etwas nicht: „nicht ausgeführt, weil …" plus Befehl zum Nachvollziehen.
3. **Phase 0 vor dem fachlichen MVP.** Zuerst Sync, Konfliktschutz, Autostart,
   Benachrichtigungen und ICS gemäss ADR 0002 nachweisen.
4. **Keine Geheimnisse im Repo.** `.secrets/` mit Modus 600, in `.gitignore`.
   Echte Vertragsdaten sind vertraulich und gehören nicht in die Versionierung.

## Sprache

Deutsch, Schweizer Rechtschreibung — durchgehend `ss` statt `ß`, echte Umlaute.
Ausnahme: `README.md`, `CODE_SIGNING_POLICY.md` und `PRIVACY.md` sind englisch und für
Endanwender geschrieben.
In Dateinamen und Bezeichnern ASCII.

## Einstieg

`/start` liest den Stand und schlägt den nächsten Schritt vor, statt ungefragt zu bauen.

## Git

Das Hauptrepository mit ganzer Historie und interner Dokumentation ist privat. Das
öffentliche Repository https://github.com/harpf/ContractTracker ist ein bereinigter Auszug
(siehe `docs/04-release.md`). Zugänge und Remotes stehen nur in der internen
Dokumentation. Kein Token in `.git/config`.
