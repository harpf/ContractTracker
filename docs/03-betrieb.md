# Betrieb, Sicherung und Wiederherstellung

Stand: 2026-12-07 | Status: **Verfahren festgelegt, SQLCipher-Basis implementiert** —
der lokale verschlüsselte Arbeitsbereich ist prototypisch vorhanden; Sicherung und
Wiederherstellung sind noch nicht implementiert.

Dieses Dokument steht bewusst früh, weil die Sicherung eingerichtet sein muss, **bevor**
der erste echte Vertrag erfasst wird. Danach ist es zu spät.

## Was gesichert werden muss

Gesichert wird der vollständige verschlüsselte ContractTracker-Arbeitsbereich mit:

- kanonischer Datenbank,
- Daten- und Schema-Version,
- den für eine Wiederherstellung nötigen nicht vertraulichen Metadaten,
- Konfiguration, soweit sie nicht geräte- oder geheimnisspezifisch ist.

Lokale Arbeits- und Konfliktkopien sind ebenfalls verschlüsselt, gehören aber nicht als
zusätzliche kanonische Datenbestände in jede Sicherung. Verknüpfte Vertragsdokumente
werden nicht durch ContractTracker gesichert; dafür bleibt die gewählte Dateiablage
verantwortlich.

Das Repo enthält **keine** Vertragsdaten. Ein Klon stellt nichts wieder her.

## Automatische Sicherung

Nach einer erfolgreichen Änderung erstellt die App höchstens einmal pro Tag eine
verschlüsselte, versionierte Sicherung. Zusätzlich wird vor Schemaänderungen und vor
einer Konfliktauflösung gesichert.

Die Aufbewahrung beträgt **sieben Tage**. Eine Sicherung darf erst entfernt werden,
wenn eine aktuelle Sicherung erfolgreich geschrieben und geprüft wurde. Ist das Ziel
nicht erreichbar oder die Prüfung fehlgeschlagen, bleibt der ältere Bestand erhalten.

Die App erlaubt einen **manuell wählbaren zusätzlichen Backup-Speicherort**. Dieser kann
lokal, auf einem Wechseldatenträger oder auf einer eingebundenen Freigabe liegen. Die App
speichert keine Zugangsdaten für diesen Pfad im Arbeitsbereich. Sie prüft Erreichbarkeit
und Schreibbarkeit und zeigt den letzten erfolgreichen Sicherungszeitpunkt sichtbar an.

## Prüfung einer Sicherung

Jede Sicherung erhält:

- Erstellungszeitpunkt,
- Schema-Version,
- Datenversion,
- kryptografische Prüfsumme,
- Status der Integritätsprüfung.

Eine reine Dateikopie gilt nicht als geprüfte Sicherung. Die App öffnet die Sicherung
in einem getrennten Prüfbereich, entschlüsselt sie nur im Prozessspeicher und führt die
SQLite-Integritätsprüfung sowie fachliche Plausibilitätsprüfungen aus.

## Der Restore-Test

**Ein nie wiederhergestelltes Backup gilt als nicht vorhanden.** Die Wiederherstellung
erfolgt zuerst in einen neuen Prüfbereich und ersetzt nie ungeprüft den laufenden
Arbeitsbereich.

Nach der Wiederherstellung werden mindestens geprüft:

- Datenbankintegrität,
- Datensatzanzahlen,
- ein erkennbar erfundener Prüfdatensatz vollständig,
- mindestens eine Fristenberechnung,
- Kostenposition mit Währung und Steuerstatus,
- Entsperren auf einem zweiten Computer mit dem Wiederherstellungsschlüssel.

## Vor jeder Schema- oder Datenmigration

Eine verschlüsselte Sicherung erstellen, vollständig prüfen und erst danach migrieren.
Bei einer fehlgeschlagenen Migration bleibt die ursprüngliche kanonische Datei erhalten;
eine teilweise migrierte Datei wird nicht zum neuen Datenstand erklärt.
