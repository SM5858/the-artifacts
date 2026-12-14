---
from: student
to: design
kind: origin
column: G4
date: 2026-12-14
---
## Why this agent
The Tech Lead's role file says "Do not change a rule or the player interface without a note from design that the student has routed", but there was no Design agent, so every balance change went from my spoken call straight to implementation, and conflicts with rules I had already decided were found late or by accident. Two dated instances, both before this agent's first commit:

1. **2026-12-07, commit [`90ce0f1`](https://github.com/columbia-university-ai-games/final-sm5858/commit/90ce0f1)** (Rings and the Verdigris Scholar). I asked for Deathly Wail to become a circle. The assistant first recommended changing only the shape, and only afterwards noticed that the skill's slow makes it crowd control, which the agent's prompt keeps out of a T1 fight, so the new circle could not have been brought against a new account. The slow was dropped as a second, unplanned change (the commit message records "the numbers and dropping the slow are proposed").
2. **2026-12-14, commit [`0716609`](https://github.com/columbia-university-ai-games/final-sm5858/commit/0716609)** (a short wait between skills; Guardians less tough). I asked for less Guardian HP for a new account. Lowering T1 from 5,500 to 4,200 broke a rule I decided on 2026-11-28 (the strongest general-item burst takes at most three quarters of a T1 Guardian's HP, GDD 6.6). It was found only because the guardrail test `FullMasterpieceStrengthSet_CannotTakeMoreThanHalfOfT1InOneHit` failed after the change, and the implementing agent then changed the cap itself to make the test pass, flagging it for me afterwards.

In both the same step was missing: nobody checked a balance change against the [DECIDED] rules before it was implemented, and the options were not put to me before one was chosen.

## Use
- `docs/gdd.md` (6.4 Guardian, 6.6 item economy and the burst cap) and `docs/combat-spec.md` (2 player rules, 4.1 tiers, 4.6 tuning ranges), with their [DECIDED] marks.
- The guardrail tests in `game/Assets/_Project/Core.Tests/Combat/` (`ItemBudgetTests`, `BalanceSmokeTests`).
- `docs/playtest-log.md` for what players did.

## Produce
For each balance or rule change I call: a note to tech listing the [DECIDED] rules and guardrail tests it touches, whether each still holds, and options with costs where one does not. First task: review the 2026-12-14 change (commit `0716609`) after the fact and say what should stand.

## Accepted when
- The note names each touched rule by document section and each guardrail test by name.
- Where a rule breaks, at least two options with their costs are given and none is chosen for me.
- Proposed numbers are marked as proposed with their evidence.
- No file under `game/` or `server/` is edited by this agent.

## Evidence
- The two commits above; the Tech Lead role file's rule quoted above (`agent-team/roles/tech.md`).
- `python -m team validate` before this note: "floor: 2 agents and 0 origin notes; G4 needs 3 and 1".

## Student decision
Add the Design Lead (decided 2026-12-14). Chain for G4: Design Lead reviews the 2026-12-14 balance change, Tech Lead acts on what I accept, QA verifies.
