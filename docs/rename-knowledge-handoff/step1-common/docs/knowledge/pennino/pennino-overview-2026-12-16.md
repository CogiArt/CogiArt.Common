# Pennino: overview of the drafting secretary, the writing counterpart to Klacks.Distill (2026-12-16, state 2026-12-19 night, repo head `16ef542`)

Status (2026-12-19): **built and running locally on Windows**, service-ready (installer not built yet), public repo `HeribertG/Klacks.Pennino` (AGPL-3.0-only).
Design: `docs/superpowers/specs/2026-12-16-pennino-design.md`; analysis with E1–E14: `docs/superpowers/specs/2026-12-16-diktat-deep-analysis.md`;
course change of 2026-12-17 (free order) in the repo: `docs/design-free-order-2026-12-17.md`; state per slice: `docs/HANDOFF.md`;
HTTP and MCP contract: `docs/api.md`; MCP setup: `docs/mcp-setup.md`.
Working name "Pennino" (earlier "Sekretär", then "Diktat"). Trademark check before a public release. Risk: speech recognition may
hear "Pinocchio"; a 10-sentence STT test is still open.

## What is built (2026-12-18)

- **Server** .NET 10 + Angular 22 UI on `http://127.0.0.1:5090` (loopback only; the start refuses another address and a DB whose name
  does not start with `pennino`), owner sign-in from the CogiArt.Common Auth area since 2026-12-18 night (see "Sign-in and security"),
  header `X-Pennino-Request: 1` on writes, instance
  secret ping so the shell can tell the real server from a squatter on the port). Last counts read (earlier on 2026-12-18, before `92d975e`): 874 API tests, 40 UI spec files /
  313 specs green; the counts after the commits of the evening were not re-read for this entry. Version `0.1.0` (`<Version>` without commit hash). Not seen in a real browser or the shell for most UI slices (the owner's browser was in use); see "Untested".
- **Free order (owner 2026-12-17, replaces the fixed letter form):** one order in own words; one planning call to the model returns
  strict JSON (template from a server catalogue: letter, offer, note as Word; table as Excel; markdown file for tickets) or a
  follow-up question. Offer totals and the Excel total row (`SUM` formula plus cached value) are computed by the server, never by the
  model; model formulas are not accepted (formula-looking text stays text: a cell **or header** that starts with `=`, `+`, `-`, `@`,
  tab or CR, also after dropped control characters, gets Excel's quote prefix; headers stay bold). Sender, place, signature live in settings ("Meine
  Angaben") and never go to the model. Without a model the text is taken verbatim. Live-checked with DeepSeek.
- **Formats:** Word (Open XML SDK, built in code, OpenXmlValidator 0 errors, deterministic bytes), Markdown (`.md`, no PDF preview),
  **Excel (F4)** written with the same `DocumentFormat.OpenXml` (no ClosedXML): bold frozen header, filter, number formats, widths.
  **PowerPoint (F5)** with the same library (16:9, six layouts, notes, validator 0 errors).
  Preview = LibreOffice → PDF → pdf.js.
- **UI languages (2026-12-19, commit 2c331ec):** the interface is available in de, en, fr and it (before: de, en). Files `Klacks.Pennino.Ui/src/assets/i18n/{de,en,fr,it}.json` with 412 keys each; `CORE_LANGUAGES` (Ui) and `PenninoUiLanguages.All` (Api) list the four codes; CogiArt.Common already shipped its own fr/it texts. Address: French "vous", Italian "tu", German "du" (as in CogiArt.Common). The guard `i18n-catalogue.guard.spec.ts` demands the keys of German, the placeholders of English and sorted keys in every file. Terms chosen without a template: order = "demande" (fr) / "incarico" (it), draft = "bozza", template = "gabarit" (fr, to not clash with "modèle" for the AI model). "Alle Aufträge" in `help.workflow-1` stays German in every language (name of the tray menu in the shell, not checked). Not yet read by a native speaker. The language PUT test now refuses Spanish instead of French. To add a language: one file, one entry in each of the two lists, the guard does the rest.
- **Common pin 7e96bb5 (2026-12-20, Pennino ab743b5; Regista cfcc1e5):** joint move of Pennino and Regista from 1b3dc58 / 46753af to the CogiArt.Common main of that day (16 / 13 library commits: opt-in outbound address guard, MCP server app extensions, model-sync texts, hosting start check). No library file under Persistence, Migrations or entities changed, so no migration. Api 948 and Ui 382 tests stayed green after one adaptation: the exact allow-lists of `OutboundHttpGuardTests` (seven new `Core/Outbound/*` and `Llm/Clients/OutboundAddressGuard*` files as type namers, `McpClientCallSendHandler.cs` as caller) and of `NoSendCodeGuardTests` (`KcAddressRanges.cs` names McpClient in a comment). Pennino does not enable the address guard. Rule: after every pin move run both guards and extend the lists only after reading the new files.
- **Shared bar "Giano" (2026-12-20, Pennino f783625, Common pin b07fec9):** the bar `/bar` runs on `kc-bar` (role write, violet stripe, `kc-icon-mouth`), the panel on `kc-panel-frame`; the order input lost its bar layout. The shell signals (`bar-signal.constants.ts` = `bar_signal.rs`) and the Rust shell are unchanged. App writes into the field are announced with `adopt(text, origin)` (origin Typed, Dictated or Foreign from the event, never from the content). The field sits directly in `bar.component.html` (the frame finds it by content query), the paperclip is `app-bar-attachments`. `@fortawesome/fontawesome-svg-core` needs a mapping in `tsconfig.json` and `tsconfig.app.json`. A dictation that arrives while an order runs is discarded. Open, owner to try with a real shell: grip drag, fold, hold-to-talk, WebView2 beforeinput, the look in the 640x72 window; Escape while sending now only drops the recording phase of the frame, a file drag has no highlight yet; the circle `kc-bar-circle` is not used because the circle lives in the shell frontend (`frontend/circle.ts`), that needs a shell change.
- **Document languages (2026-12-18):** de, en, fr, it, one entry per language in `DocumentLanguageCatalog` (code and printed labels;
  guard test refuses a missing label). "Meine Angaben" has a new field **Country** (ISO alpha-2, default CH; existing profiles
  become CH). Date and number format = document language + the **sender's** profile country (fr + CH = fr-CH; CH and LI write
  amounts as `3'600.00` in every language). The document language follows the **recipient**, never the dictation language:
  language named in the order > recipient country with one language > the model's choice from the address in multilingual
  countries (Lugano = Italian) > profile default. An unsupported recipient language gives English and a note on the draft card
  (`languageFallback`). **Language mismatch note:** if the writing model ignores the language rule also on its last answer, Pennino
  keeps the model's language (an order never fails over the language) but no longer silently: the draft card says e.g. "German,
  although the language rule expected English" (`DraftFields.LanguageExpected`), and the log gets one warning with only the order
  id and the two language codes. Mail drafts are pending.
- **Distill placeholders (owner decision 2026-12-18, "option C"):** drafts written for the master agent app (Regista) may contain
  Distill pseudonymisation placeholders: `NAME`, `MAIL`, `TEL`, `URL`, `IBAN`, `AHV`, `REF` + `-dddd` (optional `-d`, possessive
  `s` after a name; one pattern `PlaceholderFormat`, taken from Distill's `PseudonymTokenShape`). The draft card warns and shows one
  input per open placeholder; the **owner types the real values**, and `POST api/drafts/{id}/placeholders` replaces them
  **deterministically, without any model** (one pass, values one line ≤ 200 chars, no control/bidi chars, Word body escaped,
  sheets/slides re-checked), rebuilds the files (same draft, new SHA-256) in one transaction. Values are never logged. Release and
  download ask once while placeholders remain. Every MCP draft view carries **`openPlaceholders`** (count of open ones), and the server
  instructions tell the tool. The former open question (a later model revision would send the filled draft with real values to the
  model, and `get_draft` would return it to the MCP tool) is **answered by "names last" (checked 2026-12-18, `92d975e` and `a22d241`)**,
  see the next bullet; it no longer holds as written.
- **Names last (lead decision 2026-12-18, the owner's option-C intent: real values go in last, just before the release).** (1) A draft
  remembers that the owner typed values for its placeholders (`draft.inserted_values`, migration `DraftInsertedValues`); the fill sets it,
  a revision copies it to the new draft (the latest draft of any state goes to the model). (2) **Over MCP**, `revise_draft` on such an
  order is refused with `insertedValues` and the fixed reason "draft contains owner-inserted values; revise in Pennino or start a new
  draft", before any attachment is read or the model is called. (3) **A draft with `insertedValues` is shown over MCP with metadata,
  `openPlaceholders` and a fixed EN/DE notice only** (no subject, fields or body); the order subject and every message of a later round
  are left out, and `list_drafts` drops subject and `pendingQuestion`. `get_draft` keeps answering and adds `insertedValues`. (4) In
  Pennino itself the owner's revision of a model order needs `confirmInsertedValues` (JSON or form field), else `insertedValuesConfirm`
  (409); the UI (`app-inserted-values-confirm`, in the draft card, `/w` and `/bar`) asks once ("Dieser Entwurf enthält eingesetzte echte
  Werte ...") and sends the same text with the consent. Verbatim orders need none (no model involved). Regista's filter for the same
  drafts: see the Regista overview.
- **MCP order rules added the same evening (`a22d241`):** `revise_draft` only on orders created with the **same token** (`foreignOrder`,
  checked in the tool and again in `ReviseOrderCommandHandler`; reading still follows the token's scope). **A fill wins over a running
  round:** a round re-checks the latest draft it read under a row lock right before saving and answers `roundConflict` when the owner
  filled in or discarded it meanwhile; the fill locks the order row first (same lock order as round and release). **Job starts per token
  and hour: 10** (`McpDefaults.JobStartsPerTokenPerHour`; the library default is 20; the earlier "20 writing calls/hour" in the MCP bullet
  below is replaced by this).
- **Drafts:** preview, revise in rounds, discard, release bound to the SHA-256 of the shown file, filing and download of exactly
  the stored bytes. Files of discarded or replaced drafts are deleted.
- **Attachments (F2):** PDF/DOCX/TXT/MD as material for the draft, never as instructions (kind by content, extension must agree,
  extraction in memory with PdfPig/Open XML, size and depth caps, two extraction slots, `<` neutralised in model input). Security
  review of 2026-12-17 (no critical/high; M1 login brake, M2 instance ping, M3 file cleanup, L1–L5) is fixed except the own DB
  account (installer topic).
- **Dictation (F3), via CogiArt.Common speech:** the mic is one more input for an instruction: speech → editable text in the field →
  the owner sends → Pennino writes. It never types out or sends by itself. **Mic works like Distill's** (owner 2026-12-17, in the
  bar and in `/w`): `press()` of the library switches the talk mode on/off (asks for the mic once), then hold space to talk
  (`kcHoldToTalk`: empty field at once, with text after 300 ms; release ends). Recognition goes to **local Klacks.Stt first**
  (`Speech:LocalSttUrl`, default `http://127.0.0.1:5095/`, LAN and plain http allowed). **Nothing ever switches to cloud
  automatically**: if the local service does not answer, the UI shows a hint and a model choice button; a cloud model works only
  when the owner picked it and that provider (OpenAI, Mistral, Groq) has a key; DeepSeek has no recognition. Empty `LocalSttUrl`
  = cloud-only mode. Recordings are not stored.
- **Voice output (S2):** Klacks.Stt reads Pennino's new follow-up questions in the answer window aloud on request (settings →
  Sprache); drafts and documents never. The text goes only to that Klacks.Stt.
- **LLM area from CogiArt.Common:** settings "KI-Modelle" = the library's cards (providers, models, model per task, sync log), same as
  Distill. Two tasks: **`writing`** (drafts, revisions, also from MCP) **falls back to the default model**; **`speech-postprocess`**
  (owner decision O1, 2026-12-18) is ONE task: smoothing (fillers, stutters) and correcting (mishearings, name list) dictated text in
  one model call, with its own selectable fast model, and it **never falls back to the default model**: no model chosen = text stays
  uncorrected (marked "unkorrigiert" with the reason). It replaces the former separate `speech-correction`; migration
  `SpeechPostProcessTask` carried the stored model choice over. The local cleanup service is not asked in Pennino; Distill keeps its
  separate local path.
  Migration `LlmArea` moved the old single `llm_setting` row into the library tables (rehearsed on a restored copy, key unchanged,
  then live with a backup). The Qwen Cloud preset points to the **Token Plan** endpoint (owner decision 2026-12-18; migration `QwenTokenPlanPreset` moves a stored
  qwen row only while it still has the former pay-as-you-go address, keys untouched); a pay-as-you-go key needs the address entered by hand.
  Keys encrypted (Data Protection, purpose `Klacks.Pennino.Secrets.v1`), never returned, sent over
  plain `http` only to the local computer. 120-s deadline per planning call, 2 MB answer cap. No pseudonymisation: the order text,
  earlier answers, last draft and attachment text go to the chosen model.
- **CogiArt.Common as shared library:** git submodule `common/CogiArt.Common` (public repo `HeribertG/CogiArt.Common`), pinned
  (`1b3dc58` since `a22d241`; earlier `aadfbb4` on 2026-12-18: outbound clients keep and send no cookies, streamed model calls have an **idle** limit of 5 minutes, a
  stalled stream now ends as a provider error), built into server and UI, never a package; never run `npm ci` inside it. The
  library's new **McpClient area** (Pennino as MCP client of other servers) stays **off** in Pennino (pinned by a test); the **Auth area is on** since 2026-12-18 night (local mode),
  Devices stays off. The settings lists use the **Klacks-style search field** of the library (one input group with a filled
  primary button, `container-search` in `kc-global.scss`). Pennino takes theme (eight
  schemes) and UI language (stored on the server), global styles/tokens, LLM area, speech (dictation, glossary, mic test) and voice
  output. App-specific settings stay in Pennino. Consumers: **Pennino (done), Distill (adoption planned, slice 0 in progress)** and
  a **coming master agent app** (Hermes-like, talks to Pennino and Distill through MCP).
- **Start and quit (2026-12-18):** `scripts/start-pennino.ps1` sets up Klacks.Stt too: it reads `Speech:LocalSttUrl` (empty = none, not
  loopback = only a hint), **reuses a Klacks.Stt that already answers on `/health`** (e.g. Distill's service) and otherwise builds and
  starts one hidden on loopback, so there is **one Stt per PC**; a speech failure only warns. `scripts/install-shortcuts.ps1` creates
  a Start-menu entry and desktop icon "Pennino" that start everything without a visible window (server, Stt, circle). A **× on the
  circle** (hover, like the gear) and the tray entry quit Pennino fully (circle, bar, chat panel, text window, server) and stop Klacks.Stt only
  if Pennino's own start script started it; one yes/no question only while a writing round runs (`GET api/instance/busy`).
  The Windows installer plan (`docs/plans/2026-12-18-windows-installer.md`) later sets up one Stt per PC as a service.
- **Model call details (2026-12-18):** a planning call refused with an unclassified 400 while asking for more than 4096 output tokens is
  sent once more with 4096 (`331a687`), under its own 120 s limit and without using the retry of an invalid answer; a working 4096 is kept
  per provider and model for the process lifetime; classified errors are never retried, no provider text is logged. Model-facing texts
  never call the person "owner"; documents carry a rule against internal words. A refused planning answer is logged by error kind and
  length only.
- **Quit/start hardening (`f293519`, security review of the quit work):** `scripts/pennino-api.ps1` accepts `.pennino.pid` only for a
  dotnet process running `Klacks.Pennino.Api` (a stale file is deleted, stop kills nothing); start launches nothing when a Pennino already
  answers on 5090; `quit.rs` takes the stop script only from `PENNINO_SCRIPTS_DIR` or a fixed place next to the exe; a loopback peer
  with `X-Forwarded-For`, `Forwarded` or `X-Real-IP` gets 404 on ping and busy; launcher with absolute PowerShell path.
- **Tests and the live Stt:** the API test hosts point `Speech:LocalSttUrl` to a closed loopback port unless a test names another, so a
  test run never reaches or uses up the connections of the running Klacks.Stt on 5095.
- **Chat panel and text window (2026-12-18, `bd3a09e`, `bfd8031`):** the bar's speech-bubbles command now toggles a **frameless,
  always-on-top chat panel** (`/panel`, window docked to the bar: as wide as the bar, above it when the bar is in the lower half of the
  screen and below it in the upper half, moving with the bar). It shows the conversation (owner right, Pennino left, drafts as compact
  cards with open, release, download and placeholder inputs); **the input stays in the bar**. The bin starts a new conversation (nothing
  deleted, the bar forgets its order); the cross and Escape hide the panel; Escape in the bar hides a visible panel first, else folds the
  bar. The big **text window** (settings, sign-in, all orders, draft pages) is reached only through the tray entry "Alle Aufträge". Since
  `bfd8031` it is a **normal independent window**: Windows frame, movable and resizable, never moved, resized or hidden by the bar or the
  circle. First open: centred on the monitor of the visible bar, else the circle. Afterwards it returns at its last place and size
  (`shell-settings.json` `textWindowBounds`: physical top-left, logical inner size, scale), restored onto the monitor it overlaps most,
  shrunk to its work area and kept inside; centred again when that monitor is gone. The old bar-relative placement is removed (geometry
  helpers moved to `window_geometry.rs`). Only the circle, the bar and the chat panel stay on top. Not verified with a real mouse.
- **Desktop shell (Tauri 2; owner confirmed Tauri over .NET/WebView2 because Mac/Linux later):** a round circle with a purple
  ring. **One click** opens the input bar (grip to drag, left arrow folds back, text field, mic, paperclip, send, **gear** for the
  settings, speech bubbles for the **chat panel**). A gear badge also shows on the circle while the mouse is over it. Double
  click was tried and dropped. Remote server pages get no Tauri IPC; the bar signals the shell through reserved navigation paths
  (`/bar/__close`, `__sent`, `__drag`, `__ready`, `__toggle-answer`, `__login`, `__settings`). The shell grants only the microphone;
  settings has a button to open the Windows mic privacy page. Server unreachable → circle turns red.
- **MCP interface (D0–D8, owner 2026-12-17):** `POST /mcp` (MCP Streamable HTTP, stateless, SDK `ModelContextProtocol.AspNetCore`
  2.4.0), tools **only for drafts**: `create_draft`, `revise_draft`, `get_draft`, `list_drafts`, `get_writing_result`. **Never**
  release, file, discard, download, preview, send, or read/change settings (no such function exists in the MCP code). Guards:
  `McpCommandAllowListGuardTests` (MCP reaches the application only through `McpDraftGateway` with five requests),
  `McpSchemeIsolationTests`, `McpPipelineOrderGuardTests`. **Token model:** created in settings ("Externe KI-Werkzeuge"), form
  `pennino_mcp_` + 256 random bits, shown once, only the SHA-256 stored, valid 90 days, max 10 active, revocable at once; creating one needs a fresh sign-in (last sign-in ≤ 15 min, else re-enter the password, `ad1f5c3`); no token =
  interface off (no master switch). The token opens only `/mcp`; the cookie never opens `/mcp`; any `Origin` header = 403; body ≤ 64
  KB; 60 calls/min per token and **10 job starts/hour per token (since `a22d241`, was 20)**; 1 job per token, 2 per process; writing waits **15 s** (since `16ef542`, was the library's 25 s; `Mcp:Limits:JobWaitMilliseconds`, below the McpClient's 30 s call
  deadline), then `working` +
  `get_writing_result`. Visibility per token: own orders (default, whole conversation) or all. Tool text goes to the configured
  model like the owner's own order; what a tool reads goes to the tool's vendor. A tool's order is marked "via <label> (…abcd)".
  Results are wrapped as untrusted external content. **Security review 2026-12-18** (no critical/high), fixed: M1 revocation cancels
  the token's running job and a round past the cancellation is not saved (`tokenRevoked`); M2 bad-token brake (20 failures/60 s per
  address) answers 429 before hash and lookup (all local tools share `127.0.0.1`, so a full window also blocks valid tokens, documented);
  M3 per-tool annotations (`revise_draft` destructive); named auth policy `PenninoOwnerSession` with a scheme-pin guard; sign-in log
  noise filtered; list filters in SQL; batch arrays refused (SDK). Open: a save already committing when the revocation lands
  (milliseconds).
- **Footer and legal pages** (Impressum, Datenschutz, Quellcode AGPL-3.0) as in Distill; Klacks Software is a sole proprietorship, no GmbH, no UID.

## Night of 2026-12-18/19: service readiness, library sign-in, security settings

- **Service readiness (`e0019b6`..`ec8a798`, package P1 of the installer plan):** the API runs as Windows service `KlacksPennino`
  (`UseWindowsService`), anonymous `/health` like Distill. `Pennino:DataRoot` moves key ring, instance secret, files, uploads and the
  LibreOffice profile out of `%LOCALAPPDATA%` (a service needs an absolute one). Key ring protected by a configured **certificate**
  like Distill; a service must use one, DPAPI stays the dev default. Settings also from Atrium's secrets folder
  (`PENNINO_SECRETS_DIRECTORY`, key-per-file; Atrium's `Atrium__BackupKey` in that folder is tolerated and never logged). The installed
  shell recognises Pennino by the **service owning the port**, not by the secret file in the user profile (`e215495`). A PC without an
  IPv6 stack gets no IPv6 listener (`6421cf4`). Installer musts from the security review (ACLs, certificate password, service status
  rights) are written into the plan (`ec8a798`). The installer itself is not built.
- **Sign-in from the CogiArt.Common Auth area (`3f62ec7`, `f4beb50`, `1277d31`; P1/P2 of the server-mode proposal):** Pennino's own
  session controller, login brake and owner types are gone; cookie `pennino_session`, scheme `CogiArtCommonOwner`. Migration
  **`LibraryAuth` is additive** (only columns and tables: `auth_throttle`, `owner_recovery_code`, `sign_in_event`); the live `pennino`
  database was migrated on 2026-12-18 23:22 after a backup, row counts checked. **Local mode stays password-only** until the owner sets up
  an authenticator. A **recovery-code session is restricted**: approve, discard, profile and MCP token routes answer 403
  (`X-Kc-Restricted: recovery`) unless marked `[AllowRecoveryRestrictedSession]`. **Persistent sign-in throttle**: 5 failures in 15 min lock
  for 15 min (repeated failures up to 60 min), survives a restart. **Sign-in log** kept 180 days. Lost password:
  `--reset-owner` (tells whether an owner exists), `--reset-owner --confirm` removes owner, sessions, MCP tokens and display preferences
  (orders, drafts, filings, profile and model settings stay).
- **Settings section "Anmeldung und Sicherheit" (`ad1f5c3`..`8d35832`, P3):** change password with re-authentication (other sessions
  signed out, this one stays; MCP tokens stay valid), TOTP card with QR code and ten recovery codes shown once, new recovery codes, remove
  the authenticator, sign-in log; all cards from the CogiArt.Common UI. Creating an MCP token needs a fresh sign-in.
- **`16ef542`:** LibreOffice work folders under `<DataRoot>\preview-work` (override `Preview:WorkPath`) with delete retries and a sweep of
  leftovers older than 1 h at start and every 15 min (own names only, never links/junctions); MCP job wait 15 s (see the MCP bullet).
- **Known open:** in local mode **any local process can lock the owner out** by failing sign-ins (persistent throttle;
  needs a library change); **no per-session sign-out route** in the library (only "sign out everywhere" via a new password); **fr/it UI
  catalogues missing** for the new texts.

## Server mode (planned, not built)

Own plan `docs/plans/2026-12-17-server-mode.md` (plan only, no code). Owner decisions 2026-12-17: Pennino also runs on a server; the Tauri
shell (circle, bar, `/w`) is the client; **exactly one owner per server**, like Distill; **Klacks.Stt on the same server** (the host's
existing Stt service with its own client key, no second instance); the mic records in WebView2 on the PC and the audio goes to the
server; local mode (all on one PC, loopback) stays unchanged. Switch `Pennino:Deployment:Mode = Local | Server`; Server mode listens
only on a Unix socket behind Caddy, fails closed on unsafe settings, own `__Host-` cookie, Origin check, setup link, persistent
sign-in brake, second factor before the IP allowlist opens; native deploy like Distill (systemd, PostgreSQL over the socket with a
role `pennino`, no Docker). MCP over `https://<host>/mcp` with the same token; OAuth for claude.ai/ChatGPT is a later slice. Today
claude.ai and ChatGPT cannot connect because Pennino runs only locally.

**Proposal (written on PC 2, 2026-12-18; its P1-P3 are built since the night of 2026-12-18/19, see above; server mode itself is not):** `CogiArt.Common` `docs/proposals/2026-12-18-pennino-server-mode.md`
(Pennino pin `a22d241`, library pin `1b3dc58` already has Auth, Devices and Hosting Server, so no pin bump):
- **Take over the owner tables in place:** Pennino's `owner_account` / `owner_session` already use the library's table, index and
  constraint names and hasher; the library model is a superset, so the switch swaps entity types with an additive migration
  `LibraryAuth` (gate: no `DropTable`/`DropColumn`/`DropForeignKey`). The old password keeps working; open sessions end once. Pennino's
  `SessionController` collides with the library's auth routes and goes in the same change.
- **Lockout rule:** in server mode the library refuses to start while the owner row exists without an authenticator; a new server starts
  from an empty database with a setup link and a mandatory authenticator (TOTP). Way out: `--reset-owner --confirm`.
- Auth and Devices are on in both modes; only `Hosting.Mode` comes from configuration. Local-only middleware (`LocalBindingCheck`,
  instance secret, canonical host) becomes mode-gated; off Windows the key ring needs a certificate (PKCS#12 from secrets).
- **Phone:** start with the phone browser and the owner sign-in (no Devices code); device routes (own-orders scope, no release or
  download from a device) only when a native client is decided.
- **Conflict with the own plan:** own plan = Caddy, native, no Docker, on the Distill host, shared `distill-stt`; the proposal =
  nginx + Compose on a VM of its own (about 8 GB) with its own Stt, `/mcp` behind an allow-list, open site otherwise. **The owner
  decision on hosting (Q1: Distill host or own VM, plus Q2 host name, Q3 phone, Q4 MCP in server mode, Q5 whole site open or allow-list)
  was pending when the proposal was written; Q1 is decided since 2026-12-19, see the "Stand 2026-12-19" paragraph below (Q2-Q5 are
  not recorded as decided).** Packages P1-P8 (library Auth in local mode first) are listed there.
- With Atrium (see its overview) the database and speech service of a server install would come from Atrium; this proposal predates it.

**Stand 2026-12-19 (owner decision): Pennino's server mode runs on the Distill server, not on a VM of its own** (the proposal's own-VM
variant is dropped). Order: the Distill server moves to Atrium first (owner-gated, native move guide in the Atrium overview), then
Pennino joins as a second registered app with its own database and restricted role, its own OS user, key-ring folder and
certificate. The Atrium plan has a matching test (Task 5.5 `Two_apps_with_key_rings_on_one_server`, Linux). Until the Distill server has
moved, server mode stays unbuilt. Agreed with the Atrium builder: Pennino tolerates the extra secret file `Atrium__BackupKey`; its
installer creates the key-ring certificate and `Security__KeyRingCertificatePassword`; speech comes from `Speech__LocalSttUrl`
(AtriumSpeech, port 5575); migrations run under the restricted role and use no PostgreSQL extension.

## Windows installer: "like Distill" (service readiness built 2026-12-19, installer not built)

Owner wish 2026-12-18: Pennino installable exactly like Distill. Plan in the repo: `docs/plans/2026-12-18-windows-installer.md`; gap
analysis (PC 2, base `a22d241`): `CogiArt.Common` `docs/proposals/2026-12-18-pennino-windows-installer-gaps.md`. Findings:
- **Done since 2026-12-19 (see "Night of 2026-12-18/19"):** service, `/health`, data root, certificate key ring, secrets folder and
  the port-owner check. The findings as written at the time: **Pennino's API was not service-capable:** no `UseWindowsService`, no `/health`, no key-per-file secrets; five defaults point into
  `%LOCALAPPDATA%` of the running account (key ring, instance secret, file store, upload temp, LibreOffice profile) and would silently
  land in the service profile. This is Distill's package P1 for Pennino.
- **The instance-secret handshake breaks under a service:** the API writes the secret with an ACL for its own account, the shell reads
  the signed-in user's `%LOCALAPPDATA%` copy. Recommended: in the installed layout the shell checks that the **port owner is the
  service process** (like Distill's launcher, done natively in Rust), the secret stays for the dev layout.
- **DPAPI CurrentUser key ring is a trap under a service account:** `ProtectKeysWithDpapi()` defaults to CurrentUser; keys made by the
  owner's dev account are unreadable by the service, a lost service profile loses every secret. Recommended: Distill's way, a
  **certificate** (PFX + password as secret file, fail-closed protection check). For the owner's dev data: fresh start of secrets,
  carry database and files, re-enter provider keys (shown as "Schlüssel nicht lesbar").
- **Owner protection on a shared PC** needs the setup code of the library Auth area (the Auth switch of the server-mode proposal is a
  prerequisite). Shell: Tauri exe per RID built with `--no-bundle` and installed by Inno (no second installer technology), WebView2
  check, optional per-user autostart, single-instance guard, no scripts folder in release builds (API and Stt are services and keep
  running). LibreOffice: offer, do not bundle (gate test needed for soffice under a service account).
- **Atrium changes the database and speech part:** the gap analysis proposed an own `KlacksPenninoPostgres` and `KlacksPenninoStt`
  (and a neutral shared Stt only later); Atrium (owner decision of the same evening) replaces that: Pennino's setup bundles the Atrium
  payload, runs `atrium ensure` and `register-app`, and gets its own database and role plus a speech client key from the shared services.
  First app to adopt Atrium is Pennino (order Pennino, Distill, Regista). Signing, updater and release follow Distill's P6/P7 (Distill's
  own installer is built but unsigned and only gate-tested).

## Untested (state 2026-12-18)

- Real speech with a real microphone, the real WebView2 mic prompt, hold-to-talk with a real keyboard; dictation is tested against a
  stand-in Stt. No real voice heard for voice output.
- A real **Claude Code / Claude Desktop** against `/mcp` (only tests and `curl`/PowerShell live checks; setup steps in `docs/mcp-setup.md`).
- **Server mode** (not built), pairing of a PC client.
- Excel files in real Microsoft Excel and Word files in real Word (preview is LibreOffice); most UI slices never opened in a browser
  or the shell (settings page, answer-window layout, hover gear on the circle, red circle).
- Mac and Linux.

## Key decisions and guard tests

- **Drafts only, never send** (E1). Guard `NoSendCodeGuardTests` fails the build on send code or a send package.
- Release only through `ReleaseDraftCommandHandler` → `DraftReleaseService` → `FilingWriter` (`ReleaseAccessGuardTests`); a release
  binds to the SHA-256 shown; download is always the stored file.
- Outbound network only to the chosen model and the configured speech service; `OutboundHttpGuardTests` lists the exact library
  files that may call out; `ProcessStartGuardTests` allows only LibreOffice as a foreign process; `LocalBindingGuardTests`,
  `DatabaseNameGuardTests`, `AnonymousEndpointGuardTests` (no anonymous routes except sign-in, setup and `GET`/`HEAD health`), copyright and one-type-per-file guards.
- Owner texts are data, not instructions for other tools; attachments and tool text are neutralised in model input.
- Dictation never switches to cloud by itself; speech post-processing (`speech-postprocess`) never falls back to the default model; writing does.

## Browser forms (owner wish 2026-12-17, later)

Pennino shall also fill web forms. Playwright cannot reach the user's everyday logged-in browser profile (Chrome 136+ ignores
remote debugging on the default profile), so the plan is a WebExtension for several browsers (Chrome, Edge, Firefox …):
field→value preview, user confirms, never presses submit. Research: `docs/research-browser-forms-2026-12-17.md` in the repo.

## Address

For now `pennino.klacks-software.ch` (owner, 2026-12-16), same server as Distill, own Caddy site, own login (server mode, not built).
Stand 2026-12-19: the static marketing website (not the app) is already online as a public preview at `https://pennino.cogiart.com`
(Caddy on the Distill server); it lives in the nested, excluded repo `Klacks.Pennino/website` (private repo `Klacks.Pennino.Website`).
Details: knowledge entry `pennino/pennino-website-2026-12-19.md`.
Later Pennino and Distill each get their own domain; passkeys are bound to the host name and must then be registered again.

## What it is

The owner says what to write and where (Word, Excel, PowerPoint, a mail reply, a messenger text); Pennino writes **drafts only**
and never sends. Distill reads, Pennino writes. Internet access is read-only (research). Proactive and self-learning "like
Hermes", but with the guards below. Its assistant talks to Distill's assistant Dodi only through a fixed, typed handover.

## Owner decisions (binding)

- **Drafts only, never send** (E1). Every write target is a draft place: a file, the drafts folder of a mailbox (IMAP `APPEND`
  into `\Drafts`, RFC 6154, for any number of providers), or a copy window for messengers.
- **Self-learning from Hermes, but safe** (E2, Z8): memory learns freely only from the owner's own words; from third-party text
  (mails, web pages) it only proposes.
- **All common text formatting** (E3): headings, lists, tables, bold/italic, styles, page breaks.
- **Own login, own copy of the Distill base** (Distill mediator, login, passkeys copied; every security fix goes into both,
  divergences in `docs/distill-divergences.md`). Same server as Distill. Channels (second CogiArt.Common round): shared UI,
  separate credentials per app (Distill read-only, Pennino writes drafts).
- **Thin client**: Tauri 2 shell around the Angular UI, a transparent always-on-top circle (one click opens the input bar; wake
  word off by default). Windows first, later Android (needs native Kotlin), Linux, maybe Mac. A PWA cannot do the circle.
- **Documents** with Open XML SDK, validated with OpenXmlValidator; preview/PDF via LibreOffice headless installed directly (no
  Docker on the server, owner 2026-12-05). QuestPDF (non-OSI since 2026-07) and Xceed DocX excluded. No Office automation over SSH.
- **Messenger drafts**: copy window with a copy icon everywhere; prefilled links where documented (Telegram, WhatsApp, SMS,
  Threema, Teams); LinkedIn/Facebook copy window only. Typing into a foreign messenger window is rejected (a newline sends).
  Telegram cloud draft: not for now (Z12).

## Distill handover (owner scenario, planned, Z11)

In Distill, with a card focused, the owner says to Dodi "Pennino, write me the answer". Distill records the owner's words
**verbatim** with a reference to the item; Pennino fetches the task and refetches the original itself (Distill stores no message
texts; `FetchStoredAsync` can refetch mail, Slack, Telegram, Mastodon, Misskey, HN, Discourse, not WhatsApp/Signal). The task
text is never a skill parameter of an LLM, and Dodi never passes model text. Follow-up questions appear in Pennino's own window
(Z10); Distill shows only states (handed over, fetched, expired). Pennino puts the reply into the drafts folder; the owner opens
it and sends it. Reply without preview straight into the drafts folder is allowed as a switch, **off by default** (Z9),
only for click handovers, recipient and subject set by the server from the original, one `APPEND` per task.
Consequence for Distill: its "delivery 4" (drafts) is struck; Pennino does it.

Build order (Z11, partly overtaken by the free order): Word → preview → approval → download is done; then mail drafts (P5a/P5),
Distill handover (P6/P6b), templates (P2), PowerPoint (F5), knowledge-store reports (P4b), research (P4), memory (P7),
proactivity (P8). The Windows shell and PC folder (P9/P9b) run as their own track.

## Files to the PC (E15, E16, Z16, planned)

- **No Synology, no cloud folder** (E16, owner: "I don't want my Synology integrated").
- Files Pennino creates stay on the server until the owner chooses **"get to PC"** in the client; the client opens the
  connection, checks SHA-256, reports "arrived", only then the server deletes its copy. An aborted transfer leaves the file on
  the server. Download from the server always works.
- Pennino on Windows **is the client**; it writes the fetched files directly into the folder chosen in the system dialog
  (only `.docx`, `.xlsx`, `.pptx`, `.pdf`, never overwrites, no path outside the folder, nothing read back).
- The server never connects to the PC. The device key lives on the PC (owner: whoever breaks into the PC is already in).
- **Pairing the client (Z16):** one signed package for everyone. In the settings "Connect this PC" (fresh sign-in) creates a
  short-lived one-time code and opens the client through its own link scheme with server address and code. **The client must ask
  "Connect to server <host>?"** with the host shown large, https only, before it exchanges the code for a device token (stored in
  the system credential store). Fallback: device code confirmed in the signed-in browser. The server-mode plan first builds a
  simpler "Server verbinden" page in the shell; Z16 pairing comes with the installer.

## Open points

Knowledge-store source: which model may see report tasks, start with `dev:read` (Z13, risk R13). Unverified items U15–U23 in the
design, RAM per LibreOffice conversion (~140–250 MB estimated), trademark check, STT test, own DB account for non-dev installs,
no code signing/installer/single-instance guard for the shell yet; server hosting decided 2026-12-19 (the Distill server, after it moved to Atrium).
Since 2026-12-19: local-mode lockout by any local process (library change needed), no per-session sign-out route in the library,
fr/it UI catalogues missing.
