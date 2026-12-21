# CogiArt.Common Durchstich (colour scheme + UI language) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** First working slice of `CogiArt.Common`: theme and UI language as a reusable Angular + .NET library, proven by a demo app
against PostgreSQL 19, so every integration mechanism (path mapping, styles, i18n merge, EF configuration, DI, endpoint policies,
guards, fresh clone) is exercised once before LLM and speech follow.

**Architecture:** Copy (never move) Auditus' preference code from the read-only clone `C:\ReadOnly\CogiArt.Auditus` (`3e584f76`),
strip Auditus couplings behind ports, keep routes, DTO JSON, table/column/constraint names and i18n keys identical. The UI library
is compiled from source by the including app through `tsconfig` path mapping; the API library is a class library the app references.

**Tech Stack:** .NET 10, EF Core 10.0.15, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3, EFCore.NamingConventions 10.0.1, NUnit 4.3.2,
NSubstitute 5.3.0, Shouldly 4.3.0, Microsoft.AspNetCore.Mvc.Testing 10.0.15; Angular ^22.3.0, @ngx-translate/core ^15, Vitest ^4.0.14
(`@angular/build:unit-test`, jsdom), bootstrap ^5.3.3, TypeScript ^6.0.2. Versions = Auditus'.

**Spec:** `docs/interfaces-proposal-2026-12-17.md` (approved by PC 1 on 2026-12-17 with additions listed under Global Constraints) and
the hand-off `docs/superpowers/handoffs/2026-12-17-cogiart-common-shared-settings.md` in the Klacks super-repo.

## Global Constraints

- Repo `C:\Repos\CogiArt.Common`, GitHub `HeribertG/CogiArt.Common`, public, AGPL-3.0-only (LICENSE = Auditus' unchanged GNU text). Push only `main`, no tags, no deploys.
- Never commit to CogiArt.Auditus, CogiArt.Dictor or the super-repo (except the hand-off's "Ergebnis" at the very end).
- First line of every `.cs`/`.ts`: `// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only`, no BOM, then an English summary doc comment (exempt: specs, interfaces/models with only members, barrels).
- One top-level type per file, file name = type name; English comments only; no magic strings/numbers (constants); no text names "Auditus" or "Dictor" inside `CogiArt.Common.Api/` or `CogiArt.Common.Ui/src/`.
- Styles only from the global tokens (copied `standard-styles`), no inline styles.
- No CSRF/header assumption and no policy name in the library; the app decides per `KcEndpointKind`.
- Supported UI languages are an app option (Auditus de/en/fr/it, Dictor de/en); the DB check constraint keeps the full list `de, en, fr, it`.
- `KC_EXPLANATION_EXTRAS` and every other optional port: nothing may be missing or look broken when the app leaves it empty.
- Test database: `Host=localhost;Port=5434;Database=cogiart_common_test;Username=postgres;Password=admin` (env `COGIART_COMMON_TEST_DB` overrides); the test fixture refuses any other database name. Demo database: `cogiart_common_demo`.
- No owner keys, no installs beyond what exists on PC 2.

## Review Focus

1. Library sources resolve bare imports (`@angular/core`, `rxjs`, `@ngx-translate/core`) from the **app's** `node_modules` when the library folder has no `node_modules` of its own (fresh clone, submodule): otherwise two Angular copies or "cannot resolve". Test: Task 4 fresh-clone script.
2. App supports fewer languages (de/en) but the server or the browser copy holds `fr`: UI must fall back to a supported language and the API must refuse `fr` with 400, never store it. Tests in Tasks 2 and 3.
3. First sign-in sends theme and language at once: both values survive (upsert per column). Test in Task 2.
4. App provides no optional port (no explanation extras, no language hook): card renders and works. Test in Task 3.
5. App-specific texts missing: library spec fails listing the required app keys rather than showing raw keys. Test in Task 3.

---

### Task 1: Repository scaffold and guards

**Files:**
- Create: `CogiArt.Common.slnx`, `LICENSE`, `.gitignore`, `.gitattributes` (copy Auditus'), `README.md` (stub: purpose + "integration: see below, filled in Task 5")
- Create: `CogiArt.Common.Api/CogiArt.Common.Api.csproj` (classlib net10.0, `FrameworkReference Microsoft.AspNetCore.App`, EF/Npgsql/NamingConventions packages, `InternalsVisibleTo CogiArt.Common.Api.Tests`, Nullable + ImplicitUsings)
- Create: `CogiArt.Common.Api.Tests/CogiArt.Common.Api.Tests.csproj` + `Architecture/CopyrightHeaderGuardTests.cs`, `Architecture/OneTypePerFileGuardTests.cs`, `Architecture/ProductNameGuardTests.cs`, `Architecture/RepositoryPaths.cs`
- Create: `CogiArt.Common.Ui/package.json`, `angular.json` (one application project `kc-test-host`, used only for `ng test`/`ng lint`), `tsconfig.json`, `tsconfig.spec.json`, `eslint.config.js`, `src/test-host/main.ts`, `src/guards/copyright-header.guard.spec.ts`, `src/guards/one-class-interface-per-file.guard.spec.ts`, `src/guards/product-name.guard.spec.ts`, `src/testing/*` (copied helpers)

**Interfaces:**
- Produces: `RepositoryPaths.ApiSourceFiles` (all `.cs` under `CogiArt.Common.Api/`, without bin/obj); Ui guards scan `CogiArt.Common.Ui/src/**/*.ts` and `demo/**/src/**/*.ts`.

- [x] Step 1: Copy Auditus' `CopyrightHeaderGuardTests` and the one-type rule from `AssistantCodeShapeRules`, re-anchored to `CogiArt.Common.Api/`; ProductNameGuard asserts no file under `CogiArt.Common.Api/` or `CogiArt.Common.Ui/src/` contains `Auditus` or `Dictor` (case-insensitive) outside specs/testing.
- [x] Step 2: Copy Auditus Ui guards `copyright-header.guard.spec.ts` and `one-class-interface-per-file.guard.spec.ts` (+ testing helpers), re-anchored; add `product-name.guard.spec.ts`.
- [x] Step 3: Run `dotnet test CogiArt.Common.slnx` → guards PASS (0 product files). Run `npm ci && npx ng test --watch=false` in `CogiArt.Common.Ui` → PASS.
- [x] Step 4: Create the GitHub repo (`gh repo create HeribertG/CogiArt.Common --public`), commit "chore: scaffold CogiArt.Common with guards", push `main`.

### Task 2: API area "Preferences" (theme + UI language)

**Files:**
- Create under `CogiArt.Common.Api/Preferences/`: `OwnerPreference.cs`, `UiThemes.cs`, `UiLanguages.cs`, `PreferenceFieldLimits.cs`, `OwnerPreferenceTables.cs`, `OwnerPreferenceModelConfiguration.cs`, `IOwnerPreferenceRepository.cs`, `OwnerPreferenceRepository.cs`, `OwnerPreferencesSummary.cs`, `OwnerThemeInput.cs`, `OwnerUiLanguageInput.cs`, `OwnerPreferenceService.cs`, `OwnerPreferenceErrorTexts.cs`, `PreferenceRoutes.cs`, `PreferenceEndpoints.cs`
- Create under `CogiArt.Common.Api/Core/`: `KcEndpointKind.cs`, `ICurrentOwnerId.cs`, `SingleOwnerId.cs`, `IUiLanguageChangedHook.cs`, `NoUiLanguageChangedHook.cs`, `CogiArtCommonOptions.cs`, `CogiArtCommonServiceCollectionExtensions.cs`, `CogiArtCommonModelBuilderExtensions.cs`
- Test: `CogiArt.Common.Api.Tests/Preferences/OwnerPreferenceServiceTests.cs`, `Integration/TestDatabase.cs`, `Integration/TestDbContext.cs`, `Integration/OwnerPreferenceRepositoryTests.cs`, `Integration/OwnerPreferenceModelNameTests.cs`, `Api/PreferenceEndpointTests.cs`, `Api/TestHost.cs`

**Interfaces:**
- Produces:
  - `enum KcEndpointKind { Read, Write, SecretWrite, Destructive }`
  - `IServiceCollection AddCogiArtCommon<TContext>(this IServiceCollection, Action<CogiArtCommonOptions>?) where TContext : DbContext` (registers repository over `TContext`, service, default ports via `TryAdd`, `TimeProvider.System` via `TryAdd`)
  - `ModelBuilder ApplyCogiArtCommonConfigurations(this ModelBuilder)` (owner_preference only in this task)
  - `IEndpointRouteBuilder MapCogiArtCommonPreferences(this IEndpointRouteBuilder, Action<IEndpointConventionBuilder, KcEndpointKind> configure)`: GET `api/preferences` (Read), PUT `api/preferences/theme` (Write), PUT `api/preferences/language` (Write)
  - `CogiArtCommonOptions.SupportedUiLanguages : IReadOnlyList<string>` (default `UiLanguages.All`)
  - `ICurrentOwnerId { int Value { get; } }`, `IUiLanguageChangedHook { Task OnChangedAsync(string language, DateTime changedUtc, CancellationToken) }`
- Wire values identical to Auditus: GET → `{"theme": string|null, "language": string|null}`; PUT body `{"theme": "..."}` / `{"language": "..."}`; 204 on success; 400 `ValidationProblem` with key `Theme`/`Language` and the texts of Auditus' `OwnerPreferenceErrorTexts`.
- DB names identical to Auditus snapshot: table `owner_preference`, PK `pk_owner_preference`, columns `owner_id` (int, never generated), `theme` varchar(16) null, `ui_language` varchar(2) null, `updated_utc` timestamptz; check constraints `ck_owner_preference_theme` = `theme IS NULL OR theme IN ('light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed')`, `ck_owner_preference_ui_language` = `ui_language IS NULL OR ui_language IN ('de', 'en', 'fr', 'it')`. No FK (the app adds it).

- [x] Step 1: Write failing tests:
  - `OwnerPreferenceServiceTests`: `UpdateTheme_unknown_returns_false_and_stores_nothing`; `UpdateLanguage_outside_SupportedUiLanguages_returns_false` (options `["de","en"]`, input `"fr"`); `UpdateLanguage_calls_hook_once_with_language_and_time`.
  - `OwnerPreferenceRepositoryTests` (PostgreSQL): `SaveTheme_then_SaveLanguage_keeps_both`; `Parallel_first_saves_keep_both_values` (theme and language concurrently on an empty table).
  - `OwnerPreferenceModelNameTests`: table, PK, column names/types and both check constraint names + SQL equal the values above.
  - `PreferenceEndpointTests` (TestServer, `configure` records kinds): GET empty → `{"theme":null,"language":null}`; PUT theme `dark` → 204 then GET shows it; PUT theme `pink` → 400 with error key `Theme`; PUT language `fr` with supported `["de","en"]` → 400 key `Language`; the recorded kinds are `[Read, Write, Write]`.
- [x] Step 2: Run `dotnet test --filter Preferences|OwnerPreference|PreferenceEndpoint` → FAIL (types missing).
- [x] Step 3: Implement by copying Auditus' controller/handlers/repository logic into the files above; handlers become `OwnerPreferenceService` methods `Task<OwnerPreferencesSummary> GetAsync(ct)`, `Task<bool> UpdateThemeAsync(OwnerThemeInput, ct)`, `Task<bool> UpdateUiLanguageAsync(OwnerUiLanguageInput, ct)`; owner id from `ICurrentOwnerId`, time from `TimeProvider.GetUtcNow().UtcDateTime`; raw upsert SQL as in Auditus; `TestDatabase` copies Auditus' fixture pattern (`EnsureCreated` on `TestDbContext` with snake_case, truncate `owner_preference` per test).
- [x] Step 4: Run `dotnet test CogiArt.Common.slnx` → all PASS.
- [x] Step 5: Commit "feat(api): preferences area (theme, UI language) with ports and endpoint kinds", push.

### Task 3: UI entries core, theme, language, appearance

**Files:**
- Create `CogiArt.Common.Ui/src/core/`: `index.ts`, `styles/standard-styles/*` (copy all of Auditus' `src/assets/standard-styles`), `styles/_page.scss`, `styles/_layout.scss`, `kc-tokens.ts` (`KC_STORAGE_PREFIX`, `KC_API_BASE` default `'/api'`, `KC_SUPPORTED_LANGUAGES`, `KC_APP_NAME`, `KC_NOTIFIER`, `KC_LANGUAGE_HOOKS`, `KC_EXPLANATION_EXTRAS`), `preference-storage.service.ts`, `http-status.helper.ts`, `http-status.constants.ts`, `translations/kc-translate-loader.ts`, `translations/kc-translation-sources.ts`
- Create `src/theme/`: `index.ts`, `theme-options.constants.ts`, `theme-mode.type.ts`, `theme-option.interface.ts`, `theme.service.ts`, `i18n/{de,en,fr,it}.json` (`theme.*`)
- Create `src/language/`: `index.ts`, `ui-languages.constants.ts`, `ui-language.type.ts`, `primary-language-subtag.helper.ts`, `language.service.ts`
- Create `src/appearance/`: `index.ts`, `owner-preferences.interface.ts`, `update-theme-request.interface.ts`, `update-language-request.interface.ts`, `data-preferences.service.ts`, `preference-write-queue.ts`, `preference-sync.service.ts`, `appearance-card.component.{ts,html,scss}`, `i18n/{de,en,fr,it}.json` (`profile.settings.title`, `.theme`, `.language`, `.server-hint`, `.preferences-load-error`, `.preferences-save-error`; the last two take `{{appName}}` instead of "Auditus"), `required-app-keys.constants.ts` (`profile.settings.language-hint`)
- Specs next to each file (copied from Auditus and adapted), plus `src/guards/style-tokens-only.guard.spec.ts`, `src/guards/i18n-catalogue.guard.spec.ts` (same four languages per area file, sorted keys, no empty text, placeholders identical)

**Interfaces:**
- Consumes: routes and JSON of Task 2.
- Produces (path mapping `@cogiart/common/<entry>` → `CogiArt.Common.Ui/src/<entry>/index.ts`):
  - `@cogiart/common/core`: tokens above; `provideCogiArtCommon(config: CogiArtCommonConfig): EnvironmentProviders` with `CogiArtCommonConfig { storagePrefix: string; appName: string; supportedLanguages: readonly UiLanguage[]; apiBase?: string; notifier: KcNotifier; languageHooks?: KcLanguageHooks; explanationExtras?: Type<unknown> }`; `kcTranslateLoader(appLoader: TranslateLoader): TranslateLoader` (merges library area JSONs, loaded by dynamic `import()`, first, app file last; app wins).
  - `@cogiart/common/theme`: `ThemeService { theme: Signal<ThemeMode>; start(): void; setTheme(mode: ThemeMode): void }`, `THEME_OPTIONS`.
  - `@cogiart/common/language`: `LanguageService { language: Signal<UiLanguage>; start(): Observable<unknown>; setLanguage(l: UiLanguage): void }` (falls back to the first supported language when stored/browser language is not supported; `en` if supported, else first).
  - `@cogiart/common/appearance`: `PreferenceSyncService { failures: Observable<string>; load(): void; changeTheme(t): void; changeLanguage(l): void }`, `<kc-appearance-card>` (Auditus markup/classes/ids with `kc-` prefix instead of `profile-custom-setting-`, language list = supported languages, calls `languageHooks.changed(lang)` if given).
- Storage keys: `${storagePrefix}theme`, `${storagePrefix}language` (Auditus passes `'auditus.'`).

- [x] Step 1: Copy and adapt specs first: theme (stored known, stored unknown → system preference), language (`fr` stored with supported `['de','en']` → falls back, no write), sync (Auditus' reconcile cases), card (renders 8 themes, only supported languages, change calls sync + optional hook, renders without hook/extras), loader (library keys present, app key overrides library key), `required app keys missing → spec lists them` helper `missingAppKeys(appTranslations): string[]`.
- [x] Step 2: `npx ng test --watch=false` → FAIL.
- [x] Step 3: Implement by copying Auditus files; replace `StorageKeys` typing with the prefixed key builder; replace `OwnerNotificationLanguageSyncService` by `KC_LANGUAGE_HOOKS`; `LANGUAGE_DISPLAY_NAMES` stays untranslated as in Auditus.
- [x] Step 4: `npx ng test --watch=false` and `npx ng lint` → PASS (all guards included).
- [x] Step 5: Commit "feat(ui): core, theme, language and appearance entries", push.

### Task 4: Demo app and fresh-clone proof

**Files:**
- Create `demo/CogiArt.Common.Demo.Api/`: `CogiArt.Common.Demo.Api.csproj` (web, `ProjectReference ../../CogiArt.Common.Api`), `Program.cs`, `DemoDbContext.cs` (snake_case, `ApplyCogiArtCommonConfigurations`), `Migrations/*` (`dotnet ef migrations add Initial`), `appsettings.json` (`ConnectionStrings:Default` → `cogiart_common_demo`, Kestrel `http://127.0.0.1:5180`); maps preferences with a demo header policy (`X-Kc-Demo-Request: 1` on writes) to prove the per-kind hook.
- Create `demo/CogiArt.Common.Demo.Ui/`: own `package.json` (Angular deps as Task 1), `angular.json` (styles from `../../CogiArt.Common.Ui/src/core/styles`, `stylePreprocessorOptions.includePaths` to the copied standard-styles), `tsconfig.json` `paths`: `"@cogiart/common/*": ["../../CogiArt.Common.Ui/src/*"]` plus whatever maps bare imports to `./node_modules/*` (find the minimal working form), `proxy.conf.json` → `http://127.0.0.1:5180`, `src/app` page "Settings" with a section header and `<kc-appearance-card>`, own `i18n/{de,en}.json` + `fr`/`it` (demo supports all four) containing `profile.settings.language-hint`.
- Create `scripts/verify-fresh-clone.ps1`: clones `origin/main` into a new folder under `C:\Repos\_verify\<timestamp>`, runs `dotnet test` (needs PG on 5434), `npm ci` + `ng build` + `ng test` in `demo/CogiArt.Common.Demo.Ui` only (no `npm ci` in `CogiArt.Common.Ui`), and `dotnet build demo/CogiArt.Common.Demo.Api`; exits non-zero on any failure.

- [x] Step 1: Build demo API and UI; run both; in a browser on PC 2 switch all 8 themes and 4 languages; reload → values come back from the server; check `owner_preference` row in `cogiart_common_demo`. (2026-12-17: build, run and HTTP/psql check by the implementer; browser check by the lead with Playwright + Edge headless, since the Chrome extension was not connected: 8 themes, 4 languages, no raw keys, a new browser context after reload shows the server values, the only console error is the missing demo favicon.)
- [x] Step 2: Visual check: run the read-only Auditus clone locally (own DB `auditus_readonly_view`, not committed anywhere) and compare its profile card with the demo card in every theme; differences are bugs. (2026-12-17, changed: Auditus was not run. Instead a code comparison: the card markup is identical to Auditus' `profile-custom-setting` apart from the `kc-appearance-` id prefix, the SCSS is identical, and `standard-styles` is identical apart from one comment wording and the app-specific `guide-highlight.scss`. Screenshots of the demo were checked by eye. A pixel comparison next to a running Auditus was not done.)
- [x] Step 3: `scripts/verify-fresh-clone.ps1` → exit 0.
- [x] Step 4: Commit "feat(demo): demo app with appearance card and fresh-clone check", push.

### Task 5: README, report

- [x] Step 1: README: contents, Auditus base commit `3e584f76`, integration steps (submodule at `<app>/common/`, tsconfig paths incl. the bare-import mapping found in Task 4, styles/includePaths, `provideCogiArtCommon`, `kcTranslateLoader`, required app keys, `AddCogiArtCommon<TContext>`, `ApplyCogiArtCommonConfigurations`, FK by the app, `MapCogiArtCommonPreferences` with kind→policy, Auditus values for storage prefix), how to update the pin.
- [x] Step 2: Commit + push; message PC 1 with the commit id.
