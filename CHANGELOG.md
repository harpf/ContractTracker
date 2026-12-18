# Änderungen

Alle nennenswerten Änderungen an ContractTracker. Versionen folgen
[Semantic Versioning](https://semver.org/lang/de/). Die Version steht in
`Directory.Build.props`; der Ablauf ist in `docs/04-release.md` beschrieben.

## [0.5.0] – 2026-12-18

Erste installierbare Version. Noch vor Abschluss von Phase 0: nur mit erfundenen Daten
oder mit Sicherungskopien verwenden; den Arbeitsbereich nie gleichzeitig auf zwei
Computern öffnen.

### Neu

- Veröffentlichung unter GPL-3.0-or-later; Name und Logos sind ausgenommen.
- Installation, Update und Deinstallation für Windows (Velopack). Updates kommen aus den
  GitHub Releases, die App prüft beim Start und installiert nur nach Bestätigung.
  Deinstallieren entfernt das Programm, nicht aber Arbeitsbereich, Anhänge oder
  Einstellungen.
- Versionsanzeige in der Seitenleiste und in den Einstellungen.
- Verschlüsselter Arbeitsbereich (SQLCipher) mit Schema-Migrationen.
- Verträge mit Laufzeit, Kündigungsfrist und Verlängerung; Kündigungstermin mit
  Rechenweg, ohne geschätzte Termine bei fehlenden Angaben.
- Verlängerungsvorschlag mit Bestätigung, Änderungsprotokoll für fristrelevante Felder.
- Kostenpositionen mit Währungsauswahl, Steuerstatus und Monats-/Jahressummen.
- Zahlenformat Schweiz (de-CH) oder Deutschland (de-DE) mit strenger Eingabeprüfung.
- Kategorien als Badges und Timeline der Restlaufzeiten je Kategorie.
- Verschlüsselte Dateianhänge je Vertrag mit Öffnen und Export.
- Filter für aktuelle und historische Verträge.
- ICS-Export der Kündigungstermine für Outlook und Apple Kalender.

### Bekannte Grenzen

- Die Pakete sind nicht signiert; Windows zeigt bei der Installation eine
  SmartScreen-Warnung.
- Die Rechenmethode für Kündigungstermine ist noch fachlich zu bestätigen.
- Kein Konfliktschutz bei Nutzung auf mehreren Computern, keine Sicherungen, keine
  Benachrichtigungen.
