# The Artifacts — Configuration Document

**Status: Update (G2/G3, 2026-11-28).** Next revision: Final at G4.
**Owner:** the student, in the Tech Lead role. **Gate Approver:** instructor.

This document records how agents are configured: the **in-game agent** (the Guardian) and the **production agents** that perform delegated development work. The Guardian's configuration is on `main` (Section 2.3) and has run against the live model (39 calls in round 1, [Live Evaluation](live-evaluation.md)); the production agents are the Tech Lead and QA in `agent-team/` (Section 3, written at G1 as a plan, is superseded by the coverage map). Paths still marked *(planned)* in the G1 sections are kept for the record. Open questions are marked **[OPEN]** and collected in Section 6.

**Authority.** I remain Executive Producer and Creative Director. Agents recommend; I decide what to propose; the instructor decides gates.

## Changes since G1 (2026-11-16 to 2026-11-28)

- **Game agent position: in the game.** One call before each attempt; none during real-time combat.
- **Implemented:** the Guardian service (request builder with the allowed snapshot only, one call, 3 s deadline, validation, scripted fallback, trace) in `server/GuardianModule`, shared engine-free Core rules, and the client call with a 3.5 s timeout and local default (`Core/Guardian/GuardianClient.cs`). 45 Guardian module tests with fake models run in CI.
- **Model changed 2026-11-28 (C3):** from Claude Haiku 5.5 on UGS Cloud Code (never deployed) to **Gemini `gemini-3.5-flash-lite`** (the course model the student used in the midterm), called through **Vertex AI** with the student's gcloud credentials for local runs, or the Gemini API key in Cloud Code. Claude stays in the module as an alternative. Built by the Tech Lead agent and reviewed by the QA agent (`agent-team/handoffs/2026-11-28-*`).
- **Where it runs at G2:** `tools/LiveEval serve`, a localhost-only stand-in for the Cloud Code function, with the Unity client's `Shared/LocalServer` backend (Editor and development builds only). Hosting for Gold is decision F2 in the [Project Plan](project-plan.md).
- **Live evaluation round 1 (C4, C5, C8):** 39 calls, 39 valid, 0 fallbacks, p95 latency 1.3 s (deadline 3 s), $0.019 of a $1.00 limit. Results and the open finding (skills and strategy never vary): [Live Evaluation](live-evaluation.md).
- **Production agents:** the course's agent-team tool replaced the planned role files: Tech Lead and QA tailored in `agent-team/roles/`, other roles in `agent-team/other-roles.md`, coverage map `agent-team/coverage-map.md` (Section 3 is superseded by it).

## 1. Two kinds of agent

| | In-game agent | Production agents |
|---|---|---|
| Who | The Guardian's adaptive tuning | Role agents run in Claude Code |
| Sees | A filtered snapshot of one challenger | The repository and docs, per role |
| May do | Propose one Guardian setup from predefined options | Read, write, and test per role permissions |
| Never | Sees GPS, private data, or reward rolls; changes state directly | Merges, changes scope, or submits a gate without my approval |

## 2. In-game agent: the Guardian

### 2.1 Purpose

Before each attempt, choose the Guardian's skills and strategy for the challenger (the engine sets its stat tier from the challenger's gear score, since 2026-11-30), so that players of different strength, including a brand-new one, can each win within a few attempts. Combat itself is real-time and runs without the model.

### 2.2 World state versus agent knowledge

The engine owns the authoritative world state. The Guardian receives only the allowed challenger snapshot.

| Authoritative world state (engine only) | Allowed challenger snapshot (sent to the Guardian) | Blocked from agent context |
|---|---|---|
| Quest unlocks, inventory, HP, cooldowns, reward rolls, account and visit records | Challenger stats, the skills on her buttons for this fight with each one's kind and reach (her whole fixed list until 2026-12-06), her passive skill (added 2026-12-06), equipped artifacts with each one's trait text (the item tooltip; added 2026-11-30) and weapon kind (2026-12-06), whether the single easing step is unlocked (not the attempt count, 2026-11-20), the name and creature type of the Guardian being fought (added 2026-11-30, so a trait such as "20% more damage to Beasts" can be read), and the setup options and ranges the engine allows | GPS and location history, private player data, hidden reward rolls, unequipped inventory |

### 2.3 Interface (executable extension artifact)

The Guardian ships as a **function-calling interface**: the model must answer by calling one tool.

- **Tool:** `configure_guardian`
- **Input:** `{ "skill_ids": [<exactly skill_count ids from the skill pool>], "strategy_id": <one of the allowed strategies> }`. The stat tier is not an input: the engine sets it from the gear score and tells the agent what it is (since prompt 0.5.0; before, the agent chose `stat_tier` too).
- **Context per call:** system instructions + the allowed challenger snapshot + the allowed options.
- **When:** once at the start of each attempt. No calls during combat.
- **Location:** `agents/guardian/` — `manifest.json`, `system_prompt.md`, `configure_guardian.schema.json` (the tool's enums are filled per request with the challenger's allowed values). Runtime: `server/GuardianModule`, a UGS Cloud Code C# module that embeds these files; see `server/README.md`. Deterministic tests: `server/GuardianModule.Tests`.
- **Manifest:** will carry the fields the syllabus requires for the common manifest. **[OPEN]** C1 — confirm the required field list against the syllabus.

### 2.4 Permissions and prohibited actions

- **Permitted:** propose exactly one setup, with every field chosen from the engine's options.
- **Prohibited:** raw numeric stats outside the predefined tiers; skills outside the pool; changing damage formulas, cooldown rules, HP during a fight, or rewards; free-form text shown to the player; any tool other than `configure_guardian`.

### 2.5 Validation and fallback

1. The engine checks each field of the proposed setup against the options and the allowed range for this challenger's strength.
2. Valid → the engine builds the Guardian from the setup and starts the fight.
3. Out of range, malformed, or later than the **3 s** deadline → the engine uses the **default Guardian** (the scripted baseline's setup), starts the fight, and records the fallback in the trace. **Since 2026-12-06 [DECIDED by the student] the default Guardian here and in 4 and 5 is the fallback Guardian: T2 for every challenger, Steady, its creature type's four skills (Combat Spec 4.6); the scripted mode keeps the T3 baseline.**
4. Service unavailable → every attempt uses the default Guardian and the session is flagged.
5. The game client checks again **[DECIDED 2026-11-20]**: it waits at most **3.5 s** for the server (the 3 s deadline plus the round trip), re-validates the returned setup against its own content, and uses its local default Guardian if the reply is late, out of range, or missing. A call error flags the session, and later attempts skip the call. Code: `Core/Guardian/GuardianClient.cs`.

The allowed range belongs to each Guardian and is the guard against the main design risk, that tuning makes gear pointless. An **open** Guardian has a wide range, so a newcomer can win. A **gated** Guardian has a floor the agent cannot tune below, so it stays very hard without the right stats and equipment. The agent never sees or changes the range; it only chooses inside it. The prototype ships one open Guardian; a gated range is a configuration variant.

### 2.6 Memory policy

- Within a fight: none; the model is not called.
- Across a player's attempts: only whether easing is unlocked (enough failed attempts on this Guardian; GDD 6.4). The attempt count itself stays in the trace, not in the model's input. **[OPEN]** C2 — whether the previous attempt's outcome (for example, how close the fight was) should also be included.
- Across players: none.

### 2.7 Model, settings, and limits

| Item | Value | Basis |
|---|---|---|
| Model **[DECIDED 2026-11-28]** | Gemini, the model named by `COURSE_MODEL` (default `gemini-3.5-flash-lite`), through Vertex AI (`GOOGLE_CLOUD_PROJECT`, `GOOGLE_CLOUD_LOCATION`, gcloud credentials: the student's credential) or the Gemini API (`GOOGLE_API_KEY`); code `GeminiGuardianModel.cs` | The student's decision on 2026-11-28: the provider and model used in the midterm. Price $0.30 / $2.50 per 1M input / output tokens is an **estimate** (third-party directories, 2026-10-26; confirm on Google's pricing page). Claude Haiku 5.5 (decided 2026-11-16, $0.10 / $0.50) is kept as the alternative: the server uses it when only `ANTHROPIC_API_KEY` is set |
| Interface on Gemini | One forced function call (`toolConfig` mode `ANY`, only `configure_guardian` allowed) with the same per-request schema and enums; keys Gemini rejects (`additionalProperties`, `strict`) are dropped, the validator still checks every field | Section 2.3, 2.5 |
| Thinking | Off: `thinkingBudget: 0`, as in the midterm, so the 300-token output cap holds and latency stays low. If the model rejects it, `thinkingLevel: minimal` is the switch (`--thinking minimal` in the live trials); thinking tokens are counted as output | Latency and validity measured per C5 |
| Where it runs | Server side only: the Unity Gaming Services Cloud Code C# module (key in UGS secrets `GOOGLE_API_KEY` / `COURSE_MODEL`), or, until it is deployed, `tools/LiveEval serve` on 127.0.0.1 for Editor and development builds and `tools/LiveEval eval` for the bounded trials (Vertex AI with a `gcloud` access token when `GOOGLE_CLOUD_PROJECT` is set, else `GOOGLE_API_KEY`; settings from the environment or a git-ignored `.env`). Cloud Code uses the API key only. No key or token is ever in the game client | Section 2.4; GDD Q1; `server/README.md` |
| Deadline per call | 3 s at fight start, then default Guardian | A short loading wait before the fight; combat never waits. To verify against measured latency |
| Client timeout | 3.5 s, then the local default Guardian | Server deadline plus the round trip (Section 2.5) |
| Retries | 0 (fallback instead) | A retry would break the deadline |
| Input cap | 2,500 tokens per call (raised from 2,000 on 2026-11-30 by the student, for prompt 0.4.0) | Snapshot plus options plus instructions |
| Output cap | 300 tokens per call | One tool call with two fields |
| Cost per session | **$0.015 estimate / $0.04 cap** | 1 call per attempt × up to 10 attempts = 10 calls. Gemini: 2,500 in × $0.30/M + 300 out × $2.50/M = $0.0015/call = $0.015/session (estimated rates). With Claude: $0.0004/call. The cap is unchanged from G1. Live trials stop before an estimated budget (`--budget-usd`) is passed; a timed-out or failed call is charged the worst case. |
| Spending limit | **[OPEN]** C4 — total evaluation cap | Set before live evaluation |

### 2.8 Failure modes

| Failure | Detection | Response |
|---|---|---|
| Out-of-range or malformed setup | Validator | Default Guardian; trace entry |
| Late response (> 3 s) | Deadline timer | Default Guardian; trace entry |
| Service unavailable | Call error | Default Guardian for the session; session flagged |
| Tuned Guardian makes gear feel pointless | "Gear felt worth it" rating; starter-versus-geared gap closes completely | Narrow the allowed ranges |
| Tuned Guardian is too easy or too hard | Attempts to first win outside the target | Retune ranges and instructions |
| Wins feel unearned | "I earned this" rating | Retune; keep the tuning invisible in the fight itself |

### 2.9 Evaluation and logging

- **Deterministic tests** (rules and invariants): every accepted setup is inside the allowed range; the default Guardian is used on forced timeout and on a forced out-of-range setup; the snapshot contains no blocked fields; no model call happens during combat.
- **Bounded live trials:** a fixed number of calls per build strength, recording validity rate, fallback rate, latency, actual tokens and cost, and the setups chosen. Trial count: **[OPEN]** C5.
- **Trace per attempt:** snapshot hash, allowed options, returned setup, valid / fallback, latency, tokens, fight outcome.
- **Test command and CI workflow [DECIDED]:** `dotnet test tools/CoreTests` (Core rules, no Unity license) and Unity Test Runner → EditMode; `.github/workflows/final.yml` runs the agent-team check, the Core rule tests and the Guardian module tests (fake model) on every push and pull request. See [Unity Setup](unity-setup.md).

### 2.10 Human override

I can switch any session to the scripted baseline with a configuration flag, and I approve every change to the system instructions, the snapshot contents, the setup options, or the allowed ranges.

## 3. Production agents: planned role coverage

All production roles are planned as **Claude Code subagents**, one definition file per role under `.claude/agents/` *(planned)*. Roles may share a model. Coverage is established by executable configurations and evidence of use, which do not exist yet at G1.

| Role | Executable artifact *(planned)* | Purpose | Context | Tools / permissions | Outputs | Recipient and handoff | Evaluation | Human approval boundary |
|---|---|---|---|---|---|---|---|---|
| Producer | `.claude/agents/producer.md` | Connect scope, capacity, dependencies, risks | Project plan, Risk Register, gate requirements | Read repo; edit `docs/project-plan.md` and risk docs | Prioritized tasks, weekly PPP draft, scope-cut recommendations | To me; tasks to role agents | Plan matches gate dates; every task has acceptance criteria | I approve scope, priorities, and anything sent to the instructor |
| Design Lead | `.claude/agents/design-lead.md` | Specify rules, builds, Guardian moves and tells, playtest questions | GDD, playtest log | Read repo; edit `docs/gdd.md` | Design spec, balance proposals, playtest protocol | To Tech Lead, Art, QA | Spec is implementable and testable | I approve all design decisions |
| Tech Lead | `.claude/agents/tech-lead.md` | Implement engine, validator, Guardian interface, builds, deployment | GDD, this document, source | Read/write source, run tests, open PRs | Runnable build, technical decisions, test evidence | To QA and to me | Tests pass in CI; traces present | I approve stack choices and merge PRs |
| Art Lead | `.claude/agents/art-lead.md` | Visual direction and readable tells | GDD Section 9, pillars | Read repo; write asset specs and assets | Visual spec, UI and tell assets with provenance | To Tech Lead | Tells readable in a build (reader Section 5.3 checklist) | I approve style and any licensed asset |
| Narrative and Audio | `.claude/agents/narrative-audio.md` | Minimal Guardian and landmark text, small sound vocabulary | GDD, pillars | Read repo; write content files | Bounded text and audio guidance | To Design Lead and Tech Lead | Consistent with pillars; within scope | I approve all player-facing text |
| QA | `.claude/agents/qa.md` | Check behavior independently, reproduce failures, verify fixes | Build, GDD edge cases, this document | Read repo, run tests; **no write access to source** | Reproducible reports, release checks | To Tech Lead and to me | Reports include build, steps, result | I decide severity and release blocking |
| BI | `.claude/agents/bi.md` | Organize combat logs, latency, cost, and playtest measures | Traces, playtest log | Read logs; write analysis | Measurements with stated limits | To Design Lead, Producer, me | Small-sample limits stated | I decide what findings mean |
| Publishing and Release | `.claude/agents/release.md` | Make the build reachable and reproducible | Build, README | Read repo; edit README and release notes | Run instructions, release checklist | To me | Another person can run the build from instructions | I approve every release and tag |

**Independence.** QA does not review its own work: the Tech Lead agent implements, and the QA agent checks in a separate context without write access to source.

## 4. Handoff format

Every handoff states what to use, what to produce, and how acceptance is judged. Example (planned):

> Design Lead to Tech Lead: "Implement `configure_guardian` so the adaptive Guardian receives only the allowed challenger snapshot and the setup options, and returns one setup. The engine validates it against the allowed range. Include a forced-timeout test, a forced-out-of-range test, and a test that the snapshot contains no blocked fields."

## 5. Configuration versions

| Version | Date | Change | Approved by |
|---|---|---|---|
| 0.1 (Initial) | 2026-11-15 | First planned configuration for G1 | Pending G1 decision |
| 0.2 | 2026-11-16 | Model Claude Haiku 5.5, UGS Cloud Code runtime, Guardian artifact files and server module with fake-model tests (branch `unity-setup`) | Student (Executive Producer); system prompt awaiting my review |
| 0.3 | 2026-11-28 | Model Gemini (`COURSE_MODEL`, default `gemini-3.5-flash-lite`), Claude kept as the alternative; `tools/LiveEval` for budgeted live trials and a localhost stand-in server; the game's `LocalGuardianBackend` in Editor and development builds. Prompt, schema, validation, and fallback unchanged | Student (Executive Producer), 2026-11-28 |
| 0.4 | 2026-11-30 | Prompt 0.4.0: the request carries each equipped artifact's trait text and the Guardian's name and creature type, and the prompt tells the agent to choose skills (and the strategy, where the band leaves a choice) from how the build fights, inside the band's rules; equal choices resolve to the first listed, so the same build meets the same Guardian. Tiers, validation, and fallback unchanged. Not yet run against the live model: the input cap is raised from 2,000 to 2,500 tokens (session estimate $0.015, cap $0.04 unchanged); input size and the setups chosen are to be measured | Student (Executive Producer) asked for it 2026-11-30; prompt wording awaiting review |
| 0.4.1 | 2026-11-30 | Prompt 0.4.1: one phrase follows the artifacts' new traits (the Lion's Pelt takes 10% less damage always; the Columbia Blue Robe survives a killing blow once; no artifact has a timed damage reduction now). Not yet run against the live model | Student (Executive Producer) changed the traits 2026-11-30 |
| 0.5 | 2026-11-30 | Prompt 0.5.0: the engine sets the stat tier (gear score 0–2 T1, 3–5 T2, 6+ T3; one lower when eased), the skill count (4 up to T2, 5 from T3) and the allowed strategies (T1 Steady; T2 Steady or Reactive; T3 all); the agent chooses only the skills, from the whole pool of eight, and the strategy. `stat_tier` leaves the tool's input; a tier in a model's answer is ignored. Validation and fallback unchanged. Deterministic tests updated; not yet run against the live model | Student (Executive Producer), 2026-11-30 |
| 0.6 | 2026-12-01 | Prompt 0.6.0: the skills the agent chooses from are the Guardian's own pool (its creature type's four, its nature's four, and the skills of the artifacts it wears) instead of one pool of eight; the request gives the Guardian's `nature` and, for each skill, its `source`, `shape` and `hits`; the prompt describes skills by what they are, not by name; the fallback is the Guardian's own scripted setup (its type's first three skills). Not yet run against the live model | Student (design); system |

## 6. Open questions

| # | Question | Needed by |
|---|---|---|
| C1 | Required fields of the common manifest for the extension artifact (check syllabus) | Before the Guardian interface task |
| C2 | Should the snapshot include the previous attempt's outcome? (The attempt count was removed from the snapshot on 2026-11-20; only whether easing is unlocked remains.) | Before adaptive Guardian task |
| C3 | ~~Runtime model and settings for the Guardian~~ **Resolved 2026-11-16:** Claude Haiku 5.5, thinking off, server-side; **changed 2026-11-28** to Gemini (`COURSE_MODEL`) with Claude as the alternative (Section 2.7) | Before adaptive policy task |
| C4 | ~~Per-session and total evaluation spending limits~~ **Resolved 2026-11-28:** $1.00 total for G2 evaluation, $0.10 per run, enforced by the harness (worst case charged for calls without usage) | Before live evaluation |
| C5 | ~~Number of live trials per build strength~~ **Resolved 2026-11-28 for round 1:** 9 per build (3 Guardians × attempts 0, 2, 5), four builds; round 2 at Beta | Before live evaluation |
| C6 | ~~Test command and CI workflow path (depends on stack, GDD Q1)~~ **Resolved 2026-11-16** (Section 2.9) | With the first prototype task |
| C7 | Which model each production role uses, and whether roles share one | When the subagent files are written |
| C8 | Whether 3 s at fight start is acceptable at measured latency, and the allowed tuning range per challenger strength (GDD Q11) — tuning range resolved in the [Combat Spec](combat-spec.md), Section 4.6; latency still to measure | Before adaptive Guardian task |
