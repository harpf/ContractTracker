# ContractTracker

Vertragsverwaltung und Fristenüberwachung für **LevITec by Zauner**.

Dieses Dokument ist die Arbeitsanweisung. Was hier steht, gilt; was offen ist, steht in
`.claude/memory/offene-entscheidungen.md` und wird **nicht** durch Annahmen ersetzt.

## Stand

Zielbild und Architektur sind mit ADR 0002 entschieden: lokale Desktop-App für
Windows 11 und macOS 14+, umgesetzt mit .NET 10, C#, Avalonia UI und SQLite. Umgesetzt
sind Verträge mit Fristberechnung und Rechenweg, Verlängerungsvorschlag,
Änderungsprotokoll, Kostenpositionen, Kategorien als Badges, eine Timeline der
Restlaufzeiten, verschlüsselte Dateianhänge, historische Verträge, ICS-Export, eine
zweisprachige Oberfläche (Deutsch/Englisch), ein verschlüsselter SQLCipher-Arbeitsbereich
mit lokaler Arbeitskopie und Konfliktschutz für mehrere Computer sowie geprüfte
automatische Sicherungen. Abonnemente, Dokumente und Benachrichtigungen fehlen noch. Der genaue Stand steht in
`.claude/memory/arbeitsstand.md`.

Vor dem fachlichen MVP gilt weiterhin: **zuerst nachweisen, dann bauen.** Phase 0 prüft
OneDrive, Dropbox, SMB auf Synology und QNAP, Anwendungsverschlüsselung,
Konfliktschutz, moderne Bedienung, Autostart, lokale Benachrichtigungen und ICS.
Offene Details stehen in `.claude/memory/offene-entscheidungen.md`.

## Worum es fachlich geht

Auf den Rechnungen von LevITec steht regelmässig „gemäss Vertrag" — es gibt also
Verträge, aber keinen Ort, an dem Laufzeiten, Kündigungsfristen und Verlängerungen
nachgehalten werden. Genau diese Lücke soll ContractTracker schliessen.

Ein **erfundenes** Beispiel (die echten Kundenfälle sind vertraulich und stehen nur in
der internen Dokumentation):

```
Erfundene Kunde AG
  Wartungsvertrag         jährlich          Laufzeit 01.01. – 31.12.
  verlängert sich automatisch, wenn nicht rechtzeitig gekündigt wird
```

Ein Vertrag mit festem Jahreszeitraum ist der typische Fall: er verlängert sich oder
läuft aus, und beides will rechtzeitig bemerkt werden.

## Sprache

**Alles auf Deutsch** — Code-Kommentare, Dokumentation, Commits, Oberflächentexte.

**Schweizer Rechtschreibung: durchgehend `ss` statt `ß`.** Echte Umlaute schreiben, keine Ersatzschreibung wie `ae`/`oe`/`ue`
— ausser in Dateinamen und Bezeichnern, wo ASCII sinnvoll ist.

**Ausnahme: `README.md`, `CODE_SIGNING_POLICY.md` und `PRIVACY.md` sind englisch** und
richten sich an Anwenderinnen und Anwender (entschieden am 2026-12-28; die beiden
Richtlinien verlangt die SignPath Foundation für kostenloses Code Signing). Die übrige Dokumentation bleibt deutsch.

Fachbegriffe, die etabliert sind, bleiben: Repository, Commit, Container, Deployment.
Erfundene Eindeutschungen helfen niemandem.

## Grundregeln

**Nichts erfinden.** Keine Vertragsnummern, Fristen, Beträge oder Partnernamen ausdenken.
Fehlt eine Angabe, wird sie als „Noch offen" markiert. Eine sichtbare Lücke ist besser
als eine plausible Falschangabe — bei einem System, das Kündigungsfristen überwacht,
wäre eine erfundene Frist ein echter Schaden.

**Belegpflicht.** Jede Behauptung über einen Ist-Zustand braucht die Befehlsausgabe.
„Läuft" ohne Beleg ist keine Aussage. Geht etwas nicht, lautet die Formulierung
„nicht ausgeführt, weil …" plus Befehl zum Nachvollziehen.

**Keine Geheimnisse im Repo.** Zugangsdaten gehören nach `.secrets/` (Modus 600),
und `.secrets/` ist in `.gitignore`. Keine Token, Passwörter oder Schlüssel in Commits,
Logs oder Beispieldateien. Auch nicht „nur kurz zum Testen".

**Echte Vertragsdaten sind vertraulich.** Sobald hier reale Verträge erfasst werden,
enthält die Datenbank Geschäftsgeheimnisse Dritter. Testdaten im Repo sind erfunden
und als solche erkennbar zu halten; produktive Daten gehören nie ins Repo.

## Nächste Schritte

Der Einstieg ist `/start`. Er liest den Arbeitsstand und die offenen Entscheidungen und
schlägt den nächsten Schritt vor, statt ungefragt zu bauen.

## Verweise

| Thema | Datei |
|---|---|
| Zweck, Umfang, Abgrenzung | `docs/00-zweck-und-abgrenzung.md` |
| Umgebung und Zugänge | `docs/01-umgebung.md` |
| Anforderungen | `docs/02-anforderungen.md` |
| Betrieb, Backup, Wiederherstellung | `docs/03-betrieb.md` |
| Architekturentscheidungen | `docs/adr/` |
| Arbeitsstand | `.claude/memory/arbeitsstand.md` |
| Offene Entscheidungen | `.claude/memory/offene-entscheidungen.md` |
