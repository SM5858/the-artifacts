# Final Playtest Log

**Status: Final (G5, 2026-12-18).** The release is the build tagged `gold` (`34da271`); nothing in the game has changed since G4. This file holds every session from G2 to G5 and, new for G5: the hypotheses and what became of them, the feedback on my Gold recording at the showcase, three sessions on the Gold build, the classmates' Gold builds I played, and recommendations for what to test next.

Five external players have played the game: p1 (2026-11-28) and p2 (2026-12-07) before Gold, and **three on the Gold build (p3, p4, p5)**, recorded below as I reported them afterwards from memory. The showcase feedback is from three classmates who **watched the recording**; it is recorded as what viewers said, not as play. Five players is a handful; nothing here supports a claim about players in general.

## Changes since G4

- **Title and status:** this is the Final Playtest Log; the Update Playtest Log of G4 is the same file at the tag `gold`.
- **Hypotheses** (below) are set against what the sessions showed.
- **Three sessions on the Gold build** (p3, p4, p5) are recorded and triaged below: the release playtest that was missing at G4 (accepted defect D10). They were held on 2026-12-15 and 2026-12-17 with three people outside the course, and were not run to the protocol: no notes were taken during them, ratings were not asked, and attempts were not counted. **No change was made to the release because of them** (the `gold` tag is kept); each finding has a recommendation.
- **Showcase feedback** on the Gold recording (three classmates, 2026-12-17) is recorded and triaged at the end of this file. **No change was made to the release because of it:** the `gold` tag is kept where G4 left it, and none of the three points is a defect that calls for a corrective release. Each has a recommendation.
- **Future recommendations** close the file.

## Hypotheses and what became of them

| # | Hypothesis | Set | How it was to be tested | What the sessions showed | Standing |
|---|---|---|---|---|---|
| H1 | A new player with the starter build beats the first Guardian within a few attempts (median 5 or fewer, adaptive mode), and the win feels earned (4 of 5 or more) | G2, GDD Section 11 | Sessions to the protocol below, ratings asked | p1: three attempts on the Book Keeper, three losses, "too hard for me". p2 played the training only. On the Gold build: p4 won and said a Guardian can be beaten once you get the feel of it; p5, who plays only small puzzle games, found the fights hard and did win one. Attempts were not counted and ratings not asked | **Partly supported, not measured:** two of three players on the Gold build got to a win; whether within five attempts, and whether it felt earned, is not known. p4 said the wins lack a payoff (G3 below) |
| H2 | A new player reads the red areas and moves out of them without being told | G2 (secondary) | Watched, not asked | p1 dodged, and was "busy dodging" to the point of not using skills; did not find Ultimate Slash's opening. p5 left the red areas only with Evade, never by walking out | **Partly supported** for the red areas (they are read; one player answers them with one key only); **not** for the green opening (see S1 below, where a viewer says the same of the recording) |
| H3 | A training fight before the first Guardian teaches the keys and the opening | 2026-12-03, after p1 | A new player plays the training | p2 finished lessons by reading every description in full; the Fire Bolt lesson took several tries. p5 needed my help in the training and did not land the Fire Bolt from beyond 8 m in ten tries | **Not supported for a player new to action games:** the training's ranged lesson stopped p5 until I helped (G6 below). For players who know the genre it is followed |
| H4 | The same Guardian, with the agent choosing against the build, makes a fight that players can tell from a scripted one | G2 (the scripted against adaptive comparison) | Two modes on one Guardian, counterbalanced | **Never tested with a player.** Viewers of the recording could not tell adaptation from weapon strength (S1, S3 below) | **Open.** The live evaluation shows the setups differ; no evidence that a player feels it |
| H5 | A wait of 0.25 s between skills lets a new player chain two skills | 2026-12-14, after p2 | Replay the training's staff part | Checked by a test in CI. None of p3 to p5 was reported to complain of the wait between skills, which p2 had; I did not watch for it | **No contrary evidence; not tested on purpose** |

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

## Sessions on the Gold build (p3, p4, p5)

As I reported them on 2026-12-18, from memory; no notes were taken during the sessions. What is not known is said to be not known.

| Field | Entry (all three) |
|---|---|
| Build | The Gold build: tag `gold`, `34da271`, Unity Editor Play mode on my machine |
| Configuration | Guardian agent prompt 0.9.0, model `gemini-3.5-flash-lite` through the local server. The server was running during all three sessions. Whether each single call answered within its deadline was not checked afterwards, so one fight or another may have fallen back (the same tier either way since 2026-12-14) |
| Date and place | p3 and p4 on Tuesday, December 15, 2026; p5 on Thursday, December 17, 2026. Place not recorded |
| Players | External: people I know who are not in the course and had not played the game |
| Consent | **To play and to being recorded here: yes, all three. To being named: no**, so each is a session id and a line about what they play. Appearing in a recording was not asked and none of these sessions is in one. The protocol's consent script was not read word for word |
| Protocol | Not followed: I helped when a player was stuck, attempts were not counted, and ratings were not asked |

**What each player did and said (before any reading of it):**

| Session | Player | What they did | What they said |
|---|---|---|---|
| `p3` | Plays a competitive action game at a high rank; understands games quickly | Tried the ranged setup, then played with the melee setup only | That ranged was too hard: with a ranged setup the distance has to be opened, and the Guardian closes it too fast. That the distance is hard to feel from the animation |
| `p4` | Likes RPGs; seven years of an online RPG | Fought Guardians and won | That once you get the feel of a fight, winning is possible (they won), but there is no rush to it: using a big skill, or landing one strong hit, does not give enough of a thrill. That the difference between the many small skills and the one big one should be much clearer |
| `p5` | Plays only simple mini-games and puzzle games | Needed my help in the training. In the lesson that asks for a Fire Bolt from beyond 8 m, tried ten times without landing it, waiting for the cooldown each time, until I helped. Then played mostly melee. Avoided the Guardian's skills only with Evade, not by walking out of them. Found the fight with a Guardian hard, and won one. After the win did not put on the artifact, and went on without it | (nothing recorded beyond what they did) |

**Seen in all three:** they preferred melee; they did not use the basic attack in a Guardian's fight; they said the ranged setup was too hard; they said their character's damage felt weak, which was a little frustrating.

#### Triage of the Gold build sessions

Severity as for p2. Interpretations are mine. No change was made to the release; "Recommended" is what I would do next.

| # | Problem | From | Consequence | Severity | My reading of the cause | Recommended | Verification |
|---|---|---|---|---|---|---|---|
| G1 | The ranged setup is too hard: the Guardian closes the distance too fast | p3, p5, and said by all three | One of the two ways to play is dropped by every player; the choice between them that the game is built on (2026-12-06) is not a choice | **Major** | *Interpretation:* a caster needs room for aimed spells, and the Guardian's chase speed and its dash skills were set when the game was melee only. Frost Field and Repel exist to make room, but a new player does not reach for them. The viewer's comment S1 of the showcase points the same way | Slow the Guardian's approach against a ranged build or give the caster's basic kit a slow; then retest with a player who has only the ranged setup | None |
| G2 | Distance is hard to judge from the animation | p3 | Ranged spells are aimed and spaced by guesswork | Minor | *Interpretation:* the camera is high and the floor has no measure; the range of a spell is shown only while its button is held | A range ring under her while a ranged weapon is held | None |
| G3 | A big skill does not feel big | p4 | A win is possible but flat; the reward of landing an ultimate is missing | **Major** for the intended experience (the pleasure of mastering an opponent) | *Interpretation:* on 2026-12-14 I raised the basic skills by 30% and left the ultimates as they were (`39adefc`), which narrowed the gap between small and big; the damage numbers grew for every hit; and the hit itself has little that sets it apart (a short shake, the same sounds) | Widen the gap again (ultimates up, or basics back), and give an ultimate's hit its own moment: a pause on impact, a larger number, a sound of its own | None |
| G4 | Her damage feels weak | all three | Fights feel long and a little frustrating | Minor to major | *Interpretation:* partly G3, and partly G5: without the basic attack between skills a large share of her damage is missing, so the fight is slower than the numbers intend | See G5 first, then measure a fight's length with a player | None |
| G5 | Nobody used the basic attack in a Guardian's fight | all three | Damage and, with Mana Vamp, mana are lost; fights run long | **Major** | *Interpretation:* the basic attack is a toggle on A that walks her into reach; nothing after the training reminds a player of it, and with skills on six keys it is easy to forget. I did not ask them why | Have the basic attack on by default in a fight, and say so once | None |
| G6 | The training's lesson "Fire Bolt from beyond 8 m" cannot be passed by a player new to action games | p5 (and p2 had trouble with it, P2-3) | The training stops until someone helps; each miss costs a full cooldown | **Major** (blocker for that player without help) | *Interpretation:* an aimed shot in a straight line, a moving target, and a cooldown as the price of each miss, asked of someone in their first minutes | Let the lesson pass after a few tries with the shot explained, or shorten the cooldown inside that lesson, or hold the echo still for it | None |
| G7 | Skills are avoided only with Evade | p5 | When Evade is on cooldown the player is hit; walking out is never learned | Minor | *Interpretation:* the training teaches Evade by name and walking out only in passing | A lesson that is passed only by walking out | None |
| G8 | The artifact won is not put on | p5 | The loop's reward is not felt, and the next fight is harder than it need be | **Major** for the loop | *Interpretation:* the notice after a win names the key (I), and a line on the campus suggests the next step, but nothing stops a player from walking on. A player from puzzle games did not read it as something to do | Open the equipment page after the first win, with the new artifact marked | None |

## Classmates' Gold builds I played

The three Gold builds assigned to me, played as a player, not as their tester. Each is named by its game; its author's name is on the course thread, not here. What I did comes first, then what I make of it and what it means for my own game.

### C1. *Downhill Drift Duel* (a racing game)

| Field | Entry |
|---|---|
| Build and date | Its Gold build, played on Thursday, December 17, 2026 |
| The game's agent, as I met it | It drives the one other car in the race |
| What I did (before any reading of it) | Drove one lap of the Suzuka circuit in a race against the car the agent drives. I lost by a wide margin. I did not understand drifting, and my car kept spinning round. The agent's car went round safely and cleanly the whole lap |
| Interpretation (marked as mine) | *Interpretation:* the loss was down to my control of the car, not to anything unfair in the agent. The agent always takes the safe, best line; a person also likes to take a risk, and a game is often most fun in exactly those reckless moments. That is why beating an opponent like this one would feel good: it does not make mistakes for you |
| What it means for my game | When a player cannot control their own character, they give up partway, as I nearly did here. Control has to be much easier and more direct than its maker thinks it is. I was on the other side of this in my own sessions: p5 could not land the training's Fire Bolt in ten tries, and every player dropped the ranged setup (G1, G6 above). I know my controls by heart, as the author of this game knows drifting |

### C2. *Dream Pet Lab* (an adventure game with card battles)

| Field | Entry |
|---|---|
| Build and date | Its Gold build, played on Thursday, December 17, 2026 |
| The game's agent, as I met it | It makes a pet from a description the player writes |
| What I did (before any reading of it) | Made a pet and cleared the Moonpetal Meadow stage. The agent made the pet as I had described it in words, which I found striking. I was not stuck anywhere. In each sub-stage I did nearly the same thing. Different attack cards came up, but their effects seemed much alike to me. The battles are fought with cards, and I did not read the cards' description boxes closely |
| Interpretation (marked as mine) | *Interpretation:* when every battle is like the last, a player may get bored, even with nothing in the way. And when effects are alike, the text that tells them apart stops being read: I stopped reading because reading had not changed what I did |
| What it means for my game | If my skills' effects are too alike, players will not read their descriptions properly. This is the other side of what I saw in p2, who read every description in full: a player reads while the text still changes what they do. So the fix for the training's long texts (P2-4) is fewer words on skills that differ in an obvious way, and the words kept for where the difference matters. The sameness of battles is also my game's risk: the agent's choice is meant to make the same Guardian a different fight, and no player has yet told me that it does (hypothesis H4) |

### C3. *Bouquet Shop* (a game of matching flowers to a poem)

| Field | Entry |
|---|---|
| Build and date | Its Gold build, played on Friday, December 18, 2026 |
| The game's agent, as I met it | It writes the poem of each round |
| What I did (before any reading of it) | Played one session of ten rounds. In each round I read a poem the agent had written and chose the three flowers whose feelings matched it. I scored 56 of a possible 83. The poems are in English and the feeling has to be found in them. When an answer was wrong I could not tell why, which puzzled me |
| Interpretation (marked as mine) | *Interpretation:* I could finish a session without learning anything from my wrong answers, because the game told me that I was wrong and not why. Whether I was right or wrong has to be clear, and so does the reason |
| What it means for my game | In my game the same holds for a missed shot and a failed dodge: why the aim missed, and why the Evade did not save her, should be seen at once, without a text to explain it. I have evidence that it is not: p5 missed the training's Fire Bolt ten times running (G6), and nothing on screen showed whether the shot went wide, fell short or was simply too late; p1 pressed keys that did nothing and asked why (2026-11-28), which is the one case I did fix (`3c0fe8e`). A viewer of my recording could not see when the Guardian was open (S1). The same gap, three times |

**Across the three builds:** in each I was the new player that my own testers were. I lost for want of control (C1), stopped reading (C2) and could not learn from being wrong (C3), and each has a counterpart in my sessions: the ranged setup that every player dropped, the descriptions that are too long or not read, and the misses that do not say why.

## Showcase feedback on the Gold recording (2026-12-17)

Three classmates commented on the course thread after watching the G4 recording of the Gold build (`gold`, `34da271`; Guardian agent prompt 0.9.0, model `gemini-3.5-flash-lite` through the local server; the last fight of the recording is on the fallback, with the server stopped on purpose). None of them played the build. They are called viewer A, B and C here; their names are on the thread, not in this repository. Consent: these are comments they posted to the class themselves; nothing else about them is recorded.

**What they said (before any reading of it):**

| Viewer | Where in the recording | What they said |
|---|---|---|
| A | About 0:30, the Verdigris Scholar fought from a distance, then with a melee build | That the fight looked difficult at range and seemed to go much better with the melee build; that this made them wonder how much of the difference came from the Guardian adapting and how much from the weapons' own strength. That the visual effects made it hard to tell when the Guardian was vulnerable, and a clearer cue for that opening would help |
| B | Close-range fights with the bosses | That the camera sometimes shook quite intensely, which made it hard to follow the player's movement and to see incoming attacks. They were not sure whether it was a camera-following bug or the recording being sped up, and suggested smoother camera movement or less shake if it also happens in normal play |
| C | The whole recording; the Scholar and the Sage | That the floor warnings, the dodges and the ultimate's windows give the fights a rhythm, and that showing the Guardian's plan up front makes the agent's role clear while the fallback stays seamless. That they wanted to see the adaptation side by side: on the Scholar the switch from ranged to melee mostly read as melee working much better, and on the Sage only one build was shown before the fallback run, so the adaptation registered more in the opening panel than in how the fight played out. They asked how it feels when a player swaps builds on the same Guardian |

**Triage (interpretations are mine):**

| # | Point | From | Consequence | Severity | My reading of the cause | Change | Verification |
|---|---|---|---|---|---|---|---|
| S1 | The opening (the Guardian glowing green after its skill) is hard to see under the effects | A | A player may not know when to strike, and the blade's ultimate works only then | **Major** if it holds in play: p1 did not find the opening either (2026-11-28) | *Interpretation:* the green glow is an emission on the Guardian's own material, and the bought skill effects (since 2026-12-02) and the larger damage numbers (2026-12-14) are drawn over it. The "Press R" call exists but sits in the HUD, away from where the eye is | **None in the release.** Recommended: a cue in the world at the Guardian (a ring or a mark over its head) that is drawn over the effects, as the red areas are | None. To check with a player |
| S2 | The camera shakes hard in close fights | B | Movement and incoming attacks are harder to follow | **Minor** in play as far as I know, worse in the recording | *Interpretation:* two causes together. The game shakes the camera when a Guardian's hit lands (`3c0fe8e`, added after p1 so that hits would be felt), and the recording plays several fights at many times their speed, which turns each shake into a flicker. I have not measured the shake at normal speed against a viewer | **None in the release.** Recommended: halve the shake and add a setting to turn it off; do not speed up fights in a recording | None |
| S3 | The adaptation cannot be told from the weapons' strength; it shows in the opening panel more than in the fight | A, C | The game's main claim is not visible to someone watching, and may not be to someone playing | **Major** for the game's claim (hypothesis H4) | *Interpretation:* the recording changed two things at once on the Scholar, my build and with it the Guardian's plan, so nothing separates them; and on the Sage it showed one build only. Beyond the recording: the agent's choice changes which skills come and in what order, which a first-time viewer has no baseline to notice | **None in the release.** Recommended: the comparison C asks for, as a playtest (same Guardian, same player, two builds; and the same build against the scripted Guardian), and showing the plan again when a fight ends beside what the Guardian actually used | None |

**What I take from it:** the plan line added on 2026-12-14 did what it was for: viewer C names it as what made the agent's role clear. It also became the only place the adaptation is seen, which is what the classmate's comment of 2026-11-30 had warned of in other words.

## Future recommendations

In the order I would do them.

1. **Run the next sessions to the protocol**, with the consent script read aloud, notes taken during play, attempts counted, ratings asked, and the trace kept so that it shows which fights the agent answered. Three players have now played the Gold build without those, so what they showed cannot be counted.
2. **Make ranged playable before anything else** (G1, G2): every player dropped it. Retest with a player given only the ranged setup.
3. **Give the big skills their weight back** (G3) and turn the basic attack on by default (G5); then time a fight.
4. **Let a new player through the training's ranged lesson** (G6), teach walking out of an area (G7), and open the equipment page after the first win (G8).
5. **Test H4 as viewer C describes it:** one player, one Guardian, two builds in turn, then the same build against the scripted Guardian, counterbalanced across players; ask after each fight what the Guardian did differently, before telling them anything.
6. **Make the opening readable in the world** (S1) and replay the training's Ultimate Slash lesson with a new player.
7. **Halve the camera shake and add a setting** (S2); watch a close fight at normal speed with someone who has not played.
8. **Shorten the descriptions of plain skills** in the training (P2-4) and time the training.
9. **Show why a shot missed and why a dodge failed**, in the world and at once (C3, G6): where the Fire Bolt went against where the Guardian was; whether Evade was pressed too late.
10. **Show on screen which path a fight took** (agent or fallback), at least in a developer's view, before any further session: two sessions' worth of fights ran on the fallback without anyone knowing (Project Plan, D2).
