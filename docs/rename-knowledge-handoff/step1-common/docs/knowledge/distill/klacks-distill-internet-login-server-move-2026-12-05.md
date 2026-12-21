# Klacks.Distill: Internet-Login und Umzug auf den eigenen Server (Stand 2026-12-07)

Laufender Eintrag, wird pro Lieferung nachgeführt. **Aktueller Stand und Korrekturen älterer Aussagen: Abschnitte "Stand 2026-12-07" und "Stand 2026-12-19" am Ende; er geht den Abschnitten L4, L6, L10 und "Einrichtungslink" vor, wo sie sich widersprechen.** Grundlage: Login-Design
`docs/superpowers/specs/2026-12-02-klacks-distill-internet-login-design.md` (Owner-Entscheide F1–F13) und Umzugsplan
`docs/superpowers/plans/2026-12-04-klacks-distill-server-move.md` (Owner-Entscheide U-1..U-7, alle Empfehlungen angenommen).

## Server

- Hetzner CPX (4 vCPU AMD, 8 GB, 160 GB), Helsinki, Ubuntu 26.04, `5.222.34.170`, Hostname `distill.klacks-software.ch`
  (DNS bei Hostpoint, A + AAAA; die Zone hat einen Wildcard `*.klacks-software.ch` auf Klacks-Prod, der eigene Eintrag geht vor).
- SSH nur mit Schlüssel, UFW 22/80/443 (443/udp zu), fail2ban, unattended-upgrades ohne Auto-Reboot. **Kein Docker**
  (Owner-Entscheid 2026-12-05: native Installation, Docker deaktiviert).
- Backups ohne Storage Box (Owner): nächtlicher verschlüsselter `pg_dump` auf dem Server (14 Tage), der PC des Owners holt täglich.
- Sprache gemessen (nativ): Erkennung 0,58 s für 7,4 s Audio (erster Lauf 2,3 s), Vorlesen eines Satzes ~1,7–1,9 s, Stt ~1,45 GiB RAM.

## Lieferungen

| Lieferung | Stand |
|---|---|
| L1 Internet-Modus + Startprüfung | Distill `c3b50c56` (auf main) |
| L2 Server-Sitzung | Distill `4b77f1e8` (auf main) |
| L3 Bremse + Protokoll | Distill `2153b0f6` (auf main) |
| L4 TOTP/Recovery | Distill `38a37867` (auf main) |
| MCP-Kachel vereinfacht (S9 vorgezogen, Owner) | Distill `f08f19f3` (auf main) |
| L5 Betrieb (nativ) | Distill `ac540a25` (auf main) |
| L6 Passkeys | Distill `42563286` (auf main) |
| Setup-Wahl zweiter Faktor (Passkey oder App) | Distill `43df7a5f` (auf main, 2026-12-07 deployt, Server geleert und neu installiert) |
| Erster-Schritt-Führung der Begrüssung | Distill `f4ec6f03` (auf main, mit der Neuinstallation 2026-12-07 deployt) |
| L7 Gate | offen (Owner) |

## L1 (Distill `0bb0a8b7`..`c3b50c56`)

- `Distill:Deployment:Mode = Local | Internet` (Standard Local, lokal unverändert), `PublicOrigin` (nur https + DNS-Name mit Punkt, kein
  `localhost`), `TrustedProxyNetwork` (nur RFC1918/ULA, IPv4 ≥ /16, IPv6 ≥ /64; empfohlen eigenes /24-Docker-Netz nur für Caddy + Api;
  Loopback-Proxy nicht unterstützt).
- Internet-Modus: `AllowedHosts` = öffentlicher Host, Forwarded Headers nur vom Proxy-Netz, `ForwardLimit = 1` (Proxy muss
  `X-Forwarded-For` überschreiben), HSTS 1 Jahr, Session-Cookie immer `Secure`, Schreibzugriffe mit fremdem `Origin` → 403.
- Start fail closed (`InternetModeStartupCheck`). Startwarnung: Internet-Modus nicht öffentlich vor L2–L4/L7.
- Einrichtungscode für die Ersteinrichtung (80 Bit, Log + Datei 0600). **Abweichung vom Design §8: keine Rotation**; nach 6 Fehlversuchen
  15 min global gesperrt (429), ein Neustart hebt die Sperre auf. Ui-Feld auf der Einrichtungsseite. `setup-code.txt` nicht ins Backup.
- **MCP im Internet-Modus hart aus** (404 für `/mcp`, Token-Verwaltung verweigert), bis OAuth (MCP-Design M3) gebaut ist. Alte lokale
  MCP-Tokens bleiben in der DB und müssen bei M3 widerrufen werden; der Datenumzug nimmt `mcp_setting`/`mcp_access_token` nicht mit.
  Folge: Claude Code erreicht Distill nach dem Umzug erst mit M3.
- Reviews: Security 0 🔴 (Nach-Review 0 🔴), Architektur 0 🔴. Volltest auf dem CI-Runner: 10 652 grün, 2 rot wie auf dem Stand davor
  (Runner läuft als root: Schreibschutz-Test, ein 413-Test).

## L2 (Distill bis `4b77f1e8`)

- Tabelle `owner_session` (Migration `20261204233003_OwnerSessions`): nur SHA-256 eines 32-Byte-Tokens, Leerlauf 48 h, absolut 7 Tage
  (F1), Frische 15 min, Schreibbremse 60 s, höchstens 10 Sitzungen (die am längsten unbenutzte wird beendet), Aufräumen alle 6 h,
  Aufbewahrung 30 Tage. `owner_account.security_stamp` entfällt: **jede bestehende Instanz verlangt nach dem Update einmal neu anmelden.**
- Cookie trägt nur `distill:sid`; Internet-Modus `__Host-distill_session`. Geräteliste aus festem Vokabular (kein roher User-Agent),
  `GET/DELETE /api/session/devices`, `DELETE …/{id}`; Ui-Kachel „Angemeldete Geräte“ im Profil.
- Abmelden gilt nur für dieses Gerät; Passwortwechsel beendet alle anderen Sitzungen (eigene bleibt, kein neuer Cookie); erneute
  Anmeldung mit gültigem Cookie ersetzt dessen Sitzung. Smoke-Skripte melden sich im `finally` ab.
- Frische-Policy `DistillFreshSignIn` gebaut, aber noch auf keiner Route (kommt mit Step-up L4/L6; Liste in `docs/api.md`).
- Testfalle: alle Fixtures teilen einen Owner; die 10er-Grenze verdrängte Clients anderer Fixtures → `TestDatabase.EndSessionsAsync()`.
- Reviews: Security 0 🔴/0 🟡, Architektur 0 🔴; Volltest Runner grün bis auf die 2 Runner-Fälle. Ein Runner-Lauf hing einmal
  (Ursache ungeklärt, Wiederholung mit `--blame-hang-timeout` lief sauber durch).

## L3 (Distill bis `2153b0f6`)

- Migration `20261205015135_SignInThrottleAndLog`: Tabellen `auth_throttle` (dauerhafte Bremse, übersteht Neustart) und
  `sign_in_event` (Anmeldeprotokoll, geschlossenes Vokabular, volle IP, 180 Tage). Aufräumdienst `SignInSecuritySweeper`.
- Zähler: Passwort pro Adresse (IPv6 als /64) und global; Passwortwechsel eigener Zähler pro Sitzung (5 in 15 min), damit eine
  Sperre von aussen den Wechsel nie blockiert. Gezählt wird vor der Passwortprüfung unter Tabellensperre; Versuche während einer
  Sperre werden weder gezählt noch protokolliert.
- **Eskalation (15 min, verdoppelt bis 24 h) nur im Internet-Modus; lokal fest 15 min** (Entscheid der Nacht 2026-12-05: lokal
  kein Sicherheitsgewinn, nur Aussperr-Risiko). Zähler werden erst nach erfolgreich geöffneter Sitzung gelöscht.
- `reset-password.ps1` hebt alle Sperren auf (protokolliert als `SignInReset`); keine Route zum Aufheben bis L6.
- `GET /api/session/events` + Ui-Kachel „Anmeldungen“ im Profil.
- Offen/bekannt: eine einzelne Adresse kann im Internet-Modus `pw:global` in ~15 min sperren (Restrisiko R6 → Passkey L6 und
  Gate L7 tragend); kein Rate-Limiter (`UseRateLimiter` ohne `AddRateLimiter`) → Flood bindet DB-Verbindungen, Lösung in L5
  (Caddy `rate_limit` oder ASP.NET-Limiter). L4: Recovery bekommt eigenen `rc:ip:`, `rc:global` zählt nur bei richtigem
  Passwort und falschem Code.
- Nebenfund: `AssistantTurnServiceTests` hing auf dem Runner reproduzierbar (Lost-Wakeup: `NextTimerCreated()` nach dem Start
  abonniert) → behoben, Regel: immer vor der Aktion abonnieren.
- Reviews: Security 0 🔴 (Nach-Review 0 🔴/0 🟡), Architektur 0 🔴; Volltest Runner 10 746 grün, 2 Runner-Fälle.

## L4 (Distill bis `38a37867`)

- Migration `20261205082421_TotpAndRecoveryCodes`. TOTP nach RFC 6238 (SHA-1, 6 Stellen, 30 s, ±1, Wiederverwendung gesperrt),
  Geheimnis verschlüsselt; Wiederherstellungscodes nur als Hash, einmalig. Login ist ein Request `{ password, totpCode }` (kein
  Zwischenzustand); fehlender Code im Internet-Modus 400, jede falsche Kombination 401.
- **Internet-Modus startet nicht, wenn ein bestehender Owner weder TOTP noch Passkey hat** (seit 2026-12-07; vorher: kein TOTP = kein
  Start); Abschalten von TOTP nur lokal. Internet-Setup richtet den zweiten Faktor im selben Durchgang ein (anonyme Route
  `setup/authenticator` hinter dem Setup-Code). **Überholt seit 2026-12-07:** die App ist im Internet-Modus nicht mehr zwingend, der Owner
  wählt Passkey oder App (s. "Stand 2026-12-07").
- Recovery-Zähler eigen (`rc:ip:`, `rc:global` nur bei richtigem Passwort + falschem Code), Code wird immer geprüft (Timing).
- **Owner-Entscheide der Nacht (Claude):** Authenticator ersetzen und neue Wiederherstellungscodes verlangen einen aktuellen Code,
  ausser die Sitzung wurde per Wiederherstellungscode geöffnet (Regel `CurrentCodeRule`); nach Bestätigung des neuen Authenticators
  gilt die Sitzung als `PasswordTotp`.
- Frische-Policy jetzt aktiv (403 + Header `X-Distill-Fresh-Sign-In`, Ui-Interceptor + Step-up-Dialog; Einmalcodes werden nach
  Step-up nie wiederholt). Gemeinsamer Prüfdienst `StepUpCodeCheck`.
- Offen für L5: Reset-Weg unter Linux/Docker (heute nur `reset-password.ps1` unter Windows); Rate-Limiter gegen PBKDF2-CPU-Flood.
- Reviews: Security 0 🔴 (drei Runden), Architektur 0 🔴; Runner: .NET 10 833 grün + 2 Runner-Fälle, Ui 326/326 Dateien.

## MCP-Kachel (Distill `f08f19f3`)

- Owner wollte sie einfacher: oben ein Satz „jedes Werkzeug, das MCP spricht, mit Adresse + Schlüssel, nur lesen“ (gilt auch für
  andere/künftige KIs), Adresse mit Kopierknopf, ein Satz „ChatGPT/claude.ai folgen mit dem Server“, Anleitungen Claude Code/Desktop
  zugeklappt (Sicherheitshinweise darin). Internet-Modus zeigt nur „folgt später“.
- Seit 2026-12-19 (Distill `c8d19d99`) heisst der „Schlüssel“ Token und die Verwaltung ist die Token-Karte aus CogiArt.Common
  (siehe Abschnitt L5 „MCP“).

## L5 Betrieb, native Installation (Distill bis `ac540a25`)

- **Entscheid Owner: kein Docker.** apt: Caddy 2.11, PostgreSQL 19 (PGDG), aspnetcore-runtime 10, age. systemd-Dienste
  `distill-api` (127.0.0.1:5080) und `distill-stt` (127.0.0.1:5095, Klacks.Stt per Commit gepinnt in `deploy/stt-commit`),
  Caddy allein auf 80/443. PostgreSQL nur über Unix-Socket (`listen_addresses=''`). Units mit `SystemCallFilter=@system-service`,
  `ProtectProc=invisible`. Caddy-Admin nur über Unix-Socket (0600), Timeouts Header 10 s / Body 60 s / Leerlauf 2 min.
- Allowlist `/etc/caddy/distill-allowlist.caddy` (bis zur Freigabe leer = alles 403); öffentlich erst nach L6 + Gate L7.
- Ablauf: `deploy.ps1` baut auf dem Hostinger-Runner (`build-release.sh`, `npm ci --ignore-scripts`), holt den Tarball über den PC
  (Name per Regex + Commit-Zeile geprüft) und installiert per `install-release.sh` nach `releases/` mit `current`-Symlink; Rollback auf
  die letzten 3. Ersteinrichtung `server-setup.sh`; Anleitung `docs/deployment.md`.
- **Fallen beim Deploy (2026-12-16):** (1) Aus Git Bash findet `deploy.ps1` auf PC 1 zuerst den Bash-Wrapper `~/bin/gh`; der Download von
  `distill-sm` macht dann still nichts und das Skript bricht erst bei `Get-FileHash` ab. Abhilfe: `C:/Program Files/GitHub CLI` vorne in den
  `PATH`. Auf dem Server ändert so ein Abbruch nichts. (2) Geänderte systemd-Units installiert der Deploy nicht: von Hand kopieren, dann
  `systemctl daemon-reload`. (3) Prüfung danach: über Caddy antwortet jede nicht freigegebene Adresse mit 403, auch der Server selbst; die App
  über den Unix-Socket `/run/distill/api.sock` mit dem echten Host-Namen abfragen (ohne ihn kommt 400).
- App-Teil: Bremse `SessionRateLimitSetup` (30/min pro IP bzw. IPv6 /64 auf Setup, Login, Passwort, Step-up; nur Internet-Modus);
  Loopback-Proxy vertraut (127.0.0.1/::1, nur wenn alle Listener Loopback sind); Schlüsselbund mit Zertifikat geschützt
  (`KeyRingProtectionCheck`, fail closed); Stt-Schlüssel (`LocalSttApiKeyHandler`); Reset unter Linux `distill-reset-owner`
  (`--reset-owner [--confirm]`, ein SQL an einer Stelle, Guard-Test).
- Backup: nächtlich `pg_dump` + Schlüsselbund, beide age-verschlüsselt, 14 Tage. Abruf nur über Benutzer `distill-fetch`
  (`restrict,command=`, Befehle `newest`/`dump`/`keyring`), `fetch-backup.ps1` auf dem PC (geplante Aufgabe noch vom Owner).
- **Owner offen:** IPv4/IPv6 für die Allowlist; Backup-Identity, Zertifikat und DB-Passwort in den Passwortmanager, danach Identity
  auf dem Server `shred -u`; geplante Aufgabe für den Abruf.
- **Unix-Socket (Distill bis `e19511d1`, vor Gate L7 erledigt):** Api lauscht im Internet-Modus nur auf `/run/distill/api.sock`
  (0660, Gruppe `distill-proxy` = Caddy), kein TCP-Port. Forwarded Headers nur für Verbindungen ohne IP (= der Socket), ein Hop;
  Entscheid einmal beim Start (`DeploymentProxyTrust`). Startprüfung fail closed: nur Sockets ohne `TrustedProxyNetwork` oder nur TCP
  mit privatem Netz; Loopback-Netz und gemischt verboten. Rollback auf Releases davor braucht die alten Dateien
  (`/root/distill-uds-backup-20261205/`, `docs/deployment.md`). Runner 10 940 grün + 2, Ui 330/330.
- Reviews: Security 0 🔴/0 🟡 (zwei Runden), Architektur 0 🔴; Runner 10 875 grün + 2 Runner-Fälle, gezielt nach Rebase 959/959.
  Bekannte Grenze: der Build-Runner ist Vertrauensgrenze (Prüfsumme und Commit-Zeile kommen auch von ihm).

## L6 Passkeys (Distill bis `42563286`)

- Fido2 4.3.3 (MIT, bringt NSec/libsodium mit), eigene Anbindung ohne `Fido2.AspNet`. RP-ID = Host von `PublicOrigin`, Origin genau
  diese. Tabelle `owner_passkey` (höchstens 20), Spalte `owner_session.passkey_verified_utc`. **Nur im Internet-Modus.**
- Anmeldung ohne Benutzername; Zeremonie 5 min, einmalig, Cookie `__Host-distill_webauthn`, an Zweck und Sitzung gebunden
  (`IPasskeyCeremonyStore.TakeFor`, falscher Zweck verbrennt sie fail-closed). Kontingente getrennt: 1024 anonym, 64 pro Sitzung.
  userVerification required (Fido2 lehnt UP ohne UV ab, Test), `sign_count` muss wachsen (0→0 erlaubt).
- Eigene Bremse `pk:ip:`; eine Passwortsperre schliesst den Passkey-Weg nie. Rate-Limit auf allen Passkey-Routen.
- Step-up per Passkey; `DELETE api/session/locks` hebt alle Sperren auf, nur mit Policy `DistillFreshPasskey` (403 + Header
  `X-Distill-Fresh-Sign-In: passkey`). Die Recovery-Sitzung selbst bekommt 409.
- **Entscheid der Nacht (Claude):** Eine Recovery-Sitzung darf einen Passkey anlegen. Passwort + Wiederherstellungscode = voller
  Zugang (wie der Authenticator-Ersatz in L4); eine Sperre wäre nur ein Umweg und behindert den Owner bei verlorenem Telefon. Schutz:
  beides geheim halten, Protokoll, Meldung mit L10. So in `Passkeys.md` und `docs/api.md`.
- Entfernen eines Passkeys beendet alle anderen Sitzungen und nullt den Passkey-Beweis der behaltenen; Umbenennen ohne Step-up.
  Reset löscht Passkeys (Kaskade).
- Ui: «Mit Passkey anmelden», Profil-Kachel, Passkey im Step-up-Dialog (der früher überspringbare Setup-Schritt ist seit 2026-12-07 die Wahl des zweiten Faktors, s. "Stand 2026-12-07"); `navigator.credentials`
  nur in `infrastructure/webauthn/`.
- Reviews: Security 0 🔴 (Nach-Review 0 🟡), Architektur 0 🔴; Runner 10 920 grün + 2 Runner-Fälle, Ui 330/330.
  **Nur mit Software-Authenticator getestet**; Gerätetest Laptop + Telefon ist Teil von L7.

## L10 Sicherheitsmeldungen (Distill bis `9ba058d7`, auf main, deployt 2026-12-06)

- Neue Art `Security` (4) in `owner_notification_event`; Quelle ist das Anmeldeprotokoll `sign_in_event`, gelesen alle 60 s
  (erfasst auch den `SignInReset`, den das Reset-Skript direkt in die DB schreibt). Nur die letzten 6 h; Meldung kommt bis ~1 min später.
- Auslöser: jede erfolgreiche Anmeldung, Setup, Passwortwechsel, überall abmelden, Reset, TOTP an/aus, neue Wiederherstellungscodes,
  Passkey neu/entfernt, Sperren aufgehoben, Sperre Passwort- bzw. Recovery-Weg, Empfänger ersetzt/entfernt (Arten 20/21).
  Nicht: Fehlversuche, StepUp, Sperre einer Adresse/Sitzung. Text fest je Art in 4 Sprachen, ohne Parse-Mode; IP nur wenn sie als IP parst.
- Flutgrenzen pro Stunde, in Nachrichten gezählt (verschiedene Claim-Zeiten, auf Mikrosekunden gekürzt) aus dem Verlauf: 5 Änderungen,
  2 Sperren, 20 Empfängerwechsel (Schlüssel `security:change:`, `security:lock:`, `security:recipient:`); die letzte erlaubte fasst zusammen.
- **Empfängerwechsel (Review-🔴):** Vor `PUT settings` mit neuem/leerem Token, `DELETE recipient`, `pairing/confirm` über einen
  gespeicherten Chat und (lokal) vor dem Ausschalten geht zuerst die Wechsel-Meldung als eigene Nachricht an den alten Empfänger,
  dann alle offenen Warnungen als eine Nachricht; ausserhalb Stundenbudget und Fälligkeit, 30-s-Budget, ein Retry (Flood-Wait <= 5 s).
  **Bewusst fail-open:** ein kaputter Bot muss ersetzbar bleiben; Log-Warnung, Alarme bleiben offen.
- Ohne Empfänger wird nichts verworfen: Alarme bleiben offen (älter als 6 h als Zusammenfassung), aufgelöst erst nach 180 Tagen.
  Abbruch während des Sendens gibt den Claim frei (lieber doppelt als verloren). Eigener Dienstschritt mit eigenem Zeitbudget.
- Internet-Modus: der Schalter kann Sicherheitsmeldungen nicht stummschalten; lokal schon. Nie in Glocke, Klacksy oder Begrüssung.
- Reviews: Security 4 Runden (zuletzt 0 🔴), Architektur 0 🔴. Der lokale Hänger des kombinierten Laufs lag nicht am Code (Runner
  ohne Hänger, 11 030 grün + 2 bekannte); vermutlich geteilte Test-DB auf 5434.
- **Server-Stand 2026-12-06 (überholt: am 2026-12-07 wurde Distill vom Server entfernt, s. "Stand 2026-12-07"):** Release `distill-20261205-204829-9ba058d7db` (= L10), Dienste aktiv, IPv4/IPv6 von aussen 403,
  Migrationen `SecurityAlertKind` + `NotificationRecipientAlerts` im Verlauf, Pre-Deploy-Dump geschrieben. main ist weiter
  (`29ffd32b`, `ee03de1f`, `5a1ebbb8`: Guard-Fixes, Login-Links zu Impressum/Datenschutz), diese sind NICHT deployt.
  `/root/distill-deploy` (veraltete Kopie, ohne Verweise) entfernt.
- **Allowlist seit 2026-12-06 (Owner-Freigabe):** nur die Adressen des Owner-PCs (eine IPv4 /32 + ein IPv6 /64), Sicherung der leeren
  Datei unter `/root/distill-allowlist.caddy.bak-20261206`. Die eigene öffentliche Adresse ermittelt man ohne fremden Dienst über
  `ssh -4/-6 … 'echo ${SSH_CLIENT%% *}'` zum Distill-Server (für `-6` per Hostname `-o HostKeyAlias=<IPv4>`, sonst Host-Key-Fehler).

## Gesamt-Security-Review 2026-12-06 (über main `5a1ebbb8`, Querwirkungen L1–L10)

- 0 🔴, 4 🟡 (alle im Code belegt), Fixes laufen im Branch `fix/security-crosscut-2026-12-06` (Owner: alle vier beheben):
  1. Passwort + Recovery-Code = Übernahme (eigener Passkey, fremde entfernen, Passwort/TOTP ersetzen; `MayLiftLocks` umgehbar über
     neuen Passkey). L10-Flutgrenze (5/h) lässt den Owner das Rennen verlieren. Owner-Entscheid: Recovery-Sitzung darf nur
     hinzufügen; Destruktives erst nach angekündigter Wartezeit, abbrechbar mit einem vorher existierenden Passkey.
     Recovery-Codes nie im selben Passwortmanager wie das Passwort (F13-Empfehlung war falsch).
  2. Recovery-Sperre als anonymes Passwort-Orakel (`rc:global` zählt nur richtige Passwörter, 429 vor der Passwortprüfung).
  3. Passkey-Ceremony-Store (1024, verdrängt den ältesten) per IPv6-/56-Flut leerbar → Widerspruch zu "Passkey nie sperrbar".
  4. Reset/überall abmelden lassen Empfänger, `link_base_url` und LLM-Base-URL stehen (Exfiltration; LLM-URL ohne Step-up/Meldung).
- Sauber belegt: Reset-Kaskade, WebAuthn (RP-ID, ein Origin, UV, Zähler), CSRF (SameSite=Strict + Header + Sec-Fetch-Site),
  Session-Fixation, CSP/HSTS, Forwarded-Header nur über den Unix-Socket. Volltext: `.claude/agent-memory/security-reviewer/distill-crosscut-review-2026-12-06.md`.
- Hinweise für Gate L7: gekoppelter Empfänger + Testnachricht in die Checkliste; vor einem Reset im offenen Betrieb Allowlist wieder aktivieren.
- Umsetzung auf main (`f3863f1f`, deployt 2026-12-06 17:55 UTC) + Nachzug `2b7d7f79` (auf main, noch nicht deployt):
  - Recovery-Sitzung (`owner_session.recovery_restricted`) darf nur hinzufügen. Löschen/Ersetzen (Quellkonten, KI-Anbieter/Modelle,
    MCP-Tokens, Verlauf, Profilbild, Mastodon/Slack-Token, Neuverbinden bestehender Konten bei Microsoft/Telegram/Discourse/Misskey/
    Linked Device, Erhöhen des Token-Budgets auch per Assistent) → Policy `DistillUnrestrictedSession` (403 + `X-Distill-Restricted`).
    Guard `UnrestrictedRouteGuardTests` zwingt jede Schreibroute in "gesperrt" oder eine begründete Liste; Hinzugefügtes überlebt
    einen Abbruch, der Owner löscht es selbst.
  - Passwort/Passkey/TOTP-Änderungen aus einer Recovery-Sitzung: 202-Ankündigung, 48 h Wartezeit, Erinnerungen nach 24 h und 2 h vor
    Ablauf (Gruppe `announce`). Abbruch mit altem Passkey oder anonym mit App-Code (`POST api/session/pending-changes/cancel`,
    Zähler `cx:ip`, IPv6 nach /48, bewusst kein globaler Sperrzähler). Recovery-Login verdrängt nur Recovery-Sitzungen.
  - Re-Reviews: `distill-crosscut-rereview-2026-12-06.md` (0 🔴), `distill-followup-review-2026-12-06.md` (0 🔴, 0 🟡).
  - Bekannte Restpunkte (🟢): Owner ohne TOTP und Passkey bleibt über `pw:global` bis 24 h aussperrbar; Cancel/Finish der
    Telegram/Discourse/Misskey-Abläufe ungesperrt (nur mit Vorgangs-GUID); `settings/polling`, `speech/settings`, `profile/picture` offen.
- Lehre Runner: die Test-DB `distill_test` teilen alle Slots; nie droppen (ein Drop riss den Volltest eines anderen Slots um).

## Einrichtungslink statt Einrichtungscode (Owner-Entscheid 2026-12-06)

- Der Owner scheiterte beim ersten echten Setup am Feld "Einrichtungscode" (Hinweis "Server-Log / setup-code.txt" unverständlich).
  Zielbild: Nutzer installiert selbst. Lösung: Link `<PublicOrigin>/setup#code=…` am Ende der Installation (`install-release.sh` →
  `distill-setup-link`), Ui übernimmt den Code aus dem Fragment und entfernt ihn; Code nicht mehr im Journal.
  Spec `docs/superpowers/specs/2026-12-06-klacks-distill-setup-link-design.md`; auf main seit `ab348e66`, deployt 2026-12-06.
  Ein Neustart ohne Konto erzeugt einen neuen Code: nicht deployen, während der Owner mit einem Link einrichtet.
- E-Mail-Bestätigung verworfen: eine auf der Seite getippte Adresse schützt nichts; Distill hat keinen Mailversand; Postfach-Übernahme
  = Distill-Übernahme. Passt erst zu einem gehosteten Distill.
- Owner-Setup auf dem Server bewusst aufgeschoben: der Owner testet die neue Einrichtung als "unbedarfter Nutzer". (Am 2026-12-07
  nachgeholt und danach wieder verworfen, s. "Stand 2026-12-07".)

## Erkenntnisse für die nächsten Lieferungen

- WhatsApp/Signal-Helfer sind Kindprozesse der Api (stdin/stdout): sie gehören ins Api-Release, kein eigener Dienst.
- Lieferung 5 (Telegram-Meldungen) ist gebaut; L10 hängt die Art `Security` daran (eigener Dispatch-Schritt, ausserhalb `FollowsSchedule`).
- Healthchecks hinter dem Host-Filter brauchen den öffentlichen `Host`-Header (sonst 400).

## Stand 2026-12-07

### Einrichtung im Internet-Modus: zweiter Faktor nach Wahl (Distill `43df7a5f`)

- Nach dem Passwort wählt der Owner den zweiten Faktor: **Passkey (empfohlen) oder Authenticator-App**. **Genau einer** ist Pflicht, der
  andere lässt sich später im Profil ergänzen; Wiederherstellungscodes gibt es immer. Ohne Passkey-Unterstützung im Browser wird nur die
  App angeboten. Das ersetzt die frühere Aussage "App zwingend im Internet-Modus" (L4) und den "überspringbaren" Passkey-Schritt (L6).
- Neue anonyme Route `POST /api/session/setup/passkey/options` (prüft den Einrichtungscode). `POST /api/session/setup` nimmt entweder
  `passkeyLabel` + `passkeyCredential` oder `enrolmentId` + `totpCode`.
- Setup-Zeremonie: ein einziger Speicherplatz im Arbeitsspeicher, die Id steht im HttpOnly-Cookie `__Host-distill_webauthn` (SHA-256,
  `FixedTimeEquals`).
- Reihenfolge im Handler: Owner existiert schon → genau ein Faktor → Einrichtungscode → Bezeichnung → Passkey-Registrierung → **eine
  Transaktion** (Owner, Passkey, Wiederherstellungscodes). Eine ungültige Bezeichnung zählt nie als falscher Einrichtungscode.
- Startprüfung (`InternetModeOwnerStartup`): ein bestehender Owner braucht TOTP **oder** einen Passkey, sonst startet der Internet-Modus nicht.
- Erklärung zum Passkey in 4 Sprachen im Setup und im Profil. Windows-OpenSSH-Schlüsselrechte (Fehler "UNPROTECTED PRIVATE KEY FILE"):
  `icacls <key> /inheritance:r /grant:r "%USERNAME%:R"` (PowerShell: `"$($env:USERNAME):R"`), in `docs/deployment.md`.

### Owner nur mit Passkey (ohne App)

- Das Passwort allein genügt nie. Passwort + Wiederherstellungscode öffnet eine eingeschränkte Sitzung (`recovery_restricted`).
  Step-up nur per Passkey. Wiederherstellungscodes erneuern geht ohne App. Der **letzte vertrauenswürdige Passkey ist nicht entfernbar**
  (409, Zeilensperre), solange keine App verbunden ist.
- Die 48-h-Ankündigung (Recovery-Sitzung) bricht ab, wer sich mit einem **bestehenden Passkey** anmeldet. Der anonyme Abbruch auf der
  Anmeldeseite braucht einen **App-Code** (für Owner ohne App: 409); **ein Wiederherstellungscode bricht nie ab.**
- **Folge:** Ein Passkey-Owner, der sein Gerät verliert, kann eine fremde Ankündigung nicht abbrechen. Deshalb früh einen zweiten Passkey
  oder die App ergänzen (Hinweis im Wissenshappen "Passkeys").

### Erster Start: Begrüssung führt zum ersten Schritt (`f4ec6f03`)

- `StartGreetingFacts.FirstStep` = `ConnectAi` (noch kein Standardmodell gewählt) oder `ConnectSource` (noch keine Quelle verbunden),
  sonst `None`. Der Text kommt aus einer Vorlage, **kein Modell**.
- Die Begrüssungsblase fragt "Soll ich dich dorthin führen?" mit den Knöpfen "Ja, zeig es mir" / "Später". "Ja" öffnet die Einstellungen
  bei `#ai` bzw. `#accounts`, hebt die Karte ~3 s hervor (respektiert reduzierte Bewegung) und fokussiert den Hinzufügen-Knopf (Rückfall:
  der Abschnitt). Ausgelöst über den `FirstStepGuideService`, **nicht über die URL**: reine Fragment-Links heben nichts hervor.

### Security-Review 2026-12-07

- 0 kritisch/hoch. Mittel (schon vorher vorhanden): die globale Einrichtungscode-Bremse (6 falsche Codes sperren für alle 15 min) ist ein
  DoS-Hebel; gemildert durch die Caddy-IP-Allowlist.
- Nicht umgesetzt: eine Frische-Policy (frischer Passkey) für das Erneuern der Wiederherstellungscodes und das Hinzufügen der App bei
  Owner nur mit Passkey.

### Server-Stand und Entscheid 2026-12-07

- `43df7a5f` wurde am 2026-12-07 deployt, der Owner richtete damit ein. Danach (Owner-Entscheid 2026-12-07) wurde Distill auf
  `5.222.34.170` **vollständig entfernt, auch die Backups**, für eine frische Installation und neue Einrichtung. Bleiben: Härtung, UFW,
  PostgreSQL-Cluster.
- Neuinstallation am 2026-12-07 (andere Session): Release `distill-20261207-143451-a81faa38ce` (Distill main `a81faa38`, enthält
  `f4ec6f03`, den Signal-Helfer `f6b10c77` und `*.md eol=lf` `c98ad10d`), `server-setup.sh` auf diesem Stand gelaufen, Allowlist
  wiederhergestellt, alle Dienste aktiv, Einrichtung offen (Link nur per `distill-setup-link` im eigenen Fenster des Owners).

## Stand 2026-12-19 (Deploy, Caddy-Websites)

- **Deploy 2026-12-19:** Release `distill-20261218-120220-3cec6cd101` (Distill-Commit `3cec6cd1`, CogiArt.Common `2384c72`, Stt 1.2.0 auf dem
  Server) ist auf dem Server. Neue Migrationen im Verlauf: `VaultDeviceExtensionVersion` (20261216210024) und `QwenTokenPlanPreset`
  (20261218073000). Das Pre-Deploy-Backup schreibt das Installationsskript selbst nach `/srv/distill/backups` (`distill-backup pre-deploy`,
  age-verschlüsselt, siehe "L5").
- **`deploy.ps1` aus PowerShell starten, nicht aus Git Bash** (der Bash-Wrapper `gh` bricht den Helfer-Download, vgl. "Fallen beim Deploy"
  in L5).
- **Kein GitHub-CI für den App-Code:** `Klacks.Distill` hat nur Workflows für Erweiterung und Helfer (`extension-ci`, `extension-amo-sign`,
  `helpers-ci`, `helpers-bump-report`) sowie Windows-Bundle, Plugin- und Sprachmodul-Signierung; Api und Ui werden lokal und auf dem
  Hostinger-Runner getestet (`deploy.ps1` baut dort), nicht in GitHub Actions.
- **Caddy:** `deploy/Caddyfile` endet seit Distill `8901027f` mit `import /etc/caddy/sites/*.caddy` (ein Glob ohne Treffer ist erlaubt).
  Der Server liefert damit zusätzlich statische Websites aus `/srv/websites`: `distill.cogiart.com` und `pennino.cogiart.com`, die
  Blöcke stehen in `/etc/caddy/sites/cogiart.caddy` (Details: Eintrag `klacks-distill-website-2026-12-15.md`). `server-setup.sh` schreibt
  `/etc/caddy/Caddyfile` aus `deploy/Caddyfile` und muss die Import-Zeile behalten; ein reiner Deploy ersetzt die Caddyfile nicht (wie bei
  den systemd-Units, vgl. L5). Das Commit `8901027f` kam nach dem Release `3cec6cd1`.
- **Atrium:** Der Server ist der erste Umzugskandidat auf Atrium (PostgreSQL, Stt und Backup gemeinsam für Distill, Pennino, Regista);
  Pennino-Servermodus läuft danach auf demselben Server (Owner 2026-12-19). Siehe `atrium/atrium-overview-2026-12-18.md`.
- **MCP:** Distill nutzt seit Distill `c8d19d99`/`1b1a8ff4` (main, 2026-12-19, noch nicht deployt) das MCP aus CogiArt.Common
  (Pin `7e96bb5`): Bibliothek mappt `/mcp`, hält die Tokens (Präfix `distill_mcp_`, Bereiche „Platzhalter“/„Echte Daten“, der zweite
  nur mit ausdrücklicher Bestätigung) und zeigt die Token-Karte wie Pennino. Distill behält Hauptschalter (`PUT /api/mcp-access`,
  frische Anmeldung), Skill-Werkzeuge (nur lesende), Ressourcen, Maskierung, Aufruf-Protokoll (30 Tage) und Internet-Modus-Sperre.
  Migration `20261219105937_LibraryMcpTokens` übernimmt bestehende Tokens (gültige bleiben gültig, Test
  `McpLibraryTokenMigrationTests`); vor dem Deploy DB sichern. Abweichungen zur Bibliothek: `docs/klacks-divergences.md` in Distill.

## Stand 2026-12-19 abends (MCP auf CogiArt.Common, Sicherungs-Abholung)

- **MCP-Umstellung deployt:** Distill main `1b1a8ff4` (CogiArt.Common `7e96bb5`), Release `distill-20261219-143037-1b1a8ff47b`, neue Migration
  `20261219105937_LibraryMcpTokens` (baut die Token-Tabelle an Ort und Stelle um; bestehende Tokens laufen weiter, belegt durch
  `McpLibraryTokenMigrationTests`). Im Internet-Modus antwortet `/mcp` weiter mit 404 (bewusst, bis es den OAuth-Login gibt), ein 401 ist
  dort also nicht zu erwarten. Der Hauptschalter liegt jetzt unter `PUT api/mcp-access`. Aus "Schlüssel" wird "Token", Ergebnisse sind
  als fremde Daten gerahmt, das Aufrufprotokoll wird nach 30 Tagen gelöscht. Regista muss die Distill-Werkzeuge einmal neu freigeben.
- **Nächtliche Sicherungen laufen** (`distill-backup.timer`, täglich 02:30 UTC, seit 2026-12-11 jede Nacht eine Datei, 14 Tage Aufbewahrung);
  das widerruft die vorsichtige Formulierung im Deploy-Bericht des Tages. Ort: nur `/srv/distill/backups` auf dem Server selbst.
- **Zweite Kopie:** Die Windows-Aufgabe "Distill backup fetch" (täglich 09:00, `deploy/fetch-backup.ps1`, Benutzer `distill-fetch`) ist seit
  2026-12-19 auf PC 1 eingerichtet und hat die neueste Sicherung verschlüsselt geholt (Ziel `%USERPROFILE%\Klacks.Distill.Backups`, 60 Tage).
  Läuft nur, wenn PC 1 läuft; eine zweite Kopie auf PC 2 ist offen.
