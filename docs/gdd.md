# The Artifacts — Game Design Document

**Status: Update (G2/G3, 2026-11-28).** Next revision: Final at G4.
**Owner:** the student, as Creative Director and in the Design Lead role. **Gate Approver:** instructor.

Labels used in this document:

- **[DECIDED]** a choice I have made as Creative Director / Executive Producer.
- **[PROPOSED]** intended behavior, not yet implemented.
- **[OPEN]** an unresolved question. All open questions are collected in Section 13.

Implemented rules are in the engine-free Core (`game/Assets/_Project/Core`) and tested in CI; where a section says "in code" it names the class and its tests.

## Changes since G1 (2026-11-16 to 2026-11-28)

**Game agent position: in the game.** The Guardian agent configures each attempt (stat tier, skills, strategy) from engine-defined options before the fight starts; it never runs during real-time combat.

- **Built (first playable, Unity 6.3 LTS):** the real-time combat engine and the PC client: unlock by a simulated visit, the quest list, the equipment screen, and fights against three Columbia Guardians (Alma Mater, Columbia Lion, Book Keeper) in scripted and adaptive modes, with accounts and saved progress. Rules and numbers: [Combat Spec](combat-spec.md).
- **The agent:** one call per attempt, validated against the challenger's tuning range, with the scripted default on any failure; easing limited to one step after many failures (Section 6.4). **Model changed 2026-11-28 to Gemini** (`COURSE_MODEL`, the API used in the midterm) because the Cloud Code + Claude path was never deployed; Claude stays as an alternative (Configuration Document, Changes since G1).
- **Combat (Sections 6.2, 6.3):** nine stats; skills on Q W E R T F (Double Strike, Evade (replaced Guard 2026-11-28), Lunge as a leap onto the Guardian's head, Ultimate Slash (replaced Overpower 2026-11-28: only while the Guardian is open, 12 blinking strikes), Lightning Bolt as a wide aimed circle, Fire Bolt as a strong straight-line fireball); Guardian crowd control (Frost Wave slows, Binding Glyph roots) that the agent can pair with damaging skills under the Combo strategy; dash-in melee and Guardian stagger after playtesting by the student (melee from 3 m was too hard); whole-body attack animation with blade trails and an aura.
- **Artifacts (Sections 6.5, 6.6):** grades renamed Relic, Heirloom, Treasure, Mythic; eight equipment slots; data-driven traits (multipliers capped at ×2, creature-type bonuses, equipment skills); six Columbia artifacts in per-landmark loot pools; budgets raised 2026-11-28 so every artifact out-points the best general item.
- **Campus hub [DECIDED 2026-11-28 by the student, for the core-loop recording]:** home is now a small walkable Columbia Morningside campus built from the university's campus map (2015): the map on the ground, buildings as boxes with their names on the roofs, except Low Library, Havemeyer, Uris, Butler Library (turned to face south), Lewisohn, Mathematics, Earl, Hamilton, Dodge (Miller Theatre), Pulitzer and Furnald, modelled in Blender after the student's photos and facing the ways they do on campus (tools/low_library, tools/campus_buildings), with the big tree before Mathematics, Low Plaza's red-brick squares and its two fountains; the camera turns with a right-drag and zooms with the wheel, and the arrow keys walk relative to it, the map's place labels (College Walk, Sundial, South Field West/East) and the Sundial dot left off the ground; a fight is fought where it began, as if in another dimension: the arena (20 m) is centred on the Guardian's landmark with the campus ground as its floor, and the buildings, fountains and tree inside it can be broken by Fire Bolt and the Guardian's attacks (Combat Spec 4.12), under a violet haze, inside a wall of rising light and a dense band of violet fog; each Guardian has a gimmick (owl ward, roar and pounce, spreading fire), a second phase at half HP, and a rift that closes after a minute (Combat Spec 4.9–4.11) [DECIDED 2026-11-28], and each Guardian as a statue at its landmark (Alma Mater where the map draws her, on Low Library's lower steps; the Columbia Lion in the empty notch at the top-right of the lawn below Havemeyer, facing east; the Book Keeper by Lerner Hall) [DECIDED 2026-11-28]. Walk there and press Enter to challenge (every dungeon is open without a visit until the mobile check-in exists [DECIDED 2026-11-28]; `visitRequired` turns the visit back on; and the weekly rest after a win is off for now too (`weeklyRest`), so a won dungeon can be fought again at once), win, return, and equip (I): the equipment page shows the character with her stats above-left of her (each with what the equipment adds, e.g. +100), the eight slots top right laid out where each is worn (helm on top with a trinket either side, left hand, armor, right hand, then gloves and boots), and the unequipped artifacts bottom right as pictures (tools/icons); drag onto a slot to equip, out of it to take off, click for a popup with stats and effect [DECIDED 2026-11-28]. The quest list stays as the fallback (Tab). Damage the player deals floats up from the Guardian as a number (crits bigger, in gold), and the HP and MP bars show current / max [DECIDED 2026-11-28]. Sound effects [DECIDED 2026-11-28]: footsteps (fight and campus), a sword cut on each melee hit, a fanfare on a win, a woman's karate cry with Ultimate Slash, her grunt when the Guardian strikes her, a thunderclap with Lightning Bolt, a burst of fire with Fire Bolt, and an impact when a Guardian skill lands are recorded sounds the student chose ([audio credits](audio-credits.md)); synthesised in code: a swish with Double Strike and Overpower, a woman's short effort grunt ("hup") with Lunge, wind with Evade, stone crumbling when a structure breaks, a bag unzipped when the equipment page opens and a buckle's clink when an artifact is put on or taken off; no background music. Project Plan Section 2 records the scope change. **Relief [DECIDED 2026-11-30 by the student]:** the campus is not flat. The stairs the map draws are stairs, and the ground rises from south to north: South Field (−1.2 m), College Walk (0), Low Plaza (+1.2), the upper campus around Low Library (+3.2), Low's podium (+5.2) and the north campus behind Uris (+5.6); heights and stair positions are in `CampusHub.cs` (`Stairs`, `HeightAt`). A change of level can be crossed only on a stair. A battle is fought on the same spot pressed level, because the combat rules are flat. **Surfaces [2026-12-01]:** the ground keeps the map as its colour and gains a tiling detail texture by surface (grass, the walks' pavers, Low Plaza's brick), lit and shadowed; masonry buildings carry a wall texture (limestone in courses, brick, concrete) tinted by their own colour (CC0 textures, Section 12).
- **Place-based mechanics (Section 6.7):** the Book Keeper's burning bookshelves (Fear), Alma Mater's hidden owl (weak point); the Columbia Lion is a pure combat-sense fight and hosts the comparison.
- **Balance rules (Section 6.6):** the monthly rule (a 2-hour-a-day player who travels once ends slightly stronger than a 10-hour-a-day non-traveler), checked in CI with point budgets and bot fights; the weekly rest (a won dungeon closes for 7 days, then needs a new visit).
- **Art (Section 9):** realistic PBR in URP with CC0 materials; three rigged Guardians and a rigged player, generated and rigged with Blender, animated procedurally from the fight; the Lion's Fang and the Blue Robe shown on the player.
- **World and story direction (Section 6.8, full game only):** a present-day world rebuilt from real places, hub and zones per region, a hidden layer of places' memory held by the keepers' wards, and the hunter as a traveler who bears an old ring. **Excluded from the prototype by the G3 scope lock** ([Project Plan](project-plan.md)).
- **Resolved open questions:** Q1, Q3–Q7, Q9–Q12, Q16–Q18 (Section 13). New: Q19 (level curve against the monthly rule), Q20 (world details).

## 1. The X

> *Visit real-world landmarks to unlock PC dungeons, then use your build to outplay Guardians and earn powerful artifacts.*

## 2. Player and motivation

- **Player:** travelers who enjoy RPG buildcraft and learning boss fights. They visit landmarks on a trip, and play later on PC at home or at their lodging.
- **Prototype stand-in:** Columbia students and Columbia-area landmarks. This tests the visit-to-PC link and the combat, not the travel context itself.
- **Intended experience:** the pleasure of mastering a readable opponent with a build that feels like your own, with a real place as the reason the fight exists.
- **Observable hypothesis:** after earning a first artifact, players voluntarily retry a Guardian or seek another artifact, without being prompted.
- **Secondary signal:** the share of testers who open the PC dungeon after checking in on mobile (the handoff is the main friction point).
- **Differentiator [DECIDED 2026-11-17, extended 2026-11-19]:** in most RPGs a character grows through skill, play time, or money (in-game purchases, experience boosters). Here, real-world travel is another axis of growth, in two ways: **power**, because the top tier (artifacts) is earned only by visiting places (Section 6.6); and **knowledge**, because each dungeon is built from its place's history, myths, and features, so knowing the place helps beat its Guardian (Section 6.7).

## 3. Platform and genre

- **Genre:** location-based RPG with real-time boss combat built on skill cooldowns.
- **Platform:** mobile for the visit check-in while out; PC for dungeon and combat later, at home or lodging. One account links the two.
- **Account [DECIDED 2026-11-20]:** a username and password (Unity Authentication), the same on both devices; the profile (unlocks, visits, artifacts, equipment, per-Guardian results) is stored in Cloud Save. Offline accounts on one computer exist for development and playtests without the network.
- **Engine / stack [DECIDED 2026-11-16]:** Unity 6.3 LTS (3D URP), one project for both the PC client and the mobile check-in, chosen for the release goal. See [Unity Setup](unity-setup.md). Backend **[DECIDED 2026-11-16]:** Unity Gaming Services (Authentication with account linking for mobile and PC, Cloud Save / Economy for unlocks and artifacts, Cloud Code in C# so server logic can reuse the engine-free Core).

## 4. Core loop

| Step | Player / game | Detail |
|---|---|---|
| Act | **Visit** | Check in on mobile at a landmark visited on a trip (Columbia-area landmarks in the prototype). |
| Respond | **Unlock** | A verified visit adds that landmark's themed dungeon to the account. |
| Interpret | **Fight** | Back home or at the lodging, on PC, read the Guardian's tells and use the build to earn an artifact. |
| Next action | **Equip and return** | Equip the reward, then retry the fight or seek another unlock. |

Inside a fight, the moment-to-moment loop runs in real time: the Guardian telegraphs a move (tell) → the player reacts with a basic attack, a skill off cooldown, or an artifact effect → the engine resolves hits and starts cooldowns → feedback shows what happened → the player reads the next tell.

## 5. Pillars

1. **Place unlocks play.** A brief visit to a real landmark opens a dungeon themed on that place. The visit stays short so the trip stays about the place; the play happens later on PC.
2. **Combat earns the artifact.** Players win by making effective choices with their build. Artifacts are never bought or granted for the visit alone; the visit opens the fight, and the fight earns the artifact.
3. **The Guardian adapts.** It tunes itself to the challenger, so a newcomer who unlocks a dungeon can still win in a few attempts.
4. **The place is the puzzle [DECIDED 2026-11-19].** Many Guardians' mechanics come from their real place. What a traveler learns there, or already knows, is an advantage in the fight. Not every Guardian has one: some are pure combat-sense fights (2026-11-20).

## 6. Mechanics [PROPOSED]

### 6.1 Visit and unlock

- The mobile check-in confirms the player is within a radius of a registered landmark and records the visit against the account.
- A verified visit adds that landmark's themed dungeon quest to the account. The unlock persists, so the player can fight hours or days later from anywhere.
- Radius, cooldown between check-ins, and anti-spoofing level: **[OPEN]** Q2.
- **First cut [DECIDED]:** if live GPS verification slips, visits are simulated (a button or code) while account persistence and the PC unlock are kept.
- **The mobile check-in is its own small game [DECIDED 2026-11-20].** Much lighter than the PC game, with Pokémon GO-level graphics: the player walks a map, and near a landmark meets a dungeon entrance or an NPC that unlocks the dungeon. It writes the same account profile the PC reads. Until it exists, the PC quest list has a **Simulate visit (dev)** button that makes the same check-in.
- **Story card [PROPOSED text, 2026-11-20]:** each unlock shows the landmark's story card, which also appears in the PC quest list. It tells the place's lore and carries the hint to its mechanic (Section 6.7), so a player who does not know the place can still learn it. The cards are in `Content.cs` (`StoryCard`).
- Rules in code (`Core/Account/Progress.cs`, tested): a repeat visit is recorded but adds no second quest; every visit is kept with its time and source, and the PC logs the profile it loads, so a check-in that never reached the PC can be traced (Section 7); fights need an unlocked dungeon; a win stores the rolled artifact (repeat drops stack), resets the failed attempts, and closes the dungeon for a week (Section 6.6, weekly rest); a loss adds one; equipping takes owned artifacts only, one per slot (two trinkets).
### 6.2 Build

- A build is the character's abilities plus equipped artifacts.
- **Character stats [DECIDED 2026-11-19]:**

  | Stat | Effect | Raised by |
  |---|---|---|
  | Strength | Physical attack power | Levels, items |
  | Intelligence | Magic attack power | Levels, items |
  | Agility | Cooldown reduction | Levels, items |
  | Def | Physical defense | Levels, items |
  | Res | Magic resistance | Levels, items |
  | HP | Health | Levels, items |
  | MP | Mana pool | Levels, items |
  | Precision | Critical-hit chance in combat; chance of a higher grade when crafting | Levels, items |
  | Speed | Movement speed | **Artifacts and crafted items only**, never levels |

  The full game has character levels that raise the first eight stats; in the story they come from the hunter's ring (Section 6.8). The prototype has no levels (Section 6.5); test builds use fixed base stats. Formulas and damage types: Combat Spec Sections 2 and 3 **[DECIDED 2026-11-19]**. Players can learn magic skills without a class; learned magic costs MP, artifact skills do not. The prototype has one learned magic skill, Lightning Bolt.
- The prototype tests at least two builds of different strength: a **starter** build (a new account, no artifacts) and a **geared** build (artifacts equipped, stronger skills).
- Ability lists, stats, and artifact effects: **[DECIDED]** in the [Combat Spec](combat-spec.md), Section 3 and 5.

### 6.3 Combat

- **Real-time [DECIDED]**, one player versus one Guardian. The fight never pauses.
- Both sides act through **basic attacks**, **skills with cooldowns**, and (for the player) **artifact effects**. The Guardian's skills have cooldowns too.
- Each Guardian move has a **tell** shown before the player commits, and a **recovery window** after it resolves.
- Player choices fall into three intents: commit (attack or spend a skill), defend or evade, switch tactics. Exact skill list, cooldown lengths, and input scheme: **[DECIDED]** in the [Combat Spec](combat-spec.md).
- All damage and cooldowns are resolved by the engine. The Guardian's stats, skills, and strategy are set once before each attempt (Section 6.4) and do not change during the fight.
- Attempt cap and fight length target **[DECIDED]**: 10 attempts per session per mode; 90–120 s per attempt; no fight timer. See [Combat Spec](combat-spec.md), Sections 1, 2 and 6.

### 6.4 Guardian (in-game agent)

- One Guardian, two modes with the **same skill pool, tells, and reward rules**:
  - **Scripted baseline:** one fixed Guardian for everyone, with the same stats, skills, and strategy in every fight.
  - **Adaptive Guardian:** before each attempt, the agent tunes the Guardian to the challenger. The engine sets the stat tier, the number of skills and the allowed strategies from the challenger's gear score; the agent chooses which skills the Guardian brings (from the pool of eight) and its strategy, from how the challenger's build fights **[DECIDED 2026-11-30; before that the agent also chose the tier]** (Combat Spec 4.6).
- The agent sees a filtered challenger snapshot: the challenger's stats, skills, equipped artifacts, and whether easing is unlocked. It does **not** see the attempt count, so it cannot quietly weaken the Guardian after each loss (2026-11-20, from G1 review feedback).
- **Easing is a single step [DECIDED 2026-11-20].** The adaptive Guardian matches the challenger's build, not their losses: the same build meets the same Guardian. So that no one fails forever, after enough failed attempts on a Guardian (since the last win) the engine unlocks **one** easing step: the engine lowers the tier by one (since 2026-11-30 the engine does this itself; the agent no longer chooses the tier). The threshold depends on the best artifact in that Guardian's pool: **10** failures when it is Heirloom or lower, **50** when it has a Treasure or Mythic. Prototype: 50 for all three Guardians (Alma Mater was 10 until its Staff became a Mythic on 2026-11-30). The scripted baseline never eases. With the 10-attempt session cap, easing never unlocks within one playtest session.
- **Adaptation is shown [DECIDED 2026-11-20].** At fight start the adaptive Guardian says why it changed: to a strong challenger (gear score 6+, the top tuning band) it says a line such as "At last, a worthy challenger. I will not hold back." and fights at the higher range; when easing unlocks it says "You keep coming back... Very well, I will ease my guard." [line PROPOSED]. The fixed lines are for the prototype; letting the agent write the line is a later option.
- The engine validates the proposed setup against the allowed ranges for that challenger. A setup that is out of range, malformed, or later than 3 s is replaced by the **default Guardian** (the scripted baseline's setup).
- The model is called once at fight start. During the real-time fight the Guardian follows its chosen strategy with no model calls, so the player never waits on the model in combat.
- **Each Guardian has its own tuning range [DECIDED].** Not every Guardian adjusts all the way down to the challenger:
  - An **open Guardian** has a wide range. A brand-new player can win its artifact after a few attempts.
  - A **gated Guardian** has a floor. With the right base stats and equipment it is manageable; without them it is very hard. Its artifacts are the reason to build up a character.
- **Prototype Guardians [DECIDED 2026-11-19]:** three open Guardians, one per landmark, each a different creature type so type-conditional traits can be tested:

  | Landmark | Guardian | Creature type | Look |
  |---|---|---|---|
  | Alma Mater statue | Alma Mater | Undead | A robed lich (changed 2026-11-20 from Construct); high magic resistance |
  | Columbia Lion statue | Columbia Lion | Beast | A lion |
  | Columbia bookstore | Book Keeper | Construct | A plain golem (changed 2026-11-20 from Undead) |

  All three share the engine's skill pool (Combat Spec 4.2); they differ by creature type, immunities, tier range, skill choice, name, and look, so no new skills are needed. The scripted-versus-adaptive comparison (Section 11) runs on **one** of them, so the test conditions stay the same; the other two are content. The comparison runs on the **Columbia Lion** **[DECIDED 2026-11-19]** (Q16).
- A gated variant is the same Guardian with a higher floor (a configuration change, not new content); it is tested only if time allows.
- Allowed ranges per Guardian, the list of stat tiers, the skill pool, and the strategy list: **[DECIDED]** in the [Combat Spec](combat-spec.md), Section 4. Enrage is a per-Guardian property, off for the prototype Guardian, and the agent cannot change it.
- What the Guardian may and may not know is specified in the Configuration Document, Section 2.

### 6.5 Rewards and progression

- Winning a fight grants an artifact from one of **four artifact grades**: Relic, Heirloom, Treasure, Mythic (lowest to highest).
- Reward rolls are made by the engine and are hidden from the Guardian.
- Drop table and rarity **[DECIDED]**: rarity changes both power and variety; first win on a Guardian is at least Heirloom when the landmark offers one, otherwise its highest grade. See [Combat Spec](combat-spec.md), Section 5.
- **Landmark loot pools [DECIDED 2026-11-19]:** each artifact has a fixed grade and belongs to one landmark. A landmark offers several artifacts of different grades; a win rolls the grade, then gives that landmark's artifact of that grade. So a player who wanted Columbia Lion's Fang (Heirloom) may instead get Columbia Lion's Pelt (Mythic). Prototype pools are in Combat Spec Section 5.3.
- Progression in the prototype is: unlock → win → equip → retry until the win, then seek another unlock or revisit a week later. No levels or currencies.

### 6.6 Item economy: general items and artifacts (full game) [DECIDED 2026-11-17]

- **General items** come from ordinary play with no travel: field drops, shops, crafting, and event rewards. A player who never travels can still build a strong character through time or money.
- **General-item grades [DECIDED 2026-11-17]**, lowest to highest. Grade names describe quality, not source, because crafting reaches every grade.

  | Grade | Typical non-crafted source |
  |---|---|
  | Standard | Shops |
  | Fine | Shops |
  | Superior | Bosses in quests and other in-game content (no travel); stronger than Fine |
  | Masterpiece | Crafting only: high crafting skill plus rare materials |

- **Crafting, no fixed classes [DECIDED 2026-11-17]:** the full game has no fixed class system. Any player can raise a crafting skill; a highly skilled crafter works as a blacksmith and can make every general grade from Standard to Masterpiece, with the grade set by skill level and material quality. Skill thresholds and materials per grade: not yet designed.
- **Artifacts** are a separate category (Legendary-class power), not a grade on the general ladder. They are earned only by visiting a real landmark (the one exception is the hunter's starting ring, which carries no power of its own beyond levels, Section 6.8) (unlock) and beating its Guardian on PC (Pillar 2).
- **Every artifact has a trait [DECIDED 2026-11-17].** A trait is something general items never have, for example a multiplicative stat boost, or a skill the player can use only while the artifact is equipped. Higher grades carry stronger traits; Treasure and Mythic traits change how an ability is used (Combat Spec Section 5.2).
- **Masterpiece–artifact boundary [DECIDED 2026-11-28; replaces the 2026-11-17 overlap]:** every artifact, Relic included, has more stat points than the best Masterpiece, and a Masterpiece never has a trait. Crafting is still how a player who never travels gets the strongest general items, but no general item matches an artifact, on stats or traits. Changed for the monthly balance rule below.
- **Artifact grades [DECIDED 2026-11-28]:** Relic → Heirloom → Treasure → Mythic, with at least **25, 32, 40, and 55** stat points (the best Masterpiece is 23), plus the trait. The top artifact for a slot is well above the best general item for it: one trip's artifacts outweigh a month of heavy play (monthly balance rule). Open Guardians still tune to the challenger (Combat Spec 4.6), so non-travelers are not shut out of content; gated Guardians are where the gap shows.
- **Artifacts need not be equipment.** The full game may include very strong consumable artifacts. The prototype uses equippable artifacts only.
- **General-item stat budget [DECIDED 2026-11-19] (Q12):** each item has stat points; one point is 1 Strength, Intelligence, Agility, Def, Res, or Precision, or 10 HP or 10 MP, and Speed (crafted items only) costs 2 points per Speed.

  | Grade | Points per item |
  |---|---|
  | Standard | 5 |
  | Fine | 10 |
  | Superior | 15 |
  | Masterpiece | 20–23, rising with crafting skill and materials |

  The budget is set by one rule: **the strongest burst (Ultimate Slash, the ultimate on key R, with all 12 hits critical) may take at most three quarters of a T1 Guardian's HP** (half until 2026-11-28, when the student asked for a stronger ultimate usable only in openings). Eight top Masterpieces with every point in Strength give 224 Strength, a 4032 burst against T1's 5500 HP (73%). CI checks this rule, and that every artifact meets its grade's budget, above the best Masterpiece. **Artifacts may exceed this cap [DECIDED 2026-11-19]:** it binds general items only; an artifact's stats and traits (for example Columbia Lion's Fang against a Beast) can push the strongest hit past half, as a reward for travel. Artifacts stay bounded by the ×2 per-artifact multiplier cap (Combat Spec 5.4). For comparison, the prototype artifacts are worth 25 points (Relic), 32 (Heirloom), 40 (Treasure), and 55 (Mythic), plus their traits (raised 2026-11-28 from 10–20, 25, 33, and 47).
- **Monthly balance rule: a traveler edges out a grinder [DECIDED 2026-11-25; replaces the daily rule set earlier the same day].** Over a month, a player who plays 2–3 hours a day and travels once (one travel day: 3 landmark check-ins, each dungeon won) must end up **slightly stronger** than one who plays 10 hours every day (300 hours) and never travels. It is checked with the light player at 2 hours a day (60 hours), the hardest case, and must hold every month, not only the first. So the artifacts from one travel day must outweigh about 240 extra hours of play: travel's artifacts carry a large advantage.
  - **Weekly rest [DECIDED 2026-11-25]:** winning a dungeon closes it. For a week (7 days from the win) it cannot be fought, and a visit in that week is recorded but does not reopen it; after the week, a new visit to the landmark reopens it. Losses do not close it, so a player retries until the win. This keeps a travel day worth a fixed number of artifacts (one per landmark) instead of opening pools to farm from home. In code: `Progress.RevisitAfter`, `Progress.State` (Locked, Open, Resting, Revisit), tested.
  - **What it requires [artifact budgets DECIDED 2026-11-28; the general curve PROPOSED]:** (1) **General power saturates.** Levels and general items have a ceiling (a level cap; the Masterpiece maximum), and the curve flattens, so extra hours buy less and less: for example about 120 points (levels and gear together) by 60 hours, about 170 by 300 hours, and the ceiling (about 184) only beyond that. Without a ceiling the rule fails in some month. (2) **Every artifact is worth much more than the general item it replaces:** about 35 points on average with its trait counted (trait about 10). Artifact budgets are now Relic 25, Heirloom 32, Treasure 40, Mythic 55 points plus the trait, above the best Masterpiece (23) at every grade.
  - **Arithmetic [PROPOSED]:** grinder about 170. Traveler about 120 from 60 hours, of which three slots (about 45) are replaced by three artifacts of about 35: 75 + 105 = 180, about 6% stronger. In later months the grinder nears the ceiling and stops, while the traveler adds up to three artifacts a trip, so the gap widens. The weekly rest keeps one trip worth three artifacts, not a farm. Checked in CI (`ItemBudgetTests`): the point budgets, the arithmetic above in its worst case (a trip of three Relics), and bot fights against every prototype Guardian at T4 in which the traveler build (60 hours of general points less three slots, plus the geared build's three artifacts) wins and finishes faster in total than the grinder build (300 hours of general points), both spread alike over Strength, HP, Def, and Res.
- **Starter gear [DECIDED 2026-11-30]:** in the full game a tutorial hands out the first general items. Until it exists, every account starts owning three Standard items (Hunter's Dagger, Hunter's Vest, Hunter's Boots; Combat Spec 3.3), not yet worn, so nobody has to fight a Guardian bare-handed.
- **Prototype scope [DECIDED 2026-11-17] (Q13):** the prototype builds no general-item sources (no drops, shop, crafting, or events). General gear appears only as a fixed loadout given to the test builds. Its exact stats wait on the Q12 budgets; until then the Combat Spec builds stand.

### 6.7 Place-based Guardian mechanics [DECIDED 2026-11-19 as direction]

- A Guardian may carry a mechanic taken from its place's history, myth, or physical features. Not every Guardian does: some are fought on combat sense alone (reading tells, positioning, build), so a player who prefers that has fights of their own **[DECIDED 2026-11-20]**. Example: at the site of Troy, the spirit of Achilles appears as a giant Guardian that takes damage **only at the heel**. A player who knows the story goes for the ankle at once; one who does not has to discover it.
- Artifacts follow the same idea (for example, Athena's Shield from a Greco-Roman dungeon petrifying attackers, Section 5.4 of the Combat Spec).
- Building blocks the engine needs: **weak points** (damage only from a direction or body zone, or much more there), **immunities** (exist: status immunities, Def/Res per Guardian), and **lore hints**.
- **Fairness [PROPOSED]:** knowledge is an advantage, never a hard gate. Every lore mechanic must be learnable in the game too, for example a short story card at the mobile check-in and a visual hint in the fight (the heel glows when struck), so a player without the background can still win after a few attempts. The adaptive Guardian cannot change a lore mechanic; it belongs to the Guardian, like enrage and immunities.
- **Prototype mechanics (Q18) [DECIDED 2026-11-20]:** the Book Keeper and Alma Mater have a lore mechanic; the Columbia Lion does not.
  - **Book Keeper [DECIDED 2026-11-19]:** the keeper fears for its books. Three bookshelves stand behind it; a **fire** spell on a shelf burns it and puts the Book Keeper in **Fear** for 6 s, which cancels its current skill and stops all its attacks; the panicked keeper is also open, so player attacks get the opening crit bonus (+50%) for those 6 s. Each shelf burns once per fight, so the player picks when to spend them (best during a dangerous tell). Other spells do nothing to the shelves, so a player who tries can find out. Fire comes from **Fire Bolt**, a new spell (key F) that anyone can learn (Combat Spec 3.2). Hitting the body still works, so the lore is an advantage, not a gate.
  - **Alma Mater [DECIDED 2026-11-20]:** the small owl hidden in the folds of the statue's robe (a campus legend) peeks out now and then. While it is out, attacks aimed at the owl deal **double damage**; aimed at it while it hides, they hit the body as usual. Timing [PROPOSED]: first at 12 s, then every 15 s, out for 3 s each time. A player who knows the legend looks for it; one who does not may notice the owl and try it.
  - **Columbia Lion:** no lore mechanic; a pure combat-sense fight. It also hosts the comparison playtest (Q16), so no lore mechanic affects that comparison.

### 6.8 The world outside combat (full game) [direction DECIDED 2026-11-28; details PROPOSED]

Where the player goes between fights: where general items, materials, and quests come from, and where each landmark's dungeon entrance stands.

- **Setting [DECIDED 2026-11-28]: the present day.** The world is today's city, with no fantasy kingdom in it. Artifacts and Guardians belong to a mythic layer hidden beneath it. The player is an artifact hunter (the player model). It fits what is already set: the Guardians are the real landmarks' statues come alive, and the realistic, Dark Souls-like PBR style (Section 9) reads well as a modern city gone strange (urban fantasy).
- **Real places, reproduced [DECIDED 2026-11-28]:** the game rebuilds the real places a player can travel to, at reduced scale: the street layout, the landmark buildings, and the statues where they actually stand. The first region is Columbia's campus and Morningside Heights. A landmark's dungeon entrance is at the spot where the real landmark stands, so the place a player visited in person is the place they enter in the game. The mobile map (Section 6.1) uses the same geography.
- **Structure: hub and zones [DECIDED 2026-11-28].** A safe **hub** connects to **zones** that load separately. This is not a seamless open world; the prototype's "no open world" exclusion (Section 10) stands.
  - **Hub [PROPOSED]:** the hunter's base, an ordinary building in the region with a hidden purpose (for example, a closed-down antique shop or an old university club). Stash, equipment and look, a shop, a crafting bench (Section 6.6), a board of field quests, the story cards of unlocked landmarks, and travel to each zone and dungeon entrance. Other regions get a hub of their own when they are added.
  - **Zones [PROPOSED]:** districts of the real region (for example, College Walk and the main quad, Broadway, Riverside Park, Morningside Park). A zone has the same streets as the real place, but it is the place's **hidden side** (working name: *the Echo*, the city's memory): darker, emptied of people, and with things from the mythic layer roaming it. The player fights these for general items and materials (field drops), gathers crafting materials, and takes on small events. Field monsters use the same combat engine as Guardians, scaled down.
  - **Dungeon entrances [PROPOSED]:** sealed until a visit opens them (Section 6.1); then a portal where the landmark stands. They show where each one stands: sealed, open, resting for the week after a win (Section 6.6, weekly rest), or calling for a revisit. A player sees every entrance, including those they have not visited, so the world shows what travel would open.
- **What a non-traveler gets [PROPOSED]:** every zone in every region is open to everyone, with no visit needed; only dungeon entrances need the real visit. A player who never travels still plays the whole world for general items, levels, and crafting (Section 6.6: they are capped below one trip's artifacts by the monthly balance rule).
- **The hidden layer: memory, held by wards [direction DECIDED 2026-11-28; details PROPOSED].** Memory is how the world works; an order of keepers is the story.
  - **Memory [DECIDED]:** places gather memory: what happened there, the stories told of it, what people felt there. The hidden layer is the city as it is remembered. Where memory runs deep it takes shape: a Guardian is a place's memory woken in its statue, and an artifact is that memory crystallized. A Guardian's lore mechanic (Section 6.7) is the place's memory: the Book Keeper fears for its books because the bookstore remembers them.
  - **Depth is not popularity [DECIDED 2026-11-28]:** a place's memory, and so its Guardian and artifacts, is as deep as its history and stories are, not as busy as it is. A quiet chapel, an old battlefield, or a forgotten monument can hold a deep memory and a strong artifact; a crowded tourist spot can hold a shallow one. Visitor numbers never set a Guardian's strength or an artifact's grade.
  - **Wards and keepers [DECIDED as direction]:** through history, people in many places, each in their own way (shrines, temples, monuments, statues), anchored deep memories so they would not overflow. Taken together they are the **keepers**: not one secret society but many traditions that knew the same thing. Their anchors are the wards, and a landmark's statue is often one. Today the keepers are nearly gone and the wards are weakening, so memories overflow: Guardians wake in the statues, and lesser memories leak into the hidden layer.
  - **Why the visit matters [PROPOSED]:** a ward answers only to someone who stands at it. A visit marks the hunter in the place's memory and lets them pass the ward into its dungeon.
  - **Winning and the weekly rest [PROPOSED]:** beating a Guardian calms the overflowing memory; the artifact is the part of it that the hunter carries away and keeps safe. The ward gathers the memory again, and in a week the Guardian has formed again.
  - **The zones [PROPOSED]:** where wards have weakened, the hidden layer shows through: the same streets, emptied of people, with pieces of earlier eras laid over them (for example, parts of the 1890s campus). Memories that have been forgotten fade and twist; these *faded* roam the zones (field monsters).
  - **The hunter: the ring [DECIDED 2026-11-28; details PROPOSED].** The player character was an ordinary traveler until she first touched an artifact: an **old ring**. From then on she sees the hidden layer, and the ring is what lets her grow. Every player starts with it.
    - **What the ring does [DECIDED]:** it lets the hunter's stats grow. When she calms a memory (beats a faded in a zone or a Guardian), the ring takes in part of it and passes it to her; this is the story behind character levels (Section 6.2). The ring gives no flat stats or combat trait of its own; its gift is the levels.
    - **Its own slot [DECIDED]:** a ninth slot, apart from the eight equipment slots (Combat Spec 5.2), always filled by the ring; it cannot be taken off, traded, or replaced. It need not show on the model (like the trinkets), or only as a small worn band on a finger.
    - **The one artifact without a visit [DECIDED]:** it is the only artifact not earned at a landmark (Section 6.6); it is in no loot pool and has no grade. In the monthly balance rule its growth counts on the general side, as levels.
    - **A traveler [DECIDED 2026-11-28]:** before the ring she was a traveler, passing through, like the player. Why it matters to the story **[PROPOSED]**: each keeping tradition was bound to its own place, and a ward answers only to someone who stands at it, so no keeper could tend wards beyond their own city. A traveler who bears the ring can go to them all. This is why the hunter travels, and the player with her.
    - **Prologue [PROPOSED]:** visiting New York, she buys an old ring at a secondhand stall near the campus; it had been sold off with the belongings of the keepers' closed chapter house after its last bearer died. The moment she puts it on, the street shows its hidden side and a faded comes at her. The region's last keeper, who had been searching for the lost ring, finds her and takes her on: the ring has chosen her, and a traveler is what the keepers need. The chapter house becomes her hub. Who the ring's last bearer was: Q20.
  - **The hub [PROPOSED]:** an old keepers' chapter house (in Columbia, for example, a disused university club), where the last of the local keepers takes the hunter on. Other regions' hubs belong to that place's own keeping tradition.
- **Regions grow with the landmarks:** each new city or area that gets landmarks gets a region (a hub and its zones). The world map is the real map, and regions appear on it as they are made.
- **Production [PROPOSED]:** a realistic modern city is the costliest thing to build in this style. Reduced scale, a modular kit (streets, sidewalks, brownstones, campus brick-and-limestone facades, park paths) reused across zones, and only the landmark buildings modeled one by one. CC0 kits and scans first (Section 9). For a release, real names, logos, and other trademarks (a university's name and crest, for example) may need permission even where the buildings themselves can be shown; check before release.
- **First cut [PROPOSED]:** after the prototype, the Columbia region: the hub and one zone (College Walk and the main quad, holding the three prototype landmarks: the Alma Mater statue, the Columbia Lion statue, and the bookstore), replacing the PC quest list. Open questions: Q20.

### 6.8a Guardians wear artifacts [DECIDED 2026-12-01 by the student]

- **A Guardian is two tags and its artifacts [DECIDED 2026-12-01 by the student]:** a creature type (Beast, Undead, Construct, Elemental) and a nature (Metal, Mage, Earth; the list is open). Each type and each nature has four basic skills; a Guardian's pool is those eight and the skills of the artifacts it wears (up to two), and the in-game agent chooses each fight's four or five from that pool. The Columbia Lion is Beast + Metal, Alma Mater Undead + Mage, the Book Keeper Construct + Earth, the Origin Sage Elemental + Mage. Designing a new Guardian needs no new skill (Combat Spec 4.2).
- **One rule for both sides:** artifacts make a Guardian stronger exactly as they make the player stronger. Beyond its basic skills, every special skill and effect it has comes from the artifacts it wears, and the player who beats it takes one of them. So a Guardian's loot is what it wears, and an artifact's skill and effects are defined once, for whoever holds it.
- **The one exception:** the Book Keeper drops the Mortarboard and the Robe without wearing them.
- **Not always visible:** Alma Mater wears her Wreath and carries her Staff; the Origin Sage holds his Staff and Sword; the Columbia Lion's Fang and Pelt are counted as worn although the statue does not show them.
- **Why it scales:** a new Guardian is a body, a few pool skills and the artifacts it wears; a new artifact is designed once and at once gives a Guardian a skill and the player a reward. Rules and numbers: Combat Spec 5.3.

### 6.9 The boss and the ending (course build) [DECIDED 2026-12-01 by the student]

- **Why:** the course's Gold gate asks for a game played from its start to an ending. The full game has no ending (it grows like an MMORPG), so the course build ends with a boss, in the manner of a season boss.
- **Who:** the **Origin Sage**, the source of every artifact's power and the maker and first owner of the hunter's ring (this settles "the ring's owner" in Q20; the ring's *last bearer*, who died before the prologue, is someone else and still open). He is a seven-metre robed sage with a staff in his right hand and a sword in his left.
- **When:** he wakes before the main gate (the west end of College Walk, at Broadway, between Dodge and Pulitzer; the gate itself is built there from a photograph the student supplied) once the Alma Mater, the Columbia Lion and the Book Keeper have each been beaten once. The fight follows the Guardians' rules, in an arena twice as wide (Combat Spec 4.13), and the in-game agent sets him up as it does a Guardian.
- **Ending:** beating him shows the ending (he yields the ring to the hunter for good) and credits; the game then goes on, and he can be fought again.
- **His weapons [DECIDED 2026-12-01 by the student]:** a win gives his Staff or his Sword, both Mythic (Combat Spec 5.3): the Staff raises magic damage 30% and casts Holy Arrow; the Sword makes physical damage Holy, raises it 20%, and calls Judgement, twelve swords of light from the sky. Holy is a new element, doubled against the Undead. The Sage holds the same two items and uses their skills himself: a skill an item gives is defined once and works the same for whoever holds the item, player or Guardian (Combat Spec 5.3), which is how further Guardians and artifacts are meant to be added. These skills have a wind-up and can miss (Holy Arrow flies where it is aimed; each of Judgement's swords falls where the target stood a second earlier), and hit about as hard as Ultimate Slash in return.
- **Not in the course build [PROPOSED]:** a mechanic of his own beyond those two skills, a voice, and a cutscene.

## 7. Win, failure, and edge cases [PROPOSED]

- **Win:** Guardian HP reaches zero. The artifact is granted and stored on the account.
- **Failure:** player HP reaches zero or the attempt cap is reached. The quest stays unlocked; the player may retry.
- **Edge cases to specify before G2:**
  - Model timeout (over 3 s at fight start) or out-of-range setup → the default Guardian is used, the fight starts, and the fallback is recorded in the trace.
  - Model service unavailable → the default Guardian is used for every attempt and the session is flagged.
  - Player closes the PC client mid-fight → forfeit; the attempt is not counted **[DECIDED]** (Q6).
  - Check-in succeeds on mobile but the PC client does not show the quest → handoff failure; must be detectable in logs.
  - Duplicate check-in at the same landmark → no duplicate quest.

## 8. Dynamics and intended aesthetics

- **Intended dynamic:** public guides assume prerequisites (stats, skill levels, items, equipment). Here, a player at any strength, including a brand-new one, meets a Guardian tuned to them and can win a good artifact after a few attempts.
- **Risk to the dynamic:** if the Guardian always matches the challenger, gear may feel pointless and wins unearned, which conflicts with Pillar 2. Mitigated by giving each Guardian its own tuning range: open Guardians welcome newcomers, gated Guardians keep a floor that only stats and equipment overcome, so the best artifacts still require building a character. Checked with "I earned this" and "gear felt worth it" ratings.
- **Aesthetic targets:** challenge (mastery of a readable opponent), discovery (a place has something behind it), expression (my build, my tactic).

## 9. Controls and feedback [PROPOSED]

- **Mobile:** a light map game (Section 6.1): walk to a landmark, meet its dungeon entrance or NPC, confirm the unlock, and read the story card.
- **PC:** sign in, quest list (unlocked dungeons with their story cards; locked ones name the landmark to visit), equipment screen (owned artifacts, equip or unequip, the build's stats), and after a fight, back to the list; in combat, real-time inputs for movement or evasion, basic attack, skills, and artifact effects. Input scheme **[DECIDED, changed 2026-11-20]**: tab-target; skills on Q W E R (physical) and T F (magic); A toggles auto-attack; artifact skills on a six-slot bar (1, 2, 3, 4, C, V) whose order the player sets; right-click to move out of telegraphs. See [Combat Spec](combat-spec.md), Section 3.2.
- **Feedback the player must be able to read:** quest status, the Guardian's tell for the coming move, HP changes, their own skill cooldowns, and the reward.
- Presentation scope is the minimum needed for a fair test: readable tells come before visual polish.
- **Visual direction [DECIDED 2026-11-20]:**
  - **Equipment changes the character's look.** The player character is built from parts per slot, so every equipped artifact and general item is visible. [PROPOSED] Trinkets are too small to show and get no mesh; the other six slots (helm, armor, left hand, right hand, gloves, boots) do. Prototype need: a base look for each slot plus the six Columbia artifacts.
  - **Guardians are living statues**, finished in stone or bronze: Alma Mater a lich **[concept DECIDED 2026-11-23: "Verdigris Lich Scholar" turnaround]**: a tall skeletal scholar in verdigris bronze, a torn blue-green gown under a mantle draped over both shoulders, a laurel wreath with a small finial over hair gathered in a bun, glowing cyan eyes, a crowned sceptre in the right hand, a book hanging from the belt, and the owl perched on the sash (Section 6.7), the Columbia Lion a lion **[concept DECIDED 2026-11-23: "Ancient bronze lion guardian" sheet]**: a tall, lean, muscular lion in verdigris bronze standing square and roaring, a great mane of long flowing locks over the head, chest and shoulders, a laurel collar with a temple medallion on the chest, glowing cyan eyes, long curved claws, and a long tail ending in a flame-like tuft, the Book Keeper a golem among bookshelves **[concept DECIDED 2026-11-23: "Ancient marble book-keeper golem" sheet]**: a broad cream-marble golem whose chest is a great closed book with laurel reliefs and a keyhole lock, a small stern face under a laurel crest with an open book rising behind the head, temple-emblem pauldrons over stone-leaf tassets, fluted bracers, a belt of small leather books with a temple buckle and ribbon bookmarks, and legs like Ionic columns.
  - **Art style [DECIDED 2026-11-20]: realistic PBR** (Dark Souls-like), in URP. Stone and bronze statues suit it best. It is the costliest style for a modular, gear-showing character and its animations, so readability comes first: tells, telegraphs, and HP stay clear before any polish, and the graybox primitives remain the fallback until each model is in.
  - **Asset sources [DECIDED 2026-11-20]: CC0 first, paid only for gaps.** CC0 files can be committed to this public repository (`Assets/_Project/Art`), for example PBR stone, bronze, and floor materials and HDRIs from Poly Haven or ambientCG. Realistic modular characters and creature models are rarely CC0, so the player character and the three Guardians are paid Asset Store packages (approved 2026-11-20), kept in `Assets/ThirdParty/` (git-ignored, never committed); a fresh clone then lacks them and must still run on the graybox fallback. Every file's source and license is recorded in Section 12 before it is committed.

## 10. Content scope

| | |
|---|---|
| **Included [DECIDED]** | 3 Columbia landmarks (Alma Mater statue, Columbia Lion statue, Columbia bookstore), mobile visit unlock, one dungeon and one real-time **open** Guardian per landmark (changed 2026-11-19 from one), four artifact grades. One Guardian runs in two modes (scripted, adaptive) for the comparison. A gated variant is a stretch test, not a commitment. |
| **Excluded [DECIDED]** | Multiplayer / PvP, open world, paid unlocks, trading, additional dungeon environments. |
| **First cut [DECIDED]** | Simulate GPS visits; keep the unlock-to-combat loop. |
| **Full vision, not prototype scope** | Landmarks anywhere a player travels, each with a dungeon, Guardian, and artifacts themed on that place, collected over many trips. A present-day world that rebuilds the real places, a hub and zones per region (Section 6.8). A general-item economy (field drops, shops, crafting, events) with grades Standard to Masterpiece, classless crafting, and artifacts as the travel-only category above it (Section 6.6). Consumable artifacts. |
| **Hold fallback** | One simulated location, one playable Guardian encounter, both policies running under the same rules. |

## 11. Agent hypothesis and playtest question

- **Hypothesis:** tuning the Guardian's stats, skills, and strategy to the challenger lets players of different strength, including a brand-new one, each win within a few attempts, while the fight still feels fair and the artifact still feels earned.
- **Scripted baseline:** one fixed Guardian for everyone, with the same stats, skills, and strategy.
- **What the player loses with only the scripted baseline:** a new player meets a fight built for someone else's stats and gear. Public guides apply to everyone in the same way, and their prerequisites decide who can win.
- **Playtest question:** can players with different builds, including a new one, each win within a few attempts and still feel the win was earned?
- **Measures:**
  - *Attempts to first win:* starter versus geared build, in each mode, from combat logs.
  - *Clear-rate gap:* starter versus geared clear rate under one attempt cap, in each mode.
  - *Fairness and earned reward:* fairness, winnability, and "I earned this" ratings, and whether gear still feels worth it.
- **Design of the comparison:** counterbalance which mode a player sees first; a starter and a geared build; the same attempt cap in both modes; the same skill pool and reward rules.
- **Reading the result:** the adaptive mode should narrow the starter-versus-geared gap without closing it. If the gap closes completely, or "gear felt worth it" drops, the open Guardian's range is too wide and needs retuning. Across the full game, gear keeps its value through gated Guardians, which the prototype does not have to prove.
- **Thresholds [DECIDED]:** median attempts to first win ≤ 5 for both builds in adaptive mode; mean ≥ 4/5 on fairness and "I earned this"; geared testers' "gear felt worth it" no lower than in scripted mode. See [Combat Spec](combat-spec.md), Section 6.

## 12. References and attribution

| Reference | Specific moment or mechanic | Borrowed | Changed | Terms |
|---|---|---|---|---|
| *Pokémon GO* | PokéStop spin: a brief check-in at a real landmark | The short landmark interaction | The main encounter moves to PC; the visit only unlocks | Proprietary. Design reference only; no assets or code used. |
| *Dark Souls* | A boss telegraphs an attack and leaves a recovery opening | The readable tell and the opening after it | Stays real-time, but the fight is paced by basic attacks, skill cooldowns, and artifact effects in my own combat rules | Proprietary. Design reference only; no assets or code used. |

- Cover illustration in the pitch deck: AI-generated concept art created for the pitch.
- Prototype assets and code will be original or used under documented licenses, with terms recorded in this section before use. Asset log (source, license, where it lives):

  | Asset | Source | License | Location |
  |---|---|---|---|
  | StoneFloor (arena): *Monastery Stone Floor* by Amal Kumar, 1K maps | [Poly Haven](https://polyhaven.com/a/monastery_stone_floor) | CC0 | `Art/Materials/StoneFloor` |
  | OakWood (bookshelves): *Oak Wood Planks* by Dimitrios Savva, 1K maps | [Poly Haven](https://polyhaven.com/a/oak_wood_planks) | CC0 | `Art/Materials/OakWood` |
  | GolemStone (Book Keeper): *Rock 030*, 1K maps | [ambientCG](https://ambientcg.com/view?id=Rock030) | CC0 | `Art/Materials/GolemStone` |
  | AgedBronze (Alma Mater until 2026-11-23; kept for later use): *Metal 017*, 1K maps | [ambientCG](https://ambientcg.com/view?id=Metal017) | CC0 | `Art/Materials/AgedBronze` |
  | DarkBronze (Columbia Lion): *Metal 013*, 1K maps | [ambientCG](https://ambientcg.com/view?id=Metal013) | CC0 | `Art/Materials/DarkBronze` |
  | Verdigris (Alma Mater, from 2026-11-23): *Metal 058 C*, 1K maps | [ambientCG](https://ambientcg.com/view?id=Metal058C) | CC0 | `Art/Materials/Verdigris` |
  | Campus surface textures (2026-12-01): *Grass 001* (lawns), *Paving Stones 130* (the walks' hexagonal pavers), *Paving Stones 092* (Low Plaza's brick), *Bricks 059* (brick walls), *Concrete 034* (concrete and, with block joints drawn on it, limestone walls); 1K colour and normal maps | [ambientCG](https://ambientcg.com) (Grass001, PavingStones130, PavingStones092, Bricks059, Concrete034) | CC0 | `StreamingAssets/campus` (colour maps reworked for use: the ground's as mid-grey detail maps laid over the campus map, the walls' as grey maps tinted by each building's colour) |
  | Guardian animation clips (2026-12-01): *Mage Animation Pack* by Studio9CG (humanoid clips; used on the Alma Mater lich and the Origin Sage) and *Giant Golem AnimSet* by wemakethegame (humanoid clips; used on the Book Keeper) | Unity Asset Store, bought by the student | Unity Asset Store EULA (may be used in the game; the files may not be redistributed, so they are not in this repository) | `Assets/ThirdParty/MageAnimationPack`, `Assets/ThirdParty/Gient_Golem_AnimSet` (git-ignored; only the clips in use are installed); the clips in use are listed in `Art/GuardianClips_<guardian>.asset` |
  | Player animation clips (2026-12-01): *Frank Dual Sword* by Frank climax, 87 humanoid clips (idle, run, combos, skills, evade, hits, death) | Unity Asset Store, bought by the student | Unity Asset Store EULA (may be used in the game; the files may not be redistributed, so they are not in this repository) | `Assets/ThirdParty/Frank_RPG_Dual` (git-ignored); the clips in use are listed in `Art/PlayerClips.asset` |
  | Guardian blockouts (lich, lion, golem; procedural reference, no longer exported) | Original, built from primitives by `tools/blender/guardian_blockouts.py` in Blender 5.3 | Original (this project) | `tools/blender` |
  | Guardian models and texture sets (Alma Mater, Columbia Lion, Book Keeper; 2026-11-23) | Generated with Tripo AI image-to-3D from this project's own AI concept sheets, then decimated to 80k triangles, scaled, and exported by `tools/blender/prepare_generated.py`; raw generations kept locally in `art_source/generated` (not in git) | Tripo terms of the generating account (commercial use needs a paid plan; confirm before release) | `Art/Models/Guardians`, `Art/Materials/{AlmaMater,ColumbiaLion,BookKeeper}` |
  | Player model and texture set (the hunter; 2026-11-23) | Generated with Tripo AI image-to-3D from the front view of this project's own AI three-view sheet (the unarmed version: no scarf, weapons or spell orb; the orb was painted out of the front view before generation), decimated to 60k triangles by `tools/blender/prepare_generated.py`, rigged by `tools/blender/rig_guardians.py` (21 bones); raw generation and the sheet kept locally in `art_source/generated` (not in git) | Tripo terms of the generating account (commercial use needs a paid plan; confirm before release) | `Art/Models/Player`, `Art/Materials/Player` |
  | Columbia Lion's Fang model and texture set (2026-11-23) | Generated with Tripo AI image-to-3D from this project's own AI design sheet (the main view, with the title and insets painted out), decimated to 16k triangles and posed in the player's hand by `tools/blender/prepare_artifact.py`; raw generation and the sheet kept locally in `art_source/generated` (not in git) | Tripo terms of the generating account (commercial use needs a paid plan; confirm before release) | `Art/Models/Artifacts`, `Art/Materials/ColumbiaLionsFang` |
  | The Origin Sage, his staff and his sword: models and texture sets (2026-12-01) | Generated with Tripo AI image-to-3D from three design images the student made (the Sage in a T-pose, the astrolabe staff, the longsword); decimated, rigged and posed with `tools/blender/prepare_generated.py`, `rig_guardians.py` and `prepare_artifact.py` | Student's designs; Tripo output under the student's Tripo plan | `Art/Models/Guardians/origin_sage.fbx`; `Art/Models/Artifacts/sage_staff.fbx`, `sage_sword.fbx` (the player's, posed in her hand) and `boss_sage_staff.fbx`, `boss_sage_sword.fbx` (his, at his size); `Art/Materials/OriginSage`, `SageStaff`, `SageSword`; icons `StreamingAssets/icons/sage_staff.png`, `sage_sword.png` (cut from the design images) |
  | Columbia Lion's Pelt model, texture set and icon (2026-11-30) | Generated with Tripo AI image-to-3D from the main view of the student's own design sheet (the title and the second view cropped off); decimated to 20k triangles, fitted over the player's head as a hood (her face in the open jaws, the mane to her shoulders), the lining buried in her head cut away, and skinned to her head, neck, shoulders and chest with smoothed weights by `tools/blender/prepare_clothing.py`, so that it bends like a hide although it is drawn as bronze; the icon is cut out of the same view. Sheet and raw generation kept locally in `art_source/generated` (not in git) | Original (this project); generated output | `Art/Models/Artifacts/columbia_lions_pelt.fbx`, `Art/Materials/ColumbiaLionsPelt`, `StreamingAssets/icons/columbia_lions_pelt.png` |
  | Staff of Alma Mater model, texture set and icon (2026-11-30) | Generated with Tripo AI image-to-3D from the student's own design sheet (*Alma's Eternal Wisdom*), with the title and the inset painted out; decimated to 20k triangles, sized to 1.55 m and posed upright in the player's right hand by `tools/blender/prepare_artifact.py`; the equipment icon is cut out of the same image. The sheet, the cleaned image and the raw generation are kept locally in `art_source/generated` (not in git) | Original (this project); generated output | `Art/Models/Artifacts/staff_of_alma_mater.fbx`, `Art/Materials/StaffOfAlmaMater`, `StreamingAssets/icons/staff_of_alma_mater.png` |
  | Starter gear models and texture sets: Hunter's Dagger, Hunter's Vest, Hunter's Boots (2026-11-30) | Generated with Tripo AI image-to-3D from the student's own design images (one per item; kept locally in `art_source/generated` with the raw generations, not in git). The dagger is decimated to 8k triangles and posed in the player's hand by `tools/blender/prepare_artifact.py`; the vest (14k) and the boots (7k each, the right one mirrored) are fitted to the player's body, given her bone weights, and exported skinned to her skeleton by `tools/blender/prepare_clothing.py` | Original (this project); generated output | `Art/Models/Artifacts/hunters_*.fbx`, `Art/Materials/HuntersDagger`, `HuntersVest`, `HuntersBoots`; equipment-screen icons cut out of the same design images (256 px, backdrop removed): `StreamingAssets/icons/hunters_*.png` |
  | Columbia Blue Robe cape and texture (2026-11-23) | Mesh, rig and UVs built procedurally in Blender by `tools/blender/make_cape.py`; base colour cropped from this project's own AI commencement-regalia design sheet (back view, projected onto the cape) with a painted lining patch; the sheet kept locally in `art_source/generated` (not in git) | Project-made; the sheet is from the project's AI image generation | `Art/Models/Artifacts`, `Art/Materials/ColumbiaBlueRobe` |
- **Columbia names and landmarks** (Alma Mater, the Columbia Lion, the bookstore, Columbia blue) are used for the class prototype only. A public release needs the university's permission or replacement content.
- **Concepts considered before this one:**
  - *AI Mafia* — simpler to prototype; set aside because The Artifacts connects real-world discovery with RPG progression.
  - *Conducting game* — the player conducts with a trackpad or mouse, shaping each part's dynamics (forte / piano) and nudging the rhythm, with an AI agent evaluating the performance. Set aside for two reasons: music licensing, and, even with rights cleared, the cost of obtaining a separate line for every instrument part.

## 13. Open questions

| # | Question | Needed by | Deciding role |
|---|---|---|---|
| Q1 | Engine / stack for the PC client, the mobile check-in, and the shared account store — **Resolved 2026-11-16:** Unity 6.3 LTS; backend Unity Gaming Services | Before first prototype task | Tech Lead recommends; I decide |
| Q2 | Check-in radius, cooldown, and how much anti-spoofing the prototype needs | Before mobile check-in task | Tech Lead / Design Lead |
| Q3 | ~~Skill lists, cooldown lengths, stats, artifact effects, and the input scheme for the two builds~~ **Resolved 2026-11-16** in the [Combat Spec](combat-spec.md) | Before combat implementation | Design Lead |
| Q4 | ~~Attempt cap and target fight length in seconds (budget assumes up to 10 attempts per session)~~ **Resolved 2026-11-16** in the [Combat Spec](combat-spec.md) | Before combat implementation | Design Lead |
| Q5 | ~~Drop table for four rarity tiers; whether rarity changes power or only variety~~ **Resolved 2026-11-16** in the [Combat Spec](combat-spec.md) | Before G2 playtest | Design Lead |
| Q6 | ~~Mid-fight disconnect: resume or forfeit~~ **Resolved 2026-11-16** in the [Combat Spec](combat-spec.md) | Before G2 playtest | Design Lead / Tech Lead |
| Q7 | ~~How many attempts count as "a few", and the fairness and earned-reward thresholds~~ **Resolved 2026-11-16** in the [Combat Spec](combat-spec.md) | Before the first comparison playtest | Design Lead / BI |
| Q9 | ~~Runtime model for the Guardian (budget uses planning rates)~~ **Resolved 2026-11-16:** Claude Haiku 5.5 (Configuration Document 2.7) | Before adaptive policy task | Tech Lead recommends; I decide |
| Q10 | ~~Which 2–3 landmarks, and whether any are indoors (GPS accuracy)~~ **Resolved 2026-11-19:** Alma Mater statue, Columbia Lion statue, Columbia bookstore. The bookstore is indoors, so GPS there is unreliable; the prototype may simulate visits (Section 6.1) | Before mobile check-in task | Design Lead |
| Q11 | ~~Stat tiers, skill pool, strategy list, and the allowed tuning range per challenger strength~~ **Resolved 2026-11-16** in the [Combat Spec](combat-spec.md) | Before adaptive Guardian task | Design Lead |
| Q12 | ~~General-item grade ladder and stat budgets~~ **Resolved 2026-11-19:** Standard 5, Fine 10, Superior 15, Masterpiece 20–23 points per item, capped so the strongest hit takes at most half of T1 HP (Section 6.6) | Before item data is authored beyond the prototype artifacts | Design Lead |
| Q13 | ~~Which general-item sources the prototype builds, and whether the test builds are redefined around general gear~~ **Resolved 2026-11-17:** no sources built; general gear only as a fixed test-build loadout (Section 6.6) | Before G2 playtest | Design Lead / Producer |
| Q14 | A power budget per artifact grade (artifacts are exempt from the general burst cap, 2026-11-19). Decided: traits are data built from shared parts (Combat Spec 5.4), skill keys by slot (3.2), Guardian Def and Res, no evasion, "always hit" means arena-wide range (2026-11-17); trait range per grade, statuses interrupt tells, per-Guardian status immunities (2026-11-18); multiplicative stats capped at ×2 per artifact, creature-type conditional traits, prototype Guardian is a Construct, traits for the four Relic and Heirloom artifacts (2026-11-19) | Before the next combat content pass | Design Lead |
| Q15 | Prototype content for the five new slots (helm, gloves, boots, left hand, second trinket): artifacts, the fixed general-gear loadout, and the rebalance they need (tier HP, damage, and Def/Res were set by bot simulation on 2026-11-19, Combat Spec 4.1 and 4.7; still open: the fixed general-gear loadout, gear-score bands, content for the new slots, the Combat Spec 4.7 outcome table) | Before the next combat content pass | Design Lead |
| Q16 | ~~Which of the three Guardians hosts the scripted-versus-adaptive comparison~~ **Resolved 2026-11-19:** the Columbia Lion | Before the first comparison playtest | Design Lead |
| Q17 | ~~Formulas for the new stats, damage types, mana, and which stats the prototype implements~~ **Resolved 2026-11-19:** ratings as value / (value + 100), physical and magic damage per skill, crits ×1.5, one learned magic skill (Lightning Bolt, key 5); all nine stats implemented (Combat Spec 2, 3) | Before the artifact list is replaced | Design Lead |
| Q18 | ~~One lore-based mechanic for each Columbia Guardian, and how its hint is delivered~~ **Resolved 2026-11-20:** the Book Keeper (burning bookshelves cause Fear) and Alma Mater (the hidden owl takes double damage) have one, Section 6.7; the Columbia Lion is a combat-sense fight. Hint delivery (story card, in-fight cue) is still [PROPOSED] | Before the next combat content pass | Design Lead |
| Q19 | Level curve and cap, general-item drop rates, and crafting times that keep a month of 10-hour days below a month of 2-hour days plus one trip (Section 6.6, monthly balance rule); a point value for traits (artifact budgets set 2026-11-28) | When levels and general items are designed | Design Lead |
| Q20 | The world outside combat (Section 6.8): the hidden layer's name (working name *the Echo*), the ring's name, the ring's last bearer, and the rest of the lore (memory held by wards, direction set 2026-11-28), the hub's place and look, which districts become the Columbia zones and at what scale, field monster designs, and whether the hub and first zone enter the prototype or wait until after it | Before world art and level work | Design Lead |
