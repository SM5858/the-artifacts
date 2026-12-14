# The Artifacts — Project Plan and Tracker

**Status: Final (G4 Gold candidate, 2026-12-14).** The G2/G3 update of 2026-11-28 is in this file's history (commit `b1571fa`). On G3 approval this becomes the Final baseline that production is measured against. The G1 plan is in the history of this file (commit `e23d4cc`).
**Owner:** the student, in the Producer role. **Gate Approver:** instructor.

This file is the tracker: tasks, the scope lock, the weekly PPP, and the Risk Register live here, under version control, so every change is dated by its commit.

## Changes since G2/G3 (2026-11-28 to 2026-12-14)

- **Dates.** The course moved the gates after G2/G3: Alpha December 10, Beta December 12, G4 recording and post December 14. The dates in Sections 1, 3 and 4 below are the ones set at G2/G3 and are kept as the record of that plan.
- **Scope grew past the lock, by my decisions, without an equal cut each time** (Section 2, change records): the boss and the ending (2026-12-01), Guardians that wear artifacts and take their skills from a creature type and a nature (2026-12-01), a training fight (2026-12-03, one training since 2026-12-07), one look for every screen (2026-12-03), bought effects, sounds and animation where the project has the packs (2026-12-02 to 12-03), the game naming no university (2026-12-04), magic beside melee with a staff, passives, Meteor, Frost Field and Repel (2026-12-06 to 12-07). What it cost: tasks 8, 10 and 12 below were not done.
- **Fallbacks used:** F2 (no hosted server: Gold runs with the local agent server) and F3 (fewer than three external sessions: two are reported, with no claim beyond them).
- **Agent team at the G4 floor on 2026-12-14:** a Design Lead added with an origin note; the chain Design Lead to Tech Lead to QA run on the 2026-12-14 balance change; the Tech Lead revised from that chain (Section 4, tasks 9 and 13; [coverage map](../agent-team/coverage-map.md)).
- **Risk Register updated and an accepted defects list (eleven) added** (Sections 6 and 8); the decision requested at G4 is in Section 9.

### Feedback at the G2/G3 review and what was done with it

The review's comments are on the course thread (2026-11-28 to 11-30), not in the repository's "Gate decisions" issue, which has no comment yet.

| Comment (course thread) | What was done | Where it stands |
|---|---|---|
| **The reviewer's approval, 2026-11-28, with one point:** the scripted baseline is the fallback when the model fails and gives every player the same hardest Guardian; make it adapt to weaker players in some scripted way | 2026-11-30: the engine, not the agent, sets the tier from gear score, so difficulty follows the player even with no model answer in the adaptive path's rules. 2026-12-06: the fallback became a setup of its own, T2 for every challenger with the creature type's four skills, where it had been the T3 baseline. 2026-12-14: the fallback takes the tier of the challenger's gear score (the Design Lead's option B2, which I first left and then took after rereading this comment) | **Met by rule:** a weaker player meets a weaker fallback (T1 for a new account), checked by a test in CI. Not played by hand |
| **A classmate, 2026-11-30:** the agent's choice is invisible; an adapted Guardian cannot be told from a scripted one. Show what it picked; check that its choices make different fights | A line from the Guardian at the start of a fight, only for a strong challenger (gear score 6 or more) or when the easing step is unlocked, and only when the agent answered; and the help page says that the Guardian prepares for what you wear. Live evaluation round 3 shows different skills and strategies by Guardian, by strength and, in one pair, by melee against ranged | **Met in the build since 2026-12-14:** when the agent's own setup is fought, the fight opens with "(the Guardian) has read your build" and a line that says how it means to fight and names its skills (the engine's words), for every challenger, a new account too; a scripted or fallback Guardian shows none. Checked by a test of the text; **not yet seen on screen**. Whether the different setups play as different fights has not been tested with players |
| **A classmate, 2026-11-30:** the marked area stays fixed once the warning appears, so a safe spot can be trusted | Kept as a rule (Combat Spec 4.2) through every later skill | Holds |

## Changes since G1

- Dates confirmed: G2/G3 recording and post Saturday, November 28; Alpha Wednesday, December 2; Beta Friday, December 4; Gold recording Saturday, December 5 (G4).
- The G1 tasks 1–12 and 14–15 are done or in this update (status below); task 13 (live mobile GPS check-in) is cut by the scope lock.
- The tracker moved from the planned Asana board into this file.
- The Guardian model moved to Gemini (Configuration Document, Changes since G1), and the agent team started (`agent-team/`).

## 1. Gate dates

| Gate | Date | Decision |
|---|---|---|
| G1 Concept | Sun Nov 15 (post), Mon Nov 16 (review) | Done |
| **G2 Prototype / G3 Production** | **Sat Nov 28, 11:59 p.m.** (recording and post) | Does the core experience have support? Can the agreed game be completed? |
| Alpha | **Wed Dec 2** | Acceptance check in Section 3 |
| Beta | **Fri Dec 4** | Acceptance check in Section 3 |
| **G4 Gold** | **Sat Dec 5** (recording) | Is this build ready to release? |

## 2. Scope lock (proposed for G3 approval)

| | |
|---|---|
| **In** | The PC game: sign in, quest list with a **simulated visit** per landmark, equipment, and fights against the **three Columbia Guardians** (Alma Mater, Columbia Lion, Book Keeper) with scripted and **adaptive (live agent)** modes; six artifacts with traits; the weekly rest; per-attempt agent traces; the live evaluation harness; the external playtest comparison on the Columbia Lion. |
| **Excluded** | The mobile check-in app and live GPS (the visit stays simulated, the G1 first cut); the world outside combat beyond the small campus hub below (zones, field monsters, levels, the ring, general items; GDD 6.8 stays as the full-game direction); multiplayer, trading, paid unlocks; gated Guardians; additional dungeon environments; new artifacts or Guardians. |
| **Change rule** | Anything not in "In" is added only by removing something of equal cost, with the student's decision recorded in this file. |
| **Changes 2026-12-01 to 2026-12-07 [DECIDED by the student, each recorded in the GDD's "Changes since G2/G3"]** | Added: the boss (the Origin Sage) and the ending; Guardians wearing artifacts, with skill pools by creature type and nature; the training fight; the shared interface look; bought effects, sounds and clips (git-ignored); the names change; magic beside melee (staff, passives, Meteor, Frost Field, Repel). Removed in return: nothing of equal cost was cut from "In"; the time came from tasks 8, 10 and 12 (Section 4), which is why the playtest and live-evaluation evidence is thinner than planned. |
| **Change 2026-11-28 [DECIDED by the student]** | Added: a small **campus hub** for the core-loop recording: the Columbia Morningside campus map (university map, 2015) on the ground, buildings as boxes on their footprints, each Guardian as a statue at its landmark; walk there, visit (simulated), challenge, win, return, equip. Kept small: no zones, characters, or field monsters; it reuses the existing sign-in, visit, equipment, and fight. The quest list stays as the fallback (Tab, or `campusHub` off). Equal-cost removal [DECIDED 2026-11-28 by the student]: live evaluation round 2 (task 12) is cut from the full matrix (36 trials, three Guardians) to the Columbia Lion only (about 12 trials: four builds × attempts 0, 2, 5), the Guardian the playtest comparison uses. |

### Fallbacks

| # | Risk it covers | Trigger | Action |
|---|---|---|---|
| F1 | The live model is slow or invalid | Live evaluation shows validity < 90% or p95 latency > 3 s | Already automatic per attempt (the scripted default after 3.5 s or any invalid answer). If it persists at Alpha: shorten the prompt, turn thinking off, or switch to the Claude model kept in the module; the comparison then uses the traces collected so far. |
| F2 | No hosted server for the agent | The Cloud Code module is not deployed with the Gemini key by Beta (Dec 4) | Gold runs as a development build with the local agent server (`tools/LiveEval serve`) on the same machine; recorded as a release limitation. **Used (2026-12-14):** the Cloud Code module was not deployed, so the trigger was met and Gold runs with the local agent server; recorded as a release limitation (Section 8). |
| F3 | Too few external players | Fewer than 3 external sessions by Beta | Report the sessions there are plus the bot comparison (Combat Spec 4.7), labelled as bot-played; no claim beyond the data. **Used (2026-12-14):** two external players across G2 to G4 (sessions p1 and p2). |
| F4 | A visual or animation bug hides a tell | A tester or QA cannot read a telegraph because of a model or animation | Switch that Guardian to its graybox capsule (the sandbox supports it) for the playtests and Gold. |
| F5 | The weekly rest blocks repeat playtests | A tester needs a second win on the same Guardian | Use a fresh account per tester (the test protocol already does). |

## 3. Milestone acceptance checks

| Milestone | Accepted when |
|---|---|
| **Alpha (Wed Dec 2)** | All three Guardians can be fought start to end in the account loop with the live agent (or its fallback) in a Unity build; one external playtest logged and its top issue fixed or filed; live evaluation round 1 recorded (≥ 30 trials); CI green on `main`; no blocker open. **Result:** met in the Unity Editor rather than a standalone build; the top issue of playtest 1 fixed (`3c0fe8e`); live evaluation round 1 recorded. |
| **Beta (Fri Dec 4)** | Feature-complete against the scope lock; ≥ 3 external sessions logged, counterbalanced scripted/adaptive on the Columbia Lion; every blocker and major bug fixed; F2 decided (hosted or local server); the agent team at the G4 floor (three agents, one origin note, a three-role chain, one revised agent). **Result: not met in full.** Feature-complete, and past the lock; two external sessions, not three, and not counterbalanced; F2 used; the agent team reached the floor only on 2026-12-14. |
| **Gold (Sat Dec 5)** | A tagged build and configuration (commit, model, prompt version) that a reviewer can run from the README; the playtest results against the GDD 11 thresholds; final GDD and Configuration Document; the G4 recording. **Result (2026-12-14):** see Section 9. |

## 4. Tasks through Gold

Owner role is the agent or person who does the work; the student decides on every handoff.

| # | Task | Owner role | Accepted when | Due | Depends on | PR / test / evidence |
|---|---|---|---|---|---|---|
| 1 | Move the work into the course repository; start the agent team; game tests in CI | Tech Lead (student directs) | `main` has the game, `agent-team/` validates, CI runs Core and Guardian module tests | Nov 28 | — | `.github/workflows/final.yml`; `agent-team/` |
| 2 | Gemini model behind the Guardian service; local agent server; Unity client for it | Tech Lead agent | Fake-model tests pass; a call without a key falls back cleanly | Nov 28 | 1 | `server/GuardianModule.Tests`; handoff `agent-team/handoffs/2026-11-28-tech-to-qa.md` |
| 3 | Review task 2: knowledge boundary, fallback paths, local server | QA agent | QA's handoff names each check run and any failure with steps | Nov 28 | 2 | `agent-team/handoffs/2026-11-28-qa-to-tech.md` |
| 4 | Live evaluation round 1 within a budget | Tech Lead agent runs; student holds the key | ≥ 30 trials, ≤ $1; validity, fallbacks, latency, tokens, cost recorded | Nov 28 | 2 | [live-evaluation.md](live-evaluation.md) |
| 5 | External playtest 1 and the Playtest Log | Student (observer), QA (log review) | Consent, observations before explanation, build and configuration, change or open question | Nov 28 | 2 | [playtest-log.md](playtest-log.md) (session p1 logged 2026-11-28) |
| 6 | G2/G3 recording and post | Student | 3–5 min recording covering every item in the brief; post with all links | Nov 28 | 1–5 | Course thread |
| 7 | Fix the top issue from playtest 1 | Tech Lead agent | Change merged with a test or a retest note | Dec 1 | 5 | Done early: commit `3c0fe8e` (feedback HUD, knockback); retest in p2 |
| 8 | Play-mode pass of the weekly rest, quest states, and win flow | QA agent with the student | Each state seen in Play mode; bugs reported with steps | Dec 1 | 1 | QA handoff **Not done as a QA handoff**; the states were seen by the student in play (the weekly rest bug of 2026-12-06 was found and fixed that way). |
| 9 | Add a Design Lead agent with an origin note; run Design → Tech → QA | Student | Origin note with two dated friction links; two handoffs with decisions | Dec 3 | 3 | `agent-team/handoffs/` **Done 2026-12-14** (late): origin note `2026-12-14-student-to-design.md`; chain in `agent-team/handoffs/2026-12-14-*`. |
| 10 | External playtests 2–3, counterbalanced modes | Student | Logged as in task 5; attempts to first win and ratings per mode | Dec 4 | 7 | [playtest-log.md](playtest-log.md) **Partly done:** one more external session (p2, 2026-12-07, in class), not counterbalanced; F3. |
| 11 | Decide F2: deploy Cloud Code with the Gemini key, or the local server | Tech Lead recommends; student decides | Decision recorded here with its reason | Dec 4 | 4 | Configuration Document **Decided by the plan's trigger (F2):** local server for Gold. |
| 12 | Live evaluation round 2 on the Beta build, Columbia Lion only (scope change 2026-11-28) | Tech Lead agent | About 12 trials (four builds × attempts 0, 2, 5) with the same measures as task 4, compared with round 1's Lion trials | Dec 4 | 7 | [live-evaluation.md](live-evaluation.md) **Not done as planned;** round 3 on the Gold build is in [live-evaluation.md](live-evaluation.md). |
| 13 | Revise one agent because a handoff exposed a weakness | Student | The role shows `revised` in the coverage map | Dec 4 | 3, 9 | `agent-team/coverage-map.md` **Done 2026-12-14:** the Tech Lead, from the Design Lead's handoff (Configuration Document, Section 3). |
| 14 | Tag Gold; final documents; G4 recording | Student, Tech Lead agent | Section 3 Gold check met | Dec 5 | 10–13 | Tag on `main` In progress 2026-12-14. |

## 5. Weekly PPP

**Week of Nov 23–28**
- **Progress:** first playable complete: three Guardians with models and procedural animation, rigged player with artifacts shown, dash-in melee and stagger, Double Strike/leaping Lunge/Overpower with whole-body animation, weekly rest, monthly balance rule checked in CI (150 Core tests, 14 Guardian module tests at the start of the week; 171 and 45 on Nov 28, after the Guardian gimmicks, second phase, closing rift and breakable campus structures). Agent team started; the game moved into the course repository; the Guardian model moved to Gemini.
- **Plans:** live evaluation round 1 and external playtest 1 today; Alpha on Dec 2 (Section 3).
- **Problems:** the Cloud Code + Claude path was never deployed, so no live calls had run before today (moved to Gemini with a local server; F2). No external playtest yet. Several animation and VFX changes are verified only in batchmode renders, not in Play mode.

**Nov 29 – Dec 5**
- **Progress:** the engine sets the tier and the agent chooses skills and strategy (prompt 0.4.0 to 0.6.0); the boss and the ending; Guardians wear artifacts; the training fight; one interface look; bought effects, sounds and clips; the game names no university.
- **Plans:** magic beside melee; external sessions; the agent team floor.
- **Problems:** scope grew past the lock (Section 2); no external session this week; the agent team work (tasks 9, 13) slipped.

**Dec 6 – 12**
- **Progress:** magic beside melee (staff, passives, Meteor, Frost Field, Repel); one training; see-through walls; Steady removed; the ring fix against the Verdigris Scholar; each Guardian's own way; external session p2 in class on 2026-12-07.
- **Plans:** Gold documents, the agent team floor, the recording.
- **Problems:** on 2026-12-07 the local agent server was found to have had no credential since 2026-12-01, so every fight in between had silently used the fallback; fixed by signing in again and restarting it.

**Dec 13 – 14**
- **Progress:** p2's finding fixed (the wait between skills, 1 s to 0.25 s) and Guardians less tough for a new account (`0716609`); Design Lead added; the chain run; documents brought to Final.
- **Plans:** tag Gold, record, post.
- **Problems:** on 2026-12-14 the agent was found unavailable again (the gcloud sign-in had expired; my lost demo on a new account was most likely fought against the fallback at T2). The fallback now takes the tier of her gear score, and the agent's plan is named at the start of a fight. The game does not tell the player when it is on the fallback (accepted defect D2).

## 6. Risk Register

| Risk | Dimension | Likelihood | Impact | Rating | Mitigation | Trigger / fallback | Owner |
|---|---|---|---|---|---|---|---|
| Live agent slow, invalid, or unavailable | Technology | Medium | High | **High** | One call per attempt, validated; scripted default after 3.5 s | F1, F2 | Tech Lead **Happened twice (2026-12-01 to 12-07, and before 2026-12-14): the local server had no valid credential and every fight used the fallback without notice.** Before a session: one test request (README, Release instructions). **Live evaluation round 3 (2026-12-14): 30 of 72 back-to-back calls passed the 3 s deadline and fell back; three spaced requests afterwards answered in under a second. The rate in play is unknown.** |
| Agent tuning makes gear feel pointless or wins unearned | Genre / Mechanics | Medium | High | **High** | Per-Guardian tuning ranges; one-step easing; "gear felt worth it" measured | GDD 11 thresholds; retune ranges after playtests | Design (student) Since 2026-11-30 the engine sets the tier from gear score, so the agent cannot tune strength away; not measured with players. |
| Too few external playtests before Beta | Timeline / Audience | High | Medium | **High** | Book testers now; 20-minute protocol | F3 | Student **Realized:** two sessions; F3 used. |
| One person, one week to Gold | Timeline | High | High | **High** | Scope lock above; everything outside "In" excluded; agents do implementation and review | Change rule (Section 2) | Producer (student) **Realized in part:** scope grew; evidence tasks slipped (Section 2). |
| Visuals hide tells (realistic models, animation) | Art | Medium | Medium | Medium | Telegraph decals drawn over everything; readability before polish | F4 | Art (student) |
| Agent team below the G4 floor | Team | Medium | Medium | Medium | Task 9 and 13 scheduled before Beta | Validate warnings become errors Dec 5 | Student Closed 2026-12-14. |
| API key leak | Technology | Low | High | Medium | Key only in the environment or a git-ignored `.env`; the client never holds it | Rotate the key | Tech Lead |
| Trademark use (Columbia names and landmarks) | IP | Low | Medium | Low | Course prototype; check before any public release | Rename for release | Student **Mitigated 2026-12-04:** the game names no university; ids and file names still carry the names (accepted defect D8). |
| Bought asset packs are not in the repository (their licences forbid redistribution) | Release / IP | High | Medium | **High** | The code falls back to effects, sounds and motion made in code when a pack is missing | A clone without the packs plays with the stand-ins and does not look like the recording (accepted defect D3); not yet checked on a clean clone | Tech Lead |
| The model breaks a rule of its prompt that the validator does not check (crowd control at T1, two rings) | Technology / Design | Medium | Medium | Medium | The validator bounds what can be chosen (pool, count, strategy list); the prompt's softer rules are advice | Seen in live requests on 2026-12-07; accepted defect D4 | Design Lead, Tech Lead |
| No browser build | Release | High | Medium | Medium | Reviewed from the recording; release instructions for a local run | The editor has no WebGL module and the agent needs a server with a credential (accepted defect D1) | Student |

## 7. Decision requested at G2/G3

- **G2 approval would authorize:** keeping the in-game agent position and the current core loop (simulated visit → quest → fight a tuned Guardian → artifact → equip), and continuing the scripted-versus-adaptive comparison with external players.
- **G3 scope approval would authorize:** production to Gold against this scope lock, milestone checks, and fallbacks, with the mobile check-in and the world outside combat excluded.
- **A Hold would need:** a live evaluation showing the agent answers validly within its deadline (or a decision to present the fallback-only game), at least one external session on the core loop logged, and a smaller scope: the Columbia Lion only, in both modes.

## 8. Accepted defects (Gold candidate, 2026-12-14)

What ships unfixed, and why I accept it. Owner of each: the student unless named.

| # | Defect | Consequence for the player or reviewer | Why it is acceptable for Gold |
|---|---|---|---|
| D1 | No browser build and no hosted agent: the game runs from the Unity Editor (or a development build) with `tools/LiveEval serve` on the same machine | Classmates cannot play from a link; a reviewer needs Unity 6.3 and, for the live agent, a Google credential | The course allows review from the recording when a game cannot run in a browser; the reasons are in the README. Without a credential the game still plays, on the fallback Guardian |
| D2 | The game does not tell the player it is on the fallback | A session can run on the fallback without anyone noticing (it happened twice) | The fight is still complete, and since 2026-12-14 at the tier she would meet with the agent; the line naming the agent's plan is absent on the fallback, which is a sign for one who knows to look; the trace records it; the README gives a one-line check before a session |
| D3 | A clone lacks the bought effect, sound, animation and model packs | It plays with stand-ins made in code and looks and sounds plainer than the recording | The licences forbid redistribution; the rules, the agent and every fight are the same. Not yet checked on a clean clone |
| D4 | The agent sometimes breaks a soft rule of its prompt (crowd control against a T1 challenger; two ring skills) | A new player can meet a slow or a root; a setup can leave the ground next to the Guardian safe (the engine now swaps a ring out when she stands in its hole) | Every choice is still inside the engine's options; the validator rejects anything outside them |
| D5 | The rift's curtain can hide her when the camera leaves the arena; see-through walls were not tried in a built player | A moment's loss of sight at the arena's edge | Rare, and the telegraphs are drawn over everything |
| D6 | Repel uses the plain casting move; Deathly Wail's effect was not looked at at its new size; the staff's turn while running on the campus was not seen on screen | Cosmetic | No rule depends on them |
| D7 | The landmark visit is simulated; the mobile check-in is not in this build | The travel half of the loop is a button | Excluded by the scope lock at G3 |
| D8 | Ids and file names still carry the university's names | None in play | Nothing shown to the player names it; renaming ids would touch saved profiles |
| D9 | The bot tables in Combat Spec 4.7 predate most of the current rules, and the 2026-12-07 and 2026-12-14 numbers (the Lion's damage, the Scholar's pace, T1 and T2 HP, the 0.25 s wait) were not played by an external player | Balance may be off for some builds | Marked as proposed in the spec; a bot run backs the direction only |
| D10 | **No release playtest after Alpha.** The last external session (p2) was on 2026-12-07, before the course's Alpha date, on the build before the 2026-12-14 changes | The Gold build's changes (the 0.25 s wait, T1 and T2 HP, the notice) have been checked by tests only | I state it plainly; the fix for p2's finding is verified by a test, and the Hold conditions below start with this session |
| D11 | A model call can pass the 3 s deadline (30 of 72 in round 3, made back to back; one seen in play on 2026-12-07) | That attempt is fought against the fallback Guardian (her own tier, its first skills, Reactive), without notice | The fallback is a complete fight; the deadline keeps the wait short; see D2 |

## 9. Decision requested at G4

**The four questions, for this gate:**

- **Opportunity.** An action RPG for players who like reading a boss and beating it with a build of their own, where the same Guardian fights differently against a different build. Evidence: the live evaluation shows the setups differing by Guardian, by strength and, in one pair, by how the build fights; no player has yet compared it with the scripted mode.
- **Execution.** The game plays from a new account through the training, three Guardians and the boss to the ending, with the agent or its fallback; 236 rule tests and 54 server tests pass in CI.
- **Risks and mitigations.** Section 6. The two that matter for release: the agent's availability on one machine (twice unavailable unnoticed; 30 of 72 back-to-back calls timed out on 2026-12-14), met by a fallback that is a complete fight and a check before a session; and thin player evidence (two external sessions, none on the Gold build).
- **Alignment.** The GDD, the Combat Spec, the Configuration Document, the manifest and the code were checked against each other by QA on 2026-12-14 (`agent-team/handoffs/2026-12-14-qa-to-tech.md`), and its findings corrected.

- **Gold approval would authorize:** the commit tagged `gold` on `main` as the release build of the course game, with the configuration in the Configuration Document (model `gemini-3.5-flash-lite`, prompt 0.9.0, local agent server) and the accepted defects above.
- **A Hold would need,** in the order I would do them: (1) an external session on the Gold build (D10), with the scripted and adaptive modes counterbalanced, as task 10 planned; (2) a clean-clone check of the release instructions on another machine (D3); (3) a notice in the game when a fight is on the fallback (D2, D11); (4) a hosted agent or a browser build, if the review needs classmates to play (D1).

