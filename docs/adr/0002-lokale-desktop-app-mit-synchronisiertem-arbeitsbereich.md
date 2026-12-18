# ADR 0002 — Lokale Desktop-App mit synchronisiertem Arbeitsbereich

Datum: 2026-12-07 | Status: **angenommen**

## Zusammenhang

ContractTracker soll von einer Person auf mehreren Computern verwendet werden. Die Zielplattformen sind Windows 11 und macOS 14 oder neuer. Die Daten sollen über OneDrive, Dropbox oder eine NAS-Ablage verfügbar sein. Erinnerungen müssen ohne SMTP funktionieren und in Outlook sowie Apple Kalender übernommen werden können.

Eine gemeinsam geöffnete SQLite-Datei in einem Sync-Ordner oder auf einer Netzwerkfreigabe wäre riskant. OneDrive und Dropbox übertragen Änderungen zeitversetzt und können Konfliktkopien erzeugen. Eine NAS-Freigabe kann bei Netzwerkunterbrüchen ausfallen. SQLite-Nebenfiles und nur teilweise synchronisierte Schreibvorgänge dürfen deshalb nicht zum gemeinsam bearbeiteten Datenbestand werden.

## Entscheidung

ContractTracker wird als lokale Desktop-App mit folgendem Stack umgesetzt:

- .NET 10 LTS
- C#
- Avalonia UI
- SQLite
- xUnit für Fachlogik und Integrationstests

Unterstützte Betriebssysteme der ersten Version sind:

- Windows 11
- macOS 14 oder neuer

Die App startet auf Wunsch automatisch bei der Anmeldung. Für das MVP ist Autostart standardmässig vorgesehen, aber in den Einstellungen abschaltbar. Die App darf im Hintergrund beziehungsweise im Infobereich weiterlaufen, damit lokale Erinnerungen erscheinen können. Sie behauptet nicht, bei ausgeschaltetem Computer oder abgemeldetem Benutzer benachrichtigt zu haben.

Kalendertermine werden als ICS-Dateien mit stabilen UIDs exportiert. Der Export wird mindestens mit Outlook und Apple Kalender geprüft. Ein automatischer bidirektionaler Kalenderabgleich ist nicht Teil des MVP.

## Arbeitsbereich und Dateiablagen

Der ContractTracker-Arbeitsbereich darf in folgenden Ablagearten liegen:

- lokal synchronisierter OneDrive-Ordner,
- lokal synchronisierter Dropbox-Ordner,
- als lokaler Pfad eingebundene SMB-Freigabe auf Synology oder QNAP.

OneDrive- und Dropbox-Dateien müssen auf dem jeweiligen Computer vollständig lokal verfügbar sein. Reine Online-Platzhalter gelten nicht als sicher geöffneter Arbeitsbereich.

Eine Synology- oder QNAP-Freigabe muss über SMB auf Windows beziehungsweise macOS als lokaler Pfad eingebunden und während des Öffnens und Speicherns erreichbar sein. Beide Hersteller und beide Zielplattformen werden in Phase 0 geprüft. Herstellerfunktionen zur Dateisynchronisation sind nicht automatisch mit einer direkten SMB-Freigabe gleichzusetzen und benötigen bei Verwendung einen eigenen Nachweis.

Die App öffnet die kanonische SQLite-Datei nicht zur laufenden Bearbeitung direkt aus dem Sync-Ordner oder von der NAS-Freigabe. Sie arbeitet mit einer lokalen Arbeitskopie und verwendet:

1. eine Nutzungsmeldung mit Gerätekennung und Zeitstempel,
2. eine Datenversion beziehungsweise einen Inhaltsfingerabdruck,
3. eine Integritätsprüfung beim Öffnen,
4. eine erneute Versionsprüfung vor dem Speichern,
5. eine Konfliktsicherung statt stillem Überschreiben,
6. atomisches Ersetzen der kanonischen Datei, soweit die Ablage dies nachweislich unterstützt.

Gleichzeitige Bearbeitung auf mehreren Computern wird im MVP nicht unterstützt. Kann die App die Exklusivität oder Aktualität nicht sicher feststellen, öffnet sie den Arbeitsbereich nur lesend oder verweigert den Schreibzugriff mit einer verständlichen Meldung.

## Datenbankverschlüsselung

Die kanonische Datenbank, lokale Arbeitskopien, Konfliktkopien und Sicherungen werden vollständig auf Anwendungsebene verschlüsselt. Eine unverschlüsselte produktive SQLite-Datei darf weder in OneDrive, Dropbox noch auf einer NAS-Freigabe liegen.

SQLCipher ist der bevorzugte Kandidat. Kompatibilität, Pflegezustand und Lizenzierung werden in Phase 0 für .NET 10, Windows 11 und macOS 14+ geprüft. Die konkrete Bibliothek und Version werden erst nach diesem Nachweis festgelegt.

Für die Schlüsselverwaltung gelten folgende Regeln:

- Beim Erstellen eines Arbeitsbereichs legt die Person ein starkes Arbeitsbereich-Passwort fest.
- Der Datenbankschlüssel wird mit einer speicherharten Schlüsselableitung aus dem Passwort abgeleitet; Algorithmus und Parameter werden im Sicherheitsprototyp festgelegt und versioniert gespeichert.
- Passwort und ungeschützter Datenbankschlüssel werden nie in den Arbeitsbereich, in Logs oder ins Repository geschrieben.
- **Passwort merken** ist optional und verwendet Windows Credential Manager beziehungsweise macOS Keychain.
- Ein separater Wiederherstellungsschlüssel wird einmalig erzeugt und ausserhalb der synchronisierten Ablage sicher verwahrt.
- Ohne Passwort und Wiederherstellungsschlüssel sind die Daten absichtlich nicht wiederherstellbar.
- Passwortänderung, Wiederherstellung und Schlüsselrotation erfolgen ohne unverschlüsselte Zwischenkopie.

Metadaten, die vor dem Entsperren für Versions- oder Konfliktprüfungen nötig sind, dürfen keine Vertragsnamen, Partner, Beträge, Fristen, Dokumentpfade oder andere fachliche Inhalte enthalten.

## Dokumente

Vertragsdokumente werden nicht in die App kopiert. Die App speichert Verknüpfungen auf vorhandene Dateien. Für plattformübergreifende Pfade verwendet sie einen logischen Dokumenten-Stammordner und relative Pfade. Jeder Computer ordnet diesem logischen Stammordner seinen lokalen absoluten Pfad zu.

## Sicherung, Kosten und Signierung

Automatische verschlüsselte Sicherungen werden sieben Tage aufbewahrt. Die App erlaubt einen manuell wählbaren zusätzlichen Backup-Speicherort und prüft dessen Erreichbarkeit. Alte Sicherungen werden erst bereinigt, nachdem eine aktuelle Sicherung erfolgreich erstellt und geprüft wurde.

Verträge und Abonnemente können mehrere frei bezeichnete Kostenpositionen enthalten. Jede Kostenposition besitzt eine eigene Währung und den Steuerstatus brutto, netto oder nicht angegeben. Ohne expliziten Steuersatz findet keine automatische Umrechnung zwischen netto und brutto statt. Beträge verschiedener Währungen werden ohne explizite Wechselkurse nicht zu einer Gesamtsumme vermischt.

Die Paketsignierung wird zuerst für Windows umgesetzt. Auswahl und sichere Bereitstellung des Code-Signing-Zertifikats sind noch offen. Der private Signierschlüssel darf nicht im Repository, Arbeitsbereich oder Backup liegen. macOS-Signierung und Notarisierung folgen später als eigener Auslieferungsschritt.


## Folgen

### Positiv

- Eine gemeinsame C#-Codebasis bedient Windows und macOS.
- SQLite benötigt keinen Datenbankserver.
- OneDrive, Dropbox sowie SMB-Freigaben auf Synology und QNAP können als zentrale Ablage verwendet werden, sofern der jeweilige Phase-0-Test erfolgreich ist.
- Anwendungsverschlüsselung schützt Datenbank und Sicherungen zusätzlich zur Geräte- und Ablageverschlüsselung.
- Lokale Erinnerungen und ICS benötigen keinen SMTP-Zugang.
- Dokumente bleiben in der bestehenden Dateiablage.

### Negativ

- Gleichzeitige Bearbeitung ist ausgeschlossen.
- Die App benötigt zusätzliche Konflikt-, Sperr- und Sicherungslogik.
- Autostart und Hintergrundbetrieb müssen pro Betriebssystem separat integriert und getestet werden.
- OneDrive, Dropbox sowie SMB auf Synology und QNAP haben unterschiedliche Fehler- und Konsistenzmodelle; jede Kombination benötigt eigene Integrationstests.
- Verschlüsselung führt Passwort-, Wiederherstellungsschlüssel- und Rotationsprozesse ein. Schlüsselverlust kann absichtlich nicht umgangen werden.
- App-Signierung und macOS-Notarisierung benötigen noch nicht bereitgestellte Zertifikate.

## Nachweise vor der MVP-Implementierung

Phase 0 muss für jede tatsächlich freizugebende Ablageart nachweisen:

- Öffnen und Speichern auf Windows 11 und macOS 14+,
- Erkennung eines veralteten Datenstands,
- Erkennung einer parallelen Nutzung,
- Verhalten bei unterbrochener Synchronisation beziehungsweise Netzwerkverbindung,
- Wiederherstellung nach einem abgebrochenen Speichervorgang,
- Integritätsprüfung der resultierenden SQLite-Datei,
- Öffnen mit richtigem Passwort und sichere Ablehnung eines falschen Passworts,
- optionales lokales Merken über Windows Credential Manager und macOS Keychain,
- Wiederherstellung mit dem separaten Wiederherstellungsschlüssel,
- Nachweis, dass Datenbank, Arbeitskopien, Konfliktkopien und Sicherungen keine lesbaren Vertragsdaten enthalten.

Zusätzlich werden lokale Benachrichtigungen, Autostart und ICS-Import in Outlook und Apple Kalender auf den Zielplattformen geprüft.

## Ablösung von ADR 0001

ADR 0001 bleibt als Begründung für die frühere Sperre erhalten. Die dort definierte Blockade endet mit diesem Entscheid. Anwendungscode darf beginnen, sobald die noch offenen betrieblichen Punkte für Phase 0 ausreichend konkretisiert sind. Die nächste Arbeit ist dennoch der technische Nachweis, nicht die vollständige Produktimplementierung.
