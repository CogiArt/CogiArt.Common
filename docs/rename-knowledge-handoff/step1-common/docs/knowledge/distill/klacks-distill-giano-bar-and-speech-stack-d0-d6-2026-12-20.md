# Distill: Sprachstapel und Leiste auf CogiArt.Common (D0 bis D6), Stand 2026-12-20

Klacks.Distill main `c12233c1`, Common-Pin `b2e34f43`. Plan und Notizen: `docs/unified-client/2026-12-20-distill-d0-speech-stack-plan.md`, `...distill-bar-notes.md`.

## Was geändert wurde

- **D0 Sprachstapel:** Distill nutzt die Sprach-Bausteine der Bibliothek (`SpeechInputController`, `SpeechOutputController`, `KcHoldToTalkDirective`, vier Einstellungskarten: Sprache, Stimme, Namensliste, Mikrofontest). 139 lokale Dateien gelöscht. `AssistantSpeechService` ist eine dünne Fassade über `SpeechOutputController` (gleiche öffentlichen Namen für die sieben Nutzer). Distill-eigen bleiben: die sieben Platzhalter-Präfixe NAME, MAIL, TEL, URL, IBAN, AHV, REF (`spokenTokenPrefixes`), der Öffner der Spracheinstellungen, die Erklär-Zusätze (Lautsprecher, Erklär-Symbol) über `explanationExtras`.
- **D2 Leiste:** `kc-bar` der Bibliothek ("Giano", Name vom Owner am 2026-12-20, Rolle = App, hier Distill, türkiser Streifen, Ohr-Symbol). Eigene Sprachmeldung bleibt (`ownSpeechMessage=false`), Esc nur im Leistenbereich, Marke "Nicht korrigiert" sichtbar. Zeilenbeschriftung "Distill: Giano" (Muster der Bibliothek, Rollenname aus Katalogschlüssel `assistant.bar.role-name`). Dodi erscheint nicht in der Leiste, nur in Wissen und Doku.
- **D3 bis D5:** Ziehen, Pfeiltasten (10 px), Pos1/Doppelklick-Reset, Falten und Gesprächs-Schalter sind die des Rahmens; Begrüssung und Kanal-Hilfe im oberen Slot; das Feld stellt gehaltenes Leerzeichen immer wieder her (`kcBarRestore="always"`); Wächter gegen eine lokale Halte-Taste.
- **D6:** Dodi-Thema `assistant_bar`, Release-Notizen D0 bis D6, gebündelte Lückenliste.

## Fallen und Entscheide

- Der Sammel-Import `@cogiart/common/speech` zieht die vier Karten in jeden Chunk, der ihn importiert (kein `sideEffects:false` in der Bibliothek). Distill nutzt tiefe Imports; Wächter `speech-barrel-lazy-only.guard.spec.ts`. Start-Paket 1,02 MB, Budget-Warnung bei 1,05 MB angehoben.
- Die neuen Icons der Bibliothek brauchen die `@fortawesome/fontawesome-svg-core`-Zuordnung in `tsconfig.json` und `tsconfig.app.json`.
- `PinnedCommonGuardTests` verlangt: Gitlink im Index = ausgecheckter Stand = Pin in `docs/klacks-divergences.md`.
- Erklär-Ids der Bibliothek tragen den Präfix `kc-`: der Offen/Zu-Zustand der Erklärungen ging einmal verloren (Release-Notiz).
- Shift+Enter sendet nicht, macht im einzeiligen Feld aber keine neue Zeile. Gewollt wäre eine neue Zeile: eigenes Paket "mehrzeiliges Feld" für alle drei Apps (Owner/Regista-Entscheid 2026-12-20), nicht heute.
- Wissens-Happen sind auf 4000 Zeichen begrenzt (`DistillKnowledgeCatalogueTests`).

## Lücken der Bibliothek (für die nächste Common-Runde, durch "known gap"-Tests festgehalten)

Mithör-Anzeige und Start/Sende-Spinner fehlen; kein Eingang zum Sperren des Mikrofons während einer Antwort; `moveStarted` ohne Startkoordinaten; Home und Doppelklick teilen sich `moveReset`; Alt/Meta+Pfeil auf dem Griff werden verschluckt; Griff-Hinweis ohne Tasten und ohne `aria-keyshortcuts`; Falten-Symbol in RTL nicht gespiegelt; Falten/Gespräch ohne `aria-expanded`/`aria-controls`; `typedChange` meldet kein Einfügen; ein nicht festhaltbarer Zeiger zieht trotzdem; Ctrl+Pfeil bewegt die Leiste; Standard-Label `bar.label` "Assistant: <name>"; Toast-Notifier ohne `success` ("Gespeichert" nach den Spracheinstellungen entfällt).

## Prüfstand

UI 7108 Tests grün (Ausgangslage 7647 vor dem Löschen der lokalen Specs), Lint sauber, Staging-Build ohne Warnung; dotnet gefiltert (Architecture, Knowledge, MicrophoneInput, Catalogue, PinnedCommonGuard, Seed) 1518/1518 grün. NICHT geprüft: Aussehen in acht Themen/Handy, echtes Mikrofon, Screenreader, Ziehen mit Maus/Finger/Stift (Live-Test des Owners, Schritt D0.8). Nicht deployt.
