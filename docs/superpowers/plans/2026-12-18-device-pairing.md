# CogiArt.Common Devices Area (device pairing) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Status:** built 2026-12-18 (tasks 1-9, commits `bf3a963`-`3857d4e`; as built and deviations: proposal 8.16, README section 12). Approved by PC 1 on 2026-12-18 with Q1 (no TV-style device-code flow; a Z16 fallback becomes its own slice if the owner
insists) and Q2-Q10 as recommended, plus three additions (section "PC 1 additions" below). Being built in this order.

## PC 1 additions (2026-12-18, decided)

- **A1 Audit rows** for pairing, rename, revoke (owner, self, all) and a burnt code, in their own table `device_event` (`id`,
  `occurred_utc`, `kind` smallint, `device_id` uuid null, `device_name` varchar(60) null, `ip_hash` character(64) null), never a code
  or token value. `ip_hash` is the lower-hex SHA-256 of the client's address key (IPv4, IPv6 by /64): a pseudonym that lets the owner
  see "same network or not", **not** an anonymisation (an IPv4 can be found by trying all 2^32). Own table instead of `sign_in_event`
  because that table has neither device id nor name and its kind numbers are full (this settles Q5: no new sign-in kinds). Kept 180
  days, swept with the devices. Owner route `GET api/devices/events?page=&pageSize=` (restricted allowed).
- **A2 Last use** written at most once per `LastUsedWriteIntervalSeconds` (default **300**) per device (conditional update), so a
  polling client does not write on every call.
- **A3 Card shows last use and origin:** the device row keeps `last_seen_ip` (varchar(45), the address of the pairing and then of the
  last written use, plain like the Auth sign-in log's address, owner-only) and the bound `origin` (when the Origin mode binds one); the
  card shows "last used <time> from <address>" and the origin, so the owner can spot a stranger.


**Goal:** An opt-in area **Devices**: the owner, signed in with a fresh and unrestricted session, creates a one-time pairing code (shown
in the settings and, when the app names a link scheme, handed to its client through `<scheme>://pair?server=…&code=…`); the client
(e.g. a desktop shell, not part of the library) shows a mandatory confirmation, redeems the code on an anonymous route and receives a
**device token** once; later calls carry it as a bearer on the app's own device routes, limited to one app-declared scope; the owner
lists, renames and revokes devices, a revocation takes effect at the next request. The same flow serves a browser extension (the
reference app's vault pairing) and the second consumer's shell ↔ server link (Z16).

**Architecture:** Port the reference app's **vault pairing** (CogiArt.Auditus `46ed2599`, read-only clone `C:\ReadOnly\CogiArt.Auditus`:
`CreateVaultPairingCodeCommandHandler`, `ExchangeVaultPairingCodeCommandHandler`, `VaultSecretGenerator`, `VaultDefaults`,
`ChannelVaultRepository.ConsumePairingCodeAsync`, `VaultDevice`, `VaultDeviceAuthenticationHandler`, `VaultDeviceAuthSetup`,
`RevokeVaultDeviceCommandHandler`, tests `VaultPairingApiTests`, `VaultDeviceApiTests`, `VaultDeviceAuthenticationHandlerTests`)
app-neutral into `CogiArt.Common.Api/Devices/` and `CogiArt.Common.Ui/src/devices/` (entry `@cogiart/common/devices`, never re-exported
by `core`). Reuse instead of new: the MCP area's token generator and pre-auth brake (extracted to `Core/Tokens/`, MCP unchanged), the
Auth area's session, freshness filter (`RequireFreshOwnerSignIn`), recovery gate (`RequireUnrestrictedOwnerSession`, on `main` since
`daab252`), flood limiter (`KcAuthFloodGate`), sign-in log and owner reset. Minimal APIs, no mediator.

**Correction to the brief:** Auditus' `Infrastructure/LinkedDevices/` are WhatsApp/Signal accounts run by a helper process, not client
pairing (Dictor plan `docs/plans/2026-12-17-server-mode.md` section 11 item 3 says the same). The pairing reference is the vault
extension (`vault_device`). No TV-style device-code flow for clients was found in Auditus; the device-code hits are outbound sign-ins to other services (Microsoft
`MicrosoftDeviceCode*`, Discourse authorisation `NoDeviceCode`), not read in detail.

**Tech Stack:** as MCP/Auth. No new NuGet or npm package.

**Spec:** Dictor design spec `C:\SourceCode\docs\superpowers\specs\2026-12-16-dictor-design.md` section 5.11 (Z16: click in the
settings with a fresh sign-in, one-time code "short-lived, single use, bound to your login", own link scheme with server address and
code, mandatory confirmation in the client with the host name large, https only, token in the OS credential store; fallback: device
code; the device token "can only these routes"), Dictor server-mode plan sections 3.2 (step 2 = slice C6) and 11 item 3, library
backlog `docs/backlog-pc1-2026-12-18.md` (c), README sections 8, 10, 11.

## Global Constraints

- Everything of the earlier plans applies (header line, English summary doc comment, one top-level type per file, no magic
  strings/numbers, no app names in `CogiArt.Common.Api/` or `CogiArt.Common.Ui/src/` outside specs, styles from global tokens only, test
  DB `cogiart_common_test`, demo DB `cogiart_common_demo`). Push only `main`, no tags, no branches; one commit per task; each new test is
  seen failing by an assertion first (a stub makes it compile). `git pull --rebase --autostash` before each push.
- **Opt-in:** `o.Devices.Enabled` (default `false`) inside the `AddCogiArtCommon` callback (probe rule, else
  `KcDevicesOptions.EnabledOutsideCallbackMessage`). Off: nothing registered, `MapCogiArtCommonDevices` throws `AreaNotEnabledMessage`,
  `RequireDevice` throws. Tables only with `CogiArtCommonAreas.Devices = 16`; `CogiArtCommonModelCheck` gets `DevicesWithoutTablesMessage`
  / `DevicesTablesWithoutAreaMessage`.
- **Devices needs Auth** (`DevicesWithoutAuthMessage`, start refusal). Fresh sign-in, the recovery restriction, the session the code is
  bound to, the flood limiter and the sign-in log all live there; an owner scheme argument like `MapCogiArtCommonMcp(ownerScheme)` would
  lose all five. Consequence for the reference app: it keeps its own vault pairing until it switches to the Auth area (README 11). Consequence for the
  second consumer: today it uses the library's MCP area with **its own** cookie scheme (`DictorMcpSetup.cs`:
  `MapCogiArtCommonMcp(CookieAuthenticationDefaults.AuthenticationScheme)`) and its own copied sign-in; its slice C6 therefore needs
  the switch to the library's Auth area first (or Q10).
- **App-supplied names (required when on, no defaults that name an app):** `TokenPrefix` (`^[a-z][a-z0-9_]{1,30}_$`, must differ from
  `o.Mcp.TokenPrefix`), `Scopes` (at least one flat word `^[a-z][a-z0-9_-]{0,49}$`) and `DefaultScope` (one of them). Optional:
  `LinkScheme` (`^[a-z][a-z0-9+.-]{1,31}$`, never `http`, `https`, `file`, `javascript`, `data`, `ws`, `wss`, `mailto`, `about`,
  `blob`; null = no link, the code is typed).
- **Logs and answers:** never a pairing code, its HMAC, a device token, its hash, an `Authorization` header or a device name in a log
  line; ids, kinds, counts, status codes and exception types only. The plain code is in the create answer once (and in the link); the
  plain token in the pair answer once. `ToString()` of every type names the type only. Every route answers `Cache-Control: no-store`.

## Review Focus

1. **Never more than the declared device routes.** The device scheme handler answers `NoResult` unless the endpoint carries
   `KcDeviceEndpointMetadata` (MCP Review Focus 1), also when it is the only scheme. `RequireDevice(scope)` pins the endpoint to the device
   scheme alone plus a scope claim. A start check refuses an endpoint that carries device metadata **and** any owner marker
   (`KcOwnerEndpointMetadata`, `KcRecoveryGateMetadata`, `McpEndpointMetadata`, an Auth route; and a new `KcFreshSignInMetadata` that
   `RequireFreshOwnerSignIn` adds from now on, since today it only adds an endpoint filter that no check can see). Cross
   tests: device token on `/mcp`, `api/session/*`, `api/mcp/tokens`, `api/devices/*` owner routes = 401; cookie and MCP token on a device
   route = 401.
2. **The code is weak (~40 bit), the token strong (256 bit), so they are hashed differently.** Token: SHA-256 lower hex (as MCP). Code:
   HMAC-SHA256 under a key drawn per process, never stored (Auditus `VaultSecretGenerator.HashPairingCode`; regression test like Auditus'
   `A_code_stored_as_its_plain_sha256_…_cannot_be_used`). Compared in fixed time.
3. **A refusal never burns the code, a guess always counts.** Redeem order (Auditus): Origin rule → body shape and name → device limit →
   then the code: the failure counter is raised **before** the comparison (with `CancellationToken.None`), the fifth wrong one burns the
   code. One answer `403 CodeInvalid` for wrong, used, expired, burnt, session ended and no code waiting.
4. **401 belongs to the device token check alone.** A client treats 401 on a device route as "pairing ended" (revoked, expired, owner
   reset); no other refusal on device routes or on the pair route answers 401, and a store fault is a 500, never a 401 (Auditus handler).
5. **Revoke is immediate:** every device request reads the row (indexed by hash); revoke, idle expiry, owner reset and the "ends every
   other session" events are refused at the next request. Long work on a device route calls `KcDeviceService.IsActiveAsync` before it
   persists (MCP job rule).

## Decisions (with reasons)

| # | Topic | Decision | Why |
|---|---|---|---|
| D1 | Code shape | 8 characters, Crockford Base32 without I, L, O, U, shown `ABCD-EFGH`, input normalised (case, spaces, `-`), 32 chars max input | Auditus `VaultDefaults`; typable from a screen, one code for link and typing |
| D2 | Code life | 10 min, single use, **one waiting code per owner** (a new one replaces it), 5 wrong tries burn it, kept **in memory** (a restart ends it; the HMAC key dies with the process anyway) | Auditus numbers; an in-memory pending store has precedent (TOTP enrolment); no table, no sweep |
| D3 | Code bound to the session | The code remembers the creating session id; redeem refuses it when that session is no longer active (logout, revoked, password change, idle/absolute end). Needs `IOwnerSessionRepository.IsActiveAsync(Guid id, DateTime nowUtc, CancellationToken)` (new; **breaking** for an app that implements the interface itself) | Z16 "an deinen Login gebunden"; a code outlives nothing the owner ended |
| D4 | Creating a code | Owner route, **recovery gate first, then freshness** (`RequireUnrestrictedOwnerSession`, then `RequireFreshOwnerSignIn`) | Dictor 2.2 lists "creating a pairing code" as a step-up lever; Auditus `ChannelVaultController.CreatePairingCode` needs fresh + unrestricted; the gate runs first so a restricted session never sees the fresh mark |
| D5 | Token | `TokenPrefix` + 32 random bytes Base64url (no padding), SHA-256 lower hex stored, `char(64)` unique, display prefix + last 4 | MCP token store, Auditus device token; one generator in `Core/Tokens/` |
| D6 | Token lifetime | **Idle expiry** `IdleExpiryDays` (90) counted from `last_used_utc` (else `created_utc`); no absolute lifetime by default (`MaxLifetimeDays` null), **no rotation**, no renewal call: an expired device pairs again | A background client must not break every 90 days; rotation needs an atomic swap in the client's store and a grace window (two valid tokens), cost without a threat it removes that revoke and idle expiry do not |
| D7 | Scope | **One scope per device** (column `scope`), chosen at code creation (default `DefaultScope`); a device route names the scopes it accepts (`RequireDevice("fetch")`); unknown or undeclared scope = no route | MCP parity (single `scope`); Z16 "the token can only these routes" |
| D8 | What a device token never does | Nothing of the library: no Auth, MCP, Devices-owner, Preferences, Speech or LLM route; never becomes a cookie or session; cannot create codes, list or revoke devices (only itself, `DELETE api/devices/self`) | Structural (Review Focus 1), not by convention |
| D9 | Lifecycle | Revoke (owner) and self-revoke (device) write `revoked_utc`; **owner reset deletes every device row in its transaction** (as MCP tokens); **whatever ends every other owner session also revokes every device** (password change, TOTP confirm); sweeper deletes revoked/expired rows after `RetentionDays` (30), at start and every 6 h; `last_used_utc` written at most every 300 s (A2) | One rule the owner can predict; after a stolen password the owner's password change also cuts a device the thief paired. **Deviates from Auditus**: on `origin/main` `46ed2599` only the vault handlers use `IVaultDeviceRepository` and nothing outside the vault names `vault_device`, so its password change (and, by the same absence, its owner reset) keeps vault devices [code, by absence] |
| D10 | Limits | `MaxActiveDevices` (10) per owner, counted and inserted under a table lock; at the limit the pair answer is `409 TooManyDevices` and the code stays usable | Auditus `AddWithinLimitAsync` and its test `…still_works_after_a_revocation` |
| D11 | Origin | Pair route and device routes: `OriginMode = RefuseAny` (default, 403 before anything is counted) or `AllowList` (`AllowedOrigins`, for an extension). With `AllowList` the device is **bound to the origin seen at pairing** (column `origin`); a later request with an Origin must match it, one without passes (Auditus handler) | A desktop client's native HTTP stack sends no Origin; MCP's option shape; Auditus' extension binding |
| D12 | Hosting Origin rule | No exempt path needed: a write with no app cookie and no Origin passes the rule (README 10 item 6); an extension origin is listed in `Hosting.AllowedOrigins` as today (README 10, case (d)) | Already built |
| D13 | Modes | **Both modes.** The link's `server` is `Hosting.PublicOrigin` in the server mode and the request's own origin (after the local host filter) in the local mode | The reference pairs its extension in the local mode; the second consumer pairs only in the server mode (its local shell uses loopback and needs no token) |
| D14 | Bearer brake | The MCP pre-auth brake, extracted and instantiated with its own windows: per client address 20 failures / 60 s, global 200 malformed / 2000 lookups, 1 s delay per failed lookup counted before the wait, loopback keyed per token (P2) | Same threat as MCP, proven code |
| D15 | Pair-route brake | **Per-address brake in `auth_throttle`** (key `pair:ip:<address>`, IPv6 /64, the Auth address rule: 5 code failures / 15 min → 15 min lock, `Retry-After`), checked **before** the code counter, so a locked address can no longer burn a code; then the code burn (5); plus the Auth flood limiter (30 / 60 s per address) and a 16 KB body limit. A failure is counted only for a code failure, with `CancellationToken.None` | The burn bounds guessing to 5 tries per code (5 / 2^40). Without the address brake one address burns every new code within seconds and blocks pairing for good (sustained denial); with it, one address burns at most one code per 15 min. Reuses the Auth brake as the brief asks; no new table |
| D16 | Sign-in log | **Superseded by A1** (own `device_event` table). Old text: new library kinds, numbers per open question Q5: code created, paired, wrong code while a code waits (bounded: at most 5 per code), code burnt, device revoked, devices revoked (count) | The owner must see a foreign pairing and attempts; wrong codes with none waiting are internet noise and are not logged |
| D17 | Fallback without the link | **The same code typed** into the client with the server address (Auditus' extension flow). **No TV-style device-code flow** | See Q1: the device-code flow is the known phishing pattern |

## Deviations from the reference app (decided here)

- App-neutral names (`TokenPrefix`, `LinkScheme`, scopes) instead of `auditus_vault_` and fixed vault routes; new `owner_id` and
  `scope` columns; the pending code lives in memory per owner instead of on the single `channel_vault` row.
- Origin: `RefuseAny` by default (Auditus requires an extension origin); `AllowList` reproduces Auditus' binding.
- Password change and TOTP confirm revoke devices (D9); Auditus keeps them.
- No remove route: revoked rows leave the list by the sweeper (Auditus: owner removes). No extension-version header (app-side, Auditus'
  `VaultExtensionVersionFilter` stays in the app).
- Device self routes (`GET|DELETE api/devices/self`) are new.
- The code is bound to the creating session (D3); Auditus' is not.

## Table `paired_device` (compatible with Auditus' `vault_device` where it can be)

| Column | Type | Auditus `vault_device` | Note |
|---|---|---|---|
| `id` | uuid PK | same | |
| `owner_id` | integer | – | `ICurrentOwnerId` at pairing, as MCP; index |
| `name` | varchar(60) | same | the client's own line (e.g. "Windows shell 1.2"), Cc/Cf refused (MCP P1 rule) |
| `label` | varchar(40) null | same | the owner's name for the device, from the code request or a rename |
| `os`, `arch` | varchar(16) null | same | known values only, else null: exactly Auditus' `VaultDevicePlatforms` lists (the words of `chrome.runtime.getPlatformInfo()`: os `win`, `mac`, `linux`, `cros`, `android`, `openbsd`, `fuchsia`; arch `x86-64`, `x86-32`, `arm64`, `arm`, `mips64`, `mips`, `riscv64`); a desktop client maps its platform onto them; DB checks built from the lists as in Auditus |
| `token_hash` | char(64) unique | `token_hash` varchar(64) | |
| `scope` | varchar(50) | – | D7 |
| `origin` | varchar(100) null | `origin` varchar(52) not null | null = no binding (RefuseAny); Auditus' rows always have one |
| `created_utc`, `last_used_utc` null, `revoked_utc` null | timestamptz | same | |
| – | – | `extension_version` | stays app-side (shadow property at a switch) |

Checks: `ck_paired_device_scope_not_blank`, `ck_paired_device_revoked_after_created`. Not shared with Auditus now (its rows belong to the
vault and its extension); at a switch Auditus renames `vault_device`, adds `owner_id` (1) and `scope`, maps `extension_version` as a
shadow property.

## Routes (`MapCogiArtCommonDevices(configure?)`, kinds `KcDeviceEndpointKind`)

| Route | Kind | Auth | Answers |
|---|---|---|---|
| `GET api/devices/settings` | OwnerRead | owner, restricted allowed | `{ serverOrigin, linkScheme, scopes, defaultScope, pairingCodeLifetimeMinutes, maxActiveDevices, idleExpiryDays }` |
| `GET api/devices` | OwnerRead | owner, restricted allowed | newest first, ≤ 200: `{ id, name, label, os, arch, scope, displaySuffix, state: "Active"/"Expired"/"Revoked", createdUtc, lastUsedUtc, revokedUtc }`, never token or hash |
| `POST api/devices/pairing-code` | OwnerWrite | owner, unrestricted, fresh | `{ label?, scope? }` → 201 `{ code, expiresUtc, link }` (`link` null without `LinkScheme`); 400 `Label`/`Scope`; 409 `TooManyDevices` |
| `GET api/devices/pairing-code` | OwnerRead | owner, restricted allowed | `{ state: "None"/"Waiting"/"Paired"/"Burnt"/"Expired", expiresUtc, deviceId }` for the card's progress (polled) |
| `DELETE api/devices/pairing-code` | OwnerWrite | owner, unrestricted | 204 (ends the waiting code) |
| `PUT api/devices/{id}` | OwnerWrite | owner, unrestricted | `{ label }` 204, 400, 404 |
| `DELETE api/devices/{id}` | OwnerWrite | owner, unrestricted | 204 (also when already revoked), 404 unknown or another owner's |
| `POST api/devices/pair` | AnonymousWrite | none (flood limiter, Origin mode) | `{ code, name, os?, arch? }` → 201 `{ deviceId, token, scope, serverOrigin }`; 400 `NameInvalid`/malformed; 403 `CodeInvalid`/`OriginRefused`; 409 `TooManyDevices`; 413; 429 + `Retry-After`. Never 401 |
| `GET api/devices/self` | DeviceRead | device token | `{ deviceId, label, scope, createdUtc }` ("am I still paired?") |
| `DELETE api/devices/self` | DeviceWrite | device token | 204, revokes itself (the client's "disconnect") |

Owner routes are pinned to `Auth.SchemeName`, carry the recovery gate (`AllowRecoveryRestrictedSession` only where the table says
"restricted allowed") and `KcOwnerEndpointMetadata`. Device routes: scheme `KcDeviceAuthentication.SchemeName` = `CogiArtCommonDevice`,
401 + `WWW-Authenticate: Bearer` for every token failure, the same answer for missing, malformed, unknown, expired, revoked and
origin-mismatch. App routes: `endpoint.RequireDevice("fetch", …)`; the caller is `KcDeviceCaller(DeviceId, OwnerId, Scope)`
(`KcDeviceCaller.From(httpContext)`).

## DI registration (what `AddCogiArtCommon` adds with `o.Devices.Enabled`)

- Options validation and the start checks; `KcDeviceService` (scoped), `IPairedDeviceRepository` → EF repository (scoped),
  `PendingPairingCodeStore` (singleton), the device brake (singleton instance of `KcBearerFailureBrake`), `PairedDeviceSweepService`
  (hosted). An app may register its own `IPairedDeviceRepository` and `IPairedDeviceVisibility` (default: own `owner_id`, as MCP)
  **before** `AddCogiArtCommon` (`TryAdd`).
- `AddAuthentication().AddScheme<…>(KcDeviceAuthentication.SchemeName)` **without** a default scheme and without a fallback policy
  (as MCP and Auth); `AddAuthorizationCore` with the device policies. The app still calls `AddAuthorization`, `UseAuthentication`,
  `UseAuthorization`.
- `MapCogiArtCommonDevices` puts `AllowAnonymous` on `POST api/devices/pair`, so an app's `FallbackPolicy` cannot turn it into 401 (the
  MCP P4 lesson) and the "never 401 on pair" rule holds; a test with a fallback policy proves it.

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Auth.Enabled = true; /* … Auth options … */
    o.Devices.Enabled = true;
    o.Devices.TokenPrefix = "myapp_dev_";
    o.Devices.Scopes = ["fetch"]; o.Devices.DefaultScope = "fetch";
    o.Devices.LinkScheme = "myapp";                      // optional
});
modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Auth | CogiArtCommonAreas.Devices);   // + paired_device
app.MapCogiArtCommonDevices();
app.MapGet("api/files/pending", Handler).RequireDevice("fetch");   // KcDeviceCaller.From(httpContext) inside
```

## Options (`o.Devices`, `KcDevicesOptions`)

`Enabled`, `TokenPrefix`, `Scopes`, `DefaultScope`, `LinkScheme`, `PairingCodeLifetimeMinutes` (10, 2–30), `MaxPairingFailures` (5,
1–10), `MaxActiveDevices` (10), `IdleExpiryDays` (90, 1–365), `MaxLifetimeDays` (null), `LastUsedWriteIntervalSeconds` (300, A2),
`RetentionDays` (30), `OriginMode` (`RefuseAny`) + `AllowedOrigins` (exact or `scheme://*` for extension schemes only, as Hosting),
`Brake` (D14 windows). Validation messages per rule; nesting checks as MCP.

## Interplay

- **Recovery restriction** (`KcRecoveryRestriction`, `main` `daab252`): a restricted session may list devices, read settings and watch
  the code state, nothing else (no code, no rename, no revoke: Auditus' owner decision 2026-12-06 restricts "ending a linked device",
  see Q6). `KcRecoveryRestriction.Ungated(endpoints, ownerScheme)` already leaves out endpoints pinned only to other schemes, so device
  routes need no exemption; a test proves the owner routes are gated.
- **Server mode:** `serverOrigin` = `PublicOrigin`; the link and the pair answer carry it so the client can compare with the address it
  confirmed. Cookie `__Host-…` and HSTS are the hosting area's. The pair route is anonymous and behind the proxy's allowlist when the app
  has one (the second consumer's Caddy allowlist).
- **Local mode:** the request's origin as `serverOrigin`; loopback http is acceptable to a client, other http is not (client rule).
- **Origin rule** (D12) and **brake** (D14/D15) as above.
- **MCP area:** independent; prefixes must differ; the owner reset deletes both.

## Threats and mitigations

| Threat | Mitigation |
|---|---|
| Code intercepted (screen, screen share, clipboard, shoulder) | 10 min, single use, bound to the creating session, burnt after 5 wrong tries; the card shows "paired with <name>" at once (`GET api/devices/pairing-code` → `Paired`) and the log records it, so a foreign redeem is visible; revoke is one click. Residual: a reader who redeems first wins the race. |
| Phishing link (a web page fires `<scheme>://pair?server=evil…`) | Client MUST confirm with the host name large and https only; client SHOULD warn hard when the named server differs from the one it is already paired with. The library cannot enforce this (shell contract below). |
| Phishing the other way (attacker makes the owner enter the attacker's code) | No device-code flow (D17): the code always comes from the owner's own signed-in settings, so there is nothing an attacker can ask the owner to approve |
| Stolen device token | OS credential store on the client; opens only routes with its scope; never a library route; revoke at once; idle expiry 90 days; last use shown; password change revokes all (D9) |
| Replay | TLS (HSTS in the server mode); code single use (conditional consume); a captured token is the "stolen token" row |
| Enumeration / guessing | One `403 CodeInvalid` for every code failure; HMAC compare in fixed time; 5 tries per code; flood limiter; device ids are GUIDs and another owner's id answers 404; token failures one 401, brake before the hash |
| Burning the owner's code (denial) | D15: one address burns at most one code per 15 min. Residual: an attacker with many addresses can still burn every code while it waits (Auditus the same, it has no address brake); the owner sees `Burnt`; with an allowlist in front (second consumer) only allowed addresses reach the route |
| CSRF on owner routes | SameSite Strict cookie, Hosting Origin rule, freshness on code creation |
| Client follows a redirect with the code or token | Client MUST NOT follow redirects on the pair and device calls (a 30x answer is an error) |

## What the client (not part of the library) must implement

- Register `LinkScheme` (installer) and run single-instance (a second process must hand the link to the first). **[unverified for
  Tauri: deep-link and single-instance plugins exist, not tried here]**
- On a link: parse `server` (origin only; https, or http only to loopback), show "Connect to **host**?" with the host large; **never
  redeem without that click**; no auto-redeem on start.
- Typed path: address + code fields, same confirmation.
- Redeem from the native core (not the web view): `POST <server>/api/devices/pair`, no cookie jar, no `Origin`, system trust store, no
  redirects; compare `serverOrigin` of the answer with the confirmed origin.
- Store the token only in the OS credential store keyed by the server origin (recommended: Windows Credential Manager, macOS Keychain,
  Linux Secret Service; the app decides), never in a file, log or the web view; send it only to that origin as
  `Authorization: Bearer`.
- On 401 from a device route: delete the stored token and show "not connected"; "disconnect" = `DELETE api/devices/self`, then delete.

## UI (`@cogiart/common/devices`)

- `<kc-device-card>`: list (label or name, platform, scope by its app word, paired, last used, state), rename, revoke with confirmation,
  "Connect a device" → `<kc-pairing-dialog>`: label and scope (when more than one), then the code large and grouped, a countdown, a copy
  button, "Open in <client>" (the link; only with `linkScheme`), progress by polling the code state every 2 s while open (Paired → closes
  with the device name; Burnt/Expired → message and "new code"); 403 with `X-Kc-Fresh-Sign-In` → the auth entry's step-up form; 403 with
  `X-Kc-Restricted` → the restriction text, never the step-up. Closing the dialog drops the code from memory.
- i18n prefix `devices.` (de/en/fr/it). Required app keys `DEVICES_REQUIRED_APP_KEYS`: `devices.app.client-name` (the client product
  name), `devices.app.scope-explanation` (what a device can do with the app's data); optional `devices.scope-name.<scope>`.
- Guard spec: no storage, cookie or console use in the `devices` entry; the code never enters a URL of the page itself (only the link
  handed to the OS).

---

### Task 0: this plan

- [ ] Commit `docs/superpowers/plans/2026-12-18-device-pairing.md`.

### Task 1: shared token generator and bearer brake (refactor, MCP unchanged)

- Move `McpTokenGenerator` logic to `Core/Tokens/KcTokenGenerator` (prefix + 32 bytes, SHA-256, shape check) and `McpFailureBrake` to
  `Core/Tokens/KcBearerFailureBrake` with a limits record; MCP keeps its public names as thin wrappers.
- Tests: all MCP tests unchanged and green; generator/brake tests moved with a second instance proving two areas do not share windows.

### Task 2: options, table, area flag, start checks

- `KcDevicesOptions` + validation, `CogiArtCommonAreas.Devices = 16`, `PairedDevice` + configuration (table above), model check both
  directions, `DevicesWithoutAuthMessage`, prefix differs from MCP, link scheme rules, demo/test contexts.
- Tests (red first): each validation message; model names, lengths, unique index, checks; area off registers nothing and mapping throws;
  Devices without Auth stops the start.

### Task 3: pairing code store and pair brake

- `KcPairingCodeGenerator` (D1, HMAC key per process), `PendingPairingCodeStore` (singleton, one per owner, D2/D3, failures counted
  before the compare, burnt state kept until expiry for the card).
  `IOwnerSessionRepository.IsActiveAsync` (D3, README note: breaking for own implementations); pair brake key `pair:ip:` in
  `AuthThrottleCounters` with the address rule (D15).
- Tests (red first): alphabet and normalisation; plain SHA-256 of a code never matches; second code replaces the first; fifth wrong burns,
  fourth does not; a locked address (`pair:ip:`) is refused before the code counter and burns nothing; expired refused; single use under parallel redeems (one winner); bound session ended → refused; key not readable.

### Task 4: device repository and service

- `IPairedDeviceRepository` + EF implementation (add within limit under `LOCK TABLE … IN SHARE ROW EXCLUSIVE MODE`, find active by hash
  with idle/absolute expiry, conditional last-use touch, revoke, revoke all for owner, rename, delete ended before), `KcDeviceService`
  (pair, list, rename, revoke, `IsActiveAsync`), `PairedDeviceSweepService`.
- Tests (red first): only the hash stored; limit under concurrency; at the limit the code stays usable; idle expiry by last use;
  revoke idempotent; other owner's device 404; sweep keeps active rows.

### Task 5: device scheme, `RequireDevice`, caller, guards

- `KcDeviceAuthentication` (scheme, policy per scope set), `PairedDeviceAuthenticationHandler` (NoResult off device endpoints, Origin
  mode, brake before hash, one 401), `KcDeviceEndpointMetadata`, `RequireDevice(params string[] scopes)` (undeclared scope throws at
  mapping), `KcDeviceCaller`, start check against mixed metadata (Review Focus 1), `DeviceGuards.EndpointViolations(services)`.
  `RequireFreshOwnerSignIn` adds `KcFreshSignInMetadata` (no behaviour change; the Auth tests stay green).
- Tests (red first): every malformed header the same 401; revoked/expired 401 at the next request; wrong scope 403 (token valid, route
  not its scope; not 401); Origin refused 403 before counting; origin binding (AllowList); full brake window 429 without a lookup; device
  token on `/mcp`, `api/session/*`, `api/mcp/tokens`, owner device routes 401; cookie and MCP token on a device route 401; mixed metadata
  stops the start; handler logs no Information line per bad token.

### Task 6: endpoints

- `MapCogiArtCommonDevices` with the route table, flood gate on `pair`, recovery gate + freshness on code creation (gate first), 16 KB
  body limit, `Cache-Control: no-store`, sign-in log kinds (Q5), link built from `serverOrigin` (D13, URL-encoded).
- Tests (red first) over the test host and `ServerModeHost`: full flow (create → pair → device call → revoke → 401); restricted session
  403 `X-Kc-Restricted` on create/rename/revoke and 200 on list; stale session 403 `X-Kc-Fresh-Sign-In`; refusals keep the code (name,
  limit, Origin, 413); `CodeInvalid` identical for every failure; never 401 on `pair`; the link in the server mode names `PublicOrigin`;
  `KcRecoveryRestriction.Ungated` lists none of the owner device routes; the Hosting Origin rule lets a cookie-less, Origin-less pair
  through in both modes.

### Task 7: lifecycle integration

- Owner reset deletes `paired_device` rows (same transaction as MCP tokens) and drops pending codes; password change and TOTP confirm
  revoke all devices of the owner (D9); log rows.
- Tests (red first): each event ends a working device token at the next request; the reset without the table in the model still works.

### Task 8: UI entry `@cogiart/common/devices`

- Card, dialog, data service, state polling, i18n de/en/fr/it, required app keys, guard spec, core-entry-lean guard extended.
- Tests: rendering per state, code dropped on close, step-up vs. restriction branch, no link button without `linkScheme`.

### Task 9: demo

- Demo API: Devices on (`demo_dev_`, scope `demo`, link scheme `kc-demo`), device route `GET api/demo/device/ping`; migration `Devices`;
  card on the demo page; `scripts/demo-devices-check.ps1` (sign in, create code, pair as a client without cookie/Origin, ping, revoke,
  ping = 401) also in the server profile via `demo-server-check.ps1`.

### Task 10: docs

- README status row + section 12 Devices (options, routes, client contract, Auditus switch notes, residual risks), proposal 8.16.

### Task 11: final verification

- `dotnet test CogiArt.Common.slnx`, `ng test` + `ng lint` in lib and demo, `pwsh scripts/verify-fresh-clone.ps1`, delete the clone.

## Open questions (recommendation each)

| # | Question | Recommendation |
|---|---|---|
| Q1 | Z16 item 4 names a TV-style device-code fallback (client shows a code, owner confirms in the browser). Build it? | **No.** It is the known device-code phishing pattern (an attacker starts it and talks the owner into approving). The typed code from the settings (D17) covers "no link" with the same route. Needs the owner's yes because it changes Z16's wording |
| Q2 | Should password change and TOTP confirm revoke every device (D9)? | **Yes.** One predictable rule; a thief who paired with a stolen password is cut by the owner's password change. Cost: re-pairing after a rare event |
| Q3 | Token lifetime | Idle 90 days, no absolute lifetime, no rotation (D6). An app may set `MaxLifetimeDays` |
| Q4 | Local mode | Allowed (D13), because the reference pairs its extension locally; the second consumer simply does not use it there |
| Q5 | **Settled by A1** (own table, no new kinds). Sign-in log numbers for the new kinds (0–19 taken, apps from 20, Auditus uses 20–25) | Reserve **1000–1019** for library device kinds; apps keep 20–999 (and above 1019). Alternative: a separate small `device_event` table (more code) |
| Q6 | May a recovery-restricted session revoke a device? | **No** (Auditus owner decision 2026-12-06: "ending a linked device" is restricted); the owner revokes after re-enrolling. Revisit if the owner wants "cut a stolen PC" on the recovery way |
| Q7 | One scope per device or a set | One (MCP parity); a route may accept several scopes |
| Q8 | Pending codes in memory (one instance only) | Yes, like the TOTP enrolment; scale-out documented as unsupported for pairing |
| Q9 | Client warning when a link names a different server than the paired one | Recommend it as a client MUST in the README; the library cannot check it |
| Q10 | Devices needs the library's Auth area; the second consumer does not use it yet | Keep the requirement (five Auth pieces are needed); the second consumer switches to the Auth area before C6. The alternative (an owner-scheme argument plus app ports for freshness, restriction, session lookup and log) is more code in both places |
