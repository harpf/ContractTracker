# ADR 0001 — Keine Technologiewahl ohne Entscheidung des Auftraggebers

Datum: 2026-12-07 | Status: **angenommen**

## Zusammenhang

Das Repo enthielt bei Übernahme eine Datei: einen README mit dem Satz
„Vertragsverwaltung und Fristenueberwachung". Keine Technologievorgabe, kein
Zielsystem, kein Nutzerkreis.

Im Haus laufen mehrere Technologien und Datenbanken nebeneinander, jeweils mit
eingespielter Sicherungsroutine. Es gibt also keine naheliegende, erzwungene Wahl,
sondern mehrere gleichermassen tragfähige.

Die Versuchung wäre, einfach zu beginnen. Ein Gerüst entsteht schnell, und ein
laufendes Etwas wirkt wie Fortschritt.

## Entscheidung

**Ohne Entscheidung zu E-01 wird kein Anwendungscode geschrieben.**

Dokumentation, Anforderungen und fachliches Datenmodell laufen vor — sie sind von der
Technologie unabhängig und werden durch eine spätere Wahl nicht entwertet.

## Begründung

Ein voreilig gewähltes Gerüst ist nicht neutral. Es legt Datenbank, Deployment,
Sicherungsverfahren und Betriebsroutine fest, und jede dieser Festlegungen wird mit
jedem weiteren Commit teurer zurückzunehmen. Der Aufwand, falsch zu beginnen, ist
höher als der Aufwand zu warten — besonders bei einem Projekt, das noch keinen Termin hat.

Hinzu kommt: der Zuschnitt hängt an E-02 (ein Benutzer oder mehrere). Ein
Einzelplatzwerkzeug und ein Mehrbenutzersystem unterscheiden sich nicht im Detail,
sondern im Aufbau. Diese Frage vorab technisch zu entscheiden hiesse, sie fachlich
zu übergehen.

## Folgen

**Positiv:** keine wegzuwerfende Arbeit. Die fachliche Klärung — Laufzeit,
Kündigungsfrist, Verlängerungsregel, mehrere Positionen je Vertrag — ist ohnehin der
schwierigere Teil und lässt sich im Dokument billiger führen als im Schema.

**Negativ:** das Projekt sieht zunächst nach wenig aus. Es gibt nichts Lauffähiges
vorzuzeigen. Das ist hinzunehmen und wird im Arbeitsstand offen benannt, statt es
durch Betriebsamkeit zu verdecken.

**Was trotzdem vorangeht:** die realen Verträge zusammentragen. Das ist von der
Technik unabhängig, sofort möglich und die Voraussetzung dafür, dass das spätere
System überhaupt Inhalt hat.

## Aufhebung

Diese Entscheidung endet, sobald E-01 und E-02 beantwortet sind. Das Ergebnis gehört
dann in ein eigenes ADR mit den abgewogenen Alternativen — nicht in einen Nebensatz
im Arbeitsstand.
