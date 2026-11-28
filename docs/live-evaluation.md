# Guardian agent: live evaluation and evidence

Game agent position: **in the game.** One model call before each attempt picks the Guardian's stat tier, skills, and strategy from the options the engine allows for this challenger (Combat Spec 4.6); the engine validates the answer and uses the scripted default on any failure.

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

## What the player loses with the scripted baseline (deterministic evidence)

Bot fights from the CI balance report (`BalanceSmokeTests.Report_BotFightsAcrossGuardiansTiersAndBuilds`), Columbia Lion, physical skills, steady strategy, a bot that reacts in 0.6 s and misses 30% of telegraphs:

| Build | T1 | T2 | **T3 (scripted baseline)** | T4 |
|---|---|---|---|---|
| Starter | **Win, 41% HP left** | Loss | **Loss** | Loss |
| Geared | Win, 69% | Win, 65% | **Win, 50%** | Win, 29% |

With the scripted baseline a new (starter) player meets T3, which this bot loses; the agent chose T1 for the starter build in every live trial, which it wins. The geared build still wins at the tier the agent gave it (T3). This is the gap the hypothesis targets (GDD 11); external playtests test it with people.
