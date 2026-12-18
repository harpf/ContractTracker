# PRD: Lokale Desktop-App für Vertrags- und Abomanagement

Stand: 2026-12-07 | Status: **Zielbild und Architektur bestätigt; Phase 0 ausstehend**

## 1. Einführung

ContractTracker wird als lokale Desktop-App für Windows und macOS geplant. Eine Person soll die App auf mehreren Computern verwenden können. Die Vertragsdaten liegen in einer zentral synchronisierten Dateiablage. Die App verwaltet Verträge und Abonnemente, berechnet relevante Termine, zeigt Kosten pro Monat und Jahr und erinnert über lokale Desktop-Benachrichtigungen sowie exportierbare Kalenderdateien im ICS-Format.

Vertragsdokumente werden nicht in die App kopiert. Die App verknüpft vorhandene Dateien über ihre Pfade. Damit diese Verknüpfungen auf Windows und macOS funktionieren, verwaltet die App pro Computer einen lokalen Dokumenten-Stammordner und speichert Dokumentpfade nach Möglichkeit relativ zu diesem Stammordner.

Die Anwendung ist kein vollständiges Contract-Lifecycle-Management-System. Sie soll eine verlässliche, übersichtliche lokale Arbeitsumgebung für eine einzelne Person sein.

## 2. Bestätigte Leitentscheide

- Zielplattformen: Windows 11 und macOS 14 oder neuer.
- Nutzerkreis: eine Person auf mehreren Computern.
- Datenbereitstellung: OneDrive, Dropbox oder eine über SMB eingebundene Freigabe auf Synology beziehungsweise QNAP; jede Kombination muss vor Freigabe technisch geprüft werden.
- Datenschutz: Datenbank, lokale Arbeitskopien, Konfliktkopien und Sicherungen werden auf Anwendungsebene verschlüsselt.
- Produkterlebnis: moderne, ruhige Desktop-Oberfläche mit einfacher Bedienung und guter Erweiterbarkeit.
- Erinnerungen: lokale Desktop-Benachrichtigungen und ICS-Kalenderdateien für Outlook und Apple Kalender.
- Hintergrundbetrieb: Die App startet standardmässig bei der Anmeldung; Autostart ist in den Einstellungen abschaltbar.
- Dokumente: bestehende Dateien werden verknüpft, nicht in die App kopiert.
- Abonnemente: Tarif, Intervall, Kosten und nächster Zahlungstermin werden verwaltet.
- Kostenübersicht: monatliche und jährliche Kosten werden berechnet und dargestellt.
- Kostenmodell: Jede Kostenposition hat eine eigene Währung, eine frei definierbare Bezeichnung und optional den Steuerstatus **brutto**, **netto** oder **nicht angegeben**.
- Rechnungsstellung, Buchhaltung und ein eigenes Dokumentenarchiv bleiben ausserhalb des Produkts.

## 3. Ziele

- Eine Person kann Verträge und Abonnemente auf Windows und macOS konsistent verwalten.
- Die App zeigt sofort, welche Kündigungs-, Verlängerungs- oder Zahlungstermine als Nächstes anstehen.
- Die App berechnet keine Frist aus unvollständigen oder mehrdeutigen Angaben, ohne die Unsicherheit sichtbar zu machen.
- Dokumente lassen sich aus einem Vertrags- oder Abonnementdatensatz heraus öffnen.
- Dokumentverknüpfungen bleiben nach einer einmaligen Stammordner-Zuordnung auf beiden Betriebssystemen nutzbar.
- Lokale Erinnerungen und Kalenderexporte funktionieren ohne SMTP-Dienst.
- Die App erkennt konkurrierende oder unvollständige Dateisynchronisation und verhindert stilles Überschreiben.
- Monatliche und jährliche wiederkehrende Kosten sind nachvollziehbar dargestellt.
- Sicherung und Wiederherstellung werden vor der Erfassung echter Vertragsdaten geprüft.

## 4. Nicht-Ziele der ersten Version

- Keine Rechnungsstellung, Zahlungsabwicklung oder Buchhaltung.
- Keine automatische Auswertung von Bankkonten, Kreditkarten, E-Mails oder Rechnungen.
- Keine eigene Speicherung oder Versionierung von Vertragsdokumenten.
- Keine gleichzeitige Bearbeitung auf mehreren Computern.
- Keine Mehrbenutzerkonten, Rollen oder Berechtigungsverwaltung.
- Keine automatische juristische Interpretation von Vertragsklauseln.
- Keine automatische Anpassung eines Kündigungstermins wegen Wochenenden oder Feiertagen.
- Keine Integration mit Rechnungssystem, Dokumentenarchiv, Chat-Diensten oder E-Mail im MVP.
- Keine mobile App und keine Weboberfläche.
- Kein automatischer Kalender-Sync mit Google, Microsoft oder Apple; im MVP wird eine ICS-Datei erzeugt.

## 5. Fachliche Grundsätze

### 5.1 Keine erfundenen Fristen

Eine Frist wird nur berechnet, wenn die dafür nötigen Angaben vorhanden und eindeutig sind. Fehlen Angaben, zeigt die App den Zustand **Unvollständig** und benennt die fehlenden Felder. Ein manuell erfasster Termin wird als manuell gekennzeichnet.

### 5.2 Vertrags- und Abonnementdaten bleiben getrennt

Verträge und Abonnemente teilen gemeinsame Angaben, haben aber unterschiedliche Schwerpunkte:

- Ein Vertrag konzentriert sich auf Laufzeit, Kündigungsfrist und Verlängerungsregel.
- Ein Abonnement konzentriert sich zusätzlich auf Tarif, Abrechnungsintervall, Kosten und nächsten Zahlungstermin.
- Ein Abonnement kann mit einem Vertrag verknüpft sein, muss es aber nicht.

### 5.3 Dateisynchronisation ist kein Datenbankserver

Eine SQLite-Datei darf nicht gleichzeitig auf mehreren Computern in einem Sync-Ordner geöffnet werden. Cloud- und Netzlaufwerk-Synchronisation kann Dateien verzögert oder in Konfliktkopien übertragen. Die App muss diese Risiken sichtbar behandeln und darf nicht still davon ausgehen, dass eine synchronisierte Datei jederzeit aktuell oder exklusiv ist.

## 6. Bestätigte Zielarchitektur

### 6.1 Gewählter Stack

- **Desktop-Framework:** .NET 10 LTS mit Avalonia UI
- **Sprache:** C#
- **Lokale Datenbank:** SQLite
- **Datenzugriff:** Entity Framework Core oder ein schlanker SQLite-Zugriff; endgültige Wahl als Implementierungsentscheid
- **Tests:** xUnit für Fachlogik und Integrationstests gegen eine echte temporäre SQLite-Datenbank
- **Paketierung:** signiertes Windows-Paket und signiertes/notarisiertes macOS-Paket, sobald die dafür nötigen Zertifikate vorhanden sind

### 6.2 Begründung

Avalonia unterstützt Windows und macOS mit einer gemeinsamen C#-Codebasis. Im Umfeld besteht bereits .NET-Erfahrung. SQLite benötigt keinen Server und eignet sich für eine lokale Einzelbenutzeranwendung. Fachlogik, Datenzugriff und Oberfläche können klar getrennt und automatisiert getestet werden.

### 6.3 Abgewogene Alternativen

| Alternative | Vorteil | Nachteil | Bewertung |
|---|---|---|---|
| .NET + Avalonia | Plattformübergreifend, vorhandene .NET-Erfahrung, gute Testbarkeit | Weniger native Oberfläche als getrennte Plattform-Apps | Empfehlung |
| Tauri + Web-Frontend | Kleine Pakete, moderne Oberfläche | Zusätzliche Rust- und Web-Komplexität | Tragfähig, aber für dieses Umfeld weniger naheliegend |
| Electron | Sehr reifes Ökosystem | Hoher Ressourcenverbrauch für eine kleine lokale App | Nicht bevorzugt |
| Zwei native Apps | Beste Plattformintegration | Doppelte Entwicklung und höherer Pflegeaufwand | Für das MVP ausgeschlossen |

Die Architektur ist mit ADR 0002 verbindlich angenommen. ADR 0001 bleibt als Begründung für die frühere Sperre erhalten; seine Blockade ist beendet. Vor der vollständigen MVP-Implementierung folgen die technischen Nachweise aus Phase 0.

## 7. Daten- und Sync-Konzept

### 7.1 Arbeitsbereich

Die Person wählt einen **ContractTracker-Arbeitsbereich** in einem lokal verfügbaren OneDrive- oder Dropbox-Ordner oder auf einer über SMB eingebundenen Synology- oder QNAP-Freigabe. Reine Online-Platzhalter sind nicht zulässig. Jede Ablageart wird erst nach erfolgreichem Phase-0-Test freigegeben.

Der Arbeitsbereich enthält:

- die kanonische Anwendungsdatenbank,
- Metadaten zur Datenversion und zum letzten erfolgreichen Speichern,
- eine Sperr- beziehungsweise Nutzungsmeldung,
- automatische, versionierte Sicherungskopien,
- keine Vertragsdokumente, sofern diese nicht ohnehin vom Nutzer im gleichen Dateisystem abgelegt werden.

### 7.2 Sicheres Öffnen

Beim Öffnen führt die App mindestens folgende Prüfungen aus:

1. Arbeitsbereich ist erreichbar und vollständig synchronisiert, soweit dies technisch erkennbar ist.
2. Datenformat und Schema-Version sind unterstützt.
3. Es liegt keine aktive Nutzungsmeldung eines anderen Computers vor.
4. Die Datenbank besteht eine Integritätsprüfung.
5. Der Datenstand ist nicht älter als der zuletzt auf diesem Computer bekannte Stand.

Ist eine exklusive Nutzung nicht sicher feststellbar, öffnet die App den Arbeitsbereich nur lesend oder fordert eine ausdrückliche Konfliktauflösung. Eine abgelaufene Nutzungsmeldung darf nur nach Warnung übernommen werden.

### 7.3 Sicheres Speichern

- Änderungen werden zunächst in einer lokalen Arbeitskopie gespeichert.
- Vor dem Zurückschreiben prüft die App, ob sich der zentrale Stand seit dem Öffnen verändert hat.
- Bei einer Änderung wird nicht überschrieben. Die App erzeugt eine Konfliktsicherung und verlangt eine Entscheidung.
- Das Zurückschreiben erfolgt atomar über eine neue Datei und anschliessendes Umbenennen.
- Vor jeder Schemaänderung und vor jeder Konfliktauflösung wird eine Sicherung erstellt.
- Die App zeigt sichtbar, wann zuletzt erfolgreich in den zentralen Arbeitsbereich gespeichert wurde.

### 7.4 Gleichzeitige Nutzung

Das MVP unterstützt nur die zeitlich getrennte Nutzung. Die App zeigt den Namen des Computers und den Zeitpunkt der bestehenden Nutzung an. Gleichzeitiges Bearbeiten und automatisches Zusammenführen werden nicht versprochen.

### 7.5 Alternative bei ungenügendem Sync-Verhalten

Falls Tests mit der tatsächlich verwendeten Sync-Lösung zeigen, dass Sperr- und Versionsdateien nicht zuverlässig übertragen werden, muss vor dem MVP-Go-live eine andere Architektur gewählt werden. Die bevorzugte spätere Lösung ist dann ein lokaler Datenbestand pro Computer mit einem anwendungseigenen, konfliktfähigen Änderungsjournal. Ein ungeprüfter Direktzugriff mehrerer Geräte auf dieselbe SQLite-Datei ist keine akzeptable Ausweichlösung.

### 7.6 Datenbankverschlüsselung und Schlüsselverwaltung

- Die kanonische Datenbank, lokale Arbeitskopien, Konfliktkopien und Sicherungen sind vollständig verschlüsselt.
- SQLCipher ist der bevorzugte Kandidat; Kompatibilität, Pflegezustand und Lizenzierung werden in Phase 0 geprüft.
- Ein Arbeitsbereich-Passwort entsperrt die Daten. Schlüsselableitung und Parameter werden nach aktuellem Sicherheitsstand festgelegt und versioniert.
- Passwort und ungeschützter Datenbankschlüssel werden nicht synchronisiert, protokolliert oder im Repository gespeichert.
- Optionales Merken verwendet Windows Credential Manager beziehungsweise macOS Keychain.
- Beim Erstellen wird einmalig ein separater Wiederherstellungsschlüssel ausgegeben. Er darf nicht im gleichen Arbeitsbereich gespeichert werden.
- Passwortänderung, Wiederherstellung und Schlüsselrotation erzeugen keine unverschlüsselte Zwischenkopie.
- Ohne Passwort und Wiederherstellungsschlüssel sind die Daten absichtlich nicht entschlüsselbar.
- Unverschlüsselte Metadaten enthalten keine fachlichen Vertrags- oder Dokumentinformationen.

## 8. Dokumentverknüpfungen

### 8.1 Pfadmodell

Jede Dokumentverknüpfung speichert:

- Anzeigename,
- Dokumentart,
- relativen Pfad zu einem konfigurierten Dokumenten-Stammordner, wenn möglich,
- ursprünglichen absoluten Pfad als Diagnoseinformation,
- Dateiname und Dateiendung,
- optional Dateigrösse und Prüfsumme zur Wiedererkennung,
- Zeitpunkt der letzten erfolgreichen Prüfung.

Jeder Computer erhält eine eigene Zuordnung des logischen Stammordners zu einem lokalen Pfad. Beispiel: Derselbe logische Ordner kann unter Windows und macOS an unterschiedlichen absoluten Orten liegen.

### 8.2 Verhalten

- Die App kann eine oder mehrere Dateien mit einem Vertrag oder Abonnement verknüpfen.
- **Dokument öffnen** verwendet den lokalen Stammordner und den relativen Pfad.
- Fehlt die Datei, bleibt die Verknüpfung erhalten und wird als **Nicht gefunden** angezeigt.
- Die Person kann den Stammordner neu zuordnen oder eine einzelne Datei neu verknüpfen.
- Die App kopiert, verschiebt, ersetzt oder löscht verknüpfte Dateien nicht.
- Vor dem Öffnen wird geprüft, dass das Ziel eine reguläre lokale Datei ist.

## 9. Fachliches Datenmodell

### 9.1 Partner

- ID
- Anzeigename
- rechtlicher Name, optional
- interne Referenz, optional
- Kontaktangaben, optional
- Notizen
- archiviert am, optional

### 9.2 Vertrag

- ID
- Partner-ID
- Bezeichnung
- Gegenstand
- Vertragsnummer, optional
- Status: Entwurf, aktiv, gekündigt, ausgelaufen oder archiviert
- Laufzeitbeginn, optional
- Laufzeitende, optional
- unbefristet: ja/nein
- Kündigungsfrist mit Wert und Einheit
- Bezugsdatum der Kündigungsfrist
- Verlängerungsart: keine, automatisch oder nur nach Bestätigung
- Verlängerungsdauer, optional
- manuell gesetzter Kündigungstermin, optional
- Begründung für manuelle Abweichung, optional
- eine oder mehrere Kostenpositionen, optional
- Abrechnungsrhythmus je Kostenposition, optional
- Notizen
- erstellt/geändert am

### 9.3 Abonnement

- ID
- Partner-ID
- optional verknüpfte Vertrags-ID
- Bezeichnung
- Tarif, optional
- Status: Testphase, aktiv, gekündigt, beendet oder archiviert
- eine oder mehrere Kostenpositionen
- Abrechnungsintervall je Kostenposition: einmalig, monatlich, quartalsweise, halbjährlich, jährlich, je Ereignis oder benutzerdefiniert
- Intervallmenge für benutzerdefinierte Intervalle
- nächster Zahlungstermin
- Beginn, optional
- Ende, optional
- Kündigungsfrist, optional
- Auto-Verlängerung: ja/nein/unbekannt
- Notizen
- erstellt/geändert am

### 9.4 Kostenposition

- ID
- Zielart und Ziel-ID: Vertrag oder Abonnement
- frei definierbare Bezeichnung
- Betrag
- Währung als ISO-4217-Code
- Steuerstatus: brutto, netto oder nicht angegeben
- Abrechnungsintervall
- Intervallmenge, falls benutzerdefiniert
- nächster Zahlungstermin, optional
- Notiz, optional
- gültig ab/bis, optional

Der Steuerstatus ist eine Kennzeichnung des eingegebenen Betrags. Die App berechnet ohne explizit erfassten Steuersatz keinen Brutto- aus einem Nettobetrag und umgekehrt.

### 9.5 Dokumentverknüpfung

- ID
- Zielart und Ziel-ID
- Dokumentart
- Anzeigename
- logischer Stammordner
- relativer Pfad
- ursprünglicher absoluter Pfad
- optionale Dateimetadaten
- zuletzt geprüft am

### 9.6 Erinnerung

- ID
- Zielart und Ziel-ID
- Terminart: Kündigung, Verlängerung, Ablauf, Zahlung oder benutzerdefiniert
- Bezugsdatum
- Vorlauf in Tagen
- geplanter Benachrichtigungszeitpunkt
- Status: geplant, angezeigt, quittiert oder verworfen
- angezeigt/quittiert am

### 9.7 Änderungsprotokoll

- ID
- Zielart und Ziel-ID
- Zeitpunkt
- Aktion
- Feldname
- alter und neuer Wert, soweit fachlich sinnvoll
- Computername
- optionale Begründung

## 10. Fristen- und Kostenlogik

### 10.1 Kündigungstermin

- Die Berechnung verwendet das festgelegte Bezugsdatum und die erfasste Kündigungsfrist.
- Monate und Jahre werden als Kalendereinheiten behandelt, nicht als feste Zahl von Tagen.
- Die App zeigt Eingabewerte und Rechenweg an.
- Fällt der Termin auf ein Wochenende oder einen Feiertag, zeigt die App einen Hinweis. Sie verschiebt ihn im MVP nicht automatisch.
- Bei unbekannter oder unvollständiger Regel wird kein scheinbar exakter Termin erzeugt.
- Ein manueller Termin überschreibt die berechnete Anzeige nur mit einer gespeicherten Begründung.

### 10.2 Verlängerung

- Eine automatische Verlängerung wird nur berechnet, wenn Verlängerungsdauer und bisheriges Laufzeitende vorhanden sind.
- Eine berechnete nächste Periode ändert den Vertrag nicht automatisch. Die Person bestätigt die Übernahme.
- Frühere Laufzeitangaben bleiben im Änderungsprotokoll nachvollziehbar.

### 10.3 Kostenübersicht

- Monatliche und jährliche Werte werden je Kostenposition auf Basis des erfassten Intervalls normalisiert.
- Bezeichnung, Originalbetrag, Originalintervall, Währung und Steuerstatus bleiben sichtbar.
- Jede Kostenposition besitzt ihre eigene Währung.
- Brutto-, Netto- und nicht spezifizierte Beträge werden in Auswertungen getrennt gekennzeichnet und nicht als steuerlich gleichartig ausgegeben.
- Das Zahlenformat ist unabhängig von der Währung einstellbar: **Schweiz (de-CH)** oder **Deutschland (de-DE)**.
- Beispiel Schweiz: `CHF 1’234.50`; Beispiel Deutschland: `1.234,50 CHF`.
- Die Auswahl ändert nur Anzeige, Eingabe und benutzerbezogene Exporte. Gespeicherte Dezimalwerte und Berechnungen bleiben kulturunabhängig.
- Beträge verschiedener Währungen werden nicht ohne einen expliziten Wechselkurs addiert.
- Das MVP zeigt deshalb Summen pro Währung.
- Einmalige oder ereignisabhängige Beträge werden nicht als sichere wiederkehrende Monatskosten ausgegeben.
- Der nächste Zahlungstermin wird separat angezeigt und nicht aus unsicheren Angaben erfunden.

## 11. Erinnerungs- und Kalenderkonzept

### 11.1 Desktop-Benachrichtigungen

- Die App erzeugt lokale Benachrichtigungen für fällige Erinnerungen.
- Beim Systemstart beziehungsweise App-Start werden seit dem letzten Lauf verpasste Erinnerungen nachgeholt und als verspätet markiert.
- Die App behauptet nicht, im ausgeschalteten Zustand benachrichtigt zu haben.
- Erinnerungen können quittiert werden.
- Eine quittierte Erinnerungsstufe wird nicht erneut angezeigt.
- Die Oberfläche zeigt den nächsten geplanten Benachrichtigungszeitpunkt.

Ob Benachrichtigungen ohne sichtbares Hauptfenster über Autostart oder einen Hintergrundprozess erfolgen, wird in einem technischen Prototyp auf beiden Betriebssystemen geprüft.

### 11.2 ICS-Export

- Einzelne Termine und ein gesamter Erinnerungskalender können als ICS exportiert werden.
- Jeder Kalendereintrag besitzt eine stabile UID, damit ein erneuter Export keine absichtlich neuen Termine vortäuscht.
- Titel und Beschreibung enthalten keine unnötigen vertraulichen Details.
- Zeitzone und Datum werden eindeutig geschrieben.
- Der Export ist eine Datei; ein automatischer Abgleich oder das Entfernen alter Einträge aus einem externen Kalender gehört nicht zum MVP.

## 12. Kernoberflächen

1. **Startseite/Dashboard**
   - überfällige und bevorstehende Fristen,
   - nächste Zahlungen,
   - unvollständige Datensätze,
   - Kosten pro Monat und Jahr, getrennt nach Währung,
   - Status der letzten Datenspeicherung und Synchronisation.

2. **Vertragsliste**
   - Suche, Filter und Sortierung nach Partner, Status und nächstem Termin,
   - klare Kennzeichnung unvollständiger oder überfälliger Datensätze.

3. **Vertragsdetail und Bearbeitung**
   - Stammdaten, Laufzeit, Kündigung, Verlängerung, Kosten,
   - sichtbarer Rechenweg für Fristen,
   - Dokumentverknüpfungen,
   - Erinnerungen und Änderungsverlauf.

4. **Abonnementliste**
   - Suche und Filter,
   - Tarif, Intervall, nächster Zahlungstermin,
   - normalisierte Monats- und Jahreskosten.

5. **Abonnementdetail und Bearbeitung**
   - Kosten- und Termindaten,
   - optionaler Vertragsbezug,
   - Dokumentverknüpfungen und Erinnerungen.

6. **Kalender-/Terminansicht**
   - Fristen, Verlängerungen und Zahlungen nach Datum,
   - ICS-Export.

7. **Einstellungen**
   - Arbeitsbereich,
   - lokaler Dokumenten-Stammordner,
   - Standardvorläufe für Erinnerungen,
   - Zahlenformat Schweiz (de-CH) oder Deutschland (de-DE),
   - Autostart beziehungsweise Hintergrundbenachrichtigung,
   - Sicherung und Wiederherstellung,
   - Diagnose von Pfaden und Sync-Konflikten.

## 12.1 UX- und Designleitbild

Die Oberfläche folgt einem **ruhigen, präzisen Arbeitsinstrument** statt einem überladenen Verwaltungsportal. Sie soll modern wirken, aber Fristen, Kosten und Handlungsbedarf bleiben wichtiger als Dekoration.

- Klare linke Hauptnavigation: Übersicht, Verträge, Abonnemente, Kalender und Einstellungen.
- Dashboard mit wenigen priorisierten Karten, einer gut lesbaren Terminliste und deutlichen Zuständen statt dekorativer Diagrammfülle.
- Tabellen für schnelles Scannen; Detailansichten mit logisch gruppierten Abschnitten und progressiver Offenlegung seltener Felder.
- Eine primäre Aktion pro Ansicht; gefährliche Aktionen sind räumlich getrennt und verlangen Bestätigung.
- Konsistentes Abstands-, Typografie-, Farb- und Komponentenraster über Design-Tokens.
- Heller und dunkler Modus; die Betriebssystemeinstellung wird standardmässig übernommen.
- Plattformgerechte Fenster-, Menü-, Dialog-, Tastatur- und Dateiauswahlkonventionen auf Windows und macOS.
- Status wird nie nur über Farbe vermittelt. Symbole, Text und Farbe wirken gemeinsam.
- Animationen sind kurz, zurückhaltend und abschaltbar; sie dürfen keine Eingabe verzögern.
- Die Ersteinrichtung führt schrittweise durch Arbeitsbereich, Verschlüsselung, Wiederherstellungsschlüssel, Dokumentenordner, Autostart und Benachrichtigungsrechte.
- Fachbegriffe werden erklärt; Fehlermeldungen nennen Ursache, Auswirkung und nächsten sicheren Schritt.

## 12.2 Erweiterungsarchitektur

Die Anwendung wird als modularer Monolith aufgebaut. Das hält Deployment und lokale Nutzung einfach, ohne spätere Erweiterungen in eine einzige UI- oder Datenzugriffsschicht zu zwingen.

- **Domain:** Verträge, Abonnemente, Fristen, Kosten und fachliche Regeln; keine Abhängigkeit von Avalonia, SQLite oder Betriebssystem-APIs.
- **Application:** Anwendungsfälle und Ports für Speicherung, Benachrichtigungen, Kalenderexport, Verschlüsselung, Schlüsselspeicher und Dateisystem.
- **Infrastructure:** SQLite/SQLCipher, OneDrive-/Dropbox-Arbeitsbereich, SMB, ICS, Windows Credential Manager und macOS Keychain.
- **Desktop UI:** Avalonia-Views und ViewModels; keine Fristen- oder Kostenlogik im UI-Code.
- **Platform:** kleine getrennte Adapter für Windows und macOS, insbesondere Autostart, Benachrichtigungen und Schlüsselspeicher.

Neue Integrationen werden über interne Schnittstellen ergänzt. Ein öffentliches Plugin-System oder das Laden fremder Binärmodule gehört nicht zum MVP, weil es Signierung, Datenmigration und Sicherheitsmodell unnötig verkomplizieren würde.

## 13. User Stories und Abnahmekriterien

### US-001: Arbeitsbereich auf einem Computer einrichten

**Beschreibung:** Als Nutzer möchte ich einen zentral synchronisierten Arbeitsbereich auswählen, damit meine Daten auf mehreren Computern verfügbar sind.

**Abnahmekriterien:**

- [ ] Ein neuer oder bestehender Arbeitsbereich kann ausgewählt werden.
- [ ] Die App prüft Schreibzugriff, Datenformat und Datenbankintegrität.
- [ ] Der aktuell verwendete Pfad wird angezeigt.
- [ ] Ein nicht erreichbarer Arbeitsbereich führt zu einer verständlichen Fehlermeldung und nicht zu einem leeren neuen Datenbestand.

### US-002: Nutzungskonflikt erkennen

**Beschreibung:** Als Nutzer möchte ich vor gleichzeitigem Bearbeiten geschützt werden, damit kein Computer die Änderungen des anderen überschreibt.

**Abnahmekriterien:**

- [ ] Die App schreibt beim Bearbeiten eine Nutzungsmeldung mit Computer und Zeitpunkt.
- [ ] Eine aktive Nutzungsmeldung eines anderen Computers verhindert den normalen Schreibzugriff.
- [ ] Der Datenstand wird vor jedem Zurückschreiben erneut geprüft.
- [ ] Bei einer Abweichung entsteht eine Konfliktsicherung; die kanonische Datei wird nicht still überschrieben.

### US-003: Vertrag erfassen

**Beschreibung:** Als Nutzer möchte ich einen Vertrag mit seinen wesentlichen Laufzeit- und Kündigungsangaben erfassen, damit ich die nächste relevante Frist sehe.

**Abnahmekriterien:**

- [ ] Partner, Bezeichnung, Laufzeit, Kündigungsfrist und Verlängerungsart sind erfassbar.
- [ ] Unbekannte optionale Angaben können leer bleiben und werden als fehlend angezeigt.
- [ ] Unbefristete Verträge können ohne erfundenes Laufzeitende gespeichert werden.
- [ ] Der Datensatz bleibt nach einem App-Neustart erhalten.

### US-004: Kündigungstermin nachvollziehbar berechnen

**Beschreibung:** Als Nutzer möchte ich sehen, wie ein Kündigungstermin berechnet wurde, damit ich ihn gegen den Vertrag prüfen kann.

**Abnahmekriterien:**

- [ ] Die App zeigt Bezugsdatum, Frist, Ergebnis und Rechenweg.
- [ ] Monats- und Jahresfristen verwenden Kalendereinheiten.
- [ ] Bei fehlenden Angaben erscheint kein berechneter Termin.
- [ ] Wochenend- oder Feiertagstreffer werden als Hinweis angezeigt und nicht automatisch juristisch interpretiert.
- [ ] Eine manuelle Abweichung erfordert eine Begründung und bleibt protokolliert.

### US-005: Abonnement erfassen

**Beschreibung:** Als Nutzer möchte ich Tarif, Kosten, Intervall und nächsten Zahlungstermin erfassen, damit laufende Verpflichtungen sichtbar sind.

**Abnahmekriterien:**

- [ ] Tarif sowie eine oder mehrere frei bezeichnete Kostenpositionen sind erfassbar.
- [ ] Jede Kostenposition besitzt Betrag, Währung, Intervall und optional einen nächsten Zahlungstermin.
- [ ] Der Betrag kann als brutto, netto oder nicht angegeben gekennzeichnet werden.
- [ ] Ein Abonnement kann optional mit einem Vertrag verknüpft werden.
- [ ] Auto-Verlängerung kann als ja, nein oder unbekannt erfasst werden.
- [ ] Unvollständige Abonnemente sind filterbar.

### US-006: Monats- und Jahreskosten anzeigen

**Beschreibung:** Als Nutzer möchte ich wiederkehrende Kosten pro Monat und Jahr sehen, damit ich meine Abonnemente überblicke.

**Abnahmekriterien:**

- [ ] Die App zeigt normalisierte Monats- und Jahreskosten je Kostenposition und Abonnement.
- [ ] Summen werden pro Währung getrennt ausgewiesen.
- [ ] Originalbetrag, Originalintervall, Währung und Steuerstatus bleiben sichtbar.
- [ ] Einmalige und ereignisabhängige Kosten werden nicht als sichere wiederkehrende Kosten eingerechnet.

### US-007: Dokument verknüpfen und öffnen

**Beschreibung:** Als Nutzer möchte ich vorhandene Vertragsdokumente verknüpfen, damit ich sie aus der App heraus öffnen kann.

**Abnahmekriterien:**

- [ ] Eine oder mehrere Dateien können über einen Dateidialog verknüpft werden.
- [ ] Die App verwendet einen relativen Pfad, wenn die Datei unter dem konfigurierten Stammordner liegt.
- [ ] Die Datei lässt sich mit der auf dem Betriebssystem zugeordneten Anwendung öffnen.
- [ ] Eine fehlende Datei wird sichtbar markiert; die Verknüpfung wird nicht gelöscht.
- [ ] Eine Verknüpfung kann auf einen neuen Speicherort umgestellt werden.

### US-008: Dokumentpfade auf einem zweiten Computer zuordnen

**Beschreibung:** Als Nutzer möchte ich denselben Dokumentenbestand auf Windows und macOS verwenden, obwohl die absoluten Pfade verschieden sind.

**Abnahmekriterien:**

- [ ] Jeder Computer kann einen eigenen lokalen Pfad für denselben logischen Stammordner festlegen.
- [ ] Relative Dokumentpfade funktionieren nach dieser Zuordnung ohne Einzelbearbeitung.
- [ ] Die App zeigt, welche Verknüpfungen nach der Zuordnung weiterhin fehlen.

### US-009: Desktop-Erinnerung erhalten

**Beschreibung:** Als Nutzer möchte ich lokal an wichtige Termine erinnert werden, damit ich Fristen nicht übersehe.

**Abnahmekriterien:**

- [ ] Eine fällige Erinnerung erzeugt unter Windows und macOS eine lokale Systembenachrichtigung, sofern die nötigen Betriebssystemrechte erteilt sind.
- [ ] Beim nächsten App-Start werden verpasste Erinnerungen sichtbar nachgeholt.
- [ ] Die Erinnerung kann quittiert werden.
- [ ] Die App protokolliert Anzeige und Quittierung.

### US-010: Termine als ICS exportieren

**Beschreibung:** Als Nutzer möchte ich Fristen und Zahlungen in meinen Kalender übernehmen, damit sie in meinem bestehenden Arbeitsablauf sichtbar sind.

**Abnahmekriterien:**

- [ ] Ein einzelner Termin kann als gültige ICS-Datei exportiert werden.
- [ ] Alle relevanten Termine können gemeinsam exportiert werden.
- [ ] Wiederholte Exporte verwenden für denselben Termin dieselbe UID.
- [ ] Exportierte Datums- und Zeitzonenwerte sind unter Windows und macOS korrekt importierbar.

### US-011: Verträge und Abonnemente durchsuchen

**Beschreibung:** Als Nutzer möchte ich Datensätze schnell finden und nach Dringlichkeit filtern, damit anstehende Aufgaben zuerst sichtbar sind.

**Abnahmekriterien:**

- [ ] Die Suche berücksichtigt Partner und Bezeichnung.
- [ ] Filter für Status, Datensatzart, unvollständige Daten und Terminbereich sind verfügbar.
- [ ] Die Liste kann nach dem nächsten relevanten Termin sortiert werden.
- [ ] Überfällige Termine sind ohne Öffnen des Datensatzes erkennbar.

### US-012: Zahlenformat wählen

**Beschreibung:** Als Nutzer möchte ich zwischen Schweizer und deutschem Zahlenformat wechseln, damit Beträge meiner gewohnten Darstellung entsprechen.

**Abnahmekriterien:**

- [ ] In den Einstellungen stehen Schweiz (de-CH) und Deutschland (de-DE) zur Auswahl.
- [ ] Die Vorschau zeigt für denselben Betrag die Darstellung `CHF 1’234.50` beziehungsweise `1.234,50 CHF`.
- [ ] Eingaben mit dem gewählten Dezimal- und Tausendertrennzeichen werden eindeutig validiert.
- [ ] Der Wechsel verändert keine gespeicherten Beträge oder Berechnungsergebnisse.
- [ ] Die Einstellung gilt auf diesem Computer und kann auf einem anderen Computer unabhängig gewählt werden.

### US-013: Sicherung erstellen und wiederherstellen

**Beschreibung:** Als Nutzer möchte ich meine Daten sichern und eine Sicherung geprüft wiederherstellen können, damit ein Geräte- oder Dateiverlust nicht alle Vertragsdaten vernichtet.

**Abnahmekriterien:**

- [ ] Die App erstellt verschlüsselte, versionierte Sicherungen ausserhalb der aktiven Datenbankdatei.
- [ ] Automatische Sicherungen, die älter als sieben Tage sind, werden nach erfolgreicher Erstellung einer aktuellen Sicherung entfernt.
- [ ] Ein zusätzlicher Backup-Speicherort kann manuell gewählt, geändert und geprüft werden.
- [ ] Ist der manuelle Backup-Speicherort nicht erreichbar, bleibt die lokale Sicherung erhalten und die App zeigt eine Warnung.
- [ ] Eine Sicherung enthält Prüfsumme, Schema-Version und Erstellungszeitpunkt.
- [ ] Die Wiederherstellung erfolgt zuerst in einen neuen Prüfbereich und ersetzt nicht ungeprüft den laufenden Bestand.
- [ ] Nach dem Restore werden Datensatzanzahl, Datenbankintegrität und mindestens eine Fristenberechnung geprüft.
- [ ] Das Ergebnis des letzten Restore-Tests ist sichtbar.

## 14. Funktionale Anforderungen

- **FR-1:** Die App muss unter unterstützten Windows- und macOS-Versionen installierbar sein.
- **FR-2:** Die App muss einen synchronisierten Arbeitsbereich auswählen und validieren können.
- **FR-3:** Die App muss gleichzeitige Schreibzugriffe erkennen und stilles Überschreiben verhindern.
- **FR-4:** Die App muss Partner, Verträge und Abonnemente anlegen, bearbeiten, archivieren und durchsuchen können.
- **FR-5:** Die App muss Kündigungstermine nachvollziehbar aus eindeutigen Eingaben berechnen.
- **FR-6:** Die App muss unvollständige Datensätze deutlich kennzeichnen.
- **FR-7:** Die App muss wiederkehrende Monats- und Jahreskosten je Währung und Steuerstatus berechnen.
- **FR-8:** Die App muss mehrere Dokumente mit einem Vertrag oder Abonnement verknüpfen können.
- **FR-9:** Die App muss relative, pro Computer auflösbare Dokumentpfade unterstützen.
- **FR-10:** Die App muss fehlende Dokumente erkennen, ohne die Verknüpfung zu entfernen.
- **FR-11:** Die App muss lokale Desktop-Benachrichtigungen erzeugen und quittieren können.
- **FR-12:** Die App muss Termine mit stabilen Kennungen als ICS exportieren können.
- **FR-13:** Die App muss Änderungen an fristrelevanten Feldern protokollieren.
- **FR-14:** Die App muss versionierte Sicherungen erstellen und kontrolliert wiederherstellen können.
- **FR-15:** Die App muss den Zeitpunkt des letzten erfolgreichen Speicherns im zentralen Arbeitsbereich anzeigen.
- **FR-16:** Die App darf bei einem nicht erreichbaren Arbeitsbereich nicht unbemerkt einen neuen leeren Datenbestand erzeugen.
- **FR-17:** Die App muss mehrere frei bezeichnete Kostenpositionen mit eigener Währung und dem Steuerstatus brutto, netto oder nicht angegeben unterstützen.
- **FR-18:** Automatische Sicherungen werden sieben Tage aufbewahrt; ein zusätzlicher Backup-Speicherort ist manuell konfigurierbar.
- **FR-19:** Die Bereinigung alter Sicherungen darf erst nach erfolgreicher Erstellung und Prüfung einer aktuellen Sicherung erfolgen.
- **FR-20:** Die Person kann das Zahlenformat jederzeit zwischen Schweiz (de-CH) und Deutschland (de-DE) umstellen.
- **FR-21:** Zahlen und Geldbeträge werden gemäss der gewählten Kultur eingegeben und angezeigt; Speicherung und Berechnung bleiben kulturunabhängig.

## 15. Nichtfunktionale Anforderungen

- **NFR-1 Vertraulichkeit:** Echte Vertragsdaten und Sicherungen dürfen nicht ins Repository gelangen.
- **NFR-2 Integrität:** Vor Öffnen und nach Wiederherstellung wird die SQLite-Integrität geprüft.
- **NFR-3 Nachvollziehbarkeit:** Fristrelevante Änderungen und manuelle Abweichungen bleiben protokolliert.
- **NFR-4 Fehlersicherheit:** Sync- und Schreibkonflikte führen nie zu stillem Überschreiben.
- **NFR-5 Sprache:** Oberfläche, Dokumentation und Fehlermeldungen sind Deutsch in Schweizer Rechtschreibung.
- **NFR-6 Bedienbarkeit:** Ein bestehender Vertrag oder ein Abonnement ist über Suche oder Filter in höchstens drei Interaktionen erreichbar.
- **NFR-7 Leistung:** Listen mit mindestens 5'000 Datensätzen reagieren auf einem üblichen Arbeitsplatzrechner ohne wahrnehmbare mehrsekündige Blockade.
- **NFR-8 Portabilität:** Derselbe Arbeitsbereich kann nach lokaler Pfadzuordnung unter Windows und macOS geöffnet werden.
- **NFR-9 Wiederherstellbarkeit:** Vor echten Daten muss ein vollständiger Restore-Test erfolgreich dokumentiert sein.
- **NFR-10 Sicherheit:** Dateipfade, importierte Inhalte und Anzeigenamen werden validiert; Fehlermeldungen geben keine unnötigen vertraulichen Inhalte aus.
- **NFR-11 Verschlüsselung:** Datenbank, Arbeitskopien, Konfliktkopien und Sicherungen sind auf Anwendungsebene verschlüsselt; Schlüssel stehen nie im synchronisierten Arbeitsbereich.
- **NFR-12 Schlüsselwiederherstellung:** Ein separat verwahrter Wiederherstellungsschlüssel ermöglicht den geprüften Gerätewechsel und die Wiederherstellung ohne unverschlüsselte Zwischenkopie.
- **NFR-13 Erweiterbarkeit:** Fachlogik, Anwendung, Infrastruktur und Oberfläche sind getrennt; Plattform- und Ablageintegrationen werden über klar definierte Schnittstellen angebunden.
- **NFR-14 Barrierearme Bedienung:** Tastaturbedienung, sichtbarer Fokus, ausreichende Kontraste, skalierbare Schrift und verständliche Fehlermeldungen werden unterstützt.
- **NFR-15 Lokalisierung:** Anzeige- und Eingabeformate sind von gespeicherten Daten getrennt; ein Formatwechsel verändert keine Beträge, Fristen oder Berechnungsergebnisse.

## 16. Umsetzungsphasen

### Phase 0: Entscheide und technische Nachweise

1. ADR 0002 als technische Grundlage verwenden.
2. OneDrive und Dropbox sowie SMB-Freigaben auf Synology und QNAP jeweils auf Windows 11 und macOS 14+ prüfen.
3. Spike: Arbeitsbereich öffnen, ändern, schliessen und synchronisieren.
4. Spike: Konflikt, unterbrochener Sync beziehungsweise Netzwerkzugriff und veraltete Nutzungsmeldung reproduzieren.
5. Spike: Desktop-Benachrichtigungen, Hintergrundbetrieb und Autostart auf beiden Plattformen prüfen.
6. Spike: ICS-Dateien in Outlook und Apple Kalender importieren.
7. Spike: SQLCipher oder eine gleichwertige SQLite-Verschlüsselung, Passwortableitung, OS-Schlüsselspeicher, Wiederherstellung und Rotation prüfen.
8. UX-Prototyp für Dashboard, Listen, Detailansicht und Ersteinrichtung auf beiden Plattformen validieren.

**Abbruchkriterium:** Falls Dateisync den Datenbestand nicht zuverlässig und konfliktfest transportiert, wird vor dem Produktcode das anwendungseigene Änderungsjournal geplant.

### Phase 1: Fachlicher Kern

1. Domänenmodell für Partner, Vertrag, Abonnement und Termine.
2. Reine, umfassend getestete Fristenlogik.
3. Kosten-Normalisierung pro Intervall und Währung.
4. SQLite-Schema, Migrationen und Integritätstests.
5. Änderungsprotokoll für fristrelevante Felder.

### Phase 2: Nutzbares lokales MVP

1. Dashboard.
2. Vertrags- und Abonnementlisten.
3. Anlegen und Bearbeiten.
4. Suche, Filter und Dringlichkeitssortierung.
5. Dokumentverknüpfung mit Stammordner-Zuordnung.
6. Sicherungen und geführte Wiederherstellung.

### Phase 3: Mehrere Computer und Erinnerungen

1. Arbeitsbereichs- und Konfliktlogik.
2. Testmatrix mit Windows und macOS über die gewählte Sync-Lösung.
3. Desktop-Benachrichtigungen und Nachholen verpasster Hinweise.
4. ICS-Einzel- und Gesamtexport.
5. Sichtbarer Sync- und Speicherstatus.

### Phase 4: Paketierung und Pilot

1. Installationspakete für Windows und macOS.
2. Windows-Paket signieren und Signaturprüfung in den Installations- und Updateprozess aufnehmen.
3. macOS-Signierung und Notarisierung als nachgelagerten Auslieferungsschritt vorbereiten.
4. Test mit ausschliesslich erkennbar erfundenen Daten.
5. Erfolgreicher Backup- und Restore-Test.
6. Pilot mit Kopien weniger realer Datensätze, die nicht ins Repository gelangen.
7. Fehlerkorrektur und Freigabe für den echten Bestand.

## 17. Teststrategie

### 17.1 Automatisierte Tests

- Monatsende, Schaltjahr und Jahreswechsel bei Fristen.
- Fristen in Tagen, Monaten und Jahren.
- Fehlende, unbefristete und widersprüchliche Laufzeitangaben.
- Automatische Verlängerungen mit erforderlicher Bestätigung.
- Kostenintervalle, frei definierbare Bezeichnungen, getrennte Währungen und Steuerstatus.
- Zahlenformatwechsel de-CH/de-DE mit Dezimal- und Tausendertrennzeichen sowie unveränderten gespeicherten Werten.
- Echte SQLite-Integrationstests ohne Datenbank-Mocks.
- Migration einer älteren Schema-Version.
- Dokumentpfade mit Windows- und macOS-Trennzeichen.
- ICS-Validität, stabile UIDs und Zeitzonen.
- Konflikterkennung bei verändertem zentralem Datenstand.
- Verschlüsselte SQLite-Integrationstests mit richtigem und falschem Passwort.
- Passwortwechsel, Schlüsselrotation und Wiederherstellung mit separatem Wiederherstellungsschlüssel.
- Prüfung, dass Datenbank, Arbeitskopien, Konfliktkopien und Sicherungen keine lesbaren Testinhalte enthalten.
- Architekturtests, die unerlaubte Abhängigkeiten zwischen Fachlogik, Anwendung, Infrastruktur und Oberfläche verhindern.

### 17.2 Manuelle Plattformtests

- Installation, Update und Deinstallation auf Windows.
- Installation, Signierung/Notarisierung und Rechte auf macOS.
- Öffnen verknüpfter PDF-, Office- und Bilddateien.
- Benachrichtigungsberechtigungen und Verhalten nach Neustart.
- Wechsel des Dokumenten-Stammordners.
- Unterbrochene und verzögerte Dateisynchronisation.
- SMB-Verbindungsabbruch auf Synology und QNAP.
- Entsperren über Windows Credential Manager und macOS Keychain.
- Wiederherstellung auf einem zweiten Computer mit dem separaten Wiederherstellungsschlüssel.
- Tastaturbedienung, Fokusführung, Skalierung und Hell-/Dunkelmodus auf beiden Plattformen.

### 17.3 Verbotene Testdaten

Reale Partnernamen, Vertragsnummern, Beträge, Dokumente oder Fristen dürfen nicht in Tests, Fixtures, Screenshots oder Commits aufgenommen werden. Beispieldaten müssen klar als erfunden erkennbar sein.

## 18. Definition of Done für das MVP

Das MVP gilt erst als nutzbar, wenn:

- alle Muss-User-Stories erfüllt sind,
- Fristen- und Kostenlogik automatisiert getestet ist,
- der Mehrcomputer-Ablauf mit der gewählten Sync-Lösung auf Windows und macOS praktisch geprüft wurde,
- ein absichtlich erzeugter Sync-Konflikt ohne Datenverlust erkannt wurde,
- lokale Benachrichtigungen auf beiden Plattformen geprüft wurden,
- ICS-Dateien in den vorgesehenen Kalendern importiert werden konnten,
- Dokumentverknüpfungen nach Stammordner-Zuordnung auf beiden Plattformen funktionieren,
- ein verschlüsseltes Backup erfolgreich in einem getrennten Prüfbereich wiederhergestellt wurde,
- Datenbank, lokale Arbeitskopien, Konfliktkopien und Sicherungen nachweislich keine lesbaren Vertragsdaten enthalten,
- der Wiederherstellungsschlüssel auf einem zweiten Computer erfolgreich geprüft wurde,
- keine echten Vertragsdaten im Repository oder in Testartefakten enthalten sind,
- bekannte Einschränkungen in der App sichtbar und nicht nur in technischer Dokumentation beschrieben sind.

## 19. Erfolgskriterien

- Alle aktiven Verträge und Abonnemente haben entweder einen nächsten relevanten Termin oder einen sichtbaren Status **Angaben fehlen**.
- Kein beim Plattformtest erzeugter Sync-Konflikt überschreibt Änderungen unbemerkt.
- Ein Dokumenten-Stammordner kann auf einem zweiten Betriebssystem zugeordnet werden, ohne jede Verknüpfung einzeln zu ändern.
- Eine fällige Frist ist nach App-Start in der Übersicht sichtbar und erzeugt bei erteilten Rechten eine Desktop-Benachrichtigung.
- Monats- und Jahreskosten stimmen für alle unterstützten Standardintervalle und werden pro Währung getrennt ausgewiesen.
- Eine geprüfte Sicherung lässt sich auf einem anderen Computer wiederherstellen.
- Sicherungen älter als sieben Tage werden erst nach erfolgreicher aktueller Sicherung entfernt.
- Der manuell konfigurierte Backup-Speicherort wird bei jedem Sicherungslauf geprüft.

## 20. Risiken und Gegenmassnahmen

| Risiko | Auswirkung | Gegenmassnahme |
|---|---|---|
| Zwei Computer bearbeiten gleichzeitig | Datenverlust oder widersprüchlicher Stand | Nutzungsmeldung, Versionsprüfung, nur zeitlich getrennte Bearbeitung, Konfliktsicherung |
| Sync-Anbieter überträgt Dateien verzögert | Veralteter Stand wird geöffnet | Datenversionsprüfung, sichtbarer Sync-Status, Warnung und Lesemodus |
| SQLite direkt im Sync-Ordner | Beschädigung durch Teil- oder WAL-Dateien | Lokale Arbeitskopie, atomisches Zurückschreiben, Integritätsprüfung |
| Unterschiedliche Windows-/macOS-Pfade | Dokumente lassen sich nicht öffnen | Logischer Stammordner und relative Pfade pro Computer |
| App läuft nicht | Keine Desktop-Benachrichtigung zum Termin | Nachholen beim Start und ICS-Export als zweiter Kanal |
| Kalenderimport erzeugt Duplikate | Unübersichtlicher Kalender | Stabile ICS-UID; Einschränkung des dateibasierten Exports dokumentieren |
| Falsche Fristenlogik | Verpasste Kündigung | Keine Berechnung bei Unsicherheit, sichtbarer Rechenweg, fokussierte Tests |
| Mehrere Währungen | Irreführende Gesamtkosten | Summen getrennt pro Währung, keine stillen Wechselkurse |
| Verlorener oder kompromittierter Sync-Zugang | Offenlegung vertraulicher Daten | Vollständige Anwendungsverschlüsselung zusätzlich zu Geräte- und Ablageverschlüsselung |
| Verlorenes Passwort und Wiederherstellungsschlüssel | Daten dauerhaft unzugänglich | Einmalige Ausgabe, getrennte sichere Verwahrung und verpflichtender Wiederherstellungstest |
| Unverschlüsselte temporäre Kopie | Vertragsdaten liegen trotz Verschlüsselung offen | Arbeits-, Konflikt- und Sicherungskopien ebenfalls verschlüsseln; keine Klartext-Zwischendateien |
| Fehlendes Windows-Code-Signing-Zertifikat | Warnungen bei Installation und erschwerte Vertrauensprüfung | Windows-Signierung zuerst einrichten und signierte Pakete automatisiert prüfen |
| Fehlender Apple-Developer-Zugang | macOS-Paket kann später nicht regulär notarisiert werden | macOS-Auslieferung nach Windows-Signierung separat vorbereiten |
| Backup-Ziel nicht erreichbar | Zusätzliche Sicherung fehlt | Lokale Sicherung behalten, Fehler sichtbar melden und alten Bestand nicht voreilig bereinigen |

## 21. Noch offene Entscheidungen

1. Welche Standardvorläufe für Erinnerungen sollen angeboten werden? Es werden keine Werte ohne Bestätigung als fachlich verbindlich festgelegt.
2. Welches Windows-Code-Signing-Zertifikat beziehungsweise welcher Aussteller wird verwendet?
3. Wo wird der einmalig erzeugte Wiederherstellungsschlüssel organisatorisch sicher verwahrt?
4. Wann soll die macOS-Signierung und Notarisierung nachgezogen werden?

## 22. Nächster verbindlicher Schritt

ADR 0002 bestätigt die technische Grundlage. Als Nächstes folgt Phase 0 mit kleinen technischen Prototypen für OneDrive, Dropbox, SMB auf Synology und QNAP sowie die Datenbankverschlüsselung. Sync-Konflikte, sichere Schlüsselverwaltung, Wiederherstellung, moderne Bedienung, Benachrichtigungen, Autostart und ICS müssen auf Windows 11 und macOS 14+ nachgewiesen sein, bevor die vollständige MVP-Implementierung beginnt.
