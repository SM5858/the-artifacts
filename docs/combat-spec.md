# The Artifacts — Combat Spec

**Status: Decided (2026-11-16).** Answers GDD Q3, Q4, Q5, Q6, Q7 and Q11 for the prototype. Nothing here is implemented or playtested yet; numbers are expected to change after the first playtest.
Labels as in the GDD: **[DECIDED]** chosen by me as Design Lead; **[OPEN]** unresolved. All numbers here were approved on 2026-11-16 and will be retuned from playtest data.

## 1. Framing [DECIDED 2026-11-16]

| Choice | Decision | Why |
|---|---|---|
| Control scheme | **Tab-target + click-to-move evasion** (changed 2026-11-17 from WASD). The Guardian is auto-targeted; skills are on a hotbar; the player avoids telegraphed attacks by right-clicking out of their marked area. No dodge roll. | Simplest to build; puts the weight on build choices and reading tells (Pillars 2, 3). |
| Player character | **One melee class.** | Fighting at the Guardian's feet makes tell → move → strike in the opening the clearest. |
| Fight length target | **90–120 s** per attempt. (2026-12-14: not met; bot fights at T1 end in 30 to 50 s after that day's changes, 38 to 64 s before. The target is the student's to restate.) | Two or three passes through the Guardian's pattern; 10 attempts fit one 20–30 min playtest session. |
| Rarity | **Power and variety.** Higher rarity gives larger stats and adds a unique effect. | Keeps "gear felt worth it" measurable. |

## 2. Rules [DECIDED 2026-11-16]

- **Stat ratings [DECIDED 2026-11-19]:** Def, Res, Agility, and Precision turn into a percent as *value / (value + 100)*: 25 → 20%, 100 → 50%, 400 → 80%, never 100%. This holds for players and Guardians.
- **Damage types [DECIDED 2026-11-19]:** every skill, the player's and the Guardian's, is **physical** or **magic**. Def reduces physical damage, Res reduces magic damage.
- **Damage dealt by the player** = skill coefficient × Strength (physical) or Intelligence (magic) × (1 − the Guardian's Def or Res rating). This applies to all player damage, reflected damage included (reflects count as physical). The Guardian has no evasion stat.
- **Critical hits [DECIDED 2026-11-19]:** a player attack crits with chance = Precision rating and deals **×1.5**. Reflects never crit. Guardians do not crit.
- **Opening [DECIDED 2026-11-19]:** while the Guardian recovers after a skill (its recovery window, 1.0–2.0 s), player attacks get **+50 percentage points** of crit chance (capped at 100%). This replaced Punish: every attack can use the opening, so no skill slot sits unused.
- **Damage taken by the player** = base damage × (1 − the player's Def or Res rating). Tiers do not scale damage; they scale tell times (Section 4.1) **[DECIDED 2026-11-19]**.
- **Cooldowns:** every ability cooldown is shortened by the Agility rating.
- **Global cooldown (GCD):** **0.25 s** after any hotbar skill **[DECIDED 2026-12-14 by the student after a playtest: the 1.0 s it was before got in the way (a tester could not Evade and then cast Fire Bolt at once); 0.2 to 0.3 s, only so that two buttons pressed together are not both taken at once]**. Nothing is held for later: a press inside the wait is refused. One of her own skills is also refused, as "busy" (shown as "Wait: she is still striking"), while a dash or blows of hers are still to land (Ultimate Slash, Lunge's leap, a dash-in, an auto-attack's dash-in too). Evade stays off the wait (it is refused only while she is committed to a dash or to blows still to land), and an item's skill is held neither by the wait nor by "busy".
- **Movement:** run speed 7 m/s × (1 + Speed / 100). Turning and moving never stop auto-attack, but attacking requires melee range (≤ 3 m).
- **Dash-in [DECIDED 2026-11-23]:** a melee attack (Double Strike or a due auto-attack swing) used out of melee range but within **8 m** of the Guardian's body dashes the player in at 25 m/s and lands on arrival, 2.5 m from the body. The GCD starts when the dash starts and starts again when the attack lands, so after Double Strike's dash-in a key is refused as "gcd" (without a notice) until 0.25 s after the landing; during Lunge's leap and an auto-attack's dash-in, which start no such wait, it is the "busy" rule that refuses her skills (found by QA, 2026-12-14). The cooldown starts when the attack lands, and movement input is ignored during the dash. Auto-attack dashes in only while the player stands still (no movement input) and the Guardian is not telegraphing, so it never pulls a dodging player into a telegraph. A dash that has not arrived after 0.6 s is called off. Beyond 8 m the attack is rejected ("range"). Added after playtesting: landing melee hits from exactly 3 m was too hard.
- **Stagger [DECIDED 2026-11-23]:** a direct hit staggers the Guardian (auto 0.4 s, each Double Strike hit 0.4 s, Lunge 0.7 s, Overpower 1.0 s, bolts 0.4 s; reflects and other indirect damage do not). While staggered it does not chase, auto-attack (its swing timer waits too), or start a skill; a skill whose time came starts as soon as the stagger ends, and a combo's second skill waits for it. Staggers do not stack: a longer one replaces a shorter one. A tell cannot be staggered (the Guardian is committed to a telegraphed skill; only a status interrupts a tell, Section 4.5), and neither can an incapacitated Guardian. A Guardian guard stance or damage immunity, if added, will also block stagger. The sandbox shows it with a white hit flash, the Guardian held recoiling and shaking, and a STAGGERED bar.
- **Telegraphs:** every Guardian skill shows its area on the ground for its full tell time; the area is fixed when the tell starts.
- **No fight timer.** A fight ends only when either side's HP reaches zero. The closing rift (4.11) makes a long fight a losing one for the player.

## 3. Player

### 3.1 Stats

The nine stats are defined in GDD Section 6.2. In combat:

| Stat | Meaning |
|---|---|
| HP | Health. No regeneration in a fight. |
| MP | Mana for learned magic skills; regenerates 2 MP/s. Artifact skills cost no mana. |
| Strength | Scales physical damage. |
| Intelligence | Scales magic damage. |
| Agility | Cooldown reduction (rating). |
| Def | Physical damage reduction (rating). |
| Res | Magic damage reduction (rating). |
| Precision | Critical-hit chance (rating). |
| Speed | Run speed +Speed%. Raised only by artifacts and crafted items. |

### 3.2 Abilities (same for both builds)

Both builds use the same abilities, so a tester learns one control scheme. The builds differ only in stats and artifacts. Keys Q W E R are physical; T and F are learned magic skills. Key layout changed on 2026-11-20 after a sandbox playtest (skills had been on 1–6).

| Key | Ability | Cooldown | Effect | Intent |
|---|---|---|---|---|
| A | Auto-attack (toggle) **[DECIDED 2026-11-20]** | 2.0 s swing | 1.0 × Strength while in range. Off at the start of a fight; A turns it on or off. Moving does not stop it (Section 2). Dashes in from up to 8 m while standing (Section 2) | commit |
| Q | Double Strike **[DECIDED 2026-11-25; replaced Heavy Strike]** | 6 s | Two quick cuts, 1.25 × Strength each (2.5 × in all, as Heavy Strike), the second 0.25 s after the first; each can crit and staggers. She holds her ground between them. Dashes in from up to 8 m (Section 2) | commit |
| W | Evade **[DECIDED 2026-11-28; replaced Guard]** | 7 s | A 7 m dash over 0.22 s in the move direction (away from the Guardian when standing); untouchable while it lasts; breaks a slow or root; off the GCD. The student found Guard was almost never used. Guard stays in the engine (traits refer to it) without a key. | escape |
| E | Lunge **[leap DECIDED 2026-11-25; longer and higher 2026-11-28]** | 10 s | A leap up to 12 m toward the Guardian over 0.75 s, rising above the Guardian's head and cutting down onto it (PC presentation, 2026-11-28) (no longer an instant jump), cutting down as she lands: 1.0 × Strength if the Guardian is in melee range on landing. Movement is ignored in the air | switch tactics (re-engage after evading) |
| R | Ultimate Slash **[DECIDED 2026-11-28; replaced Overpower]** | 20 s (30 s until 2026-12-14) | Only while the Guardian is open (it glows green: recovering from a skill, or the Book Keeper's fear) and within 8 m of its body. She blinks around it and strikes 12 times, 0.09 s apart (about 1 s), 1.0 × Strength each (12 × in all; Overpower was 8 ×); untouchable meanwhile; every hit counts as in an opening (+50% crit) and staggers 0.3 s. | situational burst |
| T | Lightning Bolt **[reworked 2026-11-28; centred on the player the same day]** | 6 s | Magic: 130 + 1.6 × Intelligence (100 + 1.25 × until 2026-12-14) to everything within 7 m of the player, instantly (electricity bursts out from her; no aim); costs 20 MP. Weaker than Fire Bolt; needs her within 7 m of the Guardian's body. Sets off lightning lore targets in the circle. | wide, close |
| F | Fire Bolt **[reworked 2026-11-28; damage raised 2026-12-06]** | 8 s | Magic: 450 + 7.8 × Intelligence (350 + 6 × until 2026-12-14; 180 + 2.5 × until 2026-12-06: a spell that can miss hits harder than a blow that cannot). A fireball (0.9 m radius) flies straight along the aimed line at 26 m/s up to 25 m and hits the first thing in its path, so a bad aim misses; costs 30 MP. Aimed at a bookshelf it flies to the shelf (GDD 6.7). | strong, skill shot |
| item | Mana Bolt **[DECIDED 2026-11-30 by the student; numbers proposed; since 2026-12-06, on the student's call, not an ability of hers but the skill of the Hunter's Charm (3.3), so it costs no MP and sits on the button the Charm is given]** | 3 s | Magic: 60 + 1.0 × Intelligence. A bolt of plain mana flies after the Guardian at 30 m/s from any distance: no aim, it follows its target and always lands (a structure in the way stops it). No element, so lore targets ignore it; no stagger; no MP. A small sure blow between her other skills, for a fighter as for a caster. | weak, sure |
| Right-click (or Ctrl+click on a trackpad) | Move | — | Run to the clicked point (hold to steer); walk out of telegraphed areas | evade |

**Artifact skill bar [DECIDED 2026-11-20]** (replaces the per-slot keys of 2026-11-17). A skill granted by an equipped artifact (GDD Section 6.6) sits in one of six bar slots; since 2026-12-07 four of them have a button (1, 2, 3, 4; see Skill buttons below). The player chooses which artifact skill goes in which slot (in the sandbox: click two slots to swap them); by default the skills fill the bar in equip order. With more than six artifact skills equipped, only the six on the bar can be used, so choosing them is part of the build. An empty slot does nothing. Equipment skills cost no MP and neither need nor trigger the GCD **[DECIDED 2026-11-19]**, so a defensive one can be used in reaction to a tell.

**Skill buttons [DECIDED 2026-11-30 by the student]:** there are twelve skill buttons, Q W E R T F and 1 2 3 4 C V, and the player chooses which skill each one casts: her six abilities and her equipped artifacts' skills share them. By default the abilities are on Q W E R T F and artifact skills start at 1. On campus the skill window (K) shows the buttons; dragging a skill onto a button puts it there for the next fight, and the skill that was on that button takes the one it came from, so no skill is ever left without a button. The layout is saved with the account. Rearranging the bar during a fight (clicking two slots) is gone. The auto-attack toggle stays on A. **Ten buttons, each kind on its own [DECIDED 2026-12-07 by the student]:** the buttons are fixed for now at Q W E R T F for her own skills (R for one ultimate) and 1 2 3 4 for her items' skills; C and V are gone, and neither kind goes on the other's buttons. She has more skills than buttons, so a skill set is a choice: Frost Field starts off the buttons, and to bring it she drags it onto one of Q W E T F, and the skill that was there comes off (the skill window lists the skills on no button). A layout saved under the earlier rules is mended when it is read. More buttons may come when there are many more skills.

**Ultimates and the R button [DECIDED 2026-12-06 by the student]:** a skill is an ultimate or it is not (`PlayerRules.Ultimates`: Ultimate Slash and Meteor; no artifact's skill), and the **R button takes one ultimate and nothing else**: another skill cannot be dropped on R, and an ultimate cannot be put on any other button, so she brings one ultimate to a fight. The one she has not chosen waits off the buttons, in the skill window's row "Not on a button"; dragging it onto R takes the other's place. Ultimate Slash is on R until she chooses. A layout saved before these rules is mended on reading (a skill on R goes to a free button, an ultimate elsewhere comes off).

**Meteor [DECIDED 2026-12-06 by the student: the magic ultimate, of fire; how it works and the numbers are proposed; drawn since the same day, the student finding the first effect too weak, with a bought effect where the project has the pack: a rune of fire on the marked spot and a pillar of fire as it lands]:** hold its button to see the blast's circle under the mouse, release to mark the spot (no farther than 25 m). Two seconds later a meteor falls there: **400 + 12 × Intelligence** (magic, fire; no crit) to the Guardian if its body is within the 5 m circle, and nothing if it has walked out; a hit staggers it 1 s. The struck ground burns 4 s: every 0.5 s the Guardian standing on it takes 0.25 × Intelligence. Costs 50 MP; **15 s cooldown** (30 s until 2026-12-14). **[DECIDED 2026-12-14 by the student: landing an ultimate is fun and a fight allowed about two, so both come round sooner, Ultimate Slash every 20 s; and Meteor sooner than the blade's, which cannot miss while this one can. The numbers are proposed; at 2 MP a second its 50 MP, not its cooldown, is what limits a caster without mana regeneration.]** It can be called at any time and she is not protected meanwhile. Fire lore targets in the blast are set off (the Book Keeper's shelves). Against Ultimate Slash: that one needs the Guardian's opening and to be within 8 m, cannot miss, and makes her untouchable; this one needs mana and a right guess of where the Guardian will be. With the best general items it stays under the burst cap (GDD 6.6), checked in CI.

**Frost Field [DECIDED 2026-12-06 by the student: built; how it works and the numbers are proposed]:** hold its button (it starts off the buttons; she gives up one of Q W E T F for it, and the staff's training has it in Lunge's place) to see the field's circle under the mouse, release to mark the spot (no farther than 20 m; under the Guardian without an aim). The ground freezes at once, 7.5 m in radius, for 5 s, and a Guardian standing on it **walks at 30% of its speed** (half until 2026-12-07; the student found the Echo still closed quickly over the ice, and at 30% it covers the field's 7.5 m radius in the field's five seconds); its skills, a charge included, are not slowed. It does no damage and has no element. 20 MP, 14 s cooldown (`PlayerRules.FrostField*`). It is the caster's way of keeping distance, and of holding the Guardian where a Meteor is about to fall: a test shows a Guardian walking after her leaves a Meteor's circle within its two seconds, and does not when the ground was frozen first. The bot comparison below does not use it. The agent sees it as `frost_field` among her abilities. **Wider [DECIDED 2026-12-07 by the student]:** its radius is 7.5 m, up from 5 m, which the student found too small to hold the Echo long enough to land a Fire Bolt from afar.

**Repel [DECIDED 2026-12-07 by the student: a skill that pushes the Guardian away, so that a caster's set need not keep a melee skill; its name, how it works and its numbers are proposed]:** a burst of force from her, at once: a Guardian within **6 m** of her slides **9 m** straight away from her over 0.3 s (no farther than the arena's wall) and neither walks nor starts a skill while it slides. No damage; 15 MP; 12 s cooldown; on the global cooldown. A Guardian in the tell of a skill has braced and one that is bound is held: neither is moved, and the skill is refused ("braced", "bound", or "range") before it is spent, so it is not a way to break off an attack. It starts off the buttons like Frost Field; the caster's set that comes with choosing the staff after the training (and the staff's part of the training) has it in Double Strike's place: Q Repel, W Evade, E Frost Field, R Meteor, T Lightning, F Fire Bolt. The training's lesson "Fight from afar" asks for it once. With a staff it uses the plain casting move for now.

**Walls in the way [DECIDED 2026-12-07 by the student]:** in a fight on the campus, a building's piece, what is left of a cut building outside the arena, or a prop that stands on the line from the camera to her or to the Guardian is drawn see-through (about a fifth as solid, fading over a fifth of a second) and solid again when it no longer does. Only the drawing changes: the wall still blocks the way and can still be broken (CampusHub.SeeThrough.cs).

**Passive skill [DECIDED 2026-12-06 by the student: one slot, and the three; numbers and exclusions proposed]:** she has one passive skill at a time, chosen in the skill window (all three from the start; none until she chooses), saved with the account.

| Passive | Effect | For |
|---|---|---|
| Meditation | All her mana regeneration, her own and her items', × 1.5 | a caster |
| Mana Vamp | Each melee hit that lands gives 4 MP | blade and spell together |
| Momentum | Each melee hit that lands takes 0.5 s off every running cooldown (abilities and item skills), except an ultimate's | a fighter |

A melee hit here is an auto-attack, each of Double Strike's cuts, or Lunge; Ultimate Slash's twelve blows do not count.

**Mana regeneration from items [DECIDED 2026-12-06 by the student: items for magic regenerate mana]:** an item may regenerate mana (MP a second, on top of her own 2). The Hunter's Staff gives 2, the Scholar's Staff and the Staff of the Origin Sage 3 each. In the item budget 1 MP a second costs 2 points (proposed).

**Melee and magic are not mirrors [DECIDED 2026-12-06 by the student]:** the auto-attack is the same blow whatever she holds (a staff is swung, by Strength), so a caster leans on her spells. Melee is limited by cooldowns, lands for sure in reach, and comes in small, frequent blows; magic is limited by mana, mostly has to be aimed, and comes in large, rare ones. The passives and the mana an item regenerates are what let a player mix the two.

**After 2026-12-14 (the 0.25 s wait, T1 4,200 and T2 5,600 HP; the same bot, not a playtest), damage a second:** starter at T1: fighter 118, caster 151 / 111 / 94; with artifacts at T2: fighter 180, caster 270 / 214 / 175 (aim 100% / 70% / 50%). The table below was measured with the 1 s wait and the old HP.

**Caster beside fighter (bot, 2026-12-06; `CasterBotTests`, the Bronze Lion, 0.6 s reaction, 30% of telegraphs missed, five fights each):** damage a second, the caster's by the share of her aimed spells that are aimed well. Not a playtest.

| Build | Fighter (Momentum) | Caster (Meditation), aim 100% / 70% / 50% |
|---|---|---|
| Starter gear, T1 | 108 | 120 / 84 / 67 |
| Artifacts (Fang and Robe; the Scholar's Staff), T2 | 166 | 252 / 169 / 149 |

### 3.3 Test builds

| | Starter | Geared |
|---|---|---|
| HP | 1000 | 1400 |
| MP | 100 | 130 |
| Strength | 40 | 60 |
| Intelligence | 40 | 40 |
| Def | 0 (0%) | 8 (7.4%) |
| Res | 0 (0%) | 24 (19.4%) |
| Precision | 0 (0%) | 12 (10.7% crit) |
| Agility, Speed | 0 | 0 |
| Artifacts | none | Wreath of Alma Mater, Columbia Lion's Fang, Columbia Blue Robe (Section 5.3) |
| Gear score | 0 | 7 (6 until 2026-11-30, when the Wreath became an Heirloom) |
| Expected DPS (ideal / realistic 70% uptime) | 54 / 38 | recompute in Q15 |

**Starter gear [DECIDED 2026-11-30 by the student] (GDD 6.6):** every account owns three **Standard general items** from the start (5 points each, no trait), so nobody has to fight bare-handed before the full game's tutorial exists to hand them out. They are **owned, not worn**: the player puts them on from the equipment page. **Hunter's Charm [DECIDED 2026-12-06 by the student: an item given to every new account that holds Mana Bolt; its name, slot and stats are proposed]:** a fifth starter item, a Standard general item for a trinket slot (+50 MP) whose skill is Mana Bolt (3 s cooldown, no MP, as every item's skill). It is the one starter item with a trait; as a general item it does not move the Guardian's tier. Accounts made before it are handed it once. With it in every build the bot comparison of 2026-12-06 moved: starter fighter 118 damage a second at T1, starter caster 149 / 119 / 83 at 100 / 70 / 50% aim (the free bolt and the 50 MP help the caster more); the numbers have not been retuned. **The weapons are the trainings' gifts [DECIDED 2026-12-06 by the student]:** a new account now starts with the vest, the boots and the Charm only. Each training lends its weapon and, finished, gives it to keep (`Progress.GrantTrainingWeapon`: the Hunter's Dagger for the blade's, the Hunter's Staff for the staff's; it goes into her hand if that is empty), with a message that it is a gift. A training skipped or left gives nothing, so a player who never finishes one fights bare-handed. Accounts keep the weapons they were handed before this. **Buttons [DECIDED 2026-12-06 by the student]:** her own skills take Q W E R T F and then C and V (Frost Field starts on C); the number keys 1 to 4 are for her items' skills (the Charm's Mana Bolt starts on 1). She may still drag any skill to any button but R. Since 2026-12-07 the one training gives both weapons at its end (`Progress.GrantTrainingWeapons`), and the one she chooses there goes into her hand.

| Item | Slot | Stats |
|---|---|---|
| Hunter's Dagger | right hand | +5 Strength |
| Hunter's Vest | armor | +50 HP |
| Hunter's Boots | boots | +5 Def |
| Hunter's Staff (2026-12-06) | right hand (a staff: held and swung as one) | +1 Intelligence, regenerates 2 MP a second |

**Main hand and off hand [DECIDED 2026-12-01 by the student]:** her right hand holds her main weapon, her left an off-hand weapon. Any weapon can be the main one. Only some kinds can be off-hand: a dagger, a one-handed sword, a shield, or a magic off-hand (a tome, an orb); a staff, for one, cannot (`WeaponKind`, `ArtifactDef.CanOffHand`). A single weapon is always in her right hand: the off-hand slot takes an item only beside a main weapon, and when the main weapon comes off, an off-hand weapon moves to the right hand (a shield, tome or orb, which can never be a main weapon, comes off with it). Both items count (the Fang with the Hunter's Dagger: +25 Strength in all). Today's weapons: the Hunter's Dagger and the Lion's Fang are daggers, the Staff of Alma Mater a staff; no sword, shield, tome or orb exists yet. On the equipment page a weapon dropped on the main hand becomes the main weapon and the one it replaces moves to the off hand if it may; dropping the main weapon on the off hand swaps the two when both can lead; a click puts a weapon on with the higher grade leading.

They are not artifacts: they add nothing to the gear score (a new account stays in the T1–T3 range, 4.6), are in no loot pool, and are not listed to the Guardian agent (their stats are in the totals it sees). A slot holds one item, so the tunic shares the armor slot with the Robe; the dagger is held in the off hand beside a main weapon. With all three on, a player has HP 1050, Strength 45, Def 5 (4.8%). The table above is the bare build (`StarterBuild`), which is what a new account wears until the player equips something; the rule tests and the bot results in 4.7 are measured on it and have not been rerun with the starter gear on.

## 4. Guardian

### 4.1 Stat tiers (Q11)

Tiers scale HP, defense, and **tell time** **[DECIDED 2026-11-19]**: damage stays the same at every tier, but low tiers give long tells (easy to dodge) and high tiers short ones (fast reactions needed). A tell never drops below the skill's fair minimum (Section 4.2). Values tuned by bot simulation and softened on 2026-11-19 so a 0.6 s reaction can still dodge at T5; shorten them if playtesters find the high tiers too easy:

**T1 and T2 HP lowered [DECIDED 2026-12-14 by the student: Guardians were too tough for a new account; the numbers are proposed]:** T1 5500 to 4200, T2 6400 to 5600; T3, which the student found tight and fun on 2026-12-07, is unchanged. What was observed: the student's demo on a new account, lost with the skills mostly dodged, most likely the fallback Guardian at T2 (the student's reading: the server's sign-in was found expired on 2026-12-14, and when it expired is not known; with the agent it would have been T1 at 5,500 HP) (Playtest Log, P2-2). No T1 fight was observed that day: T1's number rests on playtest p1 (2026-11-28, 0 wins in 3) and bot runs. The steps between tiers are now +33% and +34% HP (T1 to T2 to T3; +16% and +17% before), so crossing gear score 3 or 6 costs more than it did (not played). **The general-item burst cap (GDD 6.6) is, since the same day, all of T1's HP [DECIDED 2026-12-14 by the student, from the Design Lead's options; it was three quarters]**, to be set again when general grades above Standard are built.

| Tier | HP | Tell multiplier | Def / Res added |
|---|---|---|---|
| T1 | 4200 | ×1.40 | 0 |
| T2 | 5600 | ×1.20 | 5 |
| **T3 (default)** | 7500 | ×1.00 | 10 |
| T4 | 8700 | ×0.90 | 20 |
| T5 | 9800 | ×0.80 | 30 |

The tier's Def and Res add to the Guardian's own (Section 4.5); for example, Alma Mater at T3 has Res 410.

**The Guardian does not auto-attack [DECIDED 2026-11-28 by the student]:** it uses its skills often, so the constant small hits only added noise; instead every strategy uses its skills about 17% more often (4.3). (`GuardianRules.AutoAttacks`; earlier the same day it was turned off, then back on. When on: 20 base damage every 2.5 s in range.)

**Shorter fights, both ways [DECIDED 2026-12-14 by the student after playing the Gold candidate: dodging and getting hits in felt right, but a fight ran too long, and her basic skills should be stronger; the numbers are proposed]:** her basic attacks and skills do about 30% more: auto-attack **1.95 × Strength** (was 1.5), Double Strike **2.5 × Strength** a cut (1.9), Lunge **2.0 ×** (1.5), Lightning Bolt **130 + 1.6 × Intelligence**, Fire Bolt **450 + 7.8 × Intelligence**. The two ultimates (Ultimate Slash, Meteor) and items' skills are unchanged, so the burst cap (GDD 6.6) holds as it stood. And **every Guardian skill does 1.25 times its listed damage** (`GuardianRules.DamageScale`; the numbers in the skill tables of this document are the listed ones, before it; a Guardian's own way and Fury multiply on top). Bot, direction only: a starter at T1 wins 10 of 20 with 30% of tells missed and 14 of 20 with none, in about 33 s. Not yet played by an external player. Damage numbers over the Guardian are larger and outlined since the same day (a skill's larger than an auto-attack's, a crit larger still).

**Player damage ×1.5 [DECIDED 2026-11-28, balance to revisit after playtests]:** every player damage source except Overpower (the burst-cap reference, GDD 6.6) is 1.5× its earlier value: auto 1.5 × Strength, Double Strike 1.9 × Strength per hit, Lunge 1.5 ×, Lightning Bolt 150 + 2.25 × Intelligence, Fire Bolt 90 + 1.5 × Intelligence. The student found the Guardians took too long to bring down in their own play. Bot results in 4.7 predate this.

**Aiming spells (PC, 2026-11-28):** hold F to see the fireball's line toward the mouse; release to cast. T casts at once.

**Faster Guardian casting [DECIDED 2026-11-28]:** every tell is 70% of its tier length (`GuardianRules.TellSpeed`; 85% earlier the same day), never below the skill's minimum tell. With Evade the student found the fight easier, then still easy to dodge. At T3: Cleave 0.84 s, Slam 1.12 s, Charge 0.98 s, Shock Rings 1.26 s, Embers 0.9 s (floor), Frost Wave 0.77 s, Binding Glyph 0.8 s (floor).

**Knockback [DECIDED 2026-11-28, after the first external playtest]:** a Guardian skill that hits throws the player straight away from the Guardian (along the line for Charge) over 0.3 s, then she needs 0.2 s to get up; meanwhile she cannot move or act (Evade included), and a dash, leap, or blow still to land is cancelled. Distances: Cleave 3 m, Slam 4.5 m, Charge 6 m, Shock Rings 3.5 m, Embers 1.5 m, Frost Wave 2 m, Binding Glyph 0 (it roots). Auto-attacks do not knock back. It tells the player they were hit and costs position, so a hit is worse than its damage.

**Guardian crowd control [DECIDED 2026-11-28]:** two skills put a status on the player when they hit. **Frost Wave** (`frost`): 120° cone, 9 m past the body, tell 1.1 s (min 0.7), 60 magic, slows movement 50% for 3 s, recovery 0.6 s. **Binding Glyph** (`bind`): 2.5 m circle on the player, tell 1.0 s (min 0.8), 40 magic, roots (no movement, Lunge, or dash-in) for 1.6 s, recovery 0.5 s. A longer status replaces a shorter; Evade breaks both. They telegraph in blue to violet. The **Combo** strategy leads each pair with a crowd-control skill when the set has one, then a damaging skill; Reactive adds Binding Glyph to its far picks and Frost Wave to its near picks. The agent sees each skill's `crowd_control` effect (prompt 0.2.0).

**Melee reach (presentation, 2026-11-28):** melee strikes carry the player's body up to the Guardian's chest and in to its body as the blow lands, then back to where she stands; the sim position and ranges are unchanged.

### 4.2 Skill pool (Q11)

Each skill: **tell** (telegraph shown, player reacts) → **hit** → **recovery** (Guardian idle; the opening raises the player's crit chance, Section 2).

Tell is the T3 value; tiers scale it (4.1). Minimum tell = worst-case escape from melee range at run speed + 0.4 s to react.

| ID | Skill | Area | Tell (T3) | Min tell | Base damage | Type | Recovery | How to avoid |
|---|---|---|---|---|---|---|---|---|
| `cleave` | Cleave | 90° cone in front, 6 m | 1.2 s | 0.7 s | 200 | physical | 1.0 s | Step to the side or behind |
| `slam` | Slam | Circle around the Guardian, 5 m | 1.6 s | 0.8 s | 250 | physical | 1.5 s | Run out (0.7 s at run speed) |
| `charge` | Charge | Line toward the player, 15 m × 3 m | 1.4 s | 0.7 s | 220 | physical | 2.0 s | Sidestep |
| `rings` | Shock Rings | Ring 4–12 m from the Guardian (safe up close) | 1.8 s | 1.0 s | 180 | magic | 1.2 s | Move **in** to the Guardian |
| `embers` | Embers | Three 3 m circles placed on the player, 0.6 s apart | 1.0 s each | 0.9 s | 120 each | magic | 0.8 s | Keep moving |
| `fury` | Fury | Self-buff: its skills deal +50% damage for 8 s (auto-attacks until 2026-11-28, when they were removed) | 1.0 s | 0.5 s | — | — | 0 s | Back off |

Guardian auto-attacks (off since 2026-11-28) are physical.

A setup picks **3 or 4** skills from the pool. (Superseded twice: 4 or 5 since 2026-11-30, and from the Guardian's own pool since 2026-12-01, below.)

**Pools by creature type and nature [DECIDED 2026-12-01 by the student]:** there is no longer one pool for every Guardian. Each creature type has four basic skills and each nature (a Guardian's second tag: what it is made of or how it fights) has four; a Guardian's pool is its type's four, its nature's four, and the skills of the artifacts it wears (up to two; 5.3), ten at most. The agent chooses the setup's 4 or 5 skills from that pool (4.6). To design a new Guardian is to give it a type, a nature and artifacts; no skill is designed for it. The six skills above and the two crowd-control skills are now in these pools; the other twenty are new [which skills, and all their numbers, PROPOSED; none played]. Every skill uses the shapes above: a cone, a circle or ring around the Guardian, a line (a rush that moves it, or a lane it shoots down), areas laid on the player, or a buff.

| Creature type | Its four skills |
|---|---|
| Beast | Cleave, **Maul** (circle 4 m, tell 1.1 s, 210, knocks back), Charge, Fury |
| Undead | **Bone Spikes** (lane 14 m × 2.6 m, 1.2 s, 210), **Deathly Wail** (circle 6 m, 1.4 s, 170; until 2026-12-07 a ring 3–10 m, 80, slowing 40% for 2.5 s: the student made it a circle so the Undead cover the ground round them, and the slow was dropped, a proposal, so that it can be brought at T1), Frost Wave, Binding Glyph |
| Construct | Slam, **Stomp** (circle 7 m, 1.8 s, 180, knocks back 4 m), **Crushing Blow** (60° cone, 8 m, 1.5 s, 300), **Rubble Throw** (2 circles on the player, 150 each) |
| Elemental | **Arc Burst** (circle 6 m, 1.3 s, 220 magic), **Prism Beam** (lane 20 m × 2.2 m, 1.1 s, 230 magic), **Flux Ring** (ring 5–13 m, 1.7 s, 190 magic), **Surge** (+40% damage for 6 s) |

| Nature | Its four skills |
|---|---|
| Metal | **Iron Sweep** (140° cone, 5 m, 1.3 s, 180, knocks back), **Shrapnel** (4 circles on the player, 80 each), **Resonance** (ring 3–9 m, 100 magic, slows 40% for 2 s), **Tempered** (+30% damage for 8 s) |
| Mage | Embers, Shock Rings, **Arcane Lance** (lane 22 m × 2 m, 1.2 s, 240 magic), **Hex** (circle on the player, 60 magic, slows 50% for 3 s) |
| Earth | **Quake** (circle 9 m, 2.0 s, 200), **Rockfall** (3 circles on the player, 130 each), **Fissure** (lane 16 m × 3 m, 1.3 s, 230), **Mire** (120° cone, 9 m, 60, slows 50% for 3 s) |

| Guardian | Type + nature | Pool |
|---|---|---|
| Columbia Lion | Beast + Metal | 8 basic + Beast Form (the Pelt) |
| Alma Mater | Undead + Mage | 8 basic + Steel Bind (her Staff) |
| Book Keeper | Construct + Earth | 8 basic (it wears nothing) |
| Origin Sage | Elemental + Mage | 8 basic + Holy Arrow, Judgement (his Staff and Sword) |

An artifact's skill in a setup takes its turn like any other but keeps the artifact's cooldown: while it is not ready, another of the setup's skills is used in its place. A Guardian's own scripted setup (the non-adaptive mode) is T3, Reactive (Steady until 2026-12-07), and the first three skills of its creature type; the fallback in adaptive mode is a setup of its own since 2026-12-06 (T2, 4.6). Strategies no longer name skills: Aggressive favours narrow cones and rushes; Reactive uses lines and areas laid on the player when she is far, and circles, rings and wide cones when she is close (4.3). The Guardians' own mechanics (4.9: the Lion's roar and pounce, Alma Mater's owl, the Book Keeper's fire) are unchanged and are not part of the pools.

### 4.3 Strategies (Q11)

A strategy decides only **when** and **which** skill is used. Damage and recovery belong to the skill and never change; tells change only with the tier (4.1), the same way in scripted and adaptive mode.

| ID | Strategy | Behavior |
|---|---|---|
| ~~`steady`~~ | ~~Steady~~ | **Removed from a Guardian's strategies [DECIDED 2026-12-07 by the student]:** with it a new account's fight was the same fixed rotation whatever the agent chose. It was one skill every 5 s in a fixed rotation. The rotation stays in the rules only for the training's Echo, whose lessons need the same thing each time, and for the rule tests; no Guardian's setup can have it. |
| `aggressive` | Aggressive | One skill every 3.8 s, favors `cleave` and `charge` (5.5 s, then 4.5 s, earlier on 2026-11-28). |
| `combo` | Combo | Every 7.5 s (12 s, then 9 s, earlier on 2026-11-28), two skills back to back (0.5 s gap between the first recovery and the second tell). |
| `reactive` | Reactive | Every 4.6 s (7 s, then 5.5 s, earlier on 2026-11-28), picks by distance: `charge` or `embers` if the player is beyond 8 m, `slam` or `rings` if close. |

**Each Guardian's own way [DECIDED 2026-12-07 by the student, after fighting all three with the Fang, the Wreath, the Robe and the starting items: the Book Keeper at T3 was the tightest and the most fun, for its many areas to read, and the others are to be as tight in ways of their own; the numbers are proposed]:** the **Bronze Lion** hits harder (its skills and its own blow do 25% more damage, `SkillDamage` 1.25); the **Verdigris Scholar** casts sooner (a quarter less time from one skill to the next under any strategy, `SkillPace` 0.75); the **Book Keeper** is as it was, the one of many areas. Tells are not touched: the time to read an attack stays the tier's. The training's Echo and The Origin Sage have neither.

**A ring gives way [DECIDED 2026-12-07 by the student: standing against the Verdigris Scholar was safe from its rings, with any build]:** when a strategy picks a ring (Shock Rings, Deathly Wail, Flux Ring, Resonance) while she stands in its hole (her distance from the Guardian's body is under the ring's inner radius), another of the setup's skills that can touch her there takes its place, chosen at random among those ready, not already picked and with an area of their own. A setup with nothing else still uses the ring. Reactive no longer counts a ring among its close-range skills while she is in the hole. Before this, Reactive answered a player standing against it with rings only whenever the setup had no circle or wide cone.

### 4.4 Default (scripted) Guardian

**Since 2026-12-07 [DECIDED by the student: Steady removed; which strategies each tier allows is proposed]:** T1 allows `reactive` or `aggressive`; T2 and T3 allow `aggressive`, `combo` and `reactive` (Combo, which chains crowd control into a second skill, is kept from a new account). A Guardian's own scripted setup (T3, the first three skills of its creature type) and the setup fought when the agent gives no usable answer (T2, the four skills of its creature type) both use `reactive`. The paragraph below describes the rule tests' baseline, which keeps the plain rotation.

**T3, skills `cleave` `slam` `charge`, strategy `steady`.** This is the rule tests' baseline (`PrototypeContent.DefaultSetup`). In the game the scripted mode fights each Guardian's own scripted setup (T3, its creature type's first three skills, Reactive), and the fallback in adaptive mode is the fallback Guardian (T2, 4.6), not this. The comparison runs on the **Columbia Lion** (Beast, Def 0, Res 0; GDD Q16), so this setup is the Lion's scripted baseline.

### 4.5 Enrage [DECIDED 2026-11-16]

Enrage is a **per-Guardian property, off by default.** The prototype's open Guardian has no enrage. Special Guardians in the full game may set an enrage timer as part of their identity; it belongs to that Guardian's configuration, never to the adaptive setup, so the agent cannot turn it on or change it.

**Creature type [DECIDED 2026-11-19]:** every Guardian (and, in the full game, every field monster) has a creature type that conditional traits target. Types so far: Construct, Beast, Elemental, Undead; the full list is open. Prototype Guardians (changed 2026-11-20 to match their looks): Alma Mater is Undead (a lich), the Columbia Lion a Beast, the Book Keeper a Construct (a golem).

**The three prototype Guardians** (GDD Section 6.4). Def and Res are per Guardian:

| Guardian | Type | Def | Res | Immunities |
|---|---|---|---|---|
| Alma Mater | Undead (lich) | 0 | 400 (80%) **[DECIDED 2026-11-19]**; a lich resists magic | none |
| Columbia Lion | Beast | 0 | 0 | none |
| Book Keeper | Construct (golem) | 0 | 0 | none |

**Lore targets [DECIDED 2026-11-19] (GDD 6.7):** arena objects fixed to a Guardian, like its immunities, never part of the adaptive setup. A spell (5 or 6) can aim at one instead of the Guardian; a spell of the target's element spends it (once per fight) and puts its status on the Guardian, and any other element does nothing. In the sandbox, left-click a target to aim at it and Esc to aim back at the Guardian.

| Guardian | Lore targets | Element | Effect |
|---|---|---|---|
| Book Keeper | 3 bookshelves behind its start, at (−8, 14), (0, 16), (8, 14) | Fire | Fear 6 s: cancels the current skill, no attacks, and counts as an opening (+50% crit chance) |

**Weak points [DECIDED 2026-11-20] (GDD 6.7):** a lore spot on the Guardian's body that comes out on a fixed schedule (not part of the adaptive setup). While it is out, any player attack aimed at it (melee, auto-attacks, spells) deals more damage; aimed at it while it hides, attacks hit the body. Reflects and other trait damage are not aimed. In the sandbox, left-click the Guardian while the weak point shows to aim at it; Esc aims back at the body.

| Guardian | Weak point | Schedule [PROPOSED] | Effect |
|---|---|---|---|
| Alma Mater | Owl hidden in the robe | first at 12 s, then every 15 s, out 3 s | ×2 damage |

**Ranged weapons [DECIDED 2026-11-30 by the student]:** a weapon can be marked ranged (the Staff of Alma Mater). Every ability and the auto-attack still work with it, but it is a big weapon and her blows with it are slower: the time between blows is 1.35× a blade's (auto-attack every 2.7 s instead of 2.0 s; Double Strike's hits 0.34 s apart instead of 0.25 s; Ultimate Slash's twelve blows 0.12 s apart instead of 0.09 s), and a blow lands 0.3 s after its swing begins (an auto-attack, which misses if the Guardian has left her reach by then, and Double Strike's first hit) instead of at once. Lunge's leap and spells are unchanged. Her movement follows (PC presentation): she carries it upright, casts by levelling it at the foe instead of thrusting her left hand, and strikes with a larger overhead swing that takes 1.35× as long. The staff's head glows.

**Bind [DECIDED 2026-11-30 by the student]:** a fourth status the player can put on a Guardian, beside Stun, Petrify and Fear, and unlike them not a loss of its turn. A bound Guardian is held where it stands: it cannot walk after the player and cannot use a skill that carries it across the floor (Charge; one it is winding up is broken off, and its strategy takes another of its skills instead), but it still turns to face her and uses every other skill, ranged or around itself. A Guardian can be immune to it, like any status. The Staff of Alma Mater's Steel Bind applies it (5.3).

**Status immunities [DECIDED 2026-11-18]** work the same way: a per-Guardian property that fits its identity (for example, a Lich immune to fear, a Golem immune to petrify), never part of the adaptive setup. The prototype Guardian has none.

### 4.6 Tuning range by challenger strength (open Guardian)

Challenger strength is the **gear score**: the sum of equipped artifact rarity points (Relic 1, Heirloom 2, Treasure 3, Mythic 4).

**Who decides what [DECIDED 2026-11-30 by the student]:** the engine sets how hard the fight is from the gear score (the tier, how many skills, which strategies may be used); the agent chooses only which skills, from the whole pool of eight, and which of the allowed strategies. Until then the agent also chose the tier inside a three-tier band (0–2: T1–T3; 3–5: T2–T4; 6+: T3–T5) and 3–4 skills; in the live trials it nearly always took the band's lowest tier, and sometimes a different one for the same build.

| Gear score | Tier (engine) | Skill count (engine) | Allowed strategies (engine) | The agent chooses |
|---|---|---|---|---|
| 0–2 | T1 | 4 | Reactive, Aggressive (Steady until 2026-12-07) | 4 of the 8 skills, and the strategy |
| 3–5 | T2 | 4 | Aggressive, Combo, Reactive (Steady, Reactive until 2026-12-07) | 4 of the 8 skills, and the strategy |
| 6+ | T3 | 5 | Aggressive, Combo, Reactive (all four until 2026-12-07) | 5 of the 8 skills, and the strategy |

T4 and T5 are not reached by an open Guardian now; they remain for the scripted Custom mode and the gated variant. The scripted baseline (4.4: T3, three skills; Reactive since 2026-12-07) is otherwise unchanged; it is used as it is and is not one of the setups the agent could choose. **Fallback Guardian [DECIDED 2026-12-06 by the student]:** when the adaptive Guardian is asked for and the agent gives no usable answer (no service, late, out of range), the fight is at **T2** for every challenger, Reactive (Steady until 2026-12-07), with the four skills of the Guardian's creature type (`PrototypeContent.FallbackSetupFor`). Until then it was the scripted baseline (T3), which a new account met whenever the agent was down; T1 was not chosen so that a fight without the agent is not too easy. The scripted mode itself (the comparison's baseline) stays T3 with three skills. **Since 2026-12-14 [DECIDED by the student] the fallback Guardian is at the tier of the challenger's gear score** (T1 up to 2, T2 up to 5, T3 from 6; one lower when eased: the tier she would meet with the agent), Reactive, with the first skills of the Guardian's own pool, as many as the tier brings (`PrototypeContent.FallbackSetupFor`). Reasons: the G2/G3 reviewer's point that the fallback, being what the player gets when the model fails, should adapt to a weaker player; a new account's lost demo; and round 3 of the live evaluation, where 30 of 72 calls fell back. What comes before in this paragraph describes 2026-12-06 to 2026-12-14.

**Easing [DECIDED 2026-11-20] (GDD 6.4):** after 10 failed attempts on a Guardian whose best reward is Heirloom or lower (50 when its pool has a Treasure or Mythic), the engine lowers the tier by one (0–2 stays T1; 3–5 becomes T1; 6+ becomes T2), with that tier's skill count and strategies. One step only; the scripted baseline never eases. (Before 2026-11-30 the band gained the tier below and the agent was asked to pick it.)
**Gated variant (stretch):** allowed tiers T4–T5 for every gear score.

### 4.7 Expected outcomes (bot simulation, 2026-11-19)

**Outdated since 2026-11-28 (and T1 and T2 HP and the wait between skills changed on 2026-12-14):** these runs predate the gimmicks, second phase, closing rift and arena structures (4.9–4.12), which make every fight harder; the tables need re-running before Alpha.

From the balance report in CI (`Report_BotFightsAcrossGuardiansTiersAndBuilds`) with the tell curve in 4.1: a bot that reacts in 0.6 s and fails to notice a share of telegraphs, standing in for human mistakes. Its miss rate does not drop when tells get longer, so low tiers play easier for people than shown here. Steady strategy, physical skill set (the scripted default's skills), **Columbia Lion** (the comparison Guardian). Cells are *time to kill / HP left*, or L for a loss.

| Build | Missed telegraphs | T1 | T2 | **T3 (default)** | T4 | T5 |
|---|---|---|---|---|---|---|
| Starter | 0% | 81 s / 50% | 106 s / 36% | 133 s / 18% | 163 s / 1% | L |
| Starter | 30% | 81 s / 25% | L | L | L | L |
| Starter | 60% | L | L | L | L | L |
| Geared | 0% | 51 s / 75% | 58 s / 72% | 72 s / 64% | 102 s / 51% | L |
| Geared | 30% | 51 s / 55% | 58 s / 52% | 75 s / 44% | 102 s / 13% | L |
| Geared | 60% | 51 s / 20% | 58 s / 17% | 75 s / 9% | L | L |

Measured after Punish was replaced by the opening and Overpower (fights run about 5–15% longer than with Punish).

**After the artifact budgets were raised (2026-11-28, GDD 6.6):** the geared build changed little, so the tuning ranges (4.6) stay. Averaged over all three Guardians (physical skills, no lore), with 30% of telegraphs missed it wins T3 5/5 (40% HP left), T4 3/5, and T5 0/5; with none missed T3 5/5 (64% HP left), T4 5/5 (48%), T5 1/5. A starter is unchanged (no artifacts).

Reading: the scripted default (T3) is hard for a starter and comfortable for the geared build, the gap the hypothesis targets. T5 is out of reach for a 0.6 s reaction even with no misses (its shortest tells leave about 0.35 s to move), so it is for fast players; the playtest decides whether to keep it. The Book Keeper plays the same for a starter and about 15–20% slower for the geared build (no Lion's Fang bonus); Alma Mater runs about 25–50% longer (Lightning Bolt barely hurts it). With the mixed skill set (Slam, Shock Rings, Embers) a starter loses from T3 even without misses, because Embers lands on the player three times in a row.

### 4.8 Arena and movement [DECIDED 2026-11-20]

Approved after playing the sandbox; art scales to these values.

| Rule | Value | Why |
|---|---|---|
| Arena | Circle, radius 20 m | Room for Charge (15 m) and the Book Keeper's bookshelves (14–16 m behind its start) |
| Start distance | Player 12 m from the Guardian | Spells reach at once; melee takes a few steps |
| Guardian move speed | 5 m/s (player 7 m/s) | The player can always outrun it, so every hit can be evaded |
| Chase stop | 2.5 m | Inside melee range (3 m), so both sides can hit once it stops |
| Body radius | Alma Mater 0.8 m, Columbia Lion 1.8 m, Book Keeper 1.0 m (DECIDED 2026-11-23) | Distances to the Guardian (melee, spells, chase stop, auto-attacks) are measured to its body, not its centre; areas centred on it (cone, circle, ring, line) grow by the radius; the player slides around the body. So the player fights in front of the lion's face, not under its chin |
| First skill | One strategy interval into the fight (8 s for Steady) | Time to close in and set up |
| Charge | Leaves the Guardian at the end of its line | The charge animation moves the Guardian; it is not in place |

### 4.9 Guardian gimmicks [DECIDED 2026-11-28 by the student]

Each prototype Guardian has one fixed gimmick, part of its identity (never part of the adaptive setup).

| Guardian | Gimmick | Rule |
|---|---|---|
| Alma Mater | Owl ward | When the owl (weak point) peeks out, a ward rises: damage not aimed at the owl is cut by 60%. A hit on the owl breaks the ward. |
| Columbia Lion | Roar, then pounce | First at 14 s, then every 18 s: Roar (circle 13 m, 1.0 s tell, no damage, Slow 50% for 2.5 s), then at once Pounce (circle 8 m, 2.2 s tell, 320 damage, knockback 5 m). Evade breaks the slow. |
| Book Keeper | Spreading fire | First at 10 s, then every 12 s: a fire patch (radius 2.5 m) is laid under the player; it burns 1.5 s later and stays, 30 damage every 0.5 s to whoever stands in it; at most 8 patches. |

### 4.10 Phase two [DECIDED 2026-11-28 by the student]

At 50% HP the Guardian is enraged for the rest of the fight: its tells are 20% shorter (never below a skill's minimum tell), and each skill it picks is followed at once by a different second skill (a chained combo).

### 4.11 The closing rift [DECIDED 2026-11-28 by the student]

After 60 s the arena's edge closes in at 0.12 m/s down to a radius of 9 m. It pushes the player inward, and touching it burns 40 damage every 0.5 s. On campus the violet rift wall follows the edge.

### 4.12 Arena on campus [DECIDED 2026-11-28 by the student]

A campus fight is fought at the Guardian's own landmark: the arena (radius 20 m, 4.8) is centred on it, with no search for open ground and no scaling, and the campus ground is its floor. Buildings reaching into the arena are cut into 4 m pieces, and the fountains and the tree stand whole; each is an obstacle with 500 HP that blocks movement (the player's start moves to a clear spot 12 m away if one covers it). A Fire Bolt bursts on the first obstacle in its way (two break one); a Guardian skill's area smashes what it touches; a chasing Guardian bulldozes through (900 damage per second). Pieces stand again for each attempt. A dense band of violet fog marks the arena's edge.

### 4.13 The boss: the Origin Sage [DECIDED 2026-12-01 by the student]

The course build needs an ending, so the game has a boss: the Origin Sage, the source of every artifact's power and the one whose ring the hunter wears (GDD 6.8). He is the "season boss"; the full game goes on after him.

| | Value | Why |
|---|---|---|
| Opens | When each of the three Guardians has been beaten at least once; no visit. He then stays open, won or lost (no weekly rest) | The ending must be reachable in one sitting once the three are done, and repeatable for a recording |
| Rules | A Guardian's: the same skill pool, tiers by gear score, adaptive setup from the in-game agent, fallback, enrage, phase two, the closing rift | No new combat system; the last fight is also the agent's |
| Type, defences | Elemental; Def 40, Res 40; no immunities; no lore mechanic yet | The first use of the Elemental type |
| Size | 7 m tall, body radius 2.5 m | He is fought from in front of him, at range of his skills' larger areas (4.8) |
| Arena | Radius 40 m (twice the usual); the rift closes from there | Room to run from a body this size |
| Health | 1.5 × his tier's | The longest fight |
| Easing | After 10 failed attempts, although his pool is Mythic | The ending must stay within reach |
| Reward | One of the items he holds, his Staff or his Sword (5.3), even odds, on every win. The first win also marks the story cleared; each win shows the ending | [DECIDED 2026-12-01 by the student] |
| What he wears | His Staff and his Sword, in his right and left hand, like every Guardian but the Book Keeper (5.3, Guardians wear artifacts): their stats, passives and skills (**Holy Arrow**, **Judgement**) are his | [DECIDED 2026-12-01 by the student] |

All numbers are first values, not yet played. [PROPOSED] for the full game: a mechanic of his own beyond these two skills.

### 4.14 The training fight [DECIDED 2026-12-03 by the student]

The training fight (GDD 9) uses the same engine with a few rules of its own, which hold in that fight only (`CombatSim.Training`; null in every real fight):

- **Opponent:** the *Lion's Echo* (`PrototypeContent.TrainingGuardian`): a Beast with 30% of its tier's health, nothing worn, no mechanic of its own, no loot. It is not one of the game's Guardians: no landmark, dungeon or record. Setup: T1 (the longest warnings), Slam and Cleave, Steady.
- **Held:** while a lesson holds it, the Echo neither chases nor chooses a skill; the lesson may have it cast one skill at a time (Slam, when she is within 7 m).
- **Health floors:** the Echo cannot fall below 45% of its health, nor the player below 1 HP, until the last lesson lowers the Echo's floor to 0 and lets it fight freely.
- **Longer opening:** in the lesson on Ultimate Slash, each recovery is 2.5 s longer.
- **Two trainings [DECIDED 2026-12-06 by the student]:** the blade's and the staff's, each with only the skills she could bring to one real fight. For either the ring **lends a practice weapon** (a Hunter's Dagger, or a Hunter's Staff) and she fights with that and the Hunter's Charm alone, on the default buttons, whatever she owns and wears; the staff's training has Meteor on R. Her own profile is not changed until she finishes: then the lent weapon is hers (3.3), and the Charm goes on if a slot is free. In the staff's lessons on spells she gets 8 MP a second more and her cooldowns are 30% of their length, so a missed spell is soon tried again, and in its two lessons fought from afar the held Echo **walks after her** without attacking (`TrainingRules.GuardianWalks`). **One training [DECIDED 2026-12-07 by the student]:** the two are now one training of eleven lessons, so that a new player tries both ways before choosing: the blade's part (move; auto-attack; Double Strike and Lunge; avoid a slam; Ultimate Slash in the opening), then the fight starts again with the staff lent in the dagger's place and a caster's skills (Lightning and Fire Bolt; avoid a **charge**, which the Echo walks up to make, since distance does not save her from one; fight from afar; Meteor; the Charm; defeat the Echo). When the Echo falls both weapons are hers, and she chooses which to carry (1 the dagger, 2 the staff); choosing the staff before she has arranged her skills also puts Meteor on R and Frost Field in Lunge's place. The welcome card and the help page have one Training button. **A fight for the blade too [DECIDED 2026-12-08 by the student]:** the blade's part now ends in a free fight of its own (twelve lessons in all): the Echo fights as a Guardian does until it falls to the blade, a banner says so, and after a moment the ring calls it up again for the staff's part. In the lessons on Frost Field and Meteor the Echo only walks after her and uses no skill; in the free fights it has Slam and Cleave and never the charge, which it makes only in the lesson on avoiding one.
- **No phase two and no closing rift** (4.10, 4.11), however long the training takes.

## 5. Rewards (Q5)

### 5.1 Drop on a win

| Rarity | Chance | Rarity points |
|---|---|---|
| Relic | 50% | 1 |
| Heirloom | 30% | 2 |
| Treasure | 15% | 3 |
| Mythic | 5% | 4 |

**Per landmark [DECIDED 2026-11-19]:** a win rolls the grade from this table restricted to the grades the landmark's pool offers (chances renormalized), then picks one of that landmark's artifacts of that grade at random.

The **first win** on a Guardian gives Heirloom or better when the landmark's pool has one; otherwise the pool's highest grade **[DECIDED 2026-11-19]**. Rolls are made by the engine and hidden from the Guardian agent.

### 5.2 Slots and what rarity changes

Eight slots **[DECIDED 2026-11-17]**: **helm, armor, left hand, right hand, gloves, boots,** and **two trinket slots.** One item per slot; a trinket fits either trinket slot. Artifact skills go on the six-slot skill bar (Section 3.2). The prototype artifacts (5.3) cover helm, right hand, and armor; content for the other slots is open (GDD Q15).

Every artifact has a **trait**, which general items never have (GDD Section 6.6). The Effect column is that trait.

| Rarity | Stats | Effect |
|---|---|---|
| Relic | one small stat bonus | one passive trait (Section 5.4) |
| Heirloom | two stat bonuses, or one large | one passive trait (Section 5.4) |
| Treasure | stat bonus | one minor effect (tunes an ability) |
| Mythic | stat bonus | one signature effect (changes how an ability is used) |

### 5.3 Prototype artifacts: Columbia landmark pools [DECIDED 2026-11-19; stats raised 2026-11-28]

| Landmark (Guardian) | Artifact | Slot | Grade | Stats | Trait (tooltip) |
|---|---|---|---|---|---|
| Alma Mater statue (Alma Mater) | Wreath of Alma Mater | helm | Heirloom (a Relic with +150 HP, +10 Res until 2026-11-30; raised by the student) | +200 HP, +12 Res | Max MP +30% |
| | Staff of Alma Mater | right hand | Mythic (a Relic with +25 Intelligence until 2026-11-30; raised by the student as the game's ranged weapon) | +45 Intelligence, +100 MP | Intelligence +30%. Skill **Steel Bind**: steel vines rise from the floor and coil round the Guardian, binding it for 2 s (the status **Bind**, below) and dealing light magic damage (0.5 × Intelligence), 25 s cooldown (the stats, damage and cooldown are proposed) |
| Columbia Lion statue (Columbia Lion) | Columbia Lion's Fang | right hand (dagger) | Heirloom | +20 Strength, +12 Precision | 20% more damage to Beasts |
| | Columbia Lion's Pelt | helm | Mythic | +200 HP, +15 Def, +10 Speed | Take 10% less damage. Skill **Beast Form**: Strength +30% and run 20% faster for 10 s, 45 s cooldown (changed 2026-11-30 by the student, who set the 10% and the 10 s; the two stats, their amounts and the cooldown are proposed. Its first trait, surviving a killing blow, went to the Robe) |
| Columbia bookstore (Book Keeper) | Columbia Blue Mortarboard | helm | Relic | +25 Precision | 20% more damage to Undead |
| | Columbia Blue Robe | armor | Treasure | +200 HP, +8 Def, +12 Res | Once per fight, survive a killing blow at 1 HP (changed 2026-11-30 by the student from the skill "take 30% less damage for 4 s", which did little in a fight won by not being hit; this was the Pelt's trait until the same day) |
| Main gate (the Origin Sage, the boss; 4.13) | Staff of the Origin Sage | right hand (staff, ranged) | Mythic | +50 Intelligence, +100 MP | Magic damage +30%. Skill **Holy Arrow** (below), 15 s cooldown |
| | Sword of the Origin Sage | right hand (one-handed sword: may be the off-hand weapon) | Mythic | +45 Strength, +15 Precision | Her physical damage is **Holy** and +20%. Skill **Judgement** (below), 40 s cooldown |

**Holy [DECIDED 2026-12-01 by the student]:** an element of damage. Holy damage is doubled against an Undead Guardian (Alma Mater); against the others it is ordinary damage of its type. The +30% and +20% above multiply all of the holder's damage of that type, from any source. A win over the Sage gives the Staff or the Sword, even odds (both are Mythic).

**Guardians wear artifacts [DECIDED 2026-12-01 by the student]:** a Guardian is made stronger by artifacts in the same way the player is. Beyond the basic skills of the shared pool (4.2), a Guardian's special skills come from the artifacts it wears, and beating it gives one of them: its loot pool is what it wears. The one exception is the Book Keeper, which wears nothing and drops the Mortarboard and the Robe from a list of its own. What a Guardian wears gives it, as it gives a player:

- **Flat stats:** health, Def, Res and Speed (percent of its move speed) are added to its own and its tier's. Strength and Intelligence (with the artifacts' multipliers) are what its artifact skills are scaled by; a Guardian has none of its own, and its pool skills keep their fixed damage. MP, Agility and Precision do nothing for a Guardian (it has no mana, cooldown reduction or crits).
- **Passives:** less damage taken, and more damage dealt of a type (for its artifact skills). A passive against a creature type does nothing, since the player has no type.
- **Skills:** it uses each artifact's skill as the player does, on the artifact's own cooldown. These are part of its pool (4.2): the agent may put them in its setup, and there they take their turn like any skill, except that one that is not ready gives its turn to another.

| Guardian | Wears | What that gives it |
|---|---|---|
| Alma Mater | Wreath, Staff of Alma Mater | +200 HP, +12 Res (412 in all); Intelligence 58.5; **Steel Bind** every 25 s at most |
| Columbia Lion | Fang, Pelt (not shown on the model; counted as worn) | +200 HP, +15 Def, 10% faster, 10% less damage taken; **Beast Form** every 45 s at most: its skills and blows hit 30% harder and it moves 20% faster for 10 s (the Fang's bonus against Beasts does nothing for it) |
| Book Keeper | nothing (the exception) | |
| Origin Sage | his Staff and his Sword, in his hands | Intelligence 50, Strength 45; magic +30%, physical +20% on his artifact skills; **Holy Arrow** every 15 s, **Judgement** every 40 s |

**Skills of held items [DECIDED 2026-12-01 by the student]:** a skill an item gives is defined once and is the same for whoever holds the item, the player who wears it or a Guardian that holds it (`WieldedSkill`): the same shape, wind-up, coefficient and element, scaled by the user's own stat, with the passives of what the user holds. Unlike the earlier equipment skills, these have a wind-up and can miss, and are strong in return [the student: an expected damage near Ultimate Slash's]. The one difference between the two users is not the item's: a Guardian's use is drawn on the floor as a tell, like all its skills (and the tell follows its tier, 4.1), and its shot strikes its whole lane at once where the player's flies down it.

| Skill | What it does (either user) | Numbers | The player | The Guardian that wears it |
|---|---|---|---|---|
| Holy Arrow (the Sage's Staff) | After a wind-up, a shot of holy light down a straight lane, aimed when the skill is called | 5 × Intelligence, magic, Holy; wind-up 0.8 s; lane 34 m × 2.4 m | Aimed at the mouse when the key is pressed (else at the Guardian); she may move while casting; loosed from where she stands, it flies at 30 m/s and stops on the first structure or the Guardian's body. With the Staff (Intelligence 90, +30%): 585 before Res. About as much per second of cooldown as Ultimate Slash | The Sage: tell 0.8 s along his facing, then the lane is struck; 5 × 50 × 1.3 = 325; he does not move with it; knocks back 2 m |
| Judgement (the Sage's Sword) | Twelve swords of light, called 0.25 s apart; each falls on the spot where the target stood when it was called and lands 1 s later, radius 2.6 m | 1 × Strength each (one blow of Ultimate Slash), physical, Holy; no crit | A sword hits if the Guardian's body is still within its radius when it lands. With the Sword (Strength 85, +20%): 102 each, 1,224 in all before Def. Holding the Guardian still (Steel Bind) lands them all | The Sage: twelve circles laid where she stands, each 1 s tell; 1 × 45 × 1.2 = 54 each: keep moving |
| Steel Bind (the Staff of Alma Mater) | One strike of steel vines on the spot where the target stood, 0.8 s after it is called, radius 2.5 m; a target still there is held in place for 2 s | 0.5 × Intelligence, magic | The Guardian is bound (below). It no longer lands at once: a Guardian that has moved off the spot is missed | Alma Mater: a circle where she stands, tell 0.8 s; 29 damage and she is rooted for 2 s (cannot move or leap) |
| Beast Form (the Pelt) | The user's Strength +30% and Speed +20% for 10 s; no wind-up | 45 s cooldown | As before | The Lion: its skills and blows hit 30% harder and it moves 20% faster for 10 s (announced with a 1 s tell, like Fury) |

Coefficients, wind-ups, sizes and cooldowns are proposed; none of this has been played, and the three Guardians are harder for it (the bot comparison of 4.7 predates it).

Stats meet the grade budgets of GDD 6.6 (Relic 25, Heirloom 32, Treasure 40, Mythic 55 points), raised for the monthly balance rule. With the per-landmark roll (5.1), a win gives: Alma Mater, Wreath 86% / Staff 14%; Columbia Lion, Fang 86% / Pelt 14%; Book Keeper, Mortarboard 77% / Robe 23%. A first win gives the Fang or Pelt at the Lion (unchanged), the Robe at the bookstore, and the Wreath or the Staff at Alma Mater (86% / 14%; before 2026-11-30 both were Relics). Since Alma Mater became Undead (2026-11-20), the Mortarboard's Undead bonus pays off at Alma Mater, not at the bookstore where it drops.

The geared test build wears one artifact from each landmark: **Wreath of Alma Mater, Columbia Lion's Fang, Columbia Blue Robe.** The eight earlier placeholder artifacts were removed; the trait mechanics they used stay covered by test-only fixtures.

The item tooltip shows the Effect column as written, with multipliers as percentages (×1.3 → "+30%").

> **Note (2026-11-17):** the full game adds general items graded Standard, Fine, Superior, Masterpiece. Artifacts are a separate category with the four grades Relic, Heirloom, Treasure, Mythic. A Masterpiece's stats can reach Heirloom, but it never has a trait; every artifact does ([GDD](gdd.md) Section 6.6). The prototype gives the test builds a fixed general-gear loadout (Q13); its stats and each grade's budget are open (Q12). The numbers above stand until then.

### 5.4 Trait model [DECIDED 2026-11-17]

Traits are meant to be very varied and themed on their place (for example, an Athena's Shield from a Greco-Roman dungeon that petrifies an attacker). So a trait is **data built from shared parts**, not code written per artifact:

- **Mode:** *passive* (always on), *equipment skill* (cast with its slot key, Section 3.2, with a cooldown), or *triggered* (fires on an event).
- **Trigger** (triggered only): on hit taken, on hit dealt, on lethal damage, on skill cast, at fight start, and more as needed.
- **Conditions:** chance, HP threshold, internal cooldown, once per fight.
- **Effects:** add or multiply a stat, reflect damage, ignore Guardian Def or Res, always hit, heal, shield, apply a status (petrify, stun, slow), teleport, survive at 1 HP, change or reset a cooldown.

A new artifact usually only combines existing parts; a truly new effect adds one part.

**Always hit [DECIDED 2026-11-17]:** an ability with "always hit" has no range limit; its range becomes the whole arena. There is no hit-chance roll, because the Guardian has no evasion.

**What each grade may use [DECIDED 2026-11-18]:**

| Grade | Trait range |
|---|---|
| Relic, Heirloom | Passive numeric effects (multiplicative stats, conditional bonuses) |
| Treasure | Triggered effects or an equipment skill |
| Mythic | Rule-breaking effects (for example, 100% reflect, survive at 1 HP, always hit) |

**Passive numeric traits [DECIDED 2026-11-19]:**

- *Multiplicative stat:* multiplies any stat (GDD 6.2) after flat bonuses. One artifact may multiply a stat by at most **×2**. This is a ceiling for designing future artifacts, so new content cannot break balance, not a target: prototype values stay well below it (Relic ×1.3). CI checks every artifact against the cap. Multipliers from different artifacts multiply together.
- *Conditional by creature type:* more damage dealt to, or less damage taken from, one creature type (Guardians and field monsters). Effects of this kind from different artifacts multiply together.

**Statuses on a Guardian [DECIDED 2026-11-18]:** a status (stun, petrify, fear) interrupts the Guardian's current skill: its telegraphs are removed, the rest of the skill (and any queued combo skill) is cancelled, and there is no recovery window. While the status lasts the Guardian does nothing, then returns to its normal rhythm. A Guardian immune to a status ignores it (Section 4.5). No diminishing returns for now; revisit if a playtest shows a status locking a Guardian down. In the prototype all three statuses behave the same; distinct behavior (such as fear making the Guardian flee) is later work.

Still open (GDD Q14): a power budget per grade.

## 6. Session rules (Q4, Q6, Q7)

| Question | Proposal |
|---|---|
| Q4 Attempt cap | 10 attempts per playtest session per mode. |
| Q6 Mid-fight disconnect | **Forfeit**, and the attempt is not counted. Simple and cannot be exploited for rewards. |
| Q7 "A few attempts" | Median attempts to first win **≤ 5** for both builds in adaptive mode. |
| Q7 Fairness thresholds | Mean ≥ 4 / 5 on "the fight was fair" and "I earned this"; "gear felt worth it" for geared testers no lower than in scripted mode. |

## 7. Still open

- **Bot result (first engine build, 2026-11-16):** a bot that dodges every telegraph wins every tier with both builds (starter T3 in 75 s, geared T5 in 70 s), even with a 0.6 s reaction delay, because the default skills' tells are long enough to escape. The "scripted default is very hard for a starter" reading in 4.7 depends on human mistakes; measure telegraph hits per attempt in the first playtest before retuning.

- Exact animation timings will shift tells by ±0.2 s once the Guardian model is animated; recheck readability in a build.
- Theme and names of the first dungeon and Guardian (Narrative).
