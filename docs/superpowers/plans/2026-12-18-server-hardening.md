# CogiArt.Common Hosting (Server Hardening) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Goal:** An opt-in library area **Hosting** that lets an app run either on the owner's computer (`Local`, today's behaviour) or on a
server behind a reverse proxy (`Server`): a mode switch with a fail-closed start check, a Unix-socket listener, proxy trust only for the
socket or a private proxy network, a public origin with an Origin rule for writes, HSTS and security headers, a `__Host-` cookie helper,
a key ring protection check and explicit data paths. Same need in three apps (request 1 of the second app's server-mode plan, section 11);
the first app has it built.

**Architecture:** Port the reference app's internet mode (`DeploymentOptions`, `InternetModeStartupCheck`, `PublicOriginRule`,
`DeploymentListeners`, `DeploymentSetup`, `DeploymentWarnings`, `KeyRingProtectionCheck`, `RequestGuardMiddleware` foreign-origin rule,
`SecurityHeadersMiddleware`, `SessionCookie`, at `3e584f76`) app-neutral into `CogiArt.Common.Api/Hosting/`. The library binds no
configuration section of its own: the app binds its section into `o.Hosting` inside the `AddCogiArtCommon` callback, like the other areas.
API only; no UI entry.

**Tech Stack:** as before; no new package (Kestrel, HttpOverrides, HostFiltering, HttpsPolicy, DataProtection come with
`Microsoft.AspNetCore.App`).

## Global Constraints

- Everything of the earlier plans applies (header line, English summary doc comment, one top-level type per file, no magic
  strings/numbers, no app names in library code, test DB `cogiart_common_test`, demo DB `cogiart_common_demo`). Push only `main`, no
  tags, no branches; one commit per task; each new test is seen failing by an assertion first (a stub makes it compile).
- **Opt-in:** `o.Hosting.Mode` (`KcHostingMode.Local` default | `Server`), set inside the callback (probe rule as `Enabled` of the
  other areas, else `KcHostingOptions.ModeOutsideCallbackMessage`). Local mode adds **no middleware, no option change and no refusal**;
  it only logs the reference app's two warnings (wildcard `AllowedHosts`, a listener beyond this computer). Existing apps behave as
  before.
- **Headless host:** the start check is an `IHostedLifecycleService` (`StartingAsync` runs before any `StartAsync`, so before Kestrel
  binds); without a registered `IServer` the listener, proxy, origin and host rules are skipped, the key ring and data-path rules still
  apply.
- **Never `AddDataProtection`:** the key ring rule only reads the app's `KeyManagementOptions`.
- **No outbound HTTP**, nothing under `CogiArt.Common.Api/Mcp/**` changes (MCP fixes follow in a separate job).

## Decisions where the brief and the reference code differ (reference code wins, reported)

1. **Proxy trust:** the brief says "socket/loopback peer"; the reference app refuses loopback as a proxy (every local process could set
   the client address the brakes count). Kept: trust either the socket (every listener a Unix socket, peer without IP address) or a
   private proxy network over TCP (RFC 1918 / ULA, at most /16 resp. /64, never loopback); mixed listeners refused.
2. **Key ring:** the brief says "file permissions on Linux"; the reference app requires a PKCS#12 certificate there and refuses existing
   key files that no certificate protects. Kept, plus DPAPI accepted on Windows (the demo's Server profile runs on Windows).
3. **Local mode:** "loopback only" vs. "behaviour unchanged": the reference app only warns in its local mode. Kept: warnings, no refusal.
4. **Origin rule:** the reference app refuses a write whose `Origin` is present and not the public origin, and lets an absent `Origin`
   pass (its custom request header covers CSRF). The brief is stricter: a write that carries a **cookie** must have `Origin` = public
   origin, or `Sec-Fetch-Site: same-origin`. Both are applied: foreign `Origin` → 403 on every write; cookie + no `Origin` + no
   `Sec-Fetch-Site: same-origin` → 403; `Sec-Fetch-Site` `cross-site`/`same-site` on a write → 403. "Cookie-authenticated" is read as
   "carries a `Cookie` header", because the rule runs before authentication. Exempt: exact paths in `OriginRuleExemptPaths` and, with
   the MCP area on, its route (it has its own Origin rule).
5. **Pipeline placement:** the reference app places its middlewares in `Program.cs`. Here an `IStartupFilter` puts them in front of the
   app's pipeline in Server mode (forwarded headers, leftover detection, HSTS, security headers, Origin rule), so the app's order
   cannot skip or invert them. The app must not call `UseForwardedHeaders` itself in Server mode.
6. **Security headers:** `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` fixed; `Content-Security-Policy` and
   `Permissions-Policy` default to the reference values and are options (they are app-specific). Server mode only. The API
   `Cache-Control` rule stays in the apps (it needs their API path).

## Coordinator addition (MCP security review, 2026-12-18)

- Leftover forwarded headers: in Server mode, a request that still carries `X-Forwarded-For` or `X-Forwarded-Proto` after the library's
  forwarded-headers step (not trusted, more hops than allowed, or an app-side proxy setup that bypasses it) logs **one** Warning per
  process and sets a flag on `KcForwardedHeadersState` (singleton) that an app's health check can read. README: without trusted
  forwarded headers every client behind the proxy shares one brake key. The exact signal is pinned by a test first.

---

### Task 0: this plan

- [ ] Commit `docs/superpowers/plans/2026-12-18-server-hardening.md`.

### Task 1: mode, options, public origin, listener rules, start check

- `KcHostingMode`, `KcHostingOptions` (Mode, PublicOrigin, UnixSocketPath, TrustedProxyNetwork, KeyRingPath, DataPaths,
  RequiredDataPaths, OriginRuleExemptPaths, HSTS and header options), `KcPublicOriginRule`, `KcListeners` (urls, http_ports,
  https_ports, `Kestrel:Endpoints:*:Url`, the library's own socket), `KcHostingConfigurationCheck.FindProblems` (unknown mode, public
  origin, proxy rules, mixed listeners, AllowedHosts must be unset, loopback names only, or the public host; `Development` environment
  refused in Server mode), `KcHostingWarnings` (Local), `KcHostingStartCheckService` (lifecycle service).
- Tests (red first): the reference matrix ported; a web host and a headless host refuse to start in Server mode with the problem text;
  Local starts unchanged and only warns.

### Task 2: key ring protection and data paths

- Fact tests first: what `KeyManagementOptions` holds after `AddDataProtection()` alone, `PersistKeysToFileSystem`,
  `ProtectKeysWithDpapi`, `ProtectKeysWithCertificate`; what a DPAPI and a certificate key file contain.
- `KcKeyRingCheck`: Server mode needs `KeyRingPath` (absolute), a `FileSystemXmlRepository` on exactly that folder, an encryptor
  (certificate anywhere, DPAPI/DPAPI-NG on Windows only), and no key file in the folder that is not encrypted by an accepted decryptor.
  `KcDataPathCheck`: every required name present, every value absolute and not below the content root, the app's base directory or the
  working directory.
- Tests (red first): each refusal on its own; DPAPI on Windows passes; certificate passes; a clear key file refuses.

### Task 3: Unix socket listener

- `UnixSocketPath` (absolute) → `ListenUnixSocket` through `IConfigureOptions<KestrelServerOptions>` (Server mode only); with it no
  other listener may be configured; the socket file gets 0660 after start (not on Windows; a failure is logged).
- Tests (red first): a real Kestrel host on this Windows PC answers over the socket; `Kestrel:Endpoints` next to the socket is refused.

### Task 4: proxy trust, leftover detection, HSTS, security headers

- `IStartupFilter` in Server mode: forwarded headers (`X-Forwarded-For`, `-Proto`, one hop) with the library's own options instance
  (socket: only for a connection without IP; network: only from it; loopback never), leftover detection, `HstsMiddleware`
  (365 days, subdomains, preload off by default), security headers; `HostFilteringOptions` = the public host, no empty host.
- Tests (red first): reference cases (caller in/out of the network, mapped IPv4, spoofed first hop, socket vs. loopback/IP caller),
  HSTS only on forwarded https, host filter, headers on refusals too, warning once and flag, Local adds nothing.

### Task 5: Origin rule

- `KcOriginRuleMiddleware` as decided above, with exemptions; MCP route auto-exempt when the MCP area is on.
- Tests (red first): matrix incl. multi-value `Origin`, `Origin: null`, case, exempt path exactness, GET untouched, Local untouched.

### Task 6: cookie helper

- `KcHostingCookies.Apply(CookieBuilder, baseName, mode)` and `Options(baseName, mode)`/`Name(...)`: Server `__Host-` + name, Secure
  always, Path `/`, no domain, HttpOnly, SameSite Strict; Local the plain name, `SameAsRequest`. Base name checked (no prefix, token
  characters).
- Tests (red first).

### Task 7: demo Server profile

- `appsettings.Server.json` (environment `Server`, port 5181, private proxy network, public origin, key ring with DPAPI below
  `C:\ProgramData`); the demo binds `Demo:Hosting`; `scripts/demo-server-check.ps1` (host refused without `Host`, HSTS on forwarded
  https? no: loopback is not the proxy, so none; security headers; foreign Origin 403). Linux socket variant documented.

### Task 8: docs

- README status row + section 10 Hosting (MCP section: forwarded headers in Server mode come from the library), proposal 8.11.

### Task 9: final verification

- `dotnet test CogiArt.Common.slnx`, `ng test` + `ng lint` in lib and demo, `pwsh scripts/verify-fresh-clone.ps1`, delete the clone;
  demo API (5180) and `ng serve` (4300) running in Local mode.

## As built (2026-12-18)

- Tasks 1-8 done as planned. Additions: a second coordinator request (security review) made the Unix socket fail closed: the
  socket folder must exist and be closed to other users before the start, 0660 is set and read back after binding or the host stops,
  every request is 503 until then (`KcUnixSocketGate`), file-system calls behind `IKcUnixFileSystem` so the refusals are tested on
  Windows. The leftover flag is exposed as `KcForwardedHeadersHealthCheck` (the app maps it; the library maps no route).
- The demo's server profile runs over TCP on 127.0.0.1:5181 with a private proxy network (no socket on Windows);
  `scripts/demo-server-check.ps1` proves it. Docs: README section 10, proposal 8.11.
