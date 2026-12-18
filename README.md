# ContractTracker

Vertragsverwaltung und Fristenüberwachung für **LevITec by Zauner**.

Verträge erfassen, Kündigungstermine berechnen und rechtzeitig erinnern — damit eine
Verlängerung nicht deshalb eintritt, weil niemand daran gedacht hat.

## Stand

**V1-Entwicklung läuft.** Die App verwaltet Verträge in einem verschlüsselten
SQLCipher-Arbeitsbereich:

- Verträge mit Partner, Laufzeit, Kündigungsfrist, Verlängerung und Kostenpositionen,
- Kündigungstermin mit sichtbarem Rechenweg; fehlende Angaben werden benannt statt
  geschätzt, manuelle Termine brauchen eine Begründung,
- Verlängerungsvorschlag, der erst nach Bestätigung übernommen wird,
- Änderungsprotokoll für fristrelevante Felder,
- Kategorien als Badges (mehrere je Vertrag) und Timeline der Restlaufzeiten je
  Kategorie mit Kündigungsterminen,
- verschlüsselte Dateianhänge je Vertrag mit Öffnen und Export,
- Filter für aktuelle und historische Verträge,
- Übersicht nach Dringlichkeit und wiederkehrende Kosten je Währung und Steuerstatus,
- ICS-Export der Kündigungstermine für Outlook und Apple Kalender,
- Zahlenformat de-CH/de-DE mit strenger Eingabeprüfung.

155 Domain-, Anwendungs- und reale Infrastrukturtests sind grün. Die Rechenmethode für
Kündigungstermine ist noch fachlich zu bestätigen (E-17).

Der SQLCipher-Nachweis unter Linux ist erfolgt. OneDrive, Dropbox, SMB auf den realen
Zielplattformen, Konfliktschutz bei Nutzung auf mehreren Computern,
Schlüsselwiederherstellung, Backups, Abonnemente, Autostart, Benachrichtigungen, der
ICS-Import in die Zielkalender, Code-Signing und macOS-Pakete stehen weiterhin aus.
**Den Arbeitsbereich deshalb nie gleichzeitig auf zwei Computern öffnen.**

Siehe `prd-lokale-desktop-app.md` und
`docs/adr/0002-lokale-desktop-app-mit-synchronisiertem-arbeitsbereich.md`.

## Installation (Windows)

1. Im [neuesten Release](https://github.com/harpf/ContractTracker/releases/latest)
   `LevITec.ContractTracker-win-Setup.exe` herunterladen und ausführen. Installiert wird
   pro Benutzer, ohne Administratorrechte.
2. Die Pakete sind noch nicht signiert. Windows zeigt deshalb „Der Computer wurde durch
   Windows geschützt"; über „Weitere Informationen" → „Trotzdem ausführen" fortfahren.
3. Updates meldet die App beim Start selbst; installiert wird nur nach Bestätigung.
4. Deinstallieren über Windows-Einstellungen → Apps. Arbeitsbereich, Anhänge und
   Einstellungen bleiben erhalten.

Details und Release-Ablauf: `docs/04-release.md`, Änderungen: `CHANGELOG.md`.

## Entwicklung

Voraussetzung ist das .NET 10 SDK (Version in `global.json`). Warnungen gelten als
Fehler; Paketversionen stehen zentral in `Directory.Packages.props`.

```bash
dotnet restore ContractTracker.slnx
dotnet build ContractTracker.slnx --no-restore
dotnet test ContractTracker.slnx --no-build --no-restore
dotnet run --project src/ContractTracker.Desktop/ContractTracker.Desktop.csproj
```

Die bisherige Oberfläche verwendet ausschliesslich klar bezeichnete erfundene
Beispieldaten. Die CI-Definition liegt in `.forgejo/workflows/ci.yml`; ob ein passender
Runner verfügbar ist, ist noch nicht geprüft. Buildartefakte und Testausgaben werden nicht versioniert.

## Dokumentation

| Thema | Datei |
|---|---|
| Arbeitsanweisung | `CLAUDE.md` |
| Zweck und Abgrenzung | `docs/00-zweck-und-abgrenzung.md` |
| Umgebung | `docs/01-umgebung.md` (nur intern) |
| Anforderungen | `docs/02-anforderungen.md` |
| Betrieb und Sicherung | `docs/03-betrieb.md` |
| Releases und Installation | `docs/04-release.md` |
| Entscheidungen | `docs/adr/` |
| Arbeitsstand und offene Punkte | `.claude/memory/` (nur intern) |

## Abgrenzung

ContractTracker macht **keine** Rechnungsstellung und **keine** Kundenstammpflege —
dafür gibt es ein eigenes Rechnungssystem. Es ist **kein** Dokumentenarchiv — dafür gibt
es ein eigenes Archiv; Vertragsdateien lassen sich aber verschlüsselt an Verträge
anhängen.

## Mitarbeit

Deutsch, Schweizer Rechtschreibung mit `ss` statt `ß`.

Keine Zugangsdaten und keine echten Vertragsdaten ins Repo — Verträge enthalten
Geschäftsgeheimnisse Dritter. Testdaten sind erfunden und als solche erkennbar.

## Lizenz

Copyright © 2026 LevITec by Zauner

ContractTracker ist freie Software: Sie können es unter den Bedingungen der GNU General
Public License, wie von der Free Software Foundation veröffentlicht, weitergeben und/oder
verändern, entweder gemäss Version 3 der Lizenz oder (nach Ihrer Wahl) jeder späteren
Version. Die Veröffentlichung erfolgt in der Hoffnung, dass es nützlich ist, aber **ohne
jede Gewährleistung**. Den vollständigen Lizenztext enthält die Datei `LICENSE`.

**Name und Logos sind ausgenommen.** Die Bezeichnungen „ContractTracker" und „LevITec"
sowie die Dateien unter `src/ContractTracker.Desktop/Assets/Brand/` stehen nicht unter der
GPL; nach Abschnitt 7 e) der GPL werden daran keine Marken- oder Nutzungsrechte
eingeräumt. Veränderte Fassungen müssen einen eigenen Namen und eigene Logos verwenden.
