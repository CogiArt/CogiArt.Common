# Klacks.Common: proposed public interfaces (draft for PC 1 review, 2026-12-17)

Source: Klacks.Distill `3e584f76` (read-only clone). Nothing built yet.

## 1. Entry points (UI) and projects (API)

UI (`Klacks.Common.Ui`, path mapping `@klacks/common/<entry>`), dependency direction only downwards:

| Entry | Content | Depends on |
|---|---|---|
| `core` | style tokens + global partials (`standard-styles/*`, `color-themes.scss`), `_page.scss` mixins, settings shell (`kc-settings-page`, `kc-settings-section-header`), preference storage, ports (tokens below), shared helpers (`LoadedResource`, `WriteResult`, `statusOf`, error-key helpers), `kc-explanation` | – |
| `theme` | `ThemeService`, theme options, theme select | core |
| `language` | `LanguageService`, language select, translate loader merge helper | core |
| `appearance` | `kc-appearance-card` (theme + language, the Distill profile card); the app places it (Distill: profile page) | theme, language |
| `llm` | providers card + dialogs, models card + dialogs, sync-log card, page service, data service | core, language |
| `speech` | speech settings card, glossary card, microphone test card, page services, media services | core, language, llm (cloud models need provider keys) |

API (`Klacks.Common.Api`, one folder per area, same split; `Speech` references `Llm`, never the reverse).

## 2. Ports the app fills (UI, Angular `InjectionToken`s)

| Token | Distill fills with | Default |
|---|---|---|
| `KC_NOTIFIER` (success/error toast, translated text) | `ToastService` | none (required) |
| `KC_DIALOG_OPENER` (open modal guarded) | `openGuardedDialog` | plain `NgbModal.open` |
| `KC_EXPLANATION_EXTRAS` (optional read-aloud + explain button rendered in `kc-explanation`) | Dodi speech + explain | none (text only) |
| `KC_STORAGE_PREFIX` | `'distill.'` (keeps `distill.theme`, `distill.language` …) | required |
| `KC_LLM_HOOKS.afterAiStep()` | `ChannelSetupGuideService.offerAfterAiStep()` | no-op |
| `KC_LANGUAGE_HOOKS.changed(lang)` | owner-notification language sync | no-op |
| `KC_APP_TEXT_KEYS` (privacy, intro, readiness, empty-model texts per area) | Distill keys with mail wording | library neutral keys |
| `KC_API_BASE` | `'/api'` | `'/api'` |

App interceptors (CSRF header, cookies) apply because the library uses the app's `HttpClient`.

## 3. Ports the app fills (API)

| Interface | Distill implementation | Library default |
|---|---|---|
| `ISecretProtector` (+ options `Purpose`, Data Protection app name) | existing, purpose `Klacks.Distill.Secrets.v1`, name `Klacks.Distill` (must stay, or stored keys no longer decrypt) | DataProtection impl, purpose from options |
| `ILlmUsageMeter` (can spend / record tokens + web searches) | `llm_usage_day` + daily budget from `distill_setting` | unlimited, no recording |
| `ISpeechCorrectionModelResolver` (model for AI correction + cleanup, optional pseudonymisation) | `IAssistantLlmResolver` | default LLM model, no pseudonymisation |
| `ISpeechGlossaryNameSource` (extra names) | mail sender names | empty |
| `ILlmProviderChangeAudit` (endpoint changed, device + session) | `SignInEventRecorder` | no-op |
| `IUiLanguageChangedHook` | `FollowUiLanguageAsync` (note language) | no-op |
| `ICurrentOwnerId` | constant 1 | constant 1 |
| `ILlmHttpClientCustomizer` (connect guard for private addresses in internet mode) | private-destination guard + approvals | none (LAN allowed) |
| `TimeProvider` | system | system |

Options (no literals in the library): config section names, `ProviderSettingsLocked`, speech `LocalSttUrl` / `ApiKey` /
`CleanupUrl` / `CleanupModel`, extra model ids the installer installs (Distill adds the voice model).

## 4. Endpoints and auth

- Routes stay identical to Distill: `api/speech/{settings,status,transcribe,glossary}`, `api/llm/*`, `api/preferences{,/theme,/language}`.
- Library ships minimal-API mapping per area: `app.MapKlacksCommonLlm(group)`, `MapKlacksCommonSpeech`, `MapKlacksCommonPreferences`.
  Every endpoint carries metadata `KcEndpointKind` = `Read | Write | SecretWrite | Destructive`; the app maps kind → policy
  (Distill: SecretWrite → `DistillUnrestrictedFreshSignIn`, Destructive → `DistillUnrestrictedSession`, provider writes → lock filter).
  The library contains no policy names and no anonymous endpoint.
- No dependency on Distill's mediator: handlers become plain scoped services (the app may wrap them).
- Request/response DTOs unchanged (JSON names identical), enums as strings (app registers `JsonStringEnumConverter`).

## 5. Persistence

- `services.AddKlacksCommon<TContext>(cfg, areas)` where `TContext : DbContext`; repositories use `context.Set<T>()`.
- `modelBuilder.ApplyKlacksCommonConfigurations(areas)` lifts Distill's inline config: tables `llm_provider_setting`,
  `llm_model_setting`, `llm_model_sync_log`, `speech_setting`, `speech_glossary_entry`, `owner_preference`; names, indexes,
  check constraints and keys explicit, identical to Distill.
- Requirement (documented): Npgsql + snake_case naming (raw SQL, `text[]`, `jsonb`, partial unique index).
- The app adds its own foreign keys (Distill: `owner_preference.owner_id → owner_account`).
- Test: library model compared against Distill's model snapshot (table, column, index, constraint names) to prove "no data move".

## 6. i18n

- Keys stay Distill's flat keys (`settings.speech.*`, `speech.*`, `ai-settings.*`, `theme.*`, `profile.settings.*`, `common.*`
  subset), so Distill's translations and guards keep working.
- The library ships `i18n/<area>/<lang>.json` (de, en, fr, it); the app loader merges library files first, app file last (app wins).
- App-specific texts (privacy, intro, budget, readiness, note language hint) are not in the library files; the app must define them,
  a library spec lists the required app keys.

## 7. Open questions (with recommendation)

1. Spoken replies: `spoken_replies`, `reply_voice` share row and DTO with speech recognition. Recommendation: library entity maps
   `speech_setting` without these columns; Distill maps a second entity on the same table (EF table splitting). No data move, voice
   stays Distill.
2. Token budget: the general settings card is budget + start greeting. Recommendation: budget UI and storage stay app-side, library
   uses `ILlmUsageMeter` only; does Pennino need a budget?
3. Theme/language placement: library offers `kc-appearance-card`, app places it (Distill keeps it on the profile page).
4. Pennino: which mediator, user model (single owner id 1?), does it want read-aloud/explain buttons, does it use Npgsql + snake_case?
5. Proof "works like Distill" on PC 2 needs an STT service and an LLM provider. Recommendation: fake STT + local Ollama if available,
   no owner keys; visual reference via side-by-side run of the read-only Distill clone.
