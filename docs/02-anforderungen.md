# Anforderungen

Stand: 2026-12-07 | Status: **Entwurf zur Abstimmung.** Abgeleitet aus dem Zweck,
nicht vom Auftraggeber vorgegeben. Jede Anforderung ist zu bestätigen, zu ändern oder
zu streichen.

Kennzeichnung: **M** = muss für die erste nutzbare Fassung, **S** = sollte,
**K** = kann später. Die Einstufung ist ebenfalls ein Vorschlag.

## Verträge erfassen

| ID | Prio | Anforderung |
|---|---|---|
| A-01 | M | Ein Vertrag lässt sich anlegen mit Partner, Bezeichnung, Gegenstand und Vertragsnummer. |
| A-02 | M | Laufzeitbeginn und Laufzeitende sind erfassbar; ein unbefristeter Vertrag ist als solcher kennzeichenbar. |
| A-03 | M | Kündigungsfrist ist erfassbar als Dauer vor Laufzeitende (z. B. „3 Monate"). |
| A-04 | M | Verlängerungsregel ist erfassbar: keine, automatisch um Dauer X, Verlängerung nur nach Bestätigung. |
| A-05 | M | Betrag und Währung sind erfassbar, samt Abrechnungsrhythmus (einmalig, jährlich, monatlich, je Ereignis). |
| A-06 | S | Ein Vertrag kann mehrere Positionen haben, z. B. eine jährliche Grundgebühr **und** eine nutzungsabhängige Position. |
| A-07 | S | Der Status ist sichtbar: in Verhandlung, aktiv, gekündigt, ausgelaufen, archiviert. |
| A-08 | K | Vertragsfassungen sind nachvollziehbar: welcher Stand galt wann. |

## Fristen berechnen

| ID | Prio | Anforderung |
|---|---|---|
| A-10 | M | Aus Laufzeitende und Kündigungsfrist wird der **letzte Kündigungstermin** berechnet und angezeigt. |
| A-11 | M | Bei automatischer Verlängerung wird der nächste Laufzeitzyklus fortgeschrieben, statt den Vertrag auslaufen zu lassen. |
| A-12 | S | Eine Übersicht zeigt alle Verträge nach Dringlichkeit der nächsten Frist sortiert. |
| A-13 | S | Feiertage und Wochenenden sind bei Terminen berücksichtigt oder zumindest sichtbar gemacht. |
| A-14 | K | Fristen lassen sich manuell überschreiben, mit Begründung und Nachvollziehbarkeit. |

Zu A-13: ob ein Kündigungstermin, der auf einen Sonntag fällt, vorgezogen werden muss,
hängt vom anwendbaren Recht und vom Vertrag ab. Das ist **nicht** pauschal zu
programmieren — im Zweifel anzeigen und den Menschen entscheiden lassen.

## Erinnern

| ID | Prio | Anforderung |
|---|---|---|
| A-20 | M | Vor dem letzten Kündigungstermin wird lokal erinnert, mit konfigurierbarem Vorlauf; verpasste Hinweise werden beim nächsten App-Start sichtbar nachgeholt. |
| A-21 | S | Mehrstufig erinnern (z. B. 90, 30 und 7 Tage vorher), damit eine übersehene Meldung nicht die einzige bleibt. |
| A-22 | M | Eine Erinnerung ist quittierbar; quittierte Fristen erscheinen nicht erneut. |
| A-23 | S | Es ist nachweisbar, dass und wann erinnert wurde. |
| A-24 | M | Termine lassen sich als ICS für Outlook und Apple Kalender exportieren; lokale Desktop-Benachrichtigungen bilden den zweiten Weg. |

**Entschieden für das MVP:** lokale Desktop-Benachrichtigungen plus ICS-Export. Die App
startet standardmässig bei der Anmeldung und holt verpasste Hinweise beim nächsten
Start sichtbar nach. Sie behauptet nicht, bei ausgeschaltetem Computer benachrichtigt
zu haben.

## Dokumente

| ID | Prio | Anforderung |
|---|---|---|
| A-30 | M | Zu einem Vertrag oder Abonnement lassen sich vorhandene Dokumentdateien verknüpfen und öffnen. |
| A-31 | M | Dokumentpfade funktionieren über einen logischen Stammordner und relative Pfade auf Windows und macOS. |

## Nichtfunktionale Anforderungen

| ID | Prio | Anforderung |
|---|---|---|
| A-40 | M | Die Daten sind gesichert, und die Sicherung ist **wiederhergestellt getestet** worden. Ein nie wiederhergestelltes Backup gilt als nicht vorhanden. |
| A-41 | M | Keine Zugangsdaten im Repo; `.secrets/` ist ausgeschlossen. |
| A-42 | M | Oberfläche und Dokumentation auf Deutsch, Schweizer Rechtschreibung. |
| A-43 | M | Lokale Desktop-App für Windows 11 und macOS 14 oder neuer; keine Weboberfläche im MVP. |
| A-44 | S | Vertragsdaten Dritter sind vertraulich zu behandeln; Testdaten sind erkennbar erfunden. |
| A-45 | M | Eine Person kann denselben Arbeitsbereich zeitlich getrennt auf mehreren Computern verwenden; gleichzeitige Bearbeitung wird verhindert. |
| A-46 | M | OneDrive, Dropbox sowie SMB-Freigaben auf Synology und QNAP werden auf Windows 11 und macOS 14+ geprüft; reine Online-Platzhalter sind nicht zulässig. |
| A-47 | M | Datenbank, lokale Arbeitskopien, Konfliktkopien und Sicherungen sind auf Anwendungsebene verschlüsselt. |
| A-48 | M | Schlüssel liegen nicht im synchronisierten Arbeitsbereich; optionales Merken verwendet den Schlüsselspeicher des Betriebssystems. |
| A-49 | M | Ein separater Wiederherstellungsschlüssel wird erzeugt und vor echten Daten auf einem zweiten Computer geprüft. |
| A-50 | M | Die Oberfläche ist modern, einfach, per Tastatur bedienbar und unterstützt Hell-/Dunkelmodus sowie skalierbare Darstellung. |
| A-51 | M | Fachlogik, Anwendung, Infrastruktur, Desktop-Oberfläche und Plattformadapter sind modular getrennt. |
| A-52 | M | Automatische verschlüsselte Sicherungen werden sieben Tage aufbewahrt; ein zusätzlicher Speicherort ist manuell wählbar. |
| A-53 | M | Alte Sicherungen werden nur nach erfolgreicher Erstellung und Prüfung einer aktuellen Sicherung entfernt. |
| A-54 | M | Verträge und Abonnemente unterstützen mehrere frei bezeichnete Kostenpositionen mit eigener Währung. |
| A-55 | M | Jede Kostenposition ist als brutto, netto oder nicht angegeben kennzeichenbar; ohne Steuersatz erfolgt keine automatische Umrechnung. |
| A-56 | S | Das Windows-Installationspaket wird zuerst signiert und seine Signatur automatisiert geprüft; macOS-Notarisierung folgt später. |
| A-57 | M | Das Zahlenformat ist zwischen Schweiz (de-CH) und Deutschland (de-DE) umschaltbar; gespeicherte Werte und Berechnungen bleiben unverändert. |

## Bewusst nicht enthalten

Rechnungsstellung, Zahlungsabgleich, Buchhaltung, Kundenstammpflege, Dokumentenarchiv
im Vollumfang. Begründung in `00-zweck-und-abgrenzung.md`.

## Was als Nächstes zu klären ist

Die Grundentscheide zu A-20, A-24, A-30, A-31, A-43 und A-45 sind getroffen. Vor
der Implementierung müssen die technischen Phase-0-Nachweise für OneDrive, Dropbox,
SMB auf Synology und QNAP, Anwendungsverschlüsselung, Schlüsselwiederherstellung,
moderne Bedienung, Backup-Aufbewahrung, Windows-Signierung, Autostart, lokale
Benachrichtigungen und ICS erbracht werden.
