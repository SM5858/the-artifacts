# Guardian agent: live evaluation and evidence

Game agent position: **in the game.** One model call before each attempt picks the Guardian's stat tier, skills, and strategy from the options the engine allows for this challenger (Combat Spec 4.6); the engine validates the answer and uses the scripted default on any failure.

**Status: Final (G4, 2026-12-14).** Rounds 1 and 2 (2026-11-28) were run when the agent still chose the stat tier; since 2026-11-30 the engine sets the tier and the agent chooses skills and strategy only, so their "what the agent chose" tables describe an earlier agent. The failed and unavailable runs seen in use are in the section of that name below.

## Budget

- Spending limit for G2 evaluation (C4): **$1.00** in total, **$0.10** per run; the harness stops before the estimated spend would pass the run budget, and counts a call with no reported usage (timeout, error) at its worst case.
- Rates: $0.30 / $2.50 per 1M input / output tokens for `gemini-3.5-flash-lite` (third-party directories, 2026-10-26; an estimate, not confirmed on Google's pricing page).

## Round 1: Saturday, November 28, 2026 (G2)

Model `gemini-3.5-flash-lite` on Vertex AI (project `game-dev-26-sh4658`, location `global`), thinking budget 0, max output 300 tokens, no retries, 3 s deadline. Harness: `tools/LiveEval eval`, running the real `GuardianService` and request builder used by the server. Build: branch `final` at `7de123d`.

| Run | Trials | Valid | Fallbacks | Latency p50 / p95 / max | Tokens in / out (mean) | Estimated cost |
|---|---|---|---|---|---|---|
| Smoke (`summary-2026-11-28_150800Z.md`) | 3 | 3 | 0 | 948 / 948 / 948 ms | 1162 / 44 | $0.0014 |
| Full matrix (`summary-2026-11-28_150811Z.md`) | 36 | 36 | 0 | 824 / 1294 / 1317 ms | 1217 / 44 | $0.0171 |
| **Total** | **39** | **39 (100%)** | **0** | none over 3 s | | **$0.0185 of $1.00** |

Matrix: four builds (starter, geared, bookstore, mythic) × attempts 0, 2, 5 × the three Guardians. Every trial's full decision (snapshot hash, proposed setup, validity, latency, tokens) is in `docs/live-eval/trials-*.jsonl`.

**Failures so far:** none in the 39 live calls. Earlier, every attempt fell back with `ServiceUnavailable` because no model was deployed (the Cloud Code + Claude path was never deployed); that is why the model moved to Gemini on 2026-11-28.

### What the agent chose

| Build (gear score) | Allowed tiers | Agent's setups | Scripted baseline |
|---|---|---|---|
| starter (0) | T1–T3 | T1 in 9/9 | T3 |
| bookstore (4) | T2–T4 | T2 in 9/9 | T3 |
| mythic (5) | T2–T4 | T2 in 5/9, T3 in 4/9 | T3 |
| geared (6) | T3–T5 | T3 in 9/9 | T3 |

**Finding (open question for Alpha):** the agent sets the tier to the challenger but always picks the same skills (cleave, slam, charge) and the same strategy (steady), and its choice does not change with failed attempts 0–5 or with the Guardian. So far its contribution is a tier matched to the build, which a rule could also do. Next: give the prompt reasons to vary skills and strategy (for example the build's weaknesses, Combat Spec 4.3), and test whether that changes outcomes, before claiming more than tier matching.

## Round 2: crowd control and the prompt (Saturday, November 28, 2026, afternoon)

The student asked for a stronger Guardian whose agent mixes crowd control with attacks. The engine gained Frost Wave (slow) and Binding Glyph (root), and the Combo strategy now leads each pair with crowd control (Combat Spec 4.2); the request shows each skill's `crowd_control` effect. Same model and settings as Round 1. Build: `3519e4a` (prompt 0.2.0), then the same build with prompt 0.3.0 (committed right after).

| Run | Prompt | Trials | Valid | Latency p50 / max | Estimated cost | What the agent chose |
|---|---|---|---|---|---|---|
| Smoke (`summary-2026-11-28_160804Z.md`) | 0.2.0 | 3 | 3 | 895 / 1054 ms | $0.0016 | starter: T1, steady, no crowd control |
| Matrix (`summary-2026-11-28_160817Z.md`) | 0.2.0 | 36 | 36 | about 820 / 1583 ms | $0.0202 | **never** chose crowd control or Combo; still tier matching only |
| Matrix (`summary-2026-11-28_160909Z.md`) | **0.3.0** | 36 | 36 | about 830 / 2068 ms | $0.0216 | starter: T1, steady, readable skills (9/9). bookstore: T2, steady, **+ Frost Wave** (9/9). geared: T3, **Combo with Frost Wave and/or Binding Glyph** in 7/9 (steady with rings in 2/9). mythic: Frost Wave in 9/9, Combo in 5/9. |

Spend so far today: $0.0619 of the $1.00 limit; no fallbacks, no call over 3 s.

**What changed:** prompt 0.2.0 only said crowd control suits stronger challengers, and the model kept its Round 1 habit (steady, the same three skills). Prompt 0.3.0 tells it to read the allowed tiers as the challenger's band and scale the threat: readable skills for the lowest band, one crowd-control skill for the middle, Combo with crowd control for the top. With it, the setup now differs by build in skills and strategy, not only the tier, which answers part of Round 1's open question. Open: whether these combos are hard but fair for people (playtests), and whether the agent should vary more by Guardian.

## Round 3: the Gold build (Monday, December 14, 2026)

Model `gemini-3.5-flash-lite` on Vertex AI, thinking budget 0, max output 300 tokens, no retries, 3 s deadline: the release configuration. Prompt 0.9.0. Build: branch `final` at `95e6a59` (the rules of the Gold candidate). Harness: `tools/LiveEval eval --trials 72 --budget-usd 0.10`, calls made one after another without a pause. Records: `docs/live-eval/summary-2026-12-14_154817Z.md`, `trials-2026-12-14_154817Z.jsonl`.

| Trials | Valid | Fallbacks | Latency p50 / p95 / max | Input tokens (valid calls) | Estimated cost |
|---|---|---|---|---|---|
| 72 | **42 (58%)** | **30, all `Timeout`** | 1691 / 3003 / 3008 ms | 2,434 to 2,791 | $0.085 of the $0.10 run budget (the 30 timed-out calls charged at the worst case) |

Matrix: builds x attempts 0, 2, 5 x the three Guardians, cycled in order. 72 of its 81 cells were run: starter, geared, bookstore, mythic, and the melee and ranged pairs at T2 and T3, nine calls each; the ninth build (`mixed_t2`) was not reached.

**The failure: 30 of 72 calls passed the 3 s deadline, and every one of them was answered by the fallback Guardian.** On 2026-11-28 none of 114 did.

- *Observed:* the first ten calls were all valid; from the eleventh on, timeouts came in runs, and the last twelve calls had nine. Valid calls took 0.7 to 3.0 s (p50 about 1.1 s), so the calls split into ones that answered in about a second and ones that did not answer in three. By Guardian: the Bronze Lion (`columbia_lion`) 17 of 24, the Book Keeper 8 of 24, the Verdigris Scholar (`alma_mater`) 5 of 24.
- *Follow-up, same day:* three requests through the local server for one cell that had timed out three times of three (the Lion, the Fang and the Robe), five seconds apart: all three valid, in 938, 876 and 753 ms.
- *Interpretation (mine, not shown):* the timeouts follow calls made back to back, which the harness does and a player does not (one call per fight); it looks like throttling on the service's side. The run cannot tell that apart from a slow hour, and it does not explain why the Lion's calls were hit most.
- *Consequence for the release:* in play a call can time out (one did on 2026-12-07), and the fight is then the fallback Guardian with no notice (Project Plan, D2); since later that day the fallback is at the challenger's own tier, where in this run's records it is T2 for everyone. How often, at the pace of real play, this sample cannot say.
- **The input cap is exceeded.** The Configuration Document gives 2,500 input tokens a call; every geared request here was over it (up to 2,791), because the Guardian's own pool and the challenger's skills were added to the request after the cap was set. Nothing enforces the cap. The cost a call is still about $0.001.

**What the agent chose (valid answers):**

| Challenger | Tier (engine) | Strategy | Skills |
|---|---|---|---|
| starter (gear score 0) | T1 | Reactive in 9 of 9 | the Guardian's plainer skills; against the Scholar it brought Deathly Wail and **Frost Wave (crowd control) in 3 of 3**, against the prompt's advice for T1 (accepted defect D4) |
| T2 builds (gear score 4 to 5) | T2 | Reactive 9, Combo 6, Aggressive 1 | a crowd-control skill (Frost Wave, Mire or Steel Bind) in 15 of 16 |
| T3 builds (gear score 7 to 9) | T3 | **Combo in 17 of 17** | five skills, with crowd control in 14 of 17 |
| melee against ranged at T2, the Scholar | T2 | melee: Reactive 3 of 3; ranged: **Combo 3 of 3** | the same pool, a different plan |

The setup differs by Guardian (each from its own pool), by strength (strategy and crowd control) and, in the one pair with valid answers on both sides, by how the build fights. The other melee and ranged pairs lost too many cells to timeouts to compare. The answer for one cell is not always the same (the starter against the Lion got two different sets in three calls).

**Spending:** $0.062 on 2026-11-28, $0.085 for this run, and single test requests on 2026-12-06, 12-07 and 12-14 (about twenty, some $0.03): about **$0.18 of the $1.00 limit**.

## Failed and unavailable runs

Every harness trial of 2026-11-28 was valid (114 calls, no fallback, none over 3 s). Round 3 above had 30 timeouts in 72. The failures below were seen in use; they are not harness trials, so they have no rate.

| When | What happened | How it was found | Outcome for the player | What was done |
|---|---|---|---|---|
| 2026-12-01 to 2026-12-07 | **Unavailable.** The local server had been started without a valid credential and had kept running: every adaptive request answered `UsedFallback: true, FallbackReason: ServiceUnavailable`. It also predated a new item (`hunters_charm`) and rejected requests that named it | The student asked on 2026-12-07 whether the agent was working, because the fights felt easy; the server's `guardian_trace` lines showed it | Every fight in those days was the fallback Guardian, without notice | Signed in again (`gcloud auth login`), restarted the server, confirmed live answers |
| 2026-12-07 | **Timeout.** One request (the Book Keeper, gear score 4) passed the 3 s deadline | `guardian_trace` line with `fallback=Timeout` | That attempt used the fallback Guardian | None: one case; the deadline and the fallback worked as designed |
| 2026-12-07 | **Valid answer that breaks the prompt's advice.** In live requests after prompt 0.9.0 the model chose a crowd-control skill against a T1 challenger once, and has chosen two ring skills | Reading the proposed setups | A new player can meet a slow or a root | Accepted (Project Plan, D4): the choice is inside the engine's options, which is all the validator checks; the engine now swaps a ring out while she stands in its hole |
| Found 2026-12-14 | **Unavailable again.** The gcloud sign-in had expired (`gcloud auth print-access-token`: "Reauthentication failed"). A test request answered `UsedFallback: true, ServiceUnavailable, StatTier T2`, in 644 ms, 0 tokens | A test request made while checking the release; the student had lost a demo on a new account that day | The student's lost demo on a new account was most likely fought against the fallback at T2 with starter gear (Playtest Log, P2-2) | Sign in again before recording; the README now gives a one-request check before a session; T2 HP lowered; the fallback now takes the tier of the challenger's gear score |

**What this shows:** the fallback does what it is for (no fight failed to start, and none waited past the deadline), and the weak point of the release is availability of the credential on the one machine that runs the server, with nothing in the game to say so.

**Forced on purpose (deterministic, in CI):** `server/GuardianModule.Tests` forces a timeout, an out-of-range answer, a malformed answer, a wrong tool name, an HTTP error and a missing key, and checks that each ends in the fallback Guardian with its reason, with one call and no retry; `GuardianClientTests` (Core) forces a late and a missing reply on the client side.

## What these samples can and cannot show

- **Can:** that every answer the model gave was a valid setup inside the engine's options (156 of 156 answered calls across the rounds); that an answer, when it comes, costs about a tenth of a cent; that the setups differ by Guardian, by strength and, in one pair, by how the build fights; and that a call that does not come in time ends in the fallback (30 of 30).
- **Cannot, on latency:** the two days disagree (no call over 3 s in 114 on 2026-11-28; 30 in 72 on 2026-12-14), so the rate of timeouts in play is unknown.
- **Cannot:** that the chosen setup makes a better fight for a person. No external player has yet played adaptive and scripted modes side by side (Project Plan, task 10 not done). The trials run on one machine, one network, a few minutes each, so they say nothing about latency at other times or under load. The model is not deterministic: a cell seen once may answer differently next time.

## What the player loses with the scripted baseline (deterministic evidence)

Bot fights from the CI balance report (`BalanceSmokeTests.Report_BotFightsAcrossGuardiansTiersAndBuilds`), Columbia Lion, physical skills, steady strategy, a bot that reacts in 0.6 s and misses 30% of telegraphs:

| Build | T1 | T2 | **T3 (scripted baseline)** | T4 |
|---|---|---|---|---|
| Starter | **Win, 41% HP left** | Loss | **Loss** | Loss |
| Geared | Win, 69% | Win, 65% | **Win, 50%** | Win, 29% |

With the scripted baseline a new (starter) player meets T3, which this bot loses; the agent chose T1 for the starter build in every live trial, which it wins. The geared build still wins at the tier the agent gave it (T3). This is the gap the hypothesis targets (GDD 11); external playtests test it with people.
