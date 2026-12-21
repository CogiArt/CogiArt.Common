# CogiArt.Common: proposed public interfaces (draft for PC 1 review, 2026-12-17)

Source: CogiArt.Auditus `3e584f76` (read-only clone). Nothing built yet.

## 1. Entry points (UI) and projects (API)

UI (`CogiArt.Common.Ui`, path mapping `@cogiart/common/<entry>`), dependency direction only downwards:

| Entry | Content | Depends on |
|---|---|---|
| `core` | style tokens + global partials (`standard-styles/*`, `color-themes.scss`), `_page.scss` mixins, settings shell (`kc-settings-page`, `kc-settings-section-header`), preference storage, ports (tokens below), shared helpers (`LoadedResource`, `WriteResult`, `statusOf`, error-key helpers), `ExplanationStateService`; no `@angular/forms`, no ng-bootstrap, no explanation or icon component (since 2026-12-18) | – |
| `core/explanation` (secondary, 2026-12-18) | `kc-explanation` (FontAwesome) | core |
| `core/icons` (secondary, 2026-12-18) | `kc-icon-star` | – |
| `core/forms` (secondary, 2026-12-18) | `kc-password-input`, `kc-username-hint` (the only `@angular/forms` importer) | core |
| `core/dialog` (secondary, 2026-12-18) | `KC_DIALOG_OPENER`, `openKcDialog`, dialog options/sizes, `kc-confirm-dialog` (ng-bootstrap) | core |
| `theme` | `ThemeService`, theme options, theme select | core |
| `language` | `LanguageService`, language select, translate loader merge helper | core |
| `appearance` | preference services and helpers (`PreferenceSyncService`, `DataPreferencesService`) | core, theme, language |
| `appearance/card` (secondary, 2026-12-18) | `kc-appearance-card` (theme + language, the Auditus profile card); the app places it (Auditus: profile page) | appearance, theme, language |
| `llm` | providers card + dialogs, models card + dialogs, sync-log card, page service, data service | core, core/forms, core/dialog, core/explanation, core/icons, language |
| `speech` | speech settings card, glossary card, microphone test card, page services, media services | core, language, llm (cloud models need provider keys) |

API (`CogiArt.Common.Api`, one folder per area, same split; `Speech` references `Llm`, never the reverse).

## 2. Ports the app fills (UI, Angular `InjectionToken`s)

| Token | Auditus fills with | Default |
|---|---|---|
| `KC_NOTIFIER` (success/error toast, translated text) | `ToastService` | none (required) |
| `KC_DIALOG_OPENER` (open modal guarded; from `@cogiart/common/core/dialog` since 2026-12-18) | `openGuardedDialog` | plain `NgbModal.open` |
| `KC_EXPLANATION_EXTRAS` (optional read-aloud + explain button rendered in `kc-explanation`) | Dodi speech + explain | none (text only) |
| `KC_STORAGE_PREFIX` | `'auditus.'` (keeps `auditus.theme`, `auditus.language` …) | required |
| `KC_LLM_HOOKS.afterAiStep()` | `ChannelSetupGuideService.offerAfterAiStep()` | no-op |
| `KC_LANGUAGE_HOOKS.changed(lang)` | owner-notification language sync | no-op |
| `KC_APP_TEXT_KEYS` (privacy, intro, readiness, empty-model texts per area) | Auditus keys with mail wording | library neutral keys |
| `KC_API_BASE` | `'/api'` | `'/api'` |

App interceptors (CSRF header, cookies) apply because the library uses the app's `HttpClient`.

## 3. Ports the app fills (API)

| Interface | Auditus implementation | Library default |
|---|---|---|
| `ISecretProtector` (+ options `Purpose`, Data Protection app name) | existing, purpose `CogiArt.Auditus.Secrets.v1`, name `CogiArt.Auditus` (must stay, or stored keys no longer decrypt) | DataProtection impl, purpose from options |
| `ILlmUsageMeter` (can spend / record tokens + web searches) | `llm_usage_day` + daily budget from `auditus_setting` | unlimited, no recording |
| `ISpeechCorrectionModelResolver` (model for AI correction + cleanup, optional pseudonymisation) | `IAssistantLlmResolver` | default LLM model, no pseudonymisation |
| `ISpeechGlossaryNameSource` (extra names) | mail sender names | empty |
| `ILlmProviderChangeAudit` (endpoint changed, device + session) | `SignInEventRecorder` | no-op |
| `IUiLanguageChangedHook` | `FollowUiLanguageAsync` (note language) | no-op |
| `ICurrentOwnerId` | constant 1 | constant 1 |
| `ILlmHttpClientCustomizer` (connect guard for private addresses in internet mode) | private-destination guard + approvals | none (LAN allowed) |
| `TimeProvider` | system | system |

Options (no literals in the library): config section names, `ProviderSettingsLocked`, speech `LocalSttUrl` / `ApiKey` /
`CleanupUrl` / `CleanupModel`, extra model ids the installer installs (Auditus adds the voice model).

## 4. Endpoints and auth

- Routes stay identical to Auditus: `api/speech/{settings,status,transcribe,glossary}`, `api/llm/*`, `api/preferences{,/theme,/language}`.
- Library ships minimal-API mapping per area: `app.MapCogiArtCommonLlm(group)`, `MapCogiArtCommonSpeech`, `MapCogiArtCommonPreferences`.
  Every endpoint carries metadata `KcEndpointKind` = `Read | Write | SecretWrite | Destructive`; the app maps kind → policy
  (Auditus: SecretWrite → `AuditusUnrestrictedFreshSignIn`, Destructive → `AuditusUnrestrictedSession`, provider writes → lock filter).
  The library contains no policy names and no anonymous endpoint.
- No dependency on Auditus' mediator: handlers become plain scoped services (the app may wrap them).
- Request/response DTOs unchanged (JSON names identical), enums as strings (app registers `JsonStringEnumConverter`).

## 5. Persistence

- `services.AddCogiArtCommon<TContext>(cfg, areas)` where `TContext : DbContext`; repositories use `context.Set<T>()`.
- `modelBuilder.ApplyCogiArtCommonConfigurations(areas)` lifts Auditus' inline config: tables `llm_provider_setting`,
  `llm_model_setting`, `llm_model_sync_log`, `speech_setting`, `speech_glossary_entry`, `owner_preference`; names, indexes,
  check constraints and keys explicit, identical to Auditus.
- Requirement (documented): Npgsql + snake_case naming (raw SQL, `text[]`, `jsonb`, partial unique index).
- The app adds its own foreign keys (Auditus: `owner_preference.owner_id → owner_account`).
- Test: library model compared against Auditus' model snapshot (table, column, index, constraint names) to prove "no data move".

## 6. i18n

- Keys stay Auditus' flat keys (`settings.speech.*`, `speech.*`, `ai-settings.*`, `theme.*`, `profile.settings.*`, `common.*`
  subset), so Auditus' translations and guards keep working.
- The library ships `i18n/<area>/<lang>.json` (de, en, fr, it); the app loader merges library files first, app file last (app wins).
- App-specific texts (privacy, intro, budget, readiness, note language hint) are not in the library files; the app must define them,
  a library spec lists the required app keys.

## 7. Open questions (with recommendation)

1. Spoken replies: `spoken_replies`, `reply_voice` share row and DTO with speech recognition. Recommendation: library entity maps
   `speech_setting` without these columns; Auditus maps a second entity on the same table (EF table splitting). No data move, voice
   stays Auditus.
2. Token budget: the general settings card is budget + start greeting. Recommendation: budget UI and storage stay app-side, library
   uses `ILlmUsageMeter` only; does Dictor need a budget?
3. Theme/language placement: library offers `kc-appearance-card`, app places it (Auditus keeps it on the profile page).
4. Dictor: which mediator, user model (single owner id 1?), does it want read-aloud/explain buttons, does it use Npgsql + snake_case?
5. Proof "works like Auditus" on PC 2 needs an STT service and an LLM provider. Recommendation: fake STT + local Ollama if available,
   no owner keys; visual reference via side-by-side run of the read-only Auditus clone.

## 8. Decisions after the first review (2026-12-17, owner via PC 1)

Slice 1 (theme + UI language) is built as proposed. These decisions change the later slices.

**Order of slices:** theme/language (done) → S1 speech recognition → S2 voice output → LLM area → S3 model install service.

**Dictor as a consumer:** UI languages de/en only, single owner (`owner_account` id 1), no token budget (default unlimited
`ILlmUsageMeter`), no pseudonymisation, own mediator (the library needs none), Npgsql + snake_case, CSRF header
`X-Dictor-Request: 1` added by its interceptor (the library only uses the app's `HttpClient`, never a raw `fetch`).

### 8.1 Speech = full Auditus parity, voice included (replaces open question 1)

- The library gets the whole speech engine and its settings UI: recognition (cloud OpenAI/Mistral/Groq with own key, local
  Klacks.Stt, model choice, install status), glossary, AI correction and the local cleanup, voice output (TTS, voice choice, spoken
  replies on/off, synthesize endpoint, text sanitizer/preparer), speech pause, mic selection and mic test.
- `spoken_replies` and `reply_voice` belong to the library's `speech_setting` entity. There is no table splitting.
- The library also provides headless Angular controllers for the app's input bar: `SpeechInputController` (record, hold space /
  push to talk, transcribe → editable text) and `SpeechOutputController` (play, stop, mute state). The bar markup stays in the app.
- These stay in the app: persona texts, assistant skills (`SetReplyVoice`, `SetSpokenReplies`; they call library services),
  knowledge topics.
- New optional port `KC_MIC_PERMISSION_RESET` (callback): the mic test card shows a "reset microphone permission" action only when
  the app provides it (Dictor routes it to its Tauri shell; WebView2 remembers a "Block"). There is no Tauri code in the library.
- **Shared Klacks.Stt per server:** the library installs models only, idempotently, keyed by model id. It never uninstalls and
  never changes a global default. Klacks.Stt `main` already fits: the transcription request carries `model` and `language`,
  install answers OK when the model is installed, and there is no uninstall or default endpoint. The Stt base URL and client key
  are options or a port, never hard-wired.

### 8.2 Speech must be fast (latency budget)

- Reused from Auditus: correction limit 3 s (`SpeechCorrectionLimits.ModelTimeLimitSeconds`) and cleanup limit 3 s, plus the
  "slow" hint (5 of the last 10), which never switches anything off. Temperature is 0, thinking is off, and there is no streaming.
  On timeout, error, an empty, truncated or reasoning-only answer, or an answer that moved too far, the raw text is returned.
- New: the transcribe response carries `correction`: `corrected | uncorrected-timeout | uncorrected-error | skipped`, and the UI
  marks uncorrected text. The output token cap is `min(fixed cap, input tokens × 2 + 32)`.
- New: duration logging at Information level: transcription ms, correction ms, cleanup ms, audio seconds, outcome, model id. It
  logs numbers and ids only, never text.
- No streaming or chunked recognition in S1, because Auditus has none. The path is kept and only measured.

### 8.3 LLM: model per task (new, not in Auditus)

- The app declares task keys at registration (stable kebab-case constants, checked at start; a duplicate is a startup error).
  Dictor declares `writing` and `speech-correction`; Auditus chooses its own list when it integrates.
- Table `llm_task_model` (`task_key` text PK, `model_setting_id` FK → `llm_model_setting` ON DELETE CASCADE, `updated_utc`). No
  row means the task inherits the default model. Choosing "Standardmodell" deletes the row; the library never stores a copied
  id or a null row. A row whose task key the app no longer declares is ignored and never deleted automatically, so renaming a
  key needs an app migration.
- The fallback happens when the model is resolved: the library uses the task's model if it exists and is enabled and its
  provider is enabled and has a key, otherwise the default model. A disabled model keeps its row, and the UI shows
  "Standardmodell (<name>)" plus "<model> ist deaktiviert".
- `ResolveForTaskAsync(taskKey)` returns the same configured-provider object as `ResolveDefaultAsync`, and pseudonymisation stays
  in the app. With every slot inheriting, Auditus behaves exactly as today: its `AssistantLlmResolver` changes one call. The
  default `ISpeechCorrectionModelResolver` uses the task `speech-correction` if the app declared it, otherwise the default model.
- Endpoints: `GET api/llm/tasks` (task, label key, stored model id, effective model) and `PUT api/llm/tasks/{taskKey}`
  `{ modelSettingId | null }` (`KcEndpointKind.Write`). The card "Modell pro Aufgabe" sits below the models card. The
  `speech-correction` slot shows "schnelles Modell empfohlen", and models matched by one constant name-pattern list (o-series,
  `*-reasoner`, `*thinking*`) are marked "langsam (Denkmodell)" as a hint only, never as a block.
- **Changed 2026-12-17 (owner decision): the speech correction never falls back.** Each task declares `FallbackToDefault`
  (`KcLlmTask`, default `true`); the library forces `false` for `speech-correction`. Such a task resolves only its own usable model
  (`ResolveForTaskAsync` then returns null, the same `LlmModelUsability` rule decides), so the correction is `skipped` when the
  task is not declared, unset or its model is not usable. `GET api/llm/tasks` adds `fallbackToDefault`; the effective model of such
  a task is null without its own usable model, and the card offers "Keine Korrektur" instead of "Standardmodell (<name>)" and
  says "Ohne Modell keine Korrektur". `writing` and every other task keep the fallback described above.

### 8.4 S1 as built (2026-12-17)

S1 is built as planned in `docs/superpowers/plans/2026-12-17-s1-speech-recognition.md`; the README (section 6) is the integration
guide. The open questions of that plan were taken as follows. Where this changes sections 1–6 above, 8.4 wins.

- **No dependency on an LLM area (changes section 1):** `speech` depends on `core` and `language` only. Everything Auditus took from
  its LLM area sits behind ports with neutral defaults: `ICloudSpeechProviderSource` (cloud keys), `ISpeechCorrectionModelResolver` →
  `ISpeechCorrectionModel` (model, masking, leftover check), `ISpeechGlossaryNameSource`, `ILlmUsageMeter` (token budget).
- **Default correction model = none (changes section 3):** without a resolver the outcome is `skipped`. The LLM slice will register a
  resolver over the task `speech-correction` (8.3).
- **Cloud keys never pass through the library:** the port hands over a ready `HttpClient` (base address + auth headers) from the app's
  own guarded client, so Auditus keeps its private-destination guard. No cloud→local or local→cloud fallback.
- **Addresses:** the library checks only the shape of `LocalSttUrl`/`CleanupUrl` (`ServiceAddressRule`); private, LAN and loopback
  hosts are never blocked, plain http to another machine is allowed. Auditus keeps "no key over plain http" and "cleanup only on a
  local host" in its own options code before it binds `o.Speech`.
- **Outbound HTTP only in `LocalSttClient`, `CloudSttClient`, `LocalCleanupClient`** (superseded by 8.6: Dictor's guard lists the
  exact files of README 7, not suffixes). `LocalSttClient` also lists the models; there is no separate models client.
- **Install status without an installer (S3):** `SpeechModelInventory` reads Klacks.Stt's `v1/models` only for `GET api/speech/status`,
  at most every 30 s, never in front of a transcription; a listed model is `Ready`, an unlisted one stays `Installing`. No new state,
  no JSON change. *Replaced by S3 (8.9):* the installer owns the state; the inventory only updates the installed set.
- **`correction` outcome:** `corrected` (cleanup changed the text, or a checked step answered, changed or not), `uncorrected-timeout`
  (a step ran into the deadline, or less than 500 ms was left for the correction), `uncorrected-error` (exception, refused, truncated,
  empty, reasoning-only, leftover pseudonym, moved too far, or the name list failed), `skipped` (not asked, both switches off, no model,
  no cleanup service, not German, too long, budget refused).
- **Latency (refines 8.2):** one shared deadline of 3 s for cleanup and correction together (`SpeechPostProcessingLimits`), counted from
  the end of the name list, enforced with `WaitAsync`, so a model that ignores its cancellation cannot pass it. Auditus gave each step
  3 s one after the other. On failure the text is the recognition **with the name list applied** (Auditus' behaviour), not the raw
  text 8.2 named. Output cap `min(fixed cap, ceil(chars / 3) × 2 + 32)`, "input tokens" = estimate of the transcript alone.
- **Duration log:** one Information line per transcription with transcription, cleanup and correction ms, audio seconds, outcome, the
  correction outcome, the recognition model and the correction model (`-` when none). Open for PC 1: 8.2 named one model id; the line
  carries both.
- **i18n (changes section 2, `KC_APP_TEXT_KEYS`):** no text-key port. "Auditus" in library texts became `{{appName}}`; six texts are
  required app keys (`SPEECH_REQUIRED_APP_KEYS`), checked by `missingRequiredAppKeys`. New keys
  `speech.correction.uncorrected-timeout|uncorrected-error`; `common.loading`/`common.saved` moved into the core catalogue.
- **New UI ports:** `KC_MIC_PERMISSION_RESET` (optional, as 8.1) and `KC_SPEECH_INPUT_HOOKS.beforeRecording()` (optional; S2 fills it
  with "stop speaking"). `KcNotifier.success` is optional.
- **Glossary PUT/DELETE are `Destructive`** (Auditus requires an unrestricted session for both); no fifth kind.
- **Built-in name list** from `KcSpeechOptions.BuiltInGlossary`; the library ships none (it holds product names).
- **Explanation ids got the prefix `kc-`:** Auditus loses the stored open/closed state of the six speech explanations once.
- **Test clock:** Auditus' `ManualTimeProvider` copied into the tests, not `FakeTimeProvider`.
- **Demo proof (PC 2, no key, no outside call):** fake Klacks.Stt (`/fake-stt/`), fake cleanup (`/fake-cleanup/`) and a demo correction
  model with `Demo:Speech:CorrectionMode` `fix|slow|off`. Checked in Edge headless: cards in de/en/fr/it without raw keys, settings
  survive a new browser context, name list add/edit/delete, mic test level, recording via the demo bar (button and hold-to-talk) with
  `corrected`, slow mode marked `uncorrected-timeout` after about 3.1 s, a refused microphone shows the reset action.
- **Known gap found in the demo run (fixed 2026-12-17):** when the correction ran into the deadline, the duration line said
  `correction model -` although the model was asked, because the refiner's timed-out result carried no model id. Now the corrector
  reports the resolved model id before it calls the model (`ISpeechAiCorrector.CorrectAsync(…, modelAsked, …)`), and the refiner names
  it also when it cuts a model off at the shared deadline. `-` stays only when no model was asked (none resolved, or less than 500 ms
  left).

### 8.5 S2 as built (2026-12-17)

S2 (voice output) is built as planned in `docs/superpowers/plans/2026-12-17-s2-voice-output.md`; the README (section 6) is the
integration guide. The decisions of that plan were taken as recommended. Where this changes sections 1–6 or 8.1, 8.5 wins.

- **Barge-in is part of S2** (Task 6): the switch sits in the voice card, the listening in `SpeechInputController`; storage key
  `barge-in` (Auditus `auditus.barge-in`), default off.
- **Recording stops the voice by a direct call:** `SpeechInputController.begin()` calls `SpeechOutputController.stop()` before
  `KC_SPEECH_INPUT_HOOKS.beforeRecording()`. No app configuration; the hook stays for app extras (deviates from the brief's "via
  `beforeRecording`").
- **Mute = the stored "spoken replies" switch** (`muted`/`setMuted`); Auditus has no other mute (changes 8.1 "mute state").
- **The voice status refreshes S1's inventory** before its own check (at most one more `v1/models` GET per 30 s); a synthesis never asks
  anything first.
- **Pseudonymisation stays in the app:** API port `ISpokenTextFilter` (no-op default), UI `spokenTokenPrefixes` (default none).
  Auditus' `SpokenTokenFilter`, confusables, token shape, withheld words and their tests stay in Auditus.
- **Generic controller API** (`prepare`/`answer`, `read`, `toggleRead`, `readAutomatically`, `sample`, `stop`) replaces Auditus' four
  named modes; Auditus changes three call sites and one subscription.
- **Skill services, no routes:** `SpeechVoiceSettingsService.SetReplyVoiceAsync`/`SetSpokenRepliesAsync` return the previous value.
- **Limits unchanged:** synthesis 45 s, voice check 5 s; no `speed`. One Information line per synthesis
  (`Speech synthesis: … ms, prepared … chars, audio … s, outcome …, voice …, model …`), so 8.2 can be measured.
- **Required app keys:** ten in total (four new: `settings.speech.voice-privacy`, `settings.speech.voice-replies-hint`,
  `settings.speech.voice-unreachable`, `speech.voice-error.voice-not-installed`).
- **Outbound HTTP:** one new client, `LocalTtsClient`, on the existing named client `local-stt`; the library's own guard
  pins the files (8.6; apps list exact files, not suffixes). The README lists the exact files that call out versus those that only name
  HTTP types, for an app's own guard.
- **Added after Dictor's S1 tests (not in the S2 plan):**
  - `KcSpeechOptions.LocalSttAvailable` (default `true`): an app without Klacks.Stt offers and accepts only cloud models, the first
    usable cloud model applies in place of a local or missing choice (computed, not stored), status and transcription never ask the
    local address (no "unreachable"), the voice reports the new `SpeechFailureKind.NoLocalService` (synthesize 409), spoken replies
    default off. `GET api/speech/settings` gains `localModelsAvailable` (additive; Auditus' UI ignores it). No migration.
  - `SpeechInputController.resetCorrection()` clears the correction mark after the app sent the text.
  - `CloudSpeechProviderHosts.ProviderIdFor(baseUrl)` maps an app's single model setting to a cloud speech provider by exact host
    (`api.openai.com`, `api.mistral.ai`, `api.groq.com`); the client and the key stay in the app.
- **Demo proof (no key, no outside call):** the fake Klacks.Stt lists the voice and answers `v1/audio/speech` with a 1.8 s WAV;
  `Demo:Speech:VoiceMode` `ok|busy|missing`; `Demo:Speech:FakeCloudProvider` and `Demo:Speech:LocalSttAvailable` run the demo as an
  app without a local speech service. Checked in Edge headless: voice card in de/en/fr/it without raw keys, voice choice and spoken
  replies survive a new browser context, sample (one `audio/wav` request, one Web Audio playback), a demo answer as three sequential
  requests and three playbacks, stop mid-way sends nothing more, mute sends nothing, a recording stops the voice before the recording
  phase, busy shows `speech.voice-error.busy` after one request, missing shows "not installed" with the sample disabled, local-off shows
  only cloud models and no "unreachable". Barge-in was not driven in the browser (the fake microphone cannot speak on cue); it is
  covered by unit tests.
- **Decided: quiet hint once per session** (found in the demo run, lead decision 2026-12-17): with spoken replies on and a voice
  that cannot speak, `SpeechOutputController.prepare()` leaves the answer as text and sets `failureKey` once per session (the life of
  the root controller) to the existing text of the reason: `VoiceNotInstalled`, `Unreachable`, `Refused`, `BadAnswer`,
  `NoLocalService` → `speech.voice-error.*` (helper `voiceUnavailableKey`; no new text, no persona text). `NotConfigured` (speech
  switched off) gives none, because spoken replies default to on for a local service even when the owner switched speech off. The next
  question clears it and gives none again, also when the reason changes. While the models are being installed the calm install hint
  stays on every question (Auditus' behaviour). A voice state that could not be read (`status` null) gives no hint, because whether
  spoken replies are on is then unknown. Before, such an answer stayed text without any hint.

### 8.6 LLM as built (2026-12-17)

The LLM area is built as planned in `docs/superpowers/plans/2026-12-17-llm-area.md`; the README (section 7) is the integration guide.
Where this changes sections 1–8.3, 8.6 wins.

- **Opt-in area:** `KcLlmOptions.Enabled` (default off, set in the `AddCogiArtCommon` callback). Off, nothing of the area is registered,
  `MapCogiArtCommonLlm` throws, and `ApplyCogiArtCommonConfigurations()` without `CogiArtCommonAreas.Llm` adds no `llm_` table, so a
  speech-only app needs no Data Protection, purpose or LLM tables.
- **Wire model id = `modelId` (string)**, not `modelSettingId` (changes 8.3); the table stores the uuid. `PUT api/llm/tasks/{taskKey}`
  takes `{ modelId | null }`, is `Destructive` (like set-default, changes 8.3's `Write`) and answers 409 for a model that is not usable.
- **Usability:** model on, provider on, endpoint allowed, key present when required (`LlmEndpointPolicy.IsUsable`; changes 8.3's
  "has a key": a keyless local model counts). The default and task resolve, the task list and `PUT tasks/{taskKey}` also require that
  the stored key still opens (`LlmModelUsability.TryOpen`); set-default and the sync do not decrypt. *Changed with S3 (8.9):* the
  cloud-speech bridge (`StoredKeyCloudSpeechProviderClient`) does decrypt: a provider whose stored key no longer opens
  (`LlmModelUsability.IsKeyUnreadable`) is not offered for speech.
- **Fallback per task** (`KcLlmTask.FallbackToDefault`, default true). **`speech-correction` never falls back** (owner decision
  2026-12-17): without its own usable model the correction is `skipped`. The task card offers "Keine Korrektur" and says "Ohne Modell
  keine Korrektur"; `GET api/llm/tasks` carries `fallbackToDefault`, and its effective model is null then.
- **Endpoint rule stays in the library, switchable:** `AllowKeyOverPlainHttp` (default false = Auditus). No LAN or private-address
  blocking in the library; an app adds it through `ILlmHttpClientCustomizer` on the named clients `llm`, `llm-sync`, `llm-discovery`,
  `cloud-stt`. The UI follows the same switch (`GET api/llm/administration`).
- **Provider lock in the library** (`ProviderSettingsLocked`, 403 with title `providerSettingsLocked` on the four provider writes).
- **Ports:** `ISecretProtector` (Data Protection with the app's `SecretPurpose`, no default purpose; the library never configures Data
  Protection), `ILlmUsageMeter`, `ILlmProviderChangeAudit`, `ILlmProviderWebSearch` (default: not available; the UI names the web-search
  providers only from the app's `llmWebSearch`, default none), and the two speech bridges `LlmTaskSpeechCorrectionModelResolver` and
  `StoredKeyCloudSpeechProviderClient` (only with the area on, only where the app registered nothing).
- **Provider error text is never passed on raw** (deviation from Auditus): fixed English texts by marker or status.
- **Outbound HTTP** is pinned by an exact file list (`OutboundHttpGuardTests`, 17 files); apps list files, not suffixes (README 7).
- **Demo:** an OpenAI-compatible fake provider in the demo API (`/fake-llm/v1`), tasks `writing` and `speech-correction`, a
  loopback-only customizer, so discovery and sync never leave the machine. Browser-checked on 2026-12-17 in de/en/fr/it (Edge headless).
- **Open for PC 1:** the Dictor migration (README 7, facts from PC 1) is a note, not executed; Auditus has not integrated the area yet.

### 8.7 Follow-ups decided with the consumers (2026-12-17)

Built after the first integrations (Dictor, Auditus, and a possible headless agent app). Where this changes 8.1–8.6, 8.7 wins.

- **Wording for server mode (W1):** no library text says "this computer" any more, because the app may run on a server and the
  browser is then on another computer. The LLM address texts (`ai-settings.provider.address-hint`, `…address-hint-add`,
  `…error.add-invalid`, `…error.address-not-allowed`, `…error.invalid`, `ai-settings.readiness.address-not-allowed`) say "the computer
  running {{appName}}" (de "der Rechner, auf dem {{appName}} läuft", fr "l'ordinateur où tourne {{appName}}", it "il computer su cui
  gira {{appName}}"). The i18n guard refuses "this computer" in every library catalogue and language. Texts about the user's own device
  (the sound settings of the computer, the computer-generated voice) stay. The identifier `isThisComputer` stays. App keys (for
  example `speech.status.unreachable`, `settings.speech.privacy`) are the app's wording; the demo's own texts were not changed.
- **Errors the app handles itself (R2):** optional UI port `KC_ERROR_HANDLED_BY_APP: (error: unknown) => boolean` (was `HttpErrorResponse`; since 2026-12-18 (D2) it gets the raw error of every failure the library would show, so an app can mark its own error types; a predicate typed `HttpErrorResponse` no longer compiles)
  (`provideCogiArtCommon({ errorHandledByApp })`, default none). It replaces Auditus' recovery-way branch in `errorKeyFor`. For such an
  error the library shows no text and no toast anywhere it maps HTTP errors (preferences, LLM page and cards, speech cards, recording,
  microphone test, voice); the step still fails (choices go back, forms stay open, discover/import/model update end as at an ended
  session). `LoadAnswer` and `WriteResult` gained an optional `handledByApp`. A provider-lock answer still switches to locked.
- **Speech is an optional area (R1):** `CogiArtCommonOptions.Speech.Enabled` (default **true**, so nothing changes for an app that says
  nothing), set in the `AddCogiArtCommon` callback like `Llm.Enabled` (`KcSpeechOptions.EnabledOutsideCallbackMessage` otherwise). Off:
  no speech service, no `local-stt`/`local-cleanup` client, no LLM↔speech bridge, no check of `LocalSttUrl`; `MapCogiArtCommonSpeech`
  stops with `KcSpeechOptions.AreaNotEnabledMessage`. Tables: new flag `CogiArtCommonAreas.WithoutSpeech` (an opt-out, because the
  existing calls `ApplyCogiArtCommonConfigurations()` and `(Llm)` must keep the speech tables). Proven hosts: theme + language only, and
  a headless host with the LLM area and no speech (both in Development, i.e. with scope and build validation, neither touches a
  `speech_` table).
- **Apps with their own speech/LLM tables (R4):** README section 8 documents the registration order (ports before `AddCogiArtCommon`
  win), the six named clients and which of them the `ILlmHttpClientCustomizer` covers (`llm`, `llm-sync`, `llm-discovery`,
  `cloud-stt`; not `local-stt`, `local-cleanup`), and the merge of same-name clients (the library's settings win; app clients get
  other names). New fail-closed options `Speech.RequireAppCorrectionResolver` and `Speech.RequireAppCloudSpeechProviderSource`
  (default false): the start fails while the library's own default of that port is the active registration.

### 8.8 Follow-ups for the speech bar and the area switches (2026-12-17)

- **Hold-to-talk on a textarea (B1):** `[kcHoldToTalk]` also sits on a multi-line `<textarea>`, with the same rules as on the
  `<input>`: hold the space bar 300 ms to talk, a typed space that turns out to be a hold is taken back exactly (at the caret, also
  mid-text; a selection the space replaced comes back, selected), a short tap stays a space. Enter and Shift+Enter are never
  intercepted, keys during an IME composition are ignored. New: the space is only taken back when the text is still "before + space
  + after"; text that changed otherwise during the hold (e.g. a transcript arriving) is left alone. The demo bar's field is a textarea.
- **Local speech service not reachable (B2, owner decision):** the library never switches to the cloud automatically: no timeout
  fallback, no fallback model setting, the recording is never sent again. When the chosen model is local and its service does not
  answer (status `Unreachable`, or transcription 502 `Unreachable`, a kind the server answers only for a local model),
  `SpeechInputController.localUnreachable()` is true and `messageKey()` is `speech.error.local-unreachable` (four languages, names
  `{{appName}}`, says a cloud model *can be chosen* in the speech settings). New optional UI port `KC_SPEECH_SETTINGS_OPENER: () => void`
  (`provideCogiArtCommon({ openSpeechSettings })`); the new component `<kc-speech-local-unreachable-hint>` shows the text and, only with
  that port, a "Choose model" button that calls it. The server's existing rule stays: an installation without any local speech
  service (`Speech.LocalSttAvailable = false`) uses a cloud model by configuration; that is a set-up decision, not a fallback.
- **Start check of model and area switches (B3):** `AddCogiArtCommon<TContext>` registers the hosted service
  `CogiArtCommonModelCheckService<TContext>`; at host start it resolves the app's context in a scope and compares its EF model (no
  database query) with `Speech.Enabled` and `Llm.Enabled`: an area that is on needs all its entity types, an area that is off must
  have none. A mismatch stops the start with a message naming the switch and the fix (`CogiArtCommonModelCheck.*Message`). A hosted
  service rather than a startup filter, so a headless host is checked as well. Tested for the four mismatches, both at once, and the
  four consistent combinations.

### 8.9 S3 as built (2026-12-18)

- **What is installed:** a hosted service (`SpeechModelInstallService`, speech area only) runs one pass of `SpeechModelInstaller`:
  the chosen local recognition model (none while a cloud model is chosen), the voice model (new option `InstallVoiceModel`, default
  true) and the new option `AdditionalModelIds` (checked at start: model-id shape, no cloud id), in that order, deduplicated, only
  ids Klacks.Stt does not list yet. One `POST v1/models/{id}` per model through `LocalSttClient.InstallAsync` (no body, 45 min);
  a chosen Ribbon that fails is followed by Parakeet (Auditus). Nothing is uninstalled, no default is set (8.1 "shared Klacks.Stt").
- **When:** at start, after every saved speech setting (`SpeechSettingsService` wakes the trigger; Auditus wakes it only for some
  changes, the library for every change, a pass with nothing to do costs one model list), and when the model list read by the status
  or voice route differs from the installed set. Backoff after a failed pass 30 s, doubling, at most 6 h; engine off or
  `LocalSttAvailable = false`: nothing, look again after 5 min.
- **Answers:** 200/201 installed; 409 = still running elsewhere (Klacks.Stt never sends it today, a second caller of the same model
  waits there and gets 200), state stays `Installing`, recheck after 30 s without growing the backoff; 401/403 `NotAllowed`, 404
  `UnknownModel`, 5xx `ServiceError`, any other answer `Refused`, no answer `Unreachable` (ends the pass). Each is its own outcome
  (`SpeechModelInstallOutcome`) rather than Auditus' `SpeechFailureKind?`.
- **Klacks.Stt needs its admin key to install.** A client key opens only the model list, transcription and speech. Changed the same
  day (lead follow-up, least privilege): the installation uses its own option **`Speech.InstallKey`**, transcription, voice and the
  model list keep `Speech.ApiKey`; there is **no fallback** from one to the other (`LocalSttApiKeyHandler` sends an installation only
  with the install key or, without one, with no key at all; see below). Rules for the key: it comes **only from the server's configuration**
  (configuration file or environment, e.g. `Speech:InstallKey`), it is never stored in the database, never sent to the UI and never
  logged (the process keeps only the SHA-256 fingerprint of a refused key).
- **No install key (changed 2026-12-18, a consumer was blocked):** keyless Klacks.Stt setups (the owner's single PC, the Windows
  bundle) must keep installing by themselves. Without `InstallKey` the installation is posted **without any `Authorization` header**
  (never with `ApiKey`; `LocalSttApiKeyHandler` no longer answers it with a local 401). 409, 5xx and no answer behave as with a key.
- **401/403 (with the key, or keyless):** while a needed model is missing the pass ends at once with the state `NeedsAdminKey` (failure
  kind `ModelsInstallNeedsAdminKey`, 409, text `speech.models.needs-admin-key` / `settings.speech.model-needs-admin-key`: "only the
  admin key of the speech service can install them"), and the background service waits only for a request (a settings change or a
  changed model list), never by time. The refused key, or the keyless installation, is not tried again in this process (fingerprint;
  a refused key never falls back to keyless), so a wake reports `NeedsAdminKey` without posting. With every needed model listed the
  state is `Ready` without any key (an admin installed them).
- **Retry only on 5xx (new outcome `ServiceError`) and no answer**; 409 stays "in progress" (30 s). 404 and any other answer
  (3xx, 4xx) end as the new state `Refused` (kind `ModelsInstallRefused`, text `speech.models.refused`), not retried until a request.
- **One owner of the state:** the installer sets `SpeechModelInstallStatus.Current` (`Installing`, `Ready`, `FailedWillRetry`,
  `NotNeeded`); `SpeechModelInventory` only refreshes the installed set (interim rule of 8.4 replaced). The status route's
  `chosenModel` and the voice route's `models`/reasons read it, so the UI no longer shows "installing" forever.
- **UI:** the voice card now asks the voice state again every 10 s, quietly (`SpeechOutputController.refreshQuietly`, no spinner,
  a failed question keeps the last state), while the reason is `ModelsInstalling` or `ModelsInstallRetrying`; the settings card
  already polled (S1).
- **Log:** one Information line per installation call, ids and numbers only:
  `Speech model install: {ModelId} {InstallMs} ms, outcome {Outcome}`; a pass that throws logs only the exception type.
- **Demo:** the fake Klacks.Stt keeps an installed set in memory and answers `POST v1/models/{id}` like Klacks.Stt;
  `Demo:Speech:InstallMode` `installed` (default) | `slow` (`Demo:Speech:InstallSeconds`, default 20) | `refuse` (502). It installs
  only with its admin key `demo-fake-stt-admin-key`, which the demo's `appsettings.json` sets as `Demo:Speech:InstallKey`; remove it
  to see "needs the admin key". With
  `VoiceMode=missing` the voice installation is refused, so the voice card shows "will be tried again" (before S3: "not installed").
- **Two LLM fixes in the same slice:** the cloud-speech bridge no longer offers a provider whose stored key does not open (see 8.6),
  and the error "stored key cannot be read" is logged once per provider and stored key value per process (`UnreadableKeyLog`), no
  longer on every resolve.
- **Not verified:** a real Klacks.Stt (install, the 401 with a client key, two apps installing the same model at once); a 409 is
  covered by tests only.

### 8.10 MCP as built (2026-12-18)

- **Area `Mcp`, off by default** (`o.Mcp.Enabled`, only inside the `AddCogiArtCommon` callback; `TokenPrefix` and `ServerName` are
  required when on; since the security review 2026-12-18 also either the app's own `ICurrentOwnerId` or `o.Mcp.SingleOwner = true`). Table `mcp_access_token` only via `CogiArtCommonAreas.Mcp`, with the start check both ways. SDK
  `ModelContextProtocol.AspNetCore` 2.4.0 in `CogiArt.Common.Api`, stateless HTTP transport; every including app compiles it.
- **Pinned SDK facts (tests `McpSdkFactsTests`):** POST only (GET/DELETE 405), `Accept` must name JSON and SSE (406), answers are one
  SSE `event: message`, `tools/list` works without `initialize`, a notification answers 202, **a JSON-RPC batch is refused with 400
  before any handler** (so the limits count per POST = per message), the SDK logs method names under `ModelContextProtocol`.
- **Tokens:** SHA-256 only, shown once, prefix + last four, 90 days, at most 10 active per owner (table lock), idempotent revoke,
  throttled last-used writes, visibility hook `IMcpTokenVisibility` (default own `owner_id`). Security review 2026-12-18: port
  `IMcpOwnerGate` (default every owner active) asked at sign-in and in `IsTokenActiveAsync`, and
  `McpTokenService.RevokeAllForOwnerAsync` for an app that disables a user; a background cleanup deletes tokens revoked or expired
  more than `TokenRetentionDays` (30) ago.
- **Sign-in:** own scheme `CogiArtCommonMcpToken`, only on the endpoint with `McpEndpointMetadata`, never the default; the route
  requires only that policy. Owner routes are pinned to the app's scheme given to `MapCogiArtCommonMcp(ownerScheme)`; the MCP scheme
  is refused there. General helper `RequireScheme(scheme)` for the app's own endpoints.
- **Brake:** per client address (`Connection.RemoteIpAddress`, after the app's `UseForwardedHeaders`; `X-Forwarded-For` is never
  read), refusing before hash and lookup; global window for malformed tokens, a 10x higher lookup ceiling for well-formed ones; a
  delay per failed lookup, counted before the wait; bounded tracker with O(1) eviction that never drops a full window. Call limits
  per token and global; since the security review (2026-12-18) also per owner (`CallsPerOwner` 120, global raised to 1200, jobs 1 per
  owner and 4 per process; the start refuses limits that do not nest). Security review 2026-12-18: a request without any `Authorization` header is answered 401 but not counted
  (one shared proxy address must not be locked out by header-less requests); a present header that fails still counts.
- **Route gate** (wraps the MCP endpoint, so the app's pipeline cannot skip it): no-store, origin rule (`RefuseAny` default or
  `AllowList`), body cap 413, call limiter 429, other methods 405. Since the security review (2026-12-18) the token handler applies
  the origin rule first, before the brake counts or looks up anything (403, no challenge); the gate keeps it as a second line.
- **Tools:** app-side `IKcMcpTool`, hints explicit per tool without defaults, checked at start; dispatcher with untrusted frame, cap
  and type-only error logs. Security review 2026-12-18: `McpToolDescriptor.AllowedScopes` enforced by the dispatcher (list filtered,
  call refused with `scope_not_allowed`, a token scope no longer declared gets nothing); with scopes declared a non-read-only tool
  without `AllowedScopes` and any SDK-direct tool (the SDK calls those itself) stop the start.
- **Jobs:** `McpJobRegistry` with per-job cancellation linked to app stopping; revoke writes first, then `CancelFor(tokenId)`;
  `IsTokenActiveAsync` before persisting; limits per token, process and hour; retention. Security review 2026-12-18: the token
  and owner are read again right before the work starts (closes the revoke-between-sign-in-and-start gap); registry, brake and
  limits are per process (scale-out multiplies them, a revoke cancels local jobs only); the host's stop waits for cancelled jobs at
  most `JobStopWaitSeconds` (10).
- **Logs:** `ModelContextProtocol` at `None`, the token handler at `Warning`; the app's configuration can override both
  (`McpGuards.LogFilterViolations`).
- **Guards for apps:** `McpGuards.EndpointViolations`, `ToolViolations`, `LogFilterViolations`.
- **UI:** `@cogiart/common/mcp` `<kc-mcp-token-card>` with `KC_MCP_PUBLIC_BASE_URL` and `MCP_REQUIRED_APP_KEYS`; since the security
  review (2026-12-18) a warning when that address is plain http to another machine.
- **Deviations from the reference app (Dictor):** `visibility` column became `scope` + `owner_id`; the brake refuses before the
  lookup (the reference looked up and only turned 401 into 429) and has global windows; origin allow-list mode added; no middleware
  the app must place; jobs generic with per-job cancellation and the write budget as a per-token start limit; tool hints explicit
  (the reference hard-coded `DestructiveHint = false`).
- **App duties made explicit (2026-12-18):** tool arguments are not validated against `InputSchema` (the tool checks them); the
  owner's sign-in cookie stays `SameSite=Lax`/`Strict`.
- **Not verified:** a real MCP client (Claude Code/Desktop) against the demo; behaviour behind a real reverse proxy.
- **Found by the same review outside MCP (2026-12-18):** speech refuses to start when `ApiKey`/`InstallKey` would go over plain http
  to another machine, except to the declared `InternalServiceHost` with an `ApiKey` (Auditus' rule); `Speech.AllowKeyOverPlainHttp`
  opens it (README section 6).

### 8.11 Hosting / server hardening as built (2026-12-18)

- **Area `Hosting`, opt-in:** `o.Hosting.Mode` `Local` (default, unchanged behaviour, warnings only) or `Server`; set only inside the
  `AddCogiArtCommon` callback (a later change is refused by option validation). Requirements from Dictor's server-mode plan
  (section 11 item 1), ported from Auditus `3e584f76` without app names.
- **Start check, fail closed** (`KcHostingStartCheckService`, before Kestrel binds): no Development; `PublicOrigin` https + DNS
  name; proxy trust by Unix sockets alone or a private TCP proxy network (/16, /64 at most; never loopback); no mixed listeners, no
  named pipes; `AllowedHosts` unset/loopback/the public host; key ring persisted in `KeyRingPath` and protected (certificate; DPAPI
  on Windows) with every key file encrypted; data paths absolute and outside the app; socket folders exist and closed to others.
  `ForwardedHeaders_Enabled` off (it trusts every caller). After the start: no TCP address next to a trusted socket and no socket or
  pipe next to a proxy network; socket mode 0660 set and read back, else the host stops; 503 until then.
- **Pipeline (`IStartupFilter`, server mode only):** socket gate, forwarded headers (one hop, library-own options, socket or network
  only), leftover detection (one Warning per process, `KcForwardedHeadersState`, `KcForwardedHeadersHealthCheck`), HSTS (365 days,
  subdomains, preload off), security headers (CSP and Permissions-Policy as options), Origin rule for writes with exact exemptions
  and the MCP route when on. Host filtering = the public host, no empty host.
- **Helpers:** `KcHostingCookies` (`__Host-` in the server mode), `KcHostingOptions.DataPath(name)`.
- **Deviations from Auditus:** loopback never trusted; key ring checked by protection, not file mode; Development, named pipes, `*`
  hosts, code listeners refused; socket mode failures stop the host (Auditus logged); Origin rule also covers cookie writes without
  Origin and same-site fetches.
- **Not verified:** Linux (socket 0660, folder check against a real `RuntimeDirectory`, a stale socket file), a real reverse proxy
  (Caddy) in front, certificate usability of the key ring.
- **Security review follow-up (2026-12-18, H1-H11):**
  - Origin rule: only the app's own cookies (`OriginRuleCookieNames`; none declared: any cookie, fail closed) make a write without
    Origin cookie-signed; WebSocket upgrades are checked whatever the method; extra origins (`AllowedOrigins`, incl.
    `chrome-extension://*` / `moz-extension://*`; `AllowTauriOrigins`) pass in both modes whatever `Sec-Fetch-Site` says
    (`AllowedOrigins` only without an app cookie since O1 below).
  - Local mode no longer only warns: host filter (localhost, 127.0.0.1, [::1]) and Origin rule by default (opt-outs
    `LocalHostFilteringEnabled`, `LocalOriginRuleEnabled`; same-port loopback aliases are the app's own origin), and a binding beyond
    this computer (also `ASPNETCORE_HTTP_PORTS`, also a listener added in code) stops the start unless `AllowLanAccess` (then
    `LanHosts` are accepted). **Breaking for apps**, most of all for an app in the local mode behind its own reverse proxy (public
    name 400, https Origin 403 until it opts out or sets `AllowLanAccess` + `LanHosts` + `AllowedCookieOrigins`, see O1 below).
  - Start checks added: resolved `HostFilteringOptions` (both modes), app `ForwardedHeadersOptions` that trust every caller (server),
    socket folder writable by its group, key ring read-back (round trip plus a fresh decryption of every unexpired stored key; the round
    trip alone missed a certificate without private key), data paths and key ring after link resolution and in both directions.
  - Leftover forwarded headers degrade the health check for 15 minutes after the last one (was: until restart).
  - Default `Permissions-Policy` denies the microphone (`PermissionsPolicyWithMicrophone` to opt in; **breaking** for apps with speech
    in the server mode); `HstsIncludeSubDomains` stays on, apex-origin risk documented.
  - Demo refuses the server mode outside example.org/example.com (then `DemoOwnerGuard`, since 8.12 `DemoServerGuard`); its dev proxy keeps the Host header.
  - Auditus' browser extension signs in with a device bearer token (`credentials: 'omit'`), not a cookie; it keeps working in both
    modes with the extension wildcards in `AllowedOrigins`. README section 10 lists what an app removes when it switches to the server
    mode, with Auditus' file/line references (not built against Auditus).
  - Still not verified: Linux (real socket, folder modes, link resolution with symlinks), a real reverse proxy, certificate expiry,
    the Sec-Fetch-Site value browsers send on extension fetches (covered by the allow-list either way).
- **Hardening after the review of that round (2026-12-18, O1):** an `AllowedOrigins` entry let its origin pass on every route, also
  on writes signed by the app's cookies, so with `chrome-extension://*` any installed extension could have written with the owner's
  session. Now an `AllowedOrigins` entry applies only to requests that carry none of the app's cookies (`OriginRuleCookieNames`; none
  declared: any cookie), writes and WebSocket upgrades alike. The new option `AllowedCookieOrigins` (exact origins; the extension
  wildcards and every other wildcard stop the start, `AllowedCookieOriginsProblem`) lists the origins that may also write with the
  app's cookies (a dev server, the public name behind a TLS proxy in the local mode); Tauri origins stay cookie-allowed (the app's own
  window behind `AllowTauriOrigins`). **Breaking:** an app that listed a cookie-signed page in `AllowedOrigins` moves it to
  `AllowedCookieOrigins`. Auditus' extension (device bearer token, `credentials: 'omit'`) needs nothing more.

### 8.12 Auth (owner sign-in kit) as built (2026-12-18)

- **Area `Auth`, opt-in** (`o.Auth.Enabled`, default off; `CogiArtCommonAreas.Auth`): ported from Auditus `3e584f76` and Dictor's
  server-mode plan (section 11 item 2, O3/A12). Plan: `docs/superpowers/plans/2026-12-18-auth-area.md`; README section 11.
- **6a:** setup code (file, link `#code=`, 6 tries then 15 min block, 7 days), password (ASP.NET Core `PasswordHasher` V3,
  12–128), cookie scheme via `KcHostingCookies` (`__Host-` in the server mode) with server-side session rows, persistent brake per
  address (IPv6 /64) and for the password path (strike budget per lock, known-good addresses) checked before hashing, flood limiter,
  sign-in log, sweeper, owner reset and setup link on the command line.
- **6b:** TOTP (RFC 6238, SHA-1, 6 digits, 30 s, ±1 step, single use per step), secret encrypted with the app's Data Protection
  (`SecretPurpose`; the library never calls `AddDataProtection`), 10 recovery codes (PBKDF2, single use), step-up (`RequireFreshOwnerSignIn`,
  15 min), server mode needs an authenticator at setup and at every sign-in (start, sign-in, session check and the owner row lock refuse
  otherwise; `AllowPasswordOnlyInServerMode` opts out).
- **Integration:** `IMcpOwnerGate` from the owner row; MCP token creation needs a fresh sign-in; the session cookie joins
  `OriginRuleCookieNames`; owner endpoints of preferences/speech/LLM are marked and must require authorization (server mode stops,
  local mode warns).
- **Review follow-ups (2026-12-18):** a TOTP owner never gets a session from the password alone (also under the row lock); a wrong and a
  right password do the same checks (timing); the server mode stops when the owner state cannot be read; unprotected owner routes are a
  start error; the recovery-code way counts with the strike rule. Not followed from the review: a separate pending ticket (one sign-in
  request as in Auditus) and HMAC for recovery codes (PBKDF2 kept, so Auditus' rows keep verifying).
- **UI:** separate entry `@cogiart/common/auth` (sign-in, setup, TOTP card with QR via `uqr`, recovery codes once, step-up, sign-in log),
  de/en/fr/it; core stays free of it (guard).
- **6c passkeys:** deferred (2026-12-18, PC 1 and PC 2): no second app needs passkeys in the library. Auditus keeps its live passkey sign-in; Dictor and the master agent use the password + TOTP and MCP tokens. When Auditus switches to this area, its passkey sign-in needs one app-neutral port that turns an identity the app has already checked into a library session (no Fido2 reference). That port is built only when the switch needs it; passkeys move into the library only when a second app needs them. The owner can still overturn this.
### 8.13 MCP round P1–P12 (2026-12-18)

Findings of PC 1 from Dictor's switch to the library MCP area (`docs/backlog-pc1-2026-12-18.md`, section (b)); one commit each,
README section 8 (and 10 for P3) updated in the same commit.

- **P1 label:** a token label with a format character (Unicode Cf: bidi overrides such as U+202E, zero-width characters including
  the joiner, BOM, tag characters) is refused like a control character (400 `Label`). Stricter than `TextSanitizer.CleanName`, which
  keeps ZWJ/ZWNJ for names; a label needs neither. UI refusal text names invisible characters (de/en/fr/it).
- **P2 loopback brake:** on 127.0.0.0/8 and `::1` (also IPv4-mapped) a well-formed token is its own brake client, key = address +
  HMAC-SHA-256 of the token under a per-process random key (never the token, never its stored hash). Malformed and header-less
  requests from loopback keep sharing the address's window, which does not block well-formed tokens. Unchanged: global malformed
  window, lookup ceiling with delay, failure counted before the wait, header-less requests not counted, Origin refusal before
  counting, full windows never evicted. Residual risk: a local guesser with ever new tokens is held only by the global lookup
  ceiling (2000/min) and the delay; same for a local-mode app behind a same-machine proxy without forwarded headers.
- **P3 Permissions-Policy in the local mode:** sent there too. **Corrected the same day (PC 1), replacing the earlier BREAKING
  note:** a fixed `microphone=()` default would have silently broken dictation in every speech app (Dictor records in its WebView,
  Auditus in the browser). Now `Hosting.PermissionsPolicy` is `string?`, null = automatic: `microphone=(self), …` with the speech area
  on, `microphone=(), …` without; blank = none; an explicit value wins. A `Permissions-Policy` the app sets itself is never doubled
  (decided at `OnStarting`, after the app's own callbacks; tested for a handler, app middleware before `next` and app `OnStarting`, in
  both modes). One Information line at the start names the active policy and its source. Remaining change: a local app **without**
  speech that serves its page from the API gets `microphone=()` (before: no header). CSP, X-Frame-Options etc. stay server-only.
- **P4 answers under a fallback policy:** documented, and a small fix taken. Routing gives the SDK's POST endpoint only JSON bodies;
  everything else on the route lands on the library's catch-all endpoint, which is now anonymous (an app's `FallbackPolicy` turned it
  into 401) and answers a POST with 415 (before: 405 `Allow: POST`, wrong for a POST), other methods 405 `Allow: POST`. A JSON POST
  still signs in first, so an oversized one without a valid token gets 401, and 413/406 come only after the sign-in (documented).
- **P5 scheme-pinned authorize entries:** `RequireScheme(scheme)` adds `[Authorize(AuthenticationSchemes = scheme)]` next to its
  policy, and the MCP route carries `[Authorize(Policy = McpPolicy, AuthenticationSchemes = McpScheme)]`; before, the framework
  added a bare `[Authorize]` (owner routes of every area, MCP route). Effective authorization unchanged (full suite green).
- **P6 EventLog filter:** the SDK `None` and handler `Warning` filters are also registered for the provider alias `EventLog`,
  whose default provider rule beat the generic filters. Other provider-specific app rules still win (`McpGuards.LogFilterViolations`).
- **P7 TokenBusy job id:** `McpJobStart.JobId` carries the token's running job (the latest when `JobsPerToken` > 1) on
  `TokenBusy`; no id on `OwnerBusy`/`ProcessBusy`/`StartLimitReached`. Contract change: `JobId != null` no longer means "started"; test
  `Outcome`.
- **P8 token state as string (contract change for apps without a string enum converter: number → string):** `McpTokenSummary.State` has a property-level `JsonStringEnumConverter<McpTokenState>`, so it is
  `"Active"`/`"Expired"`/`"Revoked"` with no converter and also with an app converter that would write camelCase.
- **P9 token card:** optional app key `mcp-settings.scope-name.<scope>` per scope (fallback: the scope word); input
  `[showSnippets]` (default true) hides the library's JSON/CLI examples, the plain-http warning stays (moved above the examples);
  new key `mcp-settings.clipboard-history` (de/en/fr/it) under the shown token: a copied token may stay in the clipboard history.
- **P10 untrusted-content notice:** `o.Mcp.UntrustedContentNotice` (default the former constant; not blank, at most 1000
  characters, checked at start) is the frame's `notice`; key order of the frame unchanged.
- **P11 job wait in ms:** **BREAKING:** old `Limits.JobWaitSeconds` (25) → new `Limits.JobWaitMilliseconds` (25 000). Follow-up
  (PC 1): the old setting is never silently ignored. The library binds no configuration; an app that binds a section into `o.Mcp`
  with `JobWaitSeconds` gets a start error naming `Mcp:Limits:JobWaitMilliseconds` (hidden `[Obsolete(error: true)]` property kept
  only for that detection; setting it in code does not compile).
- **P12 creation window: not changed.** The library has no label-uniqueness ("name") check, so there is no name-check-vs-insert
  gap; count of active tokens and insert run in one transaction under `LOCK TABLE … SHARE ROW EXCLUSIVE` (self-conflicting, so
  creations of one table serialise). The existing test `Parallel_creations_never_pass_the_limit` (8 parallel creations, limit 3)
  fails when the lock statement is replaced by `SELECT 1` (checked 2026-12-18) and passes with it, so it proves the guard. Where exactly
  Dictor saw its gap was not checked (Dictor's code not read here); the library has none of the two named. Not tested: a creation racing `RevokeAllForOwnerAsync` (expected, not verified: the revoke's
  UPDATE waits for the table lock and its execution snapshot then sees the new row; `IMcpOwnerGate` covers it at sign-in anyway).

### 8.14 Owner decisions O1–O4 (2026-12-18)

Backlog `docs/backlog-pc1-2026-12-18.md` section (o). Commits: O3 `12a5077`, O1 `5969f6e` (API) + `748ed59` (UI, demo), O2 `d20b46d`,
O4 `fdae088`.

- **O1 merged post-processing.** New option `o.Speech.PostProcessing` (`SpeechPostProcessingMode.Separate` default | `Merged`). Separate is
  the old path unchanged (local cleanup, then the app's `ISpeechCorrectionModelResolver`; Auditus). Merged runs one call that smooths and
  corrects with the model of the new port `ISpeechPostProcessModelResolver`; with the LLM area the bridge
  `LlmTaskSpeechPostProcessModelResolver` resolves only the model chosen for the new task `speech-postprocess` (never the default model,
  like `speech-correction`). The owner's AI-correction switch starts it; the cleanup switch has no effect in merged mode (hidden in the
  UI). Without a model: no call, `skipped`, the text of the name list, and both the speech card and the task card say so in de/en/fr/it.
  Same 3 s budget, outcomes, `correction` field and duration line (`cleanup 0 ms`, merged time and model as the correction's);
  `beforeCleanup` is the name-list text when the call changed it. `SpeechPostProcessGuard`: correction guard, or correction guard
  after removing filler words (`SpeechFillerWords` per language), or for German the cleanup guard; numbers and negations never change.
  Correction and merged call share `SpeechModelStep` (internal). `GET api/speech/settings` adds `postProcessMerged`.
  **Carry-over:** `LlmTaskModelCarryOver.SpeechCorrectionToPostProcessSql`, run once by the app in its own migration, renames the
  `speech-correction` row to `speech-postprocess` unless one exists (no choice lost, never overwrites, a later "none" stays).
  **BREAKING:** `SpeechTranscriptRefiner(...)` takes an `ISpeechPostProcessor` after the corrector (only for apps that construct it
  themselves; DI apps are unaffected). `SpeechSettingsSummary` gets an optional last parameter (additive). Log templates of the
  correction read "A {Step} ended: …" (rendered text unchanged).
- **O2.** The star stays; the models card says that the default model applies only to tasks without their own model and lists the
  declared falling-back tasks without a usable own model (from `GET api/llm/tasks`).
- **O3.** Groq (`groq`, `https://api.groq.com/openai/v1/`, disabled, no key) is the eighth preset and uses the catalogue's endpoint
  constant. Only new installations get the row (the seeder runs only on an empty provider table); existing ones add it from the
  catalogue. The Qwen Token Plan URL stays as PC 1 set it.
- **O4.** Providers and models cards: `kc-list-search` in the header (placeholder "Name eingeben" / "Enter name" / "Entrer le nom" /
  "Inserisci nome", magnifier button), filters the rows by name in the browser, beside the commands (discover = Klacks' "refresh").
  The discover command already uses the magnifier icon, so two magnifiers stand side by side on the providers card; the icon of the
  discover command was left as it is (not decided by O4).

### 8.15 Recovery restriction (2026-12-18)

Backlog `docs/backlog-pc1-2026-12-18.md` section (a2), rules from Auditus `46ed2599`; README section 11 "Recovery restriction".

- **Flag** `owner_session.recovery_restricted` (`boolean NOT NULL`, Auditus' column): set by the issuer at the recovery-code sign-in,
  never derived from `auth_method`, never cleared (a new authenticator keeps it; tested at the repository level). A restricted sign-in pushes out only restricted
  sessions and is refused when too few are active.
- **Gate, fail closed:** every owner route of the library (preferences, speech, LLM, MCP, session) carries
  `RequireUnrestrictedOwnerSession`; only routes marked `AllowRecoveryRestrictedSession` let a restricted session through (reads, display
  preferences, speech work, additive LLM routes, step-up). Refusal 403 + `X-Kc-Restricted: recovery`, no body,
  before the freshness check. `RecoveryRestrictionRouteGuardTests` holds the exact allow-list; `KcRecoveryRestriction.Ungated` serves app
  guard tests.
- **Fail safe (follow-up 2026-12-18):** Auditus' 48-hour announce gate (`pending_security_change`, cancel, reminders, alerts) is not
  ported. A first build allowed the authenticator set-up at once; that let a stranger with password and one recovery code set up a new
  authenticator and sign in again unrestricted within minutes. Now the set-up (`POST api/session/totp/enrolment`, `POST api/session/totp`)
  is refused like the password change, removing the authenticator and new recovery codes. Way out: sign in with password and
  authenticator code; with the authenticator lost, the server operator's owner reset.
- **Open owner decision:** (1) block permanently (today's rule), (2) keep the owner's sessions on a restricted confirmation (does **not**
  close the hole), (3) Auditus' waiting period with announcement and cancel.
- **UI:** one place in core: `statusOf` → `HttpStatus.RECOVERY_RESTRICTED`, `errorKeyFor` → `errors.recovery-restricted` (de/en/fr/it) in
  every library card; `KC_ERROR_HANDLED_BY_APP` still wins; `authFailure` gives the same key, never the step-up; `isRecoveryRestricted` in core.
- **BREAKING:** `ValidatedOwnerSession` gets `RecoveryRestricted`; apps add a migration for the column.

### 8.16 Devices as built (2026-12-18)

Backlog item (c), plan `docs/superpowers/plans/2026-12-18-device-pairing.md` (approved by PC 1: Q1 without the TV-style device-code
flow, Q2-Q10 as recommended, additions A1-A3); README section 12. Commits `bf3a963` (task 1) to `3857d4e` (task 9).

- **Area** `CogiArtCommonAreas.Devices = 16`, needs Auth. Tables `paired_device` (token hash `character(64)`, unique; owner, name,
  label, os, arch, scope, display suffix, created, last used, revoked, `last_seen_ip`, `origin`) and `device_event` (A1).
- **Shared with MCP (task 1):** bearer token generator, client address key and failure brake moved to `Core/Tokens`; the MCP brake log
  template now starts with `{Area}` (MCP behaviour unchanged).
- **Pairing:** code in memory (HMAC under a per-process key), one per owner, bound to the creating session (checked in the add
  transaction under the `paired_device` lock), every wrong try counts on every waiting code, burnt after `MaxPairingFailures`;
  per-address brake `pair:ip:` (5 per 15 min, persistent, cleared on success).
- **Tokens:** scheme `CogiArtCommonDevice`, `RequireDevice(scope)`, `KcDeviceCallerReader`, origin rule `RefuseAny`/`AllowList` with
  the device bound to its pairing origin; last use written at most every 300 s (A2) together with `last_seen_ip` (A3).
- **Recovery restriction:** reads allowed; code create/cancel, rename and revoke refused; a new code also needs a fresh sign-in.
- **Lifecycle:** password change and authenticator set-up/removal revoke every device (one `RevokedWithSessions` row each); the owner
  reset deletes devices, not the audit.
- **UI:** `@cogiart/common/devices` with `kc-device-card` and `kc-pairing-dialog`; required app keys `devices.app.client-name`,
  `devices.app.scope-explanation`.

**Deviations from the plan:**

- Check constraints are `ck_paired_device_os`, `ck_paired_device_arch` (the known platform words) and `ck_paired_device_scope`
  (plan: `ck_paired_device_scope_not_blank`); the planned `ck_paired_device_revoked_after_created` was dropped (both times come from
  the same clock in the service).
- Code lifetime range is 1-30 minutes (plan: 2-30).
- New beyond the plan: `EventRetentionDays` (180), the column `display_suffix`, the event kinds `SelfRevoked`, `RevokedWithSessions`,
  `CodeBurnt` next to `Paired`/`Renamed`/`Revoked`, and the public code state `Reserved` (a right try is being written).
- The pairing UI is an inline panel inside the card, not a modal (the card's own confirm dialog stays the only modal).
- The audit route `GET api/devices/events` has its UI `kc-device-events-card` (2026-12-18); it answers the address only as `Same`/`Other` against the device's last address, never the stored HMAC.

**BREAKING:** `IOwnerSessionRepository.IsActiveAsync`; `CogiArtCommonModelCheck.Mismatches` got the optional parameter
`devicesEnabled` (source-compatible); password change and authenticator set-up/removal revoke devices; `RequireFreshOwnerSignIn`
adds `KcFreshSignInMetadata`; MCP brake log template (task 1).

**Not verified:** a real client (Tauri shell, extension) and its deep link; the pair route in the server mode behind a real proxy;
several API instances (code store and brake are per process). The known edge "a code made by the session that then changes the
password still pairs" is closed by the review fix D1 below.

### 8.17 Hosting gaps G1–G3 (2026-12-18)

Backlog item (g) (`docs/backlog-pc1-2026-12-18.md`), reported by Auditus `d452864f` (`docs/klacks-divergences.md`, "Library gaps").
README section 10. Tests in `CogiArt.Common.Api.Tests/Hosting/HostingGapsTests.cs`.

- **G1 `ExplicitOwnOriginsOnly`** (local mode, default off = unchanged): the Origin rule no longer takes a same-port origin under a
  local host name as the API's own; only `AllowedCookieOrigins` and Tauri (when opted in) write with the app's cookies. For a company
  server behind a TLS proxy, where the library sees `http://<public name>` and `http://localhost` on port 80. Without a cookie-allowed
  origin the start logs a warning (`ExplicitOwnOriginsWithoutCookieOriginWarning`; PC 1 decision 2026-12-18: a warning, not a refusal,
  so a bearer-only app can use the switch). The server mode ignores G1-G3 (pinned).
- **G2 `OmitLoopbackHosts`** (local mode with `AllowLanAccess`, default off = unchanged): the local hosts are `LanHosts` alone, so the
  host filter refuses `localhost`/`127.0.0.1`/`[::1]` (400) and their origins are not own any more. Start refused without LAN access
  or a valid LAN host (`OmitLoopbackHostsProblem`; an empty list would be refilled by the framework from `AllowedHosts`). The resolved
  check refuses a list widened again (loopback name, `*`, another host) or emptied, and accepts one narrowed to the public host. README
  setup row (f) = G1 + G2, pinned by `LocalModeTests.Setup_f_*`.
- **G3 loopback origins only from loopback** (local mode with `AllowLanAccess`): a same-port origin under `localhost`, `127.0.0.1` or
  `[::1]` is own only when `Connection.RemoteIpAddress` is loopback (IPv4-mapped counts; no address, e.g. a Unix socket, does not).
  Chosen over "drop the loopback origins in the LAN mode", which would refuse the owner at the LAN-mode PC and could only be reopened
  for every LAN client. Without LAN access unchanged. Limits: a proxy on the same machine makes every client loopback (use G1); the
  host switch `ForwardedHeaders_Enabled` would let any caller claim loopback, so with `AllowLanAccess` the start now refuses it
  (`LanForwardedHeadersProblem`, PC 1 decision 2026-12-18; the text names the fix: `ExplicitOwnOriginsOnly` or the server mode).
  **BREAKING:** old: local mode + `AllowLanAccess` started with `ForwardedHeaders_Enabled` → new: start refused. Auditus at `5fa5a28a`
  sets that switch nowhere (appsettings, compose templates, Dockerfile, systemd units, install scripts, docs grepped).
  **BREAKING:** old: with `AllowLanAccess` a same-port loopback origin passed from any connection → new: 403 unless the connection is
  loopback.

**Not verified:** a real TLS proxy (Caddy/nginx) and a real LAN device in front of G1–G3 (TestServer only); Auditus not built against
these commits.

**Review fixes (2026-12-18, security review of the device pairing, no critical/high; decisions by PC 1):**

- **M1 pairing DoS:** the code budget is now 50 wrong tries (`MaxPairingFailures`, 1-100; was 5, which let five tries burn every
  waiting code), and after a wrong try every try from any address is refused for `GlobalPairingFailureIntervalMilliseconds` (1000)
  before any code counts (429 + `Retry-After`); the address brake `pair:ip:` stays. Guess chance per code about 50 / 2^40. A pair
  request without a client address is refused (400 `AddressUnknown`) instead of filling one shared bucket; the server mode needs the
  proxy's forwarded client address (README 12, no start check: the library cannot see what the proxy sends). Commit `dd06fde`.
- **M2:** one try/finally from the reservation to the end: released unless completed or discarded, completed only after the device row
  is committed, never released after the commit; burnt-code audit and brake clearing are best effort (logged). Commit `9029331`.
- **D1:** password change, authenticator set-up/confirm/removal and the owner reset end every open pairing code at the same moment as
  the devices (`IPairingCodeRevoker`, an optional constructor parameter of the Auth repositories, registered only with Devices on; one
  `CodeBurnt` row per ended code). A pairing whose code is ended while its device row is written hands out no token and revokes that
  device. Commit `2f39efa`.
- **D2:** leaving the settings page with a waiting code cancels it (best effort, no message). Commit `f8a333f`.
- **L1:** the audit address is an HMAC-SHA256 under a random key in the new table `device_audit_key`, protected by the app's Data
  Protection (purpose `CogiArt.Common.Devices.AuditAddress.v1`); an unreadable key is replaced. The last address stays in clear on
  `paired_device` for the owner's card. **Audit gap:** `CodeCreated` and `CodeCancelled` rows (never the code). Commit `802845e`.
- **L2:** `MaxLifetimeDays` defaults to 365 (BREAKING); "sign out all other sessions" does not revoke devices (tested, documented).
  Commit `5c03d71`.
- **Docs only:** L3 custom-scheme squatting and the code on a shared machine's command line (recommend typing the code), L4 address
  brake behind NAT (accepted like MCP), D3 several instances need sticky routing, D4 CSRF/Origin on the owner routes is the app's duty
  via the configure callback.
- **Still open:** a sustained flood blocks pairing while it lasts and burns a waiting code after about 50 s (accepted trade-off of the
  decided numbers); no real client and no server mode behind a real proxy run.

### 8.18 Outbound cookies and body deadlines (2026-12-18)

Side finding of the MCP client spike (`docs/proposals/2026-12-18-third-app-master-agent.md`, "Spike 2026-12-18"). README section 6
("Outbound cookies and body deadlines").

- **Cookies:** the library's six named clients (`llm`, `llm-sync`, `llm-discovery`, `cloud-stt` through `LlmHttpClientSetup`;
  `local-stt`, `local-cleanup`) had `SocketsHttpHandler`s without `UseCookies = false`, so the default cookie store kept a
  provider's `Set-Cookie` and sent it back on the next request of the same cached handler (proved red on all six by
  `OutboundCookieTests`). All six now set `UseCookies = false` next to `AllowAutoRedirect = false` and `UseProxy = false`.
  Guards: `OutboundPrimaryHandlerGuardTests` (registered names read from the registrations and pinned; each primary handler checked;
  only the three setup files may call `AddHttpClient(` and each must switch cookies and redirects off). Not the library's to switch:
  an app's own primary handler from `ILlmHttpClientCustomizer` and the client of an app's `ICloudSpeechProviderSource` (README sample
  and demo now show `UseCookies = false`).
- **Body deadlines:** every call site that reads an answer was checked. Covered before: local speech (health without body,
  transcription, model list, installation without body), voice (synthesis, models check), cloud recognition, provider probe (no body),
  model list and model test of the sync client (linked `CancelAfter` into the read), the plain model calls and provider model lists
  (`ResponseContentRead` under `HttpClient.Timeout`), the cleanup completion (the caller's budget from `SpeechCleaner`; the shared
  speech-step limit is unchanged). **Gap:** the two streaming paths (`BaseHttpLlmProviderClient.PostStreamAsync` for the
  OpenAI-compatible family, Gemini, Mistral and DeepSeek; Anthropic's `ProcessStreamAsync`) read with `ResponseHeadersRead` and only
  the caller's token, so a provider that stalled after its headers (success or error body) held the call forever. Now
  `LlmStreamDeadline` is an **idle** limit: the caller's token linked with `CancelAfter(client.Timeout)`, running over the send and
  the error body and started again after the headers and after every line, so only a stall ends the call; no total cap beyond the
  caller's token (correction of the first version, which cut every stream after 5 minutes as a whole; no better-suited library
  constant existed, so the limit stays the client's `Timeout`). A deadline ends as a failed stream (`ProviderStreamReader`: `Failed`,
  not `Cancelled`, not transient; tested), a caller's cancel still ends as cancelled. Tests: `ResponseBodyDeadlineTests` (red first
  for the four stalled-stream cases and for the two healthy streams longer than the idle limit, OpenAI-compatible and Anthropic; the
  stall after some lines as a provider error, the plain call and the caller cancel as characterization), `SpeechBodyDeadlineTests`
  (characterization).
- **BREAKING:** a streamed model call that sends nothing for the idle limit (the client's `Timeout`, 5 minutes on `llm`) now ends as a
  provider error; before, it hung. An app that sets an infinite `Timeout` keeps only its own token. No library code read or set a cookie (grepped `Llm`, `LlmSpeech`, `Speech`), so no
  library provider relied on one; a provider behind a cookie-based load balancer or session (sticky routing) loses that affinity.

### 8.19 McpClient as built (2026-12-18)

Plan `docs/superpowers/plans/2026-12-18-mcp-client-area.md` (approved by PC 1 with additions A-D), README section 13. The app becomes
an MCP client of other apps' MCP servers on the same computer (proposal section 2, owner decisions 4a). Built in 14 tasks, one commit
each (plus one follow-up commit for task 9).

- **Area switch** `CogiArtCommonAreas.McpClient = 32`, needs Auth, own `SecretPurpose` (not the LLM or Auth one), https hosts listed
  explicitly; options with ranges (README table); `MaxToolCallsPerRun` default 10 (addition B). Tables `mcp_client_connection`,
  `mcp_client_tool`, `mcp_client_call` (audit, with `owner_id`), `mcp_client_audit_key`; the model check runs both ways.
- **Addresses:** http loopback only, https only listed hosts, the app's own addresses refused; the connect rule re-checks every resolved
  address at connect (DNS rebinding). No redirects, proxy or cookies; one named client `CogiArtCommon.McpClient.Remote` (joined
  `OutboundPrimaryHandlerGuardTests`, `OutboundCookieTests` and `OutboundHttpGuardTests`), `ResponseSizeCapHandler` outermost, no
  client timeout, its own total deadline per operation (body included; the stall regression test of addition C runs a real
  `tools/call` that stalls after its headers and ends at `CallDeadlineSeconds`), process-wide slots.
- **Tokens:** Data Protection at rest, only the last four characters shown (addition D); a new address needs a new token and forgets
  every acceptance; an unreadable token is the status `TokenUnreadable`; the owner reset deletes connections, the audit stays.
- **Tools:** fingerprint over the canonical JSON of name, title, description, schemas and all hints (null differs from false); new
  and changed tools off until accepted; acceptance only of the fingerprint the owner saw (409); `Allowed` only for read-only, not
  destructive tools; the catalogue serves the accepted snapshot; a different server name switches all tools off and the card shows
  the seen name next to the accepted one (addition A, port squatting documented as a residual).
- **Service API** `IKcMcpClientService` (catalogue, `BeginRun`, `FindRun`) and `McpClientRun` (call, confirm, decline) with budget,
  repeated-write refusal, secret scan, the untrusted frame (`source`, `isError`, `truncated`, cleaned text and structured content,
  non-text blocks omitted), one HMAC audit row per end, an audit sweep. Runs live in memory (one instance).
- **Owner routes** under `api/mcp-client/` (recovery gate first, fresh sign-in for add, address and token); **UI entry**
  `@cogiart/common/mcp-client` with the connections card and the audit card; required app keys `mcp-client.app.data-flow`,
  `mcp-client.app.intro`.
- **Demo:** a separate peer MCP server on its own loopback port (Q14), `scripts/demo-mcp-client-check.ps1`.
- **Deviations from the plan text** are listed in the plan's "Build decisions" (JsonNode arguments, `Declined`/`TokenUnreadable`
  outcomes, extra state fields, owner on audit rows, catalogue stores drift one after the other, one repository).
- **BREAKING:** `CogiArtCommonModelCheck.Mismatches` has a new optional parameter (`mcpClientEnabled`); the owner reset now also deletes
  the McpClient connections when the tables are in the model.
- **Not verified:** no real other app (Auditus, Dictor) connected; no stateful MCP server (session id); a real reverse proxy and
  several API instances not run; the app's orchestration loop (S2) and its prompt about the frame are not built.
- **Q1 token scopes (2026-12-18, approved by PC 1):** the MCP server area reports the scopes of the signing-in token as the
  capability `cogiart-common/token-scope` = `{"scopes": [...]}` (per request via `ConfigureSessionOptions`; a list, 0 or 1 entry today);
  the McpClient stores it in `scopes_seen` at test and refresh and the card shows "Permissions of this token: …"; missing or malformed
  is "not reported". Information only, never an authorisation decision on the client. Deviation from the plan's `_meta` on
  initialize: SDK 2.4.0 offers no clean way to set or read it (only a raw outgoing message filter on the server and a raw HTTP reader
  on the client), and the 2.4.0 client may use `server/discover` instead of `initialize`; capabilities work for both.
