# CogiArt.Common S3 Speech Model Install Service Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use
> checkbox (`- [ ]`) syntax for tracking.

**Goal:** The library installs the speech models the app needs on the local Klacks.Stt by itself (the chosen recognition model, the
voice, extra ids of the app), so a fresh installation gets from "installing" to "ready" without anyone doing anything, and the
status and voice answers stop showing "installing" forever (S1/S2 interim behaviour: nothing installed, the inventory only listened).
Two small LLM fixes ride along: a provider whose stored key no longer opens is not offered for cloud speech, and the key-unreadable
error line is written once per provider key per process instead of on every list call.

**Architecture:** Copy (never move) Auditus' installer from the read-only clone `C:\ReadOnly\CogiArt.Auditus` (`3e584f76`):
`SpeechModelInstaller` (one pass), `SpeechModelInstallTrigger`, `SpeechModelInstallService` (BackgroundService), `SpeechModelInstallRules`.
The install call joins the existing `LocalSttClient` (no new caller file). Differences to Auditus are listed under "Deviations".

**Tech Stack:** as S1/S2. No new package, no migration, no new route, no JSON change.

**Spec:** `docs/interfaces-proposal-2026-12-17.md` 8.1 ("the library installs models only, idempotently, keyed by model id; never
uninstalls, never changes a global default") and README section 6. Klacks.Stt `main` = `9eb30064`: `POST /v1/models/{**id}` answers
200 (already installed), 201 (installed now), 404 `unknown_model`, 502 `download_failed`; one installation per model runs at a time
(a second caller waits on the same lock and then gets 200); there is no uninstall and no default route. Installing needs Stt's admin
key: a client key (`Stt:ClientKeyFile`) opens only `GET v1/models`, transcription and speech, so install answers 401 for it.

## Global Constraints

- Everything of S1/S2's Global Constraints applies (header, English doc comment, one type per file, no magic strings/numbers, no app
  names in `CogiArt.Common.Api/` or `CogiArt.Common.Ui/src/` outside specs, styles from tokens, test DB `cogiart_common_test`).
- **Install only.** The only new outbound call is `POST v1/models/{id}` (id escaped, no body) on the named client `local-stt`. No
  delete, no default, nothing global. Idempotent: a listed model is never posted.
- **Outbound HTTP:** the call sits in `LocalSttClient`; the exact caller list of `OutboundHttpGuardTests` and README 7 stays unchanged.
- **Area switches:** with `Speech.Enabled = false` nothing is registered (S1 rule). With `LocalSttAvailable = false` a pass asks
  nothing and reports `NotNeeded`. With the engine off a pass asks nothing, reports `NotNeeded` and looks again after 5 min (or at once
  on a settings change).
- **One owner of the state:** the installer sets `SpeechModelInstallStatus.Current`; `SpeechModelInventory` (status/voice routes) only
  refreshes the installed set and wakes the installer when the list disagrees with its state.
- **Logs:** ids, durations, status codes and exception types only; never the address, the key or a service answer. One Information
  line per installation call: `Speech model install: {ModelId} {InstallMs} ms, outcome {Outcome}`.
- Push only `main`, no tags, no branches.

## Review Focus

1. Two apps share one Stt: only idempotent posts, a listed model is never posted, `409` (not sent by Stt today, defensive) and a
   waiting second caller are not failures.
2. Client key on a shared Stt (401/403) and an unknown extra id (404): logged with their own outcome, retried with backoff (max 6 h),
   never stop a listed model from reading as installed.
3. Existing host tests must not race the background pass: `TestHost` removes the hosted service; installer tests opt in.
4. Settings change wakes the installer at once (engine, recognition model); several requests count as one; a request during a pass is
   not lost.

## Deviations from Auditus (decided here)

- Auditus always installs the voice. New option `KcSpeechOptions.InstallVoiceModel` (default `true` = Auditus); an app without voice
  output sets `false`, the voice then reads `VoiceNotInstalled` (not `ModelsInstalling`) while it is not listed.
- New option `KcSpeechOptions.AdditionalModelIds` (default empty): extra local model ids installed after the needed ones. Checked at
  start (lower-case id shape, no cloud id), the start fails with `KcSpeechOptions.InvalidAdditionalModelIdMessage` otherwise.
- Auditus' client returns `SpeechFailureKind?`; the library's returns `SpeechModelInstallOutcome` (`Installed`, `InProgress`,
  `NotAllowed`, `UnknownModel`, `Refused`, `Unreachable`) so the log names the real reason. `InProgress` ends the pass as `Installing`
  and looks again after 30 s without growing the backoff.
- The trigger fires on every saved settings change (Auditus: only a recognition model change), because the engine switch also changes
  what is needed; a pass with nothing missing costs one `GET v1/models`.
- Duration line per installation call (8.2 style).

---

### Task 0: this plan

- [ ] Commit `docs/superpowers/plans/2026-12-18-s3-model-install.md`.

### Task 1: fix (b) key-unreadable error once per provider key

- Create `Llm/Providers/UnreadableKeyLog.cs` (singleton: remembers provider id → protected value already reported).
- `LlmModelUsability` logs only when `UnreadableKeyLog.ShouldReport(providerId, protectedKey)`; a new stored key that also fails is
  reported again. Register singleton; thread through `LlmFactoryBuilder.Usability`.
- Test (red first): two `TryOpenKey` calls on the same unreadable provider log one line; another provider logs its own; a changed
  protected value logs again.

### Task 2: fix (a) unreadable key not offered for cloud speech

- `StoredKeyCloudSpeechProviderClient.Serves` also requires `!usability.IsKeyUnreadable(provider)`.
- Test (red first): provider with a key protected by another key ring is not in `ListUsableProviderIdsAsync` and `CreateClientAsync`
  is null. The speech status then says `CloudKeyMissing` (no new failure kind: that would change the port, the JSON and four
  catalogues; the LLM provider card already shows `keyUnreadable`).

### Task 3: install call in `LocalSttClient`

- `ILocalSpeechModelsClient.InstallAsync(serviceUrl, modelId, ct) → SpeechModelInstallOutcome`; `SpeechModelInstallRules`
  (45 min, 30 s first retry, ×2, max 6 h, 5 min while off, 30 s while in progress).
- 200/201 `Installed`, 409 `InProgress`, 401/403 `NotAllowed`, 404 `UnknownModel`, other status (redirect included) `Refused`,
  exception/timeout `Unreachable`; caller cancellation propagates. Body never read. Escaped id in the route.
- Tests (red first) with a scripted handler: each mapping, the route and method, no body, the key header, cancellation, log leak.

### Task 4: one installation pass

- `SpeechModelInstaller.RunOnceAsync`: needed = chosen recognition model (not a cloud one), the voice (`InstallVoiceModel`),
  `AdditionalModelIds`, in that order, without duplicates; list first (null → `FailedWillRetry`, nothing posted); post only missing;
  `Unreachable` ends the pass; other failures go on with the next id; a refused chosen Ribbon queues Parakeet; `InProgress` →
  state `Installing` at the end unless another id failed; state and installed set follow each step; duration line per post.
- Options + validation (`AdditionalModelIds`, `InstallVoiceModel`).
- Tests (red first): copied Auditus cases plus off/LocalSttAvailable=false/no voice/extra ids/in progress/not allowed/log line.

### Task 5: trigger, background service, wiring, state ownership

- `SpeechModelInstallTrigger` (copy), `SpeechModelInstallService` (copy; `InProgress` wait), registered only with the speech area.
- `SpeechSettingsService.UpdateAsync` requests a pass after a save. `SpeechModelInventory` stops setting `Ready`; it wakes the
  trigger when the list shows a needed-state mismatch (a model appeared while the state is not ready, or the state is ready and the
  list lost a model it had).
- `TestHost` (and other started hosts) remove the hosted service unless a test opts in.
- Tests (red first): Auditus' service tests (start, growing wait, off recheck, throw, stop, trigger during pass, trigger cuts wait),
  settings save requests a pass, inventory wakes instead of setting ready, host registration with/without area.

### Task 6: UI reaches ready by itself

- Voice card: while the voice reason is `ModelsInstalling`/`ModelsInstallRetrying`, ask again quietly every `SPEECH_MODEL_POLL_MS`
  (same as the settings card does for the recognition model). Spec red first.

### Task 7: demo

- Fake Stt keeps an installed set: `Demo:Speech:InstallMode` `installed` (default, all listed as before) | `slow` (nothing listed at
  start, each post takes `Demo:Speech:InstallSeconds`, default 20) | `refuse` (posts answer 502). `VoiceMode=missing` refuses the voice
  post. Browser check (optional): settings card and voice card show installing → ready in slow mode.

### Task 8: docs

- README Status (S3 done), section 6 (installer, options, log line, client key note), proposal 8.9 "S3 as built".
