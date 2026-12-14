# Update Playtest Log

**Status: Final (G4, 2026-12-14).** Two distinct external players across G2 to G4: p1 (2026-11-28) and p2 (2026-12-07). **p2 was held three days before the course's Alpha date (December 10), so it is the test of the revised encounter and not a release playtest in the brief's sense (after Alpha, before the recording); no session has been held on the Gold build.** Fewer than the three sessions planned (Project Plan, fallback F3); nothing here supports a claim about players in general.

## Changes since G2/G3

- **The revised encounter:** p1 (below) pressed keys that did nothing and could not tell why. That led to the feedback HUD (`3c0fe8e`) and then to a **training fight** before the first Guardian (2026-12-03; one training with the blade and the staff since 2026-12-07, commits `cf1082f`, `6bd4ee3`). The training is the encounter p2 was tested on.
- **Session p2** and its triage are at the end of this file. One problem from it is fixed and verified by a test; its other observations are triaged with their owners. It is triaged as a release playtest would be, against the build it was played on.
- The thresholds of the G2 test question (median attempts to first win, ratings) were **not measured**: neither session reached a win on a Guardian with ratings asked.

Each session records the test question, consent, what the player did (before any explanation of why), the build and configuration version, and what changed because of it. Observations are written as what the player did; interpretations are marked as such.

## Test question (G2)

**Can a new player, starting with the starter build, beat the Columbia Lion within a few attempts, and does the win feel earned?** (GDD Section 11. Thresholds: median attempts to first win ≤ 5 in adaptive mode; fairness and "I earned this" ≥ 4/5.)

Secondary, watched but not asked: does the player read the telegraphs and move out of them without being told; do they find the dash-in melee and Double Strike; do they use the artifact skill bar.

## Protocol (about 20 minutes)

1. **Consent** (read aloud, answer recorded below): "This is a test of a student game prototype for a Columbia course, not a test of you. I will watch you play and take notes on what you do. The game logs your fights (attempts, wins, losses, and times) under a random session id, with no name or personal data. You can stop at any time. A short excerpt of your play may appear in a course recording without your face or name, only if you agree. Do you agree to play and to the logging? Do you agree to appear in the recording?"
2. **Briefing, the only instructions given:** "Visit the Columbia Lion statue (press Simulate visit), open its dungeon, and beat the Guardian. The controls are on screen." No hints about telegraphs, dash-in, or skills.
3. **Play:** adaptive mode (live agent), starter build (a new account), up to 6 attempts or 15 minutes. Then, if time allows, 2 attempts in scripted mode on the same Guardian (counterbalanced in later sessions).
4. **Observe silently.** Write down what they do, when, and what they say, with the attempt number. Do not explain; if they are stuck for more than a minute, note it, then answer only the direct question asked.
5. **Ratings (1–5), asked after the last attempt:** Was the fight fair? Did you feel you could win? Did the win (or reward) feel earned? (Geared builds only:) Did your gear feel worth it?
6. **Debrief, after the ratings:** what was confusing, what they would try next, then explain the design and record their reaction separately.

## Session record template

| Field | Entry |
|---|---|
| Session id | (random, for example `p1-a91f`) |
| Date and place | |
| Player | external (not in the course); prior experience with action RPGs: none / some / a lot |
| Consent to play and logging | yes / no |
| Consent to appear in the recording | yes / no |
| Build | commit `______` on `main`, scene CombatSandbox (account loop), Unity Editor Play mode |
| Configuration | Guardian mode adaptive (model `______`, prompt version from `agents/guardian/manifest.json`), then scripted |
| Attempts | per attempt: mode, Guardian setup chosen (tier, skills, strategy), outcome, time, HP left |
| What they did (observed, before any explanation) | |
| Ratings | fair __ / winnable __ / earned __ / gear worth it __ |
| What they said in the debrief | |
| Interpretation (marked as mine) | |
| Change it led to, or the open question it left | (with commit or issue link) |

## Sessions

### Session p1 (first external playtest)

| Field | Entry |
|---|---|
| Session id | `p1-room` |
| Date and place | Saturday, November 28, 2026, afternoon; the student's residence |
| Player | external: the student's roommate (not in the course); prior experience with action RPGs: none (rarely plays RPGs) |
| Consent to play and logging | yes |
| Consent to appear in the recording | **no**: none of this session's play appears in the course recording |
| Build | `main` at about `b04ce99` (Ultimate Slash, Evade, crowd control, Fire/Lightning rework), scene CombatSandbox, Unity Editor Play mode |
| Configuration | Guardian agent prompt 0.3.0, model `gemini-3.5-flash-lite` (local server); adaptive mode, the Book Keeper |
| Attempts | 3, adaptive, Book Keeper: 3 losses, no win (setups and HP left not recorded) |
| What they did (observed, before any explanation) | Pressed Q repeatedly; did not know skills have cooldowns and asked "why won't the skill come out?" Tried Ultimate Slash and said it kept not working; did not know how to use it (it works only while the Guardian glows green). After it was explained, still did not use it at once because they were busy dodging. Rarely used T (Lightning) or F (Fire Bolt). Found the fight hard. After watching the student win, said they could not win it themselves. |
| Ratings | not asked as numbers; on winnable: "too hard for me" |
| What they said in the debrief | "Why won't the skill come out?" (during play). Afterwards: too hard for them; after watching the student play, that they could not beat it. |
| Interpretation (marked as mine) | *Interpretation:* the HUD did not show cooldowns or the reason a key did nothing, and nothing pointed out the green opening, so the rules behind Q, R, T, F were invisible to a new player. Difficulty: the student, now practiced, wins easily, while the new player struggled; the student decided the fight should be a little harder, with clearer hit feedback. |
| Change it led to | Commit `3c0fe8e`: a rejected key shows why (cooldown with seconds left, Ultimate only while green, out of range, MP) and flashes its slot; cooldowns drain on the slots; ready T/F/R slots glow; a pulsing "Press R" call while the Guardian is open; tips in the first 12 s of each fight; Guardian hits knock the player back (with a camera shake) and take control for 0.5 s, which also makes hits costlier. **Open question:** the student made the fight harder (knockback) for practiced players, while this new player already found it too hard (0 of 3, against the GDD 11 target of a first win within 5 attempts). The adaptive agent gave a starter build the lowest tier, so the gap is not the tier alone. Next: in session p2, check whether the new HUD feedback closes it, and whether new players need an easier floor (for example knockback scaled by tier) while practiced players keep the harder fight. |

### Session p2 (the revised encounter: the training)

As the student reported it on 2026-12-14, a week after the session, from memory; no notes were taken during it.

| Field | Entry |
|---|---|
| Session id | `p2-class` |
| Date and place | Monday, December 7, 2026, about 7:30 p.m.; in class |
| Player | external to this project: a student in the course, who had not played the game; prior experience with action RPGs: not asked |
| Consent to play and logging | Played as part of the class's playtest; consent to logging was not asked, so it is treated as **not given**: nothing from this session is used but what the student saw and heard |
| Consent to appear in the recording | **no** (not asked, treated as not given): none of this session appears in the course recording |
| Build | branch `final` at `74d16b0` (the build of 2026-12-07), Unity Editor Play mode, a new account |
| Configuration | Guardian agent prompt 0.9.0, model `gemini-3.5-flash-lite` through the local server; the training fight (the Lion's Echo) is scripted and makes no model call |
| What they did (observed, before any explanation) | Played the training. **Read each skill's description in full every time one was shown**, before pressing anything, so the training took a long time (the time was not measured). In the staff's part, in the lesson that asks for a Fire Bolt from more than 8 m, they had trouble landing it. They said the stretch after one skill in which no other can be used bothered them. |
| Ratings | not asked |
| What they said | That the time between one skill and the next in which nothing can be used was annoying. |
| Interpretation (marked as mine) | *Interpretation:* I had expected players to skip the descriptions and press the buttons to see; this player read all of them, so the length of each text is part of how long the training takes. For plain skills such as Double Strike and Lunge the description could be much shorter. Separately: the 1 s global cooldown was set for a melee kit whose skills each take about that long; with a caster's set the skills are instant and the wait reads as the game ignoring a key. The student's reading of the Fire Bolt lesson: being able to Evade away and cast at once would make it easier (Evade was already off the wait, so the refusal would come from another skill used within the second before the cast). |

**The student's own demo, same day (not an external session):** on a new account the student fought a Guardian to show the class and lost, dodging most skills. *Interpretation, from what was found on 2026-12-14:* the fight was most likely the fallback Guardian at T2 (my reading: the server's sign-in was found expired on 2026-12-14, and when it expired is not known; with the agent it would have been T1 at 5,500 HP).

#### Triage of session p2

Severity by consequence: **blocker** (cannot finish), **major** (the intended experience is lost for many players), **minor** (friction, the experience survives), **cosmetic**.

| # | Problem | Consequence | Severity | Build | Reproduction | Owner | Change | Verification |
|---|---|---|---|---|---|---|---|---|
| P2-1 | A skill pressed within 1 s of another does nothing | A new player cannot chain Evade, then a spell; lessons that need two skills close together stall | **Major** | `74d16b0` | New account, training, staff part: press Frost Field, then Fire Bolt within a second: "Wait a moment: 1 s between skills" | Design Lead (rule), Tech Lead (code) | `0716609`: the wait is 0.25 s; a skill still waits for a dash or for Ultimate Slash's blows | **Verified by test** `ASpell_FollowsAnother_AQuarterSecondLater_AndRightAfterEvade` (CI). **Not yet replayed by an external player** |
| P2-2 | With the agent unavailable a new account met a T2 Guardian with starter gear, and nothing said so | The first real fight is harder than designed and reads as "the Guardian is too tough"; the agent's part is silently missing | **Major** | `74d16b0` | Stop `tools/LiveEval serve` (or let the sign-in expire), new account, fight any Guardian: the request answers `UsedFallback: true, ServiceUnavailable`, tier T2 | Tech Lead | `0716609`: T2 has 5,600 HP where it had 6,400 (and T1 4,200 where it had 5,500). Then, the same day: **the fallback takes the tier of the challenger's gear score**, so a new account meets T1 with or without the agent. The missing notice of the fallback is **accepted** (Project Plan, D2); the README gives a check before a session | **Verified by test** `WithoutTheAgent_AGuardianIsFoughtAtTheTierOfHerGearScore_WithTheFirstSkillsOfItsPool` (CI); **not replayed** |
| P2-4 | The training's skill descriptions are long, and a player who reads them all takes a long time to finish it | The first minutes of the game are reading | Minor | `74d16b0` | New account, training: read every lesson's text before acting | Design Lead | **Open, not changed for Gold:** shorten the descriptions of plain skills (Double Strike, Lunge); the student's idea from this session | None yet |
| P2-3 | Landing Fire Bolt from beyond 8 m in the training is hard for a new player | The lesson takes several tries | Minor | `74d16b0` | Training, staff part, the lesson on fighting from afar | Design Lead | P2-1's fix lets Evade lead straight into the cast; the lesson itself is unchanged | Not replayed; watch in the next session |

