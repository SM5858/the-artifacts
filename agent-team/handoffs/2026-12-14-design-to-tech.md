---
from: design
to: tech
column: G4
date: 2026-12-14
---
## Use

Review, after the fact, of commit `0716609` (global cooldown 1.0 s to 0.25 s with a "busy" rule; T1 HP 5,500 to 4,200; T2 HP 6,400 to 5,600; `ItemBudget.MaxBurstShareOfLowestTier` 0.75 to 1.0). Read against `docs/gdd.md` 6.3, 6.4, 6.6, 8, 11, `docs/combat-spec.md` 1, 2, 3.2, 3.3, 4.1, 4.3, 4.6, 4.7, `agents/guardian/system_prompt.md`, the PC text in `game/Assets/_Project/PC`, and the tests in `game/Assets/_Project/Core.Tests/Combat/`.

**What players did (from `docs/playtest-log.md`, session p2 and the demo, as the student reported them):**
- p2, a classmate on a new account, in the training: had trouble landing Fire Bolt from beyond 8 m, and said the time after one skill in which no other can be used was annoying.
- The student's demo on a new account: lost, dodging most skills. Found afterwards: the agent was unavailable, so the fight was the fallback Guardian at **T2** against starter gear.
- p1 (2026-11-28) is the only recorded T1 fight by a new player: 0 wins in 3, on a build many changes old.

**My reading (interpretation):** the demo is evidence about T2 with starter gear, not about T1. No T1 fight was observed on 2026-12-07 or 2026-12-14. The T1 number (4,200) therefore rests on p1 and on the bot only, and T1 is the change that breaks the burst cap.

**Rules and guardrails the change touches:**

| Rule or guardrail | Holds? | Note |
|---|---|---|
| GDD 6.6 burst cap [DECIDED 2026-11-28]: Ultimate Slash, all 12 hits critical, with eight top Masterpieces in Strength, takes at most three quarters of T1 HP | **Broken** | 12 x 1.5 x 224 = 4,032. Against 4,200 that is 96%; three quarters is 3,150. The rule needs T1 HP of 5,376 or more. The constant was moved to 1.0 so the test passes. Student's decision, see Produce A. |
| `ItemBudgetTests.FullMasterpieceStrengthSet_CannotTakeMoreThanHalfOfT1InOneHit` | Passes only with the constant at 1.0 | Its name says "half" and its comment says "critical Overpower"; both were stale before this commit (the cap left half on 2026-11-28). |
| `ItemBudgetTests.Meteor_WithTheBestGeneralItems_StaysUnderTheSameBurstCap` | Holds at 0.75 too | 400 + 12 x 224 = 3,088, 73.5% of 4,200. Headroom 62 HP. |
| GDD 6.6 "artifacts may exceed this cap" [DECIDED 2026-11-19] | Holds | Its text still says "past half". |
| GDD 6.6 monthly rule [DECIDED 2026-11-25], `ALightPlayerWhoTravelsOnce_BeatsAHeavyPlayer_InAFight` (T4, bot) | Holds, margin smaller | Before: heavy 1 win of 15, traveler 6; time 11,441 s against 8,616 s. After: heavy 4, traveler 6; 9,773 s against 8,614 s. T4 HP did not change, so this is the short wait. Bot, direction only. |
| Combat Spec 2 global cooldown [DECIDED 2026-12-14] | Holds in code, text is wrong in one place | The text says two buttons pressed together "are taken in turn". The code does not queue: `CombatSandbox` keeps one pending ability a step and a press inside the wait is refused ("gcd"). The second press is dropped, not taken next. |
| Combat Spec 2 dash-in [DECIDED 2026-11-23]: "the GCD starts when the dash starts", so nothing else is used on the way | Holds, by the new "busy" rule | A dash can last up to 0.6 s, longer than 0.25 s. The text gives the old reason. New and not written down: an auto-attack dash-in now also refuses her skills as "busy" (read from `BlockReason` and `PlayerAutoAttack`; before, a skill could be used during it). |
| Combat Spec 3.2 item skills off the GCD [DECIDED 2026-11-19], "so a defensive one can be used in reaction to a tell" | Holds | `ArtifactSkillBlockReason` does not check "busy" either, so an item's skill (Mana Bolt) can be used during Ultimate Slash or a dash while her own cannot. Not written in the spec. |
| Combat Spec 3.2 Evade off the GCD [DECIDED 2026-11-28]; Repel on it [DECIDED 2026-12-07] | Hold | `Evade_DashesInTheMoveDirection_OffTheGcd` passes. |
| Combat Spec 2 opening [DECIDED 2026-11-19]: +50 points of crit while the Guardian recovers (1.0 to 2.0 s) | Holds; stronger in a person's hands | With a 1 s wait one or two skills fit in an opening; with 0.25 s up to four do. The bot does not chain, so no test shows this. Interpretation, not observed. |
| Combat Spec 3.2 "melee and magic are not mirrors" [DECIDED 2026-12-06], `CasterBotTests` | Holds (bot) | Caster over fighter in damage a second: starter T1 1.27 before, 1.28 after (151 against 118); artifacts T2 1.48 before, 1.50 after (270 against 180). The tables in 3.2 and 3.3 are now out of date. |
| Combat Spec 3.2 Momentum [DECIDED 2026-12-06] | Holds | Fighter (Momentum) bot: 117 to 118 at T1 starter, 176 to 180 at T2 with artifacts. |
| p1's change (`3c0fe8e`): a refused key shows why | **No longer holds for two reasons** | "gcd" lost its notice (fine at 0.25 s). "busy" never had one: a key pressed during Ultimate Slash (about 1.1 s), Lunge's leap (0.75 s) or a dash flashes red and says nothing. |
| Combat Spec 4.1 tiers [DECIDED 2026-11-19]: HP rises with the tier | Holds | 4,200 / 5,600 / 7,500 / 8,700 / 9,800. Steps: +33%, +34%, +16%, +13% (before: +16%, +17%, +16%, +13%). |
| Combat Spec 4.6 tuning ranges [DECIDED 2026-11-30]: gear score 0 to 2 is T1, 3 to 5 is T2, 6 and over is T3 | Holds; the steps are larger | Crossing gear score 6 now adds 1,900 HP (was 1,100), with a fifth skill, shorter tells and more Def. Crossing 3 adds 1,400 (was 900). Risk to "gear felt worth it" (GDD 8, 11): one more artifact can make the fight clearly harder. Interpretation; not played. |
| Combat Spec 4.6 easing [DECIDED 2026-11-20]: one tier down | Holds; the step is larger | Same numbers as above, in the player's favour. |
| Combat Spec 4.6 fallback Guardian [DECIDED 2026-12-06]: T2 for every challenger | Holds | This is the fight the demo lost. Bot at T2 with starter gear: fighter 1 of 5 before, 0 of 5 after; caster 4, 2, 1 of 5 before and 5, 4, 2 after (aim 100, 70, 50%). |
| Combat Spec 1 and GDD 6.3 fight length 90 to 120 s [DECIDED 2026-11-16] | Not met before, further off now | Bot T1 fights end in 30 to 50 s (38 to 64 s before). The closing rift (60 s) and phase two were set for longer fights. |
| `BalanceSmokeTests` (`Starter_BeatsT1`, `Geared_BeatsT5`, `Geared_IsFasterThanStarter_OnTheSameGuardian`) | Pass | |
| `CombatRulesTests` (`GlobalCooldown_BlocksTheNextSkillForAMoment`, `ASpell_FollowsAnother_AQuarterSecondLater_AndRightAfterEvade`, `ASkill_WaitsForUltimateSlashToEnd`), `MagicRulesTests`, `ArenaRulesTests` | Pass | They use the constant, not 1.0. |
| `agents/guardian/system_prompt.md` | No change needed | It names no HP and no wait between skills. The server holds neither number. |

## Produce

**A. Waiting on the student: the burst cap (GDD 6.6). Do not act on A until one is chosen.**

1. **Keep the rule at three quarters; raise T1 HP to 5,376 or more** (proposed 5,400, the lowest round number that keeps the rule; no playtest behind it). Cost: gives back almost all of the student's cut for a new account; bot starter fighter at T1 goes back toward 2 wins of 5 from 3; T1 (5,400) and T2 (5,600) would then differ by 200 HP unless T2 moves too.
2. **Change the rule to "at most all of T1 HP"** (what the commit did). Cost: 168 HP of headroom, so any later rise in the Strength budget or in Ultimate Slash, or any further cut in T1, breaks it again; a player with the best general items always meets T1 (general items add no gear score), and one Ultimate Slash then leaves a T1 Guardian at 4%, which a Double Strike ends, so that fight is one opening; it is the cap's third value in a month (half, three quarters, all).
3. **Keep the rule and T1 at 4,200; lower the general ceiling** so the burst is 3,150 or less: Strength 175, a Masterpiece of at most 16 points (now 20 to 23), or Ultimate Slash at 0.78 x Strength a hit (now 1.0). Cost: breaks the grade table [DECIDED 2026-11-19] (Superior is 15) and the monthly rule's numbers, or weakens the ultimate the student asked to be stronger on 2026-11-28; not work for today.

**My recommendation (the student decides):** option 2 for the Gold build, written as its own dated rule, with a line under GDD 13 to set the cap again when general grades above Standard are built. Reasons: no Fine, Superior or Masterpiece item exists in this build (`ItemBudgetTests` asserts the starter items are Standard and no artifact is general), so no fight a player can reach today changes; option 1 removes help for a new account that p1 and the bot both point toward. Weak point of this recommendation: T1 at 4,200 has no observed T1 fight behind it.

**B. Waiting on the student: the fight the demo lost (fallback, T2, starter gear).** Not a broken rule; the T2 cut may not be enough (bot fighter 0 of 5).
1. Leave it: T2 at 5,600, fallback at T2. Cost: a new account with the agent down may still lose as in the demo.
2. The fallback uses the tier of the challenger's gear score (T1 for 0 to 2). Cost: changes the decision of 2026-12-06 ("T1 was not chosen so that a fight without the agent is not too easy"); one line in `PrototypeContent.FallbackSetupFor`, one test, not played by hand.
3. Lower T2 further. Cost: no number has evidence; also eases gear score 3 to 5 with the agent up.

**My recommendation:** option 1 today, and the README check before a session that the project plan already accepts (D2). Option 2 is the better rule but it is a rule change on the day of the Gold candidate.

**C. Tech Lead, today, needing no decision (text and tests only; no rule changes):**

1. `docs/combat-spec.md` 4.1, `docs/gdd.md` 6.6 and the comment over `PrototypeContent.Tiers`: say what was observed. The demo was the fallback Guardian at T2 with starter gear and the agent unavailable; T1's 4,200 rests on p1 (2026-11-28) and the bot, and is proposed.
2. `docs/combat-spec.md` 2, global cooldown: replace "two buttons pressed together are taken in turn" with what the code does (the second press inside 0.25 s is refused, not held). Add: an item's skill is held neither by the wait nor by "busy"; an auto-attack dash-in also makes her skills "busy".
3. `docs/combat-spec.md` 2, dash-in: other skills are kept out during the dash by the "busy" rule, since the dash can outlast the 0.25 s wait.
4. `docs/combat-spec.md` 3.2 and 3.3: add a line dated 2026-12-14 with the bot's numbers after the change (damage a second; starter T1: fighter 118, caster 151 / 111 / 94; artifacts T2: fighter 180, caster 270 / 214 / 175; bot, not a playtest), or mark the two tables as measured with the 1 s wait and the old HP.
5. `docs/combat-spec.md` 4.6: the table still gives Steady for T1 and T2 and the fallback paragraph says Steady. 4.3 and 4.4 say Steady was removed on 2026-12-07 and the fallback is Reactive. Make 4.6 agree. (Older than this commit; found in this review.)
6. `docs/combat-spec.md` 4.7: add to the "outdated" note that T1 and T2 HP changed on 2026-12-14.
7. `docs/combat-spec.md` 1 and `docs/gdd.md` 6.3: beside "90 to 120 s", note that bot fights at T1 now end in 30 to 50 s and that the target is the student's to restate. Do not change the target.
8. `docs/combat-spec.md` 7: remove "Whether Guard should be usable during the GCD" (Guard has had no key since 2026-11-28).
9. `docs/playtest-log.md`: the p2 entry and the demo are in the working tree, not committed, with fields marked "to confirm". Leave those fields for the student; commit the entry when the student has filled them.

**D. Tech Lead, after the student's answer to A:**

10. `docs/gdd.md` 6.6: one statement of the cap (now the bold sentence says three quarters and the next says all), and "past half" corrected to the cap in force. `docs/combat-spec.md` 4.1 and the comment on `MaxBurstShareOfLowestTier`: remove "to be confirmed" and give the decision's date.
11. Rename `FullMasterpieceStrengthSet_CannotTakeMoreThanHalfOfT1InOneHit` to name the cap in force, and correct its comment (Ultimate Slash, twelve critical hits). A test edit: Tech Lead or QA as the team's rule has it.
12. If option 1 or 3: set the constant back to 0.75 and change only the number the student names.

**E. For the student to accept or refuse (player-facing text, proposed):**

13. A notice for a key refused as "busy" in `CombatSandbox.ExplainRejection`. Proposed text: "Wait: she is still striking". Evidence: p1 asked "why won't the skill come out?", and the fix then was that every refused key says why. Cost if refused: none in play; a silent red flash during Ultimate Slash, Lunge and a dash.

## Accepted when

- The student has written a choice for A (and for B and E) under Student decision, and nothing in A, B or E was changed before that.
- GDD 6.6, Combat Spec 4.1 and `Content.cs` state the same cap, with its date, and no "to be confirmed" is left.
- Combat Spec 2, 3.2, 3.3, 4.6 and 4.7 say what the code does today (items 2 to 6), and each bot number is marked as a bot's.
- The reason given for the T1 and T2 numbers matches `docs/playtest-log.md` (the demo was T2, fallback).
- `timeout 115 ~/.dotnet/dotnet test tools/CoreTests` passes, and the burst test's name states the cap in force.
- No number other than one the student named has changed. QA replays a new account at T1 and at the fallback T2 and records both in the playtest log.

## Evidence

- `git show 0716609`; the files and sections named under Use.
- `dotnet test tools/CoreTests` on `final` (236 passed) and on a copy of the parent commit (234 passed), same seeds; the bot figures above are from the `MAGIC|` and `REPORT|` lines and the `wins heavy` line of those two runs. The bot plays far worse than a person: direction only. The commit message says 253 tests; I counted 236 and could not account for the difference.
- Read from code, not run: no queue of a refused press (`CombatSandbox.cs` near line 691); "busy" during an auto-attack dash-in (`CombatSim.BlockReason`, `PlayerAutoAttack`); no notice for "busy" (`ExplainRejection`).
- Arithmetic: 40 + 8 x 23 = 224 Strength; 12 x 1.0 x 1.5 x 224 = 4,032; 4,032 / 0.75 = 5,376; Meteor 400 + 12 x 224 = 3,088; Double Strike 2 x 1.9 x 224 x 1.5 = 1,277.
- Not verified: anything in play. Nobody has played T1 at 4,200, T2 at 5,600 or the 0.25 s wait by hand; that more skills in an opening raise a person's burst, and that the larger steps at gear score 3 and 6 are felt, are my interpretations. The playtest log's p2 entry is uncommitted and partly "to confirm"; I used it as the student's report.
- Every number marked proposed here: T1 5,400 (arithmetic only), Masterpiece 16 and Ultimate Slash 0.78 (arithmetic only), the notice text (none). T1 4,200 and T2 5,600 are the commit's proposals: T2 has the demo behind it, T1 has no observed fight since p1.

## Student decision
Decided 2026-12-14, asked item by item:
- **A (burst cap): option 2.** The rule becomes "at most all of a T1 Guardian's HP" for the Gold build, T1 stays at 4,200, and the cap is to be set again when general grades above Standard are built (GDD 13).
- **B (fallback): option 1.** Left as it is: T2 for every challenger at 5,600 HP, with the check before a session.
- **E (notice for "busy"): accepted,** with the proposed text.
- **C and D** need no decision of mine and go ahead; item 9 stays with me (the p2 fields).
- **Changed later the same day, B: option 2.** After rereading the G2/G3 reviewer's comment (the fallback should adapt to a weaker player) and seeing 30 of 72 calls fall back in live evaluation round 3, I took option 2: the fallback uses the tier of the challenger's gear score. I also asked for a line at the start of a fight that names the agent's plan (a classmate's comment at G2/G3). Both are in the commit that follows `44adbb0`.
