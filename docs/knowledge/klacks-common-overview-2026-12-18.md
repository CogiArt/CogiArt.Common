# Klacks.Common: shared building block of Distill, Pennino and Regista (overview, state 2026-12-18)

Repository `HeribertG/Klacks.Common` (public, AGPL-3.0-only), worked on by PC 2 (OLDHOERBI) directly on `main`. Apps include it as a
submodule and compile the sources themselves (.NET 10 library `Klacks.Common.Api`, Angular sources `@klacks/common/<entry>`); the
library never names an app. Klacks itself does not use Klacks.Common. The README is the reference; this entry is the map.

## Areas and state

- Preferences (theme, UI language), Speech S1-S3 (recognition, voice output, model install), LLM (providers, models, model per
  task), MCP server (access tokens, tool dispatcher, jobs), Hosting (local/server mode), Auth (owner sign-in kit with TOTP,
  recovery codes, step-up; passkeys deferred), Devices (device pairing), McpClient (this app calls other apps' MCP tools).
- Each table lives in the app's own database (Preferences included); there is no per-machine store in Klacks.Common.
- McpClient S1 is proven against real Pennino (`92d975e`) and Distill (`29f480b2`) MCP servers, a stateful server and Claude Code
  2.1.352 as an MCP client. Regista (third app, master agent) builds on it.
- MCP server app extensions (2026-12-19, first used by Distill; additive, defaults unchanged for Pennino):
  result limit `Limits.MaxResultChars` (default 60 000, at least 8 000 so the untrusted frame is never cut), tool source `IKcMcpToolSource` (tools built at run time, same start check, checked again per request, fail-closed),
  confirm scopes `ConfirmScopes` (create needs `confirmed: true`, else 400 `Confirmation`; card warning + checkbox + list icon) and
  the optional call counter `IMcpTokenCallCounter` (calls per token in the app's window, shown in the list). Details: README
  section 8, "App extensions".

## Rules worth knowing before changing it

- Tests only via `scripts/test.ps1` (folder lock `C:\Repos\.kc-testdb.lock` plus a PostgreSQL advisory lock in the fixture; parallel
  agents otherwise destroy each other's test database `klacks_common_test` on port 5434).
- Every outbound HTTP client has `UseCookies=false`, no redirects; guard tests enforce it.
- McpClient writes: a tools/call counts as "sent" once its body starts writing. After sending, an unknown result is
  `OutcomeUnknown` (never retried blindly; the confirmation is burnt). Refused (not unknown) are only JSON-RPC -32600, -32601,
  -32602, -32020 (header mismatch), -32022 (unsupported protocol version); -32603 and every other code stay `OutcomeUnknown`. A
  caller abort after sending returns `OutcomeUnknown` with an audit row (no exception); before sending it throws as before
  (`McpClientCallAbortedAfterSendException` derives from `OperationCanceledException`). Commits `a271c8e`, `df7d611`, `46753af`.
- Outbound address guard (A11, `o.OutboundAddressGuard`): OPT-IN, off in every mode by owner rule (local AI and local networks are
  essential; never block private addresses wholesale by default). Server mode with the LLM area and an unset value logs
  `ServerModeUndecidedWarning`. When on: loopback, link-local/metadata, private, CGNAT, reserved and IPv6 transition forms are
  refused at connect time (every resolved address checked, only checked addresses dialled), except `AllowedPrivateEndpoints`
  (name entries only open loopback/private; port must match if given). Covers clients `llm`, `llm-sync`, `llm-discovery`,
  `cloud-stt`; not `local-stt`/`local-cleanup` (app-config URLs). A later app-registered primary handler is refused
  (`OutboundAddressGuardHandlerFilter`). Real gap closed in review: `http://[::127.0.0.1]/`. Commits `ab67833`, `43b3be3`,
  `384c2e5`.

## Linux / nginx proof

Kit `deploy/linux-check/` (Docker Compose, demo API, nginx 1.30 over a Unix socket, `run.sh`): 90/90 at `107985b` (215 s) and
96/96 with the outbound guard checks at `2824ba1` (148 s) on Ubuntu 24.04 on the Hostinger runner; listeners proved that refused
addresses were never connected to; the runner's real metadata service was never contacted. Constraints: project `kc-linux-check`,
internal networks only, no published ports, `down -v` and image removal always.

## Plans written 2026-12-18 (documents, no code)

- `docs/proposals/2026-12-18-pennino-server-mode.md`: Pennino on lib Hosting Server + Auth + Devices behind nginx (owner question
  on an own VM open).
- `docs/proposals/2026-12-18-pennino-windows-installer-gaps.md`: Pennino installer vs. Distill. Its recommendations on an own
  PostgreSQL and an own Stt per app are superseded by Atrium.
- `docs/proposals/2026-12-18-distill-auth-hosting-switch.md`: Distill onto lib Auth/Hosting (deferred).
- Atrium (shared PostgreSQL + Stt per machine for Distill, Pennino, Regista) has its own repo `HeribertG/Klacks.Atrium` and its own
  knowledge entry; Klacks.Common will only hold the app-side runtime client for it.
