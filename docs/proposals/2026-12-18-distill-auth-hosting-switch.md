# Proposal: Distill switches from its own auth/hosting code to the library's Auth and Hosting areas

Date: 2026-12-18. Written on PC 2 for PC 1 and the owner. **Analysis only: nothing was built, run or changed in Distill.**

- Bases: Distill `origin/main` = `3cec6cd1` (read-only clone, read with `git show`/`git grep`); library `main` = `aa282f0`. Line numbers
  below are from these commits. Distill's pin of the library is `2384c721` (161 library commits behind `aa282f0`).
- The library's Distill proofs (README 11 "Proven against Distill's data") ran against Distill `29f480b2`. `git diff 29f480b2 origin/main`
  on the snapshot, `OwnerSessionTokens.cs`, `Presentation/Security`, `Infrastructure/Security` and `AuthThrottleCounters.cs` is
  **empty** (5 commits in between, none in these paths), so the proofs still apply.
- Tags: **[read]** = read in the code at the commits above; **[README]** = taken from the library README; **[not verified]** = an
  inference or something only a run would show. There is **no live Distill database on PC 2**; every statement about live data is
  [not verified].
- Paths: `D:` = `Klacks.Distill.Api/` at `3cec6cd1`; `L:` = `Klacks.Common.Api/` at `aa282f0`.

## 0. Findings that change the plan (read first)

1. **Distill already uses the Hosting area** [read]. README 10 ("Distill does not use the hosting area yet", against `3e584f76`) is stale.
   At `3cec6cd1` Distill runs the library in **local mode** for all four setups (`D:Presentation/Hosting/DistillHostingProfile.cs:103-122`,
   `KlacksCommonSetup.cs:81-96`): owner's PC and LAN with the library's host filter and Origin rule on; company server narrowed to the
   public host; **native server (the live Hetzner instance) with both steps off**. So item 7 is: *bump the pin past G1–G3, then move the
   two internet setups to `Mode = Server`*. The README 10 paragraph should be corrected (library task, S).
2. **Lockout risk: passkey-only owner** [read]. Distill's internet mode accepts **exactly one** second factor at setup, TOTP *or* passkey
   (`D:Application/Handlers/SetupOwnerCommandHandler.cs:69-71`), and its start check passes when the owner has TOTP **or** at least one
   passkey (`D:Application/Services/OwnerStartup.cs:45`). The library's server mode stops the start, refuses the sign-in and rejects every
   session cookie when the owner has no TOTP (`L:Auth/KcAuthOptions.cs:109`, `L:Auth/Web/OwnerCookieEvents.cs:46-60`). If the live owner
   set up with a passkey only, switching the native server to library Auth + server mode **locks the owner out and stops the host**.
   Whether that is the case is [not verified]: run the pre-flight SQL of step S0 (section 8) on the live DB.
3. **Auth is coupled to `Hosting.Mode`** [read]. The library's "authenticator required", setup code and `__Host-` cookie follow
   `Hosting.IsServer`, not Distill's `Distill:Deployment:Mode`. Turning Auth on while the internet setups still keep the library in local
   mode would silently drop the second-factor requirement and change the cookie to `distill_session` (no `__Host-`) on the live server.
   **Order rule: Hosting server mode first (or in the same release), Auth after.**
4. **Open sessions can survive, unproven** [read + not verified]. Token (32 random bytes, Base64url) and hash (lower-hex SHA-256) are
   byte-identical (`D:Application/Services/OwnerSessionTokens.cs:17-24`, `L:Auth/Sessions/OwnerSessionTokens.cs`). The cookie itself is an
   ASP.NET cookie-auth ticket encrypted by Data Protection with the **scheme name** in its purpose chain. Survival needs
   `Auth.SchemeName = "Cookies"` (Distill uses `CookieAuthenticationDefaults.AuthenticationScheme`,
   `D:Presentation/Security/SessionAuthenticationSetup.cs:32`), `Auth.SessionClaimType = "distill:sid"`, `Auth.CookieName =
   "distill_session"` (`D:Presentation/Constants/SessionCookie.cs:13-16`) and the same key ring/application name. A forced sign-out is an
   acceptable fallback (section 3).
5. **Passkeys need a library port that does not exist** [read]. `OwnerSessionIssuer.OpenAsync` requires a `verifiedPasswordHash`
   (`L:Auth/Sessions/OwnerSessionIssuer.cs:26-27`); there is no way to write `passkey_verified_utc`, no "second factor present" port for the
   start/sign-in check, and the library's `POST api/session/setup` has no passkey variant. "Keep Distill's passkeys beside the library"
   is therefore a **library work package on PC 2** (section 5), not free.
6. **Recovery restriction regresses and collides** [read]. Distill *announces* password/TOTP/recovery-code/passkey changes from a
   restricted session with a 48 h wait (`D:Application/Services/RecoveryRestrictionGate.cs:11-17`, table `pending_security_change`); the
   library *refuses* them (README 11 "Fail safe until the owner decides"). Both sides use the **same paths** (`api/session/password`,
   `totp/enrolment`, `totp`, `totp/disable`, `recovery-codes`, `setup`, `login`, …; `L:Auth/Endpoints/AuthRoutes.cs` =
   `D:Presentation/Controllers/SessionController.cs:51-282`), and `MapKlacksCommonAuth` maps all of them with no per-route opt-out
   (`L:Auth/Endpoints/AuthEndpoints.cs:27-40`). Distill cannot keep its variant of a route while mapping the library's.

## 1. Key files, Data Protection key ring

| | |
|---|---|
| Distill today [read] | `D:Infrastructure/Security/DataProtectionSetup.cs`: `SetApplicationName("Klacks.Distill")` (:20, :55), `PersistKeysToFileSystem(Security:KeyRingPath)` (:56, default `%LOCALAPPDATA%\Klacks.Distill\keyring` :77-84), `ProtectKeysWithCertificate(cert).UnprotectKeysWithAnyCertificate(cert)` with a PKCS#12 file (:58-60), else `ProtectKeysWithDpapi()` on Windows (:62-64), else unprotected (Linux local). Internet mode requires the certificate and refuses any `key-*.xml` without `EncryptedXmlDecryptor` (`KeyRingProtectionCheck.cs:26-27,33-61,87-90`). **No own key files** besides the key ring; `setup-code.txt` is plain text next to the key ring (`DeploymentOptions.cs:56-59`). Purposes: `Klacks.Distill.Secrets.v1` (TOTP secret and all stored secrets, `DataProtectionSecretProtector.cs:15`) and `Klacks.Distill.PasskeySignInCeremony.v1` (`Infrastructure/Identity/PasskeyCeremonyStore.cs:34`). |
| Library expects [README/read] | The app owns `AddDataProtection` (library never calls it). Auth: `Auth.SecretPurpose` (required) opens `owner_account.protected_totp_secret`. Server mode: `Hosting.KeyRingPath` absolute, outside content root, `FileSystemXmlRepository` exactly there, certificate (or DPAPI on Windows), every key file encrypted; probe purpose `Klacks.Common.Hosting.KeyRingCheck` and a decrypt of every unexpired key at start. |
| Proven | `ReferenceAppTotpSecretTests` (`L…Tests/Auth/ReferenceAppTotpSecretTests.cs:51-112`): Distill's stored secret opens with `SecretPurpose = "Klacks.Distill.Secrets.v1"` under application name `Klacks.Distill`; another name or purpose does not; an expired key still opens. Test key ring unencrypted; the DPAPI/certificate wrap was **not** run through the library [README "Not verified"]. |
| Gap | None in format. The wrap is an XML-encryptor concern of the framework, transparent to the payload [not verified by a run]. Server-mode check vs Distill's check: both demand certificate + encrypted files; the library additionally decrypts every key and resolves symlinks. A key ring on the live server containing an old DPAPI-only or plain key would already fail Distill's check, so none should exist [not verified]. |
| Change in Distill | Keep `AddDistillDataProtection` **unchanged** (name, folder, certificate). Set `Auth.SecretPurpose = "Klacks.Distill.Secrets.v1"`, `Auth.TotpIssuer = "Distill"`, `Hosting.KeyRingPath = Security:KeyRingPath`. The passkey ceremony purpose stays Distill's. |
| Must stay identical | Application name `Klacks.Distill`; key ring folder; certificate (thumbprint and private key); purpose `Klacks.Distill.Secrets.v1`; cookie scheme name if open sessions should survive (item 3). Changing any of them makes **every** stored secret unreadable (TOTP, mailbox passwords, LLM keys), not only auth. |
| Size / risk | S. Risk low for the format, high if anyone "tidies" the application name. |
| Test | Distill integration test: composed host with a copy of the live key ring (certificate wrap) and the live `owner_account` row → library `DataProtectionOwnerTotpSecretProtector` opens it and `MatchTotp` accepts a current code. Plus the server-mode start against the copied key ring folder. |

## 2. Database

**Tables** [read; README schema diff]. Distill owns 5 tables the library maps with the same names/columns: `owner_account`,
`owner_session`, `owner_recovery_code`, `auth_throttle`, `sign_in_event`. EF's model differ (Distill snapshot vs library model) found
them equal except:

| Item | Distill (snapshot `D:Infrastructure/Persistence/Migrations/DistillDbContextModelSnapshot.cs`) | Library | Action at the switch |
|---|---|---|---|
| `owner_session.passkey_verified_utc` | timestamptz NULL (:1535) | not mapped | shadow property `Property<DateTime?>("PasskeyVerifiedUtc")` on library `OwnerSession`, else **DROP COLUMN** |
| `owner_session.recovery_restricted` | bool NOT NULL, DB default false (:1539) | mapped since a2 (`OwnerSession.RecoveryRestricted`) | remove Distill's own member; same column |
| `sign_in_event.effective_utc` | timestamptz NULL (:1799) | not mapped | shadow property `EffectiveUtc` on library `SignInEvent`, else **DROP COLUMN** |
| `ck_owner_session_auth_method` | `IN (0,1,2,3)` (:1564) | `>= 0` (`L:Auth/AuthTables.cs:44`) | accept loosening |
| `ck_sign_in_event_kind/_method/_outcome` | `IN (0..25)`, `(0..3)`, `(0..3)` (:1838-1842) | `>= 0` (`L:Auth/AuthTables.cs:47-49`) | accept loosening |

The differ run was made **before** a2 mapped `recovery_restricted` and has not been re-run since [README]. Must be repeated on Distill's
side (it is what `dotnet ef migrations add` does).

**FKs into the auth tables** (snapshot :2368-2464, all `ON DELETE CASCADE`) [read]: `mcp_access_token`, `owner_passkey`,
`owner_preference`, `owner_recovery_code`, `owner_session`, `pending_security_change` → `owner_account`; `sign_in_cancel_notice.session_id`
→ `owner_session` (the only one into sessions). Indirect: `mcp_call_log.token_id` → `mcp_access_token` (SetNull). **None** from vault
devices, linked devices, source accounts, locks or notes. `sign_in_event.session_id` has deliberately no FK.
Distill's entity configurations for `owner_passkey`, `pending_security_change`, `sign_in_cancel_notice` (and `mcp_access_token`,
`owner_preference` as far as Distill maps them itself) must point their navigation/`HasOne` at the **library's** `OwnerAccount`/
`OwnerSession` types; otherwise EF sees the principal gone and the migration drops the FKs.

**Migration history** [read]: 84 migrations, default `__EFMigrationsHistory`, applied at start with `MigrateAsync()` (`D:Program.cs:432`).
The library ships **no** migrations for apps (only its demo has some); each app keeps its own DbContext and history (README 5). So
**Distill owns the history**; the switch is one Distill migration (expected content: the four check-constraint swaps, nothing else).

| | |
|---|---|
| Change in Distill | `ApplyKlacksCommonConfigurations(... | KlacksCommonAreas.Auth)`; delete Distill's own entity classes/configs for the 5 tables; add the 2 shadow properties; re-point the 7 FKs; `dotnet ef migrations add AuthLibrary`; **hard gate: the generated `Up` contains no `DropTable`, `DropColumn`, `DropForeignKey`, `DropIndex`, `RenameColumn`, `AlterColumn` on data** (only `DropCheckConstraint` + `AddCheckConstraint` ×4). The schema gate of the adoption plan (`has-pending-model-changes` = none after the migration) applies. |
| Size / risk | M. Risk high if the gate is skipped (silent data loss of passkey step-up state, announced-change times, or cascades). |
| Test | Gate script over the migration file; migrate a **copy of the live DB** (dump from `distill-install-release`) and compare `pg_dump --schema-only` before/after (only 4 constraints differ) and row counts of all 12 tables listed above. |

## 3. Session cookie, token hash, CSRF/origin

| | Distill [read] | Library [read] |
|---|---|---|
| Scheme | `Cookies` (`SessionAuthenticationSetup.cs:32`), default scheme + fallback policy (:48-49) | `KlacksCommonOwner` default, settable `Auth.SchemeName`; registered with `AddCookie(schemeName)`, no default scheme set (`L:Auth/AuthServiceCollectionExtensions.cs:61`) |
| Cookie | `distill_session` / internet `__Host-distill_session`, HttpOnly, SameSite Strict, `SameAsRequest`, 7 d, not sliding | `owner_session` default, settable base name; `KcHostingCookies.Apply` gives `__Host-<name>` + Secure in server mode, plain name locally; 7 d, not sliding |
| Claim | `distill:sid`, name `owner` | `kc:sid` default, settable; name `owner` |
| Token / hash | 32 bytes Base64url; lower-hex SHA-256, `char(64)`, check `^[0-9a-f]{64}$` | identical |
| Lifetimes | idle 48 h, absolute 7 d, fresh 15 min, touch 60 s, max 10, retention 30 d | identical (`L:Auth/Sessions/OwnerSessionDefaults.cs`) |
| CSRF | `X-Distill-Request: 1` on every write (`RequestGuardMiddleware.cs:61-64`), `Sec-Fetch-Site: cross-site` 403, internet-mode foreign Origin 403 | Hosting Origin rule (writes + WebSocket upgrades); the app's own header rule stays (README 10 item 6) |
| Passkey cookie | `__Host-distill_webauthn`, 5 min (`PasskeyCookie.cs:12`) | none; must stay in `OriginRuleCookieNames` |

Change in Distill: `Auth.SchemeName = "Cookies"`, `Auth.SessionClaimType = "distill:sid"`, `Auth.CookieName = "distill_session"`;
remove `AddDistillSession`'s `AddCookie` (a second `Cookies` registration throws) and keep its policies re-pointed to that scheme
(`DistillFreshSignIn` → the library's `RequireFreshOwnerSignIn()` where equivalent; headers change from `X-Distill-Fresh-Sign-In` /
`X-Distill-Restricted` to `X-Kc-Fresh-Sign-In` / `X-Kc-Restricted` → **UI change**, see section 6). Keep `X-Distill-Request`.
`OriginRuleCookieNames = ["distill_session", "__Host-distill_webauthn"]` (already set by Distill).

Open sessions at the switch: with the three names equal and the same key ring, existing cookies should decrypt and the rows match
[not verified: the ticket's purpose chain includes the scheme name; `ClaimsIdentity.AuthenticationType` differs only if Distill sets one].
**A forced sign-out is acceptable** (one owner, one sign-in with password + code; sessions end after 7 days anyway) **provided the
owner can sign in again**, which depends on findings 2 and 5. Recommendation: aim for survival, but plan and tell the owner to expect a
sign-out. Size S. Test: Distill integration test that signs in with the old Distill code path, keeps the cookie, swaps to the library
registration in a second host over the same DB and key ring, and expects 200 on an owner route.

## 4. `auth_throttle` rows

Same table, same key formats for `pw:global`, `pw:ip:`, `pwchange:session:`, `rc:global`, `rc:shadow`, `rc:ip:`, `stepup:session:`
(session ids `N`, IPv6 /64) [README, proven by key-string comparison]. Distill-only: `pk:ip:` (passkey way) and `cx:ip:` (anonymous
cancel, IPv6 /48) (`D:Domain/Services/AuthThrottleCounters.cs:40-41`). Library-only: `pw:strike:`, `pw:strikes`, `pw:good:` (new rows,
no schema change). Limits equal (5/15 min/15 min per address; 10/24 h escalating to 24 h in internet/server mode; recovery 10/24 h → 1 h;
step-up and password change 5/15 min) [read, `L:Auth/Throttle/AuthThrottleDefaults.cs:20-36`]. Library sweep removes any stale row
regardless of prefix (`L:Auth/Throttle/AuthThrottleRepository.cs:98`), so `pk:`/`cx:` rows are cleaned too while Distill still writes them.

Recommendation: **keep** the rows (no translation needed). Caveat [not verified]: semantics are equal but the library's
`lock_level` escalation was not compared row by row; worst case a running lock restarts or ends early. Alternative if doubt remains:
`DELETE FROM auth_throttle` in the switch migration (the owner reset does the same) — this **lifts** active locks, acceptable for one
owner. Size S. Test: unit test that loads a Distill-written escalated `pw:global` row and checks the library reports the same lock end.

## 5. Passkeys

Distill [read]: Fido2 4.3.3 (`D:Klacks.Distill.Api.csproj:16`), RP id = host of `PublicOrigin`, internet mode only; table
`owner_passkey` (max 20, `untrusted_until_utc` = 48 h wait when added from a restricted session); anonymous sign-in, step-up, register,
rename, remove, setup-with-passkey (`PasskeysController.cs:44-130`, `SessionController.cs:134`); `passkey_verified_utc` feeds
`DistillFreshPasskey`, which guards `DELETE api/session/locks`. Library: none (6c deferred) [README].

| Option | What it costs | Verdict |
|---|---|---|
| A. Keep Distill's passkey code beside library Auth | Library (PC 2, generic, no Fido2): (1) a port "open a session for an identity the app already checked" (`OpenForVerifiedOwnerAsync(method, device, recoveryRestricted)` reading the current hash under the row lock); (2) a port "the owner has another second factor" used by the start check, the sign-in rule and `OwnerCookieEvents` in server mode; (3) a hook on step-up/sign-in so the app can stamp its own column (`passkey_verified_utc`); (4) per-route opt-out or a setup extension so the app can offer setup-with-passkey. Distill: re-wire its passkey handlers onto these ports. | **Recommended.** M on PC 2, M on PC 1. Keeps the live sign-in exactly as is; Pennino/master agent gain the ports for free. |
| B. Build 6c (passkeys in the library) first | L on PC 2 (Fido2 dependency, ceremonies, RP config, UI) + data take-over of `owner_passkey`; contradicts the 2026-12-18 decision that passkeys enter the library only when a second app needs them. | Not now. |
| C. Drop passkeys, require TOTP before the switch | Owner enrols TOTP (if missing) and loses passkey sign-in. | Only if the owner wants fewer moving parts; still needs S0 check. |

## 6. Feature parity

| Feature | Distill [read] | Library [README/read] | Gap → change |
|---|---|---|---|
| Password + TOTP/recovery in one request | yes (`LoginOwnerCommandHandler.cs:82-92`) | yes, equal-work rule | none |
| TOTP (SHA-1, 6 digits, 30 s, ±1, last-step replay) | yes | yes, proven equal | none |
| Recovery codes (10 × 10, PBKDF2) | yes | yes, proven equal | none |
| Step-up password + code | `POST step-up` | same route | none |
| Step-up passkey, `DistillFreshPasskey` | yes | no | option A port (3); Distill keeps the routes |
| Recovery restriction flag | set at open, incl. untrusted passkey | set at open; passkey via port | port (1) passes `recoveryRestricted` |
| Restricted: protected changes | **announced**, 48 h wait, 72 h window, reminders, anonymous cancel with TOTP, cancel notices (`pending_security_change`, `sign_in_cancel_notice`) | **refused** (fail safe), no announce gate | owner decision (README 11 options 1-3). To keep Distill's behaviour the library needs per-route opt-out so Distill keeps its own `password`, `totp*`, `recovery-codes` actions, or an announce hook. In-flight `pending_security_change` rows at switch time must be cancelled or honoured. |
| Sign-in log incl. `effective_utc`, kinds 20-25, outcomes Announced/Reminder | yes | kinds/outcomes open upwards; column not mapped | shadow property; Distill writes its app kinds via its own recorder |
| Lift locks (`DELETE api/session/locks`, fresh passkey) | yes | no route | stays Distill's, over library `IAuthThrottleRepository.ClearAllAsync` |
| Session list / revoke | `ListOwnerSessions`, `RevokeOwnerSession` | not in the route table | stays Distill's over the library repository [not verified that the repository exposes listing] |
| Owner reset CLI | `--reset-owner [--confirm] [--clear-recipient]`, deletes setup-code file first (fail closed), `DELETE owner_account` cascades | `--reset-owner --confirm`, `--setup-link`; deletes MCP tokens, devices, sessions, codes, owner, throttle by table (`L:Auth/Maintenance/OwnerReset.cs:40-56`); DB cascades still remove passkeys/preferences/pending changes | keep `--clear-recipient` and the setup-code-file-first rule in Distill (wrap the library reset) [not verified whether the library deletes the code file first] |
| Flood limit 30/60 s on auth routes | internet only | anonymous write routes, both modes | fine; remove Distill's policy from library-owned routes |
| Error headers | `X-Distill-Fresh-Sign-In`, `X-Distill-Restricted` | `X-Kc-…` | Distill UI reads both during the transition, then only `X-Kc-…` |
| `GET api/session` shape | Distill `SessionStateResponse` | `{state, …, passkeysEnabled:false, serverMode}` | [not verified] field-by-field; Distill UI adapter or library extension |

## 7. Hosting

| Topic | Distill today [read] | Library [README] | Difference |
|---|---|---|---|
| Mode | `Distill:Deployment:Mode` Local/Internet; 4 setups (`DistillHostingProfile.cs:53-72`) | Local/Server | map Internet → Server inside the `AddKlacksCommon` callback |
| Forwarded headers | internet only, XFF+Proto, limit 1, lists cleared, socket trust via `RemoteIpAddress is null` (`DeploymentSetup.cs:63-73,131-148`) | server mode does it itself, one hop; app's trust-all options refused | remove Distill's; behind the socket Distill's cleared lists would **stop the start** |
| Host filter | `AllowedHosts=localhost;127.0.0.1`; internet: public host only | local: loopback (+LAN); server: public host | equal intent; remove Distill's `HostFilteringOptions` and the company-server `PostConfigure` (G2 `OmitLoopbackHosts` covers it) |
| Origin/CSRF | cross-site 403; internet foreign Origin 403; header rule | Origin rule also refuses cookie-write without Origin, same-site, foreign WebSocket upgrade, extension with cookie | stricter; keep the header and device-route header rule |
| LAN | listener beyond PC → LAN; hosts one by one | `AllowLanAccess` + `LanHosts`; G3 loopback origin own only on loopback connection; `ForwardedHeaders_Enabled` + LAN refused | after the pin bump: LAN users on another device can no longer write from `http://localhost:<port>` (intended) |
| HSTS / headers | 365 d, includeSubDomains; CSP, nosniff, XFO, Referrer, `microphone=(self)` | same values as options; Permissions-Policy automatic with speech | move CSP into `ContentSecurityPolicy`; keep `/api` `Cache-Control: no-store` |
| Unix socket | mode 0660 after start, logs on failure | folder 0750/2750 checked, 0660 read back, 503 until done, `UMask=0077` | systemd unit must change (`deploy/systemd/distill-api.service`), [not verified on Linux by the library] |
| Native server today | library host filter + Origin rule **off** | server mode turns them on | the biggest behaviour change for the live instance |

Pin bump `2384c72` → current: BREAKING commits in areas Distill uses: `b1e32cd`, `efa76fd` (hosting G1/G3), `a60a1b7`/`2a7cdf1`
(Permissions-Policy), `079fd10` (outbound HTTP keeps no cookies), `fc286cd` (LLM stream timeout; LLM is off in Distill), `4930a6e`
(MCP job wait; MCP off). Devices/MCP client BREAKINGs do not touch Distill (areas off). Size of the bump: S–M (adoption tests already exist:
`KlacksCommonHostingAdoptionTests`, `DistillHostingProfileTests`).

Server-mode switch itself: M (the step list is already in Distill `docs/klacks-divergences.md` "Plan for the library's server mode").

## 8. Migration path with zero lockout

Principle: every step is its own release with `distill-install-release` (dump before install, health-check rollback of the binary;
**migrations are not rolled back**). The owner keeps one signed-in browser tab open during every switch and the server operator has
SSH for `--reset-owner` as the last resort.

| Step | What | Verification | Rollback |
|---|---|---|---|
| S0 pre-flight (read-only, live DB) | `SELECT protected_totp_secret IS NOT NULL AS has_totp, (SELECT count(*) FROM owner_passkey) AS passkeys, (SELECT count(*) FROM owner_recovery_code WHERE used_utc IS NULL) AS codes_left, (SELECT count(*) FROM pending_security_change) AS pending FROM owner_account;` | has_totp = true required before any library-Auth step in server mode (or option A ports done); pending = 0 or decided | none needed |
| S1 owner prepares | enrol TOTP if missing (Distill's own route), print fresh recovery codes, check a code works | sign-in with password + TOTP on a second browser | none |
| S2 pin bump (hosting local mode, no Auth) | bump to current library, adapt adoption tests | Distill test suite; dry run on a copy of the live server (Docker or VM) | old binary (no migration) |
| S3 Hosting server mode (native + company server) | section 7; systemd unit `UMask`, `RuntimeDirectoryMode`, proxy group | on the copy: start check passes, host/Origin probes, HSTS, socket mode 0660, extension write, MCP | old binary + old unit file (keep a copy); no DB change |
| S4 library ports (PC 2) | option A ports, per-route opt-out / announce decision | library tests | n/a |
| S5 Auth area, dual-run in tests only | Distill maps library Auth behind a config flag `Distill:Auth:UseLibrary` (default false) **for tests and the copy**; production still Distill's | migration gate (no drops); cookie-survival test (section 3); TOTP/recovery/password on the copied DB; passkey sign-in via port; restricted session behaviour; reset CLI on the copy | flag false |
| S6 switch (point of no return = the migration) | release with the flag on; migration loosens 4 checks only | live: sign-in password + TOTP, passkey sign-in, step-up, log entries, MCP tokens still valid, device extension works | binary rollback is **safe only because** the migration only loosens constraints: the old binary still runs on the loosened schema. If the migration contained anything else, rollback = restore the dump (loses data since the dump). |
| S7 cleanup | remove Distill's dead auth code and the flag, re-tighten nothing | Distill guards, Dodi knowledge updated | revert commit |

A real dual-read (both kits serving production at once) is **not** recommended: same routes, same cookie scheme name, two writers on
`owner_session`/`auth_throttle`. The flag only chooses one kit per process.

Checklist before S6: S0 result clean; migration gate green; schema diff on the copy = 4 constraints; cookie-survival test result known
(or the owner told to expect a sign-out); owner has TOTP and printed codes; SSH access verified; dump present and test-restored once.

## 9. Estimate, work packages, risks, owner questions

Work packages in order (PC = who):

| # | Package | PC | Size |
|---|---|---|---|
| W1 | S0 pre-flight on the live DB, owner prep (TOTP, codes) | 1 + owner | S |
| W2 | Correct README 10 (Distill already uses Hosting), re-run the schema differ with a2 | 2 | S |
| W3 | Pin bump past G1–G3 + adoption tests | 1 | S–M |
| W4 | Hosting server mode for native + company server, systemd changes, test on a server copy | 1 | M |
| W5 | Library ports: verified-identity session, other-second-factor, step-up stamp hook, per-route opt-out (or announce hook) | 2 | M |
| W6 | Distill Auth switch behind flag: model, shadow props, FK re-point, migration, policies, headers, UI adapter, reset wrapper, Dodi knowledge | 1 | L |
| W7 | Dry run on a copy of a real DB + key ring, cookie-survival test | 1 | M |
| W8 | Live switch + cleanup | 1 + owner | S |

Overall: roughly **L–XL**, about 8–12 working days across both PCs [estimate, not verified], W5 and W3/W4 can run in parallel.

Top risks:
1. **Owner lockout** through the library's TOTP-only server-mode rule if the live owner relies on a passkey (finding 2). Mitigation: S0 + W5.
2. **Silent data loss** from the generated migration (dropped columns/FKs if a shadow property or FK re-point is missed). Mitigation: no-drop gate + schema diff on a copy.
3. **Server-mode hardening on the live native server** (host filter, Origin rule, socket folder rules, key-ring read-back) refusing something today's setup does, e.g. the proxy, the extension, MCP or the socket permissions; Linux paths are untested by the library. Mitigation: W4 on a server copy before S3.

Open owner questions, with recommendation:
1. **Passkeys:** keep Distill's passkeys via library ports (A), build 6c (B) or drop them (C)? → **A**.
2. **Recovery restriction:** keep Distill's 48 h announce gate (needs per-route opt-out, Distill keeps the routes) or accept the library's
   hard refusal (operator reset for a lost authenticator)? → **keep the announce gate for Distill** (it is live and documented to the
   owner via Dodi); the library stays fail safe for other apps.
3. **Forced sign-out at the switch acceptable?** → yes, as a fallback; try to keep sessions (three names equal).
4. **Order:** Hosting server mode before Auth (separate releases)? → **yes**, never Auth with the library still in local mode on the server.
5. **Throttle rows:** keep or clear at the switch? → keep; clear only if the escalation test (section 4) fails.
6. **Is a second factor mandatory for every live owner before the switch** (TOTP enrolled even if passkeys stay)? → yes, as a safety net.
