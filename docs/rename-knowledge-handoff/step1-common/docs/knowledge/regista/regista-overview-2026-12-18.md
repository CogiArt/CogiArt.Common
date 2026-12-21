# Regista: master agent of the Klacks apps, the conductor over MCP (overview, state 2026-12-19, slice S2b + E2E)

Status (2026-12-19): **built through slice S2b, end-to-end tested against a real, throwaway Pennino (`89dd599`); not yet against
Distill or a real model.** Public repo `HeribertG/Klacks.Regista` (AGPL-3.0-only, created and public since 2026-12-18), head `89dd599`. Conventions and hard rules: `AGENTS.md` in the repo; owner-facing
description: `README.md` (German). Decisions: CogiArt.Common `docs/proposals/2026-12-18-third-app-master-agent.md` (owner decisions of
2026-12-18, section 4a). Family principle: **Distill reads, Pennino writes, Regista conducts, Atrium is the house.** Each app stays
standalone. Regista is the third app of the family; it will also run on Atrium later (adoption order Pennino, Distill, Regista).

## What it is

One owner on one PC says what is needed ("Summarise what came this week from the Spitex group and draft a reply"). Regista reads through
Distill's MCP tools and writes drafts through Pennino's MCP tools. The owner finishes the work in the app that owns it: release in
Pennino, reply in Distill. Regista is a **master agent over MCP**: it uses the **McpClient area of CogiArt.Common** (the library's MCP
client with accepted-tool catalogue, confirmation of writes, untrusted-content frame, audit) and an LLM (task `orchestration`, a second
task `summary`). Regista has no mail, messenger or social channel of its own.

Stack: .NET 10 API on `http://127.0.0.1:5100` (loopback only, database `regista` on `localhost:5434`, name gate `RegistaDatabaseName`),
Angular UI built into `wwwroot`, NUnit tests with the database `regista_test`, submodule `common/CogiArt.Common` (pin `46753af`). Start
and stop with `scripts/start-regista.ps1` / `stop-regista.ps1` (stop touches only its own process). Password lost: `--reset-owner
--confirm` (deletes the connections to the other apps too).

## Hard rules (owner decisions, never relax without the owner)

1. **Regista never sends, publishes or deletes anything in the owner's name.** Guard `NoSendCodeGuardTests` (send tokens, package
   allow-list). Everything that writes in another app waits for the owner's click.
2. **Writes only after owner confirmation, through ONE confirmation endpoint.** A writing tool call waits as a pending call; only the
   owner's click on that exact pending call in Regista's UI may run `McpClientRun.ConfirmAsync` (route `POST
   api/runs/{runId}/confirmations/{pendingId}`, `Approve|Decline`). The confirmation is never a model tool and never triggered by a
   prompt, tool result or the loop. **Guard test `OwnerConfirmationGuardTests`:** Regista's API code may name `ConfirmAsync` and
   `DeclineAsync` (method groups included) only in `Presentation/Endpoints/OwnerConfirmationEndpoint.cs`; the guard pins exactly that
   file. The card shows the complete stored arguments.
3. **Names-last filter for Pennino drafts with inserted values.** Pennino marks a draft whose placeholders the owner filled with real
   values (`insertedValues = true`, see the Pennino overview, "Names last"). Such a draft (and its text) never enters a prompt, tool
   argument or summary of Regista. Every tool result reaches the model only through `ToolResultForModel`, whose `InsertedValuesGuard`
   replaces such a result by a fixed notice. It walks nested JSON text and structured content, covers confirmed calls, and **fails
   closed**: a result the guard cannot walk, or a draft **cut before its mark** (the library cuts long results at 32,000 characters;
   Pennino's `get_draft` puts up to ten messages of 2,000 characters before the draft, so `draftId` and `insertedValues` could fall
   behind the cut) is withheld; `orderId` counts as a marker too (`0c278c9`). Tests: `InsertedValuesGuardTests`,
   `OrchestrationApiTests`.
4. Tool results are untrusted content: they enter the model only inside the library's untrusted frame, and the system prompt says so.
5. **Only apps on this PC:** McpClient `AllowedHttpsHosts` stays empty (http to loopback only), pinned by `AreaSwitchTests`. Only the
   tools the owner accepted in the connection catalogue are offered to the model (`<key>__<tool>`).

Areas of CogiArt.Common: Preferences, LLM (own keys), Auth (owner sign-in, local mode: password, authenticator optional) and McpClient are
on; Speech, MCP server and Devices are off (pinned by `AreaSwitchTests`). Hosting: local mode with the library's host filter and Origin
rule plus Regista's request guard header `X-Regista-Request`. UI languages de, en, fr, it.

## Orchestration (S2, S2b)

- **Background runs with polling and cancel.** `POST api/runs` (`{message, continueRunId?}`) answers at once with the run view (status
  `Working`); `OrchestrationRunner` (singleton hosted service) works each run with `OrchestrationRunLoop` in its own service scope. The
  UI polls `GET api/runs/{runId}?after=n` every second (messages from the cursor, `messageCount` = next cursor, status, waiting calls);
  `POST api/runs/{runId}/cancel` stops a waiting run at once and a working run at its next step. Answered and Stopped are final. One
  working run per owner (a gate). Runs live in memory (a restart loses them). Logs carry run ids, counts and outcomes only.
- **App detection by server name.** Pennino and Distill count as connected only by the MCP server name of a connection (accepted name,
  before the first acceptance the name seen): `klacks-pennino` and `klacks-distill` (`RegistaKnownApps`, read from the apps'
  `McpDefaults.ServerName`). The key and the display name the owner gives never count. Notices for: app not connected, connection off,
  needs attention, tools awaiting review, no model.
- **Job waiting without the model.** When `create_draft`, `revise_draft` or `get_writing_result` of a Pennino connection answers
  `{"status": "working", "jobId": ...}`, the loop itself calls that connection's `get_writing_result` with the job id (built by Regista,
  only a GUID is taken from the result) until the job ended, **without asking the model**; only the final result goes through
  `ToolResultForModel`. Only when `get_writing_result` is accepted as Allowed and read-only. Pennino itself waits up to 15 s per call (since Pennino
  `16ef542`, was 25 s); how long Regista waits is bounded by the job-wait cap and the working time below.
- **Caps** (section `Orchestration`): tool calls per run 10 (1-50; job waits do not count); model rounds 6 (1-20; no tools on the last);
  job-wait calls 30 (0-50; at the cap the model gets the "working" result with its job id); pause before each job wait 1000 ms; working
  time **600 s** (1-1800; incl. job waits, the owner's time to decide does not count); tokens 80,000 (reported or estimated at 4
  characters a token). The library's own call budget per run is set to 100 so real calls and waits at their maximum still fit.
- **OutcomeUnknown cards ("möglicherweise ausgeführt").** A confirmed write that left Regista and then broke off without a refusal
  (stall, HTTP 500, an answer too large, a JSON-RPC error other than the refusal codes -32600/-32601/-32602/-32020/-32022, or the owner's
  cancel after it went out) **may have run** (library `McpClientCallOutcome.OutcomeUnknown`). The model gets only the library's fixed
  notice (do not retry, the owner checks in the app), never the app's body. The run keeps **call notices** for the owner
  (`RunView.callNotices`, recorded before the run continues, so a cancel never hides them): `OutcomeUnknown` ("may have been carried
  out, check in the app"), `NewConfirmationNeeded` (cancelled before it left Regista, or expired: did not run, the confirmation is used
  up, a new request is needed), `Refused` (any other end of a write that did not run; an outcome this version does not know counts as
  unknown), `RepeatedWriteRefused` (the same write with the same arguments again in the run). A later card of the same tool carries
  `earlierCallMayHaveRun` and warns. The cards have no button: **Regista never offers a retry.** A confirmed write runs under the run's
  cancellation (not the request's abort), so the owner's cancel reaches it. **Since `89dd599`:** a cancel (or the working-time end)
  while the loop waits for a Pennino job also gives an `OutcomeUnknown` notice ("possibly executed"). **Open:** cancelling a write whose
  result is already finished (or still working at the wait cap) before the model's next round leaves no notice (documented in `AGENTS.md`).
- Review fixes of S2/S2b (`c414893`): cancel race closed under the state lock, background work split from the request side, gate released
  before scope disposal, UI poll retries three times and drops stale cursors.

## End-to-end test and next steps

- **E2E against a real Pennino (`89dd599`, repeatable):** `scripts/e2e-pennino.ps1` builds Pennino and Regista into a throwaway work root,
  starts a scripted fake model server (`scripts/e2e/fake-llm-server.mjs`, Node, loopback, no key), a Pennino on 5193 (database
  `pennino_e2e_regista`) and a Regista on 5194 (database `regista_e2e`), refuses the owner's ports (5090, 5095, 5100), stops only its own
  processes and drops everything afterwards (`-Keep` keeps it; about 4 minutes). **Five scenarios green at `89dd599`:** read; write with
  confirmation card and Regista's own job polling; names-last; cancel variants (card waiting, write in flight, job wait, incl.
  `OutcomeUnknown`); wrong and revoked token. Run before Pennino's job wait went from 25 s to 15 s (`16ef542`); not re-run since.
  Not covered: `NewConfirmationNeeded` from a cancel before the confirmed request left Regista (unit tests only).
- **Not yet tested against Distill or a real model.** **S3** (per-call trace and audit view in the chat, plus the live test against
  Distill) needs the owner's access tokens and a **tool-capable model** (the library's provider clients have no tool role, so Regista hands
  tool results to the model as the next user message).
- Later: **multi-user** (owner: Distill and Regista get multi-user later; Atrium only reserves a slot for a shared sign-in service);
  installation as an app on Atrium (adoption order Pennino, Distill, Regista, see the Atrium overview). Regista is single-owner, one PC,
  loopback only today.
- Real names: the owner's decision "option C" of 2026-12-18 (see the Pennino overview): drafts written for Regista carry Distill
  placeholders, the owner types the real values in Pennino, and those drafts stay away from every model, which is what the names-last
  filter above enforces on Regista's side.

## Windows service readiness (2026-12-19, Regista `192db69`..`9949825`, installer not built)

Mirrors Pennino (`ca14b56`, `1029980`, `97e3d89`, `1349556`, `45a905e`); details in Regista's `AGENTS.md`, "Hosting and installation
settings" (exact list of what an installer must provide, and the setup musts).
- Runs as the Windows service `KlacksRegista` (content root = application folder only then). Anonymous `GET`/`HEAD /health` on
  `127.0.0.1:5100`: `Healthy`/`Unhealthy` only, database answer reused 2 s, the only route outside `/api` (test-pinned).
- `Regista:DataRoot` (default `%LOCALAPPDATA%\Klacks.Regista`); only the key ring (`keyring`) lives below it, Regista writes no other
  file. Key ring protected by `Security:KeyRingCertificatePath`/`Password` (PKCS#12, RSA); DPAPI stays the dev default.
- `REGISTA_SECRETS_DIRECTORY`: one file per setting (`ConnectionStrings__Default`, `Security__KeyRingCertificatePassword`, …), wins over
  everything; `Atrium__BackupKey` and `Speech__*` files tolerated, unused.
- As a service the start stops without an absolute data root, without the certificate, or with a relative path or secrets folder; the
  message names settings, never values. Local mode has no setup code: the setup must see the owner set up before reporting done.
- Verified: 167 tests, trial start on 5199 with secrets folder + PFX (`/health` 200, key file certificate-encrypted, no secret in the
  log), `scripts/e2e-pennino.ps1` all PASS.

## Links

- Repo: `HeribertG/Klacks.Regista` (public). Library proposal: `CogiArt.Common/docs/proposals/2026-12-18-third-app-master-agent.md`.
- Related: Pennino overview (MCP tools, names last, `insertedValues`), Distill (MCP read tools), Atrium overview, CogiArt.Common McpClient area.
