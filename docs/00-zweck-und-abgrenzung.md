# Zweck und Abgrenzung

Stand: 2026-12-07 | Status: **Entwurf.** Der Zweck ist aus dem README und dem
Geschäftskontext abgeleitet, vom Auftraggeber aber noch nicht bestätigt.

## Der Satz aus dem Repo

```
# ContractTracker
Vertragsverwaltung und Fristenueberwachung
```

Mehr lag bei Übernahme nicht vor. Alles Folgende ist Herleitung, keine Vorgabe —
und entsprechend zu bestätigen oder zu korrigieren.

## Das Problem, das sichtbar ist

LevITec fakturiert Leistungen regelmässig „gemäss Vertrag". Die Verträge selbst liegen
aber an keinem Ort, der Laufzeiten und Fristen nachhält. Belegbar aus dem
Rechnungssystem (Stand 2026-12-02): Mehrere Kunden werden „gemäss Vertrag" fakturiert,
darunter Verträge mit festem jährlichem Leistungszeitraum. Die konkreten Kunden,
Leistungen und Beträge sind vertraulich und stehen nur in der internen Dokumentation.

Ein Vertrag mit festem Jahreszeitraum ist der Musterfall: fester Leistungszeitraum,
jährliche Fakturierung Anfang Januar, und eine Verlängerung oder Kündigung, die
rechtzeitig bemerkt werden muss.

**Was heute fehlt:** niemand wird erinnert. Die Rechnung entsteht, weil jemand daran
denkt — nicht, weil ein System die Frist meldet.

## Vorläufige Zweckbestimmung

ContractTracker soll Verträge erfassen und ihre Fristen überwachen. Im Kern:

1. **Vertrag erfassen** — Partner, Gegenstand, Laufzeitbeginn, Laufzeitende,
   Kündigungsfrist, Verlängerungsregel, Betrag, Währung, Dokument.
2. **Fristen berechnen** — insbesondere den letzten Kündigungstermin, abgeleitet aus
   Laufzeitende und Kündigungsfrist.
3. **Rechtzeitig erinnern** — mit Vorlauf, mehrstufig, bevor die Frist verstreicht.
4. **Nachweisen** — welcher Vertrag galt wann, in welcher Fassung.

## Was ausdrücklich **nicht** dazugehört

Die Abgrenzung ist wichtiger als der Umfang, weil hier benachbarte Systeme existieren,
die bereits produktiv laufen:

- **Keine Rechnungsstellung.** Das macht das bestehende Rechnungssystem.
  ContractTracker erzeugt keine Rechnungen und keine Zahlungen.
- **Keine zentrale Kundenstammverwaltung.** Partner werden im MVP nur soweit erfasst,
  wie es für Verträge und Abonnemente nötig ist. Eine Anbindung an das Rechnungssystem
  folgt nicht im MVP.
- **Keine Buchhaltung.** Umsätze, Zahlungen, Steuern bleiben ausserhalb.
- **Kein Dokumentenarchiv.** Zum Vertrag gehörende Dateien können angehängt werden; sie
  liegen verschlüsselt im Arbeitsbereich (E-04). Ablage, Volltextsuche und Aufbewahrung
  des gesamten Schriftverkehrs bleiben Aufgabe des bestehenden Dokumentenarchivs.

## Verbindlicher Zuschnitt

Zielbild und Architektur stehen in `prd-lokale-desktop-app.md` und ADR 0002. Offen
sind nur noch Detailentscheide zu NAS, Verschlüsselung, Sicherungsaufbewahrung,
Standardvorläufen, Kostenbedeutung und Paketsignierung. Sie stehen in
`.claude/memory/offene-entscheidungen.md`.

Solange E-01 offen ist, wird kein Anwendungscode geschrieben. Dokumentation,
Anforderungen und Datenmodellentwurf sind davon unabhängig und können vorlaufen.
