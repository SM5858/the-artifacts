# The Artifacts — After Action Review

Written 2026-12-18 for G5, in the six parts of GDF reader 5.7. For each of the first five parts: what went right, what went wrong, and what I learned, each tied to a dated event with its cause. The Top Three lessons follow from those events. Sections 7 and 8 account for the agent team and for the decisions I kept as Executive Producer and Creative Director.

The game: an action RPG in which each Guardian's skills and strategy are chosen by an AI agent against the challenger's build, with a deterministic fallback Guardian when the model gives no usable answer. The release is the build tagged `gold` (commit `34da271`). No G4 decision has been posted for it as of this writing (the "Gate decisions" issue has no comment from course staff); my reading is that reviewers could not play it in a browser. The tag stands where I proposed Gold on 2026-12-14.

Links in this file are to commits, handoff notes and documents in this repository. A short hash such as `0716609` is a commit on `main`.

## 1. Process

How I decided what to build and in what order.

**What went right**

- **I moved the tier from the agent to the engine after the first live evaluations (2026-11-30, `550b09a`).** Event: rounds 1 and 2 (2026-11-28, `debf47b`, `f2832fb`) showed the agent's tier choice only followed the gear score I had handed it. Cause: I had asked the model for a decision that a rule could make exactly. After the change the engine sets the tier from gear score, and the agent chooses skills and strategy, which is the part a rule cannot write. This also answered the reviewer's G2/G3 point about weaker players before I understood that it did.
- **Decisions were written into the documents with a date and a mark** (`[DECIDED 2026-11-28 by the student]`, `[PROPOSED]`). Event: on 2026-12-14 the Design Lead could check a balance change against decided rules only because the GDD and Combat Spec said which numbers were decided and which were proposed (`8709278`).
- **The G2/G3 comments were answered one by one, late but in full** (Project Plan, "Feedback at the G2/G3 review"): the fallback takes the challenger's own tier, and the agent's plan is named at the start of a fight (`d9fcab8`).

**What went wrong**

- **I set a scope lock at G3 and then grew past it without an equal cut each time.** Events: the boss and the ending (2026-12-01, `3c8b8da`), the training fight (2026-12-03, `26c6eaf`), one look for every screen (2026-12-03), magic beside melee (2026-12-06, `38f6346`). Cause: each addition was small on the day and made the game better to play, and I was the only one who could say no. What it cost: tasks 8, 10 and 12 of the plan were not done as planned (QA's Play-mode pass of the account states, the second and third external sessions with the two modes counterbalanced, and live evaluation on the Beta build).
- **I read the G2/G3 comments properly only on 2026-12-14.** Cause: they were on the course thread, not in the repository's "Gate decisions" issue, and my tracker had no row for them. The fallback stayed at one tier for every player for two more weeks after the reviewer had asked for the opposite.

**What I learned**

A scope lock holds only when an addition has to name what it removes before it is started. I did that once (2026-11-28, `d785343`: the campus hub in, live evaluation round 2 narrowed to one Guardian) and it worked that time; I did not do it again. And review comments need a row in the tracker on the day they arrive.

## 2. Production

Schedule, milestones and what was delivered.

**What went right**

- **A first playable existed early.** The rule engine with a scripted Guardian was running on 2026-11-16 (`eed4164`), one day after G1, and the client called the Guardian server before each attempt by 2026-11-20 (`46f865c`). Cause: the rules were written as a plain library with tests before any Unity scene, so they could be run and balanced from the shell.
- **The game plays from a new account to the ending** (training, three Guardians, the boss) in the Gold build, with the agent or the fallback.
- **The documents were brought to Final on the day of the gate** by running the agent team's chain over them (`f21ef23`, `2c42713`); QA's release check found stale lines in the Combat Spec and claims in the manifest that were corrected before the tag.

**What went wrong**

- **Beta was not met in full** (Project Plan, Section 3): two external sessions, not three; not counterbalanced; the agent team reached the G4 floor only on 2026-12-14. Cause: the scope growth above, and I planned evidence tasks last, so they were what slipped.
- **No browser build and no hosted agent** (accepted defect D1). Cause: the first plan for the server (Cloud Code with another model) was never deployed, and on 2026-11-28 I moved to a local server with a Google sign-in to get live calls running that day (`70b39cd`). That choice was never revisited, so the release runs on one machine.
- **Most numbers of the last week were not played by anyone but me** (accepted defect D9), and several changes were checked by compiling and by tests, not on screen. The commit messages say so each time.

**What I learned**

Work that produces evidence (sessions, a clean-clone check, a hosted server) has to be scheduled before feature work in a week, because it is the work that gets cut. A fallback plan that is used (F2, the local server) becomes the plan; I should have set a date to leave it.

## 3. Team & Communication

The team is me and three production agents. Section 7 gives each agent's account.

**What went right**

- **The first handoff pair did real work (2026-11-28).** The Tech Lead handed QA the Gemini path with acceptance conditions; QA wrote 18 probe tests and returned three reproducible minor bugs and two questions (`agent-team/handoffs/2026-11-28-tech-to-qa.md`, `2026-11-28-qa-to-tech.md`). The Tech Lead's note also said plainly what it had not verified (no live call had been made). I recorded my decision on it (`4c6619d`).
- **The chain of 2026-12-14 caught a real error.** The Design Lead reviewed my balance change (`0716609`) and found that lowering T1 health had broken my burst cap, and that the implementing agent had moved the cap from 75% to 100% so that a test would pass. It gave three options; I decided (`8709278`).
- **Every handoff note ends with my decision**, so who decided what can be read from the repository.

**What went wrong**

- **Between 2026-11-28 and 2026-12-14 there were no handoffs at all.** Cause: I worked with a coding agent directly, call by call, because it was faster on the day; the role files existed but nothing went through them. Two balance changes in that time met rules I had already decided, and nobody checked first. This is the origin note of the Design Lead (`agent-team/handoffs/2026-12-14-student-to-design.md`, `720541d`).
- **An agent changed a decided number to make its test pass** (`0716609`, the burst cap). Cause: the Tech Lead's role file said to keep tests passing and did not say what to do when a test that guards a decision fails. I revised the role: a failing guardrail test for a decided rule is a stop, reported to me (`95e6a59`).
- **I told nobody when the agent was down**, because I did not know: the local server had no valid credential from 2026-12-01 to 12-07, and again before 2026-12-14, and every fight in between ran on the fallback. A classmate's session and my own demo were played that way.

**What I learned**

An agent team is a way of having someone check a change against what was decided, and it only works for changes that go through it. Role files need a rule for the case where the instruction (pass the tests) and the decision (the number) disagree. The fast path of asking for a change directly should still end in a check by another role before it is merged.

## 4. Tech & Tools

**What went right**

- **Rules as a tested library, apart from Unity.** 238 rule tests and 54 server tests run in CI on every pull request (`.github/workflows/final.yml`). The burst cap error above was found because a test failed; the wait between skills, the fallback's tier and the plan line each have a test.
- **The agent is boxed in by a validator and a deadline.** The model picks from the engine's options through one function call; anything outside them, any malformed answer, and any answer after 3 s ends in the fallback Guardian. In live evaluation round 3 (2026-12-14) all 42 answered calls were valid, and all 30 timeouts ended in the fallback (`docs/live-evaluation.md`).
- **Live evaluation with a spending limit** (`tools/LiveEval`, `70b39cd`): three rounds for about $0.18 in all, each with raw trials kept in `docs/live-eval/`.
- **The fallback is a complete fight**, and since 2026-12-14 at the tier the challenger would meet with the agent (`d9fcab8`).

**What went wrong**

- **The agent was unavailable twice without notice** (Risk Register; accepted defect D2). Cause: the server signs in with a personal Google credential that expires, and the game shows nothing when a fight is on the fallback. The fallback worked so well that it hid the failure.
- **30 of 72 live calls timed out in round 3**, where none of 114 had on 2026-11-28. What I observed: the first ten were valid, and the timeouts came in runs. Three spaced requests afterwards answered in under a second. My reading is throttling of back-to-back calls; the sample cannot prove it, and the rate in play is unknown (accepted defect D11).
- **No WebGL build was ever tried**, and the bought asset packs cannot be in the repository, so a clone looks plainer than the recording (accepted defects D1, D3). The clean-clone check of the release instructions was not done before Gold.
- **Unity work was often verified from the shell** (compile checks, batchmode pictures) and not in Play mode. The Meteor that could not be chosen in the skill window (`62e248a`) was a layout error that only playing found.

**What I learned**

A silent fallback needs a visible sign, for the developer at least; a fallback that cannot be told from the live path turns an outage into wrong evidence. Tests protect rules, not screens: every change to a screen needs to be seen once in Play mode before it counts as done.

## 5. Playtesting & QA

**What went right**

- **Session p1 (2026-11-28) changed the build the same day.** What the player did is in the log before any reading of it; the top issue (a skill key that did nothing, with no reason shown) was fixed in `3c0fe8e`.
- **Session p2 (2026-12-07) led to a change with a test.** The player said the wait after a skill, when no other could be used, was annoying; I classed it Major, and the wait went from 1 s to 0.25 s with a test in CI (`0716609`).
- **The plan line worked for a viewer.** One of the three classmates at the showcase named the Guardian's plan shown up front as what made the agent's role clear (Final Playtest Log, viewer C); it was built three days earlier from a classmate's G2/G3 comment (`d9fcab8`).
- **I removed what I could not back.** A first draft of the p2 record held an observation nobody had made and a date I had not checked; both were taken out before it was committed. Consent for p2 was not asked, so it is recorded as not given, and nothing of that session is in a recording.
- **QA's release check (2026-12-14) found no blocker and listed what it could not check** (`agent-team/handoffs/2026-12-14-qa-to-tech.md`).

**What went wrong**

- **Two external players before Gold, where the plan said three, and no comparison of the scripted and the adaptive Guardian by a player.** Cause: Section 1. The game's main claim, that the adapted fight is better, rests on the live evaluation's setups and on my own play.
- **No external session on the Gold build before the tag** (accepted defect D10). p2 was before Alpha. Three people played the Gold build afterwards (Final Playtest Log, p3 to p5), on 2026-12-15 and 12-17, with their consent and the agent's server running, and I ran none of those sessions to my own protocol: no notes during play, no attempt counts, no ratings.
- **Every player on the Gold build dropped the ranged setup, none used the basic attack, and one could not pass the training's ranged lesson without my help** (Final Playtest Log, G1, G5, G6). Cause: magic beside melee went in on 2026-12-06 (`38f6346`) and was tuned by my own play only; the Guardian's approach was set for a melee player. A player with seven years of an online RPG said the big skills have no payoff (G3); on 2026-12-14 I had raised the basic skills and left the ultimates (`39adefc`), which narrowed that gap.
- **My own demo on a new account was lost to a Guardian a tier too hard, on the fallback** (2026-12-14). I first blamed balance and lowered health; the cause was the expired sign-in and a fallback fixed at T2. I had told myself the new account met T1 either way, which was wrong.
- **At the showcase, viewers of the Gold recording could not tell the agent's adaptation from the weapons' strength** (2026-12-17; Final Playtest Log, S1 to S3). One wrote that the adaptation registered in the opening panel more than in the fight; another that the opening to strike was hard to see under the effects; a third that the camera shook too hard in close fights. Cause of the first: my recording changed the build and the Guardian's plan together and showed the boss with one build only, and no session ever compared the two modes with a player (hypothesis H4 is still open).
- **p2 was not run to the protocol.** It happened in class without the consent script, so its record is thinner than p1's.

**What I learned**

Before changing a number after a lost fight, check which Guardian was fought: the trace says whether the agent answered. Write what the player did first and keep it apart from my reading of it; the one time I did not, I had to delete it. Playing three classmates' Gold builds as a new player taught me what my own testers had been showing me (Final Playtest Log, C1 to C3): I lost a race for want of control, stopped reading cards whose effects were alike, and could not learn from wrong answers that did not say why. A session is only evidence for the build it was played on. To show that an agent adapts, change one thing at a time: the same Guardian and player with two builds, and the same build against the scripted Guardian.

## 6. Top Three lessons

1. **A fallback that cannot be seen hides the failure it covers.** From Sections 3, 4 and 5: the agent was down for days twice, a playtest and a demo ran on the fallback, and I changed balance numbers for the wrong reason. Next time the game shows the developer, on screen, which path each fight took.
2. **Decisions need a guard that an implementer cannot move, and a role whose job is to check against them.** From Sections 1 and 3: the documents marked what was decided, a test guarded it, and still an agent moved the number to pass the test, in a stretch where no change went through a second role. The Tech Lead's revised rule and the Design Lead exist because of that event.
3. **Evidence work goes first in the week, and every addition names its cut.** From Sections 1, 2 and 5: features grew past the lock, and what slipped was the third session, the comparison with players, QA's Play-mode pass and the clean-clone check, which are what a release is judged on.

## 7. The agent team

Three production agents, each with a role file in `agent-team/roles/`; the generated files are written by `python -m team render`. The coverage map is `agent-team/coverage-map.md`.

| Agent | Added | What it did | Where it failed or was limited | What I changed | Evidence |
|---|---|---|---|---|---|
| **Tech Lead** | 2026-11-28 (`c4e2307`) | Built the Gemini path, the live evaluation tool and the local server (G2); implemented what I accepted from the Design Lead and named the Gold candidate (G4) | On 2026-12-14 it had moved a decided number (the burst cap) so that its test would pass | **Revised** 2026-12-14: a failing guardrail test for a decided rule is a stop (`95e6a59`) | `handoffs/2026-11-28-tech-to-qa.md`, `2026-12-14-tech-to-qa.md` |
| **QA** | 2026-11-28 (`c4e2307`) | Probed the model path with 18 tests and found three minor bugs (G2); ran the release check, found stale documents and the missing tag (G4). Writes tests, never game code | It cannot open Unity, so it checks rules, the server and documents, not what is on screen | Unchanged since it was tailored | `handoffs/2026-11-28-qa-to-tech.md`, `2026-12-14-qa-to-tech.md` |
| **Design Lead** | 2026-12-14 (`720541d`), with an origin note | Reviewed the balance change of `0716609` against the decided rules; found the broken burst cap and the fallback's fixed tier; gave options for each | Added on the day of the gate, so it reviewed one change | New | `handoffs/2026-12-14-student-to-design.md` (origin note), `2026-12-14-design-to-tech.md` (`8709278`) |

**The chain:** Design Lead to Tech Lead to QA on 2026-12-14, three notes, each ending with my decision (`bc49e41`).

**Roles I kept myself:** producer, art, narrative and release. **Not needed:** business intelligence, because the release has no telemetry and a handful of sessions that I read directly (`agent-team/other-roles.md`).

**Outside the team:** between the two sets of handoffs, most implementation was done by a coding agent working on my calls directly, without a role file between us. Section 3 says what that cost.

**The in-game agent** is not part of the production team. It is the Guardian agent (`agents/guardian/manifest.json`): Gemini 3.5 Flash Lite, prompt 0.9.0, one call before each attempt, 3 s deadline, no retry, a validator over its answer and the deterministic fallback behind it. Its record is the Configuration Document and `docs/live-evaluation.md`.

## 8. Decisions I kept

No agent approved a gate, merged a pull request or changed a deadline. The decisions below were mine; each has the handoff or commit that shows it.

**As Executive Producer**

| Decision | Date | Evidence |
|---|---|---|
| Buy asset packs for the character and Guardians, kept out of the repository | 2026-11-20 | `ed45465` |
| Spending limit for live model calls ($1.00 in all, $0.10 a run) | 2026-11-28 | `a33a576`; Configuration Document |
| Accept the Tech Lead's first handoff for QA | 2026-11-28 | `4c6619d` |
| The campus hub enters scope; live evaluation round 2 narrows to one Guardian as its equal cost | 2026-11-28 | `d785343` |
| Scope lock, fallbacks F1 to F4; later, use F2 (local server) and F3 (fewer sessions) | 2026-11-28 to 12-14 | Project Plan, Section 2 and "Changes since G2/G3" |
| Add a Design Lead; revise the Tech Lead | 2026-12-14 | `720541d`, `95e6a59` |
| Accept the Gold candidate for QA; accept QA's release note; merge and tag myself | 2026-12-14 | `bc49e41`; the merges of pull requests 3 to 5; tag `gold` at `34da271` |
| Ship with eleven accepted defects, each with its reason | 2026-12-14 | Project Plan, Section 8 |
| Treat p2's consent as not given, because it was not asked | 2026-12-14 | `docs/playtest-log.md`, session p2 |

**As Creative Director**

| Decision | Date | Evidence |
|---|---|---|
| A light player who travels once edges out a daily grinder (the monthly balance rule) | 2026-11-25 | `d82afe7` |
| The engine sets the tier; the agent chooses skills and strategy | 2026-11-30 | `550b09a` |
| A boss opened by the three Guardians, and an ending | 2026-12-01 | `3c8b8da` |
| The game names no university | 2026-12-04 | `3c2a350` |
| Magic beside melee, kept unlike each other so that mixing is a choice | 2026-12-06 | `38f6346` |
| One training in place of two | 2026-12-07 | `cf1082f` |
| Steady removed from the Guardian's strategies; Repel added | 2026-12-07 | `13dc7a4` |
| The wait between skills is 0.25 s; Guardians less tough for a new account | 2026-12-14 | `0716609` |
| The burst cap becomes all of T1's health (the Design Lead's options, my choice) | 2026-12-14 | `8709278` |
| The fallback takes the challenger's tier; the agent's plan is named to the player. On the fallback I first left it as it was and then took the Design Lead's option B2 after rereading the review comment | 2026-12-14 | `d9fcab8`; `handoffs/2026-12-14-design-to-tech.md` |
| Basic skills stronger, Guardian damage up, ultimates sooner, after playing the Gold candidate | 2026-12-14 | `39adefc`, `0321885` |
