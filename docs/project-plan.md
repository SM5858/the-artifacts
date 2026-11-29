# The Artifacts — Project Plan and Tracker

**Status: Update (G2/G3, 2026-11-28): scope-lock plan proposed for approval.** On G3 approval this becomes the Final baseline that production is measured against. The G1 plan is in the history of this file (commit `e23d4cc`).
**Owner:** the student, in the Producer role. **Gate Approver:** instructor.

This file is the tracker: tasks, the scope lock, the weekly PPP, and the Risk Register live here, under version control, so every change is dated by its commit.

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
| **Change 2026-11-28 [DECIDED by the student]** | Added: a small **campus hub** for the core-loop recording: the Columbia Morningside campus map (university map, 2015) on the ground, buildings as boxes on their footprints, each Guardian as a statue at its landmark; walk there, visit (simulated), challenge, win, return, equip. Kept small: no zones, characters, or field monsters; it reuses the existing sign-in, visit, equipment, and fight. The quest list stays as the fallback (Tab, or `campusHub` off). Equal-cost removal [DECIDED 2026-11-28 by the student]: live evaluation round 2 (task 12) is cut from the full matrix (36 trials, three Guardians) to the Columbia Lion only (about 12 trials: four builds × attempts 0, 2, 5), the Guardian the playtest comparison uses. |

### Fallbacks

| # | Risk it covers | Trigger | Action |
|---|---|---|---|
| F1 | The live model is slow or invalid | Live evaluation shows validity < 90% or p95 latency > 3 s | Already automatic per attempt (the scripted default after 3.5 s or any invalid answer). If it persists at Alpha: shorten the prompt, turn thinking off, or switch to the Claude model kept in the module; the comparison then uses the traces collected so far. |
| F2 | No hosted server for the agent | The Cloud Code module is not deployed with the Gemini key by Beta (Dec 4) | Gold runs as a development build with the local agent server (`tools/LiveEval serve`) on the same machine; recorded as a release limitation. |
| F3 | Too few external players | Fewer than 3 external sessions by Beta | Report the sessions there are plus the bot comparison (Combat Spec 4.7), labelled as bot-played; no claim beyond the data. |
| F4 | A visual or animation bug hides a tell | A tester or QA cannot read a telegraph because of a model or animation | Switch that Guardian to its graybox capsule (the sandbox supports it) for the playtests and Gold. |
| F5 | The weekly rest blocks repeat playtests | A tester needs a second win on the same Guardian | Use a fresh account per tester (the test protocol already does). |

## 3. Milestone acceptance checks

| Milestone | Accepted when |
|---|---|
| **Alpha (Wed Dec 2)** | All three Guardians can be fought start to end in the account loop with the live agent (or its fallback) in a Unity build; one external playtest logged and its top issue fixed or filed; live evaluation round 1 recorded (≥ 30 trials); CI green on `main`; no blocker open. |
| **Beta (Fri Dec 4)** | Feature-complete against the scope lock; ≥ 3 external sessions logged, counterbalanced scripted/adaptive on the Columbia Lion; every blocker and major bug fixed; F2 decided (hosted or local server); the agent team at the G4 floor (three agents, one origin note, a three-role chain, one revised agent). |
| **Gold (Sat Dec 5)** | A tagged build and configuration (commit, model, prompt version) that a reviewer can run from the README; the playtest results against the GDD 11 thresholds; final GDD and Configuration Document; the G4 recording. |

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
| 8 | Play-mode pass of the weekly rest, quest states, and win flow | QA agent with the student | Each state seen in Play mode; bugs reported with steps | Dec 1 | 1 | QA handoff |
| 9 | Add a Design Lead agent with an origin note; run Design → Tech → QA | Student | Origin note with two dated friction links; two handoffs with decisions | Dec 3 | 3 | `agent-team/handoffs/` |
| 10 | External playtests 2–3, counterbalanced modes | Student | Logged as in task 5; attempts to first win and ratings per mode | Dec 4 | 7 | [playtest-log.md](playtest-log.md) |
| 11 | Decide F2: deploy Cloud Code with the Gemini key, or the local server | Tech Lead recommends; student decides | Decision recorded here with its reason | Dec 4 | 4 | Configuration Document |
| 12 | Live evaluation round 2 on the Beta build, Columbia Lion only (scope change 2026-11-28) | Tech Lead agent | About 12 trials (four builds × attempts 0, 2, 5) with the same measures as task 4, compared with round 1's Lion trials | Dec 4 | 7 | [live-evaluation.md](live-evaluation.md) |
| 13 | Revise one agent because a handoff exposed a weakness | Student | The role shows `revised` in the coverage map | Dec 4 | 3, 9 | `agent-team/coverage-map.md` |
| 14 | Tag Gold; final documents; G4 recording | Student, Tech Lead agent | Section 3 Gold check met | Dec 5 | 10–13 | Tag on `main` |

## 5. Weekly PPP

**Week of Nov 23–28**
- **Progress:** first playable complete: three Guardians with models and procedural animation, rigged player with artifacts shown, dash-in melee and stagger, Double Strike/leaping Lunge/Overpower with whole-body animation, weekly rest, monthly balance rule checked in CI (150 Core tests, 14 Guardian module tests at the start of the week; 171 and 45 on Nov 28, after the Guardian gimmicks, second phase, closing rift and breakable campus structures). Agent team started; the game moved into the course repository; the Guardian model moved to Gemini.
- **Plans:** live evaluation round 1 and external playtest 1 today; Alpha on Dec 2 (Section 3).
- **Problems:** the Cloud Code + Claude path was never deployed, so no live calls had run before today (moved to Gemini with a local server; F2). No external playtest yet. Several animation and VFX changes are verified only in batchmode renders, not in Play mode.

## 6. Risk Register

| Risk | Dimension | Likelihood | Impact | Rating | Mitigation | Trigger / fallback | Owner |
|---|---|---|---|---|---|---|---|
| Live agent slow, invalid, or unavailable | Technology | Medium | High | **High** | One call per attempt, validated; scripted default after 3.5 s | F1, F2 | Tech Lead |
| Agent tuning makes gear feel pointless or wins unearned | Genre / Mechanics | Medium | High | **High** | Per-Guardian tuning ranges; one-step easing; "gear felt worth it" measured | GDD 11 thresholds; retune ranges after playtests | Design (student) |
| Too few external playtests before Beta | Timeline / Audience | High | Medium | **High** | Book testers now; 20-minute protocol | F3 | Student |
| One person, one week to Gold | Timeline | High | High | **High** | Scope lock above; everything outside "In" excluded; agents do implementation and review | Change rule (Section 2) | Producer (student) |
| Visuals hide tells (realistic models, animation) | Art | Medium | Medium | Medium | Telegraph decals drawn over everything; readability before polish | F4 | Art (student) |
| Agent team below the G4 floor | Team | Medium | Medium | Medium | Task 9 and 13 scheduled before Beta | Validate warnings become errors Dec 5 | Student |
| API key leak | Technology | Low | High | Medium | Key only in the environment or a git-ignored `.env`; the client never holds it | Rotate the key | Tech Lead |
| Trademark use (Columbia names and landmarks) | IP | Low | Medium | Low | Course prototype; check before any public release | Rename for release | Student |

## 7. Decision requested at G2/G3

- **G2 approval would authorize:** keeping the in-game agent position and the current core loop (simulated visit → quest → fight a tuned Guardian → artifact → equip), and continuing the scripted-versus-adaptive comparison with external players.
- **G3 scope approval would authorize:** production to Gold against this scope lock, milestone checks, and fallbacks, with the mobile check-in and the world outside combat excluded.
- **A Hold would need:** a live evaluation showing the agent answers validly within its deadline (or a decision to present the fallback-only game), at least one external session on the core loop logged, and a smaller scope: the Columbia Lion only, in both modes.
