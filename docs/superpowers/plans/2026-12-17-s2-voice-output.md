# CogiArt.Common S2 Voice Output Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Voice output as part of the speech area with Auditus parity: speaking text through the local Klacks.Stt (`POST api/speech/synthesize`),
voice status (`GET api/speech/voice`), voice choice and the "spoken replies" switch, text sanitizer and preparer, the voice settings card,
a root-scoped headless `SpeechOutputController` (answer stream, one-shot reads, sample, stop, mute state, speaker-button behaviour),
recording stops playback, and speech interruption (barge-in). Library services for the app's assistant skills `SetReplyVoice` and
`SetSpokenReplies`. The demo proves it on PC 2 with a fake voice, without any key or outside call.

**Architecture:** Copy (never move) Auditus' voice code from the read-only clone `C:\ReadOnly\CogiArt.Auditus` (`3e584f76`), the way S1
did. Mediator handlers become plain services. Everything tied to Auditus' pseudonymisation (the spoken-token filter of the API, the
token prefixes of the UI sentence splitter) goes behind ports with neutral defaults; Auditus' own AssistantTurnService, greeting,
explanation and message speakers become calls of one generic controller API. Routes, JSON, storage keys and i18n keys stay Auditus'.
No change to the `speech_setting` table (S1 already maps `spoken_replies` and `reply_voice`, and `PUT api/speech/settings` already
writes them). New compared with Auditus: one duration log line per synthesis (numbers and ids only).

**Tech Stack:** as S1 (`docs/superpowers/plans/2026-12-17-s1-speech-recognition.md`): .NET 10, EF Core 10.0.15, Npgsql 10.0.3,
NUnit/NSubstitute/Shouldly, the copied `ManualTimeProvider`; Angular ^22.3, @ngx-translate/core ^15, Vitest, FontAwesome as in S1.
No new package.

**Spec:** `docs/interfaces-proposal-2026-12-17.md` section 8 (8.1 speech parity including voice, 8.2 latency, 8.4 S1 as built) and
README section 6. Klacks.Stt `main` = `9eb30064` (TTS contract read from `Klacks.Stt/Presentation/SpeechEndpoints.cs`,
`Application/SpeechRequest.cs`, `SpeechService.cs`, `TtsConstants.cs`, `SpeechGate.cs`).

## Global Constraints

- Everything of S1's Global Constraints applies unchanged (header line, English summary doc comment, one top-level type per file, no
  magic strings/numbers, no "Auditus"/"Dictor" (the names `ProductNameGuardTests` checks; Task 1 adds "Dodi" and "Klacksy" to its list and to the UI `product-name.guard.spec.ts`) in `CogiArt.Common.Api/` or `CogiArt.Common.Ui/src/` outside specs/testing,
  styles only from global tokens, every endpoint carries a `KcEndpointKind`, optional ports leave nothing broken when absent, test DB
  `cogiart_common_test`, demo DB `cogiart_common_demo`). Copied doc comments that name Auditus are reworded ("the app").
- Push only `main`, no tags. Never write to `C:\ReadOnly\CogiArt.Auditus`, CogiArt.Dictor, Klacks.Stt or the super-repo.
- **No migration.** `speech_setting` is unchanged; the demo's `dotnet ef migrations has-pending-model-changes` must report none.
- Routes identical to Auditus: `POST api/speech/synthesize` (JSON `{ "text", "language" }`, answer `audio/wav`, 204 when nothing is
  speakable), `GET api/speech/voice` (`{ ready, reason, spokenReplies, replyVoice, models }`). Failures exactly like the transcription:
  409 `{kind}` for NotConfigured/VoiceNotInstalled/ModelsInstalling/ModelsInstallRetrying, 429 + `Retry-After` for Busy, 502 otherwise;
  415 for a content type other than `application/json`, 413 over 4096 bytes, 400 with key `$` for broken JSON, keys `Text`/`Language`
  for the field rules, `Text` with `"The field Text is too long once it is prepared for the voice."` when the prepared text exceeds 800.
- **Shared Klacks.Stt:** the library sends per request only `input`, `voice`, `language` to `v1/audio/speech` (Klacks.Stt `SpeechRequest`
  also knows `speed`, optional, default 1.0; Auditus never sends it, so the library does not either). There is no model field and no
  default endpoint on that route, so a synthesis can change nothing global on a shared server. The voice check only reads `v1/models`.
- **Outbound HTTP** only in classes whose names end in `SttClient`, `SpeechProviderClient`, `CleanupClient` or `TtsClient` (Dictor's guard
  allow-lists these four suffixes). S2 adds exactly one: `LocalTtsClient` (synthesis and the voice check), on the existing named client
  `local-stt` with `LocalSttApiKeyHandler` (no redirect, no proxy, no own timeout, no own log lines). The library never blocks or
  assumes anything about private, LAN or loopback addresses.
- **Latency:** Auditus' limits are kept: synthesis 45 s (`SpeechSynthesisRules.SynthesizeTimeoutSeconds`), voice check 5 s
  (`SpeechRules.ModelsTimeoutSeconds`). The voice status refreshes `SpeechModelInventory` (cached 30 s) but a synthesis never asks
  anything before it calls the voice (no extra round trip).
- **Logs:** never the text, the audio, the address, the key or the service's words. One Information line per synthesis:
  `"Speech synthesis: {SynthesizeMs} ms, prepared {PreparedChars} chars, audio {AudioSeconds} s, outcome {Outcome}, voice {VoiceId}, model {ModelId}"`.
- **Persona stays in the app:** no persona name, no assistant wording in library texts; texts that name the app, its start script or
  where its voice runs are required app keys (Task 5). The assistant skills stay in the app and call `SpeechVoiceSettingsService`.
- Consumers: Auditus (must behave identically after integration) and Dictor (de/en, no pseudonymisation, Tauri/WebView2: playback uses
  the Web Audio API, never an `<audio>` element with a blob address, because of the page's Content-Security-Policy).

## Review Focus

1. **Shared Klacks.Stt is busy** (its speech gate: 2 running, 4 queued, then 429 for every app on the server): the synthesis answers 429
   with `Retry-After` and `{kind:"Busy"}`, the controller stops, shows `speech.voice-error.busy` and never retries by itself. Tests in Tasks 1, 2, 4.
2. **Recording starts while the voice speaks** (mic button, hold-to-talk, barge-in): playback and the pending synthesis stop before the
   capture opens, with no app configuration; a late synthesis answer is dropped. Tests in Tasks 4 and 6.
3. **Voice model not on the server, or the server not running:** the card says "not installed" / "not running" (or "models are being
   installed" while S1's inventory has not seen the recognition model), the sample button is disabled, a question with spoken replies
   on stays text with a calm hint. Tests in Tasks 2, 4, 5.
4. **Text the voice must not read literally:** markdown, code fences, tables, links, format characters, and (with the app's filter)
   pseudonym tokens, also split across two streamed pieces; nothing speakable left → 204 and nothing sent to Klacks.Stt. Tests in Tasks 1, 3.
5. **Secrets and text in logs:** no log line of any synthesis outcome or voice check contains the text, the audio, the address, the key
   or the service's words; the duration line has the six placeholders only. Tests in Task 2 (`SpeechLogLeakTests`).

---

## File structure

API (`CogiArt.Common.Api/`, namespaces follow folders):

- `Speech/Synthesis/`: `SpeechSynthesisRules.cs`, `SpeechSynthesisInput.cs`, `SpeechSynthesisResult.cs`, `TtsTextSanitizer.cs`,
  `ISpokenTextFilter.cs`, `NoSpokenTextFilter.cs`, `SpokenTextPreparer.cs`, `ILocalTtsClient.cs`, `LocalTtsClient.cs`,
  `LocalTtsContract.cs`, `SpeechSynthesisService.cs`, `SpeechSynthesisDurationLog.cs`.
- `Speech/Voice/`: `VoiceStatus.cs`, `VoiceStatusService.cs`, `SpeechVoiceSettingsService.cs`.
- Modify: `Speech/SpeechRoutes.cs` (+ `Synthesize`, `Voice`), `Speech/SpeechEndpoints.cs`, `Speech/Settings/SpeechErrorTexts.cs`
  (+ `TextKey = "Text"`, `TextTooLong`), `Speech/SpeechServiceCollectionExtensions.cs`.

UI (`CogiArt.Common.Ui/src/speech/`):

- `shared/`: `voice-status.interface.ts`, `voice-settings-update.interface.ts`, `synthesis-failure.type.ts`, `synthesis-failure.helper.ts`,
  `voice-status-text.helper.ts`, `speech-voices.constants.ts` (voice options, `VoiceStatusKeys`, `SpeechVoiceErrorKeys`, `SAMPLE_TEXT_KEY`),
  `speech-output.constants.ts` (Auditus `AssistantSpeech` sentence/gap/resume values + `SENTENCE_END_CHARACTERS`, `SENTENCE_CLOSING_CHARACTERS`),
  `speech-sentence-splitter.helper.ts`, `sentence-split.interface.ts`, `speech-answer-event.type.ts`, `speech-read-options.interface.ts`,
  `barge-in-value.type.ts`; `data-speech.service.ts` and `speech-routes.constants.ts` gain the two routes.
- `media/speech-playback-queue.service.ts` (copy).
- `output/speech-output.controller.ts`.
- `voice/speech-voice-page.service.ts`, `voice/speech-voice-card.component.{ts,html,scss}`, `voice/speech-voice-icons.constants.ts`.
- Modify: `input/speech-input.controller.ts` (stop the voice before recording; barge-in), `settings/speech-input-preferences.service.ts`
  (+ barge-in), `shared/speech-input-preferences.helper.ts`, `shared/voice-activity.helper.ts` (+ `bargeInConfirmed`),
  `shared/speech-input.constants.ts` (+ barge-in values of `VoiceActivity`, `LISTEN_LINGER_MS`), `shared/speech-storage-keys.constants.ts`
  (+ `BARGE_IN: 'barge-in'`), `required-app-keys.constants.ts`, `i18n/{de,en,fr,it}.json`, `index.ts`.
- Core: `core/kc-storage-key.type.ts` (+ `'barge-in'`), `core/kc-tokens.ts` + `cogiart-common-config.interface.ts` + `provide-cogiart-common.ts`
  (+ optional `spokenTokenPrefixes` → `KC_SPOKEN_TOKEN_PREFIXES: InjectionToken<readonly string[]>`, default `[]`).

---

### Task 1: API text preparation and the local voice client

**Files:**
- Create: `Speech/Synthesis/SpeechSynthesisRules.cs`, `SpeechSynthesisInput.cs`, `SpeechSynthesisResult.cs`, `TtsTextSanitizer.cs`,
  `ISpokenTextFilter.cs`, `NoSpokenTextFilter.cs`, `SpokenTextPreparer.cs`, `ILocalTtsClient.cs`, `LocalTtsClient.cs`, `LocalTtsContract.cs`.
- Modify: `Speech/SpeechServiceCollectionExtensions.cs` (`TryAddScoped<ISpokenTextFilter, NoSpokenTextFilter>`,
  `AddScoped<SpokenTextPreparer>` (scoped like S1's ports, so an app may register a scoped filter), `AddScoped<ILocalTtsClient, LocalTtsClient>`).
- Test: `CogiArt.Common.Api.Tests/Speech/TtsTextSanitizerTests.cs`, `Speech/SpokenTextPreparerTests.cs`, `Speech/LocalTtsClientTests.cs`,
  `Architecture/OutboundHttpGuardTests.cs`, `Testing/FakeSpokenTextFilter.cs`.

**Interfaces:**
- Consumes (S1): `LocalSttContract.HttpClientName`, `ModelsRoute`, `DataProperty`, `IdProperty`; `LocalSpeechModelList.TryReadIds`;
  `CappedContentReader`; `WavHeaderRule.IsPcmMono16Bit`; `SpeechRules.LanguagePattern`, `MaxRetryAfterSeconds`, `ModelsTimeoutSeconds`,
  `MaxModelsAnswerBytes`; `TextSanitizer.RemoveFormatCharacters`; `SpeechModelIds.Voice`; `SpeechFailureKind` (already has `VoiceNotInstalled`).
- Produces:
  - `SpeechSynthesisRules`: `MaxTextChars = 400`, `MaxPreparedChars = 800`, `MaxBodyBytes = 4 * 1024`, `MaxAudioBytes = 4 * 1024 * 1024`,
    `SynthesizeTimeoutSeconds = 45`. (Auditus' `ModelsTimeoutSeconds`/`MaxModelsAnswerBytes` are S1's `SpeechRules` values; its
    `WithheldWord` dictionary stays in the app with the token filter.)
  - `SpeechSynthesisInput { [Required, MaxLength(400)] string Text; [Required, RegularExpression(SpeechRules.LanguagePattern)] string Language }`.
  - `SpeechSynthesisResult(byte[]? Wav, SpeechFailureKind? Failure, int? RetryAfterSeconds, bool TextTooLong = false)` with `Synthesized`,
    `Failed`, `NothingToSpeak`, `TooLong` and the Auditus `ToString` (no audio).
  - `ISpokenTextFilter { string Filter(string text, string language); }` — default `NoSpokenTextFilter` returns the text unchanged. Auditus
    registers an adapter: `SpokenTokenFilter.Replace(text, SpeechSynthesisRules.WithheldWord.GetValueOrDefault(language, WithheldWord["en"]))`.
  - `SpokenTextPreparer(ISpokenTextFilter filter)`: `string? Prepare(string raw, string language)` = Auditus' order: `TtsTextSanitizer.Sanitize`
    → stray-marker regex `[*`]+|__+|^[ \t]*#+[ \t]*` (multiline) → `filter.Filter` → `RemoveFormatCharacters` + trim → `filter.Filter` + trim
    (the filter is the very last step) → null when empty.
  - `ILocalTtsClient` (Auditus copy): `Task<SpeechSynthesisResult> SynthesizeAsync(string serviceUrl, string text, string voice, string language, CancellationToken)`,
    `Task<SpeechFailureKind?> CheckVoiceInstalledAsync(string serviceUrl, CancellationToken)`.
  - `LocalTtsContract` (internal): `SpeechRoute = "v1/audio/speech"`, `InputField = "input"`, `VoiceField = "voice"`, `LanguageField = "language"`,
    `ModelId = SpeechModelIds.Voice`, `ModelNotInstalledCode = "model_not_installed"`, `ErrorProperty = "error"`, `CodeProperty = "code"`,
    `MaxErrorBodyBytes = 1024`. Models route and members come from `LocalSttContract` (no duplicate constants).
  - `LocalTtsClient` behaviour = Auditus: 429 → Busy (+ Retry-After, clamped), 503 with `model_not_installed` → VoiceNotInstalled, other
    error status (also a redirect) → Refused, success that is no PCM mono 16-bit WAV or over 4 MiB → BadAnswer, no answer → Unreachable;
    caller cancellation passes through; log lines name only the kind or the exception type.

- [x] **Step 1: Write the failing tests:** port Auditus `TtsTextSanitizerTests` (12), `SpokenTextPreparerTests` (22; the token cases run
  against `FakeSpokenTextFilter` that replaces `NAME-0001` by `unknown`, the filter's own 91 `SpokenTokenFilterTests` stay in Auditus),
  `LocalTtsClientTests` (38, on S1's `FuncHttpMessageHandler`/`ManualTimeProvider`). New:
  - `Without_an_app_filter_the_preparer_keeps_a_token_like_word` (`"NAME-0001 kommt."` → `"NAME-0001 kommt."`).
  - `The_filter_runs_after_the_format_characters_are_removed` (fake filter records its inputs: the second input has no U+200B).
  - `The_request_carries_input_voice_and_language_and_no_model_or_speed` (body keys exactly `input`, `voice`, `language`).
  - `OutboundHttpGuardTests.Only_classes_with_an_allowed_client_suffix_send_http`: scans `CogiArt.Common.Api/**/*.cs` (without `obj/`) for
    the call-site pattern `IHttpClientFactory|HttpRequestMessage|new HttpClient|\.SendAsync\(` (service methods named `GetAsync` must not
    match); every hit is named `*SttClient.cs`, `*SpeechProviderClient.cs`, `*CleanupClient.cs` or `*TtsClient.cs`, with one allowed
    exception `LocalSttApiKeyHandler.cs` (a `DelegatingHandler` of the named client). Today's hits (checked at `c78036e`): `LocalSttClient`,
    `CloudSttClient`, `LocalCleanupClient`, `LocalSttApiKeyHandler`; after Task 1 also `LocalTtsClient`. Plus a bad sample
    (`FooService.cs` with `.SendAsync(`) that the rule flags.
  - `ProductNameGuardTests` and `product-name.guard.spec.ts` gain "Dodi" and "Klacksy" (persona and Klacks assistant names).
- [x] **Step 2: Run** `dotnet test CogiArt.Common.slnx --filter "FullyQualifiedName~Tts|FullyQualifiedName~Spoken|FullyQualifiedName~OutboundHttp"` → FAIL (types missing).
- [x] **Step 3: Implement** by copying the Auditus files named above; `SpokenTextPreparer` becomes a class with the injected filter instead of
  the static call of `SpokenTokenFilter`; `LocalTtsClient` reads the models with S1's `LocalSpeechModelList`.
- [x] **Step 4: Run** `dotnet test CogiArt.Common.slnx` → all PASS (S1 tests and guards included).
- [x] **Step 5: Commit** `git add CogiArt.Common.Api CogiArt.Common.Api.Tests` → `feat(api): text preparation and local voice client`, push.

### Task 2: Synthesize and voice routes, voice settings for skills, duration log

**Files:**
- Create: `Speech/Synthesis/SpeechSynthesisService.cs`, `Speech/Synthesis/SpeechSynthesisDurationLog.cs`, `Speech/Voice/VoiceStatus.cs`,
  `Speech/Voice/VoiceStatusService.cs`, `Speech/Voice/SpeechVoiceSettingsService.cs`.
- Modify: `SpeechRoutes.cs`, `SpeechEndpoints.cs`, `SpeechErrorTexts.cs`, `SpeechServiceCollectionExtensions.cs` (the three services scoped).
- Test: `Speech/SpeechSynthesisServiceTests.cs`, `Speech/VoiceStatusServiceTests.cs`, `Speech/SpeechVoiceSettingsServiceTests.cs`,
  `Api/SpeechSynthesizeEndpointTests.cs`, `Api/VoiceStatusEndpointTests.cs`, `Integration/SpeechSettingsRepositoryTests.cs` (+2),
  `Integration/SpeechWireTests.cs` (+3), `Api/SpeechLogLeakTests.cs` (+2); `Testing/FakeLocalSttService.cs` gains `POST v1/audio/speech`
  (fixed valid WAV, records the body) and the voice id in `v1/models`.

**Interfaces:**
- Consumes: Task 1; S1 `ISpeechSettingsRepository` (`FindAsync`, `SaveAsync`, `UpdateSpokenRepliesAsync`, `UpdateReplyVoiceAsync`),
  `LocalSpeechTarget`, `SpeechModelInstallStatus.Explain`, `SpeechModelInventory.RefreshAsync`, `SpeechVoiceIds`, `BoundedBodyReader`.
- Produces:
  - `SpeechRoutes.Synthesize = "api/speech/synthesize"`, `SpeechRoutes.Voice = "api/speech/voice"`; `MapCogiArtCommonSpeech` adds
    `POST synthesize` **Write** (request size limit 4096) and `GET voice` **Read**. Kinds list for all speech routes becomes
    `[Read, Write, Write, Read, Read, Write, Destructive, Destructive, Write, Read]` (S1 order + the two).
  - `SpeechSynthesisService.SynthesizeAsync(string text, string language, CancellationToken): Task<SpeechSynthesisResult>` = Auditus
    `SynthesizeSpeechCommandHandler` (engine not `LocalStt` → NotConfigured, nothing sent; prepared null → NothingToSpeak; prepared > 800 →
    TooLong; failure → `models.Explain(kind, SpeechModelIds.Voice)`), plus the duration line after the result is known.
  - `SpeechSynthesisDurationLog.Write(ILogger, TimeSpan synthesize, int preparedChars, double audioSeconds, string outcome, string voiceId)`:
    message as in Global Constraints, `Outcome` = `ok` | `nothing` | `too-long` | the failure kind; `ModelId` = `SpeechModelIds.Voice`;
    ms 0 and audio 0.0 when nothing was sent; audio seconds via `WavHeaderRule.DurationSeconds` (one decimal, invariant).
  - `VoiceStatus(bool Ready, SpeechFailureKind? Reason, bool SpokenReplies, string ReplyVoice, SpeechModelInstallState Models)` — JSON
    `{ ready, reason, spokenReplies, replyVoice, models }`, enums as strings.
  - `VoiceStatusService.GetAsync(CancellationToken): Task<VoiceStatus>` = Auditus `GetVoiceStatusQueryHandler`, plus
    `inventory.RefreshAsync` before the voice check (decision 4).
  - `SpeechVoiceSettingsService` (public, for the app's assistant skills; no route):
    `Task<string> SetReplyVoiceAsync(string replyVoice, CancellationToken)` — returns the effective voice **before** the change; a voice
    outside `SpeechVoiceIds.All` throws `ArgumentException` (`"The voice is not one of the offered voices."`) and writes nothing;
    `Task<bool> SetSpokenRepliesAsync(bool spokenReplies, CancellationToken)` — returns the effective switch before the change. Both change
    only their column; without a stored row they save the engine of `LocalSpeechTarget` and the one value (Auditus handlers).
  - Synthesize endpoint order (Auditus controller): content type JSON else 415 → `Content-Length` > 4096 → 413 → `BoundedBodyReader` (null → 413)
    → deserialize with `JsonSerializerDefaults.Web` (fail → 400 key `$`) → `Validator.TryValidateObject` (400 with `Text`/`Language`) →
    service → `TextTooLong` 400 key `Text` → failure status like transcribe → `Results.File(wav, "audio/wav")` or 204.

- [x] **Step 1: Write the failing tests:** port Auditus `SynthesizeSpeechCommandHandlerTests` (15), `GetVoiceStatusQueryHandlerTests` (12),
  `SpeechSynthesizeApiTests` (32), `VoiceStatusApiTests` (10), the four speech cases of `NarrowSettingCommandTests` (`Set_spoken_replies_never_changes_engine_or_voice`,
  `Set_voice_never_changes_engine_or_switch`, `Without_a_stored_row_only_the_engine_and_the_new_value_are_stored`, `Set_voice_refuses_a_voice_outside_the_list`),
  the two speech cases of `NarrowSettingWriteTests` (`The_speech_writes_keep_engine_and_the_other_value`, `The_speech_writes_without_a_row_write_nothing`),
  the three synthesis cases of `SpeechWireTests` (`The_only_outbound_request_goes_to_the_configured_address` — any host, no loopback rule;
  `The_outbound_body_holds_the_prepared_text_and_no_token` — with `FakeSpokenTextFilter` registered; `No_origin_cookie_or_guard_header_is_forwarded`),
  and the synthesis part of `SpeechLogLeakTests` (`No_outcome_leaks_the_text_the_service_words_or_the_address`,
  `The_input_the_command_and_the_result_never_print_the_text_or_the_audio`). New:
  - `Every_synthesis_logs_one_duration_line_with_numbers_and_ids_only` (ok, nothing, too-long, Busy: one line each, six placeholders,
    no text, no address).
  - `The_voice_status_refreshes_the_inventory_so_a_missing_voice_is_not_installed_rather_than_installing` (fake models list has the
    recognition model only → reason `VoiceNotInstalled`, models `Ready`).
  - `A_synthesis_never_refreshes_the_inventory` (models client called 0 times).
  - `The_speech_endpoints_report_their_kinds` extended to the ten routes.
  - `A_busy_voice_answers_429_with_retry_after_and_kind_busy`.
- [x] **Step 2: Run** `dotnet test CogiArt.Common.slnx --filter "FullyQualifiedName~Synthes|FullyQualifiedName~Voice|FullyQualifiedName~SpeechWire|FullyQualifiedName~LogLeak|FullyQualifiedName~SpeechSettingsRepository"` → FAIL.
- [x] **Step 3: Implement** by copying the Auditus handlers into the three services and the controller actions into `SpeechEndpoints`
  (minimal API, raw body, no form binding).
- [x] **Step 4: Run** `dotnet test CogiArt.Common.slnx` → all PASS.
- [x] **Step 5: Commit** `feat(api): synthesize and voice routes, voice settings service and synthesis duration log`, push.

### Task 3: UI data, models, helpers, sentence splitter and playback queue

**Files:**
- Create: the `shared/` voice files and `media/speech-playback-queue.service.ts` listed in File structure.
- Modify: `shared/data-speech.service.ts` (+ `synthesize`, `voiceStatus`), `shared/speech-routes.constants.ts` (+ `SYNTHESIZE: '/speech/synthesize'`,
  `VOICE: '/speech/voice'`), core token/config files for `KC_SPOKEN_TOKEN_PREFIXES`, `index.ts`.
- Test: Auditus specs `synthesis-failure.helper.spec.ts`, `voice-status-text.helper.spec.ts` (Auditus has the file but no case: write
  one per reason), `speech-sentence-splitter.helper.spec.ts`, `speech-playback-queue.service.spec.ts`, `data-speech.service.spec.ts`
  (synthesize/voice part), `core/provide-cogiart-common.spec.ts` (+1).

**Interfaces:**
- Consumes: S1 `DataSpeechService`, `KC_API_BASE`, `statusOf`, `HttpStatus`, `speechFailureKindOf`, `SpeechModelKeys`, `UiLanguage`.
- Produces:
  - `DataSpeechService.synthesize(text: string, language: UiLanguage): Observable<ArrayBuffer | null>` (POST JSON, `responseType: 'arraybuffer'`,
    `observe: 'response'`; 204 or empty → null), `voiceStatus(): Observable<VoiceStatus>`.
  - `VoiceStatus { ready; reason: string | null; spokenReplies; replyVoice; models: SpeechModelInstallStateName }`,
    `VoiceSettingsUpdate { spokenReplies?; replyVoice? }`.
  - `synthesisFailureOf(status: number, body: unknown): SynthesisFailureName | null`, `synthesisErrorKey(failure): string` (Auditus; body
    read as ArrayBuffer up to 1024 bytes, only `kind`); `voiceStatusTextKey(status: VoiceStatus | null): string`.
  - `SPEECH_VOICE_OPTIONS`, `DEFAULT_REPLY_VOICE = 'supertonic:F1'`, `VoiceStatusKeys`, `SpeechVoiceErrorKeys` (`speech.voice-error.*`), `SAMPLE_TEXT_KEY`.
  - `splitSentences(buffer: string, final: boolean, tokenPrefixes: readonly string[] = []): SentenceSplit` — Auditus' algorithm; the
    "no cut after a token prefix followed by digits" rule applies only when `tokenPrefixes` is not empty (regex built per prefix list, cached).
  - `SpeechPlaybackQueueService` (root, copy): `playing`, `pending`, `dropped`, `prime(): boolean`, `primeRunning(): Promise<boolean>`,
    `enqueue(wav: ArrayBuffer): Promise<void>`, `stop()`, `onIdle(handler)`.
  - `provideCogiArtCommon({ spokenTokenPrefixes?: readonly string[] })` → `KC_SPOKEN_TOKEN_PREFIXES` (Auditus passes
    `['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF']`).

- [x] **Step 1: Write the failing tests:** copy the Auditus specs above (splitter: the three token cases pass Auditus' prefixes as the third
  argument). New:
  - `splitter_without_prefixes_cuts_after_a_word_that_looks_like_a_prefix` (`"Die Nummer ist NAME. 0001 folgt jetzt hier."` → two pieces).
  - `voice_status_text_maps_every_reason` (ready, null, NotConfigured, VoiceNotInstalled, ModelsInstalling, ModelsInstallRetrying, Unreachable, Refused, BadAnswer).
  - `provideCogiArtCommon_gives_an_empty_prefix_list_by_default_and_the_app_list_when_given`.
- [x] **Step 2: Run** `cd CogiArt.Common.Ui && npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying; `ApiRoutes` → `KC_API_BASE` + `SpeechRoutes`; doc comments without the app name.
- [x] **Step 4: Run** `npx ng test --watch=false` and `npx ng lint` → PASS.
- [x] **Step 5: Commit** `feat(ui): voice data service, failure texts, sentence splitter and playback queue`, push.

### Task 4: SpeechOutputController, and recording stops the voice

**Files:**
- Create: `output/speech-output.controller.ts`, `shared/speech-answer-event.type.ts`, `shared/speech-read-options.interface.ts`.
- Modify: `input/speech-input.controller.ts` (`begin()`), `index.ts`, speech i18n (`speech.output.stop`, `speech.output.read`, `speech.output.read-stop`).
- Test: `output/speech-output.controller.spec.ts` (from Auditus `assistant-speech.service.spec.ts`, 40 cases, adapted to the API below),
  `input/speech-input.controller.spec.ts` (+2).

**Interfaces:**
- Consumes: Task 3 (`splitSentences(buffer, final, tokenPrefixes)`, `KC_SPOKEN_TOKEN_PREFIXES`, `SpeechPlaybackQueueService`,
  `DataSpeechService.synthesize`/`voiceStatus`, `synthesisFailureOf`/`synthesisErrorKey`); `LanguageService.language` (stop on change), `SpeechSettingsRevisionService.changed()`, `speechSaveErrorKey`,
  `speechModelInstallKey`, `WriteResult`.
- Produces: `@Injectable({ providedIn: 'root' }) SpeechOutputController` — **root**, so the voice card, the app's bar, its message
  speakers and its explanation extras share one voice:
  - Signals: `status: Signal<VoiceStatus | null>`, `refreshing`, `enabled` (= ready && spokenReplies), `muted` (= status !== null &&
    !spokenReplies), `speaking`, `answering` (speaking an answer stream, not a sample, not a read), `readingKey: Signal<string | null>`
    (key of the `read` text while it speaks), `failureKey: Signal<string | null>`.
  - `refresh(): void`; `stop(): void` (ends everything at once, drops a late answer).
  - Answer stream (Auditus' `AssistantAnswerEvent`): `type SpeechAnswerEvent = { kind: 'begin' } | { kind: 'text'; text: string } | { kind: 'end' } | { kind: 'cancel' }`;
    `prepare(): void` (synchronously in the click/key handler that sends; Auditus rule incl. the models-installing hint + refresh);
    `answer(event: SpeechAnswerEvent): void` (the app forwards its own events; Auditus: `turns.answerEvents.subscribe(e => output.answer(e))`).
  - One-shot reads: `read(key: string, text: string, options: SpeechReadOptions): void` (click-handler rule) and
    `readAutomatically(key: string, text: string): Promise<boolean>` (needs spoken replies, waits for a running context, gives up at once);
    `toggleRead(key, text, options): void` = stop when `readingKey() === key`, else `read` (the speaker-button behaviour);
    `SpeechReadOptions { needsSpokenReplies: boolean; endsWhenAnswerBegins: boolean }`. Auditus mapping: greeting `{true, false}` key
    `'greeting'`, explanation `{false, false}` key = explanation id, message speaker `{true, true}` key = message key.
  - `sample(text: string): void` (needs a ready voice only, not the switch).
  - Mute (decision 3): `setMuted(muted: boolean): Observable<WriteResult>` = GET settings → PUT `{ engine, spokenReplies: !muted }` →
    `refresh()` + `SpeechSettingsRevisionService.changed()`; refusal → `speechSaveErrorKey`, 401 → `sessionEnded`.
  - `SpeechInputController` gets a field `private readonly output = inject(SpeechOutputController)`; `begin()` calls `this.output.stop()`
    **before** `hooks?.beforeRecording()` (decision 2).
- i18n: `speech.output.stop` ("Computergenerierte Stimme: Vorlesen beenden"), `speech.output.read` ("Vorlesen"),
  `speech.output.read-stop` ("Vorlesen beenden") — the persona-free versions of Auditus' `assistant.speech.stop` / `assistant.message.play|stop`.

- [x] **Step 1: Write the failing tests:** port the 40 Auditus cases (greeting/explanation/message cases become `read` with the options
  above; `turns.answerEvents` becomes `answer()` calls). New:
  - `a_sample_in_the_card_stops_a_running_answer` (one controller instance; `answering()` false after `sample`).
  - `toggleRead_starts_then_stops_the_same_key_and_switches_to_another_key`.
  - `setMuted_repeats_the_stored_engine_and_refreshes_the_status`; `setMuted_maps_a_refusal_to_its_key_and_401_to_session_ended`.
  - `a_busy_voice_stops_and_shows_the_busy_text_without_retry` (one request only).
  - `a_late_synthesis_answer_after_stop_is_not_played`.
  - `with_app_prefixes_a_token_split_across_two_text_events_is_spoken_in_one_piece` (`KC_SPOKEN_TOKEN_PREFIXES = ['NAME']`, events
    `"Bitte ruf NAME-"`, `"0001 morgen an, danke dir sehr."` → one synthesize call with the whole sentence).
  - `controller_stops_the_voice_before_a_recording_without_any_app_hook` and `controller_runs_the_app_hook_after_stopping_the_voice` (input spec).
- [x] **Step 2: Run** `npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying `AssistantSpeechService`; the four Auditus modes (sampling, greeting, explanation, message) become
  `sampling` + `readingKey` + the two option flags; no dependency on any app service.
- [x] **Step 4: Run** `npx ng test --watch=false` and `npx ng lint` → PASS.
- [x] **Step 5: Commit** `feat(ui): headless speech output controller; recording stops the voice`, push.

### Task 5: Voice settings card

**Files:**
- Create: `voice/speech-voice-page.service.ts`, `voice/speech-voice-card.component.{ts,html,scss}`, `voice/speech-voice-icons.constants.ts`.
- Modify: speech i18n (`settings.speech.voice-*`, `speech.voice-error.*`), `required-app-keys.constants.ts`, `index.ts`.
- Test: Auditus `speech-voice-card.component.spec.ts` (14 minus the barge-in cases, which Task 6 adds), `speech-voice-page.service.spec.ts` (8),
  `required-app-keys.spec.ts`, guards (`speech-cards-no-address.guard.spec.ts` covers the new card).

**Interfaces:**
- Consumes: Task 4 (`SpeechOutputController`: `status`, `refreshing`, `speaking`, `failureKey`, `refresh`, `sample`, `stop`), S1
  `DataSpeechService.settings/updateSettings`, `LoadedResource`, `SpeechSettingsRevisionService`, `SpeechInputController` is **not** used
  (Auditus' page service refreshed the bar microphone; in the library the bar listens to `SpeechSettingsRevisionService` itself).
- Produces: `<kc-speech-voice-card>` (Auditus markup and classes; ids prefixed `kc-voice-`; explanation ids `kc-voice-privacy`,
  `kc-voice-replies-hint`; explain topic `'spoken-replies'`; success toast through `notifier.success?.('common.saved')`);
  `SpeechVoicePageService` (card-provided): `settings`, `settingsLoading`, `settingsErrorKey`, `voice`, `voiceLoading`, `speaking`,
  `failureKey`, `reload()`, `saveVoice(update: VoiceSettingsUpdate): Observable<WriteResult>`, `playSample(text)`, `stopSample()`; it stops
  the voice when the card is destroyed and calls `SpeechSettingsRevisionService.changed()` after a save that worked.
- Texts: every "Auditus" becomes `{{appName}}` (`settings.speech.voice-sample-text`, `speech.save-error.voice` already does).
  `SPEECH_REQUIRED_APP_KEYS` gains four keys that name where the app runs its voice, its start script or its installer:
  `settings.speech.voice-privacy`, `settings.speech.voice-replies-hint`, `settings.speech.voice-unreachable`,
  `speech.voice-error.voice-not-installed` (ten keys in total). The library files carry neutral fallbacks for none of them (as S1).

- [x] **Step 1: Write the failing tests:** copy the Auditus specs (without barge-in). New:
  - `card_disables_the_sample_until_the_voice_is_ready_and_shows_not_installed`.
  - `card_reverts_the_switch_and_shows_the_refusal_key_when_the_save_fails`.
  - `card_saves_without_toast_when_the_notifier_has_no_success`.
  - `missingAppKeys_lists_the_ten_speech_keys_for_an_empty_app_file`.
  - `the_sample_sentence_names_the_app_through_appName`.
- [x] **Step 2: Run** `npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying the card, page service and texts (de/en/fr/it); `ToastService` → `KC_NOTIFIER`, `app-explanation` → `kc-explanation`.
- [x] **Step 4: Run** `npx ng test --watch=false` and `npx ng lint` → PASS (product-name, style-token, i18n-catalogue, one-type-per-file guards).
- [x] **Step 5: Commit** `feat(ui): voice settings card`, push.

### Task 6: Speech interruption (barge-in)

**Files:**
- Modify: `settings/speech-input-preferences.service.ts` (+ `bargeIn`, `switchBargeIn`), `shared/speech-input-preferences.helper.ts`
  (+ `bargeInOf`, `bargeInValue`), `shared/barge-in-value.type.ts` (new), `shared/speech-input.constants.ts` (+ `BargeInSetting`,
  `VoiceActivity.BARGE_IN_THRESHOLD_FACTOR = 2.5`, `BARGE_IN_RELEASE_FACTOR = 1`, `BARGE_IN_MIN_SPEECH_MS = 400`, `PRE_ROLL_MS = 400`,
  `LISTEN_LINGER_MS = 500`; S1's `VoiceActivity` has none of these, checked by grep over `src/`), `shared/voice-activity.helper.ts` (+ `bargeInConfirmed`), `shared/speech-storage-keys.constants.ts`,
  `core/kc-storage-key.type.ts`, `input/speech-input.controller.ts` (listening: `listening` signal, `listen`, `stopListening`, `bargeIn`),
  `voice/speech-voice-card.component.{ts,html}` (the switch row, `bargeInDenied`), speech i18n (`settings.speech.barge-in*`).
- Test: Auditus barge-in/listening cases of `assistant-microphone.service.spec.ts` (the cases S1 left out) into `speech-input.controller.spec.ts`,
  the barge-in cases of `speech-voice-card.component.spec.ts` and `speech-input-preferences.service.spec.ts`, `voice-activity.helper.spec.ts`.

**Interfaces:**
- Consumes: `SpeechOutputController.answering` and `stop()` (Task 4), S1 `AudioCaptureService` (`rolling` start, `keepAll`, `session`, `release`).
- Produces: `SpeechInputPreferencesService.bargeIn: Signal<boolean>`, `switchBargeIn(on: boolean): Promise<boolean>` (asks for the
  microphone once; refused → stays off); storage key `${prefix}barge-in` (Auditus `auditus.barge-in`), values `on`/`off`, default off;
  `SpeechInputController.listening: Signal<boolean>`. Behaviour = Auditus: listens only while `bargeIn() && available() && answering()`,
  never asks for the microphone during a reply, rolling window `(PRE_ROLL_MS + BARGE_IN_MIN_SPEECH_MS) / 1000` s, threshold
  `ONSET_RMS × 2.5`, 400 ms of speech → `output.stop()` and a normal recording that keeps the pre-roll, closes 500 ms after the answer
  ended; a mute while only listening shows nothing; only answers count (not sample, not reads).

- [x] **Step 1: Write the failing tests:** copy the Auditus cases named above. New: `storage_key_with_prefix_auditus_dot_is_auditus_barge_in`
  and `barge_in_never_listens_during_a_read_or_a_sample`.
- [x] **Step 2: Run** `npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying the listening part of `AssistantMicrophoneService` into `SpeechInputController` (`this.speech` →
  the injected `SpeechOutputController`).
- [x] **Step 4: Run** `npx ng test --watch=false` and `npx ng lint` → PASS.
- [x] **Step 5: Commit** `feat(ui): speech interruption over spoken replies`, push.

### Task 7: Demo: fake voice, voice card, speak and stop in the demo bar; fresh clone

**Files:**
- Modify in `demo/CogiArt.Common.Demo.Api/`: `FakeStt/FakeSttEndpoints.cs` (`v1/models` also lists `supertonic-3-int8`; `POST v1/audio/speech`
  checks JSON with `input`, `voice` in the ten ids and `language`, answers a generated WAV: 16000 Hz, mono, 16-bit PCM, 1.8 s, 440 Hz sine
  at a quiet amplitude, built in `FakeStt/DemoWav.cs` (long enough for Playwright to click stop or record while it plays); `Demo:Speech:VoiceMode` = `ok` (default) | `busy` (429, `Retry-After: 5`) |
  `missing` (voice not listed, speech route 503 `{"error":{"code":"model_not_installed"}}`); refuses an `Origin` header like the rest).
- Modify in `demo/CogiArt.Common.Demo.Ui/`: settings page (+ `<kc-speech-voice-card id="demo-speech-voice-card">`), `speech-input-bar`
  (a "demo answer" button that plays the app role: in its click handler `prepare()`, then `answer({kind:'begin'})`, three `text` events
  with a fixed demo answer of three sentences over 24 characters each, `answer({kind:'end'})`; so the mute switch (bound to
  `muted()`/`setMuted`) decides whether it speaks, `answering()` is true and the listening mark can show; a stop button while `speaking()`), `app.config.ts` (nothing new is required; `spokenTokenPrefixes` left out), i18n files with the four new required keys
  (neutral demo wording, de/en/fr/it).
- Test: `demo/.../src/i18n/demo-translations.spec.ts` (all ten `SPEECH_REQUIRED_APP_KEYS`), `settings-page.component.spec.ts` (renders the voice card).

- [x] **Step 1: Write the failing tests:** demo translations contain the ten keys in all four languages; the settings page renders
  `kc-speech-voice-card`; a demo API test (`CogiArt.Common.Api.Tests` is untouched) is not needed: `DemoWav` is checked by the run below.
- [x] **Step 2: Run** `cd demo/CogiArt.Common.Demo.Ui && npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** the files above.
- [x] **Step 4: Verify by running:** `dotnet ef migrations has-pending-model-changes --project demo/CogiArt.Common.Demo.Api` → no changes. Demo API +
  `ng serve`; Edge headless with Playwright (as S1, `--use-fake-device-for-media-stream --use-fake-ui-for-media-stream
  --autoplay-policy=no-user-gesture-required`): voice card in de/en/fr/it without raw keys; status "bereit"; switch replies off/on and choose
  M3 (psql: `spoken_replies`, `reply_voice` in `speech_setting`); sample button → `POST /api/speech/synthesize` 200 `audio/wav`, the stop
  icon appears and disappears (assert on the response and the icon, not on sound); demo answer → three synthesize calls one after the
  other, stop mid-way → no further call; mute on → demo answer sends no synthesize POST; record while it speaks → the stop icon
  disappears before the recording phase; barge-in stays off in the headless run (the fake microphone cannot speak on cue; it is
  unit-tested in Task 6); `VoiceMode=missing` → card "nicht installiert", sample disabled;
  `VoiceMode=busy` → `speech.voice-error.busy` text. Then `pwsh scripts/verify-fresh-clone.ps1 -Source C:\Repos\CogiArt.Common -Ref HEAD` → exit 0.
- [x] **Step 5: Commit** `feat(demo): fake voice, voice card and speak/stop in the demo bar`, push; run `pwsh scripts/verify-fresh-clone.ps1` (origin/main) → exit 0.

### Task 8: README and proposal 8.5

- [x] **Step 1:** README: status row S2 → done; section 6 gains "Voice output": routes table rows (`POST api/speech/synthesize` Write,
  `GET api/speech/voice` Read), the synthesis duration line, `ISpokenTextFilter` port (Auditus: `SpokenTokenFilter` + its withheld words),
  `SpeechVoiceSettingsService` for skills, outbound-HTTP sentence with the four suffixes and `LocalTtsClient`, UI: `<kc-speech-voice-card>`,
  `SpeechOutputController` (root; Auditus mapping of greeting/explanation/message/answer events in one table), `spokenTokenPrefixes`,
  storage key `barge-in`, the four new required app keys, "recording stops the voice without configuration".
- [x] **Step 2:** `docs/interfaces-proposal-2026-12-17.md`: add "8.5 S2 as built" (the decisions below as taken, and the conflicts list).
- [x] **Step 3:** Commit `docs: S2 voice output integration guide`, push.

---

## Decisions taken in this plan (open for PC 1, each with the recommendation the plan follows)

1. **Barge-in belongs in S2 (Task 6, separable).** Evidence: Auditus' voice card holds the barge-in switch (no card parity without it),
   the listening runs in the bar's microphone service only while `AssistantSpeechService.answering()` is true (which exists only from
   S2), S1's Global Constraints named it S2, and the library's `AudioCaptureService` already has `rolling`/`keepAll`. Kept as its own task
   so PC 1 can drop it without touching Tasks 1–5.
2. **Recording stops the voice by a direct call, not only by the hook.** `SpeechInputController.begin()` calls
   `SpeechOutputController.stop()` itself (same entry `speech`), then `KC_SPEECH_INPUT_HOOKS.beforeRecording()`. A hook-only solution would
   make every app configure it and would let a forgotten config record the voice into the transcript; barge-in needs the input to read
   `answering()` anyway, which a one-way hook cannot give, and `core` cannot register a default that imports `speech`. The hook stays for
   app extras. This deviates from the brief's "via its beforeRecording hook".
3. **Mute = the stored "spoken replies" switch.** Auditus has no output mute besides the bar's stop icon and that switch. `muted` and
   `setMuted` therefore read and write `spokenReplies` (same column the skill `SetSpokenReplies` writes); no browser-local second mute.
4. **The voice status refreshes S1's inventory** before its own check, so a missing voice reads `VoiceNotInstalled` once Klacks.Stt lists
   the recognition model, and not `ModelsInstalling` forever (without S3 nothing else moves the install state). Cost: at most one more
   `v1/models` GET per 30 s. The synthesis never refreshes it. `CheckVoiceInstalledAsync` stays in `LocalTtsClient` (Auditus), reusing
   S1's models constants and limits.
5. **Pseudonymisation stays in the app:** API port `ISpokenTextFilter` (no-op default, called at Auditus' two points), UI
   `spokenTokenPrefixes` (default none). Auditus' `SpokenTokenFilter`, `SpokenTokenConfusables`, `PseudonymTokenShape`, `WithheldWord`
   and their 91 tests stay in Auditus.
6. **Generic controller API** instead of Auditus' four named modes (see Task 4 mapping). Auditus changes three call sites
   (`speakGreeting`, `readExplanation`, `readMessage`) and one subscription.
7. **Skill services:** `SpeechVoiceSettingsService.SetReplyVoiceAsync`/`SetSpokenRepliesAsync` return the previous effective value and
   are not mapped to routes (Auditus has none); the skills, their texts and knowledge topics stay in the app.
8. **Synthesis time limit 45 s** (Auditus `SynthesizeTimeoutSeconds`). 8.2 sets no budget for voice output; the duration line is there
   to measure it. Recommendation: keep 45 s until the demo and Dictor give numbers.
9. **No `speed`.** Klacks.Stt accepts it per request (0.5–2.0); Auditus never sends it. Adding it would need a column (migration) or a
   browser preference; left out.

## Open questions for PC 1 (with recommendation)

- **A budget for the time to first sound?** Auditus speaks sentence by sentence (one request in flight), so the first sound comes after
  the first sentence's synthesis. Recommendation: no limit in S2, decide after the duration lines of a real run.
- **Is the controller's default (`needsSpokenReplies`) right for Dictor**, which reads its own dictated text back rather than assistant
  answers? Recommendation: Dictor uses `read(..., { needsSpokenReplies: false, ... })` like an explanation.
- **Four more required app keys** (ten in total). Alternative: neutral library texts that apps may override. Recommendation: keep them
  required, as in S1, because they state where the voice runs and how it is started, which differs per app.

## Auditus code that conflicts with section 8

- **8.1 "SpeechOutputController (play, stop, mute state)":** Auditus has no mute. Its nearest equal is the "spoken replies" switch
  (decision 3).
- **8.1 "SetReplyVoice/SetSpokenReplies call library services":** in Auditus they are mediator commands with no route; the library
  offers them as a service class (decision 7).
- **8.1 "the library installs models only, keyed by model id":** Auditus' voice check and status rely on the installer's state
  (`SpeechModelInstallStatus.Explain`); without S3 the library reads the state only from `v1/models` (decision 4).
- **8.2 asks for duration logs and fast speech:** Auditus logs no synthesis duration and gives the voice 45 s (it was built for
  sentence-by-sentence reading, not a budget). The library adds the duration line; the limit stays.
- **Pseudonymisation in the voice path** (`SpokenTokenFilter`, splitter prefixes) is Auditus-only; 8.1 lists the "text
  sanitizer/preparer" as library parts but does not say the preparer depends on pseudonymisation (decision 5).
- **Product names in texts and comments:** `voice-sample-text`, `voice-unreachable`, `voice-not-installed`, `save-error.voice` name
  Auditus; doc comments of `SpeechSynthesisRules`, `VoiceStatus`, `synthesis-failure.helper` name Auditus (reworded on copy).
- **Brief: "interplay via `beforeRecording`"** vs. this plan's direct call (decision 2).
