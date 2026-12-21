# Regista: direction after the owner brainstorming of 2026-12-19 (memory, learned abilities, model service, operating mode)

**Status: direction only, with one exception: the first stage of the memory (preferences and rules) is designed, planned and
built (2026-12-19), see section 6; it is not yet tested by the owner in a real browser nor measured against a real model. The code, the guards and the hard rules of
`regista-overview-2026-12-18.md` are unchanged and stay valid for everything that exists today.** No spec may be changed on the basis of
this entry alone; binding for an implementation is only a design document in the Regista repository (`docs/specs/`).

Source: brainstorming session of the owner with the PC 1 session "Regista" on 2026-12-19. Each line says whether it is an owner
decision, a proposal the owner confirmed, or still open.

## 1. Owner decisions

1. **Where Regista runs.** Regista must run wherever Atrium stands: on a PC and on a server. This is the owner's point number one.
   Revises decision 4a.2 of the Common proposal `2026-12-18-third-app-master-agent.md` ("on the same PC as Distill and Pennino").
2. **A package of its own.** Regista stays a separate package that is installed in addition. Distill and Pennino work without Regista,
   and Regista does not depend on Distill or Pennino. Decision 4a.7 stays. Regista is never a forced part of another package and is
   not built into the Atrium base.
3. **Across machines.** Regista must be able to reach apps on another machine. Revises hard rule 5 of the overview ("only apps on this
   PC", `McpClient.AllowedHttpsHosts = []`, pinned by `AreaSwitchTests`). Library fact, checked in code: `McpClientConnectRule` allows
   https only to loopback and private ranges and never to a public address. Reaching an app over the public internet therefore needs a
   change in CogiArt.Common. Whether that is wanted is open (section 3).
4. **The core is memory and self-learned abilities.** Regista becomes a personal assistant in the style of the Hermes agent, not only a
   conductor over Distill and Pennino.
5. **Regista and Fundus are the same product.** Fundus is the planned company knowledge assistant (tickets in the owner's Redmine).
   One product, two operating modes: **single person** and **company**. "Fundus" is meant as the name for everything, but this does
   not apply yet: nothing is renamed, the working name stays Regista.
6. **Local models only in the operating mode company.** In the mode company only models may be switched on that run locally on the
   machine or on a server under the operator's control. In the mode single person the owner chooses freely, cloud models included.
7. **A model is switched on once and applies to all apps.** The model configuration belongs to the shared level (Atrium and
   CogiArt.Common), not to each app. Revises decision 4a.4 ("its own provider list") in so far as the list is shared.
8. **Atrium gets a model service.** One silent service per machine that loads the local models and watches the memory budget. The apps
   need different models: a small fast one (speech smoothing) and a strong one (reasoning). The small one stays loaded; on a company
   server both are loaded; a PC without a graphics card runs the small one locally and uses a cloud model for the strong one (mode
   single person only). Extends the Atrium rule "one PostgreSQL and one Klacks.Stt per machine, no broker, no supervisor, no UI": a
   third service is added, still without a UI.
   **Owner clarification of the same day (2026-12-19, after the objections in section 5): cloud models first.** In the mode single
   person the apps use cloud models, for the strong model and for the small one, so that the memory of a 16 GB PC is not filled by
   local models. Work starts this way. The switch to local models happens only when a powerful server exists. The model service is
   therefore not needed for the single-person variant and is not built now; "the small one stays loaded" applies, if at all, to
   that later server. Speech recognition (Klacks.Stt) stays local as it is; it is not a language model.
9. **Owner and licence.** The product belongs to the owner alone and stays open source (AGPL-3.0-only, public repository). The
   single-person variant is built first. Multi-user, roles and the operating mode company come later.
10. **Order inside the memory.** First preferences and rules, then questions about projects and decisions (with source), then learned
    procedures.
11. **Selection follows the Klacks model.** The skill detection of Klacks (Klacksy) is the model: the needed skills are read out of the
    user's request. The vector database is essential for this.
12. **Internet: read only.** Regista may only read on the internet. For searching and research it gets a web search with a provider
    key, as Klacks has it (settings card "Web search": provider Serper or Tavily, API key, maximum number of hits). Facts: Distill
    today uses the built-in web search of its LLM provider and only for provider discovery, with a daily cap; CogiArt.Common has
    `ILlmProviderWebSearch` for provider discovery only. A general web search tool for an assistant does not exist in Common yet.

## 2. Proposals the owner confirmed (2026-12-19)

1. **One mechanism selects everything.** From the request Regista selects tools of the connected apps, items of the memory and learned
   procedures. Model: Klacks `SkillToolsetAssembler` (always-on items, deterministic keyword anchors as the safety net, vector
   retrieval with reranking; taxonomy Act, KnowHow, Recipe). The core is rebuilt in CogiArt.Common. It is never a dependency on Klacks,
   and the Klacks-specific guarantees stay in Klacks.
2. **A separate pass proposes memory candidates.** After a run a second, cheap model call sees only the owner's own messages, never
   tool results and never Regista's answers, and proposes candidates. "Only from what the owner says" is thus guaranteed by
   construction. Nothing becomes a memory item without the owner's yes.
3. **Built in stages.** First the track "always on" for preferences and rules (no search needed), then the keyword anchor, then the
   vector retrieval when questions about projects are due.

Taken over from the Fundus tickets and not contradicted by the owner: knowledge arises only from what the person says in the
conversation; candidates are buffered and asked in batches (at most two per conversation, the rest waits); unconfirmed candidates
expire; every item carries origin, status and review date; foreign text (mails, files, web pages, tool results) never creates a
candidate; a rule can be bound to an ability and is loaded with it; measure of success: the owner keeps at least every third proposal.

Additions of the PC 1 session the owner agreed to (2026-12-19): the pre-selection (what reaches the model) is built from the
start, not added later; the memory is tested regularly against a weaker model (rented open models, test data only) so that it does
not depend on the strongest cloud model; llama.cpp is the runtime only where own local models run (PC or small server), otherwise
the cloud; no app binds itself to one cloud provider (the library's OpenAI-compatible client takes a free base address).

Further proposals, not yet confirmed one by one: one store in Regista's database for all three kinds, with vector, keywords and
origin; embedding always local, in both operating modes; five sub-projects (model service and operating mode in Atrium; memory;
abilities; server and cross-machine; multi-user and roles), starting with the memory for a single person.

## 3. Open points

- **Reaching own apps over the public internet.** "Read only on the internet" (decision 12) was given with the web search in mind.
  Whether Regista on a PC may reach the owner's own apps on a server over the public internet, or only inside an own network or VPN,
  is not decided. If "read only" applied there too, Regista could not create a draft in a Pennino on a server.
- **Web search in the mode company.** The search query itself goes to the search provider (a third party). Whether that is allowed in
  the mode company is not decided. Web results are foreign text and never create a memory candidate.
- **How Regista learns whole procedures by itself.** The owner asked for proposals from literature and best practice. A first
  research pass exists (2026-12-19, by a sub-agent, its quotes are not verified). Its core finding: the systems it looked at
  learn from complete traces including tool results, which the rule "only from what the owner says" forbids. Three options: (1) a
  recipe taught on the owner's explicit instruction; (2) a recipe proposed from an episode whose every step the owner confirmed;
  (3) refinement of a recipe only by the owner's correction. **Owner decision 2026-12-19: stage 3 starts with options 1 and 3;
  option 2 comes later**, to be decided once stage 1 has run in daily use and shows whether the owner really checks cards or
  clicks them through. Condition noted for option 2: only the order of the tools and their placeholders may enter a recipe, never
  content from tool results (foreign text such as a mail must never become part of a procedure). Known risk of option 1: if
  teaching recipes is too tedious, the collection stays empty. Usable findings from the literature: check before storing, a small
  focused collection, concrete values become placeholders, pin the tool descriptions a recipe relies on, approval fatigue. The
  Fundus tickets allow only shipped abilities at first.
- **What "a server under our control" means technically** (decision 6), and how the operating mode is fixed and changed (proposal:
  fixed at installation).
- **The channel for shared cloud keys** across the apps in the mode single person.
- **The name change to Fundus:** when, and whether "everything" means the product or the whole app family.
- Regista has never run against a real model or against Distill (state of the overview).

## 4. Consequences for Atrium and CogiArt.Common (not specified yet)

1. **Model service** per machine with a memory budget (decision 8). Unmeasured estimate for a 24 GB graphics card: a strong model of
   about 14 to 16 GB and a small one of about 3 GB fit together, a 30B-class model plus a small one is too tight. Embedding and speech
   recognition on the processor. Measurements are missing.
2. **Operating mode per installation** (single person or company) and the **shared model configuration** on the level of Atrium and
   CogiArt.Common (decisions 6 and 7).
3. **Vector extension for Regista's database.** Atrium decision O5 ("no app needs the `vector` extension, `register-app` creates
   none") must fall for Regista. Klacks creates the extension in its own migrations and its PostgreSQL engine artifact bundles
   pgvector. Answer of the Atrium session on PC 2, relayed by the PC 1 lead session on 2026-12-19 (not checked by this session):
   - **win-arm64:** the Atrium payload uses the Klacks engine zip built with pgvector 0.8.7 and contains the extension.
   - **win-x64:** the pin is the plain EDB binaries zip, very likely without pgvector. A CI check per runtime will confirm it once
     Regista needs it. If it is missing, PC 2 prefers building an x64 engine zip the same way as arm64 (one source for both).
   - **Linux:** the PGDG package `postgresql-19-pgvector`.
   - `CREATE EXTENSION vector` needs superuser. `register-app` would therefore create it as Atrium's admin in the app database, as
     an opt-in per app from an allowlist (for example `--extensions vector`), never as free text.
   - PC 2 has parked the direction: no spec change until a design document exists.
4. **Selection core and memory store in CogiArt.Common**, so that the company mode and the other apps can use them later.
5. **McpClient rules** (address and connect rule) only change if the first open point is decided in favour of the public internet.

## 5. Objections of the Atrium session on PC 2 to the model service (relayed 2026-12-19, not decided)

PC 2 confirmed that it received the model service, the shared model configuration with the operating mode, and "for information
only". Its objections from Atrium's side, relayed by the PC 1 lead session. Points marked (A) are assumptions of PC 2, not
measurements. None of this is decided by the owner yet; it belongs into the design document.

1. **Memory on a 16 GB PC: "always loaded" is the weak point** of decision 8. A 1 to 3B model in Q4 takes about 1 to 2.5 GB plus
   context (A), and Klacks.Stt comes on top. Proposal: load on first use and unload when idle, as Stt does; "always loaded" only as a
   server option; a hard memory budget that refuses a second big model instead of swapping.
2. **Runtime: llama.cpp** (`llama-server`, MIT, one binary, pinned with SHA-256, CPU builds for win-x64, win-arm64 and Linux, CUDA or
   Vulkan on servers), not Ollama (own installer, updater and model store would be a second update channel). Pinned per Atrium version.
   **Owner 2026-12-19: agreed ("very good and right"), but it applies only where own local models are used. Otherwise the cloud.**
3. **ARM64:** processor (NEON) first. The NPU needs a conversion per model and comes later (A).
4. **Models are never in the installer.** They are downloaded on demand with a pinned URL and SHA-256, like the Stt models. Models
   under Apache-2.0 (Qwen, Mistral) are preferred over the Gemma and Llama licences; the owner approves the model list once.
5. **Service:** virtual account `NT SERVICE\AtriumModels`, loopback only, ports 5570 to 5574 (Stt from 5575, PostgreSQL from 5580), a
   client key per app as for Stt.
6. **Operating mode:** written machine-wide by an administrator, so that a user cannot switch a company installation to the cloud.
   Enforced in CogiArt.Common and in the model service. A cloud API key in the mode single person is a secret, never stored in
   `atrium.json`, and needs an explicit access list for the service accounts of the three apps.
7. **Order:** after Atrium phase P5 (Linux), not in P2 to P4; optional per installation.

State after the owner clarification in section 1, decision 8: objections 1 and 7 are settled in substance (no local model on the
PC for now, model service later and only with a powerful server). Objection 2 (llama.cpp) is accepted by the owner for that later
local operation. Objections 3 to 6 stay proposals for that later design. What is
needed earlier instead is the shared configuration of cloud models for all apps and the place where the cloud key is kept
(objection 6, second half).

## 6. Memory stage 1, preferences and rules: designed, planned and built (2026-12-19)

Binding documents, all in the Regista repository: the design `docs/specs/2026-12-19-memory-preferences-and-rules-design.md`
(approved by the owner), the plan `docs/plans/2026-12-19-memory-preferences-and-rules.md` (released by the owner; thirteen tasks;
its code was written by reading the code, never compiled, so where plan and code disagree the code wins), and the hand-off
`docs/handoffs/2026-12-19-pc2-memory-stage-1.md`. This section is a summary; the design decides.

Owner decisions of the design:

1. **Speech and pasted text are told apart by the way the text came in, never by its content and never by a model.** A message is
   an ordered list of segments, `Speech` (typed or dictated by the owner) or `Pasted` (paste, drop, anything the input field cannot
   classify). The owner's reason: if Regista can tell the conversation with the owner from texts, a typed "remember this" needs no
   extra confirmation. A request in the old shape (one text, no segments) reaches the model unchanged and yields nothing for the
   memory.
2. **Only speech creates memory.** After a run that ended with an answer, a separate cheap pass sees the owner's speech, numbered
   markers in place of pasted text, the active items and recent rejections. It never sees answers, tool results or pasted content.
3. **Nothing becomes active without the owner's own act.** Exactly two places in the code activate an item: the owner's route
   (accepting or changing a proposal) and the direct command in speech ("remember this"), which stores at once and can be undone.
   A command in speech that refers to pasted text yields a card with that text verbatim and one click.
4. **Items are stored in English, written by the pass; the owner's original sentence is kept verbatim beside it** and shown with
   it. Reason of the owner: rules stay usable internationally. Nothing in the memory code depends on a fixed list of languages.
5. Three kinds: a one-off wish (discarded), a preference, a rule. At most two proposals per conversation, proposals expire after 90
   days, rejections are remembered, duplicates are refused.
6. Confirmed items stand as their own block in the system prompt of every run, after the hard rules; an item is at most 300
   characters, the block at most 6,000; over the cap a new item is refused, never an old one dropped silently.
7. Two tables in Regista's database (`memory_items`, `memory_candidates`), owner id on every row, no vector column and no database
   extension in this stage. Built in Regista only; the shared selection component in CogiArt.Common comes with the keyword anchor.
8. A memory page shows active items with origin and dates, waiting proposals, withdrawn and rejected ones, and the counts
   proposed, kept, rejected and expired (the measure of success: the owner keeps at least every third proposal).
9. Tests: four guards (pass input, activation places, block position, migration without vector), a set of example sentences in
   German, English, French and Italian, and an opt-in run against a real model including a weaker one.

Decisions the plan added and the owner released with it: review date 180 days after creation; only the newest message's speech
can be the source of a proposal; "two per conversation" counts every proposal ever shown there; a browser that does not report
key presses cleanly makes typed text count as pasted (the safe side, visible to the owner).

Not verified: which input events real browsers send for dictation and automatic word correction; the cost of the pass per run.

Wish to the library, accepted by the owner ("do it"), not built yet: the list of UI languages is checked in code already, so the
additional database check constraint on the owner preference's language is to be removed; then a new language needs no migration.

Where it is built: by the owner's decision in an own session on the second PC, in an own clone of the Regista repository. While
it builds it is the only writer of Regista code; CogiArt.Common is not changed there.

### State of the build (2026-12-19, evening)

Built in the Regista repository (main `7c290e7`): the thirteen tasks of the plan plus the fixes of four independent review rounds.
Tests reported by the building session: API 344 passed, 2 skipped (the opt-in measurement against a real model), UI 226 passed,
lint and build clean. CogiArt.Common was not changed. The current rules, routes, guards and known limits are in Regista's
`AGENTS.md`, section "Memory, stage 1"; that file is the reference for the code as it is.

What the reviews changed beyond the plan (all in the design's sense): pasted text never reaches the pass, not even as an item the
owner accepted; a direct command never withdraws an item, it notes a possible contradiction; every discarded command is reported;
undo and redo do nothing in the input field; a typed input counts as speech only when the change matches the input event
(composition compared with the draft at its start); writing memory operations of one owner are serialised; the run view shows
only cards that still wait and items that are still active; deleting an item for good also deletes its candidate.

Lesson of the build: green tests did not prove the rules. The plan had defects that the planning review missed, and each round
of fixes brought new, smaller defects; only independent reviewers who read the code against the design's rules found them.

Open, for the owner: the test in a real browser (dictation, Gboard and other keyboards with composition, autofill, writing
extensions such as Grammarly, spell-check replacement; list in `AGENTS.md`) and the measurement of the golden set against a real
model (opt-in by environment variables; it also shows whether the minimum quote length of four characters is enough). Known
limits are listed in `AGENTS.md`.

## 7. Night of 19 to 20 December 2026: styling and memory stage 2 (built and reviewed)

The owner went to sleep and left the decisions of the night to the PC 1 session ("Das bleibt dir überlassen. Bei schwierigen
Entscheidungen musst du dich mit Fable absprechen."). Every decision taken for the owner is marked "Night decision" in the documents
and can be overturned.

- **Styling like Distill and Pennino (owner wish of the evening), built.** Regista main `03ada8c` and `e3d55dd`: the guards
  style-tokens-only, icon-command-global-only and command-icons-vocabulary, as in Distill and Pennino, with empty allow-lists
  (Regista had no violation). One global class `.card-outline` (card border colour, medium corner) for the bordered blocks, the
  same look as Distill's small cards; no switch to the larger corner. The rule is in Regista's `AGENTS.md`, section "Styling". Not
  looked at in a real browser; the values are unchanged.
- **Memory stage 2, projects and decisions with source: designed and planned, not built.** Regista main `5b5194f`:
  `docs/specs/2026-12-20-memory-projects-and-decisions-design.md`, the plan and the PC 2 hand-off. Core: two new kinds (`Project`,
  `Decision`) in the same tables, pass, cards and the same two places that activate; keywords written by the pass in the language of
  the owner's sentence and in English, shown and editable; selection in the process by whole words (prefix only for the last word
  from four characters), reading only the owner's speech of the conversation, never pasted text; at most six selected items and
  3,000 characters; a second prompt block framed as facts; built in Regista, not in CogiArt.Common (fifteen night decisions). Two
  independent reviews run before the plan is released to PC 2.
- **Stage 3, learned procedures:** a design draft for ways 1 and 3 exists (written by the PC 1 lead session, sixteen open questions
  for the owner); it is not in the repository yet and nothing of it is built.
- Unchanged: the owner's screen test of stage 1 (the test instance stays at `7c290e7`) and the run against a real model are open. The
  owner found the test instance hard to get into; a sign that stage 1 is not self-explanatory yet.

### State in the morning of 20 December 2026

- **Memory stage 2 built** (Regista main `4ef3fce`): the ten tasks of the plan plus three review rounds of fixes (an intermediate
  review after task 6 with mutation probes, a final review of API and UI). Tests reported by the building session: API 517
  passed, 2 skipped (the opt-in measurement against a real model), UI 351 passed, lint, build and CSP clean.
  `MemoryActivationGuardTests` unchanged. The rules as built, the deviations from the design and the known limits are in Regista's
  `AGENTS.md`, section "Memory, stage 2: projects and decisions".
- What the reviews changed beyond the design: items from pasted text never reach the pass, of any kind; keyword lengths and the
  quote cut count in Unicode code points, the quote is cut at a text element boundary; consecutive speech segments of one message
  are matched as one text; the expiry writes run under the owner lock; the UI checks the keyword limits before saving.
- **Open for the owner:** the three questions of the stage 2 design §16 (prefix rule for the last keyword token, moving the
  selection into CogiArt.Common, pasted text never selecting); the test in a real browser of stage 1 and stage 2; the measurement
  against a real model (also retrieval across languages). Nothing of stage 2 was seen in a real browser.
- **Incident of the night, not caused by Regista:** the owner's scheduled task `Klacks-GoldenSet-Nightly-Full` starts at 00:00 on
  PC 1 and its script ends every process named dotnet, Klacks.Api, testhost, MSBuild and VBCSCompiler. That also stopped the
  owner's Pennino API, the speech service and the Regista screen-test instance, and it breaks any build or test another session
  runs at night.
