# Knowledge hand-off, rename step 1 (Klacks.Common -> CogiArt.Common)

Written on PC 2 (2026-12-21). The super-repo was not changed. PC 1 copies the files below into the super-repo (same relative path), re-ingests them and deletes this folder.

Rule 12.3: the SourcePath of an entry is its identity. Entries of other products keep their SourcePath (their own step renames file, folder and product); only the Common words are corrected here (rename tool 95b390f7, `-Slot common`, run on a scratch copy of the super-repo files as of `origin/main` 95b390f7; the tool reported residue 0). No duplicates: re-ingest each entry under its existing SourcePath.

## A. Super-repo entries that name Klacks.Common (corrected text in this folder, same relative path)

| Entry (file in `docs/knowledge/`) | SourcePath old -> new | Changed lines |
|---|---|---|
| `atrium/atrium-overview-2026-12-18.md` | unchanged (`atrium/...`) | 5 |
| `atrium/atrium-p2-p4-state-2026-12-19.md` | unchanged | 1 |
| `distill/klacks-distill-giano-bar-and-speech-stack-d0-d6-2026-12-20.md` | unchanged (renamed in the Auditus step) | 2 |
| `distill/klacks-distill-internet-login-server-move-2026-12-05.md` | unchanged (renamed in the Auditus step) | 5 |
| `pennino/pennino-overview-2026-12-16.md` | unchanged (renamed in the Dictor step) | 12 |
| `regista/regista-direction-2026-12-19.md` | unchanged (renamed in the Ratio step) | 13 |
| `regista/regista-overview-2026-12-18.md` | unchanged (renamed in the Ratio step) | 6 |

Only the Common words changed in these seven files; the old product words of the other apps are still there on purpose (their steps change them). The tool flagged one partial product enumeration per file except `pennino-overview`; those lists were left alone.

## B. Entries that live in the Common repo itself (already corrected in the repo, no file to copy)

| Entry | SourcePath old -> new (inferred from plan 12.1/12.3, not read from the store) | Changed lines |
|---|---|---|
| `docs/knowledge/klacks-common-overview-2026-12-18.md` -> `cogiart-common-overview-2026-12-18.md` | `klacks-common/klacks-common-overview-2026-12-18.md` -> `cogiart-common/cogiart-common-overview-2026-12-18.md` (product `common`) | 14 |
| `docs/knowledge/atrium-registry-client-2026-12-20.md` | `klacks-common/atrium-registry-client-2026-12-20.md` -> `cogiart-common/atrium-registry-client-2026-12-20.md` | 4 |

Move the stored entries by editing SourcePath (content hash differs, so re-ingest under the new path and delete the old path in the same step, then check that the old path returns nothing). The decisions entry `klacks-common/rename-cogiart-decisions-2026-12-21.md` is not in this repo and moves with the plan's section 12.3 item 7.

Other Common repo `.md` files (README, `docs/proposals`, `docs/superpowers`, `docs/interfaces-proposal-...`) were renamed by the tool in the same commit; if they are ingested as `klacks-common/<file>`, their path prefix changes to `cogiart-common/` and file names containing old words changed (for example `docs/proposals/2026-12-18-pennino-windows-installer-gaps.md` -> `...-dictor-windows-installer-gaps.md`, `...-distill-auth-hosting-switch.md` -> `...-auditus-auth-hosting-switch.md`, `...-regista-...` -> `...-ratio-...`). `git log -M --name-status` of the first commit lists them.