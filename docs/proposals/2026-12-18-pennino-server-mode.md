# Proposal: Pennino in server mode on the library (Hosting Server + Auth + Devices, behind nginx on Linux)

Date: 2026-12-18. Written on PC 2 for PC 1, who owns Pennino and plans the work from this. **Analysis only: nothing was built, run
or changed in Pennino.**

- Bases: Pennino `origin/main` = `a22d241` (read-only clone, deleted after writing); library `main` = `46753af`. Pennino pins the
  library at `1b3dc58`, three McpClient-only commits behind `46753af`: Auth, Devices and Hosting Server are all in the pin, so **no pin
  bump is needed** for this work.
- Tags: **[read]** = read in the code at these commits; **[README]** = library README; **[kit]** = `deploy/linux-check/`;
  **[P-plan]** = Pennino's own `docs/plans/2026-12-17-server-mode.md` (PC 1, plan only); **[not verified]** = inference, or something
  only a run would show. DevKnowledge was consulted: it only points to [P-plan], nothing newer.
- Paths: `P:` = `Klacks.Pennino.Api/` at `a22d241`; `U:` = `Klacks.Pennino.Ui/src/app/`; `L:` = `Klacks.Common.Api/`; `R:n` =
  library `README.md` line n.

## 0. Findings that change the plan (read first)

1. **Taking the tables over in place, not replacing them** [read]. Pennino's `owner_account` / `owner_session` already use the library's
   table, index and check-constraint names (`P:Infrastructure/Persistence/OwnerSessionCheckConstraints.cs:14-29` = `L:Auth/AuthTables.cs`),
   the same hasher (`P:Infrastructure/Security/AspNetOwnerPasswordHasher.cs:19`, PasswordHasher V3 default options, as
   `L:Auth/Accounts/AspNetOwnerPasswordHasher.cs`), and the same column types (password_hash varchar(500), token_hash char(64)). The
   library model is a **superset**. The switch swaps the entity types and runs an **additive** migration. The existing owner password
   keeps working; nobody has to set up again. This was read only: EF's model differ was not run [not verified].
2. **Lockout rule** [read]. In server mode the library refuses to start, and refuses every sign-in and every session, while the owner
   row exists without an authenticator (`L:Auth/KcAuthOptions.cs:109`, R:1650). A local Pennino database restored on a server would
   therefore stop the host. There is no Pennino server today, so the safe path is simple (section 2).
3. **Conflict with Pennino's own plan** [P-plan]. The 2026-12-17 plan decided **Caddy, native systemd, no Docker** (the owner's
   "no Docker" for the Distill host, 2026-12-05), Pennino **on the Distill host** (E13) and a **shared** `distill-stt`. This brief asks
   for nginx and Compose with its own Stt. Both cannot hold on the Distill host: Caddy already owns ports 80/443 there. **Owner question
   Q1.** Section 7 gives the Compose blueprint as asked, plus the native mapping. Either way, the library now covers [P-plan] tasks
   A1-A10, A12 and A13 (mode switch, socket, proxy trust, HSTS, Origin rule, `__Host-` cookie, key ring check, setup link, brake,
   sign-in log, sweeper, TOTP/recovery codes, MCP over https). Still Pennino's own: A11 (private-destination guard for model URLs),
   A14 (texts), B1-B7 (deploy/backup) and C1-C5 (shell connect).
4. **Route collision** [read]. `P:Presentation/Controllers/SessionController.cs:29-88` maps `api/session`, `setup`, `login` and
   `logout`, the same paths as `MapKlacksCommonAuth`, which has no per-route opt-out. The controller, its handlers and Pennino's
   session code must go **in the same change** that turns Auth on (list in section 2).
5. **One model for both modes** [read]. `L:Core/KlacksCommonModelCheck.cs:21` checks the Auth and Devices areas against the tables
   too. Auth and Devices are therefore **on in both modes** and use one migration chain. Only `Hosting.Mode` comes from configuration.
   Auth's server behaviour (setup code, required authenticator, `__Host-` cookie) follows `Hosting.IsServer`
   (`L:Auth/KcAuthOptions.cs:107-109`) by itself.
6. **There is no phone client** [read]. The shell has no mobile target and no deep-link plugin (`Klacks.Pennino.Shell/src-tauri/Cargo.toml`,
   `tauri.conf.json`). A phone **browser** needs no Devices at all: it signs in as the owner (password + TOTP). A device token pays off
   only for a native client (Tauri mobile, or an iOS/Android shortcut that posts audio). See section 4 and Q3.

## 1. Configuration (one codebase, mode by configuration)

Today [read]: `P:Program.cs:23` `LocalBindingCheck.ThrowUnlessLoopback` (it refuses anything but a loopback `urls`, so it also refuses a
socket-only host); `:37,71` `InstanceSecret` (HMAC ping for the shell); `:76` own `SecurityHeadersMiddleware`; `:78`
`CanonicalLocalHostMiddleware`; `:79` `RequestGuardMiddleware` (`X-Pennino-Request`, `Sec-Fetch-Site`). In
`P:Presentation/Hosting/PenninoHostingSettings.cs:21-22`, `Mode = Local` is hard-coded and `OriginRuleCookieNames = ["pennino_session"]`.
`P:appsettings.json:2` `Urls=http://127.0.0.1:5090`, `:9` `AllowedHosts`.

**Change (M):** a setting `Pennino:Deployment:Mode = Local | Server` (default `Local`, the [P-plan] name), read **inside** the
`AddKlacksCommon` callback (`P:Program.cs:51-58`); `PenninoHostingSettings.Apply` takes the configuration.

| Setting (server) | Value | Source |
| --- | --- | --- |
| `Hosting.Mode` | `Server` | R:1318 |
| `Hosting.PublicOrigin` | `https://pennino.<domain>` (Q2) | R:1347 |
| `Hosting.UnixSocketPath` | `/run/pennino/api.sock`; `TrustedProxyNetwork` empty; the library binds it (`L:Hosting/HostingServiceCollectionExtensions.cs:33`) | R:1349, R:1552 |
| `urls` / `ASPNETCORE_HTTP_PORTS` | **empty**: the image ships its own `appsettings.json` without `Urls` (as `kit api.Dockerfile`); `ASPNETCORE_HTTP_PORTS=""` | R:1353, R:1555 |
| `Hosting.KeyRingPath` | `/var/lib/pennino/keyring` = `Security:KeyRingPath` | R:1365 |
| `Hosting.DataPaths` + `RequiredDataPaths` | `files` (`Files:Root`, `P:Infrastructure/Files/FileStoreSettings.cs:12`), `upload-temp` (`Files:UploadTempRoot`, `P:Presentation/Hosting/UploadTempSetup.cs:13`), `lo-profile` (`Preview:ProfilePath`, `P:Infrastructure/Preview/PreviewSettings.cs:16`), `setup`; each absolute under `/var/lib/pennino` | R:1371 |
| `Hosting.OriginRuleCookieNames` | `[KcAuthOptions.DefaultCookieName]` (Pennino's `pennino_session` goes) | R:1410 |
| `Auth.Enabled` / `SecretPurpose` / `TotpIssuer` | `true` / `"Klacks.Pennino.Auth.v1"` (new purpose: no TOTP data exists yet; never reuse a purpose under another meaning) / `"Pennino"` | R:1601-1610 |
| `Auth.SetupCodeFile` | `/var/lib/pennino/setup/setup-code.txt` (the setup code is on by itself in server mode) | R:1609 |
| `Devices.*` | `Enabled = true`, `TokenPrefix = "pennino_dev_"` (not `pennino_mcp_`), `Scopes = ["own-orders","all-orders"]`, `DefaultScope = "own-orders"`, `LinkScheme = "pennino"` only once a client registers it, `OriginMode = RefuseAny` | R:1876-1890 |
| MCP | unchanged: `P:Presentation/Mcp/PenninoMcpSetup.cs:25-37` (scopes `own-orders`/`all-orders`, `P:Domain/Constants/McpScopes.cs:12-15`); map with `KcAuthOptions.DefaultSchemeName` instead of the cookie scheme (`:53-54`). `ServerVersion` needs no setting: it is the entry assembly version, `<Version>0.1.0</Version>` (`Klacks.Pennino.Api.csproj:8`, R:968-973) | R:1624 |
| `Speech:LocalSttUrl` / `ApiKey` / `InternalServiceHost` | `http://klacks-stt:8000/`, Pennino's client key, `klacks-stt` (otherwise the library refuses a key over plain http to another host) | R:566-572 |

**Data Protection** (`P:Infrastructure/Security/DataProtectionSetup.cs:29-36`): keep the application name `Klacks.Pennino` and the
folder; add `ProtectKeysWithCertificate` (PKCS#12 from `/run/secrets`, password from the environment) when not on Windows. Today, off
Windows, the keys sit **unencrypted**, which the server check refuses (R:1365). DPAPI stays for Windows/local mode. Renaming the
application name would make every stored LLM key unreadable (purpose `Klacks.Pennino.Secrets.v1`, `:15`).

**Local-only pieces become mode-gated (S):** `LocalBindingCheck`, `InstanceSecret.Publish` (and the `api/instance/ping` route answers
404 in server mode), `CanonicalLocalHostMiddleware`. `SecurityHeadersMiddleware` keeps only `Cache-Control: no-store` in server mode;
its CSP moves to `Hosting.ContentSecurityPolicy`, because "the app's header wins" would otherwise override the library (R:1394, R:1424).
`RequestGuardMiddleware` stays in both modes: the header rule is app-specific, and its `/mcp` exemption still fits. Server mode on
Windows: **not supported** (as [P-plan] 1.2); Windows is the local mode.

**How the modes coexist:** one binary and one database schema. Local mode = today's `appsettings.json` plus Auth (TOTP optional,
no setup code). Server mode = the environment file or image configuration above. Tests: the existing test factory gets a mode
parameter; local tests stay green unchanged, and server-mode tests cover the cookie name, setup code, Origin and host.

**Risk:** a missing `Urls` clear gives a socket next to TCP (start refused: loud, not dangerous). **Test:** start matrix per mode;
the server profile in a container as in the kit.

## 2. Database and migration

**What Pennino has** [read]: `owner_account` (id = 1, password_hash, created_utc, password_changed_utc), `owner_session` (hash of a
32-byte token, idle 48 h, absolute 7 d, at most 10; `P:Domain/Constants/OwnerSessionDefaults.cs:13-17`, the library's numbers), cookie
`pennino_session`, scheme `Cookies`, claim `pennino:sid` (`P:Presentation/Constants/SessionCookie.cs:12-15`,
`P:Presentation/Security/SessionAuthenticationSetup.cs:25-43`, fallback policy = owner session). In-memory `LoginBrake`
(`P:Application/Services/LoginBrake.cs:13`). Anonymous setup while no owner exists
(`P:Application/Handlers/SetupOwnerCommandHandler.cs:29-52`). There is no TOTP, recovery code, sign-in log or persistent brake.

**Change (L, mostly deletions):**
- `PenninoDbContext` (`P:Infrastructure/Persistence/PenninoDbContext.cs`): remove the `OwnerAccounts`/`OwnerSessions` sets and their
  configuration (`:20-22`, `:40-63`); change `:65` to `ApplyKlacksCommonConfigurations(KlacksCommonAreas.Llm | Mcp | Auth | Devices)`;
  point the `owner_preference` foreign key (`:66-70`) at the library's `OwnerAccount` type (same constraint name, so no DDL).
- Delete: `SessionController`, `Login/Setup/SignOutOwnerCommand(+Handler)`, `GetSessionState*`, `OwnerSession{Issuer,Tokens,Validator}`,
  `OwnerCookie{Events,SignIn}`, `OwnerPrincipalFactory`, `OwnerSessionFeature`, `OwnerSessionPolicy`, `SessionAuthenticationSetup`,
  `LoginBrake(+Defaults)`, the Pennino `IOwner*Repository`/`OwnerAccount`/`OwnerSession` types, `OwnerPasswordRules`,
  `OwnerSessionCheckConstraints` (under `P:Application`, `P:Domain`, `P:Infrastructure`, `P:Presentation/Security`). `OwnerProfile` stays (`owner_profile`, no foreign key).
- `Program.cs`: after the migration (`:62-67`) and before the pipeline add
  `if (KcOwnerCommandLine.IsRequested(args)) return await KcOwnerCommandLine.RunAsync(...)` (R:1616); `MapKlacksCommonAuth` and
  `MapKlacksCommonDevices` with `RequireScheme(KcAuthOptions.DefaultSchemeName)` and owner kinds; the fallback policy pins the library
  scheme.
- **Migration `LibraryAuth`**, generated by `dotnet ef migrations add`. Expected: add the `owner_account` columns `protected_totp_secret`,
  `totp_last_step` and `totp_enrolled_utc` plus `ck_owner_account_totp`; add the `owner_session` columns `auth_method`,
  `recovery_restricted`, `device_platform`, `device_browser` (NOT NULL; EF gives existing rows 0/false = `Password`/`Unknown`/`Other`,
  which pass the checks) and `created_ip` plus three check constraints; new tables `owner_recovery_code`, `sign_in_event`,
  `auth_throttle`, `paired_device`, `device_event`, `device_audit_key`. **Gate: the generated file may contain no `DropTable`, no
  `DropColumn` and no `DropForeignKey` on `owner_*`/`mcp_access_token`**; check this by eye and with a test that greps the migration.
  If EF wants to drop anything, fix the model instead (Distill lesson, proposal 2026-12-18 section 2).
- Order: (1) back up the database; (2) apply `LibraryAuth` in local mode on a copy of the owner's database; (3) sign in with the old
  password; (4) only then delete the old code paths in the same release. Rows of `owner_session` survive, but the cookie changes
  scheme, name and claim, so **every open session ends once** (one sign-in again in the shell). Keeping the cookie (`Auth.SchemeName =
  "Cookies"`, `CookieName = "pennino_session"`, `SessionClaimType = "pennino:sid"`) is possible but unproven and only buys one
  sign-in. Recommendation: accept the one sign-in.

**Owner carry-over (recommendation):** local mode keeps the existing password (same hash format, no action). **A new server starts
from an empty database** with the setup link (`--setup-link`, R:1657) and an authenticator at setup. If the owner wants the local
orders on the server: **first set up TOTP in local mode** (the library's TOTP card, optional there), then dump and restore. The server
then starts. If it is forgotten, the server refuses to start and the way out is `--reset-owner --confirm`, which also deletes every
MCP token and cascades `owner_preference` (theme/language) (R:1657). **Risk:** high without the rule, low with it. **Test:**
migration test on a copy (row count of every table before = after; old password signs in); start test "server + owner without TOTP"
= refused with the library's message.

## 3. UI

**Today** [read]: Pennino has its own `presentation/auth/login` and `setup`, `application/session/session.service.ts` (state signal) and
the guards `setup-required`, `signed-in` and `signed-out` (`U:app.routes.ts:12-20,42-50`). `AppPaths.SETUP = 'setup'` already matches
the library's `SetupPagePath` `/setup`.

**Change (M):**
- Login/setup pages: host `KcSignInCardComponent` / `KcSetupCardComponent` from `@klacks/common/auth` inside Pennino's
  `_auth-card.scss` frame. The setup card takes `#code=` from the address and handles the server-mode authenticator step (R:1767).
- Replace `SessionService` with `SessionStateService` (states `SetupRequired`/`SignedOut`/`SignedIn`, plus `serverMode`); rewrite the
  three guards on it; call `load()` after a 401.
- Settings: `KcTotpCardComponent` (QR, recovery codes once, renew), `KcSignInLogCardComponent`, `<kc-device-card>`,
  `<kc-device-events-card>` (R:1973-1982). The device cards show only when `serverMode` is true (Q3).
- Step-up: library cards open `KcStepUpFormComponent` themselves when the API answers 403 `X-Kc-Fresh-Sign-In`. The pairing-code route
  leaves that to the app (`KC_ERROR_HANDLED_BY_APP`, R:1979), so Pennino needs one step-up dialog and must wire it there. Whether the
  MCP token card also needs it: [not verified].
- Recovery-restricted session: the library cards show `errors.recovery-restricted` by themselves. Pennino's own pages (release,
  discard, profile) use `isRecoveryRestricted(error)` from `@klacks/common/core` for a toast (R:1736-1743).
- App keys: `devices.app.client-name` (e.g. "Pennino Mobil"/"Pennino Mobile"), `devices.app.scope-explanation`,
  `devices.scope-name.own-orders` / `.all-orders` (de/en). The library ships de/en/fr/it texts; Pennino loads de/en.
- Package: `uqr` 0.1.3 exact in `package.json` plus both tsconfig path lists (R:1773).
- **Risk:** Pennino's UI guard specs (`cookie-only-session`, `no-autofill-secret-fields` for the code inputs) may flag library fields
  [not verified]. **Test:** `ng test` plus one E2E run: setup with code and TOTP, sign-in, step-up, revoke a device.

## 4. The phone

**What "paired client" means for Pennino** (proposal, Q3). The useful phone jobs are to dictate a new order on the go, answer
Pennino's question on an open order, and see whether a draft is ready (preview). **Releasing, discarding, downloading filings,
settings, LLM keys, MCP tokens and devices stay owner-session-only**: a device token cannot do a step-up, and release is the final act.

Device routes, Pennino's own, as **minimal-API endpoints** (all Pennino routes today are MVC controllers; `RequireDevice` is an
endpoint convention, `L:Devices/Auth/KcDeviceEndpoints.cs:20`), calling the existing mediator commands:

| Route | Scope | Uses |
| --- | --- | --- |
| `POST api/device/orders/dictation` (WAV ≤ 10 MB, `SpeechRules.MaxAudioBytes`) | `own-orders` | public `SpeechTranscriptionService.TranscribeAsync` (`L:Speech/Transcription/SpeechTranscriptionService.cs:51`), then the order command; answers order id + state, not the draft |
| `POST api/device/orders` (text, ≤ 256 KB, `P:Presentation/Constants/OrderRequestLimits.cs:11`) | `own-orders` | order command |
| `POST api/device/orders/{id}/messages` | `own-orders` | message command, only for orders this device started |
| `GET api/device/orders`, `GET api/device/orders/{id}` | `own-orders` | list/state, filtered to the device's own orders (as `McpOrderVisibility`) |
| `GET api/device/drafts/{id}/preview.pdf` | `all-orders` only | preview (Q3: the owner may want even less) |

- An order needs an origin column "device id" (like the MCP origin, `P:Application/Mcp/McpToolOrigins.cs`) so `own-orders` can
  filter: a small migration.
- These routes run synchronously as long as the web routes (up to 120 s of planning, `P:Infrastructure/Llm/LlmPlanDefaults.cs:17`,
  plus 60 s of preview). A phone on mobile data should rather get 202 + polling. **This needs a decision**: [not verified] whether
  the order command can run as a job like the MCP jobs.
- The phone client must send `X-Pennino-Request: 1` (Pennino's write rule, `P:Presentation/Middleware/RequestGuardMiddleware.cs:36`)
  and no `Origin` (`RefuseAny`). It stores the token in the OS keystore. The deep link `pennino://pair?server=..&code=..` works only
  once a client registers the scheme; until then the owner types the code.
- **Not allowed from a device:** every owner route (the library guard `DevicesGuards.EndpointViolations` enforces this; add it as a
  Pennino test), `/mcp` (the device token is not an MCP token), and pairing another device.
- **Sizes:** API M (routes, origin column, tests); the client itself L and undefined (no code exists). **Phone-browser alternative:**
  0 API work. The UI must work on a narrow screen, and recording in mobile Safari/Chrome posting to `api/speech/transcribe` is
  [not verified]. Recommendation: **start with the phone browser** (owner session, TOTP) and build device routes only when a
  native client is decided.

## 5. nginx (from the kit, Pennino deltas)

Take `kit nginx/kc-app.conf` (R:1479-1548) verbatim: catch-all 444/421, `Host $host`, `X-Forwarded-For $remote_addr` and
`-Proto $scheme` **overwritten**, `X-Forwarded-Host ""`, `Forwarded ""`, no security headers in nginx, the `= /mcp` block with
buffering off both ways and 75 s. Pennino deltas, **all unproven** (the kit proved the demo, not these sizes):

```nginx
upstream pennino_api { server unix:/run/pennino/api.sock; keepalive 16; }
# server block as kit, server_name pennino.<domain>; client_max_body_size 1m; default timeouts as kit
location ~ ^/api/orders(/[0-9a-f-]{36}/messages)?$ {        # multipart: 5 x 10 MB + 1 MB framing (AttachmentRequestLimits.cs:15)
    client_max_body_size 52m;  client_body_timeout 60s;
    proxy_read_timeout 240s;   proxy_send_timeout 240s;      # 120 s planning + render + 60 s preview (api.md:109)
    proxy_pass http://pennino_api;
}
location ~ ^/api/drafts/[0-9a-f-]{36}/(placeholders|release)$ { proxy_read_timeout 120s; proxy_pass http://pennino_api; }
location = /api/speech/transcribe { client_max_body_size 11m; proxy_read_timeout 120s; proxy_pass http://pennino_api; }
location ^~ /api/device/orders { client_max_body_size 11m; proxy_read_timeout 240s; proxy_pass http://pennino_api; }  # only with section 4
location = /mcp { include /etc/nginx/pennino/mcp-allow.conf;   # allow <owner/agent addresses>; deny all;  (Q4)
    include /etc/nginx/kc/kc-mcp-proxy.conf; proxy_pass http://pennino_api; }
```

- Server-Sent Events: Pennino has **none of its own** (no `text/event-stream` in `P:` or `L:`); only `/mcp` streams. Voice output
  (`api/speech/synthesize`, ≤ 4 MB) passes through the default block.
- The API's own limits stay the real gate (`[RequestSizeLimit]` on the controllers, `P:Presentation/Controllers/OrdersController.cs:24,46,68`).
  nginx just refuses earlier. `proxy_request_buffering` stays on for the uploads (nginx spools to disk and Kestrel gets the body fast).
- Pairing needs the forwarded client address, otherwise 400 `AddressUnknown` (R:1931). The kit's header lines give it.
- **Test:** extend `check.sh` with a 40 MB multipart (expect no 413 from nginx, the API answers), a delayed upstream at 200 s (no
  504 on `/api/orders`, 504 at 75 s on `/mcp`), and `/mcp` from a non-allowed address = 403.

## 6. Klacks.Stt and LibreOffice on Linux

- **Stt** [P-plan, second-hand]: a .NET service with a Docker image. It refuses any `Origin`, its `AllowedHosts` default contains
  `klacks-stt`, the limit is 25 MB and 2 parallel jobs, about 1.45 GiB RAM. In Compose: service `klacks-stt` on the internal
  network only, no published port, the image pinned to `deploy/stt-version` of Klacks.Api (the image name `ghcr.io/heribertg/klacks-stt`
  is [not verified]). Pennino gets a **client** key (Stt `ClientKeyFile`), never the admin key (`Speech:InstallKey` stays empty unless
  the owner wants model installation from the UI). Models go in a volume. On the Distill host instead: use `distill-stt` on loopback
  with Pennino's own client key ([P-plan] section 4; that change belongs to Distill's deploy).
- **LibreOffice** [read: `P:Infrastructure/Preview/LibreOfficePreviewConverter.cs:22` 60 s timeout, kills its own process tree; one
  conversion at a time]: install in the API image `libreoffice-writer-nogui libreoffice-calc-nogui fonts-crosextra-carlito
  fonts-liberation fonts-dejavu-core` (package names on Ubuntu noble [not verified]); `Preview:SofficePath=/usr/bin/soffice`, profile in
  the `lo-profile` volume (writable, owned by the app user). LibreOffice runs as the app user with `no-new-privileges`. No extra
  sandbox: it converts only Pennino's own files ([P-plan] 9.3 item 12). Process-tree kill, profile URL and first start are
  Windows-tested only: **run the four LibreOffice tests in the Linux image** ([P-plan] B6). The image grows by about 400-600 MB
  [not verified].
- **Resources (estimate):** API + LibreOffice about 0.6-1 GB under conversion, Postgres 0.3 GB, Stt 1.45 GiB, nginx < 50 MB. That is
  about 3.5 GB, so a 4 GB VM is tight and **8 GB is comfortable** [not verified, measure under load].

## 7. Deployment blueprint (Compose; the native mapping follows)

| Service | Image / build | Networks | Volumes | Notes |
| --- | --- | --- | --- | --- |
| `init` (one-shot) | tools image as kit | none | sock, keyring, setup, files, lo-profile | folder modes as `kit init.sh`: socket folder `2750 app:proxy-group`, keyring/setup `0700` |
| `postgres` | `postgres:<pinned digest>` | `backend` (internal) | `pgdata` | database `pennino` (the name gate `PenninoDatabaseName` stays); own role, password from a secret |
| `pennino` | `api.Dockerfile` style: SDK build (API + `npm ci` UI into wwwroot) → aspnet:10 noble + LibreOffice | `backend` + `egress` (LLM providers need the internet) | sock, keyring, setup, files, upload-temp, lo-profile, secrets (ro) | `umask 0077`, `ASPNETCORE_HTTP_PORTS=""`, `Production`, `no-new-privileges`, `mem_limit` 1.5g |
| `klacks-stt` | pinned Stt image | `backend` | stt-models | client key file mounted read-only |
| `nginx` | nginx 1.30 as kit | `edge` (ports 80/443 published) | sock (ro), tls (ro), allow file | worker in the proxy group (`user nginx pennino-proxy`) |

UI and API are one service: the UI is built into the API's wwwroot today (`UsePenninoUiFiles`, `P:Program.cs:74,80`), so there is
no separate UI container. TLS: certbot on the host or an ACME container writes into `tls` [not chosen, not verified].
**Backups:** nightly `pg_dump` + tar of `files` + `keyring`, age-encrypted, 14 days, fetched by the owner's PC ([P-plan] 5);
`setup-code.txt` excluded; the key ring certificate and its password live in the password manager (without both, the LLM keys and the
TOTP secret are lost). **Updates:** pinned image tags; before each update a backup is mandatory; `docker compose pull && up -d`. The
migrations run at API start (`P:Program.cs:65`): a failing migration stops the API, the fix is the previous tag plus a restore.
**Native mapping:** systemd unit as R:1465-1468 (`RuntimeDirectory=pennino`, `UMask=0077`, `Group=pennino-proxy`); the same nginx
block (or a Caddy site on the Distill host, Q1); apt LibreOffice; Stt native.

## 8. Packages, risks, owner questions

| # | Package | Size | Depends |
| --- | --- | --- | --- |
| P1 | Library Auth in **local mode**: model switch, `LibraryAuth` migration (no drops), delete own session code, the command line, guard/test rewrite (`SessionApiTests`, `AnonymousEndpointGuardTests`, `AuthorizationSchemePinGuardTests`, `McpSchemeIsolationTests`) | L | – |
| P2 | Recovery gate for MVC controllers: an authorization handler on `OwnerSessionFeature.Of(ctx)?.RecoveryRestricted` (R:1733-1735); allowed: reads, new order, messages, placeholders; refused: release, discard, profile PUT | S | P1 |
| P3 | UI: sign-in/setup cards, `SessionStateService`, guards, TOTP + sign-in log cards, step-up dialog, `uqr` | M | P1 |
| P4 | Mode switch + server plumbing: config, gate the local-only middleware, key ring certificate, data paths, slim security headers, ping 404 | M | P1 |
| P5 | Image (API+UI+LibreOffice), Compose, nginx deltas, Linux run of a Pennino version of `check.sh` + the 4 LibreOffice tests | M | P4 |
| P6 | Backups, update runbook, privacy/help texts (server mode, sign-in log, backups), `docs/api.md`, HANDOFF | S-M | P5 |
| P7 | Devices: area on, device cards, Pennino device routes + order origin column + `EndpointViolations` test | M | P3, Q3 |
| P8 | Phone client (native) | L, undefined | P7, Q3 |
| – | Still from [P-plan]: A11 private-destination guard (needed before an internet server: a model URL may point at the host's own services), shell C1-C5 | M + M | P4 |

**Top risks**
1. **Owner lockout:** a server database with an owner without TOTP stops the host. Fix: rule in section 2 and the start test; last
   resort `--reset-owner`.
2. **Data loss in the migration:** EF drops on type swaps. Fix: the "no drop" gate, a run on a copy, backup first.
3. **Phone token leak:** a leaked `all-orders` token reads every draft preview. Fix: default `own-orders`; no release/download/settings
   from devices; `MaxLifetimeDays` 365 → recommend 90 for phones; the owner revokes from the device card, and a password change revokes
   all devices (R:1941).
4. **MCP over the internet:** in server mode `/mcp` **is reachable from outside** (the library exempts it from the Origin rule and
   gives it its own token sign-in and brakes). A Pennino token can create and revise drafts that cost paid model calls (10 starts
   per token and hour, `P:Domain/Constants/McpDefaults.cs:21`) but never release or send. Recommendation: **on, but `/mcp` behind an
   nginx allow-list** (the owner's addresses + the Regista host); token creation needs a fresh sign-in (default
   `FreshSignInForMcpTokens`). Open it to all only with OAuth (D1).
5. **No proof on Linux for Pennino:** the kit proved the library demo (90/90), not Pennino's uploads, timeouts, LibreOffice or Stt.
6. **One process only:** pairing codes, the TOTP set-up and the brakes live in memory per process (R:1993); never run two API replicas.

**Open owner questions (with recommendation)**
- **Q1 Where and how?** Distill host (Caddy + native, shared Stt, [P-plan]) **or** a VM of its own (nginx + Compose + own Stt, this
  brief). Recommendation: **a VM of its own** (about 8 GB). The proven nginx kit applies 1:1, nothing on the Distill host changes, and
  the "no Docker" rule was about the Distill host. Cost: one more server to run and its Stt RAM.
- **Q2 Host name:** `pennino.klacks-software.ch` needs explicit A/AAAA records (the wildcard points to Klacks production, [P-plan]
  6). That is the owner's step at Hostpoint.
- **Q3 What is the phone?** Recommendation: the phone browser with the owner sign-in first (no Devices code). Device pairing (P7/P8)
  only once a native client is decided. If a device is built: scopes as section 4, and the preview only with `all-orders`.
- **Q4 MCP in server mode:** recommendation as risk 4 (on, allow-list). Alternative: off (404) like Distill until OAuth.
- **Q5 Whole site open or behind an IP allow-list?** With the authenticator now mandatory, [P-plan]'s gate "second factor before the
  allow-list opens" is met by the library. Recommendation: **open site, allow-list only on `/mcp`**. Condition: A11 is done and a
  security review finds 0 critical before the first install.
- **Q6 Recovery-restricted session:** the library blocks password/TOTP changes there (R:1751-1763). Recommendation: keep "block"
  (option 1). A single owner with a lost phone uses `--reset-owner`.

**Not verified in this proposal:** EF's real migration diff; Pennino's UI guard specs against the library cards; nginx sizes and
timeouts for Pennino; LibreOffice and Stt in Linux containers; the Stt image name; RAM figures; recording in a mobile browser; whether
the order command can run as a job for the phone. Nothing was built or run.
