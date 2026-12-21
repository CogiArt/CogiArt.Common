# CogiArt.Common S1 Speech Recognition Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Speech recognition as a library area with full Auditus parity: speech on/off, recognition model (local Klacks.Stt or the
cloud models OpenAI/Mistral/Groq with the owner's own key), install status display, service state, speech pause, name list
(glossary), AI correction and local cleanup behind the switch "KI-Korrektur nach der Aufnahme", the transcription endpoint, mic
selection and mic test card, and a headless `SpeechInputController` for the app's input bar. The demo proves it on PC 2 without any key.

**Architecture:** Copy (never move) Auditus' speech code from the read-only clone `C:\ReadOnly\CogiArt.Auditus` (`3e584f76`), the way
slice 1 did. Mediator handlers become plain scoped services. Everything that Auditus takes from its LLM area (provider keys, the
default model, pseudonymisation, the daily token budget) goes behind ports with neutral defaults, so S1 needs no LLM area. Routes, JSON,
table/column/constraint names, storage keys and i18n keys stay Auditus'. New compared with Auditus (decision 8.2): the transcription
answer carries `correction`, output tokens are capped by input length, and every transcription logs its durations (numbers and ids only).

**Tech Stack:** as slice 1 (`docs/superpowers/plans/2026-12-17-durchstich-theme-language.md`): .NET 10, EF Core 10.0.15, Npgsql 10.0.3,
EFCore.NamingConventions 10.0.1, NUnit/NSubstitute/Shouldly, Auditus' `ManualTimeProvider` (copied into the tests; decision 12); Angular ^22.3, @ngx-translate/core ^15, Vitest, `@fortawesome/angular-fontawesome` ^5 + `free-solid-svg-icons` ^6.6 (already
in the library `package.json`, new for the demo path mapping).

**Spec:** `docs/interfaces-proposal-2026-12-17.md` (sections 2–6 and the decisions of section 8: 8.1 speech parity, 8.2 latency budget)
and the hand-off `docs/superpowers/handoffs/2026-12-17-cogiart-common-shared-settings.md` (Klacks super-repo, section 4 item 1).

## Global Constraints

- Everything of slice 1's Global Constraints applies unchanged: header line, English summary doc comment, one top-level type per
  file (file name = type name), English only, no magic strings/numbers, no text "Auditus"/"Dictor" in `CogiArt.Common.Api/` or
  `CogiArt.Common.Ui/src/` (outside specs/testing), styles only from global tokens, no policy names/CSRF assumptions, every endpoint
  carries a `KcEndpointKind`, optional ports leave nothing broken when absent, test DB `cogiart_common_test`, demo DB `cogiart_common_demo`.
- Push only `main`, no tags. Never write to `C:\ReadOnly\CogiArt.Auditus`, CogiArt.Dictor or the super-repo.
- Copy source: Auditus `3e584f76`. Each copied file keeps Auditus' logic; only couplings named in this plan change.
- DB names identical to Auditus' model snapshot (values in Task 1). No FK, no index added by the library.
- Routes identical: `GET|PUT api/speech/settings`, `GET api/speech/status`, `POST api/speech/transcribe?language=..&correct=true`,
  `GET|POST api/speech/glossary`, `PUT|DELETE api/speech/glossary/{id:guid}`. JSON identical to Auditus plus the field `correction`.
- Enums go out as strings (the app registers `JsonStringEnumConverter` for minimal APIs: `ConfigureHttpJsonOptions`); the test host does the same.
- Out of scope (S2): `POST api/speech/synthesize`, `GET api/speech/voice`, voice card, barge-in, playback, `SpeechOutputController`.
  But `speech_setting` maps **all** Auditus columns, and settings GET/PUT carry `spokenReplies`/`replyVoice` with Auditus' voice check,
  because the JSON must be identical and S2 adds no migration on that table.
- Out of scope (S3): installing models (`POST v1/models/{id}`, install trigger, background installer). S1 only **reads** which models exist.
- Latency (8.2, decision 13): ONE shared post-processing deadline of 3 s (`SpeechPostProcessingLimits.DeadlineMilliseconds`) for cleanup and
  AI correction together, counted from the end of the name list; the correction gets what the cleanup left and is skipped as
  `uncorrected-timeout` when less than `SpeechPostProcessingLimits.MinCorrectionMilliseconds` = 500 ms is left. Temperature 0, thinking off,
  no streaming, slow hint 5 of the last 10 (cleanup).
  Output token cap = `min(fixed cap, estimate(transcript) × 2 + 32)` with fixed caps 1024 (correction) and 512 (cleanup) and
  `estimate(chars) = ceil(chars / 3)` (Auditus `UsageEstimate`).
- Logs: never audio, transcript, glossary term, key, address or a service's answer text. Durations at Information level, one line per transcription.
- Consumers: Auditus (must behave identically after integration) and Dictor (de/en, owner id 1, no pseudonymisation, Tauri/WebView2).

## Review Focus

1. **Klacks.Stt not running, or a cloud model chosen whose provider has no key:** status says not ready with the right reason, transcribe
   answers the failure kind (409/429/502) and never falls back cloud→local or local→cloud. Tests in Task 2.
2. **Correction or cleanup model is slow or answers rubbish:** the answer comes back within the one shared 3 s post-processing deadline
   (also when a model ignores its cancellation) with the name-list
   text and `correction: uncorrected-timeout|uncorrected-error`; a truncated, empty, reasoning-only or far-moved answer is never used.
   Tests in Tasks 2 and 3.
3. **App fills no optional port** (no cloud source, no correction resolver, no name source, no usage meter, no mic-permission reset, no
   explanation extras, no input hook): settings card shows cloud models as "no key", transcription answers `correction: skipped`, mic
   card has no reset action, nothing throws. Tests in Tasks 1, 3, 4, 6.
4. **Chosen microphone unplugged, muted, or permission blocked in a WebView:** system default stands in and the hint names the missing mic;
   a muted mic sends nothing; a blocked permission shows the reset action only when `KC_MIC_PERMISSION_RESET` is provided. Tests in Task 6.
5. **Secrets and speech in logs:** no log line of a transcription (success or any failure, cloud or local, with correction and cleanup)
   contains the transcript, a glossary term, the audio, the key, the address or the service's words. Test in Task 3 (port of `SpeechLogLeakTests`).

---

## File structure

API (`CogiArt.Common.Api/`, namespaces follow folders):

- `Core/Text/TextSanitizer.cs` (copy), `Core/Http/BoundedBodyReader.cs`, `Core/Http/CappedContentReader.cs` (copies),
  `Core/Endpoints/ServiceAddressRule.cs` (shape only, decision 10), `Core/Endpoints/LocalMachineHostRule.cs` (Auditus `LlmProviderEndpointRule.IsThisMachine`
  only),
  `Core/Usage/ILlmUsageMeter.cs`, `Core/Usage/UnlimitedLlmUsageMeter.cs`, `Core/Usage/UsageEstimate.cs`.
- `Speech/` root: `SpeechEndpoints.cs` (mapping), `SpeechRoutes.cs`, `KcSpeechOptions.cs`, `SpeechServiceCollectionExtensions.cs`
  (internal, called by `AddCogiArtCommon`), `SpeechModelConfiguration.cs`, `SpeechTables.cs`.
- `Speech/Settings/`: `SpeechSetting.cs`, `SpeechEngine.cs`, `SpeechModelIds.cs`, `SpeechVoiceIds.cs`, `SpeechFieldLimits.cs`,
  `SpeechSettingsRepository.cs` (+ `ISpeechSettingsRepository.cs`), `LocalSpeechTarget.cs`, `EffectiveSpeechSettings.cs`,
  `SpeechSettingsSummary.cs`, `SpeechSettingsInput.cs`, `UpdateSpeechSettingsResult.cs`, `SpeechSettingsService.cs`, `SpeechErrorTexts.cs`,
  `SpeechCleanupServiceState.cs`.
- `Speech/Status/`: `SpeechStatus.cs`, `SpeechFailureKind.cs`, `SpeechModelInstallState.cs`, `SpeechModelInstallStatus.cs` (copy),
  `SpeechModelInventory.cs` (new, read-only refresh), `SpeechStatusService.cs`.
- `Speech/Stt/`: `ILocalSttClient.cs`, `LocalSttClient.cs`, `LocalSttContract.cs` (+ `ModelsRoute`), `LocalSttApiKeyHandler.cs`,
  `LocalSttHttpClientSetup.cs`, `ILocalSpeechModelsClient.cs` (list only, implemented by `LocalSttClient`, decision 11), `LocalSpeechModelList.cs`,
  `SpeechAnswerReader.cs`, `WavHeaderRule.cs`, `SpeechRules.cs`.
- `Speech/Cloud/`: `ICloudSpeechProviderSource.cs`, `NoCloudSpeechProviders.cs`, `CloudSpeechModel.cs`, `CloudSpeechModels.cs`,
  `CloudSpeechProviders.cs`, `ICloudSttClient.cs`, `CloudSttClient.cs`.
- `Speech/Transcription/`: `SpeechTranscribeQuery.cs`, `SpeechTranscription.cs` (JSON), `SpeechTranscriptionResult.cs`,
  `SpeechFailure.cs`, `SpeechCorrectionOutcomes.cs`, `SpeechTranscriptionService.cs`, `SpeechTranscriptRefiner.cs`
  (+ `ISpeechTranscriptRefiner.cs`), `RefinedTranscript.cs`, `SpeechStepOutcome.cs`, `SpeechStepResult.cs`, `SpeechDurationLog.cs`.
- `Speech/Glossary/`: `SpeechGlossaryEntry.cs`, `ISpeechGlossaryRepository.cs`, `SpeechGlossaryRepository.cs`, `SpeechGlossaryRule.cs`,
  `SpeechGlossaryApplier.cs`, `SpeechGlossaryLimits.cs`, `SpeechGlossaryInputRule.cs`, `SpeechGlossaryWriteOutcome.cs`,
  `SpeechGlossaryEntryInput.cs`, `SpeechGlossaryEntrySummary.cs`, `SpeechGlossaryBuiltInSummary.cs`, `SpeechGlossarySummary.cs`,
  `SpeechGlossaryWriteResult.cs`, `SpeechGlossaryService.cs`, `SpeechGlossaryErrorTexts.cs`, `ISpeechGlossaryNameSource.cs`, `NoSpeechGlossaryNames.cs`.
- `Speech/Correction/`: `ISpeechCorrectionModelResolver.cs`, `NoSpeechCorrectionModel.cs` (default resolver → null),
  `ISpeechCorrectionModel.cs`, `SpeechCorrectionRequest.cs`, `SpeechCorrectionAnswer.cs`, `ISpeechAiCorrector.cs`, `SpeechAiCorrector.cs`,
  `SpeechCorrectionPrompt.cs`, `SpeechCorrectionGuard.cs`, `SpeechNegation.cs`, `SpeechProtectedWords.cs`, `SpeechCorrectionLimits.cs`,
  `SpeechLanguageNames.cs`, `SpeechOutputTokenCap.cs`.
- `Speech/Cleanup/`: `ISpeechCleaner.cs`, `SpeechCleaner.cs`, `SpeechCleanupPrompt.cs`, `SpeechCleanupGuard.cs` + Auditus'
  `Cleanup*`/`ColognePhonetic`/`GermanNumberWords`/`SpeechCleanupVerdict` domain files, `SpeechCleanupLimits.cs`, `SpeechCleanupRules.cs`,
  `SpeechCleanupWords.cs`, `SpeechCleanupServiceLimits.cs`, `SpeechCleanupSlownessTally.cs`, `ILocalCleanupClient.cs`,
  `LocalCleanupClient.cs`, `LocalCleanupContract.cs`, `LocalCleanupHttpClientSetup.cs`, `LocalCleanupMessage.cs`,
  `LocalCleanupRequestBody.cs`, `LocalCleanupTemplateOptions.cs`, `SpeechCleanupRequest.cs`, `SpeechCleanupCompletion.cs`.

UI (`CogiArt.Common.Ui/src/`, new entry `@cogiart/common/speech` → `speech/index.ts`; core additions exported from `core/index.ts`):

- `core/`: `loaded-resource.ts`, `write-result.interface.ts`, `kc-wait.token.ts`, `explanation/kc-explanation.component.{ts,html,scss}`,
  `explanation/kc-explanation-extras-inputs.interface.ts`, `icon-command/kc-icon-command.directive.ts`, `icon-command/icon-command-tone.type.ts`,
  `i18n/{de,en,fr,it}.json` (the `common.*` subset), and changes to `kc-notifier.interface.ts`, `kc-storage-key.type.ts`, `kc-tokens.ts`,
  `cogiart-common-config.interface.ts`, `provide-cogiart-common.ts`, `translations/kc-translation-sources.ts`.
- `speech/shared/`: models (`speech-settings.interface.ts`, `speech-status.interface.ts`, `transcription-result.interface.ts`,
  `update-speech-settings-request.interface.ts`, `recognised-speech.interface.ts`, glossary models, type files), constants
  (`speech.constants.ts`, `speech-error-keys.constants.ts`, `speech-glossary*.constants.ts`, `microphone-test-keys.constants.ts`,
  `speech-input.constants.ts` = Auditus `SpeechPause` + `AssistantSpeech.RECORDING_SECONDS` + `TalkKey`), helpers (all Auditus
  `speech-*`, `microphone-*`, `recognition-model-hint`, `audio-*`, `wav-encoder`, `quiet-recording`, `voice-activity` without barge-in,
  `recording-voice`, `handheld-device`), `data-speech.service.ts`, `data-speech-glossary.service.ts`, `speech-routes.constants.ts`.
- `speech/media/`: `audio-capture.service.ts`, `audio-playback.service.ts`, `microphone-access.service.ts`, `audio-constraints.helper.ts`.
- `speech/settings/`: `speech-settings-page.service.ts`, `speech-settings-revision.service.ts`, `speech-input-preferences.service.ts`
  (pause + talk mode; barge-in is S2), `speech-settings-card.component.{ts,html,scss}`, `speech-settings-icons.constants.ts`.
- `speech/glossary/`: `speech-glossary-page.service.ts`, `speech-glossary-card.component.{ts,html,scss}`, `speech-glossary-icons.constants.ts`.
- `speech/microphone/`: `microphone-test.service.ts`, `speech-microphone-test-card.component.{ts,html,scss}`, `speech-microphone-test-icons.constants.ts`.
- `speech/input/`: `speech-input.controller.ts`, `kc-hold-to-talk.directive.ts`, `kc-speech-input-hooks.interface.ts`.
- `speech/i18n/{de,en,fr,it}.json`, `speech/required-app-keys.constants.ts`.

---

### Task 1: API core helpers, speech persistence, settings and status

**Files:**
- Create: the `Core/Text`, `Core/Http`, `Core/Endpoints`, `Core/Usage` files; `Speech/` root, `Speech/Settings/*`, `Speech/Status/*`,
  `Speech/Stt/*` (health + model list only; transcription call is Task 2), `Speech/Cloud/ICloudSpeechProviderSource.cs`,
  `NoCloudSpeechProviders.cs`, `CloudSpeechModel.cs`, `CloudSpeechModels.cs`, `CloudSpeechProviders.cs`, `Speech/Glossary/SpeechGlossaryEntry.cs`,
  `ISpeechGlossaryRepository.cs`, `SpeechGlossaryRepository.cs`, `SpeechGlossaryLimits.cs`, `SpeechGlossaryRule.cs` (needed by
  `KcSpeechOptions.BuiltInGlossary`), `Speech/Stt/SpeechRules.cs`, `Speech/Cleanup/SpeechCleanupServiceLimits.cs`. `LocalSttContract` also takes
  Auditus' `LocalTtsContract.ModelsRoute`, `DataProperty` and `IdProperty` (read by `LocalSpeechModelList`); `LocalTtsContract` itself is S2.
- Modify: `Core/CogiArtCommonOptions.cs` (property `Speech`), `Core/CogiArtCommonServiceCollectionExtensions.cs` (registers speech, options
  validation on start), `Core/CogiArtCommonModelBuilderExtensions.cs` (applies `SpeechModelConfiguration`), `CogiArt.Common.Api.csproj`
  (`Microsoft.Extensions.Http` if not implied by the framework reference).
- Test: `CogiArt.Common.Api.Tests/Integration/SpeechModelNameTests.cs`, `Integration/SpeechSettingsRepositoryTests.cs`,
  `Speech/SpeechSettingsServiceTests.cs`, `Speech/SpeechStatusServiceTests.cs`, `Speech/KcSpeechOptionsTests.cs`,
  `Speech/LocalSttClientHealthTests.cs`, `Speech/LocalSttApiKeyHandlerTests.cs`, `Speech/LocalSttHttpClientTests.cs`,
  `Speech/LocalSpeechModelsClientTests.cs` (list part), `Speech/CloudSpeechProvidersTests.cs`, `Speech/LocalSpeechTargetInternalHostTests.cs`,
  `Speech/SpeechServiceConfigurationTests.cs`, `Speech/FakeLocalSttServer.cs` (Auditus `FakeLocalSttService` copy, loopback Kestrel),
  `Api/SpeechSettingsEndpointTests.cs`, `Api/SpeechStatusEndpointTests.cs`; `Api/TestHost.cs` gains speech mapping, `JsonStringEnumConverter`
  and a configurable `LocalSttUrl`; `Integration/TestDatabase.cs` truncates the two speech tables.

**Interfaces:**
- Produces:
  - `CogiArtCommonOptions.Speech : KcSpeechOptions` with `LocalSttUrl` (default `"http://127.0.0.1:5095/"`), `ApiKey`, `InternalServiceHost`,
    `CleanupUrl`, `CleanupModel` (default `"openwhispr-text-edit-2b"`), `BuiltInGlossary : IReadOnlyList<SpeechGlossaryRule>` (default empty),
    `NormalizedLocalSttUrl`, `NormalizedCleanupUrl`, `HasApiKey`, `IsInternalServiceHost(host)` — Auditus' `SpeechServiceOptions` logic.
    The app binds its own section (Auditus: `Auditus:Speech`); start fails with `KcSpeechOptions.InvalidAddressMessage` =
    `"Speech LocalSttUrl must be an https address, or an http address of this machine or of the internal service host, without user info, query or fragment."`
  - `ICloudSpeechProviderSource { Task<IReadOnlySet<string>> ListUsableProviderIdsAsync(CancellationToken); Task<HttpClient?> CreateClientAsync(string providerId, CancellationToken); }`
    — usable = stored, enabled, has a key; the client has `BaseAddress` and the provider's auth headers and comes from the app's own
    guarded named client (Auditus: `CloudSttClient.HttpClientName` behind its stored-endpoint guard, configured by `LlmProviderFactory.CreateProvider`);
    null = key missing or not decryptable. Default `NoCloudSpeechProviders` (empty set, null). Registered with `TryAddScoped`.
  - `CloudSpeechModels.All` = `cloud-openai`→(`openai`, `gpt-transcribe`, `languages[]`), `cloud-mistral`→(`mistral`, `voxtral-mini-transcribe-3`, `language`),
    `cloud-groq`→(`groq`, `whisper-large-v3`, `language`); `CloudSpeechProviders.ListUsableAsync(ct): Task<IReadOnlyList<string>>`,
    `FindUsableAsync(CloudSpeechModel, ct): Task<bool>`.
  - `ILlmUsageMeter { Task<bool> MayCallAsync(int estimatedTokens, CancellationToken); Task RecordAsync(int inputTokens, int outputTokens); }`,
    default `UnlimitedLlmUsageMeter` (always true, records nothing). `UsageEstimate.Tokens(int chars)` with `CharsPerTokenEstimate = 3`.
  - `SpeechModelInstallStatus` (singleton, Auditus copy: `Current`, `Set`, `SetInstalled`, `RecognitionModelFor`, `StateOf`, `Explain`).
  - `SpeechModelInventory.RefreshAsync(CancellationToken): Task` (singleton, called **only by the status route**, never in front of a
    transcription, so recognition gets no extra round trip; the settings page and `SpeechInputController.refresh()` ask the status): calls `ILocalSpeechModelsClient.ListInstalledAsync` at most
    once per `SpeechModelInventory.FreshSeconds = 30`; a list → `SetInstalled(ids)` and, when every id of `SpeechModelIds.Required`
    (`[parakeet-tdt-0.6b-v3-int8]`) is in it, `Set(Ready)`; no answer → nothing changes. It never installs.
  - `SpeechSettingsService`: `GetAsync(ct): Task<SpeechSettingsSummary>`, `UpdateAsync(SpeechSettingsInput, ct): Task<UpdateSpeechSettingsResult>`
    (Auditus handlers; no install trigger). `SpeechStatusService.GetAsync(ct): Task<SpeechStatus>` (Auditus handler + `inventory.RefreshAsync` before `StateOf`).
  - `ISpeechGlossaryRepository` (Auditus: `ListAsync`, `AddAsync`, `UpdateAsync`, `DeleteAsync`).
  - Mapping (in Task 1 the settings/status part of): `IEndpointRouteBuilder MapCogiArtCommonSpeech(this IEndpointRouteBuilder, Action<IEndpointConventionBuilder, KcEndpointKind> configure)`:
    `GET api/speech/settings` Read, `PUT api/speech/settings` Write (request size limit 16384 bytes = Auditus `SecretRequestLimits.MaxBodyBytes`),
    `GET api/speech/status` Read. Tasks 2 and 5 add their routes to the same method.
- DB names (from Auditus' snapshot, asserted by `SpeechModelNameTests`):
  - `speech_setting`, PK `pk_speech_setting`, `id` integer never generated, `engine` integer, `spoken_replies` boolean null, `reply_voice`
    varchar(16) null, `ai_correction` boolean null, `cleanup` boolean null, `recognition_model` varchar(40) null, `updated_utc` timestamptz;
    checks `ck_speech_setting_single_row` = `id = 1`, `ck_speech_setting_reply_voice` = `reply_voice IN ('supertonic:F1', 'supertonic:F2', 'supertonic:F3', 'supertonic:F4', 'supertonic:F5', 'supertonic:M1', 'supertonic:M2', 'supertonic:M3', 'supertonic:M4', 'supertonic:M5')`,
    `ck_speech_setting_recognition_model` = `recognition_model IN ('parakeet-tdt-0.6b-v3-int8', 'ribbon-1-int8', 'cloud-openai', 'cloud-mistral', 'cloud-groq')`.
  - `speech_glossary_entry`, PK `pk_speech_glossary_entry`, `id` uuid never generated, `term` varchar(60) not null, `mishearings` text[] not null,
    `created_utc`, `updated_utc` timestamptz. No index.
- JSON: settings GET = Auditus `SpeechSettingsSummary` (`engine`, `spokenReplies`, `replyVoice`, `aiCorrection`, `cleanup`, `cleanupService`,
  `cleanupOftenSlow`, `recognitionModel`, `usableCloudModels`); status GET = `{ engine, ready, reason, chosenModel }`. `cleanupService`
  needs `ILocalCleanupClient.IsReadyAsync` and `cleanupOftenSlow` needs `SpeechCleanupSlownessTally`, so this task creates
  `ILocalCleanupClient` (with `IsReadyAsync` only), `LocalCleanupClient.IsReadyAsync`, `LocalCleanupContract`, `LocalCleanupHttpClientSetup`
  and `SpeechCleanupSlownessTally` (copies); Task 3 adds `CompleteAsync`.

- [x] **Step 1: Write the failing tests** (port Auditus' tests; names below are the ones to keep, assertions Auditus'):
  - `SpeechModelNameTests.Speech_setting_names_match_the_auditus_snapshot` and `.Speech_glossary_entry_names_match_the_auditus_snapshot` (values above, same style as `OwnerPreferenceModelNameTests`).
  - `SpeechSettingsRepositoryTests`: Auditus' 13 (e.g. `A_first_save_with_the_engine_alone_leaves_the_switch_and_the_voice_unset`, `The_database_refuses_a_recognition_model_outside_the_list`).
  - `SpeechSettingsServiceTests`: Auditus `UpdateSpeechSettingsCommandHandlerTests` minus the install trigger, plus `A_cloud_model_without_a_provider_source_is_refused`
    (default `NoCloudSpeechProviders` → `RecognitionModelNotAllowed`), and `GetSpeechSettingsQueryHandlerTests`.
  - `SpeechStatusServiceTests`: Auditus `GetSpeechStatusQueryHandlerTests` plus `The_status_refreshes_the_installed_models_and_never_installs`
    (fake models client: list called once within 30 s, `InstallAsync` does not exist on the interface) and `A_listed_chosen_model_is_ready`.
  - `KcSpeechOptionsTests`: Auditus `SpeechServiceOptionsTests` + `An_invalid_address_stops_the_start_with_a_message_without_product_names`.
  - Security pins, ported unchanged in substance: Auditus `LocalSttApiKeyHandlerTests` (key only as bearer, only when configured),
    `LocalSttHttpClientTests` (no redirect, no proxy, no own log lines, no own timeout), `LocalSpeechModelsClientTests` (list cases only),
    `CloudSpeechProvidersTests` (rewritten against a fake `ICloudSpeechProviderSource`), `LocalSpeechTargetInternalHostTests`,
    `SpeechServiceConfigurationTests` (start refused for an address outside the rule).
  - `SpeechSettingsEndpointTests`/`SpeechStatusEndpointTests`: Auditus `SpeechSettingsApiTests` (25) and `SpeechStatusApiTests` (11) against `TestHost`,
    plus `The_speech_endpoints_report_their_kinds` → `[Read, Write, Read]` for these three routes.
- [x] **Step 2: Run** `dotnet test CogiArt.Common.slnx --filter "FullyQualifiedName~Speech"` → FAIL (types missing).
- [x] **Step 3: Implement** by copying the Auditus files named above; handlers become the two services; `LocalSpeechTarget` keeps
  `IsOnThisMachine` via `LocalMachineHostRule`; validation of `SpeechSettingsInput` runs by `Validator.TryValidateObject` in the endpoint and
  answers `ValidationProblem` with Auditus' keys (`Engine`, `RecognitionModel`, `ReplyVoice`; texts of `SpeechErrorTexts`).
- [x] **Step 4: Run** `dotnet test CogiArt.Common.slnx` → all PASS (slice-1 tests included).
- [x] **Step 5: Commit** `git add CogiArt.Common.Api CogiArt.Common.Api.Tests` → `feat(api): speech persistence, settings and status with ports`, push.

### Task 2: Transcription endpoint, local and cloud STT, name list, correction outcome, duration log

**Files:**
- Create: `Speech/Stt/LocalSttClient.TranscribeAsync` part, `SpeechAnswerReader.cs`, `WavHeaderRule.cs`, `SpeechRules.cs`;
  `Speech/Cloud/ICloudSttClient.cs`, `CloudSttClient.cs`; `Speech/Transcription/*`; `Speech/Glossary/SpeechGlossaryRule.cs`, `SpeechGlossaryApplier.cs`;
  `Speech/Correction/ISpeechAiCorrector.cs`, `Speech/Cleanup/ISpeechCleaner.cs` (interfaces only; Task 3 implements and registers them).
  Task 2 registers `TryAddScoped` defaults `SkippingSpeechAiCorrector` and `SkippingSpeechCleaner` (`Speech/Transcription/`, both answer
  `Skipped`) so the container validates at every commit; Task 3 registers the real ones with `AddScoped` and deletes the two skipping
  classes (the real ones skip by themselves without a model, a cleanup address or a budget).
- Modify: `SpeechEndpoints.cs` (+ `POST api/speech/transcribe`, kind Write, request size limit `SpeechRules.MaxAudioBytes` = 10485760).
- Test: `Speech/LocalSttClientTests.cs`, `Speech/CloudSttClientTests.cs`, `Speech/SpeechTranscriptionServiceTests.cs`,
  `Speech/SpeechTranscriptRefinerTests.cs`, `Speech/SpeechGlossaryApplierTests.cs`, `Api/SpeechTranscribeEndpointTests.cs`, `Integration/SpeechWireTests.cs`.

**Interfaces:**
- Consumes: Task 1 (`LocalSpeechTarget`, `SpeechModelInstallStatus`, `SpeechModelInventory`, `CloudSpeechProviders`, `ICloudSpeechProviderSource`, `ISpeechGlossaryRepository`, `KcSpeechOptions.BuiltInGlossary`).
- Produces:
  - `ICloudSttClient.TranscribeAsync(string providerId, CloudSpeechModel model, byte[] wav, string language, CancellationToken): Task<SpeechTranscriptionResult>`
    — gets its `HttpClient` from `ICloudSpeechProviderSource.CreateClientAsync` (null → `CloudKeyMissing`), posts multipart to `audio/transcriptions`
    below `BaseAddress`; every failure `CloudFailed`; logs provider id, status and kind only.
  - `ILocalSttClient.TranscribeAsync(string serviceUrl, byte[] wav, string language, string model, CancellationToken)` (Auditus, model per request).
  - `SpeechStepOutcome` enum `{ Changed, Unchanged, Skipped, TimedOut, Failed }`; `SpeechStepResult(string? Text, SpeechStepOutcome Outcome)`.
  - `ISpeechAiCorrector.CorrectAsync(string text, string language, IReadOnlyList<string> terms, TimeSpan timeLimit, CancellationToken): Task<SpeechStepResult>`;
    `ISpeechCleaner.CleanAsync(string text, string language, IReadOnlyList<string> terms, TimeSpan timeLimit, CancellationToken): Task<SpeechStepResult>`
    (`timeLimit` = the share of the shared deadline the refiner hands over, decision 13; `SpeechStepResult` also carries the `ModelId` it asked)
    (Auditus returned `string?`; the outcome is new for `correction`).
  - `RefinedTranscript(string Text, string? BeforeCleanup, string Correction)`; `ISpeechTranscriptRefiner.RefineAsync(text, language, correct, cleanup, ct)`.
  - `SpeechCorrectionOutcomes` constants `Corrected = "corrected"`, `UncorrectedTimeout = "uncorrected-timeout"`, `UncorrectedError = "uncorrected-error"`, `Skipped = "skipped"`.
  - Wire: success 200 `{ "text": "...", "beforeCleanup": "..." (omitted when null), "correction": "corrected|uncorrected-timeout|uncorrected-error|skipped" }`;
    failures exactly Auditus': 409 `{kind}` for NotConfigured/ModelsInstalling/ModelsInstallRetrying/CloudKeyMissing, 429 + `Retry-After` for Busy, 502 otherwise; 400 language key `Language`; 415; 413; 400 for a non-PCM-mono-16 WAV.
  - `SpeechTranscriptionService.TranscribeAsync(byte[] wav, string language, bool correct, CancellationToken): Task<SpeechTranscriptionResult>` (Auditus handler).
- `correction` mapping (implemented in `SpeechTranscriptRefiner`, the algorithm the tests pin):
  1. `correct` false, or both switches off → `skipped` (name list still applies).
  2. Name list throws → recognised text, `uncorrected-error`, no model asked.
  3. Cleanup asked and `Changed` → cleaned text, `corrected`, correction not run (Auditus). Cleanup `Unchanged` → correction runs if asked; if not asked → `corrected`.
  4. Correction asked → `Changed`/`Unchanged` → `corrected`; otherwise its text is the name-list text.
  5. No step gave `Changed`/`Unchanged`: any `TimedOut` among the steps that ran → `uncorrected-timeout`; else any `Failed` → `uncorrected-error`; else `skipped` (no model, no cleanup service, not German, too long, budget refused).
- Duration log (`SpeechDurationLog`, Information, one line, after the answer is built):
  `"Speech transcription: {TranscribeMs} ms, cleanup {CleanupMs} ms, correction {CorrectionMs} ms, audio {AudioSeconds} s, outcome {Outcome}, correction {Correction}, model {ModelId}, correction model {CorrectionModelId}"`
  with ms from `TimeProvider.GetTimestamp/GetElapsedTime` (0 for a step that did not run), audio seconds from the WAV data size and sample rate
  (one decimal, invariant), `Outcome` = `ok` or the failure kind, `ModelId` = the recognition model sent (local id or cloud choice id).

- [x] **Step 1: Write the failing tests:** port Auditus `LocalSttClientTests` (60), `CloudSttClientTests` (without `The_real_client_follows_no_redirect…`,
  that client belongs to the app; with `A_provider_source_without_a_client_sends_nothing_and_says_the_key_is_missing`), `TranscribeSpeechCommandHandlerTests` (28),
  `SpeechTranscriptRefinerTests` (13, adapted to `SpeechStepResult`), `SpeechGlossaryApplierTests`, `SpeechTranscribeApiTests` (57; built-ins now
  from `KcSpeechOptions.BuiltInGlossary` set by the test host), `SpeechWireTests` (4). New:
  - `Refiner_maps_every_step_combination_to_its_correction` (table test over rules 1–5).
  - `A_successful_transcription_answers_correction_and_omits_a_null_before_cleanup` (JSON keys exactly `text`, `correction`).
  - `The_microphone_test_without_correct_answers_skipped_and_asks_no_model`.
  - `Every_transcription_logs_one_duration_line_with_numbers_and_ids_only` (captured logger: the line has all eight placeholders, contains neither transcript nor glossary term).
  - `A_chosen_cloud_model_never_reaches_the_local_service_and_a_local_one_never_the_cloud` (kept from Auditus, asserted on both fakes).
- [x] **Step 2: Run** `dotnet test CogiArt.Common.slnx --filter "FullyQualifiedName~Transcri|FullyQualifiedName~Stt|FullyQualifiedName~Refiner|FullyQualifiedName~Glossary"` → FAIL.
- [x] **Step 3: Implement** by copying; the transcribe endpoint reads the raw body with `BoundedBodyReader`, checks query language before
  content type (Auditus order), and never binds a form. Register `ICloudSttClient`, `ILocalSttClient`, refiner and service.
- [x] **Step 4: Run** `dotnet test CogiArt.Common.slnx` → all PASS.
- [x] **Step 5: Commit** `feat(api): transcription with local and cloud recognition, name list and correction outcome`, push.

### Task 3: AI correction and local cleanup

**Files:**
- Create: `Speech/Correction/*` and `Speech/Cleanup/*` listed in File structure (the cleanup health part exists from Task 1).
- Modify: speech registration (`TryAddScoped<ISpeechCorrectionModelResolver, NoSpeechCorrectionModel>`, `TryAddScoped<ISpeechGlossaryNameSource, NoSpeechGlossaryNames>`,
  `TryAddScoped<ILlmUsageMeter, UnlimitedLlmUsageMeter>`, `AddScoped<ISpeechAiCorrector, SpeechAiCorrector>`, `AddScoped<ISpeechCleaner, SpeechCleaner>`).
- Test: `Speech/SpeechAiCorrectorTests.cs`, `Speech/SpeechCleanerTests.cs`, `Speech/SpeechCorrectionGuardTests.cs`, `Speech/SpeechCleanupGuardReplayTests.cs`
  (+ its replay data file, copied), `Speech/SpeechCleanupSlownessTallyTests.cs`, `Speech/SpeechOutputTokenCapTests.cs`, `Speech/SpeechLogLeakTests.cs`,
  `Api/SpeechCleanupEndpointTests.cs` (Auditus `SpeechCleanupApiTests`).

**Interfaces:**
- Consumes: `SpeechStepResult`, `SpeechStepOutcome`, `ISpeechAiCorrector`, `ISpeechCleaner` (Task 2); `ILlmUsageMeter`, `UsageEstimate`, `KcSpeechOptions` (Task 1).
- Produces:
  - `ISpeechCorrectionModelResolver { Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken); }` — default `NoSpeechCorrectionModel` returns null.
  - `ISpeechCorrectionModel { string ModelId { get; } bool MasksText { get; } string Mask(string text); bool MayCarry(string term); bool HasLeftover(string answer); Task<SpeechCorrectionAnswer> CompleteAsync(SpeechCorrectionRequest request, CancellationToken cancellationToken); }`
    — the answer content is already restored by the app; Auditus implements it over `IAssistantLlmResolver` (`MasksText` = session active,
    `Mask` = `PseudonymizeText`, `MayCarry` = `!ContainsUnmaskedValue`, `HasLeftover` = its pseudonym-token regex), thinking disabled, `Stream = false`.
  - `SpeechCorrectionRequest(string SystemText, string Message, double Temperature, int MaxOutputTokens)`;
    `SpeechCorrectionAnswer(bool Success, string? Content, bool Truncated, bool ReasoningOnly, int InputTokens, int OutputTokens)`.
  - `ISpeechGlossaryNameSource.ListLocalModelNamesAsync(int maxSenderNames, CancellationToken)` (Auditus), read only when `MasksText` is false.
  - `SpeechOutputTokenCap.For(int fixedCap, string transcript): int` = `Math.Min(fixedCap, UsageEstimate.Tokens(transcript.Length) * 2 + 32)`;
    constants `SpeechCorrectionLimits.MaxOutputTokens = 1024`, `SpeechCleanupServiceLimits.MaxOutputTokens = 512`, `OutputTokensPerInputToken = 2`, `OutputTokenSlack = 32`.
  - Budget check estimate = `UsageEstimate.Tokens(requestChars) + cap` (was: + fixed cap). Refusal → `Skipped`. Tokens of every call made are recorded (Auditus rule).
  - `SpeechLanguageNames` (`de` German, `en` English, `fr` French, `it` Italian) replaces Auditus' `StartGreetingDefaults.LanguageNames`.
  - Corrector outcomes: no model / budget → `Skipped`; the time limit it is given (decision 13) → `TimedOut`; exception, `!Success`, `Truncated`, `ReasoningOnly`, empty, `HasLeftover`, guard refusal → `Failed`;
    accepted equal → `Unchanged`; accepted different → `Changed`. Cleaner: no service / not German / too long / budget → `Skipped`; the limit it is given → `TimedOut` (tally records it);
    failure or guard refusal → `Failed`; equal → `Unchanged`; accepted → `Changed`. Log lines keep Auditus' texts (outcome + length), no text.

- [x] **Step 1: Write the failing tests:** port Auditus `SpeechAiCorrectorTests` (16; masking cases become a fake `ISpeechCorrectionModel` with `MasksText = true`),
  `SpeechCleanerTests` (15), `SpeechCorrectionGuardTests`, `SpeechCleanupGuardReplayTests`, `SpeechCleanupSlownessTallyTests`, `SpeechCleanupApiTests`,
  `SpeechLogLeakTests` (3, extended to the duration line and the cloud path). New:
  - `Without_a_resolver_the_correction_is_skipped_and_nothing_is_charged` (default container).
  - `The_output_cap_is_the_smaller_of_the_fixed_cap_and_twice_the_input_plus_32`: `For(1024, 30 chars) == 52`, `For(1024, 3000 chars) == 1024`, `For(512, "") == 32`.
  - `A_model_that_answers_after_the_limit_is_timed_out_within_three_seconds` (ManualTimeProvider advanced to the given limit → `TimedOut`, answer ignored).
  - Shared deadline (refiner, decision 13): `A_cleanup_that_uses_up_the_deadline_skips_the_correction_with_uncorrected_timeout`,
    `A_cleanup_that_never_answers_is_cut_off_at_the_deadline_and_the_correction_is_skipped`,
    `The_total_post_processing_never_exceeds_the_deadline_even_when_the_correction_ignores_its_cancellation` (fake time, no sleeps).
  - `A_truncated_or_reasoning_only_answer_is_failed`.
- [x] **Step 2: Run** `dotnet test CogiArt.Common.slnx --filter "FullyQualifiedName~Correct|FullyQualifiedName~Cleanup|FullyQualifiedName~Cleaner|FullyQualifiedName~LogLeak"` → FAIL.
- [x] **Step 3: Implement** by copying `SpeechAiCorrector`, `SpeechCleaner`, prompts (texts verbatim), guards and domain files; replace
  `AssistantUsageMeter` by `ILlmUsageMeter`, `IAssistantLlmResolver` by `ISpeechCorrectionModelResolver`, `PseudonymTokenShape` by `HasLeftover`.
- [x] **Step 4: Run** `dotnet test CogiArt.Common.slnx` → all PASS.
- [x] **Step 5: Commit** `feat(api): AI correction and local cleanup behind ports with output token cap`, push.

### Task 4: UI core prerequisites and the speech settings card

**Files:**
- Create: core files listed in File structure plus `core/error-key.helper.ts` (Auditus `errorKeyFor`), `core/load-answer.type.ts` and
  `core/load-answer.helper.ts` (imported by `LoadedResource`); `speech/media/microphone-access.service.ts`, `speech/media/audio-constraints.helper.ts`,
  `speech/shared/microphone-failure.helper.ts`, `speech/shared/microphone-probe.type.ts` (needed by `switchTalkMode`); `speech/shared/*` (models, constants, helpers, `data-speech.service.ts` with `settings`,
  `updateSettings`, `status`, `transcribe` only), `speech/settings/*`, `speech/i18n/{de,en,fr,it}.json`, `speech/required-app-keys.constants.ts`, `speech/index.ts`.
- Modify: `core/kc-notifier.interface.ts` (`success?(textKey: string): void` optional), `core/kc-storage-key.type.ts`
  (+ `'audio-input-device' | 'audio-input-label' | 'speech-pause-ms' | 'talk-mode' | 'expandedExplanations'`), `core/kc-tokens.ts`
  (+ `KC_WAIT`, `KC_MIC_PERMISSION_RESET`, `KC_SPEECH_INPUT_HOOKS`), `core/cogiart-common-config.interface.ts` + `provide-cogiart-common.ts`
  (optional `micPermissionReset`, `speechInputHooks`), `core/translations/kc-translation-sources.ts` (core and speech catalogues), `core/index.ts`.
- Test: specs next to each new file (copied from Auditus and adapted), `speech/settings/speech-settings-card.component.spec.ts`,
  `speech/required-app-keys.spec.ts`, `core/explanation/kc-explanation.component.spec.ts`.

**Interfaces:**
- Consumes: routes and JSON of Tasks 1–2; `LanguageService` (language entry), `PreferenceStorageService`, `statusOf`, `KC_API_BASE`.
- Produces:
  - `LoadedResource<T>`, `WriteResult { errorKey: string | null; sessionEnded: boolean }`, `KC_WAIT` (Auditus `WAIT`, default `timer`).
  - `<kc-explanation [explanationId] [title] [text] [explainTopic]>`: Auditus `app-explanation`; expanded state under storage key
    `expandedExplanations`; renders `KC_EXPLANATION_EXTRAS` via `NgComponentOutlet` with inputs `KcExplanationExtrasInputs { topic: string; text: string | null; describedBy: string | null }`
    (`text` null = the inline explain icon of a hint). Topics are Auditus' strings: `microphone`, `speech-models`, `speech-name-list`, `speech-cleanup`.
  - `[kcIconCommand]` directive (Auditus `appIconCommand`).
  - `KC_MIC_PERMISSION_RESET: InjectionToken<() => Promise<void>>` (optional); `KC_SPEECH_INPUT_HOOKS: InjectionToken<KcSpeechInputHooks>` with `beforeRecording(): void` (optional; S2 fills it with "stop speaking").
  - `@cogiart/common/speech`: `DataSpeechService`, `SpeechSettingsPageService`, `SpeechInputPreferencesService { pauseMs; talkMode; setPauseMs(n); switchTalkMode(on): Promise<MicrophoneProbe> }`,
    `<kc-speech-settings-card>` (Auditus markup/classes, ids prefixed `kc-speech-`; success toast through `notifier.success?.('common.saved')`),
    `TranscriptionResult { text; beforeCleanup?; correction: SpeechCorrection }`, `SpeechCorrection` type of the four strings, `SPEECH_REQUIRED_APP_KEYS`.
  - Storage keys `${prefix}speech-pause-ms`, `${prefix}talk-mode` (Auditus gives `auditus.speech-pause-ms`, `auditus.talk-mode`).
- i18n: the library files hold Auditus' `settings.speech.*` and `speech.*` keys of S1 (not `voice-*`, `barge-in*`, `speech.voice-error.*`);
  every "Auditus" becomes `{{appName}}`. `SPEECH_REQUIRED_APP_KEYS` = `settings.speech.privacy`, `settings.speech.cleanup.not-configured`,
  `settings.speech.glossary.intro`, `settings.speech.glossary.mishearings-hint`, `settings.speech.microphone.hint`, `speech.status.unreachable`
  (they name the app's start script, config key, example names or data path). New keys: `speech.correction.uncorrected-timeout`,
  `speech.correction.uncorrected-error` (hint texts for the input bar). `common.loading`, `common.saved` move into `core/i18n`.

- [x] **Step 1: Write the failing tests:** copy Auditus specs `speech-settings-card.component.spec.ts`, `speech-settings-page.service.spec.ts`,
  `speech-input-preferences.service.spec.ts`, `data-speech.service.spec.ts` (settings/status/transcribe part), helper specs
  (`recognition-model-hint`, `speech-status-text`, `speech-save-error-key`, `speech-transcribe-error-key`, `speech-model-install-key`,
  `speech-input-preferences`), `loaded-resource` spec. New:
  - `card_shows_cloud_models_disabled_with_no_key_when_usableCloudModels_is_empty`.
  - `card_saves_without_toast_when_the_notifier_has_no_success`.
  - `kc_explanation_renders_without_extras_and_passes_topic_and_text_to_extras`.
  - `missingAppKeys_lists_the_six_speech_keys_for_an_empty_app_file`.
  - Copy Auditus' `speech-cards-no-address.guard.spec.ts` as `src/guards/speech-cards-no-address.guard.spec.ts` (no card shows an address or key field), and the specs of `error-key.helper`, `load-answer.helper`, `microphone-access.service`, `microphone-failure.helper`.
  - `storage_keys_with_prefix_auditus_dot_equal_distills_keys` (`auditus.speech-pause-ms`, `auditus.talk-mode`, `auditus.audio-input-device`, `auditus.audio-input-label`, `auditus.expandedExplanations`).
- [x] **Step 2: Run** `cd CogiArt.Common.Ui && npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying the Auditus files; `ToastService` → `KC_NOTIFIER`, `ExplanationComponent` → `kc-explanation`, `StorageKeys` → prefixed `KcStorageKey`, `ApiRoutes` → `KC_API_BASE` + `speech-routes.constants.ts`.
- [x] **Step 4: Run** `npx ng test --watch=false` and `npx ng lint` → PASS (guards: product name, style tokens, i18n catalogue, one type per file).
- [x] **Step 5: Commit** `feat(ui): core helpers and speech settings card`, push.

### Task 5: Name list (glossary): API endpoints and card

**Files:**
- Create: `Speech/Glossary/` remaining files (`SpeechGlossaryInputRule`, write outcome, inputs/summaries, `SpeechGlossaryService`, `SpeechGlossaryErrorTexts`);
  UI `speech/glossary/*`, `speech/shared/data-speech-glossary.service.ts` + glossary models/constants/helpers.
- Modify: `SpeechEndpoints.cs` (+ glossary routes), `speech/index.ts`, speech i18n files.
- Test: `Speech/SpeechGlossaryServiceTests.cs`, `Api/SpeechGlossaryEndpointTests.cs`, UI `speech-glossary-card.component.spec.ts`,
  `speech-glossary-page.service.spec.ts`, `data-speech-glossary.service.spec.ts`, `speech-glossary-failure.helper.spec.ts`, `speech-glossary-mishearings.helper.spec.ts`.

**Interfaces:**
- Consumes: `ISpeechGlossaryRepository`, `SpeechGlossaryLimits`, `KcSpeechOptions.BuiltInGlossary` (Task 1); `SpeechGlossaryRule` (Task 2); core UI from Task 4.
- Produces: `GET api/speech/glossary` Read → `{ builtIn: [{term, mishearings}], own: [{id, term, mishearings}] }` (built-ins merged per term, ordered by term);
  `POST` Write → 201 + entry; `PUT {id}` **Destructive**; `DELETE {id}` **Destructive** (Auditus requires an unrestricted session for both; the
  `KcEndpointKind.Destructive` doc becomes "removes or rewrites stored data"). 400 keys `Term`/`Mishearings`, 409 full (100 entries), 404 unknown, body limit 16384.
  `<kc-speech-glossary-card>`.

- [x] **Step 1: Write the failing tests:** port Auditus `SpeechGlossaryApiTests` (13) with the built-ins from the test host options, the five
  UI specs; new `The_glossary_endpoints_report_Read_Write_Destructive_Destructive` and `An_app_without_built_ins_lists_an_empty_built_in_line` (card hides the line).
- [x] **Step 2: Run** `dotnet test CogiArt.Common.slnx --filter "FullyQualifiedName~Glossary"` and `npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying the three Auditus handlers into `SpeechGlossaryService` and the card/page/data services.
- [x] **Step 4: Run** both suites and `npx ng lint` → PASS.
- [x] **Step 5: Commit** `feat: speech name list endpoints and card`, push.

### Task 6: Microphone test card, media services and SpeechInputController

**Files:**
- Create: the rest of `speech/media/*` (capture, playback), `speech/microphone/*`, `speech/input/*`, remaining `speech/shared` helpers (`audio-*`, `wav-encoder`, `quiet-recording`,
  `voice-activity` without the barge-in functions, `recording-voice`, `handheld-device`, `microphone-message`, `audio-device-id`, `audio-device-label`).
- Modify: `speech/index.ts`, speech i18n (`settings.speech.microphone.*`, `assistant.microphone.nothing-recognised`, new `settings.speech.microphone.permission-reset`).
- Test: Auditus specs `microphone-test.service.spec.ts`, `speech-microphone-test-card.component.spec.ts`,
  helper specs; `speech-input.controller.spec.ts` (from `assistant-microphone.service.spec.ts` without barge-in and listening cases), `kc-hold-to-talk.directive.spec.ts`.

**Interfaces:**
- Consumes: `DataSpeechService.transcribe`, `DataSpeechService.status`, `SpeechInputPreferencesService`, `KC_MIC_PERMISSION_RESET`, `KC_SPEECH_INPUT_HOOKS`, `KC_EXPLANATION_EXTRAS` (Task 4).
- Produces:
  - `<kc-speech-microphone-test-card>`: Auditus card; the inline explain icon is the extras with `topic 'microphone'`, `text null`; when
    `KC_MIC_PERMISSION_RESET` is provided and the permission check failed with `denied`, an icon command calls it and then reruns the check.
    Transcribes without `correct` (answer `skipped`, nothing marked).
  - `SpeechInputController` (`@Injectable()`, the app provides it where its bar lives): signals `status`, `available`, `phase`, `level`,
    `messageKey`, `messageParams`, `talkMode`, `talkModeOffered`, `lastCorrection: Signal<SpeechCorrection | null>`, `uncorrected: Signal<boolean>`
    (true for `uncorrected-timeout|uncorrected-error`); methods `refresh()`, `press()`, `toggle()`, `talk()`, `endTalk()`, `cancel()`, `clearMessage()`;
    `transcripts: Subject<RecognisedSpeech>` with `RecognisedSpeech { text; beforeCleanup: string | null; correction: SpeechCorrection }`.
    Behaviour = Auditus `AssistantMicrophoneService` minus listening/barge-in; `begin()` calls `hooks?.beforeRecording()` instead of `speech.stop()`;
    sends with `correct = true`; 30 s limit; pause from preferences ends it unless the talk key is held; reads mic id/label from the prefixed storage keys.
  - `[kcHoldToTalk]` directive (Auditus `hold-to-talk.directive.ts`, outputs `talkStart`, `talkEnd`, `talkCancel`) and `TalkKey` constants.

- [x] **Step 1: Write the failing tests:** copy the Auditus specs above; new:
  - `controller_emits_text_before_cleanup_and_correction` and `controller_marks_uncorrected_for_timeout_and_error_not_for_skipped`.
  - `controller_calls_the_before_recording_hook_and_works_without_it`.
  - `mic_card_shows_the_permission_reset_only_with_the_port_and_reruns_the_check_after_it`.
  - `a_missing_chosen_microphone_falls_back_to_the_default_and_names_it` (kept from Auditus) and `a_muted_microphone_sends_nothing`.
- [x] **Step 2: Run** `npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** by copying; no Tauri code; no barge-in, no playback queue (S2).
- [x] **Step 4: Run** `npx ng test --watch=false` and `npx ng lint` → PASS.
- [x] **Step 5: Commit** `feat(ui): microphone test card and headless speech input controller`, push.

### Task 7: Demo with fake Klacks.Stt, fake cleanup and fake correction; fresh clone

**Files:**
- Create in `demo/CogiArt.Common.Demo.Api/`: `FakeStt/FakeSttEndpoints.cs` (maps below `/fake-stt/`: `GET health` 200, `GET v1/models`
  `{"data":[{"id":"parakeet-tdt-0.6b-v3-int8"},{"id":"ribbon-1-int8"}]}` in Klacks.Stt's shape as read by `LocalSpeechModelList`, `POST v1/audio/transcriptions`
  → `{"text": <fixed demo sentence per language containing one demo mishearing>}`, refuses a request with an `Origin` header),
  `FakeStt/FakeCleanupEndpoints.cs` (below `/fake-cleanup/`: `GET health`, `POST v1/chat/completions` → removes German fillers "äh", "ähm"),
  `FakeStt/DemoCorrectionModel.cs` + `DemoCorrectionModelResolver.cs` (`ISpeechCorrectionModel`: capitalises the first letter and ends with a
  full stop; `Demo:Speech:CorrectionMode` = `fix` (default) | `slow` (waits 10 s → `uncorrected-timeout`) | `off` (resolver null → `skipped`)),
  `DemoSpeechBuiltIns.cs` (two neutral demo names with mishearings), new migration `Migrations/<timestamp>_Speech.cs` (`dotnet ef migrations add Speech`).
- Modify: `Program.cs` (bind `Demo:Speech` into `options.Speech`, `LocalSttUrl` `http://127.0.0.1:5180/fake-stt/`, `CleanupUrl`
  `http://127.0.0.1:5180/fake-cleanup/`, register the resolver, `ConfigureHttpJsonOptions` with `JsonStringEnumConverter`,
  `MapCogiArtCommonSpeech` with the demo header filter on every non-Read kind), `appsettings.json`, `DemoDbContext` (nothing beyond `ApplyCogiArtCommonConfigurations`).
- Modify in `demo/CogiArt.Common.Demo.Ui/`: `tsconfig.json` + `tsconfig.app.json` paths for `@angular/common`, `@angular/core/rxjs-interop`,
  `@fortawesome/angular-fontawesome`, `@fortawesome/free-solid-svg-icons` (type file + browser file, like the four existing), `package.json`
  (+ the two FontAwesome packages, versions as the library) and `package-lock.json` (regenerated with `npm install`, committed, or the
  fresh-clone `npm ci` fails), settings page (section "Sprache" with the three cards and a small input-bar sample
  using `SpeechInputController` + `kcHoldToTalk` that shows the text and the uncorrected mark), `app.config.ts` (`micPermissionReset` demo
  callback that only logs a demo notice), i18n files with the six required speech keys (neutral demo wording, all four languages).
- Test: `demo/.../src/i18n/demo-translations.spec.ts` (+ `SPEECH_REQUIRED_APP_KEYS`), `settings-page.component.spec.ts` (renders the three cards),
  `CogiArt.Common.Api.Tests` unchanged.

- [x] **Step 1: Write the failing tests:** demo translations contain every `SPEECH_REQUIRED_APP_KEYS` key in de/en/fr/it; settings page renders `kc-speech-settings-card`, `kc-speech-glossary-card`, `kc-speech-microphone-test-card`.
- [x] **Step 2: Run** `cd demo/CogiArt.Common.Demo.Ui && npx ng test --watch=false` → FAIL.
- [x] **Step 3: Implement** the files above; migrate `cogiart_common_demo` at start as before.
- [x] **Step 4: Verify by running:** demo API + `ng serve`; in a browser on PC 2 (Playwright + Edge headless if the Chrome extension is absent,
  as in slice 1): switch speech off/on, choose Ribbon (status Ready), see cloud models disabled "no key", add/change/delete a name, run the mic
  check (headless: fake media stream via `--use-fake-device-for-media-stream`), record and transcribe → demo sentence with the name corrected,
  `correction` corrected; `CorrectionMode=slow` → uncorrected mark after ≈3 s; check `speech_setting` and `speech_glossary_entry` rows by psql.
  Then `pwsh scripts/verify-fresh-clone.ps1 -Source C:\Repos\CogiArt.Common -Ref HEAD` → exit 0.
- [x] **Step 5: Commit** `feat(demo): speech cards with fake Klacks.Stt, cleanup and correction`, push; run `pwsh scripts/verify-fresh-clone.ps1` (origin/main) → exit 0.

### Task 8: README and decisions

- [x] **Step 1:** README: status row S1 → done; integration additions: `options.Speech` binding (Auditus binds `Auditus:Speech`), the ports
  (`ICloudSpeechProviderSource`, `ISpeechCorrectionModelResolver`, `ISpeechCorrectionModel`, `ISpeechGlossaryNameSource`, `ILlmUsageMeter`,
  `BuiltInGlossary`) with Auditus' intended implementation in one line each, `MapCogiArtCommonSpeech` kinds table, `JsonStringEnumConverter`
  via `ConfigureHttpJsonOptions`, UI `micPermissionReset`, `speechInputHooks`, `SPEECH_REQUIRED_APP_KEYS`, `SpeechInputController` + `kcHoldToTalk`,
  the four new path-mapping lines, `correction` field and duration log line.
- [x] **Step 2:** `docs/interfaces-proposal-2026-12-17.md` section 8: add "8.4 S1 as built" (the decisions of this plan's open questions as taken).
- [x] **Step 3:** Commit `docs: S1 speech recognition integration guide`, push.

---

## Decisions taken in this plan (open for PC 1, each with the recommendation the plan follows)

1. **Install status without an installer (S3 not built):** `SpeechModelInventory` reads `v1/models` (at most every 30 s), only when the
   status is asked. A listed model is `Ready`. A missing one stays `Installing` (Auditus' start value), so an app without an installer
   shows "wird geladen" until S3. Also, `Explain` reports a refusal of the service as `ModelsInstalling` while the model is unlisted. An
   alternative is a new state `NotInstalled`, but that would change the JSON and Auditus' UI.
2. **`correction` mapping:** see the rules in Task 2. An unchanged answer that the model or cleanup checked counts as `corrected`. A budget
   refusal or a missing model counts as `skipped`. A guard refusal, a leftover pseudonym token or a truncated answer counts as `uncorrected-error`.
3. **Glossary PUT/DELETE use `KcEndpointKind.Destructive`**, because Auditus requires an unrestricted session for both. No fifth kind.
4. **Default correction model = none, so the outcome is `skipped`** (this brief). Section 3 of the proposal said "default LLM model". The
   LLM slice will register a resolver that uses the task `speech-correction` (8.3).
5. **Cloud STT keys:** Auditus reads them from `llm_provider_setting` (`CloudSpeechProviders(ILlmSettingsRepository)`, decrypted by
   `LlmProviderFactory.CreateProvider` on the guarded `cloud-stt` client). The port `ICloudSpeechProviderSource` hands over a configured
   `HttpClient`, so the key never passes through the library and Auditus keeps its private-destination guard.
6. **"Input tokens" in the output cap** = the estimate of the transcript alone (chars / 3, rounded up), not the whole prompt. The cap
   applies to correction and cleanup.
7. **App names in texts:** "Auditus" becomes `{{appName}}`. Six texts are required app keys. Auditus keeps identical wording only if it
   passes `appName: 'Auditus'` or overrides those keys in its own file.
8. **Built-in name list:** comes from `KcSpeechOptions.BuiltInGlossary`. Auditus passes its `SpeechGlossaryBuiltIns.All` unchanged. The
   library ships none, because the list holds product names.

10. **Addresses (PC 1, 2026-12-17, changes Task 1):** the private-address/LAN guard stays in the app. The library checks only the
   shape of `LocalSttUrl` and `CleanupUrl` (`Core/Endpoints/ServiceAddressRule`: absolute http or https, no user info, query or
   fragment, trailing slash); it never blocks or assumes anything about private, LAN or loopback hosts, and plain http to another
   machine is allowed. `ProviderBaseUrlRule` and `LocalModelEndpoint` are not copied; `LocalMachineHostRule` only picks the default of
   spoken replies. `InvalidAddressMessage` = `"Speech LocalSttUrl must be an absolute http or https address without user info, query or fragment."`.
   Auditus must keep its "no key over plain http to another host" and "cleanup only local" checks before it binds the options.
11. **Outbound HTTP (PC 1, 2026-12-17):** all outbound HTTP of the library lives in classes whose names end in `SttClient`,
   `SpeechProviderClient` or `CleanupClient` (Dictor's guard allow-lists them): `LocalSttClient` (health, model list, transcription;
   it also implements `ILocalSpeechModelsClient`, so there is no `LocalSpeechModelsClient`), `CloudSttClient`, `LocalCleanupClient`.
12. **Test clock:** Auditus' tests use their own `ManualTimeProvider`, not `FakeTimeProvider`; the library tests copy it.

13. **Shared post-processing deadline (PC 1, 2026-12-17, changes Tasks 2 and 3):** cleanup and AI correction share ONE deadline of 3 s
   (`SpeechPostProcessingLimits`), counted in `SpeechTranscriptRefiner` from the end of the name list: the cleanup gets all of it, the
   correction what is left, and is not started (outcome `uncorrected-timeout`) when less than 500 ms is left. The refiner cuts every step
   off at its limit with `WaitAsync`, so a model that ignores its cancellation cannot pass the deadline. On any failure the text is the
   recognition with the name list applied (as in Auditus). Auditus gave each step its own 3 s, one after the other (up to 6 s).
   `SpeechCorrectionLimits.ModelTimeLimitSeconds` and `SpeechCleanupServiceLimits.TimeLimitSeconds` are gone.

## Auditus code that conflicts with section 8

- Output caps are fixed (correction 1024, cleanup 512). 8.2 asks for `min(cap, input × 2 + 32)`.
- The transcription answer has no outcome field: correction and cleanup failures are silent, and the bar cannot mark uncorrected text.
- There are no durations in the logs. The corrector and cleaner log only the outcome and the length.
- Cleanup and correction run one after the other: a cleanup that times out (3 s) is followed by the correction (3 s), so the worst case is
  about 6 s after the recognition, not 3 s. **Resolved by decision 13:** the library gives both one shared deadline of 3 s.
- The "slow" hint exists only for the cleanup (5 of the last 10). The correction has none.
- 8.2 says "the raw text is returned" on failure, but Auditus returns the text after the name list. The plan keeps Auditus' behaviour.
- The corrector depends on Auditus' pseudonymisation (`PseudonymTokenShape` leftover check), its daily budget (`AssistantUsageMeter`) and
  its default model (`IAssistantLlmResolver`). All three move behind ports.
- `SpeechGlossaryBuiltIns` and texts contain product names (Auditus, Dodi, Klacksy).
- Installing (`SpeechModelInstaller`, which also installs the voice model of `SpeechModelIds.All`) is tied to settings writes through
  `SpeechModelInstallTrigger`. S1 drops the trigger; S3 brings it back as install-only and idempotent.
- Proposal section 1 says speech depends on the llm entry. S1 cuts that dependency through ports.
9. **Model id in the duration log:** the line names the recognition model. The correction model (`ISpeechCorrectionModel.ModelId`) is
   the slow one, so the plan adds it as `{CorrectionModelId}` (`none` when none ran). PC 1 to confirm that 8.2 wants both.
