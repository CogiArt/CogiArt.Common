# Proposal: Dictor Windows installer, gaps against Auditus' installer

Date: 2026-12-18. Written on PC 2 for PC 1, who owns Dictor and Auditus and plans the work from this. **Analysis only: nothing was
built, run or changed in Dictor, Auditus or the library.** Owner wish: "Dictor installable exactly like Auditus".

- Bases: Dictor `origin/main` = `a22d241` (read-only clone, deleted after writing), library pin in Dictor = `1b3dc58`; library
  README line refs at `4bc816b`; Auditus checkout `29f480b2` (detached, 5 commits behind `origin/main` `3cec6cd1`; `deploy/windows/`,
  `.github/` and the Auditus `DataProtectionSetup.cs` are identical in both, checked with `git diff --stat`); super repo `origin/main`
  for the Auditus spec and knowledge doc.
- Tags: **[read]** = read in the code; **[doc]** = a project document says so; **[run]** = GitHub Actions run, read with `gh`;
  **[not verified]** = inference or outside fact not checked here (no web fetch was done for this file).
- Paths: `P:` = `CogiArt.Dictor.Api/`; `S:` = `CogiArt.Dictor.Shell/src-tauri/`; `D:` = Auditus `deploy/windows/`; `L:` = library
  `CogiArt.Common.Api/`; `R:n` = library `README.md` line n; `Spec §n` = super repo
  `docs/superpowers/specs/2026-12-14-cogiart-auditus-windows-installer-design.md`; `WI:n` = Auditus `docs/windows-installation.md` line n;
  `PP:n` = Dictor `docs/plans/2026-12-18-windows-installer.md` line n.
- Sizes: S ≤ 1 day, M 2-4 days, L ≥ 1 week (one agent, incl. tests and CI gate runs). DevKnowledge was consulted: nothing beyond the
  Dictor overview and the Auditus P1-P3 entry.

## 0. Findings that change the plan (read first)

1. **Dictor's API is not service-capable yet** [read]. No `UseWindowsService`, no `/health`, no key-per-file secrets, no absolute-path
   check (grep over `P:` without a hit). Five defaults point into `%LOCALAPPDATA%` of the running account: key ring
   (`P:Infrastructure/Security/DataProtectionSetup.cs:48`), instance secret (`P:Infrastructure/Security/InstanceSecret.cs:52`), file store
   (`P:Infrastructure/Files/LocalFileStore.cs:67`), upload temp (`P:Presentation/Hosting/UploadTempSetup.cs:24`), LibreOffice profile
   (`P:Infrastructure/Preview/LibreOfficePreviewConverter.cs:89`). Under a service account they land silently in the service profile.
   This is Auditus' P1 ("API dienstfähig", Spec §15) for Dictor.
2. **The instance-secret handshake breaks under a service** [read]. The API writes the secret file with an ACL for *its own* account only
   (`InstanceSecret.cs`, `CreateUserOnly`); the shell reads `%LOCALAPPDATA%\CogiArt.Dictor\instance-secret` of the *signed-in user*
   (`S:src/reachability.rs:50-51`) and treats a missing file as "unreachable" (`reachability.rs:38-42`). Installed as a service, the shell
   would never connect. This needs a design change (section 2.2), not only a configuration value.
3. **`KlacksStt` is not a neutral name** [read]. Dictor's plan proposes `KlacksStt` as the shared Stt service name (`PP:49-50`), but
   Klacks' own office-PC installer already registers `KlacksStt` on port **5091** (Klacks.Api `origin/main`
   `deploy/native/windows/Install-Klacks.ps1:50,53`). On a PC with all three apps there are today up to three Stt services: Klacks
   (`KlacksStt`, 5091, Stt pin 1.1.1 in Klacks.Api `deploy/stt-version`), Auditus (`CogiArtAuditusStt`, 5095, pin `deploy/stt-version` = 1.2.0), Dictor (none yet).
4. **Auditus' setup refuses Dictor's Stt** [read]. `D:Test-AuditusSetupPorts.ps1:38-50` calls `Get-AuditusPortProblem` for 5080 and 5095;
   `D:AuditusInstallCommon.ps1:540-551` accepts a listener only if it is the process of `CogiArtAuditusStt` or lies below
   `C:\Program Files\CogiArtAuditus\`. Any other listener on 5095 (Dictor's Stt, Klacks.Stt from a dev script) → `in-use` → setup exit 7
   before any change (`WI:37-42`). `Install-Auditus.ps1` checks again (header line 17). This confirms `PP:46-48`.
5. **Owner protection on a shared PC is missing** [read]. Dictor's first setup takes whoever comes first: `SetupOwnerCommandHandler`
   only checks "no owner yet". Auditus' answer is the setup code also in local Windows mode (Spec §6, `WI:136-148`). The library's Auth
   area has it (`o.Auth.RequireSetupCode`, `o.Auth.SetupCodeFile`, R:1691) but Dictor has not adopted Auth; the adoption is already
   planned in `docs/proposals/2026-12-18-dictor-server-mode.md` §0 items 1, 4, 5 (route collision with Dictor's `SessionController`,
   one change). **The installer depends on that switch**; do it once for both modes.
6. **"Like Auditus" is less finished than it sounds** (section 5): Auditus has an unsigned setup proven only in a manual CI gate; no
   signing, no updater, no store entry, no layperson test. The last green gate ran on `d25abca7` (2026-12-16); `deploy/windows` changed
   twice since (`4d7fb45c`, `28eee5c1` CogiArt.Common submodule) without a new gate run [run].

## 1. Reuse 1:1 vs. Dictor-specific; shared install scripts?

| Piece (Auditus source) | Dictor | Size | Risk |
|---|---|---|---|
| Bundle build, framework-dependent per RID, PE machine gate (`D:build-windows-bundle.ps1`, `D:Assert-PeMachine.ps1`) | reuse, plus the Tauri shell exe per RID (2.1) and the Angular UI into `wwwroot` | M | low |
| Stt pin `deploy/stt-version` + `deploy/stt-commit`, moved tag stops the build | reuse 1:1 (`PP:16-18` already says so) | S | low |
| PostgreSQL 19 payload by pin, x64 EDB zip, arm64 engine zip of the Klacks release `postgres-engine-19.0-pgvector0.8.7-r2` (`D:Save-AuditusPayload.ps1`, `D:postgres.json`) | reuse; Dictor needs no extension (no `CREATE EXTENSION` / `HasPostgresExtension` in its migrations) | S | R12 of Spec §14 (arm64 engine from a Klacks release) applies to a third consumer |
| Cluster init, separate superuser, app role without superuser, port search, re-install keeps cluster/port/secrets (`D:Install-Auditus.ps1`) | reuse with names `CogiArtDictor*`, DB name must start with `dictor` (`P:Infrastructure/Persistence/DictorDatabaseName.cs:14`) | M | low |
| Service registration under SIDs, ACLs by SID, `rd` deletion, link refusal (`D:AuditusInstallCommon.ps1:263-397`) | reuse | S | low (proven in CI for Auditus) |
| Key ring certificate PFX + password as secret file (`D:AuditusInstallCommon.ps1:650`, Auditus `DataProtectionSetup.cs:35-64`) | reuse; Dictor's API needs the certificate path first (2.3) | S script, M API | medium (2.3) |
| .NET runtime pin, web/store flavour, checks (`D:Get-AuditusRuntimePin.ps1`, `D:Test-AuditusSetupRuntime.ps1`) | reuse 1:1 | S | low |
| `vc_redist` with signature check | reuse | S | low |
| Inno script (`D:installer/Auditus.iss`: admin, x64/arm64 strict, fixed setup folder, exit codes 0/1/2/7, data kept unless `/REMOVEDATA`) | copy, new AppId, add shell shortcut/autostart (2.1), drop Edge app mode | M | low |
| Setup code launcher (`D:Open-Auditus.ps1`, `D:Reset-AuditusOwner.ps1`) | needed only after the Auth switch (0.5); the shell replaces the Edge launcher | M | medium |
| CI gate (`.github/workflows/auditus-windows-bundle.yml`: build ×2, test, install ×2, installer-build ×4, installer ×6) | copy and adapt, add a leg "with Auditus installed" | M | low |
| Firewall rules | **none needed**: Auditus creates none (no `firewall` in `D:`), everything is loopback | – | – |

**Shared `deploy/windows/` module in CogiArt.Common?** Recommendation: **not now.** Reasons: (a) two consumers, and the template itself is
not finished (no signing, no updater, P5-P11 open, section 5); extracting a moving target doubles the churn. (b) The Auditus scripts are
named and guarded (`WindowsInstallScriptsGuardTests`, `WindowsSetupGuardTests`, snapshot guards) per app; a shared module needs its own
guard tests and a version pin per app. (c) The library is .NET/Angular today; PowerShell install code would be its first non-runtime
deliverable and needs its own CI on Windows runners. **Do instead:** copy with a provenance header (as Auditus did from Klacks:
"Origin: Install-Klacks.ps1 …"), and extract **after** Auditus P7 (updater) when three copies (Klacks, Auditus, Dictor) of
`Get-*PortProblem`, `Set-*DirectoryAccess`, cluster helpers and the key ring certificate exist. Then a module
`deploy/windows/KlacksInstallCommon.ps1` (Postgres install/port check, service registration, ACL, key ring certificate, uninstall
helpers) is worth it. Drift risk until then: medium; a diff check of the copied functions in each gate would cap it [not verified as
feasible].

## 2. Dictor specifics

### 2.1 Tauri shell bundle, WebView2, autostart, quit

- Today: `bundle.active: false` (`S:tauri.conf.json:42`); dependencies only `tauri` 2.13 (tray-icon), `tauri-plugin-opener`,
  `webview2-com`; **no autostart, updater or single-instance plugin** (`S:Cargo.toml:17-28`); Dictor's HANDOFF notes "no single-instance
  guard, no code signing, no installer" (`docs/HANDOFF.md:70-71`). Size M.
- Recommendation: build the shell exe per RID (`x86_64-pc-windows-msvc`, `aarch64-pc-windows-msvc`) with `tauri build --no-bundle` and
  let Inno install it; do not use Tauri's NSIS/MSI bundler (a second installer technology next to Inno). arm64 Rust/WebView2 build on
  `windows-11-arm` runners [not verified].
- WebView2: Windows 11 ships the Evergreen runtime; Windows 10 1809+ normally has it via Windows Update [not verified]. Recommend the
  setup checks for the runtime (registry `EdgeUpdate\Clients\{F3017226-…}` [not verified]) and, missing, runs the Evergreen
  **bootstrapper** in the web flavour and the **standalone** Evergreen installer in the store flavour (Store "must be offline", Spec R1).
  No fixed-version runtime (+~150 MB per RID and own security updates [not verified]). `mic_permission.rs` needs WebView2 ≥ 1.0.1988
  and falls back to reload only (`S:src/mic_permission.rs:6-10`); risk low.
- Microphone: the shell already grants only `Microphone` and denies all else (`S:src/permission.rs:11-16`); loopback http is a secure
  context (Dictor `docs/research-mic-in-tauri-2026-12-17.md:10`). No installer work; the Windows privacy switch for desktop apps stays
  the user's (`ms-settings:privacy-microphone`, `mic_permission.rs`). Risk: an org policy that disables mic for desktop apps [not verified].
- Autostart: per user, not per machine. Recommend an optional ticked task in the setup that writes a **per-user** Run entry for the
  installing user only, plus a toggle in the shell settings later (Tauri autostart plugin or own HKCU Run code). Size S.
- Quit without scripts folder: `quit.rs` already quits only the shell when no scripts folder is found (`S:src/quit.rs:3-9`). In the
  installed layout the API and Stt are services and **must keep running** (other users, MCP clients). So: ship no `stop-dictor.ps1`,
  no `.vbs` launcher (`PP:62-65`); the signed-scripts item of `PP:75-78` then disappears. Size S (remove the dev path from release
  builds or leave it inert).
- Single-instance guard: needed before C6 device linking anyway (server-mode plan); add `tauri-plugin-single-instance` [not verified
  name] with the installer. Size S.

### 2.2 API as a Windows service: instance secret

Options for the shell's "is this really my Dictor" check (finding 0.2):

| Option | Effect | Size |
|---|---|---|
| A. Secret file under `C:\ProgramData\CogiArtDictor\instance\` with read ACL for chosen user SIDs (Auditus' setup-folder model, `WI:142-148`) | keeps the HMAC protocol; needs the reader-SID dance and a UAC prompt for new users | M |
| B. **Port owner = service process** (as `Open-Auditus.ps1` does: listener PID == PID of service `CogiArtDictor`, `D:AuditusInstallCommon.ps1:576-586`) done natively in Rust (`GetExtendedTcpTable` + `QueryServiceStatusEx`) | no secret file at all; only admins can create services, so a squatter cannot pass | M |
| C. Run the API as the signed-in user (no service) | keeps everything as today; rejected for Auditus (see 6, Q1) | S |

Recommendation **B for the installed layout, keep the secret for the dev layout** (the shell decides by "service `CogiArtDictor` exists").

### 2.3 Key ring: DPAPI CurrentUser → certificate

- Today: `ProtectKeysWithDpapi()` with the default, i.e. CurrentUser (`P:Infrastructure/Security/DataProtectionSetup.cs:33-36`).
  Under a virtual account DPAPI CurrentUser would work for that account's own profile [not verified], but keys made by the owner's
  dev account are unreadable there, and a lost service profile loses every secret.
- Options: (a) DPAPI LocalMachine + folder ACL: any process on the PC that can read the folder can decrypt; protection is the ACL
  alone. (b) **Certificate** (PFX in `config\`, password as secret file): exactly Auditus' way (Auditus `DataProtectionSetup.cs:35-64`,
  fail-closed `KeyRingProtectionCheck`), portable with a backup, accepted by the library's key ring check (R:1440-1445). (c) Run as the
  user: see C above. **Recommend (b)**; port Auditus' `DataProtectionSetup` (certificate path/password keys, the protection check).
  Size M. Risk: key ring, certificate and database must stay and go together (Auditus' rule `WI:115-117`).
- What is protected under the key ring [read]: provider API keys of the LLM area (`L:Llm/Secrets/DataProtectionSecretProtector.cs:17`,
  purpose `CogiArt.Dictor.Secrets.v1`), the session cookie (`P:Presentation/Security/SessionAuthenticationSetup.cs:12`), and after the
  Auth/Devices/McpClient switch also TOTP secret, device pseudonyms, McpClient tokens (`L:Auth/SecondFactor/…:17`,
  `L:Devices/Service/DeviceAddressPseudonym.cs:76`, `L:McpClient/Service/McpClientTokenProtector.cs:18`). MCP access tokens are stored
  as hashes (`P:Infrastructure/Persistence/McpTokenHashCheck.cs`), not protected.
- Migration of the owner's dev data: **recommend a fresh start of secrets, carry the content.** Dump the dev database
  (`localhost:5434/dictor`, `P:appsettings.Development.json:3`) and restore it into the installed cluster as the `dictor` role; copy
  `%LOCALAPPDATA%\CogiArt.Dictor\files` to the new file root. Provider keys then show "Schlüssel nicht lesbar – bitte neu eingeben",
  never silently (R:702-706); sessions end, the owner signs in again. Re-protecting with the old DPAPI ring is possible only by a one-off
  tool running as the owner's user (unprotect old → protect new) [not verified], not worth it for one owner with a handful of keys.
  Size S (a documented script, not product code). No live customers yet, so no general migration path is needed.

### 2.4 LibreOffice

- Today: fixed default `C:\Program Files\LibreOffice\program\soffice.exe` (`P:Infrastructure/Preview/PreviewSettings.cs:12`); missing →
  `PreviewConversionException`, the draft is kept without preview and a warning is logged (`LibreOfficePreviewConverter.cs:52-55`,
  `P:Application/Services/DraftPipeline.cs:122-125`). So it is optional at runtime.
- Options: bundle (MPL-2.0 [not verified], ~350 MB installer [not verified], a third-party updater duty on us); download during setup
  (silent `msiexec /qn` [not verified], network, signature check needed); **require/offer**. Windows arm64 builds of LibreOffice exist
  in recent versions [not verified].
- **Recommend "offer, not bundle":** the setup detects LibreOffice (registry/path), and when missing shows one page "Vorschau braucht
  LibreOffice" with a link; Dictor's UI says the same where a preview is missing. Make `Preview:SofficePath` an installer-written
  setting when LibreOffice sits elsewhere. Size S. Unverified: soffice headless under a virtual service account (no desktop, profile in
  the data folder writable by the API account) → **gate test required**; work folder is `Path.GetTempPath()` of the service account
  (`LibreOfficePreviewConverter.cs:58`).

### 2.5 Owner protection (setup code)

Same as Auditus: `RequireSetupCode=true` set only by the installer, code file in `C:\ProgramData\CogiArtDictor\setup\` readable by the
installing user, the shell (instead of `Open-Auditus.ps1`) opens `/setup#code=…`. Depends on the Auth switch (0.5). Size M (shell part
plus ACL/reset scripts; the API part is the Auth switch itself, sized in the server-mode proposal).

## 3. Coexistence with an installed Auditus

| Topic | Today | Recommendation |
|---|---|---|
| PostgreSQL | Auditus: own cluster `CogiArtAuditusPostgres`, NetworkService, port from 5470 (`WI:78`); Klacks from 5439 (Spec §5) | **own instance** `CogiArtDictorPostgres`, port search from e.g. 5480 (no overlap with Auditus' search window [not verified how wide it is]). One shared server would couple upgrades, uninstall and the superuser password across products; ~30-50 MB RAM per idle cluster is cheaper than that coupling [not verified]. |
| Klacks.Stt | Auditus installs `CogiArtAuditusStt` on 5095, **no key** (`D:Install-Auditus.ps1:405-408`); Auditus' uninstall deletes it (`D:Uninstall-Auditus.ps1:4,92`) | see below |
| Ports | Auditus 5080/5095; Dictor 5090 (`P:appsettings.json:2`), Stt 5095 (`:11`) | Dictor keeps 5090; Stt see below |
| Service names | `CogiArtAuditus*` | `CogiArtDictor`, `CogiArtDictorPostgres` (+ Stt see below) |
| Install dirs | `C:\Program Files\CogiArtAuditus`, `C:\ProgramData\CogiArtAuditus` | `C:\Program Files\CogiArtDictor`, `C:\ProgramData\CogiArtDictor` |
| Event log | `CogiArt.Auditus.Api`; `Klacks.Stt` shared and never removed | `CogiArt.Dictor.Api`; never remove `Klacks.Stt` |
| Firewall | none | none |
| Update channel | Auditus: rolling prerelease `auditus-windows-channel`, own ECDSA key (Spec §7.2) | own channel and key (`dictor-windows-channel`), never the Auditus key |

**Stt: recommendation, in two steps.**
1. **Now (no Auditus change):** Dictor installs its **own** Stt service `CogiArtDictorStt` on its own port (e.g. 5096), keyless,
   loopback only, like Auditus. Cost: ~1.45 GiB RAM per loaded model (`PP:28`), but `Stt__IdleUnloadSeconds=300` unloads after 5 minutes
   idle (`D:Install-Auditus.ps1:408`), so two idle services cost little [not verified: RAM of an unloaded Stt]. No ownership, version
   or uninstall coupling; Auditus' port check is never hit. Size S on top of the copied scripts.
2. **Later (one Stt per PC, `PP:26-40`), only if RAM is a real complaint:** a neutral service name that is **not** `KlacksStt`
   (taken by Klacks), e.g. `KlacksSpeech`, owned by a reference count (one client-key line per app in `Stt:ClientKeyFile`), admin key in
   `ProgramData\KlacksSpeech\admin`, highest pin wins, uninstall removes the service only with no key line left. Needs Auditus changes
   (section 4) and, honestly, Klacks too (its own `KlacksStt` on 5091 would be a third instance). Size L across three products.

Recommendation: **step 1 now, step 2 not before Auditus P7 and a measured RAM complaint.** Step 2 makes the uninstall of one product
able to break speech in another; that is the most fragile part of the whole plan.

## 4. What Auditus must change (only for step 2 / shared Stt), in order

1. Port check: accept on 5095 a listener that is the process of the shared Stt service (by service PID, not by `/health`, which any
   squatter can answer) → `D:AuditusInstallCommon.ps1:540-551`, `D:Test-AuditusSetupPorts.ps1:38`. S.
2. Stt keys: admin key + client key file in Auditus' install, Auditus API sends `Speech__ApiKey`; library already supports
   `ApiKey`/`InstallKey` separation (R:459-463). M.
3. Install path "use existing shared Stt" instead of installing `CogiArtAuditusStt`; migrate an existing `CogiArtAuditusStt` (models folder
   `stt-models` move or re-download 466 MB). M.
4. Uninstall: remove only its own client key line; remove the service only when no line is left; never delete a shared program folder
   (today the Stt lives under Auditus' `versions\<x>\stt`, `WI:74`, so it must move to its own program folder). M.
5. Version rule: never downgrade the shared Stt; Klacks.Stt API stays backwards compatible (`PP:51-52`). Process, S.
6. CI leg "with Dictor installed" (Spec §10 has `x64-with-klacks` as the model). S.

**With step 1 alone Auditus needs no change.** Only a CI leg "Dictor and Auditus on one PC" is advisable (S, in Dictor's gate).

## 5. State of Auditus' installer (so "like Auditus" is honest)

From Spec §15 (packages), `WI:3-5` (2026-12-16: "nothing is signed yet … nothing offered to end users"), super repo
`docs/knowledge/auditus/cogiart-auditus-windows-installer-2026-12-15.md` (lists P4 as open, older than `WI`) and the runs:

| Package | State | Evidence |
|---|---|---|
| P1 API service-capable, P2 bundle, P3 install scripts | done | knowledge doc "Layout (P1-P3)"; `D:` scripts |
| P4 Inno setup (setup code, web/store flavour, runtime pin) | built, gate only | `WI:3-5`; super repo plan `2026-12-15-cogiart-auditus-windows-installer-p4.md`; branch `feat/windows-installer-p4` merged (`00652af2`) |
| P5 gate | in practice the manual `auditus-windows-bundle.yml` (15 jobs incl. `installer` x64/arm64 web/store, no-runtime legs); no `auditus-windows.yml` reusable gate | [run] `49845234968`, 2026-12-16, all green on `d25abca7`; earlier runs that day failed/cancelled |
| P0 signing infra, P6 signing job | open: no Certum workflow in the repo; `-SignToolCommand` is an empty hook (`WI:25`); Asseco signer expiry 2026-12-28 noted in Spec §8.1 | `ls .github/workflows` (only `extension-*`, `plugin-sign`, `sm-*`) |
| P7 updater | open: no updater project; service name only reserved (`WI:80`) | repo listing |
| P8 release, P9 Klacks Store, P11 VM test + Partner Center | open | Spec §15; `WI:163-176` "Not yet verified" (interactive setup, real desktop, `/repair`) |
| arm64 | built and installed in CI (both flavours) | [run] jobs `install (win-arm64)`, `installer (arm64-web/-store)` |
| Since the last green gate | `4d7fb45c` (vault extension in bundle), `28eee5c1` (CogiArt.Common submodule in every build path) not gated | [run] head SHA `d25abca7` vs `git log -- deploy/windows` |

So "exactly like Auditus" today means: an unsigned, CI-proven, not-yet-released setup. Dictor copying it now inherits the open P0/P6/P7
work; doing P6/P7 twice in parallel is the main waste to avoid.

## 6. Owner questions, risks, work packages

**Owner questions (with recommendation):**
- **Q1 Machine-wide services (like Auditus) or a per-user app?** Auditus: per-user was **rejected** because 127.0.0.1 is reachable for
  every account on the PC (knowledge doc 2026-12-15, "Owner protection on a shared PC"). Dictor's shell is per-user by nature, the
  API holds the owner's documents. Recommendation: **services like Auditus** (consistent, MCP clients and a later server mode work the
  same), shell per user. Per-user would save 2.2, 2.3 and 2.5 (~2 weeks) but leaves the shared-PC gap open.
- **Q2 Stt:** own `CogiArtDictorStt` now, shared Stt later only on a RAM complaint (section 3). Recommendation: yes.
- **Q3 LibreOffice:** offer, not bundle (2.4). Recommendation: yes.
- **Q4 Dev data:** fresh key ring, carry database and files, re-enter provider keys (2.3). Recommendation: yes.
- **Q5 Order:** Dictor installer after Auditus P6+P7 (signing, updater) instead of in parallel? Recommendation: build Dictor P1-P5
  (unsigned, gate only) now, sign/update/release only after Auditus P6/P7 are green, then extract the shared module (section 1).
- **Q6 Store:** own Microsoft Store entry "Dictor" (name reservation, Spec R10 analog). Not needed before P11.

**Top risks:**
1. Auth switch (0.5) is a prerequisite and touches login/session routes; a slip blocks the installer's owner protection.
2. Instance-secret redesign (0.2) is security-relevant (port squatting); needs a security review like 2026-12-18.
3. LibreOffice under a virtual service account untested [not verified].
4. Certum budget and parallel logins shared by three products (Spec §8.4, R7/R8); a Dictor release adds ~20-40 signatures [not verified].
5. Shared Stt (if chosen) couples uninstall/upgrade of products.
6. Template drift: Auditus' scripts still change; copies age (section 1).

**Ordered work packages (Dictor unless noted):**

| # | Package | Depends on | Size |
|---|---|---|---|
| W1 | Auth switch (server-mode proposal §2): setup code available in local mode | – | M-L (there) |
| W2 | API service-capable: `UseWindowsService`, `/health`, `/api/version`, `-p:Version`, absolute-path check, key-per-file secrets, every `%LOCALAPPDATA%` default replaced by configured `ProgramData` paths | – | M |
| W3 | Key ring certificate (port Auditus `DataProtectionSetup` + protection check) | W2 | M |
| W4 | Shell: installed-layout identity check by service PID (2.2 B), single-instance guard, no scripts in release, release builds x64/arm64 | W2 | M |
| W5 | Bundle build + Stt pin + payload (copy of Auditus P2) | W2 | M |
| W6 | Install/uninstall/diagnostics/reset scripts (copy of Auditus P3, names `CogiArtDictor*`, own Stt `CogiArtDictorStt`) | W3, W5 | M-L |
| W7 | Inno setup (copy of P4): WebView2 check, LibreOffice offer page, autostart task, setup code via shell | W1, W4, W6 | M |
| W8 | CI gate (copy of `auditus-windows-bundle.yml`) + leg "with Auditus installed" + LibreOffice-as-service leg | W7 | M |
| W9 | Dev-data move script for the owner (2.3) | W6 | S |
| W10 | Dictor knowledge texts for the installation (assistant knowledge, like Auditus Spec §13) | parallel | S |
| W11 | Signing, updater, release, stores: **after Auditus P6/P7**, reuse | Auditus P6/P7 | L |
| W12 | Optional: shared `deploy/windows` module in CogiArt.Common; optional shared Stt (section 4) | W11, Q2 | L |

## 7. Not verified

- Every [not verified] above, in particular: WebView2 presence/registry key on Windows 10, LibreOffice licence/size/arm64/silent
  install, soffice under a virtual account, DPAPI CurrentUser under `NT SERVICE\*`, Tauri arm64 build on `windows-11-arm`, RAM of an
  idle Stt, Auditus' Postgres port search width, signature count of a Dictor release.
- No script, build or setup was run for this proposal; the Auditus gate results are read from `gh run view`, not reproduced.
- Klacks.Api `origin/main` was read only for `deploy/` (Stt service name, port, pin 1.1.1), not built or run.
