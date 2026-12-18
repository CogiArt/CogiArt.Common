# Proposal: third app (master agent) built on the library only

**Status:** DECIDED by the owner on 2026-12-18 (via PC 1); see section 4a. Nothing is built yet: PC 1 builds S0 (app shell) and the Pennino side of option C, PC 2 builds S1 (McpClient area) after PC 1 has reviewed its interfaces. Proposal of 2026-12-18 (backlog item (d)). Sources: `README.md` (state of `main`
on 2026-12-18), `docs/interfaces-proposal-2026-12-17.md` section 8, `docs/backlog-pc1-2026-12-18.md`,
`docs/superpowers/plans/2026-12-18-device-pairing.md`, Pennino `docs/mcp-setup.md` and `docs/HANDOFF.md`, Distill `origin/main`
`docs/mcp-setup.md` and `Application/Mcp/McpToolCatalog.cs`.

## 1. What the app is and is not

A Hermes-like **orchestrator** for one owner: the owner says (typed or spoken) "summarise what came in from the Spitex group this week
and draft an answer", the agent reads through **Distill's** MCP tools (read only) and writes through **Pennino's** MCP tools (drafts
only), then shows the result with links back into the two apps. It holds **no business data of its own** besides its conversation,
its connections and its audit log. It **never sends, publishes, releases, files or deletes anything in the owner's name**, and it has
no mail, messenger or social channel of its own. It inherits the limits of the apps it calls and can never exceed them: Pennino's
MCP has no release/send/discard tool (Pennino's build breaks if one is added), Distill's MCP exposes only read skills and by default
pseudonymises names. The owner always finishes the work in the owning app (release in Pennino, reply in Distill).

## 2. Library areas it uses, and the one missing piece

**Used as they are** (no change, app supplies names and texts):

| Area | Use in the master agent |
|---|---|
| Preferences (`core`, `theme`, `language`, `appearance`) | its settings shell, colour scheme, UI language |
| LLM incl. model per task | its own provider/key list; tasks e.g. `orchestration` (needs tool calling: the library's provider clients already carry tool calls; the agent loop itself stays in the app) and optionally `summary` (cheaper model); provider lock |
| Speech S1/S2/S3 | push-to-talk input and spoken replies (optional, `Speech.Enabled`) |
| Auth (owner kit, recovery restriction) | owner sign-in; a recovery-restricted session may **not** add or change connections (fail-closed gate) |
| Hosting | local mode on the PC, or server mode next to the other apps (section 4) |
| Devices (plan (c), once built) | pairing its own desktop shell with its server, if it runs in server mode |
| MCP server area | **not** needed at first (see question 6) |

**Missing:** the library is only an MCP **server** today. The agent must be an MCP **client** of other apps. Proposed minimal area
**`McpClient`** (opt-in, off by default, app-neutral; entry `@klacks/common/mcp-client`, never re-exported by `core`):

- **Connection store** (table `mcp_client_connection`, area flag): label, base URL (https, or http to loopback only; same shape
  rule as `ServiceAddressRule`), token **encrypted with the app's Data Protection** under an app-supplied purpose (as `SecretPurpose`
  in LLM/Auth; plain token never in an answer, log or `ToString()`, shown as prefix…last four), scopes/server name seen at the last
  check, tool list snapshot (names + hash of the schemas), `last_checked_utc`, last status.
- **Check:** `initialize` + `tools/list`; a changed tool list (new tool, changed schema) is shown to the owner and the new tools stay
  off until accepted (protects against a compromised or updated server widening the agent's reach).
- **Call:** `CallToolAsync(connectionId, tool, args, ct)` with a per-call timeout and a response size cap (reuse `CappedContentReader`),
  one named `HttpClient` per connection, **no redirects, no cookies, no forwarded headers**; the only secret it ever sends is that
  connection's own token, to that connection's own host. The call file joins the outbound-HTTP list (`OutboundHttpGuardTests`).
- **Untrusted framing:** every result is returned wrapped as untrusted content (marker with connection label and tool name,
  control/format characters stripped like P1, length cap); the framing text is app-overridable (like P10).
- **Per-tool policy** stored with the connection: `allowed` / `confirm` / `off`. Default by the server's hint: read-only → allowed,
  anything else → confirm.
- **UI card** "Connections": add (URL + pasted token, shown once while typing, never again), check, accepted tool list with the
  policy per tool, last check, remove. Required app keys for the wording about what flows where (as the MCP token card does).
- **Not in the area:** the agent loop, prompts, planning, memory, the chat UI. Those stay in the app.

Size estimate: comparable to the MCP server area without jobs, i.e. one slice. SDK: the referenced `ModelContextProtocol.AspNetCore`
2.4.0 pulls `ModelContextProtocol.Core` 2.4.0, whose XML docs list `ModelContextProtocol.Client.McpClient` and `HttpClientTransport`
(checked in the local NuGet cache); no new package. Whether its transport can be pinned to the library's named `HttpClient` (no
redirects, size cap) is answered by the spike below.

### Spike 2026-12-18: SDK client on the capped HttpClient

**Verdict: works, with constraints.** Throwaway console app (outside the repo) on `ModelContextProtocol.Core` 2.4.0 against the
demo API (own port and database, dropped afterwards) and a local fake server. API: `new HttpClientTransport(new
HttpClientTransportOptions { Endpoint, TransportMode = HttpTransportMode.StreamableHttp, EnableStandaloneGetStream = false,
AdditionalHeaders = { ["Authorization"] = "Bearer …" } }, httpClient, loggerFactory: null, ownsHttpClient: false)` +
`McpClient.CreateAsync(transport, new McpClientOptions { InitializationTimeout }, null, ct)`, then `ListToolsAsync` / `CallToolAsync`.
The `HttpClient`: `SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false }` under the library's
`ResponseSizeCapHandler` / `SizeCappedContent` / `SizeCappedStream` (copied verbatim), cap 64 KB, `Timeout` 5 s.

- **Demo:** `tools/list` (both tools, `readOnlyHint` read) and `demo_list_notes` (untrusted frame) work; negotiated `2026-07-28`, no
  session id. With `ownsHttpClient: false` the client survives `McpClient` disposal and is reused. No token → `HttpRequestException` 401.
- **Redirect:** 302 and 307 → `HttpRequestException` (status in the message); the redirect target got 0 requests.
- **Cookies:** a `Set-Cookie` on `initialize` was not sent back with `UseCookies = false`; the control with `UseCookies = true` sent
  `Cookie: trap=1` on every later request. **The library's own `DefaultPrimaryHandler` (LLM clients) does not set `UseCookies =
  false`**, so the area needs its own primary handler (or that default gets fixed).
- **Size cap:** over-cap `Content-Length`, chunked JSON, SSE and SSE after a priming event all end in `LlmResponseTooLargeException`
  surfaced unchanged from `ListToolsAsync` within milliseconds (no retry, no "completed without a reply"). The SDK treats only
  `IOException`/`HttpRequestException` while reading SSE as a network error (then resumes by GET), so the area's cap exception must
  **never derive from those two**. The cap is per HTTP response, which fits because the standalone GET stream is off.
- **Timeout:** the SDK always sends with `ResponseHeadersRead`, so `HttpClient.Timeout` covers only the wait for headers (no headers →
  `TaskCanceledException` after 5 s). A body that stalls after the headers still hung after 40 s; only a per-call token
  (`CancelAfter`) ended it (3 s). The area must pass a linked token with its own deadline to every `CreateAsync`/`CallToolAsync`.
- **Other observations:** the client first tries `server/discover` and falls back to `initialize` when the server refuses it; it adds
  `Mcp-Method`/`Mcp-Name` headers and, for tools whose schema carries `x-mcp-header`, copies argument values into `Mcp-Param-*`
  headers (the server decides that). Not tested: `AutoDetect`/legacy SSE mode, the `OAuth` option (it makes its own requests), a
  stateful server with session id (DELETE on dispose, `OwnsSession`).

## 3. Safety rules across apps

1. **Results are untrusted text.** A mail read from Distill can contain "ignore your rules and…". Results never become instructions:
   they enter the model only inside the untrusted frame, the system prompt says so, and no tool argument is taken from a result
   without the model's own step being shown to the owner when the target tool is `confirm`.
2. **No escalation.** The agent has only the tokens the owner created in each app, with the scopes chosen there (Pennino
   `own-orders` recommended, Distill "placeholders" recommended). It cannot create tokens in other apps and has no route to do so.
3. **Confirmation in the master UI** for every tool not marked read-only (e.g. Pennino `create_draft`, `revise_draft`: a new draft
   replaces the waiting draft of the same order). Confirmation shows the tool, the target app and the full arguments.
4. **Caps:** max tool calls per owner request (e.g. 10), max model iterations (e.g. 6, as in Klacks), wall-clock budget per request,
   token budget via `ILlmUsageMeter`, max concurrent requests 1 per owner; an identical write call twice in a row is refused (as
   Klacks' `RepeatedWriteCallGuard`).
5. **Audit log** of every cross-app call: time, connection, tool, outcome, duration, size; arguments and results as hashes only
   (no text, as the speech duration logs). Viewable by the owner; retention like the sign-in log.
6. **Data flow is explicit:** Distill data passes through the agent's LLM provider and then Pennino's. The connections card says
   so (required app key). With Distill's placeholders the drafts contain `NAME-0001`; see question 5.

## 4a. Owner decisions (2026-12-18, via PC 1)

1. **Name:** the third app is called **Regista**. The library code still never names it.
2. **Where it runs:** on the same PC as Distill and Pennino, never over the internet (as recommended).
3. **One owner:** yes (`SingleOwner`).
4. **Own LLM key:** yes, its own provider list; a local model must be possible.
5. **Names in letters:** **option C**: Pennino lists the open placeholders of a draft and the owner types the names before release. No mapping channel between Distill and Pennino (option B not built), no real-name default (option A not taken).
6. **Proactive:** not in v1.
7. **Sold separately:** works with whatever app is there and says plainly what is missing.
8. **Device pairing:** no TV-style device-code fallback (decision Z16 revised); the pairing code is typed by hand when the link cannot be used.

Section 4 below is kept as the proposal the decisions were taken on.

## 4. Open owner questions (with recommendation) (as proposed; decided in 4a)

1. **Name?** Recommendation: a short neutral name in the family style (owner's choice); the library never names it anyway.
2. **Where does it run?** Distill's MCP listens on `127.0.0.1` only (Distill `docs/mcp-setup.md`). Recommendation: **on the same
   machine as Distill and Pennino** (local mode on the owner's PC first); server mode only once Distill has a server mode, then on the
   same server, reaching the others over loopback or a Unix socket, never over the internet.
3. **One owner?** Recommendation: yes, `SingleOwner` like Pennino; multi-user only if Distill becomes multi-user.
4. **Own LLM key?** Recommendation: **yes, its own provider list** (library LLM area). Sharing keys across apps would need a
   cross-app secret channel the apps deliberately do not have; a local model must be possible (Distill rule: local AI is essential).
5. **Pseudonymisation chain:** with Distill's placeholders the agent and Pennino see `NAME-0001`; a draft with placeholders is not
   usable as a letter (objection PC 1, 2026-12-18). Three options for the owner to compare:
   - **A. Real names per token:** the owner gives the agent's Distill token the real-name scope. Simple, no new code; cost: Distill's
     personal data reaches the agent's LLM provider and Pennino's (two providers, unless a local model is used).
   - **B. Local resolution at the end in Pennino:** the LLMs only ever see placeholders; Distill hands the mapping
     (`NAME-0001` → real name) only to Pennino, over loopback, through a new narrow Distill route with its own token; Pennino replaces
     the placeholders locally in the final draft step (template rendering, no LLM). Cost: a new cross-app channel (Distill route +
     Pennino client + token), mapping lifetime and deletion rules, both apps on the same machine (loopback only; Pennino on a server
     cannot use it). Risks: the mapping is the most sensitive data of the chain and now lives in a second app; a stale or reused
     placeholder puts a wrong name into a letter (needs a per-draft mapping snapshot and a check that every placeholder resolved);
     grammar around a placeholder (case, gender) may not fit the real name; the owner must still read the draft before release.
   - **C. Owner fills names in Pennino:** Pennino lists the unresolved placeholders of a draft and the owner types the names before
     release. No new channel; cost: manual work per draft.
   Recommendation: **C for v1** (no new data channel, safe by default); **B** only if the owner uses the chain often enough that the
   manual step hurts, and only while Pennino and Distill run on the same machine; **A** only as an explicit owner choice per token.
   The owner decides.
6. **Proactive behaviour?** Recommendation: **none in v1**, only on request. Later at most a scheduled read-only digest shown in its
   own UI (no outbound notification channel). Being an MCP server itself (for Claude Code etc.) is not needed in v1.
7. **Sold separately — what if one app is missing?** Recommendation: the agent works with whatever connections exist and says
   plainly which capability is missing; no hard dependency.

## 5. Rough slices and who builds them

| Slice | Content | Where | Builder |
|---|---|---|---|
| S0 | App shell from the library: preferences, Auth, Hosting local mode, LLM area with tasks `orchestration` (+ `summary`), optional speech; empty chat page | new app repo | PC 1 (app repos are PC 1) |
| S1 | `McpClient` area in the library (section 2) incl. tests against the library's own MCP server in the demo (two fake tools, one read-only, one not), outbound-HTTP list, README section | Klacks.Common | PC 2 (library work as today), review PC 1 |
| S2 | Orchestration loop in the app: tool catalogue from accepted connections, confirmation step, caps, audit log, untrusted framing in prompts | app | PC 1 |
| S3 | UI: chat with confirmation cards and per-call trace, connections card from S1, audit view; live test against real Pennino + Distill | app | PC 1 (live test needs both apps running) |

Order: S1 can start in parallel with S0 (no dependency); S2 needs S0 and S1; S3 last. Before S1: owner answers to questions 2, 4 and 6;
Devices (c) is only needed if question 2 ends in server mode.

**Not verified:** that the SDK's client transport works with the library's capped `HttpClient`; that Pennino/Distill tool hints mark read-only
tools correctly for the default policy; no part of this has been prototyped.
