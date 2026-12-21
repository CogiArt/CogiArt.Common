# CogiArt.Common McpClient Area (S1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Status:** APPROVED by PC 1 on 2026-12-18 (all four deviations, Q1-Q14 as recommended, Q1 as its own slice after S1), with the
additions A-D below; **BUILT** 2026-12-18 (tasks 1-14, commits listed in the final report; README section 13, proposal 8.19).

## PC 1 additions (2026-12-18, decided)

- **A Port squatting** is a documented residual risk (README); the connections card shows the server name and version **seen at the
  last check** next to the **accepted** ones (`accepted_server_name`, `accepted_server_version`), so a squatter shows up as "server
  changed" (tools effective `Off` by Q7 when the name differs).
- **B** `MaxToolCallsPerRun` is an app option, default 10 (as planned).
- **C Regression test:** a tool call whose server sends the headers and then stalls the body ends at `CallDeadlineSeconds`.
- **D** The token display is the **last 4 characters only** (`display_suffix`, varchar(4)); no leading characters are kept.

## Build decisions (2026-12-18, while building)

- The `-b` hardening (cookies off, body deadlines) is still uncommitted there; it switches cookies off in place per client and adds an
  Llm-internal stream deadline, no shared factory. This area therefore builds its own primary handler (it needs its own
  `ConnectCallback` anyway) with `UseCookies = false`, `AllowAutoRedirect = false`, `UseProxy = false`, and its own linked deadline
  token per call; it reuses `ResponseSizeCapHandler` / `LlmResponseTooLargeException` unchanged (Q12 move left to the `-b` owner).
- **Devices files are not touched** (clone `-c` works there): the audit keyring is built as `Core/Audit/KcAuditKeyring` for this area;
  moving Devices onto it is a later, separate step (Q6 partly deferred).
- One repository `IMcpClientRepository` for connections, tools and audit instead of three (simplest; an app replaces it as a whole).
- **`-b` landed during the build** (`079fd10`, `fc286cd`, `abbf730`): its `OutboundPrimaryHandlerGuardTests` pins every named client
  and the files that call `AddHttpClient(`. The area's primary handler moved into `McpClientHttpClientSetup.PrimaryHandler` (the file
  that registers the client, as the guard wants) and the client `CogiArtCommon.McpClient.Remote` joined both pinned lists and the cookie
  wire test. The area keeps its **own** deadline (`McpClientCallDeadline`: one total limit per operation, body included), because
  `-b`'s `LlmStreamDeadline` is an idle limit for LLM streams and Llm-internal.
- **Interface changes against the plan text above:** `CallToolAsync` takes `JsonNode?` (so a non-object is `ArgumentsInvalid` instead
  of a compile-time impossibility); `McpClientCallOutcome` gained `Declined = 22` (audit of a declined call) and `TokenUnreadable = 23`,
  `McpClientConnectionStatus` gained `TokenUnreadable = 11` (a token the key ring can no longer open is a status, nothing is sent);
  `McpClientConnectionState` carries `Enabled` and `ServerChanged` too; the connection summary carries `acceptedServerName`,
  `acceptedServerVersion` and `serverChanged` (addition A); the audit row carries `owner_id` (a row of a deleted connection must stay
  invisible to another owner; index `ix_mcp_client_call_owner_id_occurred_utc`); the audit route names the outcome by the row's kind.
- **Catalogue refresh** lists all enabled connections at the same time and stores the drift one after the other (one database
  context per request), instead of fully in parallel.
- **A run handle** reads its tools untracked (`IMcpClientRepository.ResolveAsync`), so a policy or tool change made by another request
  is seen by a running run; calls on one handle are awaited one at a time (shared request context).
- **Unrecorded SDK facts** (pinned in `McpClientSdkFactsTests`): against a 2.4.0 server the client connects with `server/discover`
  alone (no `initialize`); a tool called by name copies no argument into `Mcp-Param-*` headers; a redirect is an
  `HttpRequestException` and the target gets nothing; a cookie is not sent back; the over-cap answer surfaces as
  `LlmResponseTooLargeException` unchanged; a stalled body ends only by the caller's token.
- The SDK-facts and service tests use a **peer host** built from the SDK alone (Kestrel on a loopback port, stateless `MapMcp`, list and
  call handlers that the test can change), not the library's MCP server area, so the peer needs no database and can misbehave on
  purpose; a raw loopback socket server covers stall, redirect and cookie cases.

**Goal:** An opt-in area **McpClient** that lets an app (first consumer: the owner's orchestrator app, built by PC 1) connect as an MCP
**client** to the MCP servers of other apps on the same computer: a connection store (base URL, token encrypted with the app's Data
Protection), a check (`initialize` + `tools/list`), a per-tool policy (`Off` / `Confirm` / `Allowed`) where every new or changed tool
starts `Off` until the owner accepts it, a call service for the app's orchestration loop (policy check, confirmation round trip, caps,
untrusted framing, secret scan), an HMAC audit of every cross-app call, owner routes, and a UI entry with a connections card and an
audit card. The agent loop, prompts, model calls, the chat UI, wall-clock and token budgets stay in the app (S2/S3).

**Architecture:** New folders `CogiArt.Common.Api/McpClient/` and `CogiArt.Common.Ui/src/mcp-client/` (entry `@cogiart/common/mcp-client`,
never re-exported by `core`). Transport: the SDK's `HttpClientTransport` + `McpClient` from `ModelContextProtocol.Core` 2.4.0 (already
pulled in by `ModelContextProtocol.AspNetCore` 2.4.0; no new package), configured exactly as the spike proved (proposal section 2,
"Spike 2026-12-18"). Owner routes like the Devices area (pinned to the Auth scheme, recovery gate, fresh sign-in). Minimal APIs, no
mediator. Audit HMAC like the Devices audit (`DeviceAddressPseudonym`): a random key stored protected by the app's Data Protection.

**Tech Stack:** as MCP/Auth/Devices. No new NuGet or npm package.

**Spec:** proposal sections 2 (area sketch), 3 (safety rules), 4a (owner decisions 2026-12-18: same PC, never over the internet; one
owner; sold separately, "works with whatever app is there and says plainly what is missing"), spike subsection (binding constraints);
lead brief 2026-12-18 (this plan's task list); Auditus `origin/main` `29f480b2` `Presentation/Mcp/McpEndpointSetup.cs` (stateless
Streamable HTTP at `http://127.0.0.1:5080/mcp`), Dictor uses the library's MCP server area (stateless, POST only).

## Global Constraints

- Everything of the earlier plans applies (header line, English summary doc comment, one top-level type per file, no magic
  strings/numbers, no app names in `CogiArt.Common.Api/` or `CogiArt.Common.Ui/src/` outside specs, styles from global tokens only, test
  DB `cogiart_common_test`, demo DB `cogiart_common_demo`). Push only `main`, no tags, no branches; one commit per task; each new test is
  seen failing by an assertion first (a stub makes it compile). `git pull --rebase --autostash` before each push.
- **Opt-in:** `o.McpClient.Enabled` (default `false`) inside the `AddCogiArtCommon` callback (probe rule, else
  `KcMcpClientOptions.EnabledOutsideCallbackMessage`). Off: nothing registered (no named client, no hosted service),
  `MapCogiArtCommonMcpClient` throws `AreaNotEnabledMessage`, resolving `IKcMcpClientService` fails. Tables only with
  `CogiArtCommonAreas.McpClient = 32`; `CogiArtCommonModelCheck` gets `McpClientWithoutTablesMessage` / `McpClientTablesWithoutAreaMessage`.
- **McpClient needs Auth** (`McpClientWithoutAuthMessage`, start refusal), for the same reason as Devices: fresh sign-in, recovery
  restriction, owner id and owner reset live there. It does **not** need the MCP server area, Devices or Llm (their tables may be
  absent; tests prove the area starts with Auth alone).
- **App-supplied names (required when on):** `SecretPurpose` (Data Protection purpose of the stored tokens, as `Llm.SecretPurpose` and
  `Auth.SecretPurpose`; must differ from both, checked at start). The audit key uses a library-fixed purpose
  (`CogiArt.Common.McpClient.AuditHmac.v1`, Devices precedent: it protects a library-made random key, not app data). The library never
  configures Data Protection.
- **Outbound HTTP:** exactly one new sending file, `RemoteMcpServerClient` (new allowed suffix `McpServerClient`). Both lists of
  `OutboundHttpGuardTests` (allowed suffixes/files and the exact sender list) and the README outbound list are updated in the same task.
- **Logs:** never a token, its display form, a base URL, a header, a tool description, an argument or a result; connection id, tool
  row id, outcome, status code, duration, byte counts and exception type only. The SDK gets `loggerFactory: null` (transport and client),
  so its log lines (it logs method and tool names) never appear.
- **Every owner route answers `Cache-Control: no-store`.** Plain tokens appear only in the request body of add/replace-token, never in
  an answer, a log, `ToString()` or the UI after submit.

## Prerequisite: the HTTP hardening of the existing clients (other session, clone `-b`)

At the time of writing nothing of it is on `main` (`origin/main` = `6d05ad6`). This plan depends on it as a **contract**, not by names:

1. a primary handler factory with `AllowAutoRedirect = false`, `UseProxy = false`, **`UseCookies = false`**, bounded
   `PooledConnectionLifetime` (today's `LlmHttpClientSetup.DefaultPrimaryHandler` lacks `UseCookies = false`, spike finding);
2. a helper that gives a call a linked `CancellationToken` with a deadline that also covers the body (the SDK sends with
   `ResponseHeadersRead`, so `HttpClient.Timeout` ends only the wait for headers; spike finding);
3. the size cap trio `ResponseSizeCapHandler` / `SizeCappedContent` / `SizeCappedStream` and an over-cap exception that derives from
   neither `IOException` nor `HttpRequestException` (today `LlmResponseTooLargeException`, namespace `Llm.Clients`).

Task 1 rebases on that work and uses its types. If it has not landed when Task 1 starts, Task 1 builds the three pieces inside
`Core/Http/` itself (no copy in `McpClient/`), and the other session is told by the lead, not by this session. If the cap trio is moved
to `Core/Http` there (recommended, Q12), the McpClient area uses the moved names; otherwise it uses the `Llm.Clients` types as they are
(they have no dependency on the Llm area being on).

## Review Focus

1. **A tool never runs unless the owner accepted exactly what the server now offers.** The effective policy is `Off` unless the stored
   `accepted_fingerprint` equals the fingerprint seen at the last refresh **and** the connection's server name equals the accepted one.
   The catalogue served to the app is the **accepted snapshot** (description and schema the owner saw), never the live list.
2. **The token goes to its own server only.** One named `HttpClient` with no default headers; the token rides in the per-connection
   transport's `AdditionalHeaders`; no redirects, no cookies, no proxy; changing the base URL **requires** a new token in the same
   request (the old one is dropped), so a stored token can never be pointed at another host.
3. **The loopback rule holds at connect time, not only at save time.** A `ConnectCallback` resolves the host and refuses to connect when
   any resolved address is outside the rule (DNS rebinding, a `localhost` that the hosts file points elsewhere).
4. **The confirmed call is exactly the shown call.** `RequiresConfirmation` returns a single-use, short-lived pending id bound to owner,
   run, connection, tool row, fingerprint and the canonical arguments; `ConfirmAsync(id)` runs the **stored** arguments, never new ones.
5. **Every exit is a fixed outcome.** A closed enum with fixed library texts; never a server body, an exception message or a header in
   an answer to the model or the UI. The size cap and the deadline end every call (pinned by tests through the real handler chain).

## Deviations from the proposal (decided here; the brief is newer and wins)

| Proposal (section 2/3) | Here | Why |
|---|---|---|
| Default policy by hint: read-only → allowed, else confirm | **Every new or changed tool is `Off`** until the owner accepts it; the hint only **pre-selects** the policy in the accept dialog | Owner decision in the brief; a server's hint is its own claim |
| Owner may set any tool `allowed` | **`Allowed` only for tools with `readOnlyHint == true` and `destructiveHint != true`**; every other tool is `Confirm` or `Off` (400 `PolicyNotAllowed`) | Safety rule 3 ("confirmation for every tool not marked read-only"); Q3 |
| Size cap via `CappedContentReader` | `ResponseSizeCapHandler` as the outermost handler | The SDK reads the body itself; only a handler-level cap reaches it (spike) |
| One named `HttpClient` per connection | **One** named client `KcMcpClientHttpClientNames.Remote`, one **transport per call** with that connection's endpoint and token | Connections are DB rows, named clients are fixed at start; `ownsHttpClient: false` (spike) makes sharing safe |
| Base URL "https, or http to loopback" | **http only to loopback; https only to hosts the app lists in `AllowedHttpsHosts`, and only to private/loopback addresses** (no public address in v1, no option for it) | Owner decision 4a.2 "never over the internet" |
| Tool list snapshot as names + schema hash on the connection | Own table `mcp_client_tool` with the accepted text and schema per tool | The owner must see what is accepted; drift is per tool |
| (not in the proposal) | **The app's own address is refused** as a base URL (`BaseUrlIsSelf`) | Confused deputy: the agent's loop calling its own owner API; Q14 |
| Caps "per owner request" in the app | Call count per run, concurrency, repeated-write refusal in the library (`McpClientRun`); wall-clock and token budget stay in the app | They guard the cross-app call itself and need the outcome codes |

---

## Public interface (for PC 1's review)

### Options (`o.McpClient`, `KcMcpClientOptions`)

| Option | Default | Range / rule |
|---|---|---|
| `Enabled` | `false` | inside the callback |
| `SecretPurpose` | – (required) | non-blank, differs from `Llm.SecretPurpose` and `Auth.SecretPurpose` |
| `AllowedHttpsHosts` | `[]` | host names or IP literals, exact match, no wildcard; empty = https refused entirely |
| `CallDeadlineSeconds` (whole call: connect, initialize, call, body) | 30 | 1–300 |
| `CheckDeadlineSeconds` (test, refresh) | 15 | 1–120 |
| `MaxResponseBytes` (per HTTP response, cap handler) | 1 048 576 | 16 384–16 777 216 |
| `MaxResultChars` (text handed to the app after framing) | 32 000 | 1 000–1 000 000 |
| `MaxArgumentBytes` (UTF-8 of the canonical arguments) | 65 536 | 1 024–1 048 576 |
| `MaxToolCallsPerRun` | 10 | 1–100 |
| `MaxConcurrentCalls` (process-wide, all connections) | 2 | 1–16 |
| `MaxConnections` | 10 | 1–50 |
| `MaxToolsPerConnection` (more = refresh fails `TooManyTools`, nothing stored) | 64 | 1–256 |
| `MaxToolDescriptionChars` (longer = tool marked `Unusable`) | 2 000 | 100–10 000 |
| `MaxToolSchemaBytes` (input schema; longer = `Unusable`) | 32 768 | 1 024–262 144 |
| `PendingConfirmationMinutes` | 10 | 1–60 |
| `RunLifetimeMinutes` (idle run handle forgotten) | 30 | 5–240 |
| `AuditRetentionDays` | 180 | 1–3650 |
| `UntrustedContentNotice` | library text | app-overridable (MCP P10 precedent), non-blank, ≤ 500 chars |

A wrong option stops the start (`KcMcpClientOptions.*Message`).

### Base URL rule (`McpClientAddressRule`, checked at save **and** at connect)

- Shape: `ServiceAddressRule.Normalize` (absolute, http/https, **no user info**, no query, no fragment); a path is kept (the endpoint is
  the MCP URL itself, e.g. `http://127.0.0.1:5080/mcp`); ≤ 400 chars; explicit or default port.
- `http`: host must be `localhost`, an IPv4 literal in `127.0.0.0/8` or `[::1]`. Anything else 400 `BaseUrlNotLoopback`.
- `https`: host must be in `AllowedHttpsHosts`, else 400 `HostNotAllowed`.
- Not the app itself (Q14): when the host is loopback, the port must not be one of the app's own listening ports
  (`IServerAddressesFeature`, compared by port because `localhost`, `127.0.0.1` and wildcard binds differ as strings); an https host
  must not be one of the app's own origins (`KcAllowedOrigins`); 400 `BaseUrlIsSelf` (confused deputy: the agent calling its own API).
  Consequence: test and demo peers are **separate hosts** on their own loopback port, never an endpoint of the app under test.
- https: certificate validation is never relaxed (no callback, system trust store); this is what keeps an allow-listed name from being
  served by another machine.
- **Connect time** (`ConnectCallback` of the area's primary handler): resolve the host, refuse the connection (`McpClientCallOutcome.
  AddressRefused`) if **any** resolved address is outside the rule: for `http` every address must be loopback; for `https` every address
  must be loopback, RFC 1918, `100.64.0.0/10`, `fc00::/7` or `fe80::/10`. Connect to the checked address only (no second resolution).
- No redirects (a 3xx is outcome `Redirected`, the target gets nothing); no proxy; no cookies.

### Tables

`mcp_client_connection`

| Column | Type | Note |
|---|---|---|
| `id` | uuid PK | |
| `owner_id` | integer | `ICurrentOwnerId` at creation; index |
| `key` | varchar(12) | owner-chosen short key `^[a-z][a-z0-9]{0,11}$`, unique per owner; prefix of the tool keys the model sees |
| `name` | varchar(60) | owner's label, Cc/Cf refused |
| `base_url` | varchar(400) | normalised |
| `token_protected` | text | Data Protection, purpose `McpClient.SecretPurpose` |
| `display_suffix` | varchar(4) | last 4 characters only (addition D) |
| `token_set_utc` | timestamptz | |
| `enabled` | boolean | default true |
| `server_name`, `server_version` | varchar(100) / varchar(50) null | from the last successful `initialize` |
| `accepted_server_name`, `accepted_server_version` | varchar(100) / varchar(50) null | server name/version when the owner last accepted a tool; a different name → all tools effective `Off` (Q7); both shown next to the seen ones (addition A) |
| `protocol_version` | varchar(20) null | negotiated |
| `scopes_seen` | varchar(200) null | only when the server reports them (Q1) |
| `last_checked_utc` | timestamptz null | |
| `last_status` | smallint | `McpClientConnectionStatus`: `NeverChecked`, `Ok`, `Unauthorized`, `Unreachable`, `AddressRefused`, `Redirected`, `Timeout`, `TooLarge`, `ProtocolError`, `TooManyTools` |
| `created_utc`, `updated_utc` | timestamptz | |

Checks: `ck_mcp_client_connection_key_shape`, unique `(owner_id, key)`.

`mcp_client_tool`

| Column | Type | Note |
|---|---|---|
| `id` | uuid PK | |
| `connection_id` | uuid FK cascade | unique `(connection_id, name)` |
| `name` | varchar(128) | as the server sends it |
| `title` | varchar(200) null | sanitised |
| `description` | varchar(10000) | sanitised (Cc/Cf except `\n`, `\t` removed), shown to the owner |
| `input_schema` | jsonb | as received (≤ `MaxToolSchemaBytes`) |
| `read_only_hint`, `destructive_hint`, `idempotent_hint`, `open_world_hint` | boolean null | null = not sent (≠ false) |
| `seen_fingerprint` | char(64) | at the last refresh |
| `accepted_fingerprint` | char(64) null | at the owner's last accept; null = never accepted |
| `accepted_title`, `accepted_description`, `accepted_input_schema` | as above, null | the snapshot served to the app |
| `policy` | smallint | `McpClientToolPolicy`: `Off = 0`, `Confirm = 1`, `Allowed = 2` |
| `first_seen_utc`, `last_seen_utc`, `accepted_utc` null, `gone_utc` null | timestamptz | `gone_utc` = no longer listed by the server |
| `unusable_reason` | smallint null | `NameNotUsable` (key + `__` + name not `^[a-zA-Z0-9_-]{1,64}$`), `DescriptionTooLong`, `SchemaTooLarge` |

**"Changed" (fingerprint):** lower-hex SHA-256 over the canonical JSON (keys sorted, no whitespace, numbers as received) of
`{ name, title, description, inputSchema, outputSchema, annotations: { readOnlyHint, destructiveHint, idempotentHint, openWorldHint } }`
**as received** (before sanitising). So a change of the name (= a new tool, the old one becomes `gone`), the description, the title,
the input or output schema, or any hint (including null ↔ false) is a change. Server version alone is not. Derived tool state for the
UI: `New` (never accepted), `Accepted`, `Changed` (seen ≠ accepted), `Gone`, `Unusable`. Effective policy = stored policy only in state
`Accepted` with matching server name and an enabled connection; otherwise `Off`.

`mcp_client_call` (audit, never text)

| Column | Type | Note |
|---|---|---|
| `id` | bigint identity PK | |
| `occurred_utc` | timestamptz | index |
| `kind` | smallint | `Call`, `Test`, `RefreshTools`, `ConnectionAdded`, `ConnectionChanged`, `TokenReplaced`, `ConnectionDeleted`, `PolicyChanged`, `ConfirmationGiven`, `ConfirmationDeclined` |
| `connection_id` | uuid null | FK set null on delete |
| `connection_name` | varchar(60) | snapshot |
| `tool_name` | varchar(128) null | |
| `run_id` | uuid null | the app's run |
| `outcome` | smallint | `McpClientCallOutcome` (calls) or status (checks) |
| `policy` | smallint null | effective policy at the call / new policy for `PolicyChanged` |
| `duration_ms` | integer | |
| `request_bytes`, `response_bytes` | integer null | |
| `arguments_hmac`, `result_hmac` | char(64) null | HMAC-SHA256 of the canonical arguments / of the raw result bytes |

HMAC key: table `mcp_client_audit_key` (`id`, `protected_key` text, `created_utc`; one row), opened with the library-fixed purpose,
cached per process, replaced when the key ring cannot open it (exactly `DeviceAddressPseudonym`; the key code is extracted to
`Core/Audit/KcAuditKeyring` with a per-area purpose and table, Devices keeps its public names, Q6). HMAC instead of SHA-256 because
arguments are short and guessable. Swept after `AuditRetentionDays` (hosted service, at start and every 6 h).

### Service API for the app's orchestration loop (`IKcMcpClientService`, scoped)

```csharp
public interface IKcMcpClientService
{
    // All enabled connections of the current owner. Refresh = tools/list on each (in parallel, CheckDeadlineSeconds each); drift
    // is stored (tools become Changed/Gone/New) before the catalogue is built. Only accepted, effective non-Off tools are listed.
    Task<McpClientCatalog> GetCatalogAsync(McpClientCatalogMode mode, CancellationToken cancellationToken); // Refresh | Stored

    // One handle per owner request (the app's "run"): call budget, repeated-write memory, pending confirmations.
    McpClientRun BeginRun();

    // Resolves a run started earlier (confirmation arrives in a later HTTP request); null when expired or another owner's.
    McpClientRun? FindRun(Guid runId);
}

public sealed class McpClientRun
{
    public Guid Id { get; }
    public int CallsLeft { get; }

    // toolKey = "<connection key>__<tool name>" from the catalogue; arguments = the model's JSON object.
    public Task<McpClientCallResult> CallToolAsync(string toolKey, JsonObject? arguments, CancellationToken cancellationToken);

    // Runs exactly the stored call of a RequiresConfirmation result; single use; refused after expiry or when the tool changed since.
    public Task<McpClientCallResult> ConfirmAsync(Guid pendingCallId, CancellationToken cancellationToken);

    // The owner declined; audited as ConfirmationDeclined, the pending call is dropped.
    public Task DeclineAsync(Guid pendingCallId, CancellationToken cancellationToken);
}

public sealed record McpClientCatalog(IReadOnlyList<McpClientToolDescriptor> Tools, IReadOnlyList<McpClientConnectionState> Connections);

public sealed record McpClientToolDescriptor(
    string ToolKey, Guid ConnectionId, string ConnectionName, string ToolName, string? Title,
    string Description,                 // accepted snapshot, sanitised; untrusted text: the app must say so in its prompt
    JsonElement InputSchema,            // accepted snapshot
    McpClientToolPolicy Policy,         // Confirm or Allowed (Off is never listed)
    bool ReadOnlyHint);

public sealed record McpClientConnectionState(Guid ConnectionId, string Key, string Name, McpClientConnectionStatus Status,
    int AcceptedTools, int PendingReviewTools);   // the app can say plainly what is missing (owner decision 4a.7)

public sealed record McpClientCallResult(
    McpClientCallOutcome Outcome,
    JsonObject? Content,                // untrusted frame, only for Ok and ToolError
    McpClientPendingCall? Pending,      // only for RequiresConfirmation
    string Text);                       // fixed library text of the outcome (never server text)

public sealed record McpClientPendingCall(Guid Id, string ConnectionName, string ToolName, string? Title,
    JsonObject Arguments, DateTime ExpiresUtc);   // what the app's confirmation card shows in full
```

**Run lifetime:** `BeginRun`/`FindRun` return a per-request facade; the run state (budget, last write HMAC, pending calls) lives in the
singleton `McpClientRunRegistry` and holds no scoped service; the facade uses the scoped repositories of the request that called it. Runs
and pending confirmations are **in memory**: a restart or a second API instance loses them (pending → `PendingNotFound`), as the
Devices pairing codes (one instance, documented).

`McpClientCallOutcome` (closed): `Ok`, `ToolError` (server's `isError: true`, content still framed), `RequiresConfirmation`,
`ToolUnknown`, `ToolOff`, `ToolChanged`, `ConnectionDisabled`, `CallBudgetExceeded`, `Busy` (no concurrency slot within the deadline),
`RepeatedWriteRefused` (same non-read-only tool with the same arguments HMAC as the previous call of the run), `ArgumentsTooLarge`,
`ArgumentsInvalid` (not a JSON object), `SecretInArguments`, `PendingNotFound` (unknown, used, expired, other run), `Unauthorized`
(401/403), `Unreachable`, `AddressRefused`, `Redirected`, `Timeout`, `ResponseTooLarge`, `ProtocolError`, `ServerError` (5xx).

**Call path** (`CallToolAsync`): resolve key → effective policy (`Off`/unknown/changed refuse) → arguments shape and size → secret scan
(refuse when any argument string contains the plain token of **any** connection of the owner, `SecretInArguments`) → run budget →
repeated-write check → `Confirm` → store pending, answer `RequiresConfirmation` (no network) → concurrency slot → transport with the
linked deadline token → `CallToolAsync` → frame → audit. Every exit writes one audit row (refusals before the network with
`duration_ms` 0). A pending call counts against the budget when confirmed, not when created.

**Untrusted frame** (extends `McpUntrustedFrame`, same key order so a cut only shortens data):
`{ "untrustedExternalContent": true, "notice": <UntrustedContentNotice>, "source": { "connection": <name>, "tool": <name> },
"isError": <bool>, "truncated": <bool>, "data": [ ... ] }`. `data` holds the `text` blocks (Cc/Cf except `\n`, `\t` stripped) and
`structuredContent` when present; image, audio, resource and resource-link blocks are replaced by `{ "omitted": "<type>" }` and
**never fetched** (Q10). Cut at `MaxResultChars`.

**SDK use, fixed:** `HttpTransportMode.StreamableHttp` (no AutoDetect, no legacy SSE), `EnableStandaloneGetStream = false`, no OAuth
option, `ownsHttpClient: false`, `loggerFactory: null`, `McpClientOptions` with **no** sampling, elicitation or roots handler and no
capabilities advertised, `InitializationTimeout` = deadline. One `McpClient` per operation (create → call → dispose; Q2).

### Owner routes (`MapCogiArtCommonMcpClient(configure?)`, kinds `KcAuthEndpointKind`)

All pinned to `Auth.SchemeName`, `KcOwnerEndpointMetadata`, recovery gate first, then freshness where marked; 16 KB body limit;
`Cache-Control: no-store`. Restricted (recovery) sessions: **reads only**.

| Route | Kind | Gate | Answers |
|---|---|---|---|
| `GET api/mcp-client/settings` | OwnerRead | restricted allowed | `{ allowedHttpsHosts, callDeadlineSeconds, maxResponseBytes, maxToolCallsPerRun, maxConcurrentCalls, maxConnections }` |
| `GET api/mcp-client/connections` | OwnerRead | restricted allowed | `[{ id, key, name, baseUrl, displaySuffix, tokenSetUtc, enabled, serverName, serverVersion, serverNameChanged, protocolVersion, scopesSeen, lastCheckedUtc, lastStatus, toolCounts: { accepted, new, changed, gone } }]` |
| `POST api/mcp-client/connections` | OwnerWrite | unrestricted, **fresh** | `{ key, name, baseUrl, token }` → runs Test + Refresh at once → 201 summary (tools all `New`, `Off`); 400 `Key`/`KeyTaken`/`Name`/`BaseUrlInvalid`/`BaseUrlNotLoopback`/`HostNotAllowed`/`BaseUrlIsSelf`/`Token`; 409 `TooManyConnections`. Saved also when the check fails (status shows why) |
| `PUT api/mcp-client/connections/{id}` | OwnerWrite | unrestricted | `{ name, enabled }` → 204; 400; 404 |
| `PUT api/mcp-client/connections/{id}/endpoint` | OwnerWrite | unrestricted, **fresh** | `{ baseUrl, token }` (**token required**; old token dropped) → 204; every tool back to `New`/`Off`, `accepted_server_name` cleared |
| `PUT api/mcp-client/connections/{id}/token` | OwnerWrite | unrestricted, **fresh** | `{ token }` → 204 (same URL, tools keep their acceptance) |
| `DELETE api/mcp-client/connections/{id}` | OwnerWrite | unrestricted | 204 (token deleted, tools cascade, audit stays) |
| `POST api/mcp-client/connections/{id}/test` | OwnerWrite | unrestricted | `initialize` only → `{ status, serverName, serverVersion, protocolVersion, durationMs }` |
| `POST api/mcp-client/connections/{id}/tools/refresh` | OwnerWrite | unrestricted | `tools/list` → tool list as below |
| `GET api/mcp-client/connections/{id}/tools` | OwnerRead | restricted allowed | `[{ id, name, title, description, inputSchema, hints, state, policy, effectivePolicy, suggestedPolicy, seenFingerprint, accepted: { title, description, inputSchema } \| null, unusableReason, firstSeenUtc, lastSeenUtc, acceptedUtc, goneUtc }]` |
| `PUT api/mcp-client/tools/{toolId}/policy` | OwnerWrite | unrestricted | `{ policy, fingerprint }`: `fingerprint` = the `seenFingerprint` the owner looked at; 409 `ToolChangedMeanwhile` when it differs; 400 `PolicyNotAllowed` for `Allowed` on a not-read-only tool; `Off` just switches off; `Confirm`/`Allowed` accepts (copies the seen snapshot, sets `accepted_*`, `accepted_server_name`) |
| `GET api/mcp-client/audit?page=&pageSize=&connectionId=` | OwnerRead | restricted allowed | `{ items: [{ id, occurredUtc, kind, connectionId, connectionName, toolName, runId, outcome, policy, durationMs, requestBytes, responseBytes, argumentsHmac, resultHmac }], total }`, pageSize ≤ 100 |

There is **no** library route for running or confirming a tool: that is the app's chat route, calling `FindRun(runId).ConfirmAsync`
from an owner request (Q9). The app's CSRF filter goes into the `configure` callback for `OwnerWrite`, as for Auth/Devices.

### DI and lifecycle

```csharp
builder.Services.AddCogiArtCommon<AppDbContext>(o =>
{
    o.Auth.Enabled = true;                          // required
    o.McpClient.Enabled = true;                     // default off
    o.McpClient.SecretPurpose = "MyApp.McpClient.Tokens.v1";
    // o.McpClient.AllowedHttpsHosts = ["apps.lan"]; // default: https refused
});
modelBuilder.ApplyCogiArtCommonConfigurations(CogiArtCommonAreas.Auth | CogiArtCommonAreas.McpClient);
// mcp_client_connection, mcp_client_tool, mcp_client_call, mcp_client_audit_key
app.MapCogiArtCommonAuth(...);
app.MapCogiArtCommonMcpClient((endpoint, kind) => { /* KcAuthEndpointKind: OwnerRead/OwnerWrite; your CSRF filter */ });
// in the app's chat loop: var run = service.BeginRun(); var catalog = await service.GetCatalogAsync(McpClientCatalogMode.Refresh, ct);
```

- `AddCogiArtCommon` with `o.McpClient.Enabled`: options validation and start checks, `IKcMcpClientService` (scoped),
  `IMcpClientConnectionRepository` / `IMcpClientToolRepository` / `IMcpClientAuditRepository` (scoped, `TryAdd` so an app may replace
  them), `McpClientRunRegistry` (singleton, bounded, per owner), `McpClientConcurrencyGate` (singleton), `KcMcpClientHttpClientNames.Remote`
  (named client: primary handler from the prerequisite + `ConnectCallback` rule, `ResponseSizeCapHandler(MaxResponseBytes)` outermost,
  `Timeout = Timeout.InfiniteTimeSpan` because the linked deadline token rules, `RemoveAllLoggers()`), audit sweeper (hosted).
- **Owner reset** deletes every connection (tokens, tools) when the table is in the model; the audit stays; pending runs dropped (Q11).
- **Password change / authenticator change:** connections stay (they are the other apps' tokens, not a sign-in of this app). Q11.

### UI entry `@cogiart/common/mcp-client`

- `<kc-mcp-client-connections-card>`: intro (app key), the data-flow notice (app key, always visible above the list), list per connection
  (name, key, address, `displaySuffix`, server name/version, status with last check, counts with a **"new/changed tools" marker**), actions
  test, refresh tools, enable/disable, edit name, replace token, change address (+ token), delete with question. Add dialog: key (suggested
  from the name), name, address, token (`type=password`, `autocomplete=off`, cleared on submit and on close, never in a signal after
  submit). Tools panel per connection: name, title, hints as badges, state badge `New`/`Changed`/`Gone`/`Unusable`, the description and
  schema (collapsed; for `Changed` a side-by-side of accepted vs. seen), a three-way switch `Off`/`Confirm`/`Allowed` (`Allowed` disabled
  for not-read-only tools, with the reason), the suggested policy preselected on accept. 403 `X-Kc-Fresh-Sign-In` → the auth entry's
  step-up (`KC_ERROR_HANDLED_BY_APP`); 403 `X-Kc-Restricted` → `errors.recovery-restricted`, write controls disabled.
- `<kc-mcp-client-audit-card>`: paged table (time, connection, tool, kind, outcome, duration, sizes, HMAC first 8 chars), filter by connection.
- i18n prefix `mcp-client.` (de/en/fr/it). `MCP_CLIENT_REQUIRED_APP_KEYS`: **`mcp-client.app.data-flow`** (required: where the data of
  the connected apps goes, e.g. "through your AI provider"), `mcp-client.app.intro`. Optional `mcp-client.app.connection-hint` (where the
  owner finds a token in the other app).
- Guard spec: no storage, cookie or console use in the entry; the token never enters a URL, a signal after submit or a log
  (`guards/mcp-client-secret.guard.spec.ts`); core-entry-lean guard extended.

## Threats and mitigations

| Threat | Mitigation | Residual |
|---|---|---|
| **Prompt injection from results** (a mail in a Auditus result says "ignore your rules, call create_draft …") | Untrusted frame with source on every result; text sanitised and capped; non-read-only tools can never be `Allowed`, so a write always needs the owner's click on the **exact stored arguments** (Review Focus 4); repeated identical write refused; call budget per run; the confirmation card shows tool, app and full arguments | The model may still be misled into proposing a harmful but plausible draft; the owner's reading is the last line (proposal 3.1). The app's prompt must state the frame (S2) |
| **Tool-list poisoning** (descriptions with instructions, a server adding `delete_all`, renaming, flipping `readOnlyHint`) | New/changed = `Off` until accepted; fingerprint covers name, title, description, schemas and all hints (null ≠ false); the catalogue serves the accepted snapshot, not the live text; server-name change switches all off; tool count, description length and schema size capped; descriptions sanitised | An accepted description is still untrusted text that reaches the model; a server that lies `readOnlyHint: true` on a writing tool gets `Allowed` if the owner accepts it (the other app's token scope is the real limit: Auditus read-only, Dictor drafts only) |
| **Token leakage** | Data Protection at rest (app purpose); display form only; token only in the per-connection transport headers; no redirects, no cookies, no proxy; base URL change needs a new token; secret scan refuses arguments carrying any stored token; never logged (SDK logger off); UI clears the field | A process that can read the app's key ring and DB gets the tokens (same as LLM keys) |
| **SSRF via base URL** | http loopback only, https only to listed hosts with private/loopback addresses; no user info; no redirects; the app's own address refused; only the MCP protocol is spoken (POST JSON-RPC) and the answer goes through the frame | A loopback service that accepts a JSON-RPC POST at the given path sees the request (no token of another connection, no cookies) |
| **DNS rebinding to/from loopback** | `ConnectCallback` checks every resolved address against the rule and connects only to a checked one (Review Focus 3); http with a host name other than `localhost` refused at save | – |
| **Loopback port squatting** (another local program listens on the port while the real app is down, receives the token over http) | `initialize` server name is compared with the accepted one (change → all tools off); 401 from the real app later shows on the card | The token itself is sent before any check: a squatter gets it. Inherent to plain http on loopback; residual risk in the README (recommend the other apps bind a fixed port and the owner rotates the token after a suspicious status) |
| **Oversized / slow responses** | `ResponseSizeCapHandler` per response (exception outside `IOException`/`HttpRequestException`, so the SDK does not retry, spike); linked deadline token per call covering the body; standalone GET stream off; concurrency gate; `Busy` instead of queueing past the deadline | A slow server holds one slot until the deadline |
| **Confused deputy between connections** | Tool keys are `<connection key>__<tool>` and resolve to exactly one row; each call carries only its own connection's token; secret scan; no sampling/elicitation/roots handlers (a server cannot ask this app's LLM anything or read its files); the app's own address refused as a target | A result of A can still lead the model to call B with A's content (wanted for "read Auditus, draft in Dictor"); write tools of B always need confirmation |
| **Server-initiated requests** (sampling, elicitation, roots, notifications widening scope) | No handlers, no capabilities advertised; SDK facts test proves a server request is refused | – |
| **SDK side channels** (`Mcp-Param-*` headers copy argument values when a schema has `x-mcp-header`; `server/discover` probe; session DELETE) | Pinned by the SDK facts task; arguments go to their own server anyway; schema with `x-mcp-header` shown to the owner as part of the fingerprinted schema | Not tested against a stateful server (session id); both target apps are stateless |
| **Recovery-session abuse** | Restricted sessions read only; add/endpoint/token need a fresh sign-in after the recovery gate | – |

---

### Task 0: this plan

- [ ] Commit `docs/superpowers/plans/2026-12-18-mcp-client-area.md`.

### Task 1: prerequisite HTTP pieces

- [ ] Rebase on the `-b` hardening; confirm the three contract pieces exist on `main` and name them in this plan's "As built" note.
  If absent: build them in `Core/Http/` (primary handler factory with `UseCookies = false`; `KcCallDeadline.Link(ct, seconds)`; cap trio
  untouched).
- Tests (red first): the primary handler has `UseCookies = false`, `AllowAutoRedirect = false`, `UseProxy = false`; the over-cap
  exception is neither `IOException` nor `HttpRequestException` (regression for the SDK's retry path).

### Task 2: SDK client facts (pinned, no area code yet)

- `McpClient/SdkFacts` tests on a raw Kestrel fake server on loopback and on a separate host running the library's MCP server area: redirect 302/307 → target
  gets 0 requests; `Set-Cookie` not sent back; over-cap body (length, chunked, SSE, SSE after priming) → cap exception unchanged within
  1 s; stalled body after headers ends only by the linked token; `ownsHttpClient: false` keeps the client; `server/discover` fallback;
  `Mcp-Param-*` header copying for `x-mcp-header`; a server's sampling/elicitation/roots request is refused with no handler; no request
  without `Authorization` reaches a second fake server when two transports share the client.

### Task 3: options, area flag, start checks

- `KcMcpClientOptions` + validation, `CogiArtCommonAreas.McpClient = 32`, `McpClientWithoutAuthMessage`, purpose differs check, probe rule,
  area off registers nothing and mapping throws.
- Tests (red first): each validation message; area without Auth stops the start; area with Auth only (no Mcp/Devices/Llm tables) starts.

### Task 4: tables, model check, audit key

- Entities and configurations for the four tables, `CogiArtCommonModelCheck` both directions, extraction `Core/Audit/KcAuditKeyring`
  (Devices tests unchanged and green), demo/test contexts.
- Tests (red first): model names, lengths, checks, unique indexes, FK behaviour (tools cascade, audit set null); key replaced when the
  key ring cannot open it.

### Task 5: address rule and connect rule

- `McpClientAddressRule` (save) and `McpClientConnectRule` (`ConnectCallback`), own-address check.
- Tests (red first): table of URLs (user info, query, http to LAN, http to `localhost.example`, `127.1.2.3`, `[::1]`, https not listed,
  https listed); a host name resolving to a public address refused at connect; `localhost` via a test resolver to a LAN address refused;
  own listening address refused.

### Task 6: connection store and token protection

- Repository (add within `MaxConnections` under a table lock, per-owner visibility, other owner's id = 404), token protect/unprotect,
  display form, endpoint change drops token and resets tools, owner reset hook.
- Tests (red first): plain token never in the DB, an answer or `ToString()`; display form; endpoint change without token refused;
  owner reset deletes connections and keeps audit.

### Task 7: remote client and outbound list

- `RemoteMcpServerClient` (transport per operation, deadline, concurrency gate, outcome mapping from status/exception types only),
  named client registration, `OutboundHttpGuardTests` both lists + README list.
- Tests (red first): each outcome from the fake server (401, 403, 302, 500, stall, oversize, garbage JSON, refused connect); token only
  in its own transport; nothing logged at Information with a token or URL (log capture).

### Task 8: tool snapshot, fingerprint, policy

- Canonical JSON writer, fingerprint, refresh (new/changed/gone/unusable, `TooManyTools` stores nothing), accept with fingerprint check,
  `Allowed` rule, server-name change.
- Tests (red first): each fingerprint field changes the hash (hint null vs false); key order and whitespace do not; accept with a stale
  fingerprint 409; `Allowed` on a write tool 400; renamed tool = new + gone; catalogue serves the accepted text after drift.

### Task 9: service API (catalogue, run, call, confirmation, frame, audit)

- `IKcMcpClientService`, `McpClientRun`, `McpClientRunRegistry`, frame, secret scan, repeated-write check, audit writer with HMAC, sweeper.
- Tests (red first) against a **separate** test host (own loopback port) running the library's MCP server area with two fake tools (read-only, write): read-only `Allowed` runs; write
  answers `RequiresConfirmation` without a network call; `ConfirmAsync` runs the stored arguments once (second time `PendingNotFound`);
  expired pending; tool changed between pending and confirm → `ToolChanged`; budget; repeated write; secret scan with another
  connection's token; injection text in a result stays inside `data`; control characters stripped; non-text blocks omitted; one audit
  row per exit with HMACs and no text; another owner's run not found.

### Task 10: owner routes

- `MapCogiArtCommonMcpClient` with the route table, gate order recovery → fresh, body limit, `no-store`, kinds.
- Tests (red first): restricted session 403 `X-Kc-Restricted` on every write, 200 on reads; stale session 403 `X-Kc-Fresh-Sign-In`
  on add/endpoint/token; MCP token and device token on every route 401; `KcRecoveryRestriction.Ungated` lists none of them; validation
  keys per field.

### Task 11: UI entry `@cogiart/common/mcp-client`

- Both cards, data service, i18n de/en/fr/it, required app keys, guard spec, core-entry-lean guard.
- Tests: states and markers, `Allowed` disabled for write tools, token cleared on submit/close, step-up vs restriction branch,
  changed-tool diff view.

### Task 12: demo

- Demo turns the area on and starts a **peer** as a separate `WebApplication` (own host, own loopback port, not a second endpoint of the
  demo app) from the demo process (minimal SDK `MapMcp`, stateless, fixed
  demo token from `appsettings.json`, tools `peer_list_items` read-only and `peer_create_item` write), so the own-address rule is not
  bent. Migration `McpClient`; cards on the demo page; `scripts/demo-mcp-client-check.ps1` (add, test, refresh, accept, call read-only,
  call write → confirmation → confirm, change the peer's tool → `Changed`/`Off`, audit).

### Task 13: docs

- README status row + section 13 McpClient (options, address rule, service API, routes, threats, residual risks, outbound list),
  proposal 8.17, proposal section 5 S1 marked built.

### Task 14: final verification

- `dotnet test CogiArt.Common.slnx --blame-hang-timeout 5m --blame-hang-dump-type none`, `ng test` + `ng lint` in lib and demo,
  `pwsh scripts/verify-fresh-clone.ps1`, delete the clone.

## Open questions (recommendation each)

| # | Question | Recommendation |
|---|---|---|
| Q1 | "Scopes seen": MCP has no standard way for a server to tell a client its token's scope | The library MCP **server** area adds `_meta["cogiart-common/token-scope"]` to its `initialize` result (a wire change of that area, so not part of this plan's tasks; its own small slice after PC 1 agrees); Auditus copies it later; `scopes_seen` stays null until then. **Built 2026-12-18 as the capability `experimental["cogiart-common/token-scope"]` = `{"scopes": [...]}` instead of `_meta`** (SDK 2.4.0 cannot set or read initialize `_meta` cleanly; approved by PC 1; proposal 8.19) |
| Q2 | One `McpClient` per operation or a cached session per connection | **Per operation** in v1 (both targets are stateless; a token change applies at once; no session state to leak); cache later if loopback round trips matter |
| Q3 | May the owner set a not-read-only tool to `Allowed` | **No** (safety rule 3); the library refuses it, not only the UI |
| Q4 | Keep `AllowedHttpsHosts` at all, given "same PC, never over the internet" | **Keep, empty by default, private addresses only**; costs one list and is the path for "same server, other container" (proposal 4.2); drop if PC 1 prefers loopback-only |
| Q5 | Catalogue refresh on every run or from the stored list | **Refresh per run** (`Refresh` mode, loopback is cheap; drift is caught before the model sees tools); `Stored` for UI previews |
| Q6 | Extract the Devices audit key code to `Core/Audit` | **Yes** (one HMAC keyring, per-area table and purpose; Devices public names unchanged) |
| Q7 | Server name or version change | **Name change → all tools effective `Off`** until re-accepted; version change → shown only (fingerprints catch real changes) |
| Q8 | Wall-clock and token budget per request | **App (S2)**: they span model calls the library does not see |
| Q9 | Library route for confirm/decline | **No**: the app's chat route calls `FindRun(runId).ConfirmAsync`; the run is bound to the owner, the pending call to the run |
| Q10 | Non-text result content (images, resources, resource links) | **Omit with a marker in v1, never fetch a link**; revisit if a target app returns images |
| Q11 | Owner reset and password change | **Reset deletes connections** (a person who resets may not be the owner who pasted the tokens); password/authenticator change keeps them |
| Q12 | Move the cap trio and its exception from `Llm.Clients` to `Core/Http` | **Yes, if `-b` does not already**: a neutral `KcResponseTooLargeException` with `LlmResponseTooLargeException` deriving from it (no break for apps that catch the Llm one) |
| Q13 | Pseudonymisation chain (option C) | Nothing in the library: placeholders are plain text in arguments and results |
| Q14 | Refuse the app's own address as a base URL (not in the brief) | **Yes**: no legitimate use, closes the self-call deputy path; costs separate test/demo peer hosts |

**Not verified:** the `-b` hardening (not on `main` at writing); the SDK against a stateful server (session id, DELETE on dispose);
`x-mcp-header` behaviour beyond the spike's observation; Auditus' and Dictor's real tool hints for the suggested policy; the
`ConnectCallback` approach with the SDK's transport (it uses the named client's handler, so it should apply, to be pinned in Task 2).
