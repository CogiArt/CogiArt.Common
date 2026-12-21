# Atrium registry client in CogiArt.Common (prep, 2026-12-20)

Pushed to CogiArt.Common main 2026-12-20 (owner go "Bibliothek hochladen"); product `common`. Known: test `An_expired_key_still_opens_it_and_no_new_key_is_made` fails on origin/main independent of this change (pre-existing).

`CogiArt.Common.Api/Atrium/` is a read-only client for CogiArt.Atrium's discovery file `atrium.json` (shared PostgreSQL and speech service per machine).

- `AtriumRegistryReader.Read(path)` / `Parse(json)`: returns `AtriumRegistryReadResult` (document or a problem text). A missing file = not installed, `removed: true` = not usable, a schema version above 1 is refused. `DefaultPath()`: `ATRIUM_REGISTRY` if set, else `%ProgramData%\Atrium\atrium.json` on Windows, `/etc/atrium/atrium.json` on Linux.
- Records `AtriumRegistryDocument` (Postgres port/major/pendingMajor, Stt url, apps with models, backup with recovery-key state and last nightly) read only the fields an app needs; unknown fields are ignored.
- `AtriumNotices.From(registry, appId, now)`: `RecoveryKeyMissing`, `NightlyBackupStale` (older than 26 h or never), `PostgresMajorPending` (this app is listed in `appsBelow`).
- `AtriumSpeechSettings.For(registry, appId)`: speech URL from the registry (never a built-in port) and the app's models; no install key in Atrium mode. NOT wired into `KcSpeechOptions` yet (task 7.2 is only the mapping).
- Pinned copy: `Atrium/Pinned/` holds CogiArt.Atrium's `atrium.registry.v1.json` and the golden samples; `ATRIUM_PIN` names the Atrium commit and the SHA-256 of each file, a test fails when the copy and the hashes differ.
- Open: wiring into the speech area (7.2), app-side restore (7.4), UI notices (7.3 UI part), the app's decision how to find the PostgreSQL password (it comes from the secrets folder Atrium writes, not from the registry).
