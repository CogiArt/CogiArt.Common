# Klacks.Common

Shared settings building block for the Klacks apps: **four settings areas plus the speech runtime**. The areas are colour scheme,
UI language, language model (LLM) and speech, and each one uses the settings tiles of Distill. Every app compiles the shared parts
into itself, so each app stays buildable and shippable on its own. App names and app-specific texts always come from the including
app; the library never names an app.

- `Klacks.Common.Api/`: .NET 10 class library (entities and EF configurations, services, minimal-API endpoint mapping per area)
- `Klacks.Common.Api.Tests/`: NUnit tests against PostgreSQL (`klacks_common_test`)
- `Klacks.Common.Ui/`: Angular library **sources** with one entry point per area (`@klacks/common/<entry>`) plus their tests. It
  is not a built package: the including app compiles the sources itself.
- `demo/`: demo API + Angular page that include the finished areas. It is the proof of the integration and is not shipped.
- `scripts/verify-fresh-clone.ps1`: clones `origin/main` (or `-Source`/`-Ref`) into `C:\Repos\_verify\<timestamp>`, then runs the
  .NET tests, the demo API build, and `npm ci`, `ng build`, `ng test` and `ng lint` in the demo UI.

Licence: AGPL-3.0-only (see `LICENSE`).

## Status

| Area | API | UI entry | State |
|---|---|---|---|
| Colour scheme + UI language | `Preferences` | `core`, `theme`, `language`, `appearance` | done, demo proven |
| Speech S1: recognition, glossary, AI correction, mic test | – | – | next |
| Speech S2: voice output (TTS, voice choice, spoken replies, mute) | – | – | planned |
| LLM: providers, models, sync log, **model per task** | – | – | planned |
| Speech S3: model install service (install-only, idempotent) | – | – | planned |

**Copy base:** Klacks.Distill `3e584f76`. The code is copied from Distill, not moved, so until Distill includes this module the
same code exists twice. Distill changes to these areas after that commit are listed in the hand-off
`docs/superpowers/handoffs/2026-12-17-klacks-common-shared-settings.md` (Klacks super-repo), section "Distill-Änderungen seit der
Kopie". The integrator diffs against them.

Decisions behind the interfaces: `docs/interfaces-proposal-2026-12-17.md`.

## Integration into an app

The layout below assumes the app repo holds the Angular project and the API project as subfolders, with this repo as a git
submodule at `<app repo>/common/`, with this repo's content directly inside `common/`. If an app nests it one level deeper (e.g.
`common/Klacks.Common/`), every path below gets that extra level (`../common/Klacks.Common/Klacks.Common.Ui/src/*` and so on).

### 1. Submodule

```
git submodule add https://github.com/HeribertG/Klacks.Common.git common
git -C common checkout <commit>      # pin a reviewed commit
git add common && git commit
```

Update the pin with `git -C common fetch && git -C common checkout <new commit>`, then commit the submodule change. **Never run
`npm ci` inside `common/Klacks.Common.Ui`.** If that folder has a `node_modules`, the library resolves its own copy of Angular and the
app ends up with two copies.

### 2. Angular: path mapping (the library uses the app's packages)

The library sources import `@angular/core`, `@angular/common/http`, `@ngx-translate/core` and `rxjs` directly. They live outside the
app folder, so the app must map these imports to **its own** `node_modules`. This is proven by the demo
(`demo/Klacks.Common.Demo.Ui`) and the fresh-clone script:

- `tsconfig.json` (used by `ng test`): only the type files.

  ```jsonc
  "importHelpers": false,
  "paths": {
    "@klacks/common/*": ["../common/Klacks.Common.Ui/src/*"],
    "@angular/core": ["./node_modules/@angular/core/types/core"],
    "@angular/common/http": ["./node_modules/@angular/common/types/http"],
    "@ngx-translate/core": ["./node_modules/@ngx-translate/core/dist/index"],
    "rxjs": ["./node_modules/rxjs/dist/types/index"]
  }
  ```

- `tsconfig.app.json` (used by `ng build`/`ng serve`): the same entries, each with the browser JS file as a second path, e.g.
  `"@angular/core": ["./node_modules/@angular/core/types/core", "./node_modules/@angular/core/fesm2022/core.mjs"]`,
  `"rxjs": [".../rxjs/dist/types/index", "./node_modules/rxjs/dist/esm/index.js"]` (see the demo for all four).
- `angular.json`, serve options: `"prebundle": false`. With prebundling on, the bundle contained Angular twice. This only matters
  for an app that uses `ng serve`; an app without a serve target (e.g. one that builds its UI into the API) needs nothing there.
- `importHelpers: false`, otherwise the library files look for `tslib` next to themselves.

Limits: every new package the library imports needs a line in both tsconfig files, and the JS paths follow the package layout of
Angular 22 and rxjs 7. An npm `file:` dependency with `preserveSymlinks` might be less fragile but has **not** been tried.

### 3. Angular: styles

```jsonc
"styles": ["../common/Klacks.Common.Ui/src/core/styles/kc-global.scss", "<app styles>"],
"stylePreprocessorOptions": {
  "includePaths": ["../common/Klacks.Common.Ui/src/core/styles/standard-styles", "node_modules/bootstrap/scss"]
}
```

`standard-styles` is Distill's token foundation, apart from one wording change in a comment. Distill's
`guide-highlight.scss` (start-greeting guide) is app-specific and stays in Distill. Styles are written only with the global tokens.

### 4. Angular: providers and translations

```ts
provideKlacksCommon({
  storagePrefix: 'distill.',          // keeps existing keys distill.theme / distill.language
  appName: 'Klacks Distill',          // used in texts such as "{{appName}} could not save …"
  supportedLanguages: ['de', 'en', 'fr', 'it'],   // Pennino: ['de', 'en']
  fallbackLanguage: 'de',             // optional, see below
  notifier: AppToastService,          // the app's toast (KcNotifier: error only so far), see below
  apiBase: '/api',                    // optional, default '/api'
  languageHooks: { changed: lang => … },          // optional
  explanationExtras: MyExplainButtons,            // optional, nothing missing when left out
}),
importProvidersFrom(TranslateModule.forRoot({
  loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new AppLoader()) },
})),
```

- `kcTranslateLoader` merges the library's area files (de, en, fr, it) first and the app's file last. Where both have a key, the
  app's text wins.
- Required app keys: the library does not word app-specific texts. Each area exports its list (`APPEARANCE_REQUIRED_APP_KEYS`:
  `profile.settings.language-hint`); `missingAppKeys(appTranslations)` returns the keys an app file lacks. Use it in an app spec.
- All library HTTP calls go through the app's `HttpClient`, so the app's interceptors (CSRF header, cookies) apply.
- Place `<kc-appearance-card>` where the app wants it (Distill: profile page). `ThemeService.start()` and
  `LanguageService.start()` run at app start, and `PreferenceSyncService.load()` runs after sign-in.
- `notifier` takes one of three forms:
  - a ready object: `notifier: { error: key => … }`;
  - a class: `notifier: AppToastService`. The library registers the class and uses the same instance (`useExisting`), so the app's
    toast component and the library share it, and the class can inject what it needs. If the app registers that class itself
    (e.g. a subclass or a value), put its provider after `provideKlacksCommon` or use the factory form;
  - a factory that runs in the injection context: `notifier: { useFactory: () => inject(AppToastService) }`.

  The library shows its own failures through the notifier (failed load or write of the preferences; a 401 shows nothing, because the
  sign-in page takes over). **The app must not subscribe `PreferenceSyncService.failures` to its notifier any more**, or every error
  is shown twice. `failures` stays available for an app that wants to observe the keys for something else.
- `fallbackLanguage` is the UI language used when neither the browser's stored copy nor the browser language is supported. Order:
  stored copy, then browser language, then `fallbackLanguage`. Default: `'en'` if supported, else the first entry of
  `supportedLanguages`. It must be one of `supportedLanguages`; `provideKlacksCommon` throws at once otherwise.
- Known limit: each area's text file per language is a lazy chunk of its own (dynamic `import()`), so the build output contains the
  library's chunks for all four languages, also those the app does not offer (about 1 kB or less each). A chunk is only downloaded when its
  language is used, which never happens for a language outside `supportedLanguages`. Leaving them out of the output would need an
  app-specific build setup and is not done.

### 5. .NET: project, database, services, endpoints

```xml
<ProjectReference Include="..\common\Klacks.Common.Api\Klacks.Common.Api.csproj" />
```

```csharp
builder.Services.AddKlacksCommon<AppDbContext>(o => o.SupportedUiLanguages = ["de", "en"]);
// optional: register own ICurrentOwnerId / IUiLanguageChangedHook / TimeProvider BEFORE this call (TryAdd defaults)

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.ApplyKlacksCommonConfigurations();
    // the app adds its own foreign keys, e.g. owner_preference.owner_id -> owner_account
}

app.MapKlacksCommonPreferences((endpoint, kind) =>
{
    // map KcEndpointKind (Read | Write | SecretWrite | Destructive) to the app's policies and filters
    if (kind != KcEndpointKind.Read) endpoint.RequireAuthorization("AppOwnerSession");
});
```

- Each app keeps **its own DbContext and migrations**. After the first integration, `dotnet ef migrations add` must produce **no**
  change for Distill, because table, column, index and constraint names are Distill's. New apps get the tables with their first
  migration.
- Requirements: Npgsql with snake_case naming (EFCore.NamingConventions), `JsonStringEnumConverter` for enums as strings.
- The library contains no policy names, no CSRF assumption and no anonymous endpoint. Every endpoint carries a `KcEndpointKind`,
  and the app decides what each kind requires.
- Routes and JSON are identical to Distill: `GET api/preferences`, `PUT api/preferences/theme`, `PUT api/preferences/language`.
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

## Development

```
dotnet test Klacks.Common.slnx                       # needs PostgreSQL on localhost:5434 (env KLACKS_COMMON_TEST_DB overrides)
cd demo/Klacks.Common.Demo.Ui && npm ci && npx ng serve    # http://localhost:4300, proxy to the demo API
dotnet run --project demo/Klacks.Common.Demo.Api     # http://127.0.0.1:5180, database klacks_common_demo (migrated at start)
pwsh scripts/verify-fresh-clone.ps1                  # fresh clone of origin/main must build and pass
```

The library's own `Klacks.Common.Ui/package.json` exists only to run its tests and lint (`npm ci && npx ng test` there). Because of
the `node_modules` rule above, do that only in this repo's own checkout, never in an app's submodule.

Code rules: the first line of every `.cs`/`.ts` file is
`// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only`, followed by an English summary doc comment.
Use one type per file and English comments only, with no magic strings or numbers. Guard tests enforce the header, one type per
file, product names and style tokens.
