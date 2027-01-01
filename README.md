# CogiArt.Common

Shared settings building block for the CogiArt apps: **four settings areas plus the speech runtime**. The areas are colour scheme,
UI language, language model (LLM) and speech, and each one uses the settings tiles of Auditus. Every app compiles the shared parts
into itself, so each app stays buildable and shippable on its own. App names and app-specific texts always come from the including
app; the library never names an app.

- `CogiArt.Common.Api/`: .NET 10 class library (entities and EF configurations, services, minimal-API endpoint mapping per area)
- `CogiArt.Common.Api.Tests/`: NUnit tests against PostgreSQL (`cogiart_common_test`)
- `CogiArt.Common.Ui/`: Angular library **sources** with one entry point per area (`@cogiart/common/<entry>`) plus their tests. It
  is not a built package: the including app compiles the sources itself.
- `demo/`: demo API + Angular page that include the finished areas. It is the proof of the integration and is not shipped.
- `scripts/verify-fresh-clone.ps1`: clones `origin/main` (or `-Source`/`-Ref`) into `C:\Repos\_verify\<timestamp>`, then runs the
  .NET tests, the demo API build, and `npm ci`, `ng build`, `ng test` and `ng lint` in the demo UI.

Licence: AGPL-3.0-only (see `LICENSE`).

## Status

| Area | API | UI entry | State |
|---|---|---|---|
| Colour scheme + UI language | `Preferences` | `core`, `theme`, `language`, `appearance` | done, demo proven |
| Speech S1: recognition, glossary, AI correction, mic test | `Speech` | `speech` (+ `core` additions) | done, demo proven with fake services (no key, no outside call) |
| Speech S2: voice output (TTS, voice choice, spoken replies, mute, speech interruption) | `Speech` | `speech` (+ `core` additions) | done, demo proven with a fake voice (no key, no outside call) |
| LLM: providers, models, sync log, **model per task**, provider lock | `Llm` (+ `LlmSpeech` bridges) | `llm` (+ `core` additions) | done, demo proven with a fake provider (no key leaves the API, no outside call) |
| Optional areas: speech off (`Speech.Enabled = false`), LLM off (default); theme + language only, or a headless app with the LLM area | `Core` | – (no UI entry needed) | done, API tests prove both hosts (no speech table touched) |
| Speech S3: model install service (install-only, idempotent; by itself only with `AutoInstallModels`, else on the owner's button) | `Speech` | `speech` (voice card polls while installing) | done, demo proven with a fake installing service (no key, no outside call); not yet run against a real Klacks.Stt |
| MCP: access tokens (hash only, shown once), sign-in on one route with brake and limits, tool dispatcher with explicit hints, jobs (revoke cancels), guard helpers, token card; app extensions result limit, tool source, confirm scopes, call counter (2026-12-19) | `Mcp` | `mcp` | done (extensions: API and UI tests, used by Auditus), demo proven (`scripts/demo-mcp-check.ps1`: two tools, refusals for origin, no token, method, revoked token); run against Claude Code 2.1.352 as a real MCP client (section 8) |
| Hosting: local/server mode, fail-closed start checks, Unix socket (0660, folder closed to others), proxy trust (socket or private network, never loopback) with leftover warning, public host only, Origin rule, HSTS + security headers, `__Host-` cookies, key-ring and data-path checks | `Hosting` | – | done (default local: host filter, Origin rule and loopback-only binding since 2026-12-18, opt-outs and `AllowLanAccess`; server mode opt-in); demo server profile proven on Windows over TCP (`scripts/demo-server-check.ps1`); socket on Linux, the 0660 mode and a real nginx proven by `deploy/linux-check/` on Ubuntu 24.04 (section 10) |
| Auth: owner sign-in kit (setup code, password with persistent brake, server-side sessions, TOTP + single-use recovery codes, step-up, sign-in log, sweeper, owner reset CLI), owner-route start check, recovery restriction (fail-closed gate, a2) | `Auth` | `auth` | done, demo proven (`scripts/demo-auth-check.ps1`, `demo-server-check.ps1` server-mode setup with authenticator, headless Edge run; the recovery restriction is proven by API and UI tests only, not in the demo); passkeys deferred (6c, until Auditus switches) |
| Devices: device pairing with a one-time code (in-memory HMAC, budget 50 wrong tries plus a global one-per-second failure interval, bound to the session), device tokens (hash only, scope, origin rule, brake), `RequireDevice(scope)`, audit `device_event` with keyed address values, throttled last use, lifecycle with password/TOTP/owner reset, device card + pairing panel + events card | `Devices` | `devices` | done + security review fixes M1, M2, D1, D2, L1, L2; demo proven (`scripts/demo-devices-check.ps1`); no real client (Tauri, extension) and no deep link run yet |
| McpClient: this app calls the tools of other apps' MCP servers (connections with token under the app's Data Protection, loopback http (mode Local only) or listed https, never the app itself, connect rule against DNS rebinding; tool list with fingerprint, new/changed tools off until the owner accepts them, Allowed only for read-only tools; runs with call budget, confirmation of the stored arguments, repeated-write refusal, secret scan, untrusted frame; HMAC audit), connections card + audit card | `McpClient` | `mcp-client` | done (S1); demo proven with a peer MCP server on its own loopback port (`scripts/demo-mcp-client-check.ps1`); run against real Dictor and Auditus MCP servers and a stateful server (section 13); OutcomeUnknown for writes whose result is unknown; the app's own orchestration loop (S2) not built |
| Atrium client (prep, not integrated): read the shared PostgreSQL/speech discovery file `atrium.json`, app notices (no recovery key, stale nightly backup, postponed PostgreSQL major), speech settings from the registry | `Atrium` | – | read-only reader with golden vectors from CogiArt.Atrium; no endpoints, no tables; not wired into the speech area yet |
| Bar: field with text origins (Typed, Dictated, Heard, Foreign), bar frame (pill row with a role-colour border, grip, fold, slots, microphone, send/stop, conversation toggle), panel frame | – | `bar` | done, UI tests; demo uses `kc-bar` + `kcBarField` with the fake speech services; the three role icons are the owner's own stroke templates (`kc-icon-ear`, `kc-icon-brain`, `kc-icon-mouth`) |

**Copy base:** CogiArt.Auditus `3e584f76`. The code is copied from Auditus, not moved, so until Auditus includes this module the
same code exists twice. Auditus changes to these areas after that commit are listed in the hand-off
`docs/superpowers/handoffs/2026-12-17-cogiart-common-shared-settings.md` (Klacks super-repo), section "Auditus-Änderungen seit der
Kopie". The integrator diffs against them.

Decisions behind the interfaces: `docs/interfaces-proposal-2026-12-17.md`.

### Assistant answers (`@cogiart/common/markdown`)

`<kc-markdown [text]="answer" />` shows an answer of an assistant: paragraphs, headings as bold lines, lists, bold, italic, inline code, code blocks and tables, also while it streams in. It never changes the content: only clear markers disappear, in doubt a line stays as written; the address of a link or image stands as plain text behind its text. Text reaches the page by interpolation only (no HTML, links or images). Give the flex or grid boxes around it `min-width: 0`, so a wide table scrolls inside them.

### A number at a page (`@cogiart/common/frame`)

A page of `kc-app-frame` may carry `count` (`KcFramePage`), for example the things that wait there: a positive whole number shows at
the icon of the page in the rail ("99+" above 99) in a neutral colour, and screen readers hear it with the page's name. Anything
else shows nothing, and so does a signed-out frame. A frame around several apps gets it with the pages the app reports and trusts only
whole numbers from 0 to 999. It is not part of the report to the desktop app.

### Bar origins (decision 2026-12-20)

The shared input bar is called Ianus (Italian for Janus, the god of transitions with several faces). The bar tags the text of its field with an origin: Typed, Dictated or Foreign, and Heard for a text of the conversation mode that an app puts there. Every dictation from the library microphone is
Dictated, whatever the correction outcome (skipped, uncorrected or smoothed by the AI), because the person sees and corrects the text
before sending it. Pasted text, dropped text and text inserted by code are Foreign. Foreign never becomes Speech: text that was not
typed or dictated in the field cannot be promoted to Dictated. Apps map the origins themselves.

Heard is what the conversation mode recognised and sent by itself: nobody read it before, and anyone in the room may have said it. It is
trusted more than Foreign and less than Dictated. It never switches the app and never steers the role (`guessRole`), and it leaves for
another app or the desktop client as Foreign, because the client knows only the other three.

### Bar: field, frame and panel

The three role icons of the bar are the owner's own templates, created with Gemini, licensed AGPL-3.0-only with the repo; the pattern (one standalone OnPush component per icon with the SVG inline, colour from tokens) follows the owner's Klacks.Ui. They are the components `KcIconEarComponent` (`kc-icon-ear`, listen), `KcIconMouthComponent` (`kc-icon-mouth`, write) and `KcIconBrainComponent` (`kc-icon-brain`, conduct), exported from `@cogiart/common/bar`. They are stroke icons (24 box, round caps and joins, `currentColor`; size and stroke come from the tokens `--kcRoleIconSize` (28px, larger than the 14px glyphs of the microphone and send buttons) and `--kcRoleIconStroke` (2) in `standard-tokens.scss`, the same for all three icons in the bar, the circle and the panel frame; the SVG attribute `stroke-width` 1.75 is only the fallback); each icon has the fixed colour of its role, the same token as the stripe (`kc-icon-ear` `--kcRoleStripeListen`, `kc-icon-mouth` `--kcRoleStripeWrite`, `kc-icon-brain` `--kcRoleStripeConduct`); there is no `selected` input. `kc-bar`, `kc-bar-circle` and `kc-panel-frame` render the component of the role; an app uses them as `<kc-icon-ear />` and size them with the two tokens. They are no Font Awesome definitions and not part of `COMMAND_ICONS`.

Ianus is the shared input bar of the apps; its accessible name reads "Ianus, role <role name>" (same pattern as the circle; no app needs to override `bar.label` or `bar.role-label`) (the app passes its own name as `roleName`). Import everything from `@cogiart/common/bar`. The bar has three parts: the field directive `kcBarField`, the frame `kc-bar` and the panel
frame `kc-panel-frame`. The library never writes the text of the app's field and never calls a server; every decision is an output
the app handles.

```html
<kc-bar #bar role="write" [roleName]="'Write' | translate" [speech]="speech" [canSend]="text() !== ''"
        (dictated)="onDictated($event)" (submitted)="onSubmitted($event)">
  <textarea [kcBarField]="text()" [kcBarTalk]="bar.holdToTalk()" (typedChange)="text.set($event)"></textarea>
</kc-bar>
```

- **Four origins.** `KcBarOrigin` is `Typed`, `Dictated`, `Heard` or `Foreign`; `Heard` comes only from the conversation mode. Every dictation from the library
  microphone is `Dictated`, whatever the correction outcome; `dictationOrigin(speech)` returns it. The field keeps ordered runs
  (`KcBarRun`: origin and text); `submitted` carries the runs and the plain text at the moment of sending.
- **`adopt` rule.** When the app writes into its own field (for example the dictated text from `dictated`), it announces the write with
  `adopt(expectedText, origin)` on the directive (the app reads it with `viewChild(KcBarFieldDirective)`). A write that matches the announced text takes the announced origin; a mismatching
  write is `Foreign`. `adopt` itself never writes any text. An announcement (and a restore) is valid for one pass only: the next pass of
  the field's `kcBarField` binding, a focus, a blur or a submission expires it. Before a submission or a restore the runs are compared
  with the real field value, and whatever the field shows beyond the runs counts as `Foreign`, so `submitted` always describes what the person sees.
- **`keep` / `divert`.** `[kcBarForeign]` is `'keep'` (default: foreign text stays in the field, tagged Foreign) or `'divert'` (foreign
  text is cancelled, the field is rewritten to the text without it and `foreignDiverted` hands out the words before, the inserted text
  and the words after). The payload is `KcBarForeignInsertion` = `{ before, inserted, after, beforeRuns, afterRuns }`: `beforeRuns` and
  `afterRuns` are `KcBarRun[]` with the origins the field held for those words at that moment (a prefill written by the app is `Foreign`, typed
  words `Typed`, adopted dictation `Dictated`; the runs of `before` concatenate exactly to `before`, those of `after` to `after`). A write
  of the app that no event announced is counted `Foreign` before the divert is computed; a part the runs cannot reproduce exactly is one
  `Foreign` run of its text (fail closed). Apps use these runs and need no work-around of their own to learn the origin of the words around a paste.
- **`typedChange` and `textChange`.** `typedChange` emits the field text only after a change the person really typed (by design; it never fires for a paste, a drop or a divert, so an app can never take foreign text for typed). `textChange` emits `KcBarTextChange` = `{ text, runs }` (the whole field text and its origin runs) after EVERY change that arose in the field: typed, paste, drop, any other input event and a divert (then the text after the divert); typing emits both. A write of the app does NOT emit `textChange` (the app already holds that text; echoing it would invite loops). An app that listens only to `typedChange` misses a paste in `keep` mode; one that also reads `textChange` keeps its text signal in sync and reads the origins from `runs`.
- **Restore.** Taking back the space of a hold-to-talk emits `textRestored`. `[kcBarRestore]` is `'exact'` (default: restore only a
  field that still holds exactly the typed space) or `'always'` (restore the text from before the space whatever the field holds).
- **Escape.** `[escapeScope]` of `kc-bar` is `'bar'` (default: only an Escape from inside the bar counts) or `'document'` (from anywhere
  on the page). Escape during a recording only cancels the recording. While the bar is `busy` (an answer runs) Escape never cancels the send: it only emits `escaped` (fold); stopping a running send is the stop button (`stopRequested`) alone.
- **Hold to talk.** The app binds `[kcBarTalk]="bar.holdToTalk()"` on its field. The frame finds the field in its content and turns
  `talkStart`, `talkEnd` and `talkCancel` into the speech controller's `talk()`, `endTalk()` and `cancel()`. Enter sends (outside an
  input-method composition), Shift+Enter is a new line.
- **Microphone states.** The microphone symbol follows the speech controller: while its phase is `starting` (the permission is asked) or `sending` (the recording is recognised) it is a spinning spinner with `aria-busy="true"` and the label `bar.microphone-starting` / `bar.microphone-sending`; while it only listens for an interruption (`listening()`, speech interruption on) it keeps the microphone symbol with the active tone and the label `bar.microphone-listening`; a recording (stop label) wins over both.
- **Locking the microphone.** `[microphoneLocked]` (default `false`) of `kc-bar`: while `true` the microphone icon is `aria-disabled`, a click, Enter or Space presses nothing and `holdToTalk` is `false`, so the space bar talks nothing; a recording that already runs can still be cancelled with Escape. `[busy]` keeps its meaning (stop button instead of send, Enter does not send, no hold-to-talk) and does not lock the icon on its own.
- **Microphone without a speech service.** With a speech controller the microphone is always drawn. While the recognition is not available, or the local speech service does not answer (`localUnreachable()`), it is locked like `microphoneLocked` (`aria-disabled`, still focusable, a click presses nothing, `holdToTalk` is `false`). The long hint of an unreachable local service is no text in the row: it is a popover on the microphone (the existing hint with its "Choose model" button, which calls the app's `KC_SPEECH_SETTINGS_OPENER`), opened by hover, keyboard focus or a click, closed by Escape, a second click, a click outside or the focus leaving, and linked with `aria-describedby`. `ownSpeechMessage=false` draws no hint.
- **Shape.** The row of `kc-bar` is a pill with a thin border (`--borderWidthThick`) all round in the role colour; its radius (`--kcBarRadius`) is that of a one-line bar, so a grown multiline bar stays a rounded box. The projected `kcBarField` (directly in the bar, not wrapped) gets the class `kc-bar-field` and is drawn by the frame as a pill with a neutral edge (`--inputBorderColor`), a tinted background (`--backgroundColorWindow`) and a focus ring; this wins over an app's own `border: none; background: transparent; box-shadow: none`, so an app needs no change. The class is a host class of the directive.
- **Narrow container.** `kc-bar` measures its own width (container query, not the window): below 480px it closes the gaps, shrinks its paddings and makes its buttons 32px wide, so the field keeps room. The host therefore has `container-type: inline-size`: give `kc-bar` a width from its parent (block, stretched or `flex: 1`); in a shrink-to-fit parent (inline-block, floating, centred flex item without a width) it would collapse.
- **Switching the role.** `[roleSwitchable]` (default `false`) of `kc-bar` turns the role icon into a button named "<roleName>, change role" that emits `(roleIconPressed)`; with `false` it stays a plain image and takes no focus.
- **Growing field.** `kcBarGrow` on the projected `kcBarField` textarea lets it grow with its text up to `kcBarMaxRows` lines (default 6), then scroll; no resize handle; it only sets height, overflow and resize through the CSSOM and never the text. Start it at `rows="1"` together with `[multiline]="true"` on `kc-bar`.
- **Microphone pressed.** `(microphonePressed)` of `kc-bar` fires on every use of the microphone button (click, Enter or Space; after the speech controller was pressed, not while `microphoneLocked`), so an app can react, for example by focusing its field again, without looking the button up by its DOM class. The class `kc-bar-microphone` stays on the button.
- **Multi-line field.** `kcBarField` already works on a `<textarea>` (Enter sends, Shift+Enter inserts a line break that counts as `Typed`). `[multiline]` (default `false`) of `kc-bar` only sets the frame: the row aligns the icons and buttons to the bottom edge of the field (class `kc-bar-row-multiline`) instead of centring them. Growth of the textarea (rows, maximum height) stays the app's styling, from the global tokens.
- **Screenshot gate.** Before anyone reports a bar as done: run `npm run bar-gallery` in `demo/CogiArt.Common.Demo.Ui` and look at the six PNGs (`bar-gallery-light`, `-dark`, `-hint-light`, `-hint-dark`, `-narrow-light`, `-narrow-dark`; the real `kc-bar` in listen, write and conduct, with and without the microphone hint). Output default `demo/CogiArt.Common.Demo.Ui/artifacts/bar-gallery` (git-ignored); details in the README of the demo.
- **Slots.** Directives for projected content: `kcBarAbove`, `kcBarStatus`, `kcBarSegments`, `kcBarReplace`, `kcBarFieldActions`,
  `kcBarTrailing`, `kcBarBelow`, `kcBarTranscript`; the field itself goes into the default slot. The frame draws the speech message and
  the unreachable hint itself, next to whatever the app projects into `kcBarStatus`; an app that draws its own microphone hint sets
  `[ownSpeechMessage]="false"` (default `true`).
- **Hiding controls.** An app without a shell has nothing to move, fold or toggle: `[showGrip]`, `[showFold]` and `[showConversation]`
  (all default `true`, so nothing changes for existing users) set to `false` do not render the grip with its hint (no `moveStarted`,
  `pointerMoved`, `movedBy` or `moveReset` can fire), the fold button or the conversation toggle; they are not merely hidden by CSS.
- **Roles, tokens and icons.** `role` is `listen`, `write` or `conduct` (`KcBarRole`; `KC_BAR_ROLE_STYLES` holds token, class and icon of
  each). The role colours (bar border, circle ring, panel stripe) are the tokens `--kcRoleStripeListen`, `--kcRoleStripeWrite` and `--kcRoleStripeConduct`. The role icons are the three components above (`KC_BAR_ROLE_STYLES` holds the component class per role).
- **Moving the bar.** The frame moves nothing itself. The grip emits `moveStarted` (`KcBarMoveStart`: `clientX`, `clientY` of the press; it used to carry nothing, so an app that ignores the argument keeps working; there is no keyboard start, the arrow keys only emit `movedBy`), `pointerMoved` and `pointerEnded` (pointer id,
  client position, `cancelled`), `movedBy` for the arrow keys (`KC_BAR_GRIP_STEP` per press), `moveHomeRequested` for Home and `moveResetRequested` for a double
  click. `moveReset` is **deprecated**: it still emits for both (together with the distinct output), so an existing app keeps working; new code listens to the two distinct outputs. The row is exposed as `rowElement` so the app can measure and place it.
  - An arrow key or Home with Alt, Ctrl or Meta is not handled and not swallowed, so browser and system shortcuts keep working; Shift does not matter.
  - The grip carries `aria-keyshortcuts` for the arrow keys and Home, and its hint `bar.grip-hint` names them in the four languages.
  - The fold angle mirrors under right-to-left (`:dir(rtl)`).
  - The fold button has `aria-expanded="true"` (it exists only while the bar is open) and `aria-controls` pointing to the row (generated unique id per bar); the conversation toggle has `aria-expanded` (= `conversationShown`; no `aria-pressed`, the button shows or hides the transcript) and `aria-controls` pointing to the projected `kcBarTranscript` element (the app's own id is kept, a generated one is set when there is none; no `aria-controls` without a transcript).
- **Panel.** `kc-panel-frame` is the card around a conversation panel: a head with the role icon in the role colour and the name (`role`, `roleName`), the app's own icon commands (slot `kcPanelActions`),
  the optional new-conversation command (`showNew`, output `cleared`) and the close cross (output `closed`, also on Escape inside the
  panel), and a scroll area that follows new content until the person scrolls up by more than `KC_PANEL_FOLLOW_THRESHOLD` pixels.
  The panel may jump to one entry of another app: render the command only when `KcItemJumpService.offered()` (on `/panel` that asks
  for the marker property `openItemFromPanel`) and call `jump(role, item)`; the other app is brought up by the shell. A failed jump
  is shown by the frame as an alert. A panel without `kc-panel-frame` shows `KcShellNoticeService.text` (an i18n key) itself and sets
  it to null on dismissal; the library empties it at the next jump and when the page is hidden. The panel never sends an appearance.
  - The app's own commands are best given as data: `actions` (`KcFramePanelAction`: `key`, `label`, `icon` from the bar's symbol names,
    `disabled`), output `actionChosen` with the key. `newLabel` renames the new-conversation command. `fill` makes the card take the
    whole browser window but for a narrow edge, for a panel page of its own.
  - **One panel for several apps.** A frame around the apps may draw card and head itself with `<kc-outer-panel />` from
    `@cogiart/common/frame` (`role`, `roleName`, `state`, `showAll`, `plain`; outputs `asked`, `allAsked`, `escaped`) and put the apps
    inside it. An app takes part with `kcStartApp(root, config, { panelOutside: true })`; the frame passes `chat.panel` when it mounts
    the app and finds `panelOutside: true` in its handle. The app's `kc-panel-frame` then draws neither card nor head, takes the place of
    the nearest positioned element (the content of `kc-outer-panel`; put no positioned element between), reports `KcFramePanelState` and
    does the `panel` actions the frame passes to `act`. Clearing and closing run through the app while it reports a state; while `state`
    is null (still loading, or signed out on another page) nobody listens, so the frame closes the panel itself. For an app without
    `panelOutside` the frame sets `plain`: the app draws both itself. The scroll area stays in the app, so each keeps its position.
- **Chat line.** `kc-chat-line` is the shared look of one message, so the conversations of the apps look alike: beside an own message a
  person (`own`), beside an answer the icon of the app's role (`appRole`), a bubble (own messages in the fill colour of the role), the
  time when the app passes one (`time` already formatted, `timeIso`) and, below the bubble, elements marked `kcChatActions`.
  `plain` leaves the bubble away for content with its own surface (a card): it stands beside the symbol, the time below it.
  `roleLabel` is the app's translated name of the speaker, visually hidden for screen readers (global class `sr-only`). Cards, lists,
  scrolling and data stay with the app; the line brings no container and no texts.
- **What the bar cannot attribute.** Typed means "arrived as a typing event", not "proven by a keyboard".
  - Operating-system dictation and input-method voice input arrive as `insertText` or composition events and count as `Typed`.
  - Events dispatched by scripts or browser extensions are not distinguished from the person's own (there is no `isTrusted` check, because the library's own tests dispatch synthetic events).
  - In `divert` mode undo, redo and format commands are dropped (their input types are not typing and are cancelled).
  - `adopt(..., Typed)` is allowed by the design; the app that announces a write as `Typed` takes the responsibility for it.
- **Origins are mapped by the app.** The library only tags text as Typed, Dictated, Heard or Foreign. What an app does with that is its own
  choice; Ratio, for example, maps Dictated to speech and Foreign to pasted.
- **Kept internal** (not exported): the typed-input helpers and constants, `CompositionState`, `TextInsertion`, and the other constants
  of the frame (key names, phases, ids).
- **Folded circle.** `kc-bar-circle` is the round button the bar unfolds from: the icon of the active role inside, a ring in the stripe colour of the role, inputs `role` and `roleName` (the app's own name; the accessible name comes from `bar.circle-open`, for example "Ianus, role Ratio, open the bar"). It is a real button: a click or Enter/Space emits `opened`; a press that moves more than `KC_BAR_CIRCLE_DRAG_THRESHOLD` (4 px, exactly 4 px is still a click) emits `dragStarted`, `dragMoved` and `dragEnded` (same pointer shape as the grip) and never `opened`. The circle does no window logic and holds no position; shell or app places and unfolds.
- **Docked bar.** `kc-bar-dock` floats the bar at the bottom of the main area (right of the rail, above the footer, at most 880 px; up to 639 px the full width). Inputs `role`, `roleName`, `overDialog` (lifts it above an open dialog); outputs `folded`, `unfolded`; public `shown`, `collapsed`, `overlaySide`, `expand()`, `fold()`, `refit()`. Slots are templates: `*kcBarDockContent` (a `kc-bar` or a composer holding one), `*kcBarDockAbove` (notices and small buttons), `*kcBarDockOverlay` (conversation or bubble, above the bar, below it near the top; `--kcBarDockOverlaySpace` says how much room there is). A `kc-bar` inside connects its grip and fold command by itself; the app only sets `showGrip`, `showFold` and `canFold`. **Never shown** in a window of the desktop client (client marker) and on `/bar` and `/panel`: there nothing is drawn and no template is created. Place and folded state are stored per app (`<prefix>assistant-bar-offset`, `<prefix>assistant-bar-collapsed`). The room below the page (`barSpace` of `kc-app-frame`) stays the app's choice.

## How long conversations are kept

One setting of the owner for all linked apps, kept by the house (the AppLink source): 5, 30, 92 (default), 180 or 365 days,
counted from a conversation's last message. It covers conversations and questions; drafts and filed documents stay.

A longer time counts at once. A shorter one waits 24 hours and can be taken back until then; a new shorter request replaces the
waiting one and waits anew.

When a shorter value starts to wait, the house tells the owner by a security notice (`ConversationRetentionShortened`, with the
number of days), if it takes notices; the notice stays when the value is taken back.

**In every app** (registered by `AddCogiArtCommon`; an own host without it calls `services.AddCogiArtCommonConversationRetention()`):

```csharp
IConversationRetention retention;                                    // singleton

int? days = retention.Days;                                          // texts and pages
DateTime? cutoff = retention.ExpiredAtOrBefore(nowUtc);              // hiding only
DateTime? fresh = await retention.ExpiredAtOrBeforeFreshAsync(nowUtc, cancellationToken); // whatever removes anything
```

**Null means the value is not known: nothing is expired and nothing may be deleted.** Never replace it by a default.
A conversation is gone when its last message is at or before the cutoff. Tests use `new FixedConversationRetention(days)`.

**In the house:**

```csharp
services.AddCogiArtCommon<AppDbContext>(options => options.ConversationRetention.Enabled = true);
modelBuilder.ApplyCogiArtCommonConfigurations(... | CogiArtCommonAreas.ConversationRetention);   // and a migration
app.MapCogiArtCommonConversationRetention((route, kind) => /* the app's policy */);
```

```html
<kc-conversation-retention-card />
```

Routes: `GET api/conversation-retention`, `PUT` with `{"days": 180}`, `DELETE api/conversation-retention/pending`
(409 with a problem text when nothing waits).

**Apps that follow a house** (linked, or sign-in only) ask the section `conversation-retention` (the value in force, with a
mark saying whether the owner chose it; right: the AI providers). The 24 hours of a shortening belong to the house. The app
keeps the last valid value and since when its link answers. A deletion run (`ExpiredAtOrBeforeFreshAsync`, at most 3 seconds)
deletes by:

| What the house says now | Days |
|---|---|
| a chosen value, longer than or equal to the kept one | that value |
| a chosen value, shorter | that value once the link has answered for 24 hours, else the kept one |
| a value nobody chose, or any value while the link is in preview | the longer of kept and said |
| no link, revoked, not granted, not offered, a bare 404 | the longer of kept and 92 |
| nothing usable (unreachable, timeout, 5xx, 401, damaged, not a choice) | 365, for this run only |

Kept is the longer of the stored row and memory, 92 when nothing was ever kept. A shorter value is held only once stored. A
damaged row counts as 365, the link as new, and is written again with the next value. A row that cannot be read at all, with
nothing held, deletes nothing, except by 365 when the house is silent or says 365. The kept value survives a disconnect, an
owner reset and the way back from the house. Restoring the house from a backup brings back the setting of that time: check it
before the apps run again. Restoring an app from a backup brings back its old kept value; pair it again if its link no longer
fits. `Days` and `ExpiredAtOrBefore` show the kept value, without a link at least 92: they are for hiding, never for removing.
A house that is gone for good means 365 until the owner disconnects the app.

**A sign-in-only app** (`SignInOnlyEnabled`) follows the house only once it says where to keep the value; without it, it keeps
92. It registers `services.AddCogiArtCommonKeptConversationRetention<AppKeptConversationRetention>();`, adds
`modelBuilder.ApplyConfiguration(new KeptRetentionConfiguration());` and a migration:

```csharp
public sealed class KeptRetention
{
    public int Id { get; set; }

    public byte[] Content { get; set; } = [];
}

public sealed class KeptRetentionConfiguration : IEntityTypeConfiguration<KeptRetention>
{
    public void Configure(EntityTypeBuilder<KeptRetention> builder)
    {
        builder.ToTable("kept_conversation_retention");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(row => row.Content).HasColumnName("content");
    }
}

public sealed class AppKeptConversationRetention(AppDbContext context) : IKeptConversationRetention
{
    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) => context.Set<KeptRetention>().AsNoTracking()
        .Where(row => row.Id == 1).Select(row => row.Content).FirstOrDefaultAsync(cancellationToken);

    public async Task ChangeAsync(Func<byte[]?, byte[]?> change, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended('kept_conversation_retention', 0))", cancellationToken);
        if (change(await ReadAsync(cancellationToken)) is { } content)
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO kept_conversation_retention (id, content) VALUES (1, {content}) ON CONFLICT (id) DO UPDATE SET content = EXCLUDED.content",
                cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
```

A table of its own, apart from anything that is deleted with another setting. A read or write that cannot be completed throws.
The library asks at start and every `AppLink.CheckInterval`, for this one section only.

## Integration into an app

The layout below assumes the app repo holds the Angular project and the API project as subfolders, with this repo as a git
submodule at `<app repo>/common/`, with this repo's content directly inside `common/`. If an app nests it one level deeper (e.g.
`common/CogiArt.Common/`), every path below gets that extra level (`../common/CogiArt.Common/CogiArt.Common.Ui/src/*` and so on).

### 1. Submodule

```
git submodule add https://github.com/CogiArt/CogiArt.Common.git common
git -C common checkout <commit>      # pin a reviewed commit
git add common && git commit
```

Update the pin with `git -C common fetch && git -C common checkout <new commit>`, then commit the submodule change. **Never run
`npm ci` inside `common/CogiArt.Common.Ui`.** If that folder has a `node_modules`, the library resolves its own copy of Angular and the
app ends up with two copies.

### 2. Angular: path mapping (the library uses the app's packages)

`CogiArt.Common.Ui/package.json` declares `"sideEffects": false` (no library file runs code at import time), so the bundler drops what an app does not use from the barrels.

The library sources import `@angular/core`, `@angular/core/rxjs-interop`, `@angular/common`, `@angular/common/http`,
`@ngx-translate/core`, `rxjs`, `@fortawesome/angular-fontawesome`, `@fortawesome/free-solid-svg-icons`, `@angular/forms` and
`@ng-bootstrap/ng-bootstrap` directly (`@angular/common`, `@angular/core/rxjs-interop` and the two FontAwesome packages
came with the speech area, `@angular/forms` and `@ng-bootstrap/ng-bootstrap` with the dialogs and inputs the LLM area needs (only
through the secondary entries `@cogiart/common/core/forms` and `@cogiart/common/core/dialog`, which `llm` and `mcp` use; an app that
imports none of these four may leave the two mappings out); the app needs these packages in its own `package.json`, versions as in
`CogiArt.Common.Ui/package.json`, and ng-bootstrap's `@popperjs/core` and the `@angular/localize/init` polyfill). They live outside the
app folder, so the app must map these imports to **its own** `node_modules`. This is proven by the demo
(`demo/CogiArt.Common.Demo.Ui`) and the fresh-clone script:

- `tsconfig.json` (used by `ng test`): only the type files.

  ```jsonc
  "importHelpers": false,
  "paths": {
    "@cogiart/common/*": ["../common/CogiArt.Common.Ui/src/*"],
    "@angular/core": ["./node_modules/@angular/core/types/core"],
    "@angular/common": ["./node_modules/@angular/common/types/common"],
    "@angular/core/rxjs-interop": ["./node_modules/@angular/core/types/rxjs-interop"],
    "@fortawesome/angular-fontawesome": ["./node_modules/@fortawesome/angular-fontawesome/types/angular-fontawesome"],
    "@fortawesome/free-solid-svg-icons": ["./node_modules/@fortawesome/free-solid-svg-icons/index"],
    "@angular/common/http": ["./node_modules/@angular/common/types/http"],
    "@ngx-translate/core": ["./node_modules/@ngx-translate/core/dist/index"],
    "@angular/forms": ["./node_modules/@angular/forms/types/forms"],
    "@ng-bootstrap/ng-bootstrap": ["./node_modules/@ng-bootstrap/ng-bootstrap/types/ng-bootstrap"],
    "rxjs": ["./node_modules/rxjs/dist/types/index"]
  }
  ```

- `tsconfig.app.json` (used by `ng build`/`ng serve`): the same entries, each with the browser JS file as a second path, e.g.
  `"@angular/core": ["./node_modules/@angular/core/types/core", "./node_modules/@angular/core/fesm2022/core.mjs"]`,
  `"rxjs": [".../rxjs/dist/types/index", "./node_modules/rxjs/dist/esm/index.js"]` (see `demo/CogiArt.Common.Demo.Ui/tsconfig.app.json` for all ten; the four added with the speech area point to
  `@angular/common/fesm2022/common.mjs`, `@angular/core/fesm2022/rxjs-interop.mjs`,
  `@fortawesome/angular-fontawesome/fesm2022/angular-fontawesome.mjs` and `@fortawesome/free-solid-svg-icons/index.mjs`, the two
  added with the LLM area to `@angular/forms/fesm2022/forms.mjs` and `@ng-bootstrap/ng-bootstrap/fesm2022/ng-bootstrap.mjs`).
- `angular.json`, serve options: `"prebundle": false`. With prebundling on, the bundle contained Angular twice. This only matters
  for an app that uses `ng serve`; an app without a serve target (e.g. one that builds its UI into the API) needs nothing there.
- `importHelpers: false`, otherwise the library files look for `tslib` next to themselves.
- **Entries:** `@cogiart/common/<entry>` maps through the one wildcard line above, also the two secondary entries of `core` (no line
  of their own): `@cogiart/common/core/forms` (`KcPasswordInputComponent`, `KcUsernameHintComponent`; the only importer of
  `@angular/forms`) and `@cogiart/common/core/dialog` (`KC_DIALOG_OPENER`, `openKcDialog`, `KcDialogOpener`, `KcDialogOptions`,
  `KC_LARGE_DIALOG`, `KcConfirmDialogComponent`, `KcConfirmDialogOptions`, `KC_CONFIRM_DIALOG_TITLE_ID`; ng-bootstrap). `core` re-exports
  neither, so an app's first bundle holds no forms and no dialog code until a card that needs them is loaded (guard
  `src/guards/core-entry-lean.guard.spec.ts`). **Breaking (2026-12-18):** these names were exported by `@cogiart/common/core` before;
  an app that provides its own `KC_DIALOG_OPENER` or uses the confirm dialog or password field imports them from the new entries.
  Measured with a probe app that imports only `provideCogiArtCommon` (production build): initial `main` 366.59 kB → 270.11 kB raw
  (94.73 → 71.71 kB transfer).
- **Lazily loaded components have their own entries too (2026-12-18):** `@cogiart/common/core/explanation` (`KcExplanationComponent`),
  `@cogiart/common/core/icons` (`KcIconStarComponent`) and `@cogiart/common/appearance/card` (`AppearanceCardComponent`). `core` keeps
  `ExplanationStateService`, `KcExplanationExtrasInputs` and `KC_EXPLANATION_EXTRAS`; `appearance` keeps its services
  (`PreferenceSyncService`, `DataPreferencesService`), helpers and constants. Neither entry re-exports the components (same guard,
  which also walks `appearance/index.ts`). `KcIconCommandDirective`, `KcTimestampPipe` and `COMMAND_ICONS` stay in `core` (the
  `auth` entry imports them from there). **BREAKING (2026-12-18), new import paths:**

  | Name | Before | Now |
  | --- | --- | --- |
  | `KcExplanationComponent` | `@cogiart/common/core` | `@cogiart/common/core/explanation` |
  | `KcIconStarComponent` | `@cogiart/common/core` | `@cogiart/common/core/icons` |
  | `AppearanceCardComponent` | `@cogiart/common/appearance` | `@cogiart/common/appearance/card` |

  Measured with a probe app (production build, `provideCogiArtCommon` + `ThemeService` + `LanguageService` started in an app
  initializer, recreated for this measurement, not D1's probe): initial `main` 281.68 kB → 146.77 kB raw; with
  `PreferenceSyncService` from `@cogiart/common/appearance` as well 299.58 kB → 150.16 kB raw (79.17 → 43.04 kB estimated transfer).
  Most of the drop is `@fortawesome/angular-fontawesome` and the icon definitions, which only `KcExplanationComponent` pulled into
  the first bundle.

Limits: every new package the library imports needs a line in both tsconfig files, and the JS paths follow the package layout of
Angular 22 and rxjs 7. An npm `file:` dependency with `preserveSymlinks` might be less fragile but has **not** been tried.

### 3. Angular: styles

```jsonc
"styles": ["../common/CogiArt.Common.Ui/src/core/styles/kc-global.scss", "<app styles>"],
"stylePreprocessorOptions": {
  "includePaths": ["../common/CogiArt.Common.Ui/src/core/styles/standard-styles", "node_modules/bootstrap/scss"]
}
```

**Fonts.** `--fontFamilyBase` is Roboto. The library ships it (woff2, latin and latin-ext, weights 400, 500, 600 and 700, about
146 KB; OFL-1.1) so that no app loads a font from a foreign server. An app lists the stylesheet in `"styles"`:

```jsonc
"../common/CogiArt.Common.Ui/src/core/styles/standard-styles/kc-fonts.scss"
```

The build copies the font files into the app's output. The app then removes its own `@fontsource/roboto` imports, lists Roboto
(OFL-1.1) in its third-party licences and ships `core/assets/fonts/roboto/OFL.txt` with them. Other scripts (Greek, Cyrillic,
Vietnamese) and the weight 300 are not included.

`standard-styles` is Auditus' token foundation, apart from one wording change in a comment. Auditus'
`guide-highlight.scss` (start-greeting guide) is app-specific and stays in Auditus. Styles are written only with the global tokens.

### 4. Angular: providers and translations

```ts
provideCogiArtCommon({
  storagePrefix: 'auditus.',          // keeps existing keys auditus.theme / auditus.language
  appName: 'CogiArt Auditus',          // used in texts such as "{{appName}} could not save …"
  supportedLanguages: ['de', 'en', 'fr', 'it'],   // Dictor: ['de', 'en']
  fallbackLanguage: 'de',             // optional, see below
  notifier: AppToastService,          // the app's toast (KcNotifier: error, optional success), see below
  apiBase: '/api',                    // optional, default '/api'
  languageHooks: { changed: lang => … },          // optional
  explanationExtras: MyExplainButtons,            // optional, nothing missing when left out
  micPermissionReset: () => shell.resetMicPermission(),   // optional (KC_MIC_PERMISSION_RESET), see section 6
  speechInputHooks: { beforeRecording: () => shell.pauseMedia() }, // optional (KC_SPEECH_INPUT_HOOKS), see section 6
  openSpeechSettings: () => router.navigate(['/settings/speech']), // optional (KC_SPEECH_SETTINGS_OPENER), see section 6
  spokenTokenPrefixes: ['NAME', 'MAIL'],          // optional (KC_SPOKEN_TOKEN_PREFIXES), see section 6; default none
  llmHooks: { afterAiStep: () => … },             // optional (KC_LLM_HOOKS), see section 7
  llmWebSearch: ['DeepSeek', 'Anthropic'],        // optional (KC_LLM_WEB_SEARCH), see section 7; default none = no web search
  errorHandledByApp: (error: unknown) => error instanceof RecoveryRequiredError
    || (error instanceof HttpErrorResponse && isRecoveryAnswer(error)), // optional (KC_ERROR_HANDLED_BY_APP), see below
}),
importProvidersFrom(TranslateModule.forRoot({
  loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new AppLoader()) },
})),
```

- `kcTranslateLoader` merges the library's area files (de, en, fr, it) first and the app's file last. Where both have a key, the
  app's text wins.
- Server mode: the app may run on another computer than the browser, so no library text says "this computer"; the LLM address texts
  say "the computer running {{appName}}" (de "der Rechner, auf dem {{appName}} läuft"). The i18n guard keeps it so. An app words its
  own required keys (where its speech service runs) the same way when it can run on a server.
- Required app keys: the library does not word app-specific texts. Each area exports its list (`APPEARANCE_REQUIRED_APP_KEYS`:
  `profile.settings.language-hint`; `SPEECH_REQUIRED_APP_KEYS`: see section 6). `missingAppKeys(appTranslations)` (appearance)
  and `missingRequiredAppKeys(appTranslations, SPEECH_REQUIRED_APP_KEYS)` (core) return the keys an app file lacks. Use them in an
  app spec, for every language the app ships (the demo's `src/i18n/demo-translations.spec.ts` does).
- All library HTTP calls go through the app's `HttpClient`, so the app's interceptors (CSRF header, cookies) apply.
- Place `<kc-appearance-card>` (`AppearanceCardComponent` from `@cogiart/common/appearance/card`) where the app wants it (Auditus: profile page). `ThemeService.start()` and
  `LanguageService.start()` run at app start, and `PreferenceSyncService.load()` runs after sign-in.
- `KcNotifier` has `error(textKey)` and an optional `success?(textKey)`; the speech cards confirm a save with `common.saved` only
  when the app offers `success`.
- `ExplanationStateService` (`@cogiart/common/core`, root) holds which collapsible explanations are open (`isExpanded(id)`,
  `toggle(id)`, browser storage key `expandedExplanations` with the app's prefix). The app uses it for explanations of its own pages,
  so library and app explanations share one open/closed state.
- `notifier` takes one of three forms:
  - a ready object: `notifier: { error: key => … }`;
  - a class: `notifier: AppToastService`. The library registers the class and uses the same instance (`useExisting`), so the app's
    toast component and the library share it, and the class can inject what it needs. If the app registers that class itself
    (e.g. a subclass or a value), put its provider after `provideCogiArtCommon` or use the factory form;
  - a factory that runs in the injection context: `notifier: { useFactory: () => inject(AppToastService) }`.

  The library shows its own failures through the notifier (failed load or write of the preferences; a 401 shows nothing, because the
  sign-in page takes over). **The app must not subscribe `PreferenceSyncService.failures` to its notifier any more**, or every error
  is shown twice. `failures` stays available for an app that wants to observe the keys for something else.
- `errorHandledByApp` → `KC_ERROR_HANDLED_BY_APP: (error: unknown) => boolean` (optional, default: the app handles none):
  for an error the app already handles itself (its own recovery or re-authentication prompt), the library shows **no text and no
  toast**. The predicate gets the **raw error** of every failure the library would show or toast (since 2026-12-18; before, only an
  `HttpErrorResponse` reached it), so an app can also mark an error type of its own, e.g. one its recovery interceptor throws instead of
  passing the `HttpErrorResponse` on. It narrows the value itself (`error instanceof HttpErrorResponse`, `instanceof` its own class); a
  predicate that already did so keeps working unchanged. **Breaking (compile time only):** a predicate typed
  `(error: HttpErrorResponse) => boolean` no longer compiles; type the parameter `unknown` and add the `instanceof HttpErrorResponse`
  check. The step still counts as failed: a list shows no load error, a choice goes back to the stored value (speech settings, voice,
  model per task), a form or editor stays open with what was typed (provider save/add, model add, name list), an LLM write that
  answers "done or text" completes without an answer, and discover, import and the model update end as at an ended session. It applies
  to every place the library maps a failed request to a text or toast (preferences, speech, LLM, MCP tokens; recording, microphone
  test, voice), and the raw error is passed there; a provider-lock answer still switches the providers to locked. Not passed: the
  browser's own microphone refusals (`getUserMedia`), which the microphone test shows as a check result, not as an error. Auditus' former recovery-way branch in
  `errorKeyFor` goes here.
- `fallbackLanguage` is the UI language used when neither the browser's stored copy nor the browser language is supported. Order:
  stored copy, then browser language, then `fallbackLanguage`. Default: `'en'` if supported, else the first entry of
  `supportedLanguages`. It must be one of `supportedLanguages`; `provideCogiArtCommon` throws at once otherwise.
- Known limit: each area's text file per language is a lazy chunk of its own (dynamic `import()`), so the build output contains the
  library's chunks for all four languages, also those the app does not offer (about 1 kB or less each). A chunk is only downloaded when its
  language is used, which never happens for a language outside `supportedLanguages`. Leaving them out of the output would need an
  app-specific build setup and is not done.

### 4a. Angular: frame, settings sections and bar wiring

What an app wires itself; the library cannot do it from inside a card.

- **One look.** `kc-global.scss` includes `kc-shared-looks.scss` (an app with its own tokens loads `kc-adopt.scss` instead: role and action colours, command rules, chips and these looks): `.note-grid` and
  `.card-grid` (the one grid of cards, also every `.container-profilline` inside `kc-app-sections`), `.note-excerpt`, `.note-todo`
  with `.note-todo-label`, and `.bell-list`, `.bell-kind`, `.bell-empty` for the bell panel; `.chip.chip-attention` comes with
  `standard-chip.scss`. `kc-section-header` takes a `role` and then wears that role's icon and colour; inside the own section of
  `kc-app-sections` a header is one step smaller. Commands take the `--kcAction*`, `--kcAdd*` and `--kcCheck*` tokens of
  `standard-tokens.scss`: the theme's colours without the frame, the role's colour with it (dialogs included).
- **Leaving a page.** Add `kcUnsavedInputGuard` (`@cogiart/common/frame`) as `canDeactivate` to every route with input that is saved
  by a command or with a value shown only once. It asks "Discard changes?" when a card or a predicate reports unsaved input. Closing
  or reloading the window is covered by `KcUnsavedInputService` without any wiring.
- **`KC_SECTIONS_CONFIG`** (optional): `{ provide: KC_SECTIONS_CONFIG, useValue: { paths: { settings, profile }, hasUnsavedInput: () => … } }`.
  `paths` names the two routes (default `/settings` and `/profile`; `kc-app-frame` takes them as the default of `settingsPath` and
  `profilePath`). `hasUnsavedInput` reports input of the app's own pages; the library's cards report themselves.
- **Main window only:** call `inject(KcSectionJumpService).start()` once, so the client shell can open a settings section in a window
  that never showed settings or profile. Never call it in the bar window. Without a `notifier`, a jump refused for unsaved input is
  said only by `kc-app-sections`, i.e. on the settings and profile page.
- **Bar window only:** register the receiver with `inject(KcHandOverTargetService).register({ check, commit })` (`@cogiart/common/bar`).
  Registering starts listening to the shell; the main window never registers one.
- **Before `takeOver`:** a hand-over carries text and origins (Typed, Dictated) that another app claims. `KcHandOver.provenOnThisPc`
  says whether the shell proved that they arose on this computer. Check it before `takeOver` (or before sending the runs); unless it
  is `true`, do not send the text by itself and treat it as pasted, not as typed or dictated here.
- **Reserved addresses of the shell:** an app that loads one itself runs the navigation through `KcKeepPageService.run(() => …)`
  (`@cogiart/common/core`), so the window does not ask about unsaved input for a navigation that keeps the page.

### 4b. Angular: background requests

Register `kcBackgroundInterceptor` (`provideHttpClient(withInterceptors([..., kcBackgroundInterceptor]))`) and give every request of
your own that runs without the person doing anything (polling, sync, the bell) `{ context: kcBackgroundContext() }`: it then carries
`X-Kc-Background: 1` and the server does not count it as use. Clicks and input never carry it. Without the interceptor the library's
own marks have no effect.

### 5. .NET: project, database, services, endpoints

```xml
<ProjectReference Include="..\common\CogiArt.Common.Api\CogiArt.Common.Api.csproj" />
```

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o => o.SupportedUiLanguages = ["de", "en"]);
// optional: register own ICurrentOwnerId / IUiLanguageChangedHook / TimeProvider BEFORE this call (TryAdd defaults)

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.ApplyCogiArtCommonConfigurations();                       // preferences and speech (speech is on by default)
    // modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm); // with the LLM area, see section 7
    // modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.WithoutSpeech); // speech switched off, see "Optional areas" below
    // the app adds its own foreign keys, e.g. owner_preference.owner_id -> owner_account
}

app.MapCogiArtCommonPreferences((endpoint, kind) =>
{
    // map KcEndpointKind (Read | Write | SecretWrite | Destructive) to the app's policies and filters; pin EVERY kind to the owner
    // session (reads too), e.g. with the Auth area: endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName) (section 11)
    endpoint.RequireScheme("AppOwnerSession");
});
```

- **Optional areas.** Colour scheme and UI language are always there. Speech is **on by default** (`o.Speech.Enabled = true`), the
  LLM area **off** (`o.Llm.Enabled = false`). Both switches must be set **inside the `AddCogiArtCommon` callback** (it also runs on a
  probe instance at registration; a later `Configure` that changes them stops the start with `…EnabledOutsideCallbackMessage`). With
  `o.Speech.Enabled = false` nothing of the speech area is registered (no services, no named clients `local-stt`/`local-cleanup`, no
  speech bridges to the LLM area; the client `cloud-stt` belongs to the LLM area and stays registered with it), `LocalSttUrl` is not checked, `MapCogiArtCommonSpeech` stops with
  `KcSpeechOptions.AreaNotEnabledMessage`, and the app passes `CogiArtCommonAreas.WithoutSpeech` to `ApplyCogiArtCommonConfigurations`
  (no `speech_` table). Combinations: theme + language only (`Speech.Enabled = false`, `WithoutSpeech`); a headless agent app with the
  LLM area and no speech (`Speech.Enabled = false`, `Llm.Enabled = true`, `Llm | WithoutSpeech`); none of them needs a UI entry. The
  existing call `ApplyCogiArtCommonConfigurations()` / `(CogiArtCommonAreas.Llm)` keeps adding the speech tables, so an app that says
  nothing changes nothing.
- **Start check: model and switches must agree.** `AddCogiArtCommon<TContext>` registers a hosted service
  (`CogiArtCommonModelCheckService<TContext>`, so a headless host is checked too) that, at host start, resolves `TContext` in a scope and
  reads only its EF model (no database query). Speech on needs the `speech_` tables, speech off must not have them; the same for the
  LLM area and the `llm_` tables. A mismatch stops the start with an `InvalidOperationException` that names the switch and the fix
  (`CogiArtCommonModelCheck.SpeechWithoutTablesMessage`, `SpeechTablesWithoutAreaMessage`, `LlmWithoutTablesMessage`,
  `LlmTablesWithoutAreaMessage`; both are listed when both areas disagree). Fix: pass the matching `CogiArtCommonAreas` flags
  (`WithoutSpeech` exactly when `Speech.Enabled = false`, `Llm` exactly when `Llm.Enabled = true`) or change the switch.
- Each app keeps **its own DbContext and migrations**. After the first integration, `dotnet ef migrations add` must produce **no**
  change for Auditus, because table, column, index and constraint names are Auditus'. New apps get the tables with their first
  migration.
- Requirements: Npgsql with snake_case naming (EFCore.NamingConventions), `JsonStringEnumConverter` for enums as strings.
- The library contains no policy names and no CSRF assumption; apart from the session routes of the Auth area (setup, sign-in) it has no
  anonymous endpoint. Every endpoint carries a `KcEndpointKind`, and the app decides what each kind requires; with the Auth area on, an
  unprotected owner endpoint stops the server mode (section 11).
- Routes and JSON are identical to Auditus: `GET api/preferences`, `PUT api/preferences/theme`, `PUT api/preferences/language`.
  The API refuses a language the app does not support with 400 and never stores it; the UI falls back to a supported language.
- Refused values: `PUT api/preferences/theme` and `PUT api/preferences/language` answer an unknown theme, an unknown language or a
  language the app does not support with **400** and an ASP.NET `ValidationProblemDetails` (`application/problem+json`):

  ```json
  {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,
   "errors":{"Language":["The field Language is not a language of the web UI."]},"traceId":"…"}
  ```

  The key is `Theme` or `Language`; the text is English and may change. Map the error by status (400) and key, never by text. A body
  that is not valid JSON also gives 400, but with an empty body and no `errors`, so the mapping must cope with a 400 without them.
  (Checked against the demo API on 2026-12-17.)

### 6. Speech (S1: recognition, name list, AI correction, local cleanup, mic test; S2: voice output; S3: model installation)

In both modes (section 10) the library sends a `Permissions-Policy`. With the speech area on its automatic value allows the app's own
page the microphone (`microphone=(self), camera=(), geolocation=()`, since the P3 correction of 2026-12-18), so recording and the
microphone test work without any option; an explicit `o.Hosting.PermissionsPolicy` wins, and a `Permissions-Policy` the app sets on
the answer itself is never doubled.

#### API

```csharp
// optional ports BEFORE AddCogiArtCommon (the library registers its defaults with TryAdd)
builder.Services.AddScoped<ICloudSpeechProviderSource, AppCloudSpeechProviders>();
builder.Services.AddScoped<ISpeechCorrectionModelResolver, AppSpeechCorrectionModels>();
builder.Services.AddScoped<ISpeechGlossaryNameSource, AppGlossaryNames>();
builder.Services.AddScoped<ILlmUsageMeter, AppUsageMeter>();
builder.Services.AddScoped<ISpokenTextFilter, AppSpokenTokenFilter>();      // optional, voice output (S2)
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    builder.Configuration.GetSection("Auditus:Speech").Bind(o.Speech);   // the app's own section (Dictor: its own name)
    o.Speech.BuiltInGlossary = AppGlossaryBuiltIns.All;                  // optional, default empty
});

app.MapCogiArtCommonSpeech((endpoint, kind) => { /* attach the app's policy per KcEndpointKind */ });
```

`o.Speech` (`KcSpeechOptions`): `LocalSttUrl` (default `http://127.0.0.1:5095/`), `ApiKey` (bearer token for Klacks.Stt, only to
that address, never logged), `InstallKey` (Klacks.Stt's **admin** key, used only for model installation, see S3 below), `InstallRecheckInterval` (default 10 min: how often the model list is read while the installation is `NeedsAdminKey` or `Refused`, see S3), `InternalServiceHost` (one container host that counts as "this server" for the default of spoken replies,
only with a key), `CleanupUrl` (empty = no cleanup service), `CleanupModel` (default `openwhispr-text-edit-2b`), `BuiltInGlossary`
(`SpeechGlossaryRule` list; the library ships none because the list holds product names; Auditus passes its
`SpeechGlossaryBuiltIns.All`), `LocalSttAvailable` (default `true`; see "App without a local speech service" below), `Enabled` (default `true`; see section 5,
"Optional areas"), `RequireAppCorrectionResolver` and `RequireAppCloudSpeechProviderSource` (default `false`; see section 9),
`InstallVoiceModel` (default `true`: the installer also installs the voice model) and `AdditionalModelIds` (default empty: further
Klacks.Stt model ids the installer installs; each must look like a model id, `^[a-z0-9][a-z0-9._-]{0,99}$`, and must not be a cloud
model, else the start fails with `KcSpeechOptions.InvalidAdditionalModelIdMessage`). The start fails with `KcSpeechOptions.InvalidAddressMessage` when `LocalSttUrl` is not an absolute
http(s) address without user info, query or fragment. A malformed `CleanupUrl` only means "no cleanup service".

Ports (all optional; without them nothing throws; an app that must bring its own resolver or cloud source makes that fail-closed, see section 9):

The "Library default" column holds for an app **without** the LLM area. With `Llm.Enabled` the library registers two bridges
instead (only where the app registered nothing of its own before `AddCogiArtCommon`): `ICloudSpeechProviderSource` =
`StoredKeyCloudSpeechProviderClient` (keys from `llm_provider_setting`, client `cloud-stt` with the app's `ILlmHttpClientCustomizer`)
and `ISpeechCorrectionModelResolver` = `LlmTaskSpeechCorrectionModelResolver`. **Warning:** that correction model sends the text
**unmasked**; an app with pseudonymisation (Auditus) must register its own resolver.

With the LLM area on (`Llm.Enabled`), the library registers its own `ISpeechCorrectionModelResolver`: it corrects **only** with the
model the owner chose for the task `speech-correction`, and only while that model can answer. Task not declared, no model chosen,
the chosen model switched off or deleted, its provider off, no key or a key that no longer decrypts: no correction (`skipped`, the
text is the recognition with the name list applied). It never falls back to the default or the writing model (owner decision
2026-12-17: dictated text goes only to a model picked for it, and a slow default model would miss the 3-second limit). The task card
shows "Keine Korrektur" as the first choice of this task and the hint "Ohne Modell keine Korrektur".

| Port | Library default | Auditus fills it with |
|---|---|---|
| `ICloudSpeechProviderSource` (usable provider ids; a ready `HttpClient` with base address and auth headers per provider) | none: cloud models show "no key", a chosen one answers 409 `CloudKeyMissing` | its `llm_provider_setting` rows and the guarded `cloud-stt` client configured by `LlmProviderFactory.CreateProvider`; the key never passes through the library |
| `ISpeechCorrectionModelResolver` → `ISpeechCorrectionModel` (`ModelId`, `MasksText`, `Mask`, `MayCarry`, `HasLeftover`, `CompleteAsync`) | none: `correction: skipped` | `IAssistantLlmResolver` (default model), masking = pseudonymisation session, `HasLeftover` = its pseudonym-token regex, thinking off, no streaming |
| `ISpeechGlossaryNameSource` (extra names, only for a model that masks nothing) | none | account display names + frequent mail senders |
| `ILlmUsageMeter` (`MayCallAsync`, `RecordAsync`) for correction and cleanup | unlimited, records nothing | `llm_usage_day` + the daily budget of `auditus_setting` (`AssistantUsageMeter`) |
| `KcSpeechOptions.BuiltInGlossary` | empty | `SpeechGlossaryBuiltIns.All` |
| `ISpokenTextFilter` (`Filter(text, language)`: the last word on what the voice may read; called twice by `SpokenTextPreparer`) | no filter | `SpokenTokenFilter` (pseudonym tokens become a withheld word of the language) |
| `ISpeechPostProcessModelResolver` → `ISpeechCorrectionModel` (only with `o.Speech.PostProcessing = Merged`, see below) | none (with the LLM area: the bridge on task `speech-postprocess`) | not used (Auditus stays `Separate`) |

Endpoints of `MapCogiArtCommonSpeech` (routes and JSON identical to Auditus, plus `correction`):

| Route | Kind | Notes |
|---|---|---|
| `GET api/speech/settings` | Read | never an address or a key |
| `PUT api/speech/settings` | Write | JSON, at most 16384 bytes; 400 keys `Engine`, `ReplyVoice`, `RecognitionModel` |
| `GET api/speech/status` | Read | `{ engine, ready, reason, chosenModel, missingModels?, localRecognition? }`; `localRecognition` is `true` when recordings go to the configured speech service and missing with a cloud model or speech off; reads Klacks.Stt's model list (at most every 30 s, shared with the voice route); `chosenModel` is the state of the installer |
| `POST api/speech/models/install` | Write | `{ modelIds }`, only ids of `missingModels`; 202; 400 `ModelIds`, 409 speech off or no local service; refused to a recovery-code session, proven at the house; see S3 |
| `POST api/speech/transcribe?language=..&correct=true&localOnly=true` | Write | raw `audio/wav` (PCM mono 16 bit) up to 10 MiB; `localOnly=true` refuses a chosen cloud model (409, kind `LocalOnly`) before anything is sent; 409 / 429 (+ `Retry-After`) / 502 with `{ kind }` |
| `GET api/speech/glossary` | Read | `{ builtIn, own }` |
| `POST api/speech/glossary` | Write | 201 with the entry; 400 `Term`/`Mishearings`, 409 full (100 entries) |
| `PUT api/speech/glossary/{id}` | Destructive | rewrites stored data; 404 unknown |
| `DELETE api/speech/glossary/{id}` | Destructive | 404 unknown |
| `POST api/speech/synthesize` | Write | JSON `{ "text", "language" }`, at most 4096 bytes; answers `audio/wav` (PCM mono 16 bit), 204 when nothing speakable is left; 415 not JSON, 413, 400 keys `$`/`Text`/`Language` (prepared text over 800 chars: `Text`); 409 / 429 (+ `Retry-After`) / 502 with `{ kind }` like the transcription |
| `GET api/speech/voice` | Read | `{ ready, reason, spokenReplies, replyVoice, models }`; refreshes the model list (at most every 30 s) and checks that Klacks.Stt lists the voice |

The recognition model detects the language itself and can write a short word in another script. For a spoken language of Latin script
(de, en, fr, it) no Cyrillic or Greek letter reaches the text (`LatinScriptSpeechRule`): known short answers become the word of that
language (German "Я" → "Ja"), other letters are transliterated. A German answer of one
word that the model wrote in English becomes German again (`ShortAnswerRule`: "Yeah." → "Ja."); a sentence is never changed that way.

The transcription answer is `{ "text": "…", "beforeCleanup": "…" (only when the cleanup changed the text), "correction":
"corrected" | "uncorrected-timeout" | "uncorrected-error" | "skipped" }`. `correct=true` is what the input bar sends; the microphone
test sends without it and always gets `skipped`. Cleanup and AI correction share **one deadline of 3 s**
(`SpeechPostProcessingLimits`), counted from the end of the name list: the cleanup gets all of it, the correction what is left, and is
not started (`uncorrected-timeout`) when less than 500 ms is left; a step that ignores its cancellation is cut off at the deadline. A
cleanup that changed the text means the correction does not run. On any failure the text is the recognition with the name list
applied. Output tokens are capped at `min(fixed cap, ceil(chars / 3) × 2 + 32)` (1024 correction, 512 cleanup).

Every transcription writes one Information line (numbers and ids only, never audio, text, term, key or address):

```
Speech transcription: {TranscribeMs} ms, cleanup {CleanupMs} ms, correction {CorrectionMs} ms, audio {AudioSeconds} s, outcome {Outcome}, correction {Correction}, model {ModelId}, correction model {CorrectionModelId}
```

`CorrectionModelId` is the model the correction asked, also when that model ignored its cancellation and was cut off at the shared
deadline (`uncorrected-timeout`); `-` only when no model was asked (none chosen or resolved, or less than 500 ms left).

#### Merged post-processing (`speech-postprocess`, owner decision O1 2026-12-18)

An app chooses per installation how a recognised text is post-processed, with `o.Speech.PostProcessing`
(`SpeechPostProcessingMode`):

- `Separate` (**default**; an app that sets nothing is unchanged, Auditus keeps it): local cleanup service, then the AI correction of
  `ISpeechCorrectionModelResolver` (the app's own, e.g. Auditus' pseudonymising one, or the bridge on task `speech-correction`).
- `Merged` (Dictor): **one** call smooths (fillers, stutters, repeated words) and corrects (mishearings, names of the name list) with
  the model of `ISpeechPostProcessModelResolver`. With the LLM area that is the bridge `LlmTaskSpeechPostProcessModelResolver`: only
  the model the owner chose for the task `speech-postprocess` (`LlmTaskKeys.SpeechPostProcess`), **never the default model** (like
  `speech-correction`; `LlmTaskRegistry` refuses the fallback for both, the task list marks both "fast model recommended"). The local
  cleanup service and the correction resolver are **not** asked. Without the LLM area the default is `NoSpeechPostProcessModel`.

Merged behaviour, decided from how `speech-correction` behaves unset:
- the owner's **AI correction switch** (`aiCorrection`) starts the merged call; the cleanup switch has no effect (the speech card hides
  it and renames the AI switch "Mit KI glätten und korrigieren nach der Aufnahme");
- **no model chosen** (task not declared, no row, model off/deleted, provider off, key missing or unreadable): no call, `correction:
  "skipped"`, the text is the recognition with the name list applied — no smoothing, no correction. The speech card says this
  plainly in merged mode (`settings.speech.post-process.note`), and the task card says it while the task has no usable model
  ("Keine Nachbearbeitung" / `ai-settings.task.no-postprocess-hint`);
- one budget: the merged call gets the whole 3 s deadline; on timeout `uncorrected-timeout` and the text of the name list; a refused or
  failed answer `uncorrected-error`; `corrected` when the model looked at the text;
- `beforeCleanup` is the text of the name list when the merged call changed the text (so the input bar's "Original einsetzen" brings
  the raw text back), otherwise absent;
- the duration line is unchanged: `cleanup 0 ms`, the merged call's time in `correction … ms` and its model in `correction model`;
- prompt: one fixed system text (smooth + correct, user message is data, keep language, meaning, negations, numbers, return only the
  text, no reasoning), the same data block as the correction (language, terms, transcript), temperature 0, thinking off, no stream,
  output cap `min(1024, ceil(chars / 3) × 2 + 32)`;
- an answer is taken only when `SpeechPostProcessGuard` accepts it: the correction guard as is, or the correction guard after the
  filler words of the language (`SpeechFillerWords`: German = the cleanup guard's list; en/fr/it small lists of pure sounds) were taken
  out of both texts, or for German the cleanup guard (repetitions, self-corrections). Numbers and negations can never change. **Limit:**
  a self-correction in en/fr/it ("at 15, no, at 30") is only taken while it stays within the correction guard's bounds.

What an app sets for the merged path (Dictor):

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Speech.PostProcessing = SpeechPostProcessingMode.Merged;
    o.Llm.Tasks = [new KcLlmTask("writing", "app.task.writing"),
                   new KcLlmTask(LlmTaskKeys.SpeechPostProcess, "ai-settings.task.label.speech-postprocess")];  // in place of speech-correction
});
```

**Carrying over an existing `speech-correction` choice** (decided: a one-time data migration the app runs; the library exposes the
statement, never runs it). In the app's next EF migration:

```csharp
migrationBuilder.Sql(LlmTaskModelCarryOver.SpeechCorrectionToPostProcessSql);
```

It renames the `llm_task_model` row `speech-correction` → `speech-postprocess` only while no `speech-postprocess` row exists, so a
choice already made there is never overwritten and nothing is lost; run again it changes nothing (the source row is gone), so a later
"no model" of the owner stays. A resolve-time read was rejected (deleting the post-processing choice would silently re-inherit the
correction model, and the task list would disagree with the resolver). An app that switches back to `Separate` picks the correction
model again.

Every synthesis writes one Information line as well (numbers and ids only; `Outcome` is `ok`, `nothing`, `too-long` or the failure kind):

```
Speech synthesis: {SynthesizeMs} ms, prepared {PreparedChars} chars, audio {AudioSeconds} s, outcome {Outcome}, voice {VoiceId}, model {ModelId}
```

Voice output (S2): the library sends per sentence only `input`, `voice` and `language` to Klacks.Stt's `v1/audio/speech` (no model
field, no `speed`), so a synthesis changes nothing global on a shared server; the voice check only reads `v1/models`. Limits: synthesis
45 s, voice check 5 s. A busy server answers 429 with `Retry-After` and `{kind:"Busy"}`; the UI stops and never retries by itself.
The app's assistant skills `SetReplyVoice`/`SetSpokenReplies` call `SpeechVoiceSettingsService` (`SetReplyVoiceAsync(voice)` returns
the voice before the change and throws `ArgumentException` for a voice outside `SpeechVoiceIds.All`; `SetSpokenRepliesAsync(on)`
returns the switch before the change); there is no route for them, and the skills, their texts and knowledge stay in the app.

**Nothing is downloaded without a yes.** `o.Speech.AutoInstallModels` is **`false` by default**: the installer then only lists the
models, the state is `NotInstalled` (kind `ModelsNotInstalled`) while a needed one is missing, and none of its triggers (app start,
saving the speech settings, the switch for spoken replies, taking shared settings, a changed model list) posts an installation. The
speech settings card shows the missing models with size, source and licence; its button sends `POST api/speech/models/install`, and
only those models are posted, **one attempt per request** (a failure is shown in the status as `ServiceError` (Klacks.Stt's
`download_failed`, also a wrong checksum), `Unreachable`, `NeedsAdminKey`, `Refused` or `UnknownModel`, and is not retried by
itself). The yes lives in memory: after a restart the owner asks again. A server that shall install by itself sets
`AutoInstallModels = true` (the demo and the Linux check do); everything below about installing by itself applies to that case.
Model installation (S3): with the speech area on, `AddCogiArtCommon` registers a hosted service (`SpeechModelInstallService`) that
installs the models the app needs on Klacks.Stt: the chosen local recognition model (none while a cloud model is chosen), the voice
model (`InstallVoiceModel`) and `AdditionalModelIds`, in that order, each with one `POST v1/models/{id}` (no body, limit 45 min, only
models the list does not show yet). It runs at start, after every saved speech setting (`SpeechSettingsService` wakes it) and when the
model list of the status or voice route changed; a failed pass is tried again after 30 s, doubling up to 6 h, a pass with an
installation still running elsewhere after 30 s, and with the engine off or `LocalSttAvailable = false` it does nothing and looks again
every 5 min. It only installs: it never uninstalls, never sets a default model of Klacks.Stt and changes nothing else, so several apps
can share one Klacks.Stt; a second caller of the same model waits on Klacks.Stt and gets 200, and a 409 would count as "still
running", not as an error. A chosen Ribbon model that cannot be installed is followed by Parakeet (Auditus' fallback). The installer
owns the install state (`chosenModel` of the status route, `models` and the reasons `ModelsInstalling`/`ModelsInstallRetrying`/
`ModelsInstallNeedsAdminKey`/`ModelsInstallRefused` of the voice route); the model list read by those routes only updates the installed
set.

**Installation key (least privilege).** A Klacks.Stt with keys accepts an installation only with its admin key. The installer sends
`o.Speech.InstallKey` and nothing else on `POST v1/models/{id}`; listing, transcription and voice send `o.Speech.ApiKey` (a client key).
There is no fallback from one to the other. **Without `InstallKey` the installation is posted without any `Authorization` header**
(never with `ApiKey`), so a Klacks.Stt without keys (the owner's single PC, the Windows bundle) keeps installing by itself; a Klacks.Stt
with keys answers that with 401/403. Set the key **only from the server's configuration** (configuration file or environment, e.g.
`Speech__InstallKey`); the library never stores it in the database, never returns it to the UI and never logs it. States:
- the service answered 401/403 to the installation (with `InstallKey`, or keyless without it) while a needed model is missing:
  `NeedsAdminKey` (409 kind `ModelsInstallNeedsAdminKey`, texts `speech.models.needs-admin-key`,
  `settings.speech.model-needs-admin-key`); no installation is retried by time, and the refused key, or the keyless installation, is not tried
  again in this process (only a SHA-256 fingerprint is kept; a refused key never falls back to keyless): a settings change or a changed
  model list wakes the installer, which then reports `NeedsAdminKey` without posting; a new key needs a restart. Once an admin has
  installed the models the state is `Ready` without any key;
- 404 or another non-success answer that is not 408, 429 or 5xx: `Refused` (kind `ModelsInstallRefused`, texts `speech.models.refused`,
  `settings.speech.model-refused`), likewise not retried by time;
- while the state is `NeedsAdminKey` or `Refused` the installer still asks Klacks.Stt for its model list every
  `o.Speech.InstallRecheckInterval` (default 10 min, at least 1 min; `GET v1/models` with `ApiKey`, never an installation POST): once
  every needed model is listed (an admin installed it by hand) the state becomes `Ready` without a restart or a settings change; a
  failed list keeps the state. A settings change or a changed model list still runs a full pass at once;
- 408, 429, 5xx (`ServiceError`) and no answer: `FailedWillRetry` with the backoff above; a `Retry-After` of such an answer (seconds or
  an HTTP date) lengthens the next wait to that value, never shortens the backoff and is capped at 1 h
  (`SpeechModelInstallRules.MaxRetryAfterSeconds`); 409: still running elsewhere.
Every installation call writes one Information line (ids and numbers only, never an address or a key):

```
Speech model install: {ModelId} {InstallMs} ms, outcome {Outcome}
```

`Outcome` is `Installed`, `InProgress`, `NotAllowed` (401/403), `UnknownModel` (404), `ServiceError` (408, 429, 5xx), `Refused` (any other
answer) or `Unreachable`.
A failed model does not stop the next one; an unreachable service ends the pass. A test host or an app that must not install anything
removes the `IHostedService` registration whose implementation type is `SpeechModelInstallService` after `AddCogiArtCommon` (as
`ModelInstallerRegistration.WithoutModelInstaller` in the test project does).

Outbound HTTP of the speech area (the exact list of every calling file of the library, LLM included, is in section 7): `LocalSttClient` (health, model list, model installation, transcription; named client `local-stt`, with
`LocalSttApiKeyHandler`), `CloudSttClient` (only through the client the app's `ICloudSpeechProviderSource` hands over),
`LocalCleanupClient` (health, completion; named client `local-cleanup`, never a key) and `LocalTtsClient` (synthesis and the voice
check, on `local-stt`). The two named clients follow no redirect, use no proxy, keep and send no cookie, have no own timeout (every
call has its own limit, the answer body included) and no own log lines.

**Outbound cookies and body deadlines (2026-12-18).** Every primary handler the library registers (`llm`, `llm-sync`,
`llm-discovery`, `cloud-stt`, `local-stt`, `local-cleanup`, and since the McpClient area `CogiArtCommon.McpClient.Remote`, section 13) is a `SocketsHttpHandler` with `AllowAutoRedirect = false`,
`UseProxy = false` and `UseCookies = false`: a `Set-Cookie` of a provider or service never comes back on a later request (pinned by
`OutboundPrimaryHandlerGuardTests`, on the wire by `OutboundCookieTests`). Two handlers are the app's and the library cannot switch
them: a primary handler an app returns from `ILlmHttpClientCustomizer.CreatePrimaryHandler`, and the client an app hands over through
`ICloudSpeechProviderSource` (the sample below and the demo build it with `UseCookies = false`; an app must do the same). Every call
that reads an answer has a limit that covers the body, not only the headers (`HttpClient.Timeout` with
`HttpCompletionOption.ResponseHeadersRead` ends with the headers): the speech, model-list, probe and installation calls pass their own
linked limit into the read, the plain model calls read with `ResponseContentRead` under the client's `Timeout` (5 minutes, 30 s on
`llm-sync`), the local cleanup completion runs under the caller's budget (the shared speech-step limit), and a **streamed** model call
(OpenAI-compatible family, Gemini, Mistral, DeepSeek, Anthropic) has an **idle** limit of the client's `Timeout` (`LlmStreamDeadline`):
it runs over the send and an error body and starts again after every line, so a healthy long stream (a long draft of a reasoning
model) runs as long as it keeps sending, with no total cap beyond the caller's token (pinned by `ResponseBodyDeadlineTests`, speech
by `SpeechBodyDeadlineTests`). **BREAKING:** a stream that sends nothing for the idle limit (5 minutes on `llm`) now ends as a provider
error (not as a cancel); before, it hung without end.

For an app's own outbound-HTTP guard: see section 7, "Outbound HTTP: exact files". The library's opt-in outbound address guard
(section 7, "Outbound address guard") covers `cloud-stt` but never `local-stt` and `local-cleanup` (their addresses come only from the
app's configuration).

**App with a single model setting (provider, base URL, key):** `CloudSpeechProviderHosts.ProviderIdFor(baseUrl)` maps the exact host
to the provider id (`api.openai.com` → `openai`, `api.mistral.ai` → `mistral`, `api.groq.com` → `groq`; any other host → null). The
library posts to `{BaseAddress}audio/transcriptions`, so the base address is the provider's API root with a trailing slash
(`https://api.openai.com/v1/`, `https://api.mistral.ai/v1/`, `https://api.groq.com/openai/v1/`). The app builds the client from its own
factory and its own key store, so no key passes through the library:

```csharp
public sealed class AppCloudSpeechProviders(AppModelSettings settings, IHttpClientFactory factory) : ICloudSpeechProviderSource
{
    public async Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken ct)
    {
        var model = await settings.ReadAsync(ct);   // the app's single setting: BaseUrl, Enabled, HasKey
        return model is { Enabled: true, HasKey: true } && CloudSpeechProviderHosts.ProviderIdFor(model.BaseUrl) is { } id
            ? new HashSet<string>([id], StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    public async Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken ct)
    {
        var model = await settings.ReadAsync(ct);
        if (model is not { Enabled: true } || CloudSpeechProviderHosts.ProviderIdFor(model.BaseUrl) != providerId
            || await settings.ReadKeyAsync(ct) is not { Length: > 0 } key)
        {
            return null;
        }

        var client = factory.CreateClient("app-guarded-llm");   // the app's own guarded client (its destination rules apply)
        client.BaseAddress = new Uri(model.BaseUrl.TrimEnd('/') + "/");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return client;                                          // the library disposes it after the call
    }
}

// registration of that client: no redirects, no cookies (a provider's Set-Cookie must not come back)
services.AddHttpClient("app-guarded-llm")
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
```

A setting whose host is not one of the three (a local model server, another provider) names no cloud speech provider; the cloud models
then show "no key".

**App without a local speech service** (`o.Speech.LocalSttAvailable = false`; default `true`, Auditus keeps the default and behaves as
before): `GET api/speech/settings` answers `localModelsAvailable: false` and, in place of a local or missing choice, engine `None`: no
cloud model is taken by itself, the owner chooses one; a local model is refused with 400 `RecognitionModel`; status and transcription
never ask the local address (so no "unreachable"; the status says `NoLocalService` while nothing is chosen, `NotConfigured` once the
owner switched speech off, and `CloudKeyMissing` when the chosen model's provider is not usable);
the voice answers `reason: "NoLocalService"` (synthesize 409 `{kind:"NoLocalService"}`, models
`NotNeeded`) and spoken replies default to off. The settings card then lists only the cloud models (it follows `localModelsAvailable`),
and the voice card says that the app has no voice of its own (`settings.speech.voice-no-local-service`, a library text with
`{{appName}}`).

**Address rules stay in the app, except for keys.** The library checks the shape of `LocalSttUrl`/`CleanupUrl`; it never blocks or
assumes anything about private, LAN or loopback hosts. **Since the security review of 2026-12-18 it refuses to start when a key
(`ApiKey` or `InstallKey`) would go over plain http to another machine**: `LocalSttUrl` with a key must be https, this machine
(loopback, `localhost`), or the declared `InternalServiceHost` while an `ApiKey` is set (Auditus' rule); otherwise the app sets
`o.Speech.AllowKeyOverPlainHttp = true` (same name as the LLM switch) for a trusted network without TLS. **Migration:** an app that
sends a key over plain http to a LAN host, or only an `InstallKey` to its internal host, must set that switch. The cleanup service
never gets a key. Auditus must still keep its other check of `SpeechServiceOptions`:
- **no key over plain http:** now also enforced by the library (see above); Auditus' own check may stay as a second line;
- **cleanup only local:** `CleanupUrl` counts only on a local host (loopback, private network, single-label or `.local` name) and for a
  model whose name does not end in "cloud" (Auditus `LocalModelEndpoint.IsLocal`), because the transcript goes there unmasked;
  otherwise Auditus binds no `CleanupUrl` (no cleanup service, the start goes on).

What else changes for Auditus when it switches to the library:
- the transcription answer gains `correction`, and the log gains the duration line (both new, decision 8.2);
- the post-processing worst case drops from about 6 s (3 s cleanup + 3 s correction) to 3 s;
- **one-time loss of the stored open explanations:** the explanation ids of the speech cards got the `kc-` prefix (`speech-privacy` →
  `kc-speech-privacy`, `glossary-intro` → `kc-glossary-intro`, likewise `speech-model-hint`, `speech-ai-correction-hint`,
  `speech-cleanup-hint`, `speech-pause-hint`), so explanations an owner had opened under `auditus.expandedExplanations` show closed once;
- "Auditus" in the texts became `{{appName}}`; Auditus keeps its wording by passing `appName: 'Auditus'` or overriding the keys.

#### UI (`@cogiart/common/speech`)

- Cards: `<kc-speech-settings-card>`, `<kc-speech-glossary-card>`, `<kc-speech-microphone-test-card>`; each provides its own page
  service. The app places them (Auditus: section "Sprache" of its settings page). The speech settings card is also the place where
  missing models are loaded (see S3), so an app without `AutoInstallModels` has to show it. In an app that only holds the settings
  (`SettingsOnly`) it also offers the voice of the spoken replies, saved with `PUT api/speech/settings`.
- Required app keys `SPEECH_REQUIRED_APP_KEYS`, ten (they name the app's start script, configuration key, example names, where its
  data goes or where its voice runs): `settings.speech.privacy`, `settings.speech.cleanup.not-configured`,
  `settings.speech.glossary.intro`, `settings.speech.glossary.mishearings-hint`, `settings.speech.microphone.hint`,
  `speech.status.unreachable`, and for the voice `settings.speech.voice-privacy`, `settings.speech.voice-replies-hint`,
  `settings.speech.voice-unreachable`, `speech.voice-error.voice-not-installed`.
- `micPermissionReset` → `KC_MIC_PERMISSION_RESET: () => Promise<void>` (optional): the microphone test offers "reset the microphone
  permission and check again" only when the app gives it and the last check found the microphone refused (`NotAllowedError` or `SecurityError`). Dictor
  routes it to its Tauri shell (WebView2 remembers a "Block"); a browser app leaves it out. The library never touches the permission.
- `speechInputHooks` → `KC_SPEECH_INPUT_HOOKS` (optional): `beforeRecording()` runs right before a recording starts, for app extras.
  **Recording stops the voice without any configuration:** `SpeechInputController` calls `SpeechOutputController.stop()` before the
  hook, so the voice is never recorded and a synthesis that answers later is dropped.
- The app's input bar: provide `SpeechInputController` where the bar lives (`providers: [SpeechInputController]`), draw icon, level
  and texts yourself, call `refresh()` when the bar appears and after the speech settings changed (`SpeechSettingsRevisionService`),
  `press()` on the mic icon (switches the talk mode on a computer, records on a phone or tablet), `toggle()` to record/send, and put
  `[kcHoldToTalk]="controller.talkMode()"` on the `<input>` or the multi-line `<textarea>` with `(talkStart)="talk()"`,
  `(talkEnd)="endTalk()"`, `(talkCancel)="cancel()"`, `(textRestored)`. Same rules in both: holding the space bar 300 ms talks, a
  tap types its space at the caret (also mid-text, replacing a selection); a hold takes exactly that space back (a replaced
  selection comes back, selected) and emits `textRestored`; when the text changed otherwise during the hold it is left alone. Enter
  and Shift+Enter are never intercepted, keys during an IME composition are ignored. Subscribe to `transcripts` (`{ text, beforeCleanup, correction }`) and mark the text
  while `uncorrected()` is true, with `speech.correction.uncorrected-timeout|uncorrected-error` as hint (the demo's
  `speech-input-bar` component is a complete example). Never disable the field while `phase()` is `sending`.
- **Local speech service not reachable (never an automatic cloud switch):** the library never switches to a cloud model by itself,
  and there is no timeout fallback and no fallback model setting. When the status says `Unreachable` or a recording comes back 502
  with the kind `Unreachable` (the server answers this kind only for a local model; a cloud model fails as `CloudFailed` or
  `CloudKeyMissing`), `SpeechInputController.localUnreachable()` turns true and `messageKey()` is `speech.error.local-unreachable`
  ("the local speech service on the computer running {{appName}} is not answering; you can choose a cloud model in the speech
  recognition settings"). The recording is not sent again. Show `<kc-speech-local-unreachable-hint>` in place of the message while
  `localUnreachable()` is true: with the app's `openSpeechSettings` (`KC_SPEECH_SETTINGS_OPENER: () => void`) it has a "Choose model"
  button (`speech.local-unreachable.choose-model`) that calls it; without it the hint is text only. The mark goes away with the next
  recording, `clearMessage()` and any other status answer. Other failures (refused, busy, cloud failed, a missing key, an error the
  app handles itself) never show it. The demo's opener scrolls to the speech settings card.
- After the app has sent the text, call `resetCorrection()`: it clears `lastCorrection()` and `uncorrected()`, so the mark does not
  stay on an empty field (it is also cleared when the next recording begins).
- Browser storage (with the app's prefix): `speech-pause-ms`, `talk-mode`, `audio-input-device`, `audio-input-label`, `barge-in`
  (`on`/`off`, default off), `expandedExplanations` (Auditus' existing keys with `storagePrefix: 'auditus.'`).

#### UI voice output (`@cogiart/common/speech`, S2)

- Card `<kc-speech-voice-card>` (spoken replies switch, voice choice of ten, speech interruption switch, state, sample button with stop);
  it provides its own page service. The app places it next to the other speech cards. While the speech models are being installed
  (or will be tried again) it asks the voice state again every 10 s without a spinner (`SpeechOutputController.refreshQuietly`), so
  it reaches ready by itself (S3). While the settings come from a linked app and the card is inside a frame around several apps, it says
  that the voice is chosen in the shared settings and shows no link to the linked app.
- `SpeechOutputController` is **root**, so the card, the app's bar, its message speakers and its explanation buttons share one voice
  and one stop. Signals: `status`, `refreshing`, `enabled` (ready and spoken replies on), `muted`, `speaking`, `answering`,
  `readingKey`, `failureKey`. Playback uses the Web Audio API (no `<audio>` element, so a strict Content-Security-Policy is fine).
  With spoken replies on and a voice that cannot speak (voice not installed, service not answering or refusing, no local speech
  service; not when speech itself is switched off), `prepare` leaves the answer as text and sets `failureKey` to the matching `speech.voice-error.*` text once per
  session; while the models are being installed it sets the calm install hint on every question (Auditus' behaviour). Show
  `failureKey` quietly near the input bar.
  Methods and Auditus' call sites:

  | Auditus | Library call |
  |---|---|
  | `AssistantTurnService` answer events | `prepare()` synchronously in the click/key handler that sends the question, then forward each event: `answer({kind:'begin'})`, `answer({kind:'text', text})`, `answer({kind:'end'})`, `answer({kind:'cancel'})` |
  | greeting speaker | `read('greeting', text, { needsSpokenReplies: true, endsWhenAnswerBegins: false })` or `readAutomatically('greeting', text)` |
  | explanation speaker | `toggleRead(explanationId, text, { needsSpokenReplies: false, endsWhenAnswerBegins: false })` |
  | message speaker | `toggleRead(messageKey, text, { needsSpokenReplies: true, endsWhenAnswerBegins: true })` |
  | sample button | `sample(text)` (the card does it) |
  | stop icon of the bar | `stop()` |

  Answers are read sentence by sentence (one synthesis in flight), only when the voice is ready and spoken replies are on.
- **Mute = the stored "spoken replies" switch** (no second, browser-local mute): `muted()` reads it, `setMuted(muted)` writes it
  (repeats the stored engine, stops the voice at once when muting, refreshes the state and tells the cards), returns a `WriteResult`.
- **Speech interruption (barge-in):** with the card's switch on, the microphone listens while an answer is read (only answers, never a
  sample or a read) and, after 400 ms of speech above the raised threshold, stops the voice and turns into a normal recording that keeps
  the start of the sentence. `SpeechInputController.listening()` says when it listens (draw a mark in the bar). It never asks for the
  microphone permission in the middle of a reply.
- `spokenTokenPrefixes` → `KC_SPOKEN_TOKEN_PREFIXES` (optional, default none): token prefixes the sentence splitter keeps together with
  their digits (Auditus passes `['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF']`).
- Library texts the voice adds: `speech.output.stop|read|read-stop`, `settings.speech.voice-*`, `speech.voice-error.*` (incl.
  `no-local-service`), `settings.speech.barge-in*`. The demo bar (`demo/.../speech-input-bar`) shows a demo answer, stop and the mute
  toggle.

#### UI conversation mode (`@cogiart/common/speech`)

A talk back and forth: hear, send, read the answer aloud, hear again. The library has the loop, the app draws the button and the state.

- **Set up:** provide `KcConversationController` where `SpeechInputController` is provided, and `KC_CONVERSATION_HOST` with a
  `ConversationHost`. Forward the events of the answers to `SpeechOutputController.answer` as always.
- **What the host has to do:**
  - `send(turn)` sends one turn (`text`, `origin` always `Heard`, `language`), or returns `false`; the turn is then dropped. An error it throws ends the mode.
  - `busy` is true while the app works on an answer, also on a typed question: already when `send` returns `true`, and until the answer
    is complete, failed or stopped and, where it is spoken, was given to `answer`. The microphone is closed while it is true, and opens
    again when it turns false. A `busy` that goes false before the reading begins opens the microphone in between: it may hear the
    answer's beginning, and what the person says in that moment is lost when the voice closes it again.
  - Other windows of the app are the app's job, the library knows only its own page: while the mode is on, the app keeps the reading aloud in
    its other windows silent, and `busy` stays true as long as one of them speaks nevertheless.
  - `cardOpen` is true while a card waits for a click; nothing said meanwhile is heard.
  - `stopRun()` ends the running answer.
- **Switches:** `start()` belongs into the click on the button (it opens the audio); `end()` is the same button when the mode is on and
  ends voice, answer and mode. `stopAnswer()` belongs on the stop button (`stopRequested` of `kc-bar`): voice and answer end, what was
  not sent is dropped, the mode listens on. Escape does the same by itself, from anywhere on the page, and does nothing while an input
  method is composing. `kc-bar` still emits `escaped` then: the app must not fold the bar on it while `active()`, a folded bar ends the mode.
- **Show** `state()`, `level()` and `messageKey()`. Every end that is not the person's own switch has a text there, and so has a `start()` that
  returned `false` because of a cloud model or an unfinished dictation. Without a ready recognition (`available()`) `start()` is `false` without one.
- **Only with the app's own speech service:** the mode needs `localRecognition` in the speech status. With a cloud model, or an API too old
  to say it, `start()` refuses. `start()` asks for the status again and the mode ends when the answer names a cloud model or the status cannot
  be read; keep calling `SpeechInputController.refresh()` after the speech settings changed. The server enforces it too: every recording
  of the mode carries `localOnly=true`, so a cloud model chosen elsewhere meanwhile gets nothing. Dictation is not affected.
- **Limits:** a turn of more than two minutes is dropped and ends the mode, so do two minutes without recognised words and 30 minutes in all.
- **`microphoneLocked` of the bar** also keeps the mode's microphone closed. Do not lock it because the mode is on: a dictation the person
  starts ends the mode by itself.

### 7. LLM (providers, models, model sync and its log, model per task, provider lock)

#### API

```csharp
builder.Services.AddDataProtection()                       // the app's job; the library never calls AddDataProtection,
    .SetApplicationName("CogiArt.Dictor")                  // SetApplicationName or PersistKeysTo… and never touches the key ring
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath))
    .ProtectKeysWithDpapi();                               // Windows; other systems need a certificate: .ProtectKeysWithCertificate(certificate)
builder.Services.AddSingleton<ILlmHttpClientCustomizer, AppLlmHttpClientCustomizer>(); // optional, before AddCogiArtCommon
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Llm.Enabled = true;                                   // must be set here (see below)
    o.Llm.SecretPurpose = "CogiArt.Dictor.Secrets.v1";      // no default: the start fails without one; keep the app's existing purpose
    o.Llm.Tasks = [new KcLlmTask("writing", "app.task.writing"),
                   new KcLlmTask(LlmTaskKeys.SpeechCorrection, "ai-settings.task.label.speech-correction")];
    o.Llm.ProviderSettingsLocked = false;                   // true: providers are read-only (403 on writes)
    o.Llm.DeepSeekDisableThinking = false;                  // true: DeepSeek gets thinking: disabled on every call
    o.Llm.AllowKeyOverPlainHttp = false;                    // true: a keyed provider over plain http to another machine is allowed
    o.Llm.MaxResponseBytes = 2 * 1024 * 1024;               // the most the model client "llm" takes of one answer (default 2 MB)
});

modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm);   // the four llm_ tables; must agree with Llm.Enabled

await scope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(cancellationToken); // at start, after migrate
app.MapCogiArtCommonLlm((endpoint, kind) => { /* map KcEndpointKind to the app's policies, as in section 5 */ });
```

- **`Llm.Enabled`** (default `false`): set it **inside the `AddCogiArtCommon` callback**. The area is registered from it (the callback
  also runs once on a probe instance at registration); set later, nothing is registered and `MapCogiArtCommonLlm` throws
  (`AreaNotEnabledMessage`). Off, the app needs no Data Protection, no secret purpose and no LLM tables, and the speech area keeps
  `NoSpeechCorrectionModel`/`NoCloudSpeechProviders`. A speech-only app calls `ApplyCogiArtCommonConfigurations()` without the area and
  gets no `llm_` table.
- **Presets** (`LlmProviderPresets`, stored by `LlmProviderPresetSeeder` disabled and without key, only while no provider is stored):
  OpenAI, Anthropic, Google Gemini, Mistral AI, DeepSeek, Qwen Cloud, Groq (since 2026-12-18, OpenAI-compatible,
  `https://api.groq.com/openai/v1/`, the same id `groq` the cloud speech recognition uses) and Ollama. An installation that already
  stores providers gets no new preset row; the owner adds Groq from the provider discovery (catalogue) or by hand.
- **`SecretPurpose`**: the Data Protection purpose under which provider keys are stored (`DataProtectionSecretProtector`, port
  `ISecretProtector` with `Protect`/`Unprotect`). The app keeps its existing purpose, so stored keys still open. A key that no longer
  opens (other key ring or purpose) makes its provider unusable and is shown, never silently: `GET api/llm/providers` lists the
  provider with `keyUnreadable: true` (`hasApiKey` stays true), `GET api/llm/tasks` names it in `keyUnreadableProviderId` of every
  task that runs on the default or on no model because of it, and the UI says "Schlüssel nicht lesbar – bitte neu eingeben" on the
  provider (opens its edit dialog; plain text while the providers are locked), explains the fallback or the missing model on the task
  and treats the provider as not ready (default-model warning `ai-settings.readiness.key-unreadable`, its models not offered for a
  task). Each check logs an error with the provider id and the exception type, never the key or its ciphertext.
- **Tasks** (`KcLlmTask(Key, LabelKey, FallbackToDefault = true)`): kebab-case keys, at most `LlmTaskKeys.MaxKeyLength` characters,
  each once (start error otherwise). `ILlmProviderFactory.ResolveForTaskAsync(key)` returns the usable model chosen for the task;
  without one, the default model when the task falls back (`FallbackToDefault`), else null. **`speech-correction` and
  `speech-postprocess` never fall back**, whatever the app declares (owner decision 2026-12-17, see section 6). An undeclared key throws `ArgumentException`. A stored choice
  that stops being usable stays stored; a row of a key the app no longer declares is ignored and never deleted.
- **Usable**: model on, provider on, base URL allowed by the endpoint rule, key present when the provider requires one
  (`LlmEndpointPolicy.IsUsable`). `LlmModelUsability.TryOpen` adds "the stored key still opens"; it decides the default and task
  resolve, the task list and `PUT tasks/{taskKey}`. Set-default, the sync and the cloud-speech bridge check `LlmEndpointPolicy` only
  (no decryption), as Auditus' readiness did.
- **Endpoint rule**: https, or plain http to this machine, or plain http without a key; `AllowKeyOverPlainHttp = true` also allows a
  keyed provider over plain http to another machine (a LAN gateway without TLS). `GET api/llm/administration` returns
  `{ providerSettingsLocked, allowKeyOverPlainHttp }`, and the UI applies the same rule. The library blocks no LAN or private address;
  that is the app's customizer.
- **Set-default rule**: only a model that passes `LlmEndpointPolicy.IsUsable` becomes the default (409 otherwise); the default cannot
  be switched off or deleted.
- **Provider lock** (`ProviderSettingsLocked`): creating, changing, deleting and discovering providers answer **403** with the problem
  title `providerSettingsLocked` (`ProviderSettingsLockFilter`, added after the app's own filters, so the app's refusal comes first;
  no fresh-sign-in mark). Models, the sync, the default and the tasks stay writable. The UI hides the provider commands and shows the
  locked note; a page loaded before the lock shows the locked text in its dialog (checked in the demo 2026-12-17) and switches to the
  locked state at once on that 403 (note visible, add/discover/edit/delete hidden, no reload).
- **Answer size cap** (`MaxResponseBytes`, default `2 * 1024 * 1024`, must be > 0 or the start fails with
  `InvalidMaxResponseBytesMessage`): the model client `llm` buffers at most that much (`MaxResponseContentBufferSize`), and its
  outermost handler `ResponseSizeCapHandler` refuses an answer that announces a larger `Content-Length` and wraps every other body in
  a counting stream that throws `LlmResponseTooLargeException` at the first byte over the cap. That covers every read on `llm`: the
  buffered answer, the error body of a stream, and the stream itself, which is **aborted, not drained** (a line without an end cannot
  grow past the cap either). The caller sees only the fixed text `LlmProviderErrorTexts.ResponseTooLarge` ("The provider's answer is
  larger than allowed"): in `LLMProviderResponse.Error` behind each client's usual prefix (generic OpenAI-compatible and Mistral
  "Internal error processing request: ", OpenAI and DeepSeek "<provider name>: ", Gemini "Internal error: ", Anthropic none; tested
  for all six) or as the message of the exception of `ProcessStreamAsync`; never a word of the answer. It is not
  transient (no retry) and no `InvalidOperationException` (DeepSeek's tool-choice retry does not fetch it again). The cap counts the
  **whole body**, on a stream the event framing too (some 100–300 bytes per chunk), so a very long or reasoning-heavy streamed answer
  can reach 2 MB before its text does; raise the option for such a model. The other read paths keep their own caps:
  `llm-sync` (model list and model test call) 4 MB (`LlmHttpClientLimits.SyncMaxAnswerBytes`, the list also through
  `CappedContentReader`), `llm-discovery` (the connectivity probe reads only the status, no body) 64 KB, and `cloud-stt` reads a
  success body only through `SpeechAnswerReader` with `SpeechRules.MaxServiceAnswerBytes` (64 KB; more is `CloudFailed`) and never
  reads an error body, so it needs no second cap. A provider's `GetAvailableModelsAsync`, called by an app on an `llm` client, is
  capped like any other answer there; a catalogue larger than the cap (e.g. a router with thousands of models) needs the sync path.
- **Errors and logs**: a provider's error body is never passed on (it can echo the key, the prompt or account data); every client
  reports a fixed English text chosen by a known marker or the HTTP status. Logs carry ids, counts, status codes, durations and
  exception types, never a key, a protected key, a prompt, an answer or a provider's error text.

Ports (all optional; registered with `TryAdd`, so the app's registration before `AddCogiArtCommon` wins):

| Port | Library default | Auditus fills it with |
|---|---|---|
| `ILlmHttpClientCustomizer` (`CreatePrimaryHandler(clientName, services)`, `CreateHandlers(clientName, services)`, `IsRefusedDestination(exception)`) for the named clients `llm` (5 min, answers capped at `MaxResponseBytes` by `ResponseSizeCapHandler`, outside the app's handlers), `llm-sync` (30 s, + `ResponseObservingHandler`), `llm-discovery` (5 s), `cloud-stt` | `SocketsHttpHandler` without redirect and proxy, no extra handler | its `StoredEndpointHandler`, connect callback and approvals; "discovery always blocks private addresses" |
| `ILlmUsageMeter` (`MayCallAsync(estimatedTokens)`, `RecordAsync(input, output)`) for the sync's test calls and the speech correction | unlimited, records nothing | `AssistantUsageMeter` (daily budget) |
| `ILlmProviderChangeAudit` (`EndpointChangedAsync(providerId, httpContext)`) after a provider's address changed | nothing | `SignInEventRecorder` |
| `ILlmProviderWebSearch` (`SearchAsync(known)`) for the provider discovery | not available | `ProviderWebSearch` (DeepSeek/Anthropic, budget-bound) |
| `ISecretProtector` | Data Protection with `SecretPurpose` | its own registration (the same purpose also protects its mailbox passwords) |
| `ISpeechCorrectionModelResolver`, `ICloudSpeechProviderSource` | the two bridges (section 6) | its own resolver with pseudonymisation; its own cloud source |

Endpoints of `MapCogiArtCommonLlm` (routes and JSON as in Auditus, plus the two task routes):

| Route | Kind | Notes |
|---|---|---|
| `GET api/llm/providers` | Read | never a key, only `hasApiKey` and `keyUnreadable` (a stored key that no longer opens) |
| `POST api/llm/providers` | SecretWrite | locked |
| `POST api/llm/providers/discover` | Write | locked; probes the catalogue hosts through `llm-discovery` |
| `PUT api/llm/providers/{providerId}` | SecretWrite | locked |
| `DELETE api/llm/providers/{providerId}` | Destructive | locked |
| `POST api/llm/providers/{providerId}/models/sync` | Write | |
| `GET api/llm/administration` | Read | `{ providerSettingsLocked, allowKeyOverPlainHttp }` |
| `GET api/llm/usage/today` | Read | `{ counted, day, inputTokens, outputTokens, calls, failedCalls, estimatedCalls }`; `counted` false and zeros while the app does not count |
| `GET api/llm/models` / `POST api/llm/models` | Read / Write | |
| `POST api/llm/models/sync` | Write | test call per new model, asks `ILlmUsageMeter` first |
| `GET api/llm/models/sync-log?limit=` | Read | 1–100 |
| `PUT api/llm/models/{modelId}/enabled` | Destructive | not for the default |
| `DELETE api/llm/models/{modelId}` | Destructive | not for the default |
| `PUT api/llm/models/{modelId}/default` | Destructive | 409 when not usable |
| `GET api/llm/tasks` | Read | `taskKey`, `labelKey`, `modelId`, `effectiveModelId`, `effectiveModelName`, `fastModelRecommended`, `fallbackToDefault`, `keyUnreadableProviderId` (the provider whose unreadable key is why the task runs on the default or on no model; else null) |
| `PUT api/llm/tasks/{taskKey}` | Destructive | `{ modelId | null }`; null deletes the row; 409 when the model is not usable |

Outbound HTTP: exact files. An app's outbound-HTTP guard should list these **files**, not name suffixes. The list is the one
`OutboundHttpGuardTests.The_files_that_send_http_today_are_the_known_clients` pins (pattern
`IHttpClientFactory|HttpRequestMessage|new HttpClient\b|\.SendAsync\(`, checked on 2026-12-18 with `grep -rlE` over
`CogiArt.Common.Api/`, 19 files since the McpClient area; `OpenAiLlmProviderClient` is listed with them because it sends through its base class).
**Every new caller is added to that test list on purpose**, and to the app's list with it.

```
# build or send a request (paths below CogiArt.Common.Api/)
Llm/Clients/Anthropic/AnthropicLlmProviderClient.cs
Llm/Clients/BaseHttpLlmProviderClient.cs
Llm/Clients/DeepSeekLlmProviderClient.cs
Llm/Clients/Gemini/GeminiLlmProviderClient.cs
Llm/Clients/GenericOpenAiCompatibleLlmProviderClient.cs
Llm/Clients/MistralLlmProviderClient.cs
Llm/Clients/OpenAiCompatibleLlmProviderClient.cs
Llm/Clients/OpenAiLlmProviderClient.cs           # sends through its base class; not matched by the guard pattern itself
Llm/Clients/ResponseObservingHandler.cs          # DelegatingHandler of llm-sync: observes the answer, passes the request on
Llm/Clients/ResponseSizeCapHandler.cs            # DelegatingHandler of llm: caps the answer, passes the request on
Llm/Discovery/ConnectivityProbeLlmProviderClient.cs
Llm/Providers/LlmProviderFactory.cs              # creates the named clients, sends nothing itself
Llm/Sync/ModelEndpointLlmProviderClient.cs
LlmSpeech/StoredKeyCloudSpeechProviderClient.cs  # builds the cloud-stt client for the speech area
McpClient/Remote/RemoteMcpServerClient.cs        # the McpClient area's one sender (MCP SDK transport over the named client)
McpClient/Remote/McpClientSessionEndHandler.cs   # DelegatingHandler of the McpClient client: bounds the session-end DELETE, passes the rest on
McpClient/Remote/McpClientCallSendHandler.cs     # DelegatingHandler of the McpClient client: marks when a tool call's body goes out, passes it on
Speech/Cleanup/LocalCleanupClient.cs
Speech/Cloud/CloudSttClient.cs
Speech/Stt/LocalSttApiKeyHandler.cs              # DelegatingHandler of local-stt: adds the bearer key, passes the request on
Speech/Stt/LocalSttClient.cs
Speech/Synthesis/LocalTtsClient.cs

# only name HTTP types (no request is built or sent)
Core/Http/CappedContentReader.cs
Core/Outbound/KcOutboundAddressGuard.cs          # puts the guard's connect step on a primary handler (opt-in, see below)
Core/Outbound/KcOutboundAddressGuardOptions.cs   # its texts name SocketsHttpHandler
Llm/Clients/ILlmHttpClientCustomizer.cs
Llm/Clients/LlmHttpClientLimits.cs
Llm/Clients/LlmHttpClientNames.cs
Llm/Clients/LlmHttpClientSetup.cs
Llm/Clients/LlmStreamDeadline.cs
Llm/Clients/NoLlmHttpClientCustomizer.cs
Llm/Clients/SizeCappedContent.cs
Llm/LlmServiceCollectionExtensions.cs
McpClient/McpClientServiceCollectionExtensions.cs
McpClient/Remote/McpClientHttpClientNames.cs
McpClient/Remote/McpClientHttpClientSetup.cs
Speech/Cleanup/LocalCleanupContract.cs
Speech/Cleanup/LocalCleanupHttpClientSetup.cs
Speech/Cloud/ICloudSpeechProviderSource.cs
Speech/Cloud/NoCloudSpeechProviders.cs
Speech/SpeechServiceCollectionExtensions.cs
Speech/Stt/LocalSttContract.cs
Speech/Stt/LocalSttHttpClientSetup.cs
Speech/Stt/SpeechAnswerReader.cs
```

The second block comes from the looser pattern
`HttpClient|IHttpClientFactory|HttpMessageHandler|DelegatingHandler|HttpRequestMessage|HttpResponseMessage|SendAsync\(|AddHttpClient|SocketsHttpHandler|HttpContent`.

**Outbound address guard (opt-in, A11, 2026-12-18).** SSRF protection for addresses the owner enters at runtime (a provider's
endpoint, a cloud speech address): with it on, a model endpoint can no longer point at cloud metadata (`169.254.169.254`), the
database or Docker internals. **Off by default in both hosting modes**: local AI and local networks are essential, so the library
never blocks private addresses on its own (owner rule). Switch it on in the `AddCogiArtCommon` callback or any later `Configure`:

```csharp
o.OutboundAddressGuard.Enabled = true;                       // null (default) = off; false = off, confirmed
o.OutboundAddressGuard.AllowedPrivateEndpoints = ["localhost:11434", "192.168.1.20:11434", "10.0.5.0/24"];
```

- **Clients:** `llm`, `llm-sync`, `llm-discovery`, `cloud-stt` (the owner enters their addresses). `cloud-stt` is guarded only
  when the library builds it (`StoredKeyCloudSpeechProviderClient` through the LLM area); a client an app hands over through its own
  `ICloudSpeechProviderSource` is the app's and is not guarded. **Not** `local-stt` and
  `local-cleanup`: their addresses are `LocalSttUrl`/`CleanupUrl` from the app's configuration, never from the owner or the database
  (`LocalSpeechTarget`); guarding them would only force every app to allow-list its own sidecar. Not the McpClient area either: it
  keeps its own, stricter rule (`McpClientConnectRule`, unchanged; section 13).
- **Refused** (each resolved address, IPv4-mapped `::ffff:a.b.c.d` and NAT64 `64:ff9b::/96` checked as the IPv4 address they carry):
  loopback (127/8, `::1`), link-local (169.254/16 with the cloud metadata address, fe80::/10), private (10/8, 172.16/12, 192.168/16,
  100.64/10 CGNAT, fc00::/7, fec0::/10), unspecified (0/8, `::`), multicast (224/4, ff00::/8) and reserved: 240/4 with broadcast,
  192.0.0.0/24, 192.88.99.0/24, 198.18.0.0/15, the Azure host address 168.63.129.16, and the IPv6 transition forms that can carry an
  internal IPv4 address, refused as a whole (IPv4-compatible ::/96, SIIT ::ffff:0:0:0/96, local NAT64 64:ff9b:1::/48, Teredo
  2001::/32, 6to4 2002::/16). Literal spellings (`http://127.1/`, `http://0x7f.1/`, `http://2130706433/`, `http://[::127.0.0.1]/`,
  a scope id `fe80::1%25eth0`) are checked as the address they are, never resolved. Public addresses pass. A name with one refused
  address among public ones is refused (every address must pass).
- **Allow-list** `AllowedPrivateEndpoints` (`KcAllowedEndpoint`, checked at the start, a malformed entry stops it with
  `KcOutboundAddressGuardOptions.InvalidEndpointMessage`):
  - **Name entry = trust in that name's DNS.** A host name (`ollama.lan`, `localhost:11434`) matches the request's host (case
    ignored, without a trailing dot, in its IDN/punycode form: `müller.lan` = `xn--mller-kva.lan`, `localhost.` = `localhost`) and
    then trusts the **loopback and private** addresses that name resolves to. Link-local (cloud metadata), unspecified, multicast and
    reserved addresses are never opened by a name entry; they open only through an explicit address or CIDR entry.
  - An address (`192.168.1.20:11434`, `fd00::5`, `[fd00::5]:11434`) or a CIDR network without a port (`10.0.5.0/24`, `fd00::/8`)
    matches each resolved address, also behind a name that is not listed.
  - **Entry without port = every port of that machine** (its database, Docker API, admin pages). A port, when given, must match:
    allowing the Ollama port does not open the database on the same box.
  - Start **warnings** (never a stop): an entry without a port, and a very broad network (IPv4 /8 or wider, IPv6 /16 or wider, e.g.
    `0.0.0.0/0`, `::/0`) (`KcOutboundAddressGuardOptions.FindWarnings`).
  - A host-name entry does not cover a literal address of the same machine (`localhost:11434` does not allow
    `http://127.0.0.1:11434`; list both if both are used).
- **DNS rebinding:** the check runs in the primary handler's `ConnectCallback` (`KcOutboundAddressRule`): the host is resolved once
  per new connection, every address is checked and only checked addresses are dialled (`KcCheckedConnector`, shared with the
  McpClient area). A name that answered an allowed address first and a metadata address later is refused on the next connection.
- **Redirects:** every primary handler of these clients follows none (`AllowAutoRedirect = false`), so no redirect can lead past the
  check; a redirect target would be checked by the same connect step anyway.
- **Refusal:** `KcOutboundAddressRefusedException` (no `IOException`, so nothing retries it), wrapped by the handler in an
  `HttpRequestException`, with the fixed text `KcOutboundAddressRefusedException.RefusedMessage` ("Address not allowed: private
  network; add it to the allowed local endpoints."). A chat or provider model-test error shows it (`LlmProviderErrorTexts.ForException`).
  The model update reports its own category `AddressNotAllowed` (`ModelListOutcome`, `ModelTestErrorKind` = 7, `ProviderSyncSkip`),
  never the app's `DestinationNotApproved`; the UI shows "Address not allowed: private network. … add the address to the allowed
  local endpoints." for a skipped provider and "address not allowed (private network)" in the log (keys
  `ai-settings.sync.skipped.address-not-allowed`, `ai-settings.sync-log.error-kind.address-not-allowed`, de/en/fr/it). The discovery
  probe reports `Unreachable` (it has no such category); cloud speech fails as `CloudFailed`. The log line names the client and the category
  (`KcOutboundAddressCategory`), never the address, the host, the URL or a key.
- **App primary handler:** with the guard on, a primary handler from `ILlmHttpClientCustomizer.CreatePrimaryHandler` must be a
  `SocketsHttpHandler` with `UseProxy = false` (through a proxy the connect step would only see the proxy) and without a
  `ConnectCallback` (the guard adds its own). Any other handler stops the start (`OutboundAddressGuardStartCheck`) and fails closed
  when a client is built (`KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage`), so the guard is never silently skipped.
  `CreatePrimaryHandler` must return a **new instance on every call** (the guard puts its connect step on it; the start check only
  reads its throwaway instance and neither changes nor disposes it). A primary handler the app swaps in by a **later registration**
  (`ConfigurePrimaryHttpMessageHandler` or `ConfigureHttpClientDefaults` on one of the four names) is refused when the client is
  built (`OutboundAddressGuardHandlerFilter`, `KcOutboundAddressGuardOptions.ReplacedPrimaryHandlerMessage`). With the guard off the
  app's handler is used unchanged.
- **Hosting modes:** the guard works the same in both modes. The local mode with the default is exactly as before (no connect step,
  `ConnectCallback` null, a local Ollama on `127.0.0.1` or `192.168.x` is reached). The server mode does **not** switch it on by
  itself; while the LLM area is on and `Enabled` is unset it writes the start warning
  `KcOutboundAddressGuardOptions.ServerModeUndecidedWarning` (set `true`, or `false` to confirm). Recommended for a server: `true`
  with the allow-list of its local AI.
- Pinned by `KcOutboundAddressGuardTests`, `KcOutboundAddressGuardHardeningTests` and `KcAllowedEndpointTests`.
- Demo: `Demo:OutboundAddressGuard` is bound into `o.OutboundAddressGuard` (off unless configured); `Demo:LlmLoopbackOnly=false` drops
  the demo's own loopback-only handler of the LLM clients so the guard alone decides. The Linux kit `deploy/linux-check/` runs with the
  guard on and one allow-listed fake model server, and checks refusals before connect with counting listeners (its README).

#### Daily count of model calls (opt-in)

Off by default. An app that wants the count does all three:

1. `options.Llm.CountDailyUsage = true;` in the `AddCogiArtCommon` callback (next to `options.Llm.Enabled`).
2. `ApplyCogiArtCommonConfigurations(... | CogiArtCommonAreas.LlmDailyUsage)` in `OnModelCreating`.
3. `dotnet ef migrations add LlmDailyUsage` (one table, `llm_daily_usage`) and apply it as the app applies its migrations.

Switch and flag must agree, else the start stops. The AI settings then show today's tokens and calls below the tasks.

- **What is counted:** every call of a client that `ILlmProviderFactory` hands out, and the test calls of the model update. Tokens are
  what the provider reported (cache tokens as input, reasoning tokens as output). Without a report, and for a failed, cancelled or
  timed-out call, they are estimated from the length of the texts and the call is marked estimated. A stream and
  `TestModelAsync` always count as estimates. A failed call counts also when it never reached the provider.
- **What is not counted:** the local cleanup service, cloud speech, key checks (`ValidateApiKeyAsync`; with Anthropic this is a small
  billed request), model lists, clients an app builds itself, and the second request some clients send inside one call.
- **It is not a limit.** `ILlmUsageMeter` is unchanged and independent; the count does not go through it.
- **Cost of counting:** one statement after each call, in a scope of its own; it waits at most 2 seconds, logs the type of a failure
  and drops that call. Rows hold the date and numbers only and are kept 180 days, as long as the sign-in log.
- **The day** is the calendar date of `TimeProvider.LocalTimeZone` when the call was made: the time zone of the server, which in a
  container is UTC unless `TZ` is set. An app with its own zone registers, before `AddCogiArtCommon`, a `TimeProvider` that overrides only
  `LocalTimeZone` (the same provider drives the library's time limits).

#### UI (`@cogiart/common/llm`)

```html
<kc-llm-settings-section>
  <!-- optional: the app's own cards (Auditus: general, polling, briefing) go into the slot below the task card -->
</kc-llm-settings-section>
```

- The section holds the intro, the providers, models, model-per-task and sync-log cards, and their dialogs (opened through
  `KC_DIALOG_OPENER`). Config: `llmHooks` (`KC_LLM_HOOKS`, `afterAiStep()` after a setup step) and `llmWebSearch` (`KC_LLM_WEB_SEARCH`,
  the provider names shown for the web search; empty = no web search offered), see section 4.
- The LLM cards import `@ng-bootstrap/ng-bootstrap` and `@angular/forms` (dialogs, inputs, through `@cogiart/common/core/dialog` and
  `@cogiart/common/core/forms`), so an app that shows them maps both in its two tsconfig files (section 2) and adds `@popperjs/core` and
  the `@angular/localize/init` polyfill (ng-bootstrap needs `$localize`). `core` itself no longer imports either (since 2026-12-18).
- Required app keys (`LLM_REQUIRED_APP_KEYS`, check with `missingRequiredAppKeys`): `ai-settings.intro`,
  `ai-settings.intro-details-title`, `ai-settings.intro-details`, `ai-settings.provider.privacy-title`, `ai-settings.provider.privacy`,
  `ai-settings.provider.empty`, `ai-settings.model.empty`, `ai-settings.model.no-default`, `ai-settings.readiness.lead`,
  `ai-settings.model.sync-hint`, `ai-settings.sync-log.hint` (placeholders `{{shown}}`, `{{kept}}`),
  `ai-settings.sync.skipped.budget-exhausted`, `ai-settings.provider.discover-search-skipped-budget`. They name what the app sends
  where, so the library does not word them. The app also words the label key of each task it declares.
- Search (owner decision O4, 2026-12-18): the providers card and the models card carry `kc-list-search` in their header, between the
  title and the commands (on the providers card beside the discover command, the "refresh" of Klacks): a search input with the
  placeholder "Name eingeben" (`ai-settings.search.placeholder`; en "Enter name", fr "Entrer le nom", it "Inserisci nome") and a
  magnifier button. It filters the shown rows by name (provider name, model name; contains, letter case ignored) in the browser, as
  it is typed, on Enter and on the button; it asks the server nothing. A filter that keeps no row says so
  (`ai-settings.search.no-match`); the empty text, the no-default warning and the plus marking still follow the whole list. The
  search stays while the provider settings are locked (it only reads).
- Models card (owner decision O2, 2026-12-18): the star stays the mark of the default model; a note above the list says that it applies
  only to tasks without a model of their own and names, from `GET api/llm/tasks`, the declared tasks that fall back to it right now
  (`fallbackToDefault` and no own model, or an own model that cannot answer). Tasks that never fall back (`speech-correction`,
  `speech-postprocess`) are never named; with none left it says that every task has its own model, and an app that declares no
  falling-back task gets only the first sentence. Texts `ai-settings.model.default-scope*`; the task labels are the app's label keys.
- Task card: a falling-back task offers "Standardmodell (<name>)" first; `speech-postprocess` offers "Keine Nachbearbeitung" and,
  while it has no usable model, says "Ohne Modell bleibt der Text wie erkannt: keine Glättung, keine Korrektur" (same rule as below);
  `speech-correction` offers "Keine Korrektur" and, only while
  no usable model of its own answers (`effectiveModelId` null), says "Ohne Modell keine Korrektur" (another non-falling-back task:
  "Kein Modell", with its hint under the same rule). `speech-correction` also says "schnelles Modell empfohlen";
  models matching the slow pattern list (o-series, `*-reasoner`, `*thinking*`) are marked "langsam (Denkmodell)", a hint only. A
  stored model that is switched off shows "<model> ist deaktiviert" next to what answers instead. When `keyUnreadableProviderId` is
  set, the row says instead that the key of that provider cannot be read and that the default model answers or the task runs without
  a model (`ai-settings.task.key-unreadable-fallback` / `-no-model`).

#### Auditus integration notes

- Same tables, columns, routes, JSON and i18n keys; with every task inheriting, Auditus behaves as today, except for the points below.
- `ISecretProtector` becomes the library interface; Auditus keeps its registration with purpose **`CogiArt.Auditus.Secrets.v1`** and
  app name `CogiArt.Auditus` (unchanged), because the same purpose protects its mailbox passwords.
- **Deviation:** a provider's error text is no longer passed on raw (fixed English texts instead). Anything that showed or matched the
  upstream words (Auditus' model test result, the DeepSeek `tool_choice` fallback) now sees the fixed text.
- **Set-default rule** unchanged (only a usable model, 409 otherwise, the default cannot be off or deleted), but "usable" now honours
  `AllowKeyOverPlainHttp` (Auditus leaves it `false` = today's rule). `PUT …/default` and `PUT tasks/{taskKey}` are `Destructive`.
- **LAN blocking** moves out of the library: Auditus' `StoredEndpointHandler`, connect callback, approvals and "discovery always
  blocks private addresses" go into its `ILlmHttpClientCustomizer`. `ProviderWebSearch` → `ILlmProviderWebSearch`,
  `SignInEventRecorder` → `ILlmProviderChangeAudit`, `AssistantUsageMeter` → `ILlmUsageMeter`; `AssistantLlmResolver` calls
  `ResolveForTaskAsync` for declared tasks. Auditus binds `Auditus:Administration:ProviderSettingsLocked` to `Llm.ProviderSettingsLocked`.
- `GET api/llm/administration` gained `allowKeyOverPlainHttp`; `GET api/llm/tasks` is new.
- Auditus must keep its own `ISpeechCorrectionModelResolver` (pseudonymisation). If it took the library's, dictated text would go
  unmasked, and only to the model chosen for `speech-correction` (never the default). Auditus registers it before `AddCogiArtCommon`
  and sets `o.Speech.RequireAppCorrectionResolver = true`, so a wrong order stops the start instead of sending unmasked text (section 9).
- The recovery-way branch of Auditus' `errorKeyFor` becomes `provideCogiArtCommon({ errorHandledByApp })` (section 4): the library then
  shows no text or toast for those answers.
- Address texts now say "the computer running {{appName}}" instead of "this computer" (server mode); Auditus passes its `appName`.
- Guard tests to rewrite: `AssistantProviderAccessGuardTests`, `LlmStoredEndpointGuardTests`, `ProviderSettingsLockGuardTests` (the lock
  now sits on four library routes), `UnrestrictedRouteGuardTests` (against the endpoint table above); fakes `FakeLlmProviderFactory`,
  `FakeAssistantLlmResolver` follow the rename. `docs/api.md:986` ("exactly one model, no fallback") is outdated.

#### Dictor migration note

Facts from PC 1 (2026-12-17): Dictor has ONE row in `llm_setting` (`id = 1`, check `ck_llm_setting_single_row`; `preset varchar(30)`
= `deepseek | openai | local | custom`, `base_url varchar(500)`, `model_name varchar(200)`, `protected_api_key varchar(4000) null`,
`updated_utc timestamptz`). Its keys are protected under the purpose `CogiArt.Dictor.Secrets.v1`, with its own app name and key ring.

1. `o.Llm.Enabled = true`, `o.Llm.SecretPurpose = "CogiArt.Dictor.Secrets.v1"`. The library protects with
   `IDataProtectionProvider.CreateProtector(SecretPurpose).Protect(string)` (one purpose, no sub-purpose, string form). The stored key
   opens without re-protecting **only if** Dictor protected it the same way, under the same app name and key ring (to be checked by
   PC 1; otherwise `Unprotect` with Dictor's protector and `Protect` again once), tasks `writing` and `speech-postprocess`
   (since O1, 2026-12-18, with `o.Speech.PostProcessing = SpeechPostProcessingMode.Merged`, see section 6); `ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm)`.
2. A Dictor migration adds the four `llm_` tables, then a data step (one time, in the same migration or at start after migrate):
   `LlmProviderPresetSeeder.SeedAsync`; one provider from the row (`deepseek`/`openai` → that preset id; `local`/`custom` → a new id,
   e.g. `local` or `custom`) with `base_url`, **`protected_api_key` copied as it is** (see 1), `requires_api_key` = key present,
   `is_enabled = true`; one `llm_model_setting` (`model_id` via `SyncedModelRules.NewModelId`, `api_model_id` = `model_name`,
   `is_enabled = true`, `is_default = true`, `added_by_sync = false`); one `llm_task_model` row `writing` → that model.
   `speech-postprocess` stays unset, so **dictation is neither smoothed nor AI-corrected until the owner picks a model for it** (owner
   decision). If Dictor already stored a `speech-correction` row in `llm_task_model`, the same migration runs
   `LlmTaskModelCarryOver.SpeechCorrectionToPostProcessSql` once.
3. Drop `llm_setting` after a checked run.
4. The `local` preset points at a LAN or loopback address: the library blocks no LAN address. A keyless local model works as is; a
   **keyed** gateway over plain http to another machine needs `AllowKeyOverPlainHttp = true`.
5. Dictor's writing call uses `ResolveForTaskAsync("writing")`; its own cloud-speech source and `CloudSpeechProviderHosts` use can go
   (the bridge reads the keys from `llm_provider_setting`).
6. Its outbound guard lists the exact files above (not suffixes).
7. If Dictor keeps its own cloud-speech source for a transition, it registers it before `AddCogiArtCommon` and sets
   `o.Speech.RequireAppCloudSpeechProviderSource = true` (section 9). An app without dictation sets `o.Speech.Enabled = false` and
   passes `CogiArtCommonAreas.Llm | CogiArtCommonAreas.WithoutSpeech` (section 5).

#### Own proof per action (`Auth.OwnProofPerAction`, default off)

For a place whose settings count for other apps. Every request that otherwise needs a fresh sign-in (step-up) needs a proof of
its own instead: `Authorization: KcProof <base64url of {"password","code"}>`, exactly one header of at most 6 KB, checked after
every other refusal of the route (recovery restriction, the app's own filters, a flood limit of 30 per minute and address) through
the step-up brake; a code works once; the sign-in time is not renewed. Answers carry `X-Kc-Fresh-Sign-In: proof` and
`Cache-Control: no-store`: 403 no proof, 422 wrong, 429 locked, 409 `authenticatorRequired` (only setting up an authenticator
works with the password alone). Confirming that set-up needs neither proof nor fresh sign-in. Switching a local AI provider on and
choosing the default or a task model (but an internet one for the correction of speech) need no proof but are logged and written to the sign-in log. With the option on, app-link
routes must be mapped with `KcAppLinkFreshSignIn.LibraryAuth`, and `POST api/app-link/codes` takes `signIn: true`.

UI: register `kcOwnProofInterceptor` (`provideHttpClient(withInterceptors([kcOwnProofInterceptor]))`, the default fetch
backend); it sends a proof only to the page's own origin and refuses redirects. With `withXhr()` it sends nothing.

Server requirements (acceptance points):
- the service **never** sits behind HTTP Basic authentication in the proxy (it would take the `Authorization` header);
- the proxy **does not log** the `Authorization` header (check the `log_format` of nginx and any debug logging).

#### Passkeys as own proof (`Auth.PasskeyOrigin`, default off)

With `Auth.OwnProofPerAction` the owner may confirm an action with a passkey in place of password and code. It is no way to sign in.

1. `o.Auth.PasskeyOrigin`: the exact address of the app's own page, `https://<name>` or in the local mode `http://localhost:<port>`.
   Passkeys do not work under an IP address, `127.0.0.1` included, and a passkey counts for this one address only. In the server mode it
   has to be `Hosting.PublicOrigin`, in lower case and without a slash at the end; otherwise the app does not start.
2. `CogiArtCommonAreas.Passkeys` in `ApplyCogiArtCommonConfigurations`, then a migration of the app for the table `owner_passkey`.
3. The page needs `Permissions-Policy: publickey-credentials-create=(self), publickey-credentials-get=(self)` when it sends that header.

Routes (closed for a restricted session; with `Hosting.FrameOrigins` the writing ones on the app's own page only): `GET api/session/passkeys`; `POST api/session/passkeys/options`
(password and code), then `POST api/session/passkeys` within 2 minutes; `DELETE api/session/passkeys/{id}` (password and code). At most 20.

To confirm: `POST api/session/passkeys/proof` with `{"method","path","bodySha256"}` gives a challenge for exactly that request, once and for
2 minutes; then the request itself with `Authorization: KcProof <base64url of {"passkey":{"challengeId","credential"}}>` and exactly the
bytes that were hashed (at most 1 MB). The 403 without a proof says `X-Kc-Passkey: offered` when the route takes a passkey and one is
stored. 422 `passkeyRefused`: it does not count for this request; 403 `passwordAndCodeRequired`: this route takes no passkey. Failed
passkeys have a brake of their own per session.

A route takes a passkey only with `.AllowPasskeyProof()` next to `.RequireFreshOwnerSignIn()`. A passkey confirms one change; what lets an
app, a program or a device in for longer is given with password and code: a link code (`POST api/app-link/codes`), connecting with a source (`POST api/app-link/source`),
the sign-in right of an app, sharing the settings with it, an MCP token, the pairing code of a device, adding or changing a tool connection,
its address or token, allowing one of its tools, and `POST api/app-link/sign-in/approve-fresh`, whose yes counts for
a time in the linked app. The library's other routes for a change take one: AI providers and models, speech settings and the consent to a cloud
service, and applying, adopting and confirming what a source sent.
An app marks its own routes by the same rule. The password, the authenticator, the recovery codes and the passkeys themselves are never
changed with a passkey. The way back in removes them all in the same transaction, with a row in the sign-in log: the sign-in with a recovery
code and the owner reset; they have to be set up again, and every challenge that waited in any session has ended. The sign-in
with a recovery code also ends every other session; the code, the passkeys and the sessions change together or not at all. The first sign-in at the house removes them
as well, with its row. A password changed with the old one and the authenticator keeps them. Adding and removing are written to the sign-in
log (`PasskeyAdded`, `PasskeyRemoved`) and told to the owner as a security notice of the same name that names the passkey, also when a way
back in removes them. Before a new password the dialog of the own proof says that the passkeys stay and where to remove them.

A small window (`KC_OWN_PROOF_SMALL_WINDOW`) with a passkey on offer never asks for password and code. Where the passkey does not work
there, its dialog offers "Confirm on the whole page" as soon as the app provides `KC_OWN_PROOF_WHOLE_PAGE`; for the confirmation page that
is `provideKcConfirmWholePage('/login')`, which also says that this page is a small window unless its address carries `whole=1`. It opens the fixed
page at the app's own address in a tab without a tie to the window, the page reads the content anew from the server, and the window ends
without having sent anything; what waits stays open until the app ends it. Signed out, the confirmation page goes to the named sign-in page
with `returnUrl` set to this confirmation, see the confirmation page below.

`Fido2` brings `NSec.Cryptography` and the native `libsodium` along. Passkeys use ES256 and RS256 only, which need no native library: an
app starts and passkeys work where it is missing. `THIRD-PARTY-NOTICES.txt` holds the licences of these packages and is published with
every app as `CogiArt.Common.THIRD-PARTY-NOTICES.txt`. No metadata
service of the package is registered and the library makes no request for a passkey; an app registers none either.

#### AppLink: a model service on the same computer

A source shares a model service on loopback only with a linked app that proves to run on the same computer. "The same computer" means
exactly the same user profile: the app writes a file into it that the source has to read. An administrator or another program of that
user is not held off by this. If the user connects a foreign program in both directions, it can pose as the
same link. When source and app run under different accounts (for example as Windows services), the local model
service is never shared; the same holds in the server mode and for a link made over another address than loopback.

### 8. MCP (access tokens for external AI tools, the MCP route, jobs)

The library brings the **plumbing** of an MCP server (Model Context Protocol, SDK `ModelContextProtocol.AspNetCore` 2.4.0,
stateless Streamable HTTP): access tokens, their sign-in on one route, limits, the tool dispatcher with its rules, jobs, and a token
card. **The tools stay in the app.** The area is off by default; an app without MCP compiles the SDK in but maps nothing (an app
with a package allow-list adds `ModelContextProtocol.AspNetCore`).

#### API

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Mcp.Enabled = true;                       // only inside the callback; set outside, the start fails
    o.Mcp.TokenPrefix = "myapp_mcp_";           // ^[a-z][a-z0-9_]{1,30}_$, shown in front of every token
    o.Mcp.ServerName = "myapp";                 // the MCP server name the clients see
    // o.Mcp.ServerVersion = "1.4.0";           // optional; default = the app's entry assembly version (never the library's)
    o.Mcp.SingleOwner = true;                   // only with the default ICurrentOwnerId (one owner); several users: own ICurrentOwnerId
    o.Mcp.ServerInstructions = "...";           // optional
    // o.Mcp.Scopes = ["read", "write"]; o.Mcp.DefaultScope = "read";   // optional, app-defined words
    // o.Mcp.OriginMode = McpOriginMode.AllowList; o.Mcp.AllowedOrigins = ["https://..."];
    // o.Mcp.ServerAccess = McpServerAccess.ThisMachine;  // server mode: AsRouted (default), Closed, or only programs of this server
});
builder.Services.AddCogiArtCommonMcpTool<MyReadTool>();   // IKcMcpTool, scoped
builder.Services.AddAuthentication().AddCookie(...);      // the app's own owner sign-in
builder.Services.AddAuthorization();                       // REQUIRED: the library only adds AddAuthorizationCore + its policy

app.UseForwardedHeaders();                                  // local mode behind a proxy (see section 10 for the host filter and Origin rule), BEFORE authentication; server mode: never
app.UseAuthentication();
app.UseAuthorization();
app.MapCogiArtCommonMcp(CookieAuthenticationDefaults.AuthenticationScheme, configure);   // owner routes pinned to this scheme
```

- **Owner id (fail closed):** with the area on and the library's default `ICurrentOwnerId` (`SingleOwnerId`, every caller is owner
  1) the start fails unless the app sets `o.Mcp.SingleOwner = true`. An app with several users registers its own `ICurrentOwnerId`
  before `AddCogiArtCommon` (then `SingleOwner` is not needed). **Migration:** an existing single-owner app that switched MCP on
  must add `o.Mcp.SingleOwner = true`, else it no longer starts.
- **Server version (since 2026-12-18):** the server reports the **app's** version as `serverInfo.version`, so a client sees an app
  update (the library's McpClient shows "updated x → y", section 13). `o.Mcp.ServerVersion` sets it explicitly (1-50 visible ASCII
  characters, no spaces; otherwise the start fails). Without it the library reads the app's entry assembly: its informational version
  (e.g. `1.4.0+3f2a…`), else its assembly version, cut to 50 characters (the McpClient column length). When neither is readable
  (no entry assembly, e.g. some test or native hosts) the start fails and names the option. Before, the server reported the
  **library's** version, the same across every app update. **For apps:** nothing to do when the app's assembly carries its version
  (`<Version>` in the csproj); a host whose entry assembly is not the app (a generic host, a plugin loader) sets `o.Mcp.ServerVersion`.
- **Tables:** `modelBuilder.ApplyCogiArtCommonConfigurations(... | CogiArtCommonAreas.Mcp)` adds `mcp_access_token` (the start check
  refuses Mcp on without the table and the table without Mcp on). The app adds its migration.
- **`MapCogiArtCommonMcp(ownerScheme, configure?)`** throws when the area is off, and when `ownerScheme` is blank or the MCP scheme
  itself. It maps the MCP route (`o.Mcp.Route`, default `/mcp`, POST only; GET/DELETE and any other method 405 with `Allow: POST`)
  and the owner routes below, each pinned to `ownerScheme` alone; `configure(endpoint, kind)` works like in the other areas.
- **Token:** `prefix + 43 Base64url characters` (32 random bytes). Only its SHA-256 (lower hex, `character(64)`, unique index) is
  stored; the token itself is in the create answer **once** and nowhere else (not in the list, not in logs; `ToString()` of the
  types shows no secret). Display: prefix + last four characters. The label (1-60 characters after trimming) is
  refused (400 `Label`) when it holds a control character (Unicode Cc) or a format character (Cf: bidirectional overrides, zero-width
  characters including the joiner, byte order mark, tag characters; since 2026-12-18 P1). Lifetime `TokenLifetimeDays` (90, 1–365), at most
  `MaxActiveTokensPerOwner` (10) active per owner (checked under a table lock), revocation is idempotent, `last_used_utc` is written
  at most every `LastUsedWriteIntervalSeconds` (60). Which tokens an owner sees and revokes: `IMcpTokenVisibility` (default: the
  owner's own tokens, by `ICurrentOwnerId`); register your own before `AddCogiArtCommon` to widen it (e.g. an admin).
  **Retention:** a background service deletes tokens whose revocation or expiry lies more than `TokenRetentionDays` (30) back, at
  the start and every 6 hours (a failing run logs its exception type and tries again; it never stops the host); until then they
  stay in the list as revoked/expired. `IMcpTokenRepository` gained `DeleteEndedBeforeAsync`.
- **Tokens issued for another app:** such a row carries the app in `issued_for` (at most one row per app, unique index) and is never
  cleaned up, so a revocation stays on record. `McpAppTokenService.RenewAsync(id, issuedFor, scope, ct)` renews its **secret** in the
  same row for another 90 days: id, owner and scope stay, running jobs go on. The current secret works until the renewed one signs in for the
  first time; then only the renewed one does. One nobody uses lapses after 10 minutes, and another renewal replaces only the waiting one.
  It answers null, and changes nothing, unless the row is active, issued for exactly this app and has exactly this scope; a token the
  owner created is never renewed. A revocation ends both secrets. The 365 days of `TokenLifetimeDays` are a limit per secret, not per
  row. The list carries `IssuedFor` and `RenewedUtc`. There is no route for it.
  **Command for a setup:** the app names its partners in `o.Mcp.AppPartners = [new KcMcpAppPartner("partner", "Partner app", "masked")]`
  (key, label, the one scope; a scope of `ConfirmScopes` stops the start) and calls, after `builder.Build()`,
  `if (KcAppTokenCommandLine.IsRequested(args)) return await KcAppTokenCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);`.
  `--app-token issue <app>` issues (90 days), `renew <app>` makes a new secret, `deny <app>` writes the owner's lasting no (or revokes),
  `status <app>` prints one line `state=… id=… suffix=… expires=… used=… renewed=…` (or `state=none`), never a secret or a hash. A secret is written **only into a pipe** (Windows and Linux; a
  terminal, a file and a socket are refused, on Windows also the terminal pipes of msys and cygwin) as one line `cogiart-app-token:{…}`;
  messages for people go to the error stream. **The command cannot tell who reads the pipe:** cron, a container without a terminal, a build
  server and `tee` capture the output through a pipe too, and the secret would land in their log. So never run `issue` or `renew` alone;
  always join it with the other app's command in one line, on a server `<a>-owner --app-token issue b | <b>-owner --app-connection pair a <address>`.
  In a pipe the shell reports only the last exit code: use `set -o pipefail` or `PIPESTATUS` and look at both.
  After a no or a revocation only `issue <app> --again` issues, with a new id; set it only after a new yes of the user. After a new yes
  the partner no longer sees what it made before. An expired token with the same scope is filled anew in its row and keeps its id, and so
  is an active one whose secret nobody used yet: when the pipe broke, just run `issue` again. `systemd-run --pipe` hands the pipe of the shell on, so the line above works with it; the
  output of a service without `--pipe` is a socket and refused. The owner reset keeps these rows, revoked.
  **A smaller scope** of a partner in the program does not change a token that is out: it keeps its scope until it ends and is no longer
  renewed. To make it count at once, run `deny <app>` and, after a new yes, `issue <app> --again`.
  **After a restore** old rows count again: run `--app-token revoke-all` before the app starts. It revokes every token issued for another app
  and writes a no for every partner without one, so each needs a new yes. `deny` and `revoke-all` also work while the area is off, as long
  as the app's model has the tables. A database from before these columns has no
  place for the no yet: the command answers 8 and has to run again after the first start of the app and before any `issue`. Start the app after a restore only
  on 0 or 8. On 1 the old rows may still count, for example because the database lacks something newer than these columns: run the
  command with the version of the app the backup is from, or apply the migrations alone first, without starting the app.
  Each step (issued, renewal offered, denied, revoked with all) is a row in `mcp_app_token_event` with time, app and token id.
  **Server mode:** with `AppPartners` the start refuses `McpServerAccess.AsRouted`. Declare the partners also while
  the route is `Closed`: the setup asks what was issued, and writes a no, before it switches to `ThisMachine`.
  **After an update** use the commands only when the new version has started once, because its start applies the migration.
  Exit codes: 0 done, 1 failed, 2 wrong use or unknown app, 4 already active (use `renew`), 5 nothing to renew, 7 a new yes is needed,
  8 run it again after the first start. 7 and 8 mean the same with `--app-connection`.
- **Disabled or deleted owners (`IMcpOwnerGate`):** a token keeps working until it expires (up to `TokenLifetimeDays`) unless the
  app says otherwise. An app that can disable or delete a user **must** do at least one of: register its own
  `IMcpOwnerGate.IsOwnerActiveAsync(ownerId, ct)` before `AddCogiArtCommon` (scoped; asked at every sign-in and by
  `McpJobContext.IsTokenActiveAsync`, so it gets only the owner id, never an `HttpContext`), and/or call
  `McpTokenService.RevokeAllForOwnerAsync(ownerId, ct)` when it disables the user (revokes every token of that owner, ignoring
  `IMcpTokenVisibility` and `ICurrentOwnerId`, then cancels the owner's running jobs; no route, the app decides who may call it).
  Default gate `AlwaysActiveMcpOwnerGate`: every owner is active. `IMcpTokenRepository` gained `RevokeAllForOwnerAsync` (breaking
  for an app that implements the repository itself).
- **Sign-in only on the MCP route:** the scheme `KcMcpAuthentication.SchemeName` (`CogiArtCommonMcpToken`) answers only on endpoints
  with `McpEndpointMetadata`; it is **never** the default scheme, and the MCP route accepts nothing else (policy
  `KcMcpAuthentication.PolicyName`). The caller is in the tool call as `McpCaller(TokenId, OwnerId, Scope)`.
- **Owner sign-in cookie must stay `SameSite=Lax` or `Strict`:** the owner routes (create, list, revoke) rely on the app's own
  scheme and CSRF convention (`configure`). With `SameSite=None` a cross-site page could create a token in the owner's name (the
  answer is unreadable to it, but the token counts against the limit) or revoke tokens. `KcHostingCookies` (section 10) sets
  `Strict`; an app with its own cookie keeps `Lax` at least and adds its CSRF filter on `SecretWrite`/`Destructive`.
- **Pinning a scheme on the app's own endpoints:** `endpoint.RequireScheme(scheme)` (`KcEndpointAuthorization`) builds a policy with
  exactly that scheme plus an authenticated user. Since 2026-12-18 (P5) its authorize entry (`IAuthorizeData`) names that scheme too, and the MCP route's
  entry is `[Authorize(Policy = KcMcpAuthentication.PolicyName, AuthenticationSchemes = KcMcpAuthentication.SchemeName)]`; before,
  the framework added a bare `[Authorize]` next to the policy, which an app's scheme-pin guard rejected. The effective rule is
  unchanged (the policy object still decides; the app's default policy is not mixed in). Owner endpoints use the app's cookie/session scheme, never the MCP scheme.
- **Answers:** no token / unknown / expired / revoked: 401 + `WWW-Authenticate: Bearer`, the same answer for all; an `Origin` header
  (default `OriginMode = RefuseAny`, or not on `AllowedOrigins`): 403, decided in the token handler **before** the brake counts or
  looks up anything (a cross-site page cannot spend its visitor's failure window with no-cors POSTs), with or without a token; body over `MaxRequestBodyBytes` (64 KB): 413; rate limits:
  429; every answer of the route and of the owner routes carries `Cache-Control: no-store`. The SDK refuses a JSON-RPC batch with
  400 before any handler runs, so one POST is one message and the limits count messages. A client must send
  `Accept: application/json, text/event-stream` (else 406); answers come as one SSE `event: message`.
  **Order of the answers (2026-12-18, P4):** routing hands the SDK's POST endpoint only a JSON body; every other request on the route
  goes to an anonymous library endpoint, so an app's `FallbackPolicy` cannot turn it into 401: GET, DELETE and the other methods get
  405 with `Allow: POST`, a POST whose `Content-Type` is not JSON (or missing) gets 415, with or without a token (before, such a POST got
  405 `Allow: POST`, or 401 under a fallback policy). A JSON POST is signed in **first**: without a valid token it gets 401 (or 403/429
  above), so an oversized JSON body without a valid token gets 401, not 413; the 413 of the route gate and the SDK's 406 come only after
  a successful sign-in.
- **Brake against guessing (before hash and database):** failed sign-ins are counted per client address in a window
  (`FailedSignInsPerAddress` 20 per `FailureWindowSeconds` 60): a full window refuses that address with 429 before any hash or
  lookup (the header is only parsed for its shape first, for the loopback rule below), also for a valid token, until the window ends. A malformed token is refused without lookup once the global window
  (`FailedSignInsGlobal` 200) is full; a well-formed one only once the higher lookup ceiling (`FailedLookupsGlobal`, 10x = 2000) is
  full. Each failed lookup waits `FailedLookupDelayMilliseconds` (1000); the failure is counted **before** that wait, so a client
  that hangs up does not escape it. At most `MaxTrackedAddresses` (10 000) addresses are tracked; when the tracker is full, an ended
  or the oldest below-limit window is dropped (O(1)), never a full one, and a malformed token from an untrackable address is refused.
  One Warning per filled global window. A request **without any `Authorization` header** gets the same 401 but is **not counted**
  (it guesses nothing; behind a shared proxy address 20 header-less POSTs, e.g. from browsers, would otherwise lock out everyone);
  only a present header that fails counts (two headers, another scheme, `Bearer` without a token, wrong shape, unknown, revoked or
  expired token). A header-less request from an address whose window is full still gets 429.
  Calls per `CallWindowSeconds` (60): `CallsPerToken` (60) per token, `CallsPerOwner` (120) over all tokens of one owner and
  `CallsGlobal` (1200) over all tokens; the global default is above `MaxActiveTokensPerOwner` x `CallsPerToken` (600), so one owner
  with ten tokens can never fill it. The start refuses limits that do not nest (`CallsPerToken <= CallsPerOwner < CallsGlobal`,
  `JobsPerToken <= JobsPerOwner < JobsPerProcess`). In an installation with one owner the per-owner limits are the installation's.
- **Client address = `HttpContext.Connection.RemoteIpAddress`.** The library never reads `X-Forwarded-For`. Behind a reverse proxy
  the app **must** call `UseForwardedHeaders()` with `KnownProxies`/`KnownNetworks` set to its proxy, before authentication;
  otherwise every client shares the proxy's address and one guesser locks everybody out. In the local mode the library's host filter
  and Origin rule run before that call and must be configured for the proxy too (section 10, "behind a reverse proxy in the local mode").
  In the server mode (section 10) the library applies the forwarded headers itself, only from the trusted proxy, and warns
  when a request still carries them afterwards (once per episode; the health check stays degraded 15 minutes after the last one); the app then must **not** call `UseForwardedHeaders()` itself. **Treat that
  warning (and `KcForwardedHeadersHealthCheck` reporting *Degraded*) as an MCP incident:** it means clients share the proxy's
  address, and 20 present-but-wrong `Authorization` headers per minute from anyone lock out every MCP client of the installation
  (header-less requests no longer count, see above, but a junk header still does).
  IPv6 addresses count per /64, IPv4-mapped ones as IPv4.
- **Loopback clients count per token (since 2026-12-18, P2):** on a loopback address (127.0.0.0/8, `::1`, also IPv4-mapped) every
  local tool shares the address, so one tool with a revoked or wrong token used to lock out the owner's other tools. There a
  well-formed token is its own client: the brake key is the address plus an HMAC-SHA-256 of the token under a key drawn per process
  (never the token, never its stored hash). Malformed tokens and header-less requests from loopback keep sharing the address's window,
  and a full shared window does not block a well-formed token. Consequence: a guesser on this computer that sends ever new well-formed
  tokens is never held by a per-client window, only by the global lookup ceiling (`FailedLookupsGlobal`) and the delay per failed
  lookup; its entries take tracker room like other below-limit windows and can push those out, never a full one. The same holds for an
  app in the local mode behind a proxy on the same computer **without** working forwarded headers: every remote client then arrives as
  127.0.0.1, so set up `UseForwardedHeaders` (see above) or remote guessers get only the global ceiling too.
- **Log filters:** the library sets the SDK's category `ModelContextProtocol` to `None` (it would log method names) and
  `McpTokenAuthenticationHandler` to `Warning` (no line per refused token). Since 2026-12-18 (P6) both filters are also set for the
  Windows event log provider (alias `EventLog`): a provider-specific rule beats every generic one, so the host's default `EventLog`
  Warning rule let the SDK's warnings into the event log. The app's own logging configuration (appsettings `Logging:LogLevel`,
  `AddFilter`, and any other provider-specific rule such as `Logging:Console:LogLevel:Default`) can still override them; check it with
  `McpGuards.LogFilterViolations`. The authorization middleware's
  own Information lines (policy failed) are not filtered by the library.
- **Tools:** `IKcMcpTool` with `McpToolDescriptor(Name, Description, InputSchema, McpToolHints(ReadOnly, Destructive, Idempotent,
  OpenWorld))`; the hints have **no defaults**, every tool states them. Checked at start (`McpToolRules`): name
  `^[a-z][a-z0-9_]{0,63}$`, distinct, a description, an object schema, not read-only and destructive at once; a tool registered with
  the SDK directly must state its read-only and destructive hints. The dispatcher answers an unknown tool with InvalidParams, wraps
  every result in an "untrusted external content" frame (its `notice` is `o.Mcp.UntrustedContentNotice`, default the library's English
  text; since 2026-12-18, P10, the app words it, not blank, at most 1000 characters), caps it at 60 000 characters and logs only the exception type of a failing
  tool. `McpToolResult.Refused(code)` is an error answer without frame. **The library does not validate the arguments against the
  tool's `InputSchema`** (the schema is only shown to the client): every argument in `McpToolCall.Arguments` is untrusted input of
  the caller, and the tool checks type, range, length and ownership itself before it uses it.
- **Scopes are enforced (fail closed):** `McpToolDescriptor(..., AllowedScopes: ["write"])` names the token scopes that may see and
  call a tool (null = every token). At start: with `o.Mcp.Scopes` declared, a tool that is **not read-only must name
  `AllowedScopes`**; every named scope must be declared; an empty list, or `AllowedScopes` without declared scopes, stops the start.
  At call time (`McpToolRules.MayUse`): a token whose scope the app no longer declares (removed, or any scope while the app declares
  none) gets **no tool at all**; a tool with `AllowedScopes` needs a token scope in that list; a tool without them is open to every
  other token, including one without a scope. `tools/list` shows only what the token may call; a call outside its scope is
  answered with the error code `scope_not_allowed` before the tool runs. The scopes are flat words, no hierarchy: a tool that
  `read` and `write` tokens may both use lists both. **Tools registered directly with the SDK** (`McpServerOptions.ToolCollection`)
  are called by the SDK itself and never reach the library's check (a test shows the call reaching such a tool); with scopes
  declared **no** such tool is allowed (read-only ones included), else the start stops. `McpGuards.ToolViolations` names the same
  violations.
- **The token's scopes are reported to the client (since 2026-12-18, McpClient Q1):** every request sets the non-standard server
  capability `cogiart-common/token-scope` = `{"scopes": [...]}` on its own session options (`HttpServerTransportOptions.
  ConfigureSessionOptions`, `McpTokenScopeCapability`): the scope of the token that signed in, as a list (0 or 1 entry today; a token
  without scope gives `[]`). It arrives in the answer to `initialize` and to `server/discover`; `McpTokenScopeHandshakeTests` proves
  both with the real SDK 2.4.0 client (protocol 2025-11-25 takes `initialize`, 2026-07-28 and the default take `server/discover`; the
  first JSON-RPC method is recorded). It is information for the connecting
  app (its owner sees it on the connection), never a permission: the server alone decides by the rules above. Not `_meta`: the SDK
  2.4.0 has no clean way to set or read `_meta` of the initialize result, the capabilities are public API on both sides.
- **Jobs (`McpJobRegistry`, singleton):** for work longer than a tool call. `TryStart(caller, work)` runs `work` in its own service
  scope with its own cancellation, linked to the app's stopping token; `WaitAsync` waits at most `JobWaitMilliseconds` (25 000; **BREAKING** since 2026-12-18, P11:
  old `Limits.JobWaitSeconds` (whole seconds) → new `Limits.JobWaitMilliseconds`. The library binds no configuration itself; the old
  value can only arrive through the app, in code (then it does not compile: the old property is `[Obsolete(error: true)]`) or by the
  app binding a configuration section such as `Mcp:Limits:JobWaitSeconds` into `o.Mcp`; that **stops the start** with
  `KcMcpLimits.JobWaitSecondsRemovedMessage`, which names `Mcp:Limits:JobWaitMilliseconds`), `Find` gives
  the status; both only to the same token. `TryStart` answers `TokenBusy` with the id of the token's running job in `JobId` (the one started
  last when `JobsPerToken` > 1; since 2026-12-18, P7), so a tool can tell the caller which job to wait for instead of tracking it
  itself; `OwnerBusy`, `ProcessBusy` and `StartLimitReached` carry no id (another token's job stays invisible). An app that read `JobId != null`
  as "started" must test `Outcome == Started` instead. Limits: `JobsPerToken` 1 running, `JobsPerOwner` 1 (outcome `OwnerBusy`; decided: one
  owner holds at most a quarter of the process slots, a second AI tool of the same owner waits), `JobsPerProcess` 4,
  `JobStartsPerTokenPerHour` 20;
  finished jobs are kept `JobRetentionMinutes` (30), at most `MaxRetainedJobs` (256). **Revoking a token writes the revocation and
  then cancels its running jobs**; a job must call `context.IsTokenActiveAsync(ct)` right before it persists anything. Before its
  work starts a job reads its token and owner once more (after it is registered), so a revocation between sign-in and start never
  lets the work run. It reads both again when the work ended: without an active token the job is cancelled and its result dropped, also when
  a command in another process wrote the revocation. `Cancelled` and `Failed` do **not** mean that nothing happened: the work may have
  run to its end, and what it stored stays (a dropped result leaves a log line without content). Common does not check a finished job
  again when its result is fetched later; that is the app's duty. A failing job logs only its exception type. A restart drops every job.
- **Scale-out:** the brake, the call limiter and the job registry live **in each process**. With several instances every limit
  multiplies by the number of instances, a client's failures are counted per instance, and a revocation cancels only the jobs of
  the instance that handled it (jobs elsewhere stop at their next `IsTokenActiveAsync`; the sign-in itself is refused everywhere at
  once, it reads the database).
- **Guard helpers for the app's tests** (`McpGuards`, no test framework, each returns violation lines): `EndpointViolations(services,
  ownerScheme)` (the MCP route is mapped and requires the MCP policy; no other endpoint names the MCP policy or scheme; every owner
  route below `api/mcp/` is pinned to the owner scheme alone), `ToolViolations(services)`, `LogFilterViolations(services)`.
- **App extensions (since 2026-12-19; additive, every default keeps the earlier behaviour):**
  - **Result limit** `o.Mcp.Limits.MaxResultChars` (default and upper bound `McpResultCap.MaxResultChars`, 60 000; lower bound
    `KcMcpLimits.MinResultChars`, 8 000, so a cut never reaches the untrusted frame and its notice; a value outside stops the start):
    the dispatcher cuts the text of a result (frame included) after this many characters (surrogate-safe) and appends
    `McpToolTexts.Truncated`. An app whose own chat cuts tool results shorter sets the same number, so a tool never gets more over MCP
    than in the app.
  - **Tool source** `IKcMcpToolSource` (`AddCogiArtCommonMcpToolSource<T>()`, scoped): a list of `IKcMcpTool` the app builds at run
    time, e.g. one tool per skill of its catalogue. Its tools are listed, checked at the start (`McpToolCheckService`, the same rules:
    name, hints, scopes, no duplicate name across registered and source tools) and called exactly like registered ones; a broken
    source tool stops the start. `McpGuards.ToolViolations` sees them too. The list should not change at run time; the dispatcher
    checks the whole set again on every request (only when a source is registered) and offers no tool at all when it breaks the rules
    (fail-closed, a warning in the log on each such request). `Tools` is read once per MCP request, so the app keeps the list instead of building it anew.
  - **Confirm scopes** `o.Mcp.ConfirmScopes` (default empty): scopes that are declared, not the default and distinct. Creating a token
    with such a scope needs `confirmed: true` in the body, else 400 key `Confirmation` (outcome `ConfirmationMissing`); other scopes
    ignore the field. The settings route names them (`confirmScopes`); the card shows a warning and a checkbox for such a scope, sends
    `confirmed` only when ticked (choosing another scope clears it) and marks such tokens in the list with a warning icon. Wording:
    `mcp-settings.confirm-scope-warning`, `mcp-settings.confirm-scope` (`{{scope}}` = the app's word), error
    `mcp-settings.error.confirmation`; an app words them for its scope in its own catalogue.
  - **Call counter** `IMcpTokenCallCounter` (optional, the app registers it; none by default): `WindowDays` and the number of calls per
    token in that window from the app's own call log. With one, the list carries `callCount` per token (0 for a token without calls) and
    the settings `callCountWindowDays`; the card shows the line `mcp-settings.column.calls`. Without one (or with a `WindowDays` that is
    not positive) both are `null` and the card shows no such line. When the counter throws, the list is still answered, without counts
    (the log names the exception type only), so the owner can always see and revoke tokens. The library keeps no call log itself.

- **Outbound HTTP:** the area sends nothing; the outbound list above is unchanged.

| Route | Kind | Notes |
|---|---|---|
| `POST <Route>` (default `/mcp`) | – | MCP token only; see answers above |
| `GET api/mcp/settings` | Read | `{ route, serverName, tokenPrefix, scopes, defaultScope, tokenLifetimeDays, maxActiveTokensPerOwner, confirmScopes, callCountWindowDays }` (`confirmScopes` is `[]` without confirm scopes, `callCountWindowDays` `null` without a call counter) |
| `GET api/mcp/tokens` | Read | newest first, at most 200; `{ id, label, prefix, displaySuffix, scope, state, createdUtc, expiresUtc, lastUsedUtc, revokedUtc, callCount }` (`callCount` `null` without a call counter), never the token; `state` is always the name `"Active"`/`"Expired"`/`"Revoked"`, whatever the app's JSON options say (since 2026-12-18, P8; before, an app without a string enum converter sent a number) |
| `POST api/mcp/tokens` | SecretWrite | `{ label, scope?, confirmed? }`, at most 4 KB; 201 with `token` (once); 400 keys `Label`/`Scope`/`Confirmation`; 409 too many active tokens; with the library's sessions 401 when the session ended meanwhile, 409 with `code: "access-data-moved"` when only the sign-in changed |
| `DELETE api/mcp/tokens/{id}` | Destructive | 204 (also when already revoked), 404 unknown or not visible; cancels the token's running jobs |

#### UI (`@cogiart/common/mcp`)

```html
<kc-mcp-token-card />
```

- Create (label, scope when the app has scopes), show the token once with a copy button, list (prefix…last four, created, expires,
  last used, state), revoke with a confirmation, connection snippets with the placeholder `<TOKEN>` (the real token is never put into
  a snippet).
- The snippets are built by the library (they are protocol format, not wording): a JSON block and a command line from
  `KC_MCP_PUBLIC_BASE_URL` + the route and the server name of `GET api/mcp/settings`; `{{appName}}` appears in the revoke
  confirmation. (The plan had them as app keys with `{{appName}}`/`{{url}}`; changed because no app words a URL differently.)
- **App words and options (since 2026-12-18, P9):** a scope is shown by the app's word for it, key `mcp-settings.scope-name.<scope>`
  (optional; without the key the scope itself, as before), in the select and in the list. `<kc-mcp-token-card [showSnippets]="false" />`
  leaves out the library's JSON and command-line examples for an app with its own connection guide (default `true`); the plain-http
  warning stays either way (it now stands above the examples, not inside them). Under the shown token the card says that a copied token
  may stay in the system's clipboard history (Windows: Win+V), key `mcp-settings.clipboard-history` (de/en/fr/it; an app overrides it,
  like every library text, with the same key in its own catalogue).
- Guard spec `mcp-token-secret.guard.spec.ts`: no storage, cookie or console use anywhere in the `mcp` entry.
- `KC_MCP_PUBLIC_BASE_URL`: the public address the external tool reaches the app at (fallback `window.location.origin`). When it
  is plain `http://` to another machine (not `localhost`, `*.localhost`, `127.0.0.0/8` or `[::1]`) the card shows a warning above
  the connection examples (`#kc-mcp-insecure-address`, key `mcp-settings.insecure-address`): the token would travel unencrypted.
  An address that cannot be parsed gets no warning.
- Required app keys: `MCP_REQUIRED_APP_KEYS` (check with `missingRequiredAppKeys`); they say what an external AI tool can do with the
  app's data and that the data goes to that tool's provider, so the library does not word them.

#### Not verified / residual risks

- Run against Claude Code 2.1.352 as the MCP client on 2026-12-18 (demo on its own port and database, `--mcp-config` with a bearer
  header, `--strict-mcp-config`, only `demo_list_notes` pre-approved, traffic recorded by a logging proxy): Claude Code opens with
  `server/discover` (protocol `2026-07-28`, headers `Mcp-Method`/`Mcp-Name`), no `initialize`, no GET; the answer carries
  `cogiart-common/token-scope` (`{"scopes":[]}` for a token without scope) and `serverInfo` in `_meta`. It listed both tools, called
  `demo_list_notes` and got the untrusted frame verbatim; `demo_delete_note` was refused by Claude Code's permission check and never
  reached the server. When `server/discover` fails (a first run behind a proxy that dropped the `Mcp-Method` header got 400
  `-32020 Missing required Mcp-Method header`), Claude Code falls back to `initialize` with `2025-11-25` (capability also there) and
  tries a GET (405, tolerated); everything else worked the same. **A reverse proxy in front of the MCP route must pass the `Mcp-*`
  request headers**, otherwise every client on 2026-07-28 takes the fallback. Not run: Claude Desktop. French and Italian card texts
  are not reviewed by a native speaker.
- A job that ignores its cancellation keeps one of the `JobsPerProcess` slots until it ends; at shutdown the host waits for
  cancelled jobs at most `JobStopWaitSeconds` (10; 0 = no wait, keep it below the host's `ShutdownTimeout`), then stops without them
  (one Warning with their count).
- `McpGuards.LogFilterViolations` sees nothing on a host without any log provider (then nothing is logged anyway).
- A valid token from a blocked address is refused until its window ends; a guesser with more than `MaxTrackedAddresses` addresses
  can still push out below-limit windows; a well-formed guess still costs one indexed lookup (and its delay).

### 9. Integrating into an app that already has its own speech/LLM tables and services

For an app that ran its own speech or LLM code before (Auditus, Dictor) and moves to the library step by step.

**Registration order.** Every port of the library is registered with `TryAdd`, so **an app port registered BEFORE `AddCogiArtCommon`
wins** and the library adds no second one: `ICurrentOwnerId`, `IUiLanguageChangedHook`, `TimeProvider`, `ISpeechCorrectionModelResolver`,
`ICloudSpeechProviderSource`, `ISpeechGlossaryNameSource`, `ILlmUsageMeter`, `ISpokenTextFilter`, and with the LLM area
`ISecretProtector`, `ILlmProviderChangeAudit`, `ILlmProviderWebSearch`, `ILlmHttpClientCustomizer`. A port registered after the call
also resolves to the app's (the last registration wins), but then the library's default stays in the container next to it
(`GetServices` returns both). Register ports before the call. With the LLM area on, the speech area's defaults are the LLM bridges
(`LlmTaskSpeechCorrectionModelResolver`, `StoredKeyCloudSpeechProviderClient`), which read the library's `llm_` tables, not the app's.

**Fail-closed ports.** An app whose own resolver or cloud source must decide (because its keys or task models live in its own tables)
sets in the `AddCogiArtCommon` callback:

```csharp
o.Speech.RequireAppCorrectionResolver = true;          // default false
o.Speech.RequireAppCloudSpeechProviderSource = true;   // default false
```

The start then fails (`OptionsValidationException`, `KcSpeechOptions.MissingAppCorrectionResolverMessage` /
`MissingAppCloudSpeechProviderSourceMessage`) while the active, i.e. last, registration of that port is the library's own
(`NoSpeechCorrectionModel`, `LlmTaskSpeechCorrectionModelResolver`, `NoCloudSpeechProviders`, `StoredKeyCloudSpeechProviderClient`).
A registration by type, instance or factory from the app passes; keyed registrations do not count. With the speech area off
(`Speech.Enabled = false`) the flags have no effect.

**Named HTTP clients.** The library registers these names (see `LlmHttpClientNames`, `LocalSttContract`, `LocalCleanupContract`):

| Name | Area | Timeout | App's rules via `ILlmHttpClientCustomizer` |
|---|---|---|---|
| `llm` | LLM | 5 min, answer capped at `Llm.MaxResponseBytes` (default 2 MB, buffered and streamed), + `ResponseSizeCapHandler` | yes |
| `llm-sync` | LLM (model update) | 30 s, answer capped, + `ResponseObservingHandler` | yes |
| `llm-discovery` | LLM (discover) | 5 s, answer capped | yes |
| `cloud-stt` | LLM (registered with the LLM area, used by the speech bridge) | none (the caller's time limit), no log lines | yes |
| `local-stt` | Speech (Klacks.Stt: recognition, voice, models) | none (the caller's time limit), bearer key handler | **no** |
| `local-cleanup` | Speech (local cleanup service) | none (the caller's time limit) | **no** |

`ILlmHttpClientCustomizer` (`CreatePrimaryHandler(clientName, services)`, `CreateHandlers(clientName, services)`,
`IsRefusedDestination(exception)`) is asked for the four LLM-area clients only; the two local clients talk only to the configured
addresses (`LocalSttUrl`, `CleanupUrl`) and take no customizer. Registrations under the same name are merged by
`IHttpClientFactory` in order, so an app client registered earlier under one of these names gets the library's settings (timeout,
primary handler) on top and keeps its own extra handlers in the chain (tested for the timeout of `llm`). The other way round, an app
registration under one of these names made **after** `AddCogiArtCommon` overrides the library's settings and can replace the primary
handler without redirect and proxy. **Give the app's own clients other names**, and put its rules for the library's clients into the
customizer.

**Tables.** The library's tables are its own (`owner_preference`, `speech_setting`, `speech_glossary_entry`, the four `llm_` tables;
names and keys as in Auditus). An app with older tables of the same purpose migrates the rows once into them; the library never
reads an app table directly (only through the ports above). The start check (section 5) holds here too: with an area on, the app's model must
contain that area's library tables, even while the app's own older tables still exist next to them.

### 10. Hosting (local or server mode)

`o.Hosting.Mode` is `Local` by default. Set the mode **inside** the `AddCogiArtCommon` callback (a later `Configure` is refused at the
start). A failed check stops the host with one message that lists every problem (`The app does not start in the local mode: …` /
`… in the server mode: …`). A headless host (no web server) gets only the environment, key-ring and data-path checks.

**Local mode (the owner's own computer).** The library puts three steps in front of the app's pipeline, each with an opt-out:

- the **`Permissions-Policy` header** (since 2026-12-18, P3, corrected the same day) on every answer that passes the library's
  steps, Origin refusals included. `Hosting:PermissionsPolicy` null (default) = automatic: `microphone=(self), camera=(),
  geolocation=()` (`PermissionsPolicyWithMicrophone`) when the speech area is on, `microphone=(), camera=(), geolocation=()`
  (`DefaultPermissionsPolicy`) when it is off; blank sends none; any other value is sent as it is. A `Permissions-Policy` the app sets
  itself (in a handler, in its middleware before `next`, or in its own `OnStarting`) wins and is never doubled: the library decides
  when the answer starts, after the app's callbacks. The start logs one Information line naming the policy and where it comes from.
  **This replaces the earlier BREAKING note of P3** (a fixed `microphone=()` default would have silently broken dictation in every
  speech app): old (before P3) no header in the local mode → new: the automatic policy above, which keeps the microphone for speech
  apps. Still a change for an app **without** speech that serves its page from the API in the local mode: its page now gets
  `microphone=()`. The `PermissionsPolicy` property is now `string?` (it was `string` with the fixed default). The other server-mode
  headers (CSP, X-Frame-Options, nosniff, Referrer-Policy, HSTS) stay server-mode only. A 400 from the framework's default host
  filter, which runs before the library's steps, carries no header;

- the **host filter** accepts only `localhost`, `127.0.0.1` and `[::1]` (any port), no empty host (`Hosting:LocalHostFilteringEnabled = false`
  switches it off for an app with its own filter; then a `*` in `AllowedHosts` is only warned about, once per start; an app that writes
  that warning itself sets `WarnOnWildcardAllowedHosts = false` (default `true`) so it appears once, from the app).
  `Hosting:OmitLoopbackHosts = true` (default off, G2 2026-12-18) drops the three loopback names for a server reached only by its
  public name: the host list is then `LanHosts` alone (400 for `localhost`), and their origins are no longer the API's own either. It
  needs `AllowLanAccess` and at least one valid `LanHosts` entry, else the start stops (`OmitLoopbackHostsProblem`: the list would be
  empty and the framework would refill it from `AllowedHosts`, e.g. `*`). The resolved check below still refuses a list the app widens
  again (a loopback name, `*`, another host) or empties; narrowing it to the public host is accepted;
- the **Origin rule** (item 6 below, `Hosting:LocalOriginRuleEnabled = false` switches it off): a write passes when its `Origin` is the
  API's own under any of the three loopback names (same scheme, same port as the `Host` header: a page on `http://localhost:5180` may write
  to `http://127.0.0.1:5180`, which the browser labels cross-site), or one of the extra origins below. A dev server on another port that
  proxies `/api` must keep the `Host` header (Angular `proxy.conf.json`: `"changeOrigin": false`, as the demo does) or list its origin in
  `AllowedCookieOrigins` (its page signs in by cookie);
- **binding:** a listener beyond this computer (a non-loopback URL or Kestrel endpoint, `http://*:…`, `0.0.0.0`, the port settings
  `http_ports`/`https_ports` and so `ASPNETCORE_HTTP_PORTS`, or after the start a listener added in code) stops the start unless
  `Hosting:AllowLanAccess = true` (`options.Hosting.AllowLanAccess`, default off). With it, the host filter also accepts
  `Hosting:LanHosts` (host names or addresses, no port) and the Origin rule their same-port origins. Unix sockets and named pipes are local.
  **With `AllowLanAccess` a loopback origin (`http://localhost:<port>`, `127.0.0.1`, `[::1]`) is the API's own only when the
  connection itself is loopback** (G3, 2026-12-18; IPv4-mapped `::ffff:127.0.0.1` counts, a connection without a client address such
  as a Unix socket does not): for another device `localhost` is that device, so its page must not count as the API's. The owner at
  the LAN-mode PC keeps writing from `http://localhost:<port>`. Removing the loopback origins in the LAN mode altogether was the
  alternative; it was not chosen because it would refuse that owner, and listing `http://localhost:<port>` in `AllowedCookieOrigins`
  to reopen it would open it for every LAN client again. Without LAN access nothing changes (the start already refuses every listener
  beyond this computer). Limits: behind a proxy on the same machine every client arrives over loopback, so that setup needs
  `ExplicitOwnOriginsOnly` (G1). The host switch `ForwardedHeaders_Enabled` (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`) trusts
  `X-Forwarded-For` from any caller, so a LAN client could claim `127.0.0.1`: **with `AllowLanAccess` the start refuses it**
  (`LanForwardedHeadersProblem`, 2026-12-18; the message names the fix: `ExplicitOwnOriginsOnly` for a proxy on the same machine, or
  the server mode). Without LAN access the switch is still accepted. **BREAKING (forwarded headers):** old: the local mode with
  `AllowLanAccess` started with `ForwardedHeaders_Enabled` on → new: the start stops. **BREAKING (G3):** old: in the local mode with
  `AllowLanAccess`, a same-port loopback origin passed whatever the connection → new: 403 unless the connection is loopback (also 403
  over a Unix socket or named pipe; such a setup lists its page origin in `AllowedCookieOrigins`).
- **behind a reverse proxy in the local mode** (an app that keeps its own server hardening for now): the library's steps run before the
  app's `UseForwardedHeaders`, so they see the proxy's `Host` and plain http. A public name then gets 400 from the host filter, and an
  `https://name` Origin is not the "own origin" (scheme and port differ). Either switch both steps off (`LocalHostFilteringEnabled` and
  `LocalOriginRuleEnabled` = false, the app's own rules stay in charge), or set `AllowLanAccess = true`, `LanHosts = ["name"]` and
  `AllowedCookieOrigins = ["https://name"]` (the page there signs in by cookie). Better: the server mode.
- **only the listed origins are own** (`Hosting:ExplicitOwnOriginsOnly = true`, default off, G1 2026-12-18): behind a TLS proxy the
  library sees plain http, so with `LanHosts = ["name"]` it would also take `http://name` and `http://localhost` (port 80, the
  `Host` the proxy sends) as the API's own origin. With the switch the Origin rule takes no same-port origin under a local host name
  as own any more (loopback and LAN names alike); a cookie-signed write passes only from `AllowedCookieOrigins` (or Tauri with
  `AllowTauriOrigins`), `AllowedOrigins` as always only without the app's cookies. Without one such origin the start only
  logs a warning (`KcHostingWarnings.ExplicitOwnOriginsWithoutCookieOriginWarning`; a bearer-only app may want exactly that). The server mode ignores it (its own origin is `PublicOrigin` anyway). Pinned by
  `HostingGapsTests` (`G1_*`).

**The local-mode defaults fit exactly one setup: a single PC on loopback.** The host filter (loopback names only), the Origin rule
(same-port loopback origin or a listed extra origin) and the loopback-only binding together refuse every other setup, with 400 (host),
403 (write) or a start refusal (binding). Use the narrowest set that fits; each is pinned by a test `Setup_*` in
`CogiArt.Common.Api.Tests/Hosting/LocalModeTests.cs` (a typical request passes, a foreign origin and a foreign host are refused):

| Setup | Options (`o.Hosting.…`) |
| --- | --- |
| (a) single PC, browser and API on loopback | none: the defaults |
| (b1) the app's own reverse proxy (TLS) in the local mode, forwarding the public `Host` (nginx `proxy_set_header Host $host`) | `AllowLanAccess = true`, `LanHosts = ["notes.example.org"]`, `AllowedCookieOrigins = ["https://notes.example.org"]`. `AllowLanAccess` is needed **even when the proxy runs on the same machine**: `LanHosts` count only with it (`KcAllowedOrigins.LocalHosts`). It only permits a binding beyond this computer; the API can still listen on loopback only. The library sees plain http here, so `http://notes.example.org` and (from a loopback connection, e.g. the proxy on the same machine) `http://localhost` also count as own; add `ExplicitOwnOriginsOnly = true` (G1) to count only the listed origin, see (f) |
| (b2) the same proxy sending a loopback `Host` (nginx default `proxy_pass http://127.0.0.1:5180`) | `AllowedCookieOrigins = ["https://notes.example.org"]` only; the public name as `Host` is then refused (400). Same-port loopback origins (`http://127.0.0.1:5180`, `http://localhost:5180`) still count as own; `ExplicitOwnOriginsOnly = true` (G1) removes them |
| (c) LAN access (other devices reach the API directly) | `AllowLanAccess = true`, `LanHosts = ["pc.lan", "192.168.1.20"]` (the names and addresses the devices type). A web UI served by the API itself needs nothing more (same-port LAN origin = own origin); a web UI on another origin (e.g. `http://pc.lan:4300`) also `AllowedCookieOrigins = ["http://pc.lan:4300"]` |
| (d) browser extension with its own bearer token | `AllowedOrigins = ["chrome-extension://*", "moz-extension://*"]` (or exact ids), and `OriginRuleCookieNames` naming the app's cookies. Bearer only: a request from such an origin that carries an app cookie is refused; never put an extension origin into `AllowedCookieOrigins` |
| (e) Tauri shell | `AllowTauriOrigins = true` (`tauri://localhost`, `http(s)://tauri.localhost`, cookie-allowed) |
| (f) company server behind a TLS proxy in the local mode, reached only by its public name | (b1) plus `ExplicitOwnOriginsOnly = true` (G1: `http://notes.example.org` and `http://localhost` are no longer own) and `OmitLoopbackHosts = true` (G2: `localhost`, `127.0.0.1`, `[::1]` get 400). Health checks of the proxy must then use the public name. Better still: the server mode |

Sets combine (e.g. (c) plus (d)). Switching the guards off entirely (`LocalHostFilteringEnabled = false`, `LocalOriginRuleEnabled = false`)
is not a shortcut: without the host filter any host name is answered, so a page on a name rebound to 127.0.0.1 (DNS rebinding) can
**read** every GET answer of the API, because reads never pass the Origin rule (it checks only state-changing requests and WebSocket
upgrades); without the Origin rule any page can also write. Only an app with its own equivalent rules may do that.

**Extra origins (both modes):** `Hosting:AllowedOrigins` lists origins that are not the app's page but may write **without the app's
cookies**, e.g. a browser extension with its own bearer token (`chrome-extension://<id>`); exact, case ignored, and they pass even when
the fetch is labelled cross-site. `chrome-extension://*` and `moz-extension://*` accept every extension of that browser (Firefox gives
each installation its own id, so an exact Firefox entry is not possible). A request from such an origin that carries one of the app's
cookies (`OriginRuleCookieNames`; none declared: any cookie) is refused, writes and WebSocket upgrades alike, so no installed extension
can make a write signed by the owner's session. `Hosting:AllowedCookieOrigins` lists the origins that may also write **with** the
app's cookies: a page of the app on another origin, e.g. a dev server (`http://localhost:4300`) or the public name behind a TLS proxy in
the local mode; exact origins only (the two extension wildcards and every other wildcard stop the start there), and they need no entry
in `AllowedOrigins`. `Hosting:AllowTauriOrigins = true` adds `tauri://localhost`, `http://tauri.localhost` and `https://tauri.localhost`
(default off); they count as cookie-allowed, being the app's own window behind an explicit switch. `*`, `null`, paths and other
wildcards stop the start. **Breaking (2026-12-18):** an app that listed a cookie-signed page (dev server, public name behind a proxy) in
`AllowedOrigins` moves it to `AllowedCookieOrigins`.

**A page that shows several apps together:** its origin stands in `Hosting:FrameOrigins` of every app it shows (exact, default empty:
nothing changes), and in none of the other lists. It writes with the app's cookies, except for the steps that are done on the app's own
page (`KcOwnPage`): signing in, every entry of a password, code or proof, an emergency link and confirming its use, marking the notices of
`OwnerNotices` as seen, and everything that needs a fresh sign-in or sends content out anew (also taking the app off its source, a speech model download and switching a tool connection on), and what takes a stored key or token away
for good: deleting an AI provider (with or without a key) or its key, a tool connection, an access token, a paired device or a linked
app. Taking something away asks for no password. Those need exactly one `Origin`, the app's own: `PublicOrigin` in the server mode; in the local mode the API's own
origin or an entry of `AllowedCookieOrigins`. Any other request, also one without `Origin`, gets 403 with `X-Kc-Fresh-Sign-In: own-page`,
and the page offers the way to the app's own page. Signing out, switching off, taking other things away and the sign-in through the source stay open to the
frame. The proxy in between passes `Origin` on as it came and names the app in `Host`. In the server mode a Tauri window and the entries
of `AllowedCookieOrigins` are not the own page; in the local mode they are.

**One confirmation in a window of its own** (`Confirm/`): what needs the owner's yes, but no password, is confirmed at `/modal/confirm?ref=…` on
the app's own address, never inside the frame. The app registers one `IKcConfirmSource` (scoped), maps
`MapCogiArtCommonConfirm(configure)` with its owner policy, and serves the page at that path.

| Request | Answer |
|---|---|
| `GET api/common/confirm/{ref}` | `{"title","text","tag","details","detailsOpen"}`, plain text in the owner's language; `details` (or null) is what is technical, shown in a field of its own, closed unless `detailsOpen`; 404 unknown, settled or no longer open |
| `POST api/common/confirm/{ref}` with `{"tag"}` | from the app's own page alone, also without `FrameOrigins`, closed to a restricted session: 204 done, 409 another content by now, 404 no longer open |

`ref` has 1 to 128 characters of `A-Z a-z 0-9 - _`; an app with several sorts of things tells them apart in it (`draft-…`). The tag stands
for the title, the text, the details and `KcConfirmation.Version`, so a yes holds for exactly what was shown. `Version` stands for the whole content the
yes sets off, also for what the text shortens: for a tool call the tool and all its arguments, for a draft the SHA-256 of the draft with its
recipients, for a search its words. `ConfirmAsync` compares it once more in the transaction of its change. Cancelling calls nothing. With a
source registered every other path under `/modal/` is an empty 404, and all of them carry `frame-ancestors 'none'`, `X-Frame-Options: DENY`
and `Cross-Origin-Opener-Policy: same-origin`.

Every writing route (anything but GET, HEAD, OPTIONS and TRACE, and a WebSocket) states who may call it, on a controller or action with
`[KcWrite(KcWriteKind.Ordinary)]`, on a route, group or hub with `.WithWriteKind(KcWriteKind.Ordinary)`:

| Kind | From the frame | Without `Origin` |
|---|---|---|
| `Ordinary` | yes | as before |
| `OwnPage` (`.RequireOwnPage()`; also every route with `RequireFreshOwnerSignIn`, `ProvenAtHouse` or `RefusedAtHouse`) | no | no |
| `Program` (tools, devices, servers) | no | as before |
| none | no | as before |

Of several marks (a group and its route, a controller and its action) the strictest counts. A route that is such a step only for some of its requests is `Ordinary` and asks `KcOwnPage.IsElsewhere(http)` itself. `OwnPage` holds for
reading too, and a browser sends no `Origin` when it reads: a route that shows a token or a code is a `POST`. The kinds apply when the
route is chosen; the app changes nothing in its pipeline. Two guard tests of the app:

```csharp
KcWriteKinds.Unclassified(app.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();
// What answers outside the routes, each looked at once; a new place turns the test red. Ready-made steps (static files) are not listed.
KcPipelineSteps.In(apiProjectFolder).ShouldBe(["Presentation/Hosting/UiSetup.cs: UseWhen", "Program.cs: UseMiddleware<RequestGuard>"]);
```

While `FrameOrigins` is set, `GET /api/common/frame` answers `{"writeRules":1}` (`KcFrameSignal`), without a sign-in. The proxy of the frame
passes writes only to an app that answers 200 with JSON and at least the version it needs.

**Server mode** is for an API on a server behind a reverse proxy (TLS ends at the proxy) and starts **only** when every check below passes.

```csharp
builder.Services.AddDataProtection()                          // the app's own key ring; the library never calls AddDataProtection
    .SetApplicationName("MyApp")
    .PersistKeysToFileSystem(new DirectoryInfo("/var/lib/myapp/keyring"))
    .ProtectKeysWithCertificate(certificate);                 // on Windows ProtectKeysWithDpapi() is accepted too
builder.Services.AddCogiArtCommon<MyDbContext>(o =>
{
    o.Hosting.Mode = KcHostingMode.Server;
    o.Hosting.PublicOrigin = "https://app.example.org";
    o.Hosting.UnixSocketPath = "/run/myapp/api.sock";       // or TrustedProxyNetwork = "172.30.0.0/24" with TCP listeners
    o.Hosting.KeyRingPath = "/var/lib/myapp/keyring";
    o.Hosting.DataPaths["helpers"] = "/var/lib/myapp/helpers";
    o.Hosting.RequiredDataPaths = ["helpers"];
    o.Hosting.OriginRuleExemptPaths = ["/api/tokens/exchange"]; // exact paths that take a bearer token only
    o.Hosting.OriginRuleCookieNames = ["session"];            // the app's own sign-in cookies (base names), see item 6
    // o.Hosting.PermissionsPolicy = "...";   // optional: automatic (microphone for the speech area) when unset
});
builder.Services.AddHealthChecks().AddCheck<KcForwardedHeadersHealthCheck>("forwarded-headers");   // optional
// in the server mode do NOT call app.UseForwardedHeaders() or app.UseHsts(): the library puts its steps in front of the pipeline
```

**Start checks (server mode, fail closed):**

- not in the `Development` environment (detailed error pages);
- the host switch `ForwardedHeaders_Enabled` (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`) is off: it adds the framework's own
  forwarded-headers step in front of the library's and trusts every caller; and the app's own `ForwardedHeadersOptions` must not apply
  forwarded headers with both `KnownProxies` and `KnownIPNetworks` emptied (trust-all, the usual container recipe);
- `PublicOrigin`: https with a DNS host of at least two labels and nothing else (no path, query, fragment, user info, IP address or
  localhost);
- proxy trust, one of two: **every** listener is a Unix domain socket (`UnixSocketPath` and/or `urls=http://unix:/…`) and
  `TrustedProxyNetwork` is empty; or TCP listeners only and `TrustedProxyNetwork` is a private CIDR (RFC 1918 / ULA, at least /16 or
  /64), **never loopback** (every local process can open a loopback port). Sockets next to TCP, named pipes and (after the start) a
  listener added in code that does not fit (a TCP address next to the trusted socket, a socket or pipe next to the proxy network)
  stop the host. **Docker:** the .NET images set `ASPNETCORE_HTTP_PORTS=8080`, a TCP listener on every interface; next to a socket it is
  refused (clear it: `ASPNETCORE_HTTP_PORTS=`), with a proxy network it is the TCP listener;
- `AllowedHosts` (configuration) unset, loopback names only, or exactly the public host; the **resolved** `HostFilteringOptions` (after
  every `Configure`/`PostConfigure` of the app) must allow exactly the public host (`*`, another host or an empty list, on which the
  framework's filter fails every request, stop the start). The local mode checks the resolved options too: only its local hosts;
- Unix socket (skipped on Windows): its folder must exist before the start (systemd `RuntimeDirectory`), give other users no access
  and its group **no write** (0750 or 2750; a group member could otherwise replace the socket file). The group must be **dedicated to
  the proxy user**; the socket gets that group only through setgid on the folder (2750) or `Group=` in the systemd unit (the service's
  primary group). After binding the library sets the socket to **0660** and reads the mode back; a failure or another mode stops the
  host. Until that check is done every request gets **503**. Kestrel creates the socket with the process umask, so run the service
  with `UMask=0077` (the socket is 0600 until the library opens it to the group). The owner of the socket is not compared (no portable
  API); the closed folder covers that;
- key ring: `KeyRingPath` absolute and outside the app's folders; the app's Data Protection must persist exactly there
  (`FileSystemXmlRepository`) and protect keys with a certificate (or DPAPI/DPAPI-NG on Windows); every key file already in the
  folder must be encrypted. Custom repositories or encryptors are refused (the library cannot judge them). When that holds, the start
  first reads and writes nothing: the app's encryptor and decryptor must round-trip a value in memory, every key of the folder that
  has neither expired nor been revoked must be decryptable, and when all keys have, the most recently created one must be (other
  expired or revoked keys that cannot be read only log a warning with their number). After a change of the key ring certificate,
  name the earlier one with `UnprotectKeysWithAnyCertificate`, or its keys count as unreadable. Only when this and every other start check before the port is bound pass, the
  start protects and unprotects a probe (purpose `CogiArt.Common.Hosting.KeyRingCheck`; it creates a key when the ring has no usable
  one, so the first start creates the first key there) and reads the keys again. A certificate without its private key, a key the app
  cannot decrypt or a half-written key file stops the start; a start refused by these checks leaves the folder unchanged.
  `KcKeyRingCheck.RoundTripProblems` called with automatic key generation off skips the probe when every key has expired or been revoked.
  The commands of the app's command line run on a host that is never started: in the server mode each of them applies the same
  read-only checks first and does not run when they find a problem. The exceptions are `--check-key-ring`, which is such a check, and
  `--emergency-link revoke-all`: it runs
  without them, with automatic key generation switched off for that run.
  Certificate expiry is not checked;
- `DataPaths` and `KeyRingPath`: each absolute, outside the content root and the app's binaries **and not containing them** (e.g. not
  their parent), compared after resolving symbolic links and junctions in every component; names in `RequiredDataPaths` must be set.
  Read them with `o.Hosting.DataPath(name)`.

**A lost key ring certificate.** This procedure has not been rehearsed yet. While the ring cannot be read, the app does not start and no
command of the library runs, except `--check-key-ring` (below, it only answers) and `--emergency-link revoke-all` (it only ends links
and sessions and creates no key, so a rollback
with `deploy/server` still works). First restore the certificate or the key folder from the backup and delete nothing. Only when both
ways are gone, everything the old keys protected is lost; then:

1. Stop the service.
2. Move the files of the key ring folder (`KeyRingPath`) into a folder of their own, outside it. Do not delete them: a certificate found
   later opens them again.
3. Make a new certificate and name it in the settings. With `deploy/server` and `KEYRING_CERTIFICATE=yes`: move
   `/etc/<app>/keyring-certificate.pfx` aside, take the lines `Security__KeyRingCertificatePath` and
   `Security__KeyRingCertificatePassword` out of `/etc/<app>/<app>.env` (keep a copy), and run setup again.
4. Start the service; the start creates the first key. Every session cookie is now void.
5. Where the owner has an authenticator, as in the server mode, reset the sign-in: `<app>-owner --reset-owner --confirm`, then restart and
   set up anew (`--setup-link`). Its secret cannot be opened, so no code is accepted; a recovery code still signs in, but that session is
   restricted and can neither set up a new authenticator nor change the AI providers. A reset also removes recovery codes, MCP tokens,
   paired devices and connections to other apps. An app whose owner signs in at the house has no authenticator of its own: instead of a
   reset, pair it with the house again (`--pair-offer` there, piped into `--link-to-house` here), which replaces the link.
6. Enter again what the old keys protected: the API keys of the AI providers, the connections to and from other apps, and whatever the
   app protects itself. The keys of the audit trails are replaced by themselves; new entries do not compare with older ones.

**Ending an access while the ring cannot be read.** In the server mode `--app-token revoke-all` and `deny`, `--app-connection
separate-all` and `--disconnect-all-apps` do not run then. If the service still runs, no command ends what it grants: stop the service.
Stopping ends nothing for good, so once the ring can be used again run these commands before the service starts.

**Key ring check of a new release (`--check-key-ring`).** `KcKeyRingCheckCommandLine` tells before a switch whether this program can
work with the key ring and the database that are there. It prints exactly one word: `yes` (exit 0, the ring fits the rules and holds
keys this program can read, and the secrets stored in the database open), `no` (1, a rule is broken, a key cannot be read, stored secrets
do not open or the app's setup failed), and without any key what the database says: `empty` (2, no database, no tables or nothing protected in it), `lost` (3, it holds an owner or a protected value whose
keys are gone) or `unknown` (4, it could not be asked: no connection, a missing right; never read it as `empty`; also with a readable ring). Outside the server
mode it is `yes`. It writes nothing, migrates nothing and opens no port. The app calls it as the **first lines of its `Program.cs`**,
before its own builder and any migration:

`yes` does not say that every stored value can be opened. It is still `yes`, for example, when an expired or revoked key that cannot be
read lies beside readable ones, or when one key file is missing beside others, as long as one stored secret of each purpose opens.

```csharp
if (KcKeyRingCheckCommandLine.IsRequested(args)) return await KcKeyRingCheckCommandLine.RunAsync(args, MyKeyRing.Configure, Console.Out);

// MyKeyRing.Configure: the same methods the start uses; they must not write anything
public static void Configure(WebApplicationBuilder builder, KcKeyRingCheckSetup check)
{
    builder.Configuration.AddMySecretFiles();                       // the app's own configuration sources, if any
    builder.Services.AddMyDataProtection(builder.Configuration);
    MyHosting.Apply(check.Hosting, builder.Configuration);          // the mode and KeyRingPath
    MyLlmSettings.Apply(check.Common.Llm);                          // every area with a SecretPurpose: Llm, Auth, McpClient, AppLink
    check.ConnectionString = builder.Configuration.GetConnectionString("Default");
    // check.FindOwnProblems = services => [...];                   // optional: the app's own rules, in the server mode only
}
```

A changed purpose or application name leaves every key readable and still opens nothing that is stored. So the check also opens the
secrets of the areas whose `SecretPurpose` stands in `check.Common` (AI provider keys, authenticator, tokens of connected apps, app
links): one that opens is enough per purpose, so a secret lost earlier does not stop an update, none stored is fine, and a table or
column an older database does not have yet holds nothing. Ended app links do not count, nor does an own authenticator while
`Auth.SignInAtHouse` is on, so set that as for a start. An area whose settings are not applied here is not looked at. After a lost key
ring the answer stays `no` while a purpose has only secrets of the old keys; enter them again or remove them.

A setup that throws counts as `no`, so read the connection string without a check that throws. An app lists `key-ring-check` in
`RELEASE_COMMANDS` of its `deploy/app.conf` **only once it has this command**: a release that does not know the switch would start as a
second server. The database is asked by `KcProtectedDataCheck`, which goes by names alone (a row in `owner_account`, or a value in a
text or bytea column with `protected` in its name), so it also answers for a database that is not migrated yet. Every column that takes
the result of a `Protect` call therefore needs `Protected` in its name; an app guards that with a test:
`KcProtectedNameGuard.Problems(<source texts by path>, <KcProtectedNameException list>)` is empty. The guard fails on doubt: a call whose
target it cannot see (a method argument, a return value, a local variable) is a finding unless the list names it with a reason. It does
not see a column name mapped by hand or a protecting method with another name.

**Outbound address guard (server mode, recommended).** The server mode does not switch the SSRF guard of the model and cloud speech
clients on by itself (owner rule: the library never blocks private addresses on its own), but with the LLM area on and
`o.OutboundAddressGuard.Enabled` unset it logs a start warning. On a server set it to `true`, with `AllowedPrivateEndpoints` for the
server's own local AI (e.g. `localhost:11434`), or to `false` to confirm the decision; details in section 7.

**What the server mode adds to every request** (an `IStartupFilter`, so it runs before the app's own middlewares, in this order):

1. The host filter (only the public host; also for a host built without the default one), then 503 until the socket check is done (see above).
2. Forwarded headers `X-Forwarded-For` and `X-Forwarded-Proto`, **one hop**, with the library's own options (the app's
   `ForwardedHeadersOptions` stay untouched): behind the socket only for a connection without a client address (that is the socket),
   otherwise only from an address in `TrustedProxyNetwork` (IPv4-mapped addresses count), never from a connection without an
   address; loopback and everyone else never. The proxy must
   **overwrite** `X-Forwarded-For` with the real client (Caddy: `header_up X-Forwarded-For {remote_host}`), not append to it.
3. Leftover check: when a request still carries `X-Forwarded-For` or `X-Forwarded-Proto` after step 2 (the step removes what it
   applied), it did not come from the trusted proxy, or the proxy sent more than one hop. The library logs a Warning (without the
   header value) for the first leftover of each episode and sets `KcForwardedHeadersState.UnprocessedForwardedHeadersSeen`;
   `KcForwardedHeadersHealthCheck` then reports *Degraded* while the last leftover is younger than **15 minutes**
   (`KcHostingDefaults.ForwardedHeadersLeftoverQuietPeriod`): one stray request degrades it for that time, a lasting misconfiguration
   keeps it degraded. **Without working forwarded headers every client behind the proxy has the proxy's address and shares one
   brake key** (the MCP sign-in brake, the app's own sign-in brakes): one guesser locks everybody out.
4. HSTS on https answers (after step 2: forwarded https): `max-age` = `HstsMaxAgeDays` (365), `includeSubDomains`
   (`HstsIncludeSubDomains`, default on: it covers the app's own sub-hosts and preload needs it; with a public origin on the **apex** of
   a domain, `https://example.org`, it forces https on every host of that domain for a year, also on unrelated http-only hosts, so such
   an installation switches it off), `preload` only with `HstsPreload = true` (default off; preload is hard to undo).
5. Security headers on every answer, refusals included (a header the app already set on the answer wins): `X-Content-Type-Options:
   nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Content-Security-Policy` = `ContentSecurityPolicy`,
   `Permissions-Policy` = the automatic or explicit policy of the local-mode item above (speech area on: `microphone=(self), …`;
   off: `microphone=(), …`; blank option: none; the app's own header wins, never doubled). `Cache-Control` for the app's API stays the app's.
6. Origin rule (also in the local mode, see above) for writes (every method but GET, HEAD, OPTIONS, TRACE) and for every WebSocket
   upgrade (`Upgrade: websocket`, any method), 403 with an empty body. An `Origin` that is exactly one value and one of the extra
   origins passes whatever `Sec-Fetch-Site` says (`AllowedOrigins` only without an app cookie; `AllowedCookieOrigins` and Tauri also
   with one). Otherwise refused: `Sec-Fetch-Site` `cross-site` or
   `same-site`; an `Origin` that is not exactly one value equal to `PublicOrigin` (case ignored; `null` refused); without `Origin`, one
   of the app's own cookies unless `Sec-Fetch-Site: same-origin`. The app's cookies are `OriginRuleCookieNames` (base names as given
   to `KcHostingCookies`, matched with and without `__Host-`, or fixed full names such as `__Host-app_webauthn`); any other cookie (a
   cookie jar, a CDN cookie like `__cf_bm`) is ignored. **Without declared names every cookie counts** (fail closed: a bearer client
   with a stray cookie and no Origin is then refused). A write with no app cookie and no Origin (a script with a bearer token, e.g. an
   MCP client) passes. Exempt: exact paths in `OriginRuleExemptPaths` and, with the MCP area on, `o.Mcp.Route` (it has its own Origin
   rule). The app's own CSRF rule (e.g. a custom request header) stays.

**Cookies:** `KcHostingCookies.Apply(cookieBuilder, "session", mode)` (authentication, session, antiforgery) or
`Response.Cookies.Append(KcHostingCookies.Name("session", mode), value, KcHostingCookies.Options(mode))`. Server mode:
`__Host-session`, Secure always, path `/`, no Domain; local: `session`, Secure on https only. Both HttpOnly, SameSite Strict. Declare
the same base names in `OriginRuleCookieNames`.

**Browser extensions with a device token.** An extension that signs in with its own bearer token (fetch with
`credentials: 'omit'`, `Authorization: Bearer …`) still sends its `Origin` (`chrome-extension://…`, `moz-extension://…`) on writes, and
its routes are usually parametrised (`…/entries/{id}`), so `OriginRuleExemptPaths` (exact) cannot cover them. List the extension origins
in `AllowedOrigins` (`chrome-extension://*`, `moz-extension://*` when the ids are not known in advance); the device route then keeps
working in both modes. That bearer-only allowance is enough: the extension sends no cookie (`credentials: 'omit'`), and since
2026-12-18 an extension origin that does carry one of the app's cookies is refused (only `AllowedCookieOrigins`, which takes no
wildcard, lets an origin write with them). Auditus' extension therefore needs nothing more. The app's own checks (device token,
origin bound at pairing, request header) stay in the app.

**Switching an existing app to `Mode = Server`.** Set the mode and the settings above, then remove what the library now does, or the
app runs two diverging copies of it:

- its own `UseForwardedHeaders()` and `ForwardedHeadersOptions` configuration (a trust-all configuration now stops the start);
- `AddHsts`/`UseHsts`;
- its own security-headers middleware (nosniff, X-Frame-Options, Referrer-Policy, CSP, Permissions-Policy); keep only what the
  library leaves to the app (`Cache-Control` of its API) and move a different CSP into `ContentSecurityPolicy`;
- its own host filtering: `HostFilteringOptions` configuration and `UseHostFiltering` (an `AllowedHosts` of loopback names or the
  public host may stay; anything else stops the start);
- its own Origin / `Sec-Fetch-Site` checks for writes (keep an app-specific request header);
- its own Unix-socket file-mode step and its own server-mode start check (the library sets 0660 and checks folder, listeners, key ring
  and data paths);
- its own cookie names and `__Host-` switch: use `KcHostingCookies.Apply`/`Name` and declare the names in `OriginRuleCookieNames`.

Against Auditus `3e584f76` (read-only clone; Auditus does not use the hosting area yet) that means: `CogiArt.Auditus.Api/Program.cs:471`
`UseAuditusForwardedHeaders` and `Presentation/Hosting/DeploymentSetup.cs:63-73` (behind the socket both lists stay cleared, which the new
check refuses) and `:129-146`; `Program.cs:472` `UseAuditusHsts` with `DeploymentSetup.cs:83-88` (`AddHsts`) and `:190` (`UseHsts`);
`Program.cs:473` `SecurityHeadersMiddleware` with `Presentation/Constants/SecurityHeaderValues.cs:12-20` (keep the `/api`
`Cache-Control: no-store` of line 21; its `microphone=(self)` is the automatic policy with the speech area on); `DeploymentSetup.cs:58-62`
(`HostFilteringOptions` of the internet mode; `appsettings.json:9` `AllowedHosts` `localhost;127.0.0.1` may stay); the cross-site and
foreign-Origin rules of `Presentation/Middleware/RequestGuardMiddleware.cs:46` and `:51` (lines 75-83) — the `X-Auditus-Request`
header rule (`:61`) and the device-route header rule (`:41-44`) stay, and its device-route exemption becomes
`AllowedOrigins = ["chrome-extension://*", "moz-extension://*"]` (the extension sends a device bearer token with
`credentials: 'omit'` from `CogiArt.Auditus.Extension/src/api/vault-api.ts:187-193`, no cookie; pairing accepts any well-formed
extension origin, `Domain/Services/ExtensionOriginRule.cs:20`), needed in the local mode as well; `DeploymentSetup.cs:153-182`
(`UseAuditusUnixSocketFileMode`, `Program.cs:453`) and the listener/proxy parts of `InternetModeStartupCheck.cs`; the cookie switch
`DeploymentSetup.cs:74-82` with `Presentation/Constants/SessionCookie.cs:13-14` becomes `KcHostingCookies.Apply(cookie, "auditus_session", mode)`,
and `OriginRuleCookieNames = ["auditus_session", "__Host-auditus_webauthn"]` (`PasskeyCookie.cs:12`). The key ring
(`Infrastructure/Security/DataProtectionSetup.cs:55-56`) stays the app's but needs `ProtectKeysWithCertificate` on Linux and
`Hosting.KeyRingPath` = its `Security:KeyRingPath`; the mode comes from `Auditus:Deployment` (`Program.cs:71`) and must be mapped
inside the `AddCogiArtCommon` callback. Its `CanonicalLocalHostMiddleware` (localhost → 127.0.0.1 redirect) keeps working: the library's
local host list contains both names. Not built or run against Auditus.

**Deliberate differences from the reference app (CogiArt.Auditus `3e584f76`):** loopback is never a trusted proxy; the key ring is
checked by its protection (certificate, DPAPI on Windows) and a read-back, not by file permissions; the local mode filters hosts,
checks origins and refuses a binding beyond this computer instead of only warning; Development, named pipes, `*` in `AllowedHosts`,
`ForwardedHeaders_Enabled`, trust-all app forwarded-headers options and a listener added in code that does not fit the trust are
refused; a socket folder open to others or writable by its group and a failed or wrong socket mode stop the host (the reference only
logs a failed mode change); the Origin rule also refuses an app-cookie write without Origin, a same-site fetch and a foreign WebSocket
upgrade; CSP and Permissions-Policy are options (Permissions-Policy automatic: microphone only for the app's own page and only with the speech area).

**Linux (reference deployment):** systemd unit with `User=myapp`, `Group=myapp-proxy` (shared only with the proxy user),
`RuntimeDirectory=myapp`, `RuntimeDirectoryMode=0750`, `UMask=0077`, `Environment=ASPNETCORE_ENVIRONMENT=Production`; the proxy
connects to `unix//run/myapp/api.sock` and sets `header_up X-Forwarded-For {remote_host}` and `header_up -Forwarded`. **Not run on
Linux by this repository:** the tests run on Windows (socket rules with a fake file system; the real socket test uses Windows
AF_UNIX, where file modes do not exist; links are tested with junctions).

**Behind a reverse proxy (nginx).** The recommended setup: nginx ends TLS and talks to the API over the Unix socket
(`Hosting.UnixSocketPath`, every listener a socket, `TrustedProxyNetwork` empty). Checked by the kit `deploy/linux-check/` (Docker
Compose, demo API, nginx 1.30, `run.sh`; its README lists what each check proves and what is still unverified). **State 2026-12-18:**
the kit (commit `107985b`) passed on Linux: Ubuntu 24.04 with Docker on a build runner, real nginx 1.30 over the socket, 90 of 90
checks, 215 s (socket 0660 in a 2750 folder, Host 421/400, 413 on `/mcp`, `__Host-` cookie, a forged `X-Forwarded-For` overwritten,
device pairing, MCP with the `Mcp-*` headers, McpClient confirm once, key ring encrypted with an X509 certificate and unchanged after
an API restart, a stalled upstream ends in 504 after 75 s). A second run with the outbound address guard on (commit `2824ba1`)
passed 96 of 96 checks in 148 s: 169.254.169.254, compose-internal names, the decimal 127 form and `[::127.0.0.1]` were refused as
`AddressNotAllowed` before any connection (counting listeners saw 0), the allow-listed fake model server was reached. The block below is the one that run used:

```nginx
upstream kc_api {
    server unix:/run/myapp/api.sock;
    keepalive 16;
}

# Unknown names: no answer on port 80, no TLS handshake for an unknown SNI, 421 for a known SNI with a foreign Host header.
server {
    listen 80 default_server;
    server_name _;
    return 444;
}

server {
    listen 443 ssl default_server;
    server_name _;
    ssl_reject_handshake on;
    return 421;
}

server {
    listen 80;
    server_name app.example.org;
    return 301 https://app.example.org$request_uri;
}

server {
    listen 443 ssl;
    http2 on;
    server_name app.example.org;

    ssl_certificate /etc/nginx/tls/server.crt;
    ssl_certificate_key /etc/nginx/tls/server.key;
    ssl_protocols TLSv1.2 TLSv1.3;
    ssl_session_cache shared:kc_tls:1m;
    ssl_session_tickets off;

    client_max_body_size 1m;
    client_header_timeout 15s;
    client_body_timeout 15s;
    send_timeout 30s;
    keepalive_timeout 30s;

    proxy_http_version 1.1;
    proxy_set_header Connection "";
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $remote_addr;
    proxy_set_header X-Forwarded-Proto $scheme;
    proxy_set_header X-Forwarded-Host "";
    proxy_set_header Forwarded "";
    proxy_connect_timeout 5s;
    proxy_send_timeout 30s;
    proxy_read_timeout 60s;
    proxy_redirect off;

    location / {
        proxy_pass http://kc_api;
    }

    location = /mcp {
        proxy_buffering off;
        proxy_request_buffering off;
        proxy_cache off;
        gzip off;
        proxy_read_timeout 75s;
        proxy_send_timeout 75s;
        proxy_pass http://kc_api;
    }
}
```

What matters, and the matching library options:

- **Socket and group.** `upstream … unix:/run/myapp/api.sock` = `o.Hosting.UnixSocketPath`. The folder is `2750` (or `0750` with
  `Group=` in the unit), owned by the app user and a group of its own that only nginx's workers share (`user nginx myapp-proxy;` in
  `nginx.conf`, or that group as a supplementary group of the nginx user); the library opens the socket to `0660` after binding. The
  API has no TCP listener: no `urls`, no `Kestrel:Endpoints`, `ASPNETCORE_HTTP_PORTS` empty (the .NET container images set 8080).
- **Forwarded headers.** `X-Forwarded-For $remote_addr` and `X-Forwarded-Proto $scheme` **overwrite** what the client sent (one hop:
  `$proxy_add_x_forwarded_for` would append, the library would then see a leftover and warn). The library applies them only from the
  socket and does not read `X-Forwarded-Host` or `Forwarded`; the block clears both so no client can smuggle them past the proxy.
  `Host $host` sends the public name, which must be the host of `o.Hosting.PublicOrigin` (the library's host filter allows exactly
  that host). Do not call `UseForwardedHeaders()` in the app and keep `ASPNETCORE_FORWARDEDHEADERS_ENABLED` off.
- **Unknown names.** The catch-all servers refuse other names before the app (444 on port 80, no TLS handshake for an unknown SNI, 421
  for a foreign `Host` on a known SNI); the library's host filter refuses them again (400) should a request reach the socket.
- **MCP route.** nginx passes every request header unchanged, so `Authorization`, `MCP-Protocol-Version`, `Mcp-Method`, `Mcp-Name`
  and `Mcp-Param-*` arrive without any directive: never add `proxy_pass_request_headers off` or a whitelist, and leave
  `underscores_in_headers` off (no MCP header has an underscore). A proxy that drops `Mcp-Method` sends every 2026-07-28 client into
  the fallback (section 8). `location = /mcp` (= `o.Mcp.Route`) turns buffering off both ways for the Server-Sent Events and gives a
  read deadline above the library's longest wait (tool call 30 s, job wait 25 s) that still ends a stalled upstream (the kit expects
  504 at 75 s).
- **Limits.** `client_max_body_size 1m` refuses large bodies before the API (the library's own limits stay: 16 KB on the McpClient
  routes, the MCP route gate); client and upstream timeouts are short except on `/mcp`.
- **Headers the app sends.** HSTS (`o.Hosting.HstsMaxAgeDays`, `HstsIncludeSubDomains`, `HstsPreload`), CSP, `X-Frame-Options`,
  `nosniff`, `Referrer-Policy` and `Permissions-Policy` come from the library in the server mode: do not add them in nginx as well
  (a browser would get two values). Add HSTS in nginx only for paths nginx serves itself.
- **Key ring.** Unrelated to nginx but part of the same deployment: `PersistKeysToFileSystem(o.Hosting.KeyRingPath)` and
  `ProtectKeysWithCertificate(…)` with an RSA certificate; the kit checks that a restart keeps the stored TOTP secret and McpClient
  tokens readable.

**Demo:** the local demo (`http://127.0.0.1:5180`) runs in the local mode with the framework's default key ring (no
`PersistKeysTo…`): on Windows that is the profile folder with DPAPI and the start is quiet; off Windows the keys sit unencrypted in
`~/.aspnet/DataProtection-Keys` and the Devices area honestly logs `UnprotectedAtRestMessage` (a demo, not a recommended setup). The dev server on `http://localhost:4300` proxies `/api`
with `changeOrigin: false`, so its writes carry the API's own origin. `ASPNETCORE_ENVIRONMENT=Server` loads `appsettings.Server.json`
(TCP `127.0.0.1:5181`, proxy network `10.250.0.0/24`, public origin `https://demo.cogiart-common.example.org`, key ring under
`C:\ProgramData\CogiArt.Common.Demo\keyring` with DPAPI, microphone allowed; off Windows set `Demo:KeyRingCertificate`).
`pwsh scripts/demo-server-check.ps1` builds it into `artifacts/demo-server`, starts it, checks the host filter, the headers, the Origin
rule, the leftover warning, the owner setup with setup code and authenticator (Auth area, own database `cogiart_common_demo_server`,
`--reset-owner` first), that anonymous reads and writes on preferences and LLM are 401, and that a public origin outside
`example.org`/`example.com` is refused, and stops it. In that profile the
demo UI (Origin `http://localhost:4300`) is refused by design, and the demo's fake speech services in the same host answer 400 to the
library's own calls to `127.0.0.1` (host filter); a real speech service runs elsewhere. The demo's fake speech, cleanup and LLM
services answer without a sign-in: the demo therefore refuses the server mode unless the public origin lies below `example.org` or
`example.com` (`DemoServerGuard`). Never expose it.

### 11. Auth (owner sign-in kit, opt-in)

One owner per installation signs in with a password, optionally (local mode) or necessarily (server mode) with an authenticator
app (TOTP, RFC 6238) and single-use recovery codes. Ported from Auditus `3e584f76` (login, setup code, sessions, brake, sign-in log,
TOTP, step-up, owner reset) without app names. Signing in with a passkey is **not** part of the library; confirming an action with one is, see "Passkeys as own proof".

#### API

```csharp
builder.Services.AddDataProtection().SetApplicationName("MyApp");   // the app's own key ring; the library never calls AddDataProtection
builder.Services.AddAuthorization();
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Auth.Enabled = true;                         // default off
    o.Auth.SecretPurpose = "MyApp.Auth.v1";        // Data Protection purpose of the stored TOTP secret (required)
    o.Auth.TotpIssuer = "MyApp";                   // name in the authenticator app (required)
    // o.Auth.RequireSetupCode = true; o.Auth.SetupCodeFile = "/var/lib/myapp/setup-code.txt"; // always on in the server mode
});

modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Llm | CogiArtCommonAreas.Auth); // tables owner_account, owner_session,
                                                                                             // owner_recovery_code, sign_in_event, auth_throttle

var app = builder.Build();
if (KcOwnerCommandLine.IsRequested(args)) return await KcOwnerCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
// migrate BEFORE Run(): the setup code step at start reads the owner row
app.UseAuthentication();
app.UseAuthorization();
app.MapCogiArtCommonAuth((endpoint, kind) => { /* KcAuthEndpointKind: AnonymousRead/AnonymousWrite/OwnerRead/OwnerWrite */ });
app.MapCogiArtCommonPreferences((endpoint, kind) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
app.MapCogiArtCommonSpeech((endpoint, kind) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
app.MapCogiArtCommonLlm((endpoint, kind) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName);             // token routes need a fresh sign-in (FreshSignInForMcpTokens)
```

- **Owner routes must be pinned.** With Auth on, every endpoint of preferences, speech and LLM carries `KcOwnerEndpointMetadata`; a
  start check (after the endpoints exist) **stops the server mode** and logs a warning in the local mode when one of them has no
  authorization requirement (`KcAuthOptions.UnprotectedOwnerEndpointsMessage` + the routes). An app's own CSRF header stays an extra
  (the demo keeps `X-Kc-Demo-Request` on writes).
- **Cookie scheme** `CogiArtCommonOwner` (`SchemeName`), cookie `owner_session` (`CookieName`; `__Host-owner_session` in the server mode
  through `KcHostingCookies`; Secure always in the server mode, as the request locally; HttpOnly, SameSite Strict), lifetime 7 days, not sliding; the cookie only carries a random
  token, the row `owner_session` holds its hash (idle 48 h, absolute 7 days, at most 10 active, fresh for 15 min). The cookie name joins
  `Hosting.OriginRuleCookieNames` by itself when the app declared that list (an empty list already counts every cookie).
- **Owner id:** a single row `owner_account.id = 1` (`ICurrentOwnerId` default); with the MCP area on, `IMcpOwnerGate` is replaced by
  `AuthMcpOwnerGate` (active only while the owner row exists).
- **Credential version (`owner_account.credential_version`):** a number with a random start per row, raised under the lock of the owner row
  by a new password, setting up or removing the authenticator, new recovery codes and signing out everywhere (not by a rehash). A
  sign-in opens a session only while the number it was checked against is stored; a change of the password, the authenticator or the
  recovery codes also needs its own session to be active. Raising it also deletes every waiting link code of a source, one offered by root
  included; connected apps stay. Ending a single session (signing out, a sign-off from a linked app) and a sign-in with a recovery code delete the waiting
  codes too, without raising the number; any other sign-in that replaces or pushes out a session leaves them. A link code is stored only while its session and
  the number hold (401 when the session ended, 409 with `code: "access-data-moved"` when only the number moved). An app with sessions of its own does both itself, see `AppLinkSourceService.CreateCodeAsync`. A new
  access token, a new tool connection or its new address or token, a new link to a source and the sign-in right given to a connected app are
  stored under the same check, with the same answers; what is already stored stays when a session ends. With the Auth area on, token or
  link routes mapped with another scheme than `Auth.SchemeName` log a warning at start. The column is part of the Auth model: run `dotnet ef migrations add <Name>`.
- **Password hashing:** ASP.NET Core `PasswordHasher<T>` V3 (PBKDF2-HMAC-SHA512, 100 000 iterations), behind `IOwnerPasswordHasher`
  (an app may register its own before `AddCogiArtCommon`). Password 12–128 characters. Recovery codes are hashed with the same hasher
  (as in Auditus). TOTP secrets are stored encrypted with the app's Data Protection (`SecretPurpose`).
- **Brake (persistent, `auth_throttle`):** per client address (IPv6 by /64) 5 failures / 15 min → 15 min lock; the password path as a
  whole 10 / 24 h → growing lock (15 min up to 24 h), with a strike budget per lock (`StrikeBudgetPerLock`) and known-good addresses
  (keyed hash, `KnownAddressDays`) so a spray from many addresses cannot lock the owner out; the recovery-code way 10 / 24 h → 1 h;
  step-up and password change 5 / 15 min. Locks are checked **before** the password is hashed; a request inside a lock gets 429 with
  `Retry-After` and costs no hash. A flood limiter (30 requests / 60 s per address) guards the anonymous write routes.
- **Sign-in (`POST api/session/login`):** one request with `password` and, when the owner has an authenticator (or the server mode needs
  one), `code` or `recoveryCode`; a missing code is 400 before anything is counted. Both factors are **always** checked (a wrong password
  still runs the code or recovery-code check, a right one too), so a wrong and a right password do the same work; a session opens only
  when both pass. TOTP codes are single-use within their window (the last accepted step is stored); recovery codes are single-use.
  Under the owner row lock a password-only session is refused once an authenticator exists (race with its set-up).
- **Server mode needs an authenticator** (unless `AllowPasswordOnlyInServerMode`): the first setup needs the setup code **and** a
  confirmed authenticator (`POST api/session/setup/authenticator`, then `POST api/session/setup` with `enrolmentId` + `code`); the start
  stops when the owner exists without one or the owner state cannot be read; the sign-in and the session check refuse such an owner.
- **Step-up:** `POST api/session/step-up` (password + code) renews the sign-in time of the session; routes marked "fresh" answer 403 with
  `X-Kc-Fresh-Sign-In: required` when it is older than 15 minutes (`RequireFreshOwnerSignIn()` for an app's own routes).
- **Sign-in log** `sign_in_event` (kept 180 days), never with passwords, codes, secrets or session ids. `POST api/session/events`
  answers `items` (the newest 200 rows), `totalCount` and `important`: the newest 50 succeeded events that matter, read on their own.
  Those are: sign-ins (not the ones passed on by a linked source), setup,
  password change, authenticator on and off, new recovery codes, passkey added and removed, sign-in reset, app connected, emergency
  link created and used, sign-in taken over, AI address changed,
  cloud consent given, and the notice rows 10101, 10103, 10106, 10110, 10114, 10115 and 11000 to 11999. The card
  `kc-sign-in-log-card` shows them above the list; without `important` in the answer it shows the list alone.
  `GET api/session/events/reset` says true from a reset of the sign-in until 20 succeeded rows followed it.
- **Sweeper** (every 6 h): ended sessions after 30 days, old log rows, finished throttle rows.
- **Owner reset (Linux/Windows command line):** `dotnet MyApp.dll --reset-owner --confirm` deletes the owner, the sessions, the recovery
  codes, the throttle rows and, with the MCP area, every MCP token, writes a `SignInReset` event, all in one transaction; without
  `--confirm` it only explains. `--setup-link` prints the setup link (`<public origin><SetupPagePath>#code=…`); on a PC see "Several apps
  on one PC" below. Both run instead of
  the host and never print a password. A running host keeps refusing the setup after a reset (its setup code was retired at the
  first setup, sessions are gone): **restart it**; the start issues a new setup code where one is needed (the command says so).

| Route | Kind | Notes |
| --- | --- | --- |
| `GET api/session` | AnonymousRead | `{ state: SetupRequired/SignedOut/SignedIn, passwordMinLength, passwordMaxLength, setupCodeRequired, secondFactorRequired, passkeysEnabled, serverMode }` |
| `POST api/session/setup/code` | AnonymousWrite | checks a setup code (204 / 403 / 429) |
| `POST api/session/setup/authenticator` | AnonymousWrite | server-mode setup: `{ secret, otpAuthUri, expiresUtc, enrolmentId }` |
| `POST api/session/setup` | AnonymousWrite | 204 (local) or 200 `{ recoveryCodes }` (server); 409/404 when an owner exists |
| `POST api/session/login` | AnonymousWrite | 204 + cookie; 400 code missing, 401 refused, 429 |
| `POST api/session/logout` | AnonymousWrite | 204, ends the session row |
| `POST api/session/password` | OwnerWrite, fresh | ends every other session |
| `POST api/session/events` | OwnerRead | the sign-in log |
| `POST api/session/step-up` | OwnerWrite | renews the sign-in time |
| `GET api/session/second-factor` | OwnerRead | `{ totpEnabled, totpEnrolledUtc, recoveryCodesLeft, canDisable, replaceNeedsCurrentCode }` |
| `POST api/session/totp/enrolment` | OwnerWrite, fresh | starts a set-up (pending in memory, 10 min, 5 tries) |
| `POST api/session/totp` | OwnerWrite, fresh | confirms; 200 `{ recoveryCodes }` once; ends every other session |
| `POST api/session/totp/disable` | OwnerWrite, fresh | local mode only, with a code |
| `POST api/session/recovery-codes` | OwnerWrite, fresh | new codes once (current code unless the session signed in with a recovery code) |

#### Several apps on one PC (`LocalApp`, local mode only, default off)

One app keeps the password of all. So that it does not offer a new setup while another app has one, every app writes a small state file.

- **`LocalApp.Name` and `LocalApp.Address`** (such as `ratio` and `http://127.0.0.1:5100`): at every start and after the setup, the reset and the
  pairing the app writes `%LOCALAPPDATA%\CogiArt\apps\<name>.json`: `{ "version": 1, "app", "address", "hasOwner" }`. No secret is in it.
  `hasOwner` is true only for an owner with a password in this app, not for one who signs in at the house. When the state cannot be read
  or written, the file goes: no file means "not known". The address must equal `AppLink.ReturnOrigin`, set both from one value. Set the
  name for an installed app, not for a development start. The uninstaller deletes the file.
- **An app with a sign-in of its own** registers `ILocalAppOwner` and calls `LocalAppStateFile.RefreshAsync()` whenever its owner is set up,
  reset or handed over.
- **An app that runs as a Windows service** has another account, so its installer names a folder (`LocalApp.StateFolder`) that only the
  service and the administrators write to and the user reads. The app that keeps the password gets the same folder in `KnownApps`.
- **`LocalApp.SetupLinkFile`:** `--setup-link --to-file` writes a page for the current account alone that leads to the setup link, and prints
  only its path; open that path, so the code is on no command line. `--setup-link` alone then writes to a terminal only. The page goes
  after the setup, when the code is replaced and at every start.
- **`LocalApp.KnownApps`**, only for the app that keeps the password: the other apps with their data folders. `--setup-link` then gives no
  link (4, with one sentence for the user) while another app has a password, or when its state is not known: a damaged file, an unknown
  version, a data folder without a file. `--anyway` sets this check aside.
- Exit codes of `--setup-link`: 0; 1 no setup is open; 2 usage, no terminal or no page in the settings; 4 as above, or the folder of the page is
  open to another account.

#### Recovery restriction (a2, 2026-12-18)

A session opened with a recovery code (the owner lost the phone, or a stranger has the password and one printed code) is restricted for
its whole life. Rules ported from Auditus `46ed2599` (`Domain/Models/OwnerSession.cs`, `UnrestrictedSessionRequirement`,
`UnrestrictedRouteGuardTests`, `docs/api.md` "Recovery restriction"):

- **Flag** `owner_session.recovery_restricted` (`OwnerSession.RecoveryRestricted`, `boolean NOT NULL`, Auditus' column name and type), set
  by `OwnerSessionIssuer.OpenAsync(..., recoveryRestricted)` when the row is inserted: true for the recovery-code sign-in, false for
  password + code, password alone and the setup. Never derived from `auth_method` and never changed later: a step-up and setting up a new
  authenticator (which turns `auth_method` into `PasswordTotp`) keep it. `ValidatedOwnerSession.RecoveryRestricted` carries it to the request.
- **Places:** a sign-in with a recovery code ends every other session, so it always finds a place. A restricted session from the house
  pushes out only restricted ones when the 10 places are full and is refused when too few are active. The session of an emergency link
  takes no place.
- **Gate, fail closed:** every owner route of the library carries the recovery gate (`RequireUnrestrictedOwnerSession`, metadata
  `KcRecoveryGateMetadata`); a restricted session passes only routes marked `AllowRecoveryRestrictedSession` (`KcRecoveryAllowedMetadata`).
  Refused: **403**, `X-Kc-Restricted: recovery`, no body (Auditus: 403 + `X-Auditus-Restricted: recovery`, no body); the gate runs before the
  freshness check, so the answer never carries `X-Kc-Fresh-Sign-In` (no step-up lifts the restriction). For a session of
  the app's own the gate asks the app's `IAppSessionRestriction`, which an app with `AppLink.SignInOnlyEnabled` has to register;
  any other app with sessions of its own and the Auth area off registers it as well. `RecoveryRestrictionRouteGuardTests` lists the allowed routes; a new owner
  route is refused to a restricted session until it is listed there.

| Allowed to a restricted session | Auditus source (allow-list reason) |
| --- | --- |
| every `GET` of preferences, speech, LLM, MCP (`settings`, `tokens`), `api/session/events`, `api/session/second-factor` | reads are open ("read and work"; the allow-list covers write routes only) |
| `PUT api/preferences/theme`, `PUT api/preferences/language` | `DisplayPreference` |
| `POST api/speech/transcribe`, `POST api/speech/synthesize`, `POST api/llm/providers/discover` | `NormalWork` |
| `POST api/speech/glossary`, `POST api/llm/models`, `POST api/llm/models/sync`, `POST api/llm/providers/{providerId}/models/sync` | `Additive` |
| `PUT api/speech/settings` | `OpenPoint` (Auditus' owner has not decided it) |
| `POST api/session/step-up` | `StepUp` |

| Refused to a restricted session | Auditus source |
| --- | --- |
| `POST api/session/password`, `POST api/session/totp/enrolment`, `POST api/session/totp`, `POST api/session/totp/disable`, `POST api/session/recovery-codes` | `AnnounceGate` (announced, done after 48 h); **here refused** (fail safe, no announce gate; open owner decision below) |
| `POST api/mcp/tokens` | `AuditusUnrestrictedFreshSignIn` |
| `DELETE api/mcp/tokens/{tokenId}` | `AuditusUnrestrictedSession` |
| `POST api/llm/providers`, `PUT api/llm/providers/{providerId}` (endpoint and key) | `AuditusUnrestrictedFreshSignIn` |
| `DELETE api/llm/providers/{providerId}`, `DELETE api/llm/models/{modelId}`, `PUT api/llm/models/{modelId}/enabled`, `PUT api/llm/models/{modelId}/default` | `AuditusUnrestrictedSession` |
| `PUT api/llm/tasks/{taskKey}`, `PUT` and `DELETE api/speech/glossary/{id}` | kind `Destructive` (Auditus' `KcEndpointKindPolicies` gives it `AuditusUnrestrictedSession`) |

No library route reads a secret (keys are never answered), so the "no secret reads" rule has no library route to refuse. Auditus routes
without a library counterpart (devices, locks, pending changes, passkeys, MCP settings `PUT`, notification recipient, vault, accounts)
stay Auditus' own.

**What an app does:**
- **Database:** the column is part of the Auth model: run `dotnet ef migrations add <Name>` once (the demo's `RecoveryRestriction` adds
  `recovery_restricted boolean NOT NULL DEFAULT false`). Sessions opened with a recovery code before the update stay unrestricted; to
  restrict them as Auditus did, add to that migration
  `UPDATE owner_session SET recovery_restricted = true WHERE auth_method = 2 AND revoked_utc IS NULL`.
- **Own owner routes:** put the gate on the group that holds them and let single routes through:
  ```csharp
  var owner = app.MapGroup("api").RequireScheme(KcAuthOptions.DefaultSchemeName).RequireUnrestrictedOwnerSession();
  owner.MapGet("notes", ListNotes).AllowRecoveryRestrictedSession();   // reading and normal work
  owner.MapDelete("notes/{id}", DeleteNote);                           // refused to a restricted session
  ```
  For an app guard test: `KcRecoveryRestriction.Ungated(endpoints, KcAuthOptions.DefaultSchemeName)` lists the endpoints that need
  authorization and carry no gate (endpoints pinned only to other schemes, such as the MCP route, are left out). MVC controllers do not run
  endpoint filters: an app with controllers checks `OwnerSessionFeature.Of(context)?.RecoveryRestricted` in its own authorization handler
  (as Auditus' `UnrestrictedSessionHandler`) and answers with `KcRecoveryRestriction.HeaderName`/`HeaderValue`.
- **UI:** in one place in core, every library card shows the restricted text for the refusal: `statusOf` gives
  `HttpStatus.RECOVERY_RESTRICTED` for 403 + `X-Kc-Restricted: recovery` and `errorKeyFor` answers `errors.recovery-restricted` for it,
  whatever keys the card documents; `KC_ERROR_HANDLED_BY_APP` still wins (the cards ask it with the raw error first). The text
  (de/en/fr/it) says the session is restricted after a recovery-code sign-in and what to do: sign in with the password and a code of the
  authenticator app; with the app lost, ask the person who runs the server to reset the sign-in (the operator runs
  `--reset-owner --confirm`, section 11 "Owner reset"), then set it up again. `authFailure` (auth entry) gives the same key and never
  opens the step-up form. An app's own cards use `isRecoveryRestricted(error)` or `errorKeyFor(statusOf(error), …)` from
  `@cogiart/common/core` (header constants `RECOVERY_RESTRICTED_HEADER`/`RECOVERY_RESTRICTED` there too).

**BREAKING (2026-12-18, a2):** `ValidatedOwnerSession` gets a fourth positional parameter `RecoveryRestricted` (apps that construct it);
the Auth model gets the column (apps need the migration above); a recovery-code session is refused the routes listed above.
`OwnerSessionIssuer.OpenAsync` and `OwnerSessionRepository.AddAsync` are additive (optional `recoveryRestricted`, restricted eviction rule).
Since the follow-up: `isRecoveryRestricted` and the header constants come from `@cogiart/common/core` (no longer from the auth entry), the key
`auth.error.recovery-restricted` is replaced by `errors.recovery-restricted`; `statusOf` gives `HttpStatus.RECOVERY_RESTRICTED` (-1) for that refusal.

**Fail safe until the owner decides (2026-12-18):** a restricted session cannot set up, replace or remove the authenticator, change the
password or renew the recovery codes. The way out is a normal sign-in with password and authenticator code; an owner who lost the
authenticator needs the owner reset by the server operator. Reason: with the set-up allowed at once (first build of a2), a stranger with the
password and one recovery code could set up a new authenticator (ten new recovery codes, every other session ended) and sign in again
**unrestricted** within minutes.

**Open owner decision**, three options:
1. **Block permanently** (today's fail-safe rule): safe; a lost authenticator always needs the server operator.
2. **Keep the owner's sessions on a restricted confirmation:** the owner keeps working, but this **does not close the hole**: the stranger
   still gets the new authenticator and an unrestricted session, and the library has no alert or cancel to stop it.
3. **Auditus' waiting period:** the set-up (and password, removal, new codes) is announced and done only after 48 hours; any unrestricted
   sign-in or the authenticator code cancels it; reminders and alerts (needs `pending_security_change`, a cancel route and an alert channel).

A sign-in whose recovery code was used by another request meanwhile answers 401, changes nothing and leaves a `SecondFactorRefused` row in
the log.

#### UI (`@cogiart/common/auth`, separate entry)

`KcSignInCardComponent`, `KcSetupCardComponent` (takes `#code=` from the address and removes it at once; server-mode authenticator
step), `KcTotpCardComponent` (QR code + secret once, recovery codes once, renew, remove, step-up form when the API asks),
`KcStepUpFormComponent`, `KcRecoveryCodesComponent`, `KcSignInLogCardComponent`, `KcQrCodeComponent`, `SessionStateService` (state
signal; the app shows setup / sign-in / its pages by it and calls `load()` after a 401), `DataAuthService`. Texts de/en/fr/it, styles
from tokens only (`--qrCodeLight`/`--qrCodeDark` added). The QR package `uqr` (0.1.3, exact) is imported only here: the app adds it to
its `package.json` and both tsconfig path lists; the core-entry-lean guard forbids it (and the auth folder) behind `@cogiart/common/core`.
A guard keeps storage and console out of the entry.

#### Switching Auditus to this area

- **Data take-over is proven** against Auditus `29f480b2` (see "Proven against Auditus' data" below): the stored TOTP secret, the
  recovery-code rows and the password hash work unchanged; the schema differs in two Auditus-only columns and four check constraints,
  which Auditus handles in its own model at the switch. `owner_session.recovery_restricted` is the library's own column since a2
  (2026-12-18, "Recovery restriction" below), the same name and type as Auditus'.
- Auditus' own `AuthThrottle`/`LoginOwnerCommandHandler`/session code goes; its device bearer tokens, passkeys and app-specific event
  kinds (from `SignInEventKind.FirstAppKind` = 20) stay in the app. Its mailbox passwords keep their own `ISecretProtector`.
- Replace Auditus' owner endpoints' policies with `RequireScheme(KcAuthOptions.DefaultSchemeName)` (or its scheme name via
  `SchemeName`), set `CookieName` to its cookie. Keep `AddAuditusDataProtection` unchanged (application name `CogiArt.Auditus`, same key
  ring folder, same DPAPI/certificate) and set `Auth.SecretPurpose = "CogiArt.Auditus.Secrets.v1"`, `Auth.TotpIssuer = "Auditus"`: then
  the stored authenticator secrets open and no owner has to set up the authenticator again.
- Dictor's server mode (plan section 11 item 2, O3/A12): `RequireSetupCode` + `SetupCodeFile`, authenticator at setup, `--setup-link`
  for the first owner, `--reset-owner --confirm` as the recovery path.

#### Proven against Auditus' data (Auditus `29f480b2`, 2026-12-18)

The fixture `CogiArt.Common.Api.Tests/Auth/ReferenceAppFixtures/` was produced once by Auditus' own code, compiled unchanged from its
repository (`DataProtectionSecretProtector`, `AspNetOwnerPasswordHasher`, `OwnerSecondFactor.Protect`/`NewRecoveryCodes`, `Base32`,
`Totp`, `RecoveryCodes`), with a throwaway **test** key ring (keys unencrypted at rest; Auditus wraps them with DPAPI or a certificate,
which does not change the payload). Tests: `ReferenceAppTotpSecretTests`, `ReferenceAppHashTests` (unit), `ReferenceAppRecoveryCodeTests`
(integration, rows inserted by raw SQL with Auditus' column names).

| Point | Proven | Condition / difference |
| --- | --- | --- |
| TOTP secret | `DataProtectionOwnerTotpSecretProtector` with `SecretPurpose = "CogiArt.Auditus.Secrets.v1"` opens Auditus' stored value; `OwnerSecondFactor.MatchTotp` accepts Auditus' code of the step and the steps ±1, refuses ±2 and a step at or before `totp_last_step` | The Data Protection **application name** is part of the purpose chain: it must stay `CogiArt.Auditus` (Auditus `Infrastructure/Security/DataProtectionSetup.cs:20,55`); another name or purpose does not open it (tested). A key past its expiry still opens it, with automatic key generation off (tested) |
| `Totp` / `Base32` | Library `Totp.Code` gives Auditus' codes for five steps, `Base32` round-trips Auditus' text | Same rules (6 digits, 30 s, ±1 step, last-step rule, SHA-1, no padding written, case/space/padding ignored on read). Only API differences: Auditus `Totp.Code` takes an optional `digits` (`Domain/Services/Totp.cs:32`, library `Auth/SecondFactor/Totp.cs:29` fixed 6); the issuer is a constant `"Auditus"` there (`Domain/Constants/TotpDefaults.cs:23`) and `Auth.TotpIssuer` here; enrolment ids are checked to 64 characters there (`TotpDefaults.cs:22`) and made of 16 random bytes here (`TotpDefaults.cs:21`), in memory only |
| Recovery codes | Each Auditus row verifies with the library hasher against its own code only (no rehash); inserted rows match any case and without the separator, a code opens a session once and no longer matches afterwards | Same alphabet, length 10, groups 5, count 10, input 32, PBKDF2 hash of the normalized form. Generation: `RandomNumberGenerator.GetItems<char>` there (`Domain/Services/RecoveryCodes.cs:22`), `GetString` here (`Auth/SecondFactor/RecoveryCodes.cs:20`), same uniform draw |
| Password hash | Auditus' owner hash verifies as `Correct` (not `CorrectRehashNeeded`), a wrong password as `Wrong` | Both `PasswordHasher<T>` V3 with default options (Auditus `Infrastructure/Security/AspNetOwnerPasswordHasher.cs`, library `Auth/Accounts/AspNetOwnerPasswordHasher.cs`) |
| Enum numbers | `OwnerAuthMethod` 0–3, `SignInEventKind` 0–19, `DevicePlatform` 0–6, `DeviceBrowser` 0–4, `OwnerPasswordCheck` 0–2 equal | Auditus-only: kinds 20–25 (its app kinds), outcomes `Announced = 2`, `Reminder = 3` (`Domain/Enums/SignInEventOutcome.cs:17,18`); the library's checks (`>= 0`) allow them and the log answers them as numbers |
| Throttle keys | `pw:global`, `pw:ip:`, `pwchange:session:`, `rc:global`, `rc:shadow`, `rc:ip:`, `stepup:session:`, session ids as `N`, IPv6 by /64 equal | Auditus-only `pk:ip:`, `cx:ip:` (`Domain/Services/AuthThrottleCounters.cs:40,41`) stay its own; library-only `pw:strike:`, `pw:strikes`, `pw:good:` (`Auth/Throttle/AuthThrottleCounters.cs:30-32`) are new rows in the same table, no schema change |

**Schema diff.** EF's own model differ (`IMigrationsModelDiffer`, what `dotnet ef migrations add` runs) between Auditus'
`Infrastructure/Persistence/Migrations/AuditusDbContextModelSnapshot.cs` and the library model (`ApplyCogiArtCommonConfigurations(... |
Auth)`, snake_case), restricted to the five tables: table names, column names, types, nullability, max lengths, primary keys, indexes
(`ix_owner_session_token_hash` unique, `ix_owner_session_owner_id`, `ix_owner_recovery_code_owner_id`, `ix_sign_in_event_occurred_utc`),
the cascades to `owner_account` and the other check constraints are **equal**. Neither side has a model default on these tables. The
differences, and what Auditus does at the switch:

| Table.column / constraint | Auditus (snapshot line) | Library | Without action | Auditus at the switch |
| --- | --- | --- | --- | --- |
| `owner_session.passkey_verified_utc` | `timestamp with time zone NULL` (1535) | not mapped | `DROP COLUMN` (passkey step-up state lost) | map as shadow property on the library's `OwnerSession` |
| `owner_session.recovery_restricted` | `boolean NOT NULL`, DB default `false` from `20261206113303_RecoveryRestriction.cs:23-31` (1539) | mapped since a2: `OwnerSession.RecoveryRestricted`, `boolean NOT NULL`, no model default (`AuthModelNameTests`) | nothing (same column) | drop its own shadow property or `RecoveryRestricted` member; the library sets the flag at the recovery-code sign-in |
| `sign_in_event.effective_utc` | `timestamp with time zone NULL` (1799) | not mapped | `DROP COLUMN` (when announced changes take effect is lost) | map as shadow property on the library's `SignInEvent` |
| `ck_owner_session_auth_method` | `auth_method IN (0, 1, 2, 3)` (1564) | `auth_method >= 0` (`Auth/AuthTables.cs:44`) | dropped and re-added looser | accept (or override with the same name) |
| `ck_sign_in_event_kind` / `_method` / `_outcome` | `IN (0..25)` / `IN (0..3)` / `IN (0..3)` (1838, 1840, 1842) | `>= 0` (`Auth/AuthTables.cs:47-49`) | dropped and re-added looser | accept (open upwards for app kinds) |

With the two shadow properties (`Property<DateTime?>("PasskeyVerifiedUtc")` on `OwnerSession`, `Property<DateTime?>("EffectiveUtc")` on
`SignInEvent`) the differ leaves only the four check-constraint swaps (run 2026-12-18 with three shadow properties, before a2 mapped
`recovery_restricted`; not re-run since). Not
covered by this diff (outside the five tables): Auditus' foreign keys **into** these tables, from `mcp_access_token`, `owner_passkey`,
`owner_preference`, `pending_security_change` (to `owner_account`) and `sign_in_cancel_notice` (to `owner_session`) (snapshot 2375–2464),
must be re-pointed to the library's `OwnerAccount`/`OwnerSession` types, or EF drops them; Auditus then runs `dotnet ef migrations add`
once and expects nothing beyond the four constraint swaps. **Without the two mappings the generated migration drops Auditus data**;
that is avoidable on Auditus' side, so the library model stays unchanged (the owner can decide otherwise).

**Recovery restriction at the switch.** Auditus' flag is the library's column; its passkey sign-in with a passkey still in its wait
must pass `recoveryRestricted: true` to `OwnerSessionIssuer.OpenAsync` through its passkey port. Its `UnrestrictedSessionHandler` reads
`OwnerSessionFeature.Of(context)?.RecoveryRestricted` unchanged; its announce gate (48 h wait, cancel, reminders) stays Auditus' own.

#### Deviations from Auditus

- Recovery codes and TOTP are checked in the same single sign-in request as in Auditus (no separate "second factor pending" ticket);
  the equal-work rule (both checks always run) and the brake replace the ticket's purpose. **Review instruction not followed:**
  recovery codes stay PBKDF2-hashed as in Auditus instead of HMAC-SHA256 with an app key, so Auditus' existing rows keep verifying
  without a format switch; the cost is up to 11 PBKDF2 checks per recovery attempt, bounded by `rc:ip` and the password-way brake.
- Spray defence for the password path and the recovery-code way (strike budget per lock, known-good addresses), owner row lock against a password-only session
  racing the authenticator set-up, start checks for unprotected owner routes and for a server owner without authenticator: not in Auditus.
- The pending TOTP set-up lives in memory (one instance); Auditus does the same.
- Recovery restriction without Auditus' announce gate (see "Recovery restriction"): the password change, removing the authenticator and
  new recovery codes, and setting up or replacing the authenticator, are refused instead of announced with a 48-hour wait (fail safe, open
  owner decision); no cancel, no reminders, no `pending_security_change`.

#### Not verified / residual risks

- Signing in with a passkey (6c) deferred (2026-12-18, PC 1 and PC 2); confirming one action with a passkey is in the library. Auditus keeps its live passkey sign-in; Dictor and the master agent use the password + TOTP and MCP tokens. When Auditus switches to this area, its passkey sign-in needs one app-neutral port that turns an identity the app has already checked into a library session . That port is built only when the switch needs it. The owner can still overturn this.
- Auditus take-over: proven with data its code produced, not with a copy of a live Auditus database; the DPAPI/certificate wrap of
  its key files and the foreign keys of its own tables into the Auth tables were not run through the library; the session cookie and
  token-hash format and the meaning of existing `auth_throttle` rows were not compared (at worst, open sessions end and counters
  restart at the switch).
- Auth behind a real nginx on Linux ran in the kit `deploy/linux-check/` (setup, TOTP sign-in, `__Host-` cookie, restart); only the demo,
  not an app with its own data.
- The setup-code block is one global window: a stranger who can reach the setup route can keep it blocked (not take it over).
- Anonymous `GET api/session` tells whether the owner has an authenticator (needed by the sign-in form).
- Clients behind one unknown address share its bucket; with a full database leak the known-good keys can be tested offline.
- `AddAuthentication` registers framework Data Protection defaults if the app did not set up its own key ring: the keys then go to the
  user profile folder (DPAPI on Windows, unencrypted elsewhere), the IIS registry key or, with neither, memory only (the server-mode
  start check requires the app's own persisted, protected one).

**Emergency link (`--emergency-link`).** For an app whose owner signs in at the house, when the house does not let the owner in. Root
runs `dotnet MyApp.dll --emergency-link` (part of `KcOwnerCommandLine`); the link is written to a terminal only, works once within ten
minutes and opens `<AppLink.ReturnOrigin>/from-house#once=…`. The session lasts four hours, is restricted like one after a recovery
code, never becomes fresh, says yes to no other app and may not search for, add or sync AI models. The use of the link asks the house nothing;
afterwards the session asks it like any other. While the house does not answer, the session goes on. When the house answers "signed out
everywhere" (after the link was made) or "the link to this app was revoked", the session ends, also when the app learns of the
revocation only after the use: the first question to the house then ends that session, and it takes a second link. A normal sign-in ends it too, as do a reset and `--emergency-link revoke-all`.
In the local mode `--emergency-link --to-file` writes a page for the current account alone (`AppLink.EmergencyLinkFile`) and prints
only its path; it refuses (4) a folder that another account owns or may write to, also for root. It does not look at the folders above it:
put it below a folder only this account or the administrator writes to. Exit codes: 0; 1 failed, in the server mode also for a key ring the start would refuse (not for `revoke-all`); 2 usage, no terminal or no file; 4 not possible for this app now; 8 the database knows no such table yet.
Creation and use are in the sign-in log. A use stays as a notice until the owner confirms it in an unrestricted session. Routes:
`POST api/app-link/sign-in/once` (`{ value }`: 204 signed in, 409 for every value that does not work, 429), `GET
api/app-link/sign-in/once/notices` and `POST api/app-link/sign-in/once/notices/{id}/seen` (with `Hosting.FrameOrigins` set, on the
app's own page only).
The page `from-house` (`KcHouseReturnComponent`) takes the value out of the address, says what the link gives and uses it only
after a click, so a preview that opens links does not use it up.

An app with sessions of its own (`AppLink.SignInOnlyEnabled`) gives emergency links once its `ISignInAppSessions` says
`AcceptsEmergencyLink` and implements the members after it. The library creates and uses the link and names the session's id, start and
end; the app stores it restricted, never fresh, without the right to add a passkey and with the origin `EmergencyLink`, finds it a place
also when own sessions fill every one, displaces none of them, and does the logging and the notice to the owner. The row of the link
decides: `SignInSessionKeeper.HoldsAsync`, asked on every request, ends the session at its time, after a clock that was turned back and
after every end above, also when the app missed it. A token the house refuses ends derived sessions only. An app whose owner can also sign
in at its own door calls `IEmergencyLinkRepository.RevokeAllAsync` after such a sign-in. No app switches `AcceptsEmergencyLink` on before
its page `/from-house` knows `#once=`. `SignInAppSessionsContract` checks the rules;
its harness also names the app's endpoints, and the app has to refuse such a session on every route
`KcRecoveryRestriction.ClosedToEmergencyLink` lists. Of the owner commands such an app hands on `--emergency-link` only.

**Sign-in at the house (`Auth.SignInAtHouse`).** The owner has no password in this app and comes from the shared sign-in; the
setting needs the Auth area and `AppLink.LinkedEnabled` and comes from the environment or the installation settings only. A
marked owner row (`IOwnerAccountRepository.MarkSignInAtHouseAsync`) closes the own door too. The session state says
`signInAtHouse`. With the first unrestricted sign-in from the house the app removes the password hash, the authenticator and the recovery
codes of its owner row, marks the row and ends the sessions opened with them, all in the step that stores the new session. The row,
the sessions from the house, access tokens, devices and connected apps stay. Pairing alone, an emergency link and a restricted session
remove nothing, and an app whose own door is open keeps its password when it opens a session from another app.
In a session from the house the proof for a sensitive step is given at the house: a route with
`RequireFreshOwnerSignIn` answers 403 with `X-Kc-Fresh-Sign-In: required`, the page starts `api/app-link/sign-in/fresh/start` and
the finish makes the session fresh for 15 minutes. Right before the step the app asks the house about the session; without an answer the
step is refused with `house-unreachable`. A route with `RefusedAtHouse` (password, authenticator, recovery codes, local step-up)
answers `not-from-here`, with a proof too, and so does every sensitive route in a restricted session, in one of an emergency link and
with `Auth.OwnProofPerAction`. Mark the app's own sensitive routes that ask for no fresh sign-in with `.ProvenAtHouse()` when a proof at
the house may open them, else with `.RefusedAtHouse()`.
With the Auth area the library asks for a fresh sign-in, wherever the owner signs in, before these: agreeing to a cloud speech service, a
cloud speech model (or switching speech on again with one), switching the AI correction of speech on with an internet model, the first
choice of an internet model for it, and an own internet AI provider that is added, gets another address or key, or is switched on again. Closing or removing something asks for none.
At the house the library also asks for the proof before content goes somewhere new: agreeing to a cloud speech service, a cloud speech
model (or switching speech on again with one), the default model of the source, an own internet AI provider that is switched on again,
a tool connection that reaches outside when it is switched on, the AI correction of speech when its model is on the internet,
and every change of the AI settings after which an internet model answers where a local one or none did, or one of the house where an own
one did. "Local" goes by the address: a service on this machine that itself forwards to the internet counts as local. Known limits:
- An own provider whose key was cleared, or a keyless one that was switched off, no longer counts as own: the next changed answer of the
  house takes over its provider of the same id without asking first, and a task that chose a model of the same id then uses the one of the
  house. Its address waits for a confirmation, except on a link root made, where the owner proved it at the house.
- What the app takes over from the house by itself, or with "refresh", asks for no proof: a missing default model is filled with the one of
  the house, and a task falls back to the default model when the house switches the chosen model off.

Closing something never needs it. The house is asked after the JSON body has arrived, so such a body may hold at most 1 MB.

**Security notices.** Register `IOwnerSecurityNotices` (scoped) to tell the owner in the app's own way that an app connected
(`AppConnected`), that root connected this app with a source (`ConnectedToHouse`) or that the source moved an AI service to another
address (`AiAddressChanged`), that a passkey was added or removed (`PasskeyAdded`, `PasskeyRemoved`), and in the house that a shorter time for keeping conversations waits (`ConversationRetentionShortened`); an app with sessions of its own also
gets the notices about its house, see below. No other event is told: at the house itself a new password or authenticator, a reset and an emergency link are not. Tell the same id once. The name comes from outside, with `AppConnected` from the app that connects, and may be an address: show
it in quotation marks, never as a link, and say that it is not proven. The library calls it in a scope of its own and goes on after 5
seconds. A command of root is a process of its own without the app's bot, and it can end before a slow app has stored the notice, so store the notice as open, return at once, let the running app send it
and show it until the owner has seen it. An app that keeps its own table for it needs a migration of its own.

**Security notices kept by the library (`OwnerNotices`, off by default).** An app without a way of its own takes the one of the library:

1. `options.OwnerNotices.Enabled = true` in the `AddCogiArtCommon` callback and `CogiArtCommonAreas.OwnerNotices` in
   `ApplyCogiArtCommonConfigurations`; then a migration of the app for the table `owner_notice`.
2. `app.MapCogiArtCommonOwnerNotices(configure)`: `GET api/session/notices` (Read) and `POST api/session/notices/seen` (Write;
   `OwnPage`).
3. `<kc-owner-notices />` (`KcOwnerNoticesComponent` from `@cogiart/common/auth`) at the top of the page after the sign-in. It shows
   nothing without an open notice. The texts of all kinds are in the library.

An app that registers its own `IOwnerSecurityNotices` leaves the area off; with both the start fails. The card shows the newest five and
the number of the others; its button marks exactly those on screen. A session opened with a recovery code reads them and cannot mark
them. A notice of the same kind and name as an open one takes its place with the new time, and with ten open ones of a kind a further one
takes the place of the newest of them, so nobody outside can fill the page. Above 200 rows the oldest that are no longer open are
deleted. A kind the page does not know gets a neutral text. Where the app has the sign-in log,
marking a notice as seen writes a row for an event that wrote none where it happened, dated when it happened: kind 10100 plus the number
of the notice kind, 11000 plus the days for a shorter keeping time; one row for each notice closed by that call. A notice closed for a
newer one gets the same row then, for the kinds connected to the house, house credentials changed, house connection ended, shorter
keeping time and emergency link (the latter where the app has sessions of its own). A shorter keeping time is logged with its days when
its notice is closed.
**Limit:** whoever has taken over the app, or the house where it is shown there, can mark the notices as seen
and the owner never reads them. Against that only a notice over another channel helps, which an app sends itself.

**Changes at the house, for an app with sessions of its own (`AppLink.SignInOnlyEnabled`).** The status answers of the house carry, on wish, a
number that changes with the owner's password, authenticator and recovery codes and with a sign-out everywhere. When it is another one
than the last of this link, also a smaller one, the derived sessions end; own ones stay. With `ISignInAppSessions.ReportsHouseChanges`
the app also asks at the start and every five minutes, without naming a session, so no session at the house lives longer by it, and
`IOwnerSecurityNotices` gets:

- `HouseCredentialsChanged`: the text names all four causes, since the number does not say which: password, authenticator or recovery
  codes changed, or signed out everywhere;
- `HouseLinkEnded`: the connection was ended at the house; not told when the owner disconnects in the app. Whoever ends the link first
  and changes the password afterwards is noticed by this;
- `HouseUnreachable`: about an hour of unanswered questions while the app runs; only a sealed answer counts as one;
- `HouseCredentialsNotNamed`: the house answers, but for about an hour it has not named the number it named before on this link (an
  older version, or somebody hides a change). No session ends by it. A house that never named one is not told;
- `HouseReachableAgain`: the house answers again as before.

A notice is taken once `NoticeAsync` returned. After a failure or 5 seconds it comes again five minutes later with the same id, also
after a restart. `HouseCredentialsChanged` goes out at most once an hour: further changes end the derived sessions at once and make one
notice after the hour, with the time of the latest. Each notice carries the name of its own house. **Limits:** only the last ended link
and the latest open change are kept while the app takes no notice; a house in foreign hands can lie about the number. A house that
never answered since the link was made is not told as unreachable. An app with the sessions of the library gets none of this: there the
sessions end with those of the house.

**In a plain browser** the sign-in card shows a button that leads to the house; in the client shell it says so, or that the client
has to be updated. An app that signs in at the house adds in its UI:

- the route `from-house` with `KcHouseReturnComponent` (`src/house-return`), without a guard or resolver and exempt from any move
  of signed-out pages to the sign-in (the fragment is the answer of the house and has to reach the page);
- nothing for the button, it comes with `kc-sign-in-card`;
- `returnUrl` as the name of the query parameter that names the page wanted before the sign-in. The name is fixed. Only a path of
  the app is taken from it, and without it the owner lands on the start page.

**The proof at the house before a sensitive change.** An app with the library's sessions and cards adds nothing: where the answer
asks for a fresh sign-in, `kc-step-up-form` shows `kc-house-proof` in place of the password. An app with a dialog of its own puts
`<kc-house-proof (confirmed)="repeat()" (cancelled)="close()" />` into it and keeps the dialog open while the call is refused. It
opens the house in a tab of its own, or asks through the client shell, and needs the route `from-house` above.

**The house's page.** `KcHouseWayService` holds the one request (`src/house-way`). For a proof, show the button to allow only while
`mayAllow()` is true, else the text of `KC_HOUSE_MAY_NOT_ALLOW_KEY`; offer "that was not me" for a proof only, the house refuses
nothing else. The page has to run `kcOwnProofInterceptor` (password and code for the yes) and has to be exempt from any move of
signed-out pages to the sign-in. A request the client shell hands over arrives through `KcSignInAnswerService`, which opens
`/allow`; `leave` answers it.


**One confirmation in a window of its own** (`@cogiart/common/confirm`): the route `KC_CONFIRM_PAGE_PATH` (`modal/confirm`) with
`KcConfirmPageComponent`, outside the app's frame, without a guard or resolver and exempt from any move of signed-out pages to the
sign-in, also the one an HTTP interceptor makes on a 401 (the page goes there by itself, see below). It shows title and text of the app's server as plain text; yes counts only
after the page has been visible and in front for a second without a break. In a browser it closes itself, or says that the window can be
closed; in a window of the client (`window=1` and `id` in the address, no
marker needed) it tells the client its height and its end.

Signed out, the page goes to the sign-in an app names with `{ provide: KC_CONFIRM_SIGN_IN_PAGE, useValue: '/login' }` (or with
`provideKcConfirmWholePage`), in the small window too; without a name it says that the person is signed out. `returnUrl` leads back to the
same confirmation in the same kind of window (`ref`, `whole=1` of a whole page, `id` and `window=1` of the client) and carries `back=1`;
a page that is still signed out with `back=1` stays at the text. The app's check of return addresses has to accept the confirmation page
exactly when `kcConfirmIsReturnAddress` says so. Nobody is signed in without their own act on the sign-in page, and the yes stays a separate
one. A client window is asked for a height of 560 before the page leaves.

### 12. Devices (device pairing, opt-in)

The owner connects the app's own client (a desktop shell, a browser extension, a phone app) with a short one-time code instead of a
password: the settings card shows `ABCD-EFGH` for 10 minutes, the client sends it once to `POST api/devices/pair` and gets a device
token of its own. The token opens only the routes the app marks with `RequireDevice(scope)`; it never opens an owner route, and the
owner cookie never opens a device route. Plan: `docs/superpowers/plans/2026-12-18-device-pairing.md`. No TV-style device-code flow
(the client shows a code, the owner confirms it): decided against for now (Q1).

#### API

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Auth.Enabled = true;                         // required: the owner pairs from a signed-in session
    o.Devices.Enabled = true;                      // default off
    o.Devices.TokenPrefix = "myapp_dev_";          // ^[a-z][a-z0-9_]{1,30}_$, not the MCP prefix
    o.Devices.Scopes = ["fetch"];                  // at least one; ^[a-z][a-z0-9_-]{0,49}$
    o.Devices.DefaultScope = "fetch";              // one of Scopes
    // o.Devices.LinkScheme = "myapp";             // optional deep link myapp://pair?server=..&code=..; never http(s), file, javascript, data ...
    // o.Devices.OriginMode = DeviceOriginMode.AllowList; o.Devices.AllowedOrigins = ["chrome-extension://*"]; // default RefuseAny
});

modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Auth | CogiArtCommonAreas.Devices); // paired_device, device_event, device_audit_key

app.MapCogiArtCommonAuth(...);
app.MapCogiArtCommonDevices((endpoint, kind) => { /* KcAuthEndpointKind: OwnerRead/OwnerWrite/AnonymousWrite (the pair route); your CSRF filter */ });
app.MapGet("api/my/fetch", (HttpContext http) => KcDeviceCallerReader.Read(http.User)) // KcDeviceCaller(DeviceId, OwnerId, Scope)
   .RequireDevice("fetch");
```

| Option | Default | Range |
| --- | --- | --- |
| `PairingCodeLifetimeMinutes` | 10 | 1–30 |
| `MaxPairingFailures` (wrong tries before a code is burnt; every wrong try counts on every waiting code) | 50 | 1–100 |
| `GlobalPairingFailureIntervalMilliseconds` (after a wrong try, every pair try from any address is refused that long, 429) | 1000 | 1–60000 |
| `MaxActiveDevices` | 10 | > 0 |
| `IdleExpiryDays` (a device not used that long stops working) | 90 | 1–365 |
| `MaxLifetimeDays` (a device ends that long after pairing, however often used) | 365 | 1–365 |
| `LastUsedWriteIntervalSeconds` (last use written at most that often per device) | 300 | > 0 |
| `RetentionDays` (ended devices kept for the list) / `EventRetentionDays` (audit) | 30 / 180 | > 0 |
| `Brake` (wrong device tokens per address and in all, per 60 s) | 20 / 200 | > 0 |

A wrong option stops the start (`KcDevicesOptions.*Message`), so does the area without Auth or switched on outside the
`AddCogiArtCommon` callback; `MapCogiArtCommonDevices` throws when the area is off.

| Route | Kind | Notes |
| --- | --- | --- |
| `GET api/devices/settings` | OwnerRead | `{ serverOrigin, linkScheme, scopes, defaultScope, pairingCodeLifetimeMinutes, maxActiveDevices, idleExpiryDays }` |
| `GET api/devices` | OwnerRead | at most 200; `{ id, name, label, os, arch, scope, displaySuffix, state, createdUtc, lastUsedUtc, revokedUtc, lastSeenIp, origin }`, never the token |
| `GET api/devices/events?page=&pageSize=` | OwnerRead | audit `{ id, occurredUtc, kind, deviceId, deviceName, address }` (`address` = `Same`/`Other` against the device's last address, `null` without address or device; the stored value is never answered); kinds `Paired`, `Renamed`, `Revoked`, `SelfRevoked`, `RevokedWithSessions`, `CodeBurnt`, `CodeCreated`, `CodeCancelled`; never a code or token |
| `POST api/devices/pairing-code` | OwnerWrite | `{ label?, scope? }`; needs a **fresh sign-in**; 201 `{ code, expiresUtc, link }`; 400 keys `Label`/`Scope`, 409 too many active devices; a new code replaces the owner's waiting one |
| `GET api/devices/pairing-code` | OwnerRead | `{ state, expiresUtc, deviceId }`, state `None`/`Waiting`/`Paired`/`Burnt`/`Expired`/`Reserved` |
| `DELETE api/devices/pairing-code` | OwnerWrite | 204, drops a waiting code (audit `CodeCancelled`) |
| `PUT api/devices/{id}` | OwnerWrite | `{ label }` (≤ 40); 204; 400 key `Label`, 404 unknown or revoked |
| `DELETE api/devices/{id}` | OwnerWrite | 204 (also when already revoked), 404 |
| `POST api/devices/pair` | AnonymousWrite | `{ code, name, os?, arch? }`; 201 `{ deviceId, token, scope, serverOrigin }` (the token once); 400 `AddressUnknown` when the client address cannot be determined, 403 code invalid or origin refused, 409 too many devices, 429 + `Retry-After` (the global failure interval, checked first and charging nothing, or the address brake `pair:ip:` 5 per 15 min) |
| `GET api/devices/self` / `DELETE api/devices/self` | device token | the calling device; the client ends itself |

- **Code:** 8 characters Crockford Base32, only its HMAC kept in memory (a restart ends every code), one per owner, bound to the
  session that made it (a signed-out or reset session cannot complete it). Every wrong try counts on every waiting code; the 50th
  burns it (audit `CodeBurnt`). After a wrong try every try from any address is refused for one second before any code counts, so a
  flood from many addresses cannot burn codes faster than one wrong try per second (a code then lasts about 50 s of flood), and the
  chance to guess one code stays about 50 / 2^40. A try refused by that pause is answered before the address brake and never charges
  it, so a flood from other addresses cannot lock a legitimate client out. A right try reserves the code until the device row is committed; one try/finally releases it on any failure before that,
  never after. The audit of a burnt code and clearing the brake are best effort (logged, a pairing never turns into a 500 because of them).
- **Client address:** the pair route refuses a request whose address is unknown (400 `AddressUnknown`) instead of counting it in one
  shared bucket that would lock every client out. **Server mode:** the proxy must send the client address (`X-Forwarded-For`, applied by
  the hosting area's forwarded-headers handling, section 10); behind a proxy that does not, every pairing is refused. There is no start
  check for this: the library cannot see what the proxy sends. The same holds for a proxy on the Unix socket without forwarded headers:
  the socket has no client address, so pairing is refused (fail closed, 400 `AddressUnknown`) until the proxy forwards it.
- **Token:** prefix + 43 Base64url characters, only its SHA-256 stored, scheme `CogiArtCommonDevice`, which answers nothing on routes
  without `RequireDevice`. The origin rule: `RefuseAny` refuses every browser `Origin` on the pair and device routes; `AllowList` lets the
  listed origins pair and binds the device to the origin it paired from.
- **Recovery restriction:** reads are allowed to a session opened with a recovery code; creating or cancelling a code, renaming and
  revoking are refused (403 + `X-Kc-Restricted: recovery`, UI text `errors.recovery-restricted`).
- **Lifecycle:** a password change and setting up or removing the authenticator revoke every device (audit `RevokedWithSessions`) and
  end every open pairing code at the same moment (audit `CodeBurnt`), also one made by the session that changes the password; a code
  ended while its device is being written hands out no token and that device is revoked; the same holds when the owner cancels the
  code (also by leaving the page) or shows a new one while a device is completing the old one. The owner reset deletes the devices (the audit
  stays) and ends every code. **Only** these steps, an explicit revoke and the expiry end a device: "sign out all other sessions" does
  not. The Auth repositories end the codes through `IPairingCodeRevoker`, which the container passes to `OwnerAccountRepository`,
  `OwnerSecondFactorRepository` and `OwnerReset` when Devices are on (tested over the real container); **an app that builds these
  repositories itself must pass the revoker**, otherwise a password change leaves open codes alive. The sweeper deletes ended devices after `RetentionDays` and audit rows after `EventRetentionDays`.
- **Audit addresses:** `ip_hash` is an HMAC-SHA256 of the address key (IPv4, IPv6 /64) under a random key stored in `device_audit_key`,
  protected by the app's Data Protection (purpose `CogiArt.Common.Devices.AuditAddress.v1`; the app sets Data Protection up, the library
  never does). Without the key ring it cannot be turned back into an address. A key the key ring can no longer open, or a stored value
  that is not valid base64, is replaced and logged as an **error** (older values then no longer compare). **Without a persisted key ring the
  audit addresses are not comparable across restarts.** The start (`KcKeyRingCheck.StateOf`) reads the real state, framework defaults
  included: a repository the app set (`PersistKeysTo…`) counts as persisted; without one ASP.NET Core falls back to the user profile
  folder (Windows `%LOCALAPPDATA%\ASP.NET\DataProtection-Keys` with DPAPI, elsewhere `~/.aspnet/DataProtection-Keys` unencrypted), then
  on Windows to the IIS registry key (DPAPI), else to memory only. It warns `NotPersistedMessage` only for keys in memory (no Data
  Protection, the ephemeral provider, or neither profile folder nor registry key) and `UnprotectedAtRestMessage` for keys stored
  unencrypted (no `ProtectKeysWith…` and not the Windows DPAPI default): a copy of the key folder plus the database lets someone test the
  addresses. The server mode stays stricter: it refuses both and every framework default (see Hosting). The device list keeps the **last address in clear** (`paired_device.last_seen_ip`, owner-only) so the
  owner can spot a stranger on the card.
- **CSRF / Origin on the owner routes is the app's duty**, exactly as for the Auth routes: pass your CSRF filter (e.g. a required header)
  in the `MapCogiArtCommonDevices` callback for `OwnerWrite`; the anonymous pair route is meant for non-browser clients and keeps its
  Origin rule.
- **Guard for apps:** `DevicesGuards.EndpointViolations(services, ownerScheme)` lists device routes that also take the owner scheme and
  owner routes that take a device token.
- **BREAKING (2026-12-18):** `IOwnerSessionRepository.IsActiveAsync` (apps with their own implementation add it); password change and
  authenticator set-up/removal now revoke devices and end pairing codes; `RequireFreshOwnerSignIn` adds endpoint metadata. Review round:
  `MaxLifetimeDays` defaults to 365 (was none), `MaxPairingFailures` defaults to 50 (was 5), `DeviceService.CreateCodeAsync` takes the
  owner's address and `CancelCode` became `CancelCodeAsync`, `DeviceAudit.HashOf` is gone (`DeviceAddressPseudonym`), the Devices area
  needs the app's `IDataProtectionProvider`. Apps that switch the area on add a migration for `paired_device`, `device_event` and
  `device_audit_key`.

#### UI (`@cogiart/common/devices`, separate entry)

`<kc-device-card />` on the settings page: intro, limits, "Connect …", the pairing panel (name, scope when there is more than one,
the code large with countdown, copy and "Open …" when the app has a link scheme, polling every 2 s until paired, burnt or expired;
closing the panel or leaving the page cancels the code, quietly) and the list (label or the client's name, system, access, paired, last used or "never used", last address,
bound origin, state; rename inline, revoke after a question). The fresh sign-in the code route asks for is the app's step-up
(`KC_ERROR_HANDLED_BY_APP`). The app brings `DEVICES_REQUIRED_APP_KEYS`: `devices.app.client-name` (the client's name, used as a bare
name in every language, e.g. "DemoClient", not "the demo client") and `devices.app.scope-explanation`; an optional
`devices.scope-name.<scope>` names a scope. The code is never stored, logged or put into a URL of the page
(`guards/devices-secret.guard.spec.ts`). `<kc-device-events-card />` lists the audit newest first, 20 rows per page (older while a page is full), with time, kind as text, device name and only "same address as the device's last one"/"other address"; reload on error; readable in a recovery-restricted session.

The demo turns the area on (prefix `demo_dev_`, scope `demo`, link scheme `kc-demo`) with `GET api/demo/device/ping`;
`pwsh scripts/demo-devices-check.ps1` runs the whole round (code, wrong code, pair, ping, used code, list, revoke, audit).

#### Not verified / residual risks

- No real client yet (Tauri shell, extension): the deep link `kc-demo://` / `<app>://pair` and a client storing the token are not run.
- The pair route through a real nginx in the server mode on Linux ran in the kit `deploy/linux-check/` (2026-12-18); not with a real
  client.
- **Several API instances (D3):** codes, the global failure interval and the token brake live in memory per process. Behind a load
  balancer without sticky sessions a pairing fails at random (the code was made on another instance); run one instance or pin the owner
  and the pair route to one.
- **Custom scheme and command line (L3):** any program can register the same link scheme (`myapp://`) and receive the code from
  "Open …"; on a computer shared by several users the code may also show up in the process list when the shell passes it on the command
  line. Recommend typing the code into the client on such machines; the code is short-lived and single-use either way.
- **Shared address behind NAT (L4):** the address brake counts per address; five wrong tries from one office network lock a valid client
  there out for the brake's window, and the token brake for 60 s. Accepted, like the MCP area.
- **Flood (accepted rest of M1):** a sustained flood of wrong tries from many addresses still blocks pairing while it lasts (a right try
  is refused like any other within the second after a wrong one; refused tries learn nothing) and burns a waiting code after about 50
  seconds (one counted wrong try per second, budget 50). Before the review fix, five tries burnt every code at once.

### 13. McpClient (this app calls other apps' MCP tools, opt-in)

The app becomes an MCP **client**: the owner connects other apps that run an MCP server (the library's own MCP area, section 8, or
any Streamable HTTP MCP server) and the app's own assistant may call their tools. The library keeps the connections, the tool lists and
the owner's decisions, makes every call and frames every answer as untrusted; the app's chat loop (which model, which prompt, how the
confirmation card looks) stays the app's (`IKcMcpClientService`). Plan: `docs/superpowers/plans/2026-12-18-mcp-client-area.md`.

#### API

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Auth.Enabled = true;                              // required: only the signed-in owner manages connections
    o.McpClient.Enabled = true;                         // default off
    o.McpClient.SecretPurpose = "MyApp.McpClient.Tokens.v1"; // required, not the LLM or Auth purpose
    // o.McpClient.AllowedHttpsHosts = ["apps.lan"];    // default: https refused, only http on loopback
    // o.McpClient.MaxToolCallsPerRun = 10;             // calls per owner request (default 10)
});
modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Auth | CogiArtCommonAreas.McpClient);
// mcp_client_connection, mcp_client_tool, mcp_client_call (audit), mcp_client_audit_key
app.MapCogiArtCommonAuth(...);
app.MapCogiArtCommonMcpClient((endpoint, kind) => { /* KcAuthEndpointKind OwnerRead/OwnerWrite: your CSRF filter */ });

// in the app's chat route (one owner request):
var run = mcp.BeginRun(foreignContent);                  // true: the conversation holds text that is not the owner's
var catalog = await mcp.GetCatalogAsync(McpClientCatalogMode.Refresh, ct); // offer catalog.Tools to the model (ToolKey = "<key>__<tool>")
var result = await run.CallToolAsync(toolKey, argumentsFromTheModel, ct);   // Ok/ToolError: result.Content is the untrusted frame
// OutcomeUnknown (writing tool, may have run): hand the model result.Text or McpClientOutcomeUnknownTexts.For(result.ConnectionName!, lang)
// RequiresConfirmation: show result.Pending (app, tool, the exact arguments) to the owner; on "yes" in a later request:
await mcp.FindRun(run.Id)!.ConfirmAsync(result.Pending!.Id, ct);            // runs exactly the stored arguments, once
```

| Option | Default | Range |
| --- | --- | --- |
| `CallDeadlineSeconds` (one tool call, the answer body included) | 30 | 1–300 |
| `CheckDeadlineSeconds` (test and tool list) | 15 | 1–120 |
| `MaxResponseBytes` (one HTTP answer) | 1 MB | 16 KB–16 MB |
| `MaxResultChars` (framed data per call) | 32000 | 1000–1000000 |
| `MaxArgumentBytes` | 64 KB | 1 KB–1 MB |
| `MaxToolCallsPerRun` | 10 | 1–100 |
| `MaxJobPollsPerRun` | 120 | 1–120 |
| `MaxConcurrentCalls` (process-wide, and one at a time per connection address; a call waits for its slots only within its deadline, then `Busy`) | 2 | 1–16 |
| `MaxConnections` (per owner) | 10 | 1–50 |
| `MaxToolsPerConnection` (more: nothing is stored, status `TooManyTools`) | 64 | 1–256 |
| `MaxToolDescriptionChars` / `MaxToolSchemaBytes` (longer: the tool is `Unusable`) | 2000 / 32 KB | 100–10000 / 1 KB–256 KB |
| `PendingConfirmationMinutes` | 10 | 1–60 |
| `RunLifetimeMinutes` | 30 | 5–240 |
| `AuditRetentionDays` | 180 | 1–3650 |
| `UntrustedContentNotice` (the frame's notice, ≤ 500 chars) | library text | |

**Addresses.** `http` only to `localhost` or a loopback address, `https` only to a host in `AllowedHttpsHosts`; no user info, query or
fragment, at most 400 characters; the app's own addresses (its loopback ports and its public origin) are refused. The same rule runs
again at every connect (`ConnectCallback`): each resolved address is checked (http: loopback only; https: loopback or private ranges)
and only a checked address is dialled, so DNS rebinding cannot turn a saved host into another target. No redirect is followed (a
redirect could carry the token elsewhere), no proxy, no cookie. With `HttpsHostsOnThisMachine` (default off) an https name must
resolve to loopback only: for apps of one server behind the same proxy (the server points the public name to `127.0.0.1`).

**Tokens.** The other app's token is stored only protected by the app's Data Protection under `SecretPurpose`; the API and the UI
show only its last four characters (a token has 16–4096 visible ASCII characters, so the four shown are at most a quarter of it;
the route inputs that carry it print only their type name). A new address needs a new token (the old one is dropped) and forgets every accepted tool and the
accepted server; a new token alone keeps them. Whoever stores a token may say when it
expires (`tokenExpiresUtc`, column `token_expires_utc`, nullable: the app adds a migration); a token stored without it has no known
end. **Renewal of a connection a setup made:** the column `remote_token_id` holds the id the other app gave the token;
`McpClientTokenRenewalService.RenewAsync(connectionId, secret, ct)` changes only the secret, its end and `token_renewed_utc`, and only when the id
matches and the connection is on. `TokenSetUtc` stays, so waiting calls and running jobs go on. The old secret is kept beside the renewed
one until the other app was asked: it took the renewed one, or refused it and still takes the old one, which is then used again; when it
takes neither, the renewal is closed as failed and a new secret is due. When it cannot be asked both stay, the list shows the earlier end, and
`SettleAsync` decides later. A call whose sign-in got a 401 before the call itself went out settles it first and is then tried once with the
secret that holds (never after a timeout, a cancellation, a 403 or any answer to the call). A token or address the owner enters clears the id,
and the connection is then never renewed. The id counts only while token and address are the ones the setup stored
(`setup_token_set_utc`, `setup_base_url`), so a change made by an older version of the app ends the tie as well.

**Connecting to another app at setup:** declare it in `options.McpClient.AppPartners` (`new KcMcpClientAppPartner("other", "Other app",
"other-app", ["other_list"])`: key, name in the list, the `Mcp.ServerName` of the other app, the tools) and check
`KcAppConnectionCommandLine.IsRequested(args)` right after `builder.Build()`. The app's `ICurrentOwnerId` has to answer without a request. In
the server mode partners need `HttpsHostsOnThisMachine = true`; elsewhere `pair` takes only an address of this computer, also when
`AllowedHttpsHosts` lists others. In the lines below `other` and `me` are the two programs; `other-key` and
`my-key` are the keys under which each one lists the other. In a pipe look at the exit code of **both** sides (`set -o pipefail`, `PIPESTATUS`).

- `other --app-token issue my-key | me --app-connection pair other-key <address>` reads the secret from the pipe, never from an argument,
  stores the connection and sets the listed tools to "ask", but only when the server gives the partner's name. Every other tool stays off.
- `AllowedTools: ["other_list"]` on a partner names those of its tools that run without asking from the first pairing on. **The question
  the setup asks before has to name what is read without asking, what asks every time, and where the read text goes** (the language model
  the owner chose). Names that are not in `Tools` stop the start. A tool that does not say it only reads asks all the same. Only the first
  `pair` sets "allowed": `tools`, `accept`, pairing again and an update of the app never do, and the owner can set each tool back to
  "ask" in the settings. On a partner that can pass things on such a tool asks again once the run holds foreign text, unless it takes no
  input at all ("Reaching outside" below).
- `me --app-connection tools other-key` does the tools alone, when the other app did not run yet; all of them ask then. It also asks for a tool an update added to
  the list. A tool whose description changed stays off and is named.
- `me --app-connection changes other-key` shows, for each changed tool of the list, the accepted and the present text, the schema lines that
  differ and a fingerprint; `me --app-connection accept other-key <tool> <fingerprint>` accepts exactly that and sets it to "ask"; a tool
  the owner switched off stays off. `changes` also says when characters were removed from the text and what cannot be compared (output
  schema, earlier hints). The text of a tool is the other app's text, so `accept` is for a person: it works only at a terminal, never with a
  redirected input, and asks to type the name of the tool, also between two apps of the same installation.
- Pairing again changes the secret and keeps name, switches and tool decisions. At a new address "allowed" becomes "ask", a tool the owner
  switched off and a changed tool stay off, and "can pass things on" is on again.
- `StaysInside: true` on a partner switches "can pass things on" off when the setup accepts its first tool, so only after the server gave
  the partner's name, with a row `OutwardSwitchedOff` in
  the call log. Set it only for an app that passes nothing on. The tools' own hints never decide it, pairing again at the same address
  leaves the switch as the owner set it, and a new address switches it on.
- A connection the owner made, or whose token or address the owner changed, is left alone.
- **A deleted connection is a no.** Deleting it, the owner reset and `separate-all` leave a row in `mcp_client_app_refusal`; `pair` then
  stores nothing (exit code 7) until it gets `--again` as its last argument. Set that only after a new yes. Connecting by hand ends the no too.
- **The connection is lost here, but the other app still has an active token** (`issue` answers 4):
  `other --app-token renew my-key | me --app-connection pair other-key <address>`. The other app has to run: a renewed secret nobody uses
  within 10 minutes lapses.
- For a timer: `me --app-connection due other-key` settles an open renewal, asks the other app and exits with 0 when renewing is due: from
  30 days before the end, or at once when the app refuses the secret. Then
  `other --app-token renew my-key | me --app-connection renew other-key`. A renewal that brings no secret, an unusable one, one of another
  token or one the other app refuses is remembered in `token_renewal_failed_utc` until one succeeds. A timer never issues a token and never pairs.
- **After a restore** run `me --app-connection separate-all` before the app starts: no connection of a setup keeps its secret, and every
  partner needs a new yes. Name, switches and tool decisions stay. A database from before the connections answers 8: run it again after
  the first start and before any `pair`. Start the app only on 0 or 8; on 1 do as with `--app-token revoke-all`. This also works while the area is off, as long as the app's model has
  the tables.
- After a no to a connection that exists, `other --app-token deny my-key` ends the access and `me --app-connection separate other-key` takes
  the stored secret here; without the second one a timer reports a failed renewal every day. A connection of the owner's own stays
  (exit code 3). When the running app renews at that moment the command ends with 1: run it again.
- `me --app-connection status other-key` prints one line
  `state=paired|off|own id=… suffix=… expires=… renewed=… failed=… undecided=… checked=…`, `state=refused` while a no stands, or
  `state=none`; never a secret.
- **After an update** use the commands only when the new version has started once, because its start applies the migration.
- Exit codes: 0 ready (`due`: renew now), 1 failed or refused, 2 usage or unknown app, 3 the owner's own connection, 4 not now (the
  message says why), 5 no secret came in, 6 no renewal is due, 7 a new yes is needed, 8 run it again after the first start.

A token the key ring can no longer open is the status `TokenUnreadable` (nothing is sent; enter the token again). The owner reset deletes
every connection; the audit stays.

**Tools.** A refresh stores what the server lists: a new name is `New` and `Off`; a known tool keeps its acceptance only while its
fingerprint (SHA-256 over the canonical JSON of name, title, description, input and output schema and all four hints; a hint not sent
differs from `false`) is unchanged, otherwise it is `Changed` and runs no more; a tool no longer listed is `Gone`. Setting `Confirm`
or `Allowed` accepts exactly the fingerprint the owner looked at (409 `ToolChangedMeanwhile` otherwise); `Allowed` (runs without a
question) only for a tool whose hints say it only reads and destroys nothing. The catalogue serves the **accepted** snapshot, never the
live text. When the server name seen at a check differs from the one the tools were accepted under, every tool is off
(`serverChanged`) until the owner accepts again. After the owner accepts a different server, or changes the address by hand, all
tools count as new again: what was accepted and chosen before is forgotten (with a different server, the tool just accepted is the
exception).

**Reaching outside.** Each connection carries the owner's switch "can pass things on" (`reachesOutside`): the other app can send
content to the internet or to other people. It is on for every new and every existing connection (a row without a value counts as on),
is never taken from the server, and is on again after a new address. Turning it off needs a fresh sign-in. The one rule, decided when
a call is about to run (not when the model asked for it): **the run carries foreign content and the connection reaches outside** →
the call waits for the owner like `Confirm`, also a read-only `Allowed` one; the pending call says why (`reason`:
`ForeignContentOutward`, otherwise `ToolPolicy`; the UI entry exports `MCP_CLIENT_CONFIRM_REASON_KEYS` for the app's card). One
exception, because such a call can carry nothing away: an `Allowed` tool that only reads, whose accepted schema takes no input at all
(`{"type":"object","properties":{},"additionalProperties":false}`, no other keyword but an empty `required`) and that is called without
any argument runs at once. A tool that could take input waits also when it is called without. A run is
marked by every call that goes out (also a confirmed one, whatever it answers) and by the app with `run.MarkForeignContent()`: for
pasted or remembered text, and for every run that continues a conversation that was marked, before its first call. The mark is never
taken back. An app that cannot tell whether a conversation is marked marks the run. A new run is unmarked, and a run that is no
longer found (restart, expiry, evicted) runs no calls. So in one model answer with two calls, the second waits already while the first is still under way. The column is new
(`reaches_outside`, nullable): the app adds a migration; an older version keeps running on the new schema.

**Pairing with the house (root).** On the server the two apps are connected by commands, not on the web page. The app's own setting
`CogiArtCommonOptions.AppLink.ReturnOrigin` says where a browser reaches it (scheme, host and port; in the server mode the public
origin stands in). One line joins the two sides:

`house --pair-offer <app> --return-origin <origin> | app --link-to-house`

- The code goes through the pipe only; the house writes it into nothing else and never takes it as an argument. It works once, for
  the named app, from the same server.
- `--link-to-house` connects, takes over the offered settings and attests the link as one of this server. With
  `Auth.SignInAtHouse` it also marks the owner as coming from the house and ends every session. Running the line again pairs anew
  and ends the earlier link.
- `--link-to-house` never replaces a provider the app holds as its own (with a key, or a switched-on one that needs none): the own
  entry stays in use, the house's waits, and the command names it and says where to agree (card "Settings from another app", "Show
  preview", "Use these"). All other providers of the house are taken over at once.
- An own default model stays as well, when the owner recognisably chose it: a key of their own is stored at its provider, switched on or
  off, or the provider needs none and is switched on. The card asks whether the house's replaces it, the command says so, and a declined
  model is not asked about again. The same holds for every automatic check. Once noted, the choice counts for as long as the
  connection lasts, also when the provider is switched off or loses its key, so an open question stays open; a default model that cannot be used is not replaced by another one until then.
  An app without a default model, with one at a provider that lacks its key, or whose default came from the house, follows at once.
  Known limit: pairing again clears these notes, so if the own key was removed in between, the app follows the house at once. "Use these" takes the house's
  default as its preview shows.
- Until the app has taken over an AI provider of the house over this connection, nothing is deleted: it keeps using the providers it
  copied earlier, with their keys, and the command and the card say so. One the app refuses, or that waits for the owner's consent
  because it would replace an own one, does not count. From the first one taken over on the app follows the house completely, also
  when it deletes the last. This holds for a link made on the web page too. Each new connection starts anew.
- A disconnection made at the house deletes the copied keys only if a provider was taken over over that connection; else the earlier
  copies stay as the app's own. Providers the app holds as its own (entered here, or left by a disconnect in the app) are never
  deleted.
- The token of a link paired this way answers only programs of the house's server, and the app calls such a house only while its
  host name leads to this machine (a hosts entry for the service **and** the command).
- `house --disconnect-all-apps` ends every link. After an app's data was restored, run `app --forget-same-server` before it starts,
  then pair again. That also ends the emergency links and their sessions.
- The app sends its return origin with the exchange; a code offered for another one is refused and the earlier link stays. In the
  server mode a return origin is https.
- When the app says the connection was changed meanwhile, the house may hold an active link that no app has a token for. It ends with
  the next pairing of that app or with `--disconnect-all-apps`.
- A changed address of an AI service is written to the app's sign-in log. An app
  with `IOwnerSecurityNotices` tells its owner of it and of the pairing.
- The offer also names itself in the pipe (`cogiart-pairing-offer:<id>`, no secret; the app skips the line).
  `house --withdraw-pairing <id>` takes this one offer back: an unused code goes, a connection made with it ends. Every other connection
  stays. It answers 0 also when there is nothing left to take back.
- Exit codes: 0 done, 1 refused or failed, 2 wrong use, 4 not now (the message says why), 5 no code came in, 9 this app has no such
  side. In a pipe look at both sides (`set -o pipefail`, `PIPESTATUS`).

**Pairing from an installer on a PC (`tools/CogiArt.Common.PairTool`, program `cogiart-pair`).** The tool runs both commands itself and
hands the code over in memory: no shell, no file, and no code on a command line, on the screen or in a log.

`cogiart-pair --name <app> --return-origin <origin> [--house-folder <folder>] [--app-folder <folder>] --house <program> [arguments] --app <program> [arguments]`

- Everything after a program belongs to it and stands before the switch of the pairing, so a side can also be `dotnet app.dll` or a
  program that runs the command under another account. The tool assumes nothing about accounts; both programs inherit its environment.
- A program runs in the folder it lies in, where it finds its settings; one without a full path needs its folder option.
- The house must be running. The app gets the code only after the house's command ended with 0. Only exit codes decide.
- Unless the app ends with 0, also when it takes too long or the run is stopped, the tool takes the offer back, so the house keeps no
  connection the app does not use. An earlier connection stays when the app had not used the code yet; afterwards it has ended, and the app
  has to be paired again.
- Exit codes: 0 paired; 1, 2, 4, 5 and 9 as above, from the side that refused; 3 a program could not be started; 6 the offer could
  not be taken back, pair again; 7 a program did not end in time or the run was stopped. 5 also means a house whose version does not
  name its offer.
- Not covered: when the tool itself is ended by force, nothing takes the offer back. The next pairing of that app ends what is left.

**Asking about a running job.** A tool whose answer has `status: "working"` and a `jobId` (a GUID) still works.
`run.PollJobAsync("<connection>__<tool>")` asks that tool: the job id is the only argument, taken by the library from the last Ok
result of the same connection in the same run, so the app can pass no text and the question does not wait for the owner. Only a
reading tool set to `Allowed`; address, token and server unchanged. Questions do not take tool calls: they have their own budget
(`MaxJobPollsPerRun`, default and most 120, one count per run for all jobs, failed questions count). At most 60 questions and 15
minutes per job; it ends once an answer no longer says `working` or names another job. Never offer it to the model as a tool, and
give the model only the last answer of a job, not the ones in between.

**Token scopes (Q1).** At every test and refresh the client reads the server capability `cogiart-common/token-scope` (`{"scopes":
[...]}`, see section 8) from `ServerCapabilities.Experimental` and stores the list in `scopes_seen` (JSON list, entries cleaned like
names, cut to whole entries within 200 characters). Missing, or of any other shape, it is "not reported" (`scopesSeen: null`), never an
error; `[]` means the server reported no scope. The card shows "Permissions of this token: …" after the first check. **Information
only:** the client never allows or refuses anything because of it; what a token may do is decided by the other app's server.

**Runs and calls.** `CallToolAsync`: resolve the key → effective policy (off, unknown, changed, disabled refuse) → arguments (one JSON
object, size) → secret scan (any stored token of the owner refuses the call: every key, string and number, each alone and joined,
folded (control, format and white-space characters removed, lower case), percent-decoded, base64 runs (standard or URL-safe, any
alignment) and hex runs decoded up to 8192 characters) → budget → the same writing
call with the same arguments as any earlier write of the run refuses (`RepeatedWriteRefused`) → a call that waits (`Confirm`, or the rule under "Reaching outside") is stored (it takes its slot of the budget now, a confirmation does not count again; the same tool with the same arguments returns
the waiting call already stored, without a second audit row; at most `McpClientRun.MaxPendingPerRun` = 5 wait at a time, more answer
`TooManyPendingCalls`; expired ones are dropped when a run begins or is found; a confirmation runs only while the accepted tool, the
address, the token and the accepted server name are still those of the moment the call was stored, otherwise `ToolChanged`) → otherwise a slot, the call under its deadline, the frame. Before a new call waits for a tool set to ask, one short question goes to the other app
whether it is there at all (without the arguments; `McpClientRun.ReachDeadlineSeconds` = 3; not reached or a server error ends the call as
`Unreachable` and nothing waits, a slow answer lets the owner be asked). A call that waits under "Reaching outside" sends nothing before
the owner's yes. Right before tools/call, after the slot and initialize, connection and tool are read from the store once more: one
switched off, changed or deleted meanwhile ends the call as refused (`ConnectionDisabled`, `ToolOff`, `ToolChanged` or `ToolUnknown`)
and tools/call is not sent. The frame:
`{"untrustedExternalContent": true, "notice", "source": {"connection", "tool"}, "isError", "truncated", "data": [...]}` with the text
blocks (control and format characters removed), the cleaned structured content and `{"omitted": "<type>"}` for image, audio and
resource blocks (never fetched), cut at `MaxResultChars` without splitting a character; every stored token of the owner (and its other-case, percent-, hex- and
base64 forms) is replaced by `[redacted]` in it. A key that names no tool is audited as `hmac:<HMAC of the key>`, never as text. Every end writes one audit row (owner, kind,
outcome, policy, duration, sizes, keyed HMACs of arguments and result; never a token, argument or result text). Runs and waiting calls
live in memory: a restart or a second API instance loses them (`PendingNotFound`). Calls on one run handle share the request's
database context: await them one at a time. Any exception of the SDK becomes a fixed outcome (an unknown one `ProtocolError`); the
DELETE that ends a session is bounded to 2 seconds, so a server that never answers it does not hold the call. `ConfirmAsync` belongs to the owner's own gesture in the app's UI (a click on the
waiting call); never offer it to the model as a tool, or the confirmation would confirm nothing. The SDK's log category is off, the named client logs nothing.

**Outcome unknown (writing tools, `McpClientCallOutcome.OutcomeUnknown` = 26, appended).** A tool whose accepted `readOnlyHint` is not
`true` ends in `OutcomeUnknown` when its tools/call **left the client** and then broke off without a refusal. "Left the client" means
the connection began to write the request body (the innermost handler of the named client marks it; a failed connect, a refused
address, the identity check, a slot not got or a deadline before that never count). "Without a refusal" means no answer at all, an
answer that broke off or stalled until the call deadline, a server error (5xx) or an answer too large; a redirect or client error
(3xx/4xx, e.g. 404 for a session the server no longer knows) is a refusal, so the call keeps its old outcome. Proven with a stateful
server restarted for real (`McpClientOutcomeUnknownTests`): held before it left the client and then answered 404 by the new instance:
`ProtocolError`; host stopped while the tool ran (it ran once): `OutcomeUnknown`; host stopped after the answer's headers: `OutcomeUnknown`;
deadline after the request went out: `OutcomeUnknown`; unreachable: `Unreachable`; held before it left the client and the host
gone meanwhile (the body never went out): `Unreachable` (marking the send any earlier turns this case red). A 500 answer and an
answer over the cap are `OutcomeUnknown` too (run). A reading tool keeps `ProtocolError`/`Timeout`/`ServerError`/`ResponseTooLarge` in
the same cases. A JSON-RPC error answer (the SDK's `McpProtocolException`, read by its `ErrorCode`, never by message) is a refusal
only for the codes that mean "refused before running" (`McpClientRefusalCodes`: -32600 InvalidRequest, -32601 MethodNotFound, -32602
InvalidParams, -32020 HeaderMismatch, -32022 UnsupportedProtocolVersion): the write keeps `ProtocolError`. Every other code stays
`OutcomeUnknown` for a write (run for -32603 InternalError, which can follow a partial write; -32700 ParseError, which could also come
from the client side; -32021 MissingRequiredClientCapability and -32042 UrlElicitationRequired, which a server can raise while the tool
runs; -32099 and the app code 42). The confirmation is used up (a second `ConfirmAsync` finds
nothing), the same write with the same arguments in the run is `RepeatedWriteRefused`, the audit row stores `OutcomeUnknown`. The
result carries `Text` = the English notice naming the connection and `ConnectionName`; `McpClientOutcomeUnknownTexts.For(name,
language)` gives it in en/de/fr/it ("may have been carried out; do not retry; ask the owner to check in <app>"). **An app or agent
(Ratio included) must never offer a blind retry of an `OutcomeUnknown` call**: the owner checks in the other app first and then
starts a new call with a new confirmation. **Caller abort:** when the caller's own token fires after a writing call was sent (and
no refusal came), the call is not thrown: it returns `OutcomeUnknown` and its audit row is written without the caller's token (run:
abort while the tool runs and after the answer started; the confirmation stays used up). A reading call aborted after the send and any
call aborted before the send still throw the cancellation without an audit row (there is no "cancelled" outcome); a read now throws it
as `McpClientCallAbortedAfterSendException`, an `OperationCanceledException` carrying the caller's token.

**Owner routes** (cookie scheme, recovery gate first; a recovery session reads only; fresh sign-in for add, address and token, and for a policy that switches a tool on (Confirm or Allowed; Off never needs it), and for `reachesOutside: false` on a connection that has it on;
16 KB bodies; `no-store`; enums as names): `GET settings`, `GET/POST connections`, `PUT/DELETE connections/{id}`,
`PUT connections/{id}/endpoint`, `PUT connections/{id}/token`, `POST connections/{id}/test`, `POST connections/{id}/tools/refresh`,
`GET connections/{id}/tools`, `PUT tools/{toolId}/policy` (`{ policy, fingerprint }`), `GET audit?page=&pageSize=&connectionId=`
(page ≥ 1, page size 1–100; the outcome is named by the row's kind), all under `api/mcp-client/`. There is no library route that runs
or confirms a tool: that is the app's chat route.

#### UI (`@cogiart/common/mcp-client`, separate entry)

`<kc-mcp-client-connections-card />`: intro (app key `mcp-client.app.intro`), the data-flow notice (app key `mcp-client.app.data-flow`:
where the results of the other apps go, e.g. "through your AI provider"; folded with the intro), one short sentence of it that stands
without unfolding (app key `mcp-client.app.data-flow-short`), the add form (key suggested from the name,
token as a password field, cleared on submit and close, never kept in a signal), the list (address, token as `…` + last four, status
with last check, the server seen at the last check **next to** the accepted one, tool counts with a marker for new or changed tools),
the switch "can pass things on" (in the add form, on, and on each connection), test, refresh, enable, rename, replace token, change address, delete; the tool panel with hints, state, accepted vs. seen text for a
changed tool and the choice Off/Confirm/Allowed (Allowed only for read-only tools). After a successful add the card opens the tools of
that connection and asks what may be done; for a known app a button sets Allowed, one request per tool, for the new tools the app's own
reading list names (`KcMcpClientAppPartner.AllowedTools`; the API says so per tool as `onReadingList`), and names them above itself. An
app is known when its server gives the partner's name and the connection was made by pairing or leads to this computer. A changed tool,
one the owner set to Off or ask, and every tool while another server answers stay out of the button. Each tool is looked at again
before it is sent, also when the request is repeated after a fresh sign-in. `<kc-mcp-client-audit-card />`: the audit, paged,
filter by connection; an `OutcomeUnknown` row shows "Result unknown: may have been carried out" and below it the notice naming the
connection (`MCP_CLIENT_OUTCOME_UNKNOWN_NOTICE_KEY` = `mcp-client.call.outcome-unknown`, parameter `MCP_CLIENT_OUTCOME_UNKNOWN_APP_PARAM`
= `app`; an app's chat can show the same notice). The app brings `MCP_CLIENT_REQUIRED_APP_KEYS`; optional `mcp-client.app.connection-hint`.

The demo turns the area on and starts a second, separate web host in its process that plays another app's MCP server on its own
loopback port (`Demo:McpClient:PeerUrl`, default `http://127.0.0.1:5182/mcp`; token `Demo:McpClient:PeerToken`, a demo value) with
`peer_list_items` (read-only) and `peer_create_draft` (writes) (Q14); `api/demo/mcp-client/{catalog,call,confirm}` stand in for an
app's chat route. `pwsh scripts/demo-mcp-client-check.ps1 [-BaseUrl …] [-PeerUrl …]` runs the round: the demo's own address refused,
add (tools New and Off, token only as last four), Allowed refused for the writing tool, accept, catalogue, read call framed as
untrusted, write call waiting, confirmed once, second confirmation not found, repeated write, secret scan, unknown tool, audit without
secrets, delete (all 19 steps passed on 2026-12-18, demo on its own port and database next to another running demo).

**Overlapping changes.** `mcp_client_connection.endpoint_version` counts address and token changes and is a concurrency token: a test,
refresh or acceptance that began before such a change stores nothing of the old server (the connection is reloaded as stored; an
acceptance answers 409 like a tool changed meanwhile). A rename or switch-off that collides with an address change in the same instant
still ends in a 500 (owner retries).

#### Not verified / residual risks

- **Loopback port squatting.** Over plain http on loopback, another local program that listens on the other app's port while that app
  is down receives the token with the first request, before anything can be checked; that residual stays. What the library does: at
  every check and at every call the server name from initialize is compared with the accepted one; at call time another or no name
  ends the call with `ServerChanged` before tools/call, so the arguments never leave, and on the card the squatter shows as "server
  changed" with every tool off until the owner accepts again. A server without a name offers no tool that can be accepted. A new
  version of the accepted server is not refused: the call first refreshes that connection's tools (the fingerprints decide; changed
  tools go off) and the card shows "updated x → y" as information. Honestly: the name binding stops only accidental or naive
  squatters, because a squatter can send any name and version. The real protection is loopback plus a token of its own per app.
  Recommendation: let the other apps bind a fixed port, and rotate the token after a suspicious status.
- **Prompt injection.** The frame says the content is untrusted and writing tools always need the owner's click on the exact stored
  arguments, but the model may still be misled into proposing a harmful yet plausible call; the owner's reading is the last line. The
  app's prompt must state the frame (S2).
- **A server that lies `readOnlyHint: true`** on a writing tool gets `Allowed` if the owner accepts it; the other app's token scope is
  the real limit.
- Run against real other apps on 2026-12-18 (demo on its own port and database, throwaway app databases): Dictor `92d975e`
  (library pin `aadfbb4`; server `cogiart-dictor`, version = the library's `1.0.0+aadfbb4`, not Dictor's; fixed since 2026-12-18,
  section 8 "Server version") and Auditus `29f480b2`
  (pin `2384c72`, its own MCP code; server `cogiart-auditus` `0.0.0-dev` in a local build). Both: add, test, refresh (Dictor 5
  tools, Auditus 11; none unusable, every tool sends `readOnlyHint`, longest description 1051 characters), protocol `2026-07-28`
  negotiated, a read tool Allowed and called (framed; both apps frame their own data inside the frame), a tool on Confirm waiting,
  confirmed once (Dictor `create_draft` verbatim Markdown: exactly one order in Dictor, marked `viaTool`; Auditus has only reading
  tools, so `get_pipeline_status` was put on Confirm), audit rows without secrets. Revoked token: `Unauthorized`; app stopped:
  `Unreachable` (about 2 s); Auditus' MCP switch off (404): `ProtocolError`. Neither app reports a token scope (`scopesSeen:
  null`; both pins predate the capability). Both servers are stateless (no `Mcp-Session-Id`); one API instance only (runs in memory).
- **Stateful servers** are proven only against an in-process SDK server (ModelContextProtocol.AspNetCore 2.4.0, `Stateless = false`,
  tests `McpClientStatefulSessionTests` and `McpClientStatefulLogTests`, 2026-12-18), not against a real app: the SDK client first
  sends `server/discover` (the stateful server answers 400), then `initialize`; the issued session id rides on every following request
  of that operation and on no other operation (each operation opens its own session, so a session that ends between two operations
  changes nothing); disposal sends one DELETE naming it, cut after 2 s when the server never answers (the call still succeeds and its
  slot is free at once); a DELETE answered 404 or 500 does not turn a done call into a failure. A session the server no longer knows
  within an operation (simulated by handing the server an id it never issued, which it answers 404 like after a restart or an
  eviction) ends the operation with `ProtocolError` within milliseconds: the SDK does **not** re-initialize, the tool is not run, so no
  call ever goes out under an unchecked identity (the operation simply fails; the next one starts a new session). The name and version
  check still runs before tools/call; no standalone GET is opened (a control test shows the server would see one); with every app log
  category captured from Debug, no line names the token or a session id. A real stop in mid-operation (`McpClientStatefulRestartTests`, a run's
  read call with its audit): the host stopped and a new one started on the same port after `initialize` and before `tools/call` leaves
  the client (on Windows the port was bound again at the first try; the test retries for 5 s) gets the old session id on `tools/call`,
  answers 404 and sees no `initialize`; the call ends in `ProtocolError` after about 0.3 s, the tool runs on neither instance. A host
  stopped while the tool runs (the answer's headers already sent) or while the answer stalls cuts the connection: `ProtocolError`
  after about 0.5 s, the tool ran exactly once (no retry). Each time the audit row says `ProtocolError`, the slot is free and the next
  call runs `Ok` in a new session on the new instance (a reading tool; a writing tool in the same cases: see "Outcome unknown"). Not covered: a stateful server spread over
  several instances behind a load balancer.

## Development

```
pwsh scripts/test.ps1                                # ALWAYS run the .NET tests this way (extra args go to dotnet test,
                                                     # e.g. --filter "FullyQualifiedName~Llm"); needs PostgreSQL on
                                                     # localhost:5434 (env COGIART_COMMON_TEST_DB overrides). It adds
                                                     # --blame-hang-timeout 5m: a stalled test host is aborted after 5 min with
                                                     # the running test named (one silent 10-min stall was seen on 2026-12-18)
cd demo/CogiArt.Common.Demo.Ui && npm ci && npx ng serve    # http://localhost:4300, proxy to the demo API
dotnet run --project demo/CogiArt.Common.Demo.Api     # http://127.0.0.1:5180, database cogiart_common_demo (migrated at start)
pwsh scripts/verify-fresh-clone.ps1                  # fresh clone of origin/main must build and pass
```

**Always run the tests via `scripts/test.ps1`.** All clones on a machine share the database `cogiart_common_test`, and a run drops and
creates it, so two runs at once break each other. Two layers keep them apart:

- `scripts/test.ps1` takes the folder lock `<parent of the repo root>\.kc-testdb.lock` (env `KC_TESTDB_LOCK` overrides, e.g. for a
  clone outside `C:\Repos`) before the test host starts. It waits up to `-MaxWaitMinutes` (20), retrying every `-RetrySeconds` (30)
  and naming the holder (clone, PID, start, command from the lock's `owner.json`). A lock whose owner process is gone or that is
  older than `-MaxAgeMinutes` (90) is taken over with a warning; a lock without `owner.json` (a bare `mkdir` by older tooling) only
  goes stale by age. The lock is released in `finally`, also on a failure or Ctrl+C, and the exit code is dotnet's. `-NoDb` skips
  the folder lock for a quick filter. Pass dotnet options in their long form (`--verbosity q`, not `-v q`): short ones bind to the
  script's own parameters.
- The fixture (`TestDatabaseRunLock`) takes a PostgreSQL session advisory lock in the maintenance database `postgres` before it first
  touches the test database, on its own unpooled connection held until the test process ends; PostgreSQL drops it when the process
  ends, also on a crash or kill. So even a raw `dotnet test` (or a `-NoDb` run with a wrong filter) cannot collide; it waits up to
  4 min (below the hang timeout) and then fails naming the holder. Long waits belong in the script.
The demo needs no speech service and no key: its API serves a fake Klacks.Stt below `/fake-stt/` (a fixed sentence per language
with one mishearing of the demo name "Mirabelle"), a fake cleanup service below `/fake-cleanup/` (removes "äh"/"ähm") and a demo
correction model. `Demo:Speech:CorrectionMode` chooses `fix` (default: capital letter + full stop, `corrected`), `slow` (answers after
10 s, so the bar shows `uncorrected-timeout` after the 3 s deadline) or `off` (`skipped`), e.g.
`$env:Demo__Speech__CorrectionMode='slow'; dotnet run --project demo/CogiArt.Common.Demo.Api`.

The fake Klacks.Stt also stands in for the voice: `v1/models` lists `supertonic-3-int8` and `v1/audio/speech` answers a quiet 1.8 s
WAV. `Demo:Speech:VoiceMode` chooses `ok` (default), `busy` (429, `Retry-After: 5`) or `missing` (voice not listed, 503
`model_not_installed`; its installation answers 502). It installs models like the real service (`POST v1/models/{id}`, 200/201,
404 for an unknown id, a second caller waits): `Demo:Speech:InstallMode` chooses `installed` (default, every model is there at
start), `slow` (none at start, each installation takes `Demo:Speech:InstallSeconds`, default 20, so the speech and voice cards show
"being loaded" and then ready by themselves) or `refuse` (none at start, 502 `download_failed`, the cards show "tried again"), e.g.
`$env:Demo__Speech__InstallMode='slow'`. The fake installs only with its admin key `demo-fake-stt-admin-key` (401 otherwise), which
`appsettings.json` sets as `Demo:Speech:InstallKey`; `$env:Demo__Speech__InstallKey=' '` (a blank value; an empty one removes the variable in PowerShell) makes the installer post once without a key, which the fake refuses with 401, and shows "needs the admin key". The installed set lives in memory: a restart starts again. To run the demo like an app
without a local speech service:
`Demo__Speech__LocalSttAvailable=false`, `Demo__Speech__LocalSttUrl=http://127.0.0.1:9/` (a closed port, so any call to it would show)
and, optionally, `Demo__Speech__FakeCloudProvider=groq` (a stand-in cloud provider whose client points at the fake service's
transcription route; no key, no outside call).

The library's own `CogiArt.Common.Ui/package.json` exists only to run its tests and lint (`npm ci && npx ng test` there). Because of
the `node_modules` rule above, do that only in this repo's own checkout, never in an app's submodule.

Code rules: the first line of every `.cs`/`.ts` file is
`// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only`, followed by an English summary doc comment.
Use one type per file and English comments only, with no magic strings or numbers. Guard tests enforce the header, one type per
file, product names and style tokens.

### Shared sign-in: the page side (entry `auth`)

Everything is inert unless the client shell's marker says `signIn: true`. Never use it in the chat panel.

```html
<kc-linked-sign-in (signedIn)="session.load().subscribe()" retryOnFocus>
  <ng-template><kc-sign-in-card (signedIn)="linked.signedIn()" /></ng-template>
</kc-linked-sign-in>
<kc-signed-out-notice />
```

- **Asking app** (bar and text window). Show `kc-linked-sign-in` where the sign-in was (`retryOnFocus` in the bar). The template is
  the app's own sign-in; report its success with `KcLinkedSignInService.signedIn()`. For a 401 of the app's own calls (not the session
  or sign-in routes): `linked.afterUnauthorized().then(() => session.load().subscribe())`, and nothing while
  `KcShellSignOutService.holding()`.
- **Answering app** (the one that signs in for the others). `KcSignInAnswerService.start()` in bar and text window, `signedIn()` after
  every sign-in; `pending()` says that somebody waits for the app's sign-in.
- **Listening.** Inside such a shell a signed-out bar or text window also tells the shell that it listens. The shell then posts
  `open` instead of loading the settings page, and a hand-over waits for an answer: keep `KcSectionJumpService` (text window) and
  `KcHandOverTargetService` (bar) started on the sign-in page too.
- **Signing out** (every app, bar and text window). Call `KcShellSignOutService.start({ endSession, showSignedOut })` at bootstrap and
  use `signOut()` for the sign-out button. `endSession` completes when the server ended the session (a 401 means there was none), for
  example `() => dataAuth.signOut()`; `SessionStateService.signOut()` hides failures and must not be used here.
- **A sign-out wins.** A running sign-in call of the library (start, finish, approve) is aborted before the session is ended; the
  login of `kc-sign-in-card` is aborted on the shell's signed-out. An app with its own login request does the same.
- **Unsaved input.** After any sign-out (here or elsewhere) the session ends at once, but a page with input reported to `KcUnsavedInputService`
  (or `KC_SECTIONS_CONFIG.hasUnsavedInput`) is not replaced: `kc-signed-out-notice` asks the person to copy it and then continue.
  Report the bar's text there too. The text stays readable until then.
- **The sign-out button of an app's page** (main window, no bar or text window) uses `SessionStateService.signOut()`. It blocks
  every silent sign-in on the page from the click on, until the person signs in or clicks the sign-in button. That holds also when
  the sign-out failed, because the server may have ended the session all the same. The browser
  remembers it under the app's prefix (`signed-out-by-person`, no other data), so a page or bar loaded later asks for none either while the
  house still has a session; the sign-in button always works. A sign-out in the client or the house is not remembered there. It does not signal
  `/__shell/signed-out`, and the app must not do so either: the client keeps a sign-out for every app until that app's bar confirms it, so a
  bar that loads only after the next sign-in would end the new session.
- **Other windows of the app.** `SessionStateService.signOut()` tells the app's other windows at the same address once each of them called
  `kcFollowSignOutWindows()` at bootstrap: with the click secret values leave them too, and after the confirmed end they read the
  state: signed in again, nothing else changes; otherwise, also when it cannot be read, they count as signed out. A window with a `KcShellSignOutService` host shows the end through that host. After the
  next sign-in the window where it happened tells the others, also the page that came back from the house, and they read the state again. An app that does not call it is not touched:
  the house names its channel to `KcShellSignOutService` and deliberately does not listen for the sign-in, for its bar and a sign-in page that
  answers an app's request have to stay where they are.
- **Session origin.** `SessionState.signedInVia` (`'Source'` or `'Password'`, optional) is read with `isLinkedSession`; no value counts as
  the own password.
- The request and release values are never logged, stored or put into an error.
- **Shown as signed out a moment later.** `showSignedOut` is called `KC_SHOW_SIGNED_OUT_DELAY_MS` after the signal to the shell
  (also after `release()`): a reload or a new document in the same task would swallow the signal, and the source would stay signed
  in. Inside `showSignedOut` nothing further is needed.
- **Own server unreachable on signed-out.** The session is ended again after 2, 5 and 15 seconds, then on the shell's next message.
  A sign-in page, a 401 handled by `afterUnauthorized` or a `signedIn()` ends those retries.
- **Known limit: an old signed-out can end a newer session.** The client repeats `signed-out` to a role until a page of it confirms. When
  the person signs in again on a page that does not confirm, and the bar loads only after that, the bar ends the new session. It confirms
  with that, so the next sign-in stays. This is kept on purpose: ending too much is the safe side. A possible later way: the client
  sends the age of the sign-out along, and the server leaves a session alone that began after it.
- **Source unreachable.** A 409 `unreachable` shows the own sign-in with a sentence saying so; `sign-out-pending` does the same
  after a click and only shows the button after a silent attempt.
