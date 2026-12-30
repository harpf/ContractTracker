# Änderungen

Alle nennenswerten Änderungen an ContractTracker. Versionen folgen
[Semantic Versioning](https://semver.org/lang/de/). Die Version steht in
`Directory.Build.props`; der Ablauf ist in `docs/04-release.md` beschrieben.

## [1.0.2] – 2026-12-30

Keine funktionalen Änderungen gegenüber 1.0.1; neue Versionsnummer für die
Veröffentlichung. Enthält Konfliktschutz, automatische Sicherungen und „Zum Bearbeiten
wechseln" (siehe 1.0.1).

## [1.0.1] – 2026-12-30

### Neu

- **Schutz gegen gleichzeitiges Öffnen auf mehreren Computern** (ADR 0002):
  - Die App arbeitet mit einer lokalen, verschlüsselten Arbeitskopie und schreibt jede
    Änderung sofort atomar in den Arbeitsbereich zurück.
  - Eine Nutzungsmeldung (`contracttracker.lock`, nur Computername, Zeitpunkte und
    Prozess-ID) wird alle 2 Minuten erneuert. Ist der Arbeitsbereich anderswo geöffnet,
    lässt er sich nur lesend öffnen; eine Meldung, die 15 Minuten nicht erneuert wurde
    oder von einem abgestürzten Prozess auf diesem Computer stammt, darf nach Warnung
    übernommen werden.
  - Vor jedem Zurückschreiben wird geprüft, ob die Datei anderswo geändert wurde. Dann
    wird nichts überschrieben: Nach einer Sicherung entscheidest du, welcher Stand gilt;
    der andere bleibt als verschlüsselte Konfliktkopie im Ordner `Konflikte`.
  - Ist der Stand im Arbeitsbereich älter als der zuletzt auf diesem Computer
    gespeicherte (Synchronisation noch nicht fertig), öffnet die App nur lesend.
  - Integritätsprüfung beim Öffnen; „Zuletzt gespeichert" in der Seitenleiste.
  - Lesende Sitzung erkennbar an Banner und Seitenleiste („Nur lesend"); mit „Zum
    Bearbeiten wechseln" wird sie ohne erneute Passworteingabe schreibbar, sobald der
    andere Computer freigegeben hat (veraltete Meldung nur nach Warnung). Dabei wird
    der aktuelle Stand geladen; ungespeicherte Eingaben werden nur nach Rückfrage
    verworfen.
- **Automatische Sicherungen** (docs/03-betrieb.md):
  - Nach der ersten Änderung eines Tages, vor einer Schemaänderung und vor einer
    Konfliktentscheidung; zusätzlich „Jetzt sichern".
  - Jede Sicherung wird entschlüsselt gelesen und auf Integrität geprüft; Prüfsumme,
    Schema- und Datenversion stehen in einer Begleitdatei.
  - Aufbewahrung einstellbar: höchstens so viele Sicherungen und höchstens so viele
    Tage (Standard 10 und 7). Gelöscht wird erst nach einer neuen, geprüften Sicherung;
    die neueste bleibt immer.
  - Zusätzlicher Speicherort pro Computer, der jede Sicherung und eine fortlaufende
    Kopie der verschlüsselten Anhänge erhält; Erreichbarkeit und letzter Erfolg werden
    angezeigt.
  - Wiederherstellen in einen leeren Ordner, mit Prüfung und Anhängen; der laufende
    Arbeitsbereich bleibt unverändert.

### Behoben

- Beim Beenden konnte das Schliessen des Arbeitsbereichs auf den blockierten UI-Thread
  warten; es läuft jetzt im Thread-Pool.

## [1.0.0] – 2026-12-30

Erste Vollversion, freigegeben vom Auftraggeber. Weiterhin nicht eingebaut: automatische
Sicherungen, Schutz gegen gleichzeitiges Öffnen auf zwei Computern, Benachrichtigungen
und Abonnemente. Pakete sind nicht signiert.

### Neu

- Garantie je Vertrag mit Beginn, Ende und Garantieverlauf (Einträge mit Datum,
  Beschreibung und Status „erledigt").
- Zahlungsart je Vertrag; bei Kartenzahlung nur Kartentyp, Inhaber, letzte 4 Ziffern und
  Ablaufdatum. Vollständige Kartennummern werden erkannt und nicht gespeichert.
- Übersicht mit ablaufenden Garantien, offenen Garantiefällen und ablaufenden Karten.
- Einheitlicher Bestätigungsdialog für folgenreiche Aktionen (Verwerfen, Entfernen,
  Laufzeit übernehmen, Kategorie löschen, Update installieren).
- Oberfläche auf Deutsch und Englisch. Ohne gespeicherte Wahl startet die App auf
  Deutsch, wenn Windows deutsch ist, sonst auf Englisch. Umschalten unter
  *Einstellungen → Sprache · Language* wirkt sofort, auch bei geöffnetem Vertrag mit
  ungespeicherten Änderungen. Meldungen der Fachlogik, Rechenweg, Datumsformat,
  Währungsnamen und Update-Meldungen folgen der gewählten Sprache.
- Das Änderungsprotokoll bleibt auf Deutsch gespeichert und wird beim Anzeigen
  übersetzt; bestehende Einträge erscheinen damit ebenfalls auf Englisch.
- Tests für die Sprachdateien: gleiche Schlüssel und Platzhalter in beiden Sprachen,
  keine leeren Texte, kein „ß", jeder im Code verwendete Schlüssel existiert.
- Englische Code Signing Policy (`CODE_SIGNING_POLICY.md`) und Privacy Policy
  (`PRIVACY.md`) als Grundlage für den Antrag auf kostenloses Code Signing bei der
  SignPath Foundation; im README verlinkt.

### Behoben

- „Verwerfen" stellte den gespeicherten Stand nicht wieder her, wenn ungespeicherte
  Änderungen vorlagen.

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
