# Initial Playtest Log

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
| Ratings | not asked as numbers; on winnable: "too hard for me" (about a 1 of 5, my reading) |
| What they said in the debrief | "Why won't the skill come out?" (during play). Afterwards: too hard for them; after watching the student play, that they could not beat it. |
| Interpretation (marked as mine) | *Interpretation:* the HUD did not show cooldowns or the reason a key did nothing, and nothing pointed out the green opening, so the rules behind Q, R, T, F were invisible to a new player. Difficulty: the student, now practiced, wins easily, while the new player struggled; the student decided the fight should be a little harder, with clearer hit feedback. |
| Change it led to | Commit `3c0fe8e`: a rejected key shows why (cooldown with seconds left, Ultimate only while green, out of range, MP) and flashes its slot; cooldowns drain on the slots; ready T/F/R slots glow; a pulsing "Press R" call while the Guardian is open; tips in the first 12 s of each fight; Guardian hits knock the player back (with a camera shake) and take control for 0.5 s, which also makes hits costlier. **Open question:** the student made the fight harder (knockback) for practiced players, while this new player already found it too hard (0 of 3, against the GDD 11 target of a first win within 5 attempts). The adaptive agent gave a starter build the lowest tier, so the gap is not the tier alone. Next: in session p2, check whether the new HUD feedback closes it, and whether new players need an easier floor (for example knockback scaled by tier) while practiced players keep the harder fight. |

