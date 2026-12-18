using System;
using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Guardian;

namespace TheArtifacts.Core.Combat
{
    /// <summary>Player rules from Combat Spec 2 and 3.2.</summary>
    public static class PlayerRules
    {
        /// <summary>
        /// Her ultimate skills [DECIDED 2026-12-06 by the student: a skill is an ultimate or it is not, and the R button
        /// takes only ultimates]. Ultimate Slash is the melee one; Meteor the magic one (2026-12-06).
        /// </summary>
        public static readonly IReadOnlyList<Ability> Ultimates = new[] { Ability.UltimateSlash, Ability.Meteor };
        public static bool IsUltimate(Ability ability) => Ultimates.Contains(ability);

        /// <summary>
        /// After a hotbar skill no other starts for this long: only long enough that two buttons pressed together are
        /// not both taken at once [DECIDED 2026-12-14 by the student after a playtest, where the second it was before
        /// got in the way: 0.2 to 0.3 s]. A press inside the wait is refused, not held for later. Her own skills also
        /// wait while a dash or blows of hers are still to land ("busy"); an item's skill waits for neither.
        /// </summary>
        public const float GlobalCooldown = 0.25f;
        /// <summary>Artifact skill bar slots; the account's layout gives four of them a button (1, 2, 3, 4).</summary>
        public const int SkillBarSize = 6;
        /// <summary>Base run speed; Speed raises it by Speed% (Combat Spec 2).</summary>
        public const float RunSpeed = 7f;
        public const float MeleeRange = 3f;
        /// <summary>Def, Res, Agility, and Precision turn into a percent as value / (value + StatK) (Combat Spec 2).</summary>
        public const float StatK = 100f;
        public const float CritMultiplier = 1.5f;
        public const float MpRegenPerSecond = 2f;

        // The passive skill [DECIDED 2026-12-06 by the student: one passive at a time, chosen in the skill window; the
        // three and what each does are the student's, the numbers and what is left out of each are proposed].
        /// <summary>Meditation: all her mana regeneration (her own and her items') is multiplied by this.</summary>
        public const float MeditationRegen = 1.5f;
        /// <summary>Mana Vamp: MP gained by each melee hit that lands (an auto-attack, Double Strike's cuts, Lunge; not Ultimate Slash's blows).</summary>
        public const float ManaVampPerHit = 4f;
        /// <summary>
        /// Momentum: each melee hit that lands (as for Mana Vamp) takes this many seconds off every cooldown that is
        /// running, her abilities' and her items' skills', except an ultimate's.
        /// </summary>
        public const float MomentumSeconds = 0.5f;
        /// <summary>A single artifact may multiply a stat by at most this much (Combat Spec 5.4).</summary>
        public const float MaxStatMultiplierPerArtifact = 2f;

        public const float AutoSwing = 2.0f;
        /// <summary>
        /// A ranged weapon (a staff) is big and slow in the hand [DECIDED 2026-11-30 by the student]: the time between
        /// her blows with it is this many times a blade's (auto-attack swings, Double Strike's two hits, Ultimate
        /// Slash's blows), matching the larger, slower swing she is shown making.
        /// </summary>
        public const float RangedSwingSlow = 1.35f;
        /// <summary>
        /// And a blow with it does not land at once: this long passes between the start of the swing and the hit (an
        /// auto-attack, and Double Strike's first hit). She can still move during an auto-attack's wind-up; if the
        /// Guardian has left her reach when it lands, it misses.
        /// </summary>
        public const float RangedWindup = 0.3f;
        // 2026-12-14 [DECIDED by the student after playing the Gold candidate: fights ran too long, and her basic skills
        // should be stronger; the numbers are proposed]: her basic attacks and skills do about 30% more (auto-attack 1.5 to
        // 1.95 x Strength, Double Strike 1.9 to 2.5 a cut, Lunge 1.5 to 2.0, Lightning Bolt 100 + 1.25 x Int to 130 + 1.6 x,
        // Fire Bolt 350 + 6 x Int to 450 + 7.8 x). The two ultimates are as they were, so the burst cap (GDD 6.6) holds.
        public const float AutoCoefficient = 1.95f;

        /// <summary>
        /// Dash-in: a melee attack (Double Strike or an auto-attack swing) used out of melee range but within
        /// this distance of the Guardian's body dashes the player in at <see cref="DashSpeed"/> and strikes on arrival.
        /// </summary>
        public const float DashInRange = 8f;
        public const float DashSpeed = 25f;
        /// <summary>The dash stops this far from the Guardian's body (inside melee range) before the attack lands.</summary>
        public const float DashStopDistance = 2.5f;
        /// <summary>A dash that has not reached the Guardian by now (it charged away) is called off.</summary>
        public const float DashMaxTime = 0.6f;

        /// <summary>
        /// Stagger: how long a hit stops the Guardian from chasing, auto-attacking, or starting a skill. It does not
        /// interrupt a tell (the Guardian is committed to a telegraphed skill) and does not stack; a longer one replaces it.
        /// </summary>
        public const float AutoStagger = 0.4f;
        public const float DoubleStrikeStagger = 0.4f;  // each of its two hits
        public const float LungeStagger = 0.7f;
        public const float SpellStagger = 0.4f;

        /// <summary>Double Strike (Q): two quick hits, the second <see cref="DoubleStrikeInterval"/> after the first.</summary>
        public const float DoubleStrikeCooldown = 6f;
        /// <summary>Each hit's coefficient; the pair deals 2.5 × Strength, as Heavy Strike did.</summary>
        public const float DoubleStrikeCoefficient = 2.5f;
        public const float DoubleStrikeInterval = 0.25f;

        /// <summary>
        /// Evade (W) [DECIDED 2026-11-28; replaced Guard on the bar]: a quick dash of <see cref="EvadeDistance"/> in the
        /// direction she is moving (away from the Guardian when standing), untouchable while it lasts, and it breaks a slow
        /// or a root. Off the GCD. Guard stays in the engine for traits but has no key.
        /// </summary>
        public const float EvadeCooldown = 7f;
        public const float EvadeDistance = 7f;
        public const float EvadeTime = 0.22f;

        public const float GuardCooldown = 12f;
        public const float GuardDuration = 2f;
        public const float GuardReduction = 0.6f;

        public const float LungeCooldown = 10f;
        public const float LungeDistance = 12f;
        public const float LungeCoefficient = 2.0f;
        /// <summary>Lunge is a leap: up to <see cref="LungeDistance"/> toward the Guardian over this long, striking on landing.</summary>
        public const float LungeLeapTime = 0.75f;

        /// <summary>
        /// Ultimate Slash (R) [DECIDED 2026-11-28; replaced Overpower]: only while the Guardian is open (it glows green:
        /// recovering from a skill, or the Book Keeper's fear), within <see cref="UltimateSlashRange"/> of its body. She blinks
        /// around it and strikes <see cref="UltimateSlashHits"/> times, <see cref="UltimateSlashInterval"/> apart, untouchable
        /// meanwhile; every hit counts as in an opening and staggers. A special-situation skill, so it hits hardest:
        /// 12 × 1.0 × Strength in all (Overpower was 8 ×).
        /// </summary>
        // 20 s since 2026-12-14 (30 s before) [DECIDED by the student: landing an ultimate is fun and a fight allowed
        // about two; the number is proposed]. Its damage is unchanged, so the burst cap is as it was.
        public const float UltimateSlashCooldown = 20f;
        public const int UltimateSlashHits = 12;
        public const float UltimateSlashCoefficient = 1.0f;   // per hit
        public const float UltimateSlashInterval = 0.09f;
        public const float UltimateSlashRange = 8f;
        public const float UltimateSlashStagger = 0.3f;
        /// <summary>How far from the Guardian's body each blink puts her.</summary>
        public const float UltimateSlashBlinkGap = 1.6f;

        /// <summary>Opening: while the Guardian recovers from a skill, player attacks gain this much crit chance.</summary>
        public const float OpeningCritBonus = 0.5f;

        /// <summary>
        /// Lightning Bolt (T) [reworked 2026-11-28, centred on her later the same day]: electricity bursts out from the
        /// player over a large circle (<see cref="LightningBoltRadius"/>), hitting everything in it at once. No aim; easy to
        /// land when close, weaker than Fire Bolt.
        /// Damage = base + coefficient × Intelligence.
        /// </summary>
        public const float LightningBoltCooldown = 6f;
        public const float LightningBoltBaseDamage = 130f;
        public const float LightningBoltCoefficient = 1.6f;
        public const float LightningBoltManaCost = 20f;
        public const float LightningBoltRadius = 7f;
        /// <summary>Its reach: the same circle around her.</summary>
        public const float LightningBoltRange = LightningBoltRadius;

        /// <summary>
        /// Fire Bolt (F) [reworked 2026-11-28]: a fireball flying straight along the aimed line at <see cref="FireBoltSpeed"/>
        /// up to <see cref="FireBoltRange"/>; it hits the first thing in its path, so a bad aim misses. Strong. Aimed at a lore
        /// target (the Book Keeper's bookshelves, GDD 6.7) it flies to that target.
        /// </summary>
        public const float FireBoltCooldown = 8f;
        // Raised 2026-12-06 (the student: spells can miss, so they hit harder than blows that cannot): 180 + 2.5 x before.
        public const float FireBoltBaseDamage = 450f;
        public const float FireBoltCoefficient = 7.8f;
        public const float FireBoltManaCost = 30f;
        public const float FireBoltRange = 25f;
        public const float FireBoltSpeed = 26f;
        /// <summary>The fireball's radius for hitting the Guardian's body.</summary>
        public const float FireBoltRadius = 0.9f;
        /// <summary>
        /// Mana Bolt [DECIDED 2026-11-30 by the student; since 2026-12-06, on the student's call, not an ability of hers
        /// but the skill of the Hunter's Charm, the item every new account is given]: a bolt of plain mana that flies
        /// after the Guardian like a small fireball, but needs no aim (it follows its target and always lands) and has
        /// no element, so lore targets ignore it. Weak and quick to cast again; as an item's skill it costs no MP.
        /// Damage = base + coefficient × Intelligence. The numbers are proposed.
        /// </summary>
        public const float ManaBoltCooldown = 3f;
        /// <summary>Holy damage against an Undead Guardian is multiplied by this [DECIDED 2026-12-01 by the student].</summary>
        public const float HolyVsUndead = 2f;
        public const float ManaBoltBaseDamage = 60f;
        public const float ManaBoltCoefficient = 1f;
        public const float ManaBoltSpeed = 30f;
        public const float ManaBoltRadius = 0.5f;
        /// <summary>
        /// Meteor [DECIDED 2026-12-06 by the student: the magic ultimate, of fire; how it works and its numbers are
        /// proposed]. She marks a spot within <see cref="MeteorRange"/> (the aimed point; the Guardian without one) and a
        /// meteor falls there <see cref="MeteorDelay"/> later: one blow of <see cref="MeteorCoefficient"/> x Intelligence
        /// (fire, magic; as much as Ultimate Slash's twelve, without their crits) to the Guardian if its body is then
        /// within <see cref="MeteorRadius"/>, and nothing if it has walked out. It may be called at any time, and she is
        /// not protected meanwhile. The ground it struck burns for <see cref="MeteorBurnSeconds"/>: every
        /// <see cref="MeteorBurnTick"/> the Guardian standing on it takes <see cref="MeteorBurnCoefficient"/> x Intelligence.
        /// Fire lore targets inside the blast are set off.
        /// </summary>
        // 15 s since 2026-12-14 (30 s before), shorter than Ultimate Slash's 20 s [DECIDED by the student: the blade's
        // ultimate cannot miss and this one can, so it comes round sooner; the number is proposed]. It still costs 50 MP.
        public const float MeteorCooldown = 15f;

        /// <summary>
        /// Frost Field [DECIDED 2026-12-06 by the student: built; its numbers are proposed]. She marks a spot within
        /// <see cref="FrostFieldRange"/> (the aimed point; under the Guardian without one) and the ground there freezes at
        /// once, <see cref="FrostFieldRadius"/> wide, for <see cref="FrostFieldSeconds"/>: a Guardian standing on it
        /// walks at <see cref="FrostFieldSlow"/> of its speed. It does no damage: it buys a caster distance, and holds
        /// the Guardian where a meteor is about to fall. Its skills (a charge included) are not slowed.
        /// </summary>
        public const float FrostFieldCooldown = 14f;
        /// <summary>
        /// Repel [DECIDED 2026-12-07 by the student: a skill that pushes the Guardian away, so a caster's set need not
        /// keep a melee skill; its name, how it works and its numbers are proposed]. A burst of force from her: a
        /// Guardian within <see cref="RepelRadius"/> of her slides <see cref="RepelDistance"/> straight away from her
        /// over <see cref="RepelSeconds"/> (no farther than the arena's wall), and does nothing else while it slides.
        /// It does no damage. A Guardian in the tell of a skill has braced and one bound is held where it is: neither
        /// is moved, and she is told so before the skill is spent.
        /// </summary>
        public const float RepelCooldown = 12f;
        public const float RepelManaCost = 15f;
        public const float RepelRadius = 6f;
        public const float RepelDistance = 9f;
        public const float RepelSeconds = 0.3f;
        public const float FrostFieldManaCost = 20f;
        public const float FrostFieldRange = 20f;
        public const float FrostFieldRadius = 7.5f;  // 5 m until 2026-12-07: the student found it too small to hold the Guardian in
        public const float FrostFieldSeconds = 5f;
        public const float FrostFieldSlow = 0.3f;  // 0.5 until 2026-12-07: the student found the Echo still closed quickly over the ice; at 0.3 it covers the field's radius in the field's five seconds
        public const float MeteorManaCost = 50f;
        public const float MeteorRange = 25f;
        public const float MeteorDelay = 2f;
        public const float MeteorRadius = 5f;
        public const float MeteorBaseDamage = 400f;
        public const float MeteorCoefficient = 12f;
        public const float MeteorStagger = 1f;
        public const float MeteorBurnSeconds = 4f;
        public const float MeteorBurnTick = 0.5f;
        public const float MeteorBurnCoefficient = 0.25f;

        /// <summary>How close a spell must come to a lore target to hit it.</summary>
        public const float LoreHitRadius = 1.2f;

        /// <summary>Diminishing returns: 0 at 0, 50% at <see cref="StatK"/>, never 100%.</summary>
        public static float Rating(float value) => value <= 0f ? 0f : value / (value + StatK);
    }

    /// <summary>The passive skill she has chosen (one at a time): see <see cref="PlayerRules.MeditationRegen"/> and the two after it.</summary>
    public enum PassiveSkill { None, Meditation, ManaVamp, Momentum }

    public enum DamageType { Physical, Magic }

    /// <summary>A spell's element. Damage uses <see cref="DamageType"/>; the element only matters to lore targets (GDD 6.7).</summary>
    public enum Element { None, Fire, Lightning,
        /// <summary>Holy [DECIDED 2026-12-01 by the student]: twice the damage against the Undead (<see cref="PlayerRules.HolyVsUndead"/>).</summary>
        Holy }

    /// <summary>General (non-artifact) item grades, from shops up to crafted Masterpieces (GDD 6.6).</summary>
    public enum GeneralGrade { Standard, Fine, Superior, Masterpiece }

    /// <summary>
    /// Stat budget for general items (GDD 6.6, Q12). One point = 1 Strength, Intelligence, Agility, Def, Res, or
    /// Precision, or 10 HP or 10 MP; Speed (crafted items only) costs 2 points per Speed.
    /// The budget keeps the strongest hit under <see cref="MaxBurstShareOfLowestTier"/> of a T1 Guardian's HP.
    /// </summary>
    public static class ItemBudget
    {
        public const int EquipmentSlots = 8;
        public const float HpPerPoint = 10f;
        public const float MpPerPoint = 10f;
        public const float PointsPerSpeed = 2f;
        /// <summary>Points for each MP a second an item regenerates (proposed, 2026-12-06).</summary>
        public const float PointsPerMpRegen = 2f;

        /// <summary>
        /// The strongest burst (Ultimate Slash, every hit critical) may take at most this share of T1 HP. 0.5 for Overpower's
        /// single hit; 0.75 since 2026-11-28, when the student asked for a stronger, situational ultimate; 1 since
        /// 2026-12-14 [DECIDED by the student for the Gold build, on the Design Lead's options]: T1 went from 5,500 HP
        /// to 4,200, and no burst of general items kills a T1 Guardian outright. To be set again when general grades
        /// above Standard are built (GDD 13).
        /// </summary>
        public const float MaxBurstShareOfLowestTier = 1f;

        /// <summary>Points per slot; a Masterpiece's points rise with crafting skill and materials up to the max.</summary>
        public static int Points(GeneralGrade grade) => grade switch
        {
            GeneralGrade.Standard => 5,
            GeneralGrade.Fine => 10,
            GeneralGrade.Superior => 15,
            _ => MasterpieceMinPoints,
        };

        public const int MasterpieceMinPoints = 20;
        public const int MasterpieceMaxPoints = 23;

        /// <summary>The strongest burst for this Strength: Ultimate Slash with every hit critical (Combat Spec 2, 3.2).</summary>
        public static float StrongestHit(float strength) =>
            PlayerRules.UltimateSlashHits * PlayerRules.UltimateSlashCoefficient * PlayerRules.CritMultiplier * strength;

        /// <summary>
        /// Least flat-stat points an artifact of each grade carries [DECIDED 2026-11-28], every grade above the best
        /// Masterpiece, so one trip's artifacts outweigh a month of heavy play (GDD 6.6, monthly balance rule).
        /// </summary>
        public static int ArtifactMinPoints(Rarity grade) => grade switch
        {
            Rarity.Relic => 25,
            Rarity.Heirloom => 32,
            Rarity.Treasure => 40,
            _ => 55,
        };

        /// <summary>What a trait is counted as when comparing builds in points (GDD 6.6, proposed).</summary>
        public const float TraitPoints = 10f;

        /// <summary>
        /// Proposed general power curve (levels and general items together) for the monthly balance rule (GDD 6.6):
        /// a month at 2 hours a day (60 h) and at 10 hours a day (300 h). Levels and drop rates are designed to it (Q19).
        /// </summary>
        public const float LightMonthPoints = 120f;
        public const float HeavyMonthPoints = 170f;

        /// <summary>One trip: three landmark check-ins, each dungeon won once (the weekly rest allows no more).</summary>
        public const int LandmarksPerTrip = 3;

        /// <summary>An artifact's flat stats in budget points, for comparing grades (traits not counted).</summary>
        public static float Points(ArtifactDef a) =>
            a.Strength + a.Intelligence + a.Agility + a.Def + a.Res + a.Precision
            + a.Hp / HpPerPoint + a.Mp / MpPerPoint + a.Speed * PointsPerSpeed + a.MpRegen * PointsPerMpRegen;
    }

    /// <summary>
    /// Guardian rules from Combat Spec 4.1; arena and movement from 4.8 (approved 2026-11-20).
    /// </summary>
    public static class GuardianRules
    {
        /// <summary>
        /// Whether the Guardian auto-attacks between skills. Off [DECIDED 2026-11-28 by the student, the second time that
        /// day]: the Guardian now uses its skills often, and the constant small hits (and her grunt at each) only made noise;
        /// its skills come a little more often instead (strategy intervals, Combat Spec 4.3).
        /// </summary>
        public static readonly bool AutoAttacks = false;
        public const float AutoBaseDamage = 20f;
        /// <summary>
        /// Every Guardian's skills and blows do this many times their listed damage [DECIDED 2026-12-14 by the student with
        /// her own stronger skills, so that fights are shorter both ways; the number is proposed]. The listed numbers in
        /// the skill table are before it. A Guardian's own way (GuardianProfile.SkillDamage) and Fury multiply on top.
        /// </summary>
        public const float DamageScale = 1.25f;
        public const float AutoSwing = 2.5f;
        public const float MeleeRange = 3f;
        /// <summary>
        /// Every tell is this share of its tier's length (never below the skill's minimum) [DECIDED 2026-11-28]: with Evade
        /// the student found the fight easier, so the Guardian casts faster.
        /// </summary>
        public const float TellSpeed = 0.7f;
        /// <summary>A knocked-back player flies for this long, then needs <see cref="KnockdownRecovery"/> to act again.</summary>
        public const float KnockbackTime = 0.3f;
        public const float KnockdownRecovery = 0.2f;

        /// <summary>Combat Spec 4.8: slower than the player's 7 m/s so evading is always possible.</summary>
        public const float MoveSpeed = 5f;
        /// <summary>Combat Spec 4.8: where the Guardian stops when chasing.</summary>
        public const float ChaseStopDistance = 2.5f;
        /// <summary>Combat Spec 4.8: circular arena radius.</summary>
        public const float ArenaRadius = 20f;
        /// <summary>Combat Spec 4.8: player starts this far from the Guardian.</summary>
        public const float StartDistance = 12f;

        // ---- Phase two (Combat Spec 4.10) [DECIDED 2026-11-28 by the student] ----
        /// <summary>At or below this share of its HP the Guardian is enraged.</summary>
        public const float EnrageAtHpShare = 0.5f;
        /// <summary>Enraged, every tell is this much shorter (never below the skill's fair minimum).</summary>
        public const float EnragedTellScale = 0.8f;

        // ---- The closing rift (Combat Spec 4.11) [DECIDED 2026-11-28 by the student] ----
        /// <summary>The arena's edge starts closing in this long into the fight...</summary>
        public const float RiftCloseStart = 60f;
        /// <summary>...at this speed (metres per second)...</summary>
        public const float RiftCloseSpeed = 0.12f;
        /// <summary>...down to this radius.</summary>
        public const float RiftMinRadius = 9f;
        /// <summary>Touching the closing edge burns: this much damage every <see cref="RiftTick"/> seconds.</summary>
        public const float RiftDamage = 40f;
        public const float RiftTick = 0.5f;

        // ---- Gimmicks (Combat Spec 4.9) ----
        /// <summary>Alma Mater's ward cuts the damage she takes by this share until the owl is struck.</summary>
        public const float WardReduction = 0.6f;
        /// <summary>The Columbia Lion roars this long into the fight, then every <see cref="RoarInterval"/>.</summary>
        public const float FirstRoar = 14f, RoarInterval = 18f;
        /// <summary>The Book Keeper leaves fire under the player this long into the fight, then every <see cref="FireInterval"/>.</summary>
        public const float FirstFire = 10f, FireInterval = 12f;
        /// <summary>A fire patch's radius, its warning before it burns, its damage per <see cref="RiftTick"/>, and how many at most.</summary>
        public const float FireRadius = 2.5f, FireIgnite = 1.5f, FireDamage = 30f;
        public const int MaxFires = 8;

        // ---- Structures in the arena (Combat Spec 4.12) [DECIDED 2026-11-28 by the student] ----
        /// <summary>A piece of a building inside the arena: two Fire Bolts break it; any Guardian skill smashes it.</summary>
        // Doubled with Fire Bolt's damage on 2026-12-06, so that it still takes a starter two bolts, and the Guardian as long to push through.
        public const float ObstacleHp = 1000f;
        /// <summary>The Guardian shoulders through a structure in its way at this damage per second.</summary>
        public const float BulldozePerSecond = 1800f;
        /// <summary>The player's footprint against structures.</summary>
        public const float PlayerRadius = 0.5f;
    }

    public enum AreaShape { None, Cone, Circle, Line, Ring, CirclesOnPlayer }

    /// <summary>Crowd control a Guardian skill puts on the player when it hits [DECIDED 2026-11-28].</summary>
    public enum PlayerStatus { None, Slow, Root }

    /// <summary>One Guardian skill: tell → hit → recovery (Combat Spec 4.2).</summary>
    public sealed class GuardianSkillDef
    {
        public string Id;
        public string Name;
        public AreaShape Shape;
        public float Range;          // cone range, circle/ring outer radius, line length, ember radius
        public float InnerRadius;    // ring only
        public float Width;          // line only
        public float AngleDegrees;   // cone only
        /// <summary>Base tell at T3; tiers scale it (Combat Spec 4.1), never below <see cref="MinTell"/>.</summary>
        public float Tell;
        /// <summary>Shortest fair tell: worst-case escape from melee range at run speed plus 0.4 s to react.</summary>
        public float MinTell;
        public float BaseDamage;
        public float Recovery;
        public DamageType DamageType;
        public int Pulses = 1;          // embers: number of circles
        public float PulseInterval;     // embers: seconds between placements
        public float BuffDuration;      // fury
        public float BuffDamageMultiplier = 1f;  // fury: its skills (and auto-attacks, if on) hit this much harder while it lasts
        public float BuffSpeedMultiplier = 1f;   // Beast Form: it moves this much faster while it lasts
        /// <summary>Crowd control on a hit: a slow (moves at 1 − <see cref="SlowFraction"/>) or a root (cannot move or leap).</summary>
        public PlayerStatus PlayerStatus;
        /// <summary>
        /// How far a hit throws the player away from the Guardian, metres [DECIDED 2026-11-28 after the first external
        /// playtest]: it tells her she was hit, and costs her position and a moment of control (<see cref="GuardianRules.KnockbackTime"/>).
        /// </summary>
        public float Knockback;
        public float StatusDuration;
        public float SlowFraction;
        public bool IsCrowdControl => PlayerStatus != PlayerStatus.None;
        /// <summary>A Line skill that is shot, not charged: the Guardian stays where it is (and can use it while bound).</summary>
        public bool Stays;
        /// <summary>What it is made of, for how it looks; the damage to the player does not depend on it.</summary>
        public Element Element;
    }

    public sealed class TierDef
    {
        public string Id;
        public float MaxHp;
        /// <summary>Scales every skill's tell: long at low tiers (easy to dodge), short at high tiers.</summary>
        public float TellMultiplier;
        /// <summary>Added to the Guardian's own Def and Res (Combat Spec 4.1), so higher tiers resist more.</summary>
        public float Def, Res;
    }

    /// <summary>Equipment slots (Combat Spec 5.2). Each has an equipment-skill key; Trinket has two slots (D, C).</summary>
    public enum ArtifactSlot { Helm, Armor, LeftHand, RightHand, Gloves, Trinket, Boots }

    public enum Rarity { Relic = 1, Heirloom = 2, Treasure = 3, Mythic = 4 }

    /// <summary>
    /// Kinds of hand-held item. Daggers, one-handed swords, shields and magic off-hands (tomes, orbs) can be worn in the
    /// left hand as an off-hand weapon; a staff, or a weapon of no kind, is a main weapon only (ArtifactDef.CanOffHand).
    /// </summary>
    public enum WeaponKind { None, Dagger, Sword, Staff, Shield, Tome, Orb }

    public sealed class ArtifactDef
    {
        public string Id;
        public string Name;
        /// <summary>Player-facing trait text for the item tooltip, e.g. "Power +30%".</summary>
        public string Description;
        public ArtifactSlot Slot;
        public Rarity Rarity;
        /// <summary>
        /// Set for a general item (GDD 6.6), which is not an artifact: it has a general grade, no artifact grade (so it
        /// adds nothing to the gear score), and never a trait.
        /// </summary>
        public GeneralGrade? General;
        public bool IsGeneral => General.HasValue;
        /// <summary>
        /// What kind of weapon it is, for an item held in a hand [DECIDED 2026-12-01 by the student]. Her right hand
        /// holds her main weapon, her left an off-hand one, and only some kinds can be off-hand weapons
        /// (<see cref="CanOffHand"/>). See <see cref="PrototypeContent.SlotsOf"/>.
        /// </summary>
        public WeaponKind Weapon;
        /// <summary>It may be worn in the left hand, beside a main weapon: a dagger, a one-handed sword, a shield, or a magic off-hand (a tome, an orb).</summary>
        public bool CanOffHand => Weapon == WeaponKind.Dagger || Weapon == WeaponKind.Sword || IsOffHandOnly;
        /// <summary>It is never a main weapon: a shield, a tome, an orb. Such an item's own slot is the left hand.</summary>
        public bool IsOffHandOnly => Weapon == WeaponKind.Shield || Weapon == WeaponKind.Tome || Weapon == WeaponKind.Orb;
        /// <summary>
        /// A weapon fought with from range (a staff) [DECIDED 2026-11-30 by the student]. It changes only how she moves:
        /// she carries it upright, casts with it, and strikes with it in her own way; every ability and the auto-attack
        /// work as with a blade.
        /// </summary>
        public bool Ranged;
        public float Hp, Mp, Strength, Intelligence, Agility, Def, Res, Precision, Speed;
        /// <summary>
        /// Mana it regenerates, MP a second, on top of her own [DECIDED 2026-12-06 by the student: items for magic, such
        /// as a staff, regenerate mana]. In the budget it costs <see cref="ItemBudget.PointsPerMpRegen"/> points each.
        /// </summary>
        public float MpRegen;
        /// <summary>The artifact's trait (Combat Spec 5.4).</summary>
        public IReadOnlyList<TraitPart> Trait = new TraitPart[0];
    }

    /// <summary>A character's stats before items (GDD 6.2). The prototype has no levels, so these are fixed.</summary>
    public sealed class BaseStats
    {
        public float Hp, Mp, Strength, Intelligence, Agility, Def, Res, Precision, Speed;

        public float this[StatKind stat] => stat switch
        {
            StatKind.Hp => Hp, StatKind.Mp => Mp, StatKind.Strength => Strength, StatKind.Intelligence => Intelligence,
            StatKind.Agility => Agility, StatKind.Def => Def, StatKind.Res => Res, StatKind.Precision => Precision,
            _ => Speed,
        };
    }

    /// <summary>A player's final numbers after artifacts (Combat Spec 3.3).</summary>
    public sealed class PlayerBuild
    {
        readonly Dictionary<StatKind, float> _stats = new Dictionary<StatKind, float>();

        public float this[StatKind stat] => _stats[stat];
        public float MaxHp => this[StatKind.Hp];
        public float MaxMp => this[StatKind.Mp];
        public float Strength => this[StatKind.Strength];
        public float Intelligence => this[StatKind.Intelligence];

        public float PhysicalReduction => PlayerRules.Rating(this[StatKind.Def]);
        public float MagicReduction => PlayerRules.Rating(this[StatKind.Res]);
        public float CooldownReduction => PlayerRules.Rating(this[StatKind.Agility]);
        public float CritChance => PlayerRules.Rating(this[StatKind.Precision]);
        public float RunSpeed => PlayerRules.RunSpeed * (1f + this[StatKind.Speed] / 100f);
        /// <summary>MP regenerated a second: her own and what her items add (before the Meditation passive).</summary>
        public float MpRegen => PlayerRules.MpRegenPerSecond + Artifacts.Sum(a => a.MpRegen);
        /// <summary>The passive skill she has chosen; set for a fight from the account (<see cref="With"/>).</summary>
        public PassiveSkill PassiveSkill { get; private set; }
        /// <summary>This build with a passive skill chosen.</summary>
        public PlayerBuild With(PassiveSkill passive) { PassiveSkill = passive; return this; }

        public IReadOnlyList<ArtifactDef> Artifacts { get; }
        readonly Dictionary<ArtifactDef, ArtifactSlot> _slots;
        /// <summary>The slot an item of this build is worn in (a second weapon is in the left hand, as her off-hand).</summary>
        public ArtifactSlot SlotOf(ArtifactDef artifact) => _slots.TryGetValue(artifact, out var slot) ? slot : artifact.Slot;
        /// <summary>She holds a ranged weapon (<see cref="ArtifactDef.Ranged"/>): her animations follow it; the rules do not change.</summary>
        public bool IsRanged => Artifacts.Any(a => a.Ranged);
        public int GearScore => Artifacts.Sum(a => (int)a.Rarity);

        public PlayerBuild(BaseStats baseStats, IEnumerable<ArtifactDef> artifacts)
        {
            if (baseStats == null) throw new ArgumentNullException(nameof(baseStats));
            Artifacts = (artifacts ?? Enumerable.Empty<ArtifactDef>()).ToArray();
            _slots = PrototypeContent.SlotsOf(Artifacts);
            // Hands: one main weapon in the right; beside it, at most one off-hand weapon of a kind that may be one.
            var second = Artifacts.Where(a => a.Slot == ArtifactSlot.RightHand).Skip(1).FirstOrDefault(a => !a.CanOffHand);
            if (second != null)
                throw new ArgumentException($"{second.Name} cannot be worn in the off hand (a dagger, a one-handed sword, a shield or a magic off-hand can).");
            if (Artifacts.Any(a => _slots[a] == ArtifactSlot.LeftHand && a.Weapon != WeaponKind.None) && Artifacts.All(a => _slots[a] != ArtifactSlot.RightHand))
                throw new ArgumentException("An off-hand item needs a main weapon in the right hand.");
            if (Artifacts.GroupBy(a => _slots[a]).Any(g => g.Count() > SlotCapacity(g.Key)))
                throw new ArgumentException("At most one artifact per slot (two trinkets).");
            foreach (var a in Artifacts)
            foreach (StatKind stat in Enum.GetValues(typeof(StatKind)))
                if (Multiplier(new[] { a }, stat) > PlayerRules.MaxStatMultiplierPerArtifact + 1e-6f)
                    throw new ArgumentException($"{a.Id} multiplies {stat} by more than x{PlayerRules.MaxStatMultiplierPerArtifact}.");

            // Flat bonuses first, then multipliers; multipliers from different artifacts multiply together.
            foreach (StatKind stat in Enum.GetValues(typeof(StatKind)))
                _stats[stat] = (baseStats[stat] + Artifacts.Sum(a => Flat(a, stat))) * Multiplier(Artifacts, stat);
        }

        static float Flat(ArtifactDef a, StatKind stat) => stat switch
        {
            StatKind.Hp => a.Hp, StatKind.Mp => a.Mp, StatKind.Strength => a.Strength, StatKind.Intelligence => a.Intelligence,
            StatKind.Agility => a.Agility, StatKind.Def => a.Def, StatKind.Res => a.Res, StatKind.Precision => a.Precision,
            _ => a.Speed,
        };

        static float Multiplier(IEnumerable<ArtifactDef> artifacts, StatKind stat) =>
            PassiveEffects(artifacts, TraitEffectKind.MultiplyStat).Where(e => e.Stat == stat)
                .Aggregate(1f, (m, e) => m * e.Value);

        static IEnumerable<TraitEffect> PassiveEffects(IEnumerable<ArtifactDef> artifacts, TraitEffectKind kind) =>
            artifacts.SelectMany(a => a.Trait).Where(p => p.Mode == TraitMode.Passive)
                .SelectMany(p => p.Effects).Where(e => e.Kind == kind);

        /// <summary>Product of (1 + Value) for passive effects of this kind that target <paramref name="type"/>.</summary>
        public float VersusType(TraitEffectKind kind, CreatureType type) =>
            PassiveEffects(Artifacts, kind).Where(e => e.Creature == type).Aggregate(1f, (m, e) => m * (1f + e.Value));

        /// <summary>Product of (1 + Value) for passive effects on damage dealt of this type (1 with none).</summary>
        public float DamageDealt(DamageType type) =>
            PassiveEffects(Artifacts, TraitEffectKind.DamageDealt).Where(e => e.Damage == type).Aggregate(1f, (m, e) => m * (1f + e.Value));

        /// <summary>Her physical damage is Holy (the Origin Sage's Sword).</summary>
        public bool HolyStrikes => PassiveEffects(Artifacts, TraitEffectKind.HolyStrikes).Any();

        /// <summary>Product of (1 + Value) for passive effects on all damage taken (1 with none).</summary>
        public float DamageTaken =>
            PassiveEffects(Artifacts, TraitEffectKind.DamageTaken).Aggregate(1f, (m, e) => m * (1f + e.Value));

        /// <summary>Every trait part from equipped artifacts, with the artifact it came from.</summary>
        public IEnumerable<(ArtifactDef Artifact, TraitPart Part)> TraitParts =>
            Artifacts.SelectMany(a => a.Trait.Select(p => (a, p)));

        /// <summary>The last passive effect of this kind (and ability, if given), or null.</summary>
        public TraitEffect Passive(TraitEffectKind kind, Ability ability = Ability.None) =>
            TraitParts.Where(t => t.Part.Mode == TraitMode.Passive)
                .SelectMany(t => t.Part.Effects)
                .LastOrDefault(e => e.Kind == kind && (ability == Ability.None || e.Ability == ability));

        public static int SlotCapacity(ArtifactSlot slot) => slot == ArtifactSlot.Trinket ? 2 : 1;

        /// <summary>
        /// The skill bar before the player rearranges it: equipped artifacts that have an equipment skill, in equip
        /// order, in slots 1–6 (null for empty). Artifact skills beyond six do not fit and cannot be used.
        /// </summary>
        public IReadOnlyList<string> DefaultSkillBar
        {
            get
            {
                var bar = new string[PlayerRules.SkillBarSize];
                var withSkill = Artifacts.Where(a => a.Trait.Any(p => p.Mode == TraitMode.EquipmentSkill)).Take(bar.Length).ToArray();
                for (var i = 0; i < withSkill.Length; i++) bar[i] = withSkill[i].Id;
                return bar;
            }
        }
    }

    /// <summary>All prototype content from the Combat Spec, in one place.</summary>
    public static class PrototypeContent
    {
        /// <summary>Base stats of both test builds (Combat Spec 3.3).</summary>
        public static BaseStats Base => new BaseStats { Hp = 1000f, Mp = 100f, Strength = 40f, Intelligence = 40f };

        // T1 and T2 HP lowered 2026-12-14 (5,500 to 4,200 and 6,400 to 5,600) on the student's call that Guardians were too
        // tough for a new account. What was observed: a demo on a new account, lost with the skills mostly dodged, which
        // was most likely the fallback Guardian at T2 (the agent's sign-in was found expired afterwards). T1's number rests on playtest p1 (2026-11-28) and
        // bot runs only. Both numbers are proposed; T3 is as the student liked it.
        public static readonly IReadOnlyList<TierDef> Tiers = new[]
        {
            new TierDef { Id = "T1", MaxHp = 4200f, TellMultiplier = 1.40f, Def = 0f, Res = 0f },
            new TierDef { Id = "T2", MaxHp = 5600f, TellMultiplier = 1.20f, Def = 5f, Res = 5f },
            new TierDef { Id = "T3", MaxHp = 7500f, TellMultiplier = 1.00f, Def = 10f, Res = 10f },
            new TierDef { Id = "T4", MaxHp = 8700f, TellMultiplier = 0.90f, Def = 20f, Res = 20f },
            new TierDef { Id = "T5", MaxHp = 9800f, TellMultiplier = 0.80f, Def = 30f, Res = 30f },
        };

        public static readonly IReadOnlyList<GuardianSkillDef> Skills = new[]
        {
            new GuardianSkillDef { Id = "cleave", Name = "Cleave", Shape = AreaShape.Cone, AngleDegrees = 90f, Range = 6f, Tell = 1.2f, MinTell = 0.7f, BaseDamage = 200f, Recovery = 1.0f, DamageType = DamageType.Physical, Knockback = 3f },
            new GuardianSkillDef { Id = "slam", Name = "Slam", Shape = AreaShape.Circle, Range = 5f, Tell = 1.6f, MinTell = 0.8f, BaseDamage = 250f, Recovery = 1.5f, DamageType = DamageType.Physical, Knockback = 4.5f },
            new GuardianSkillDef { Id = "charge", Name = "Charge", Shape = AreaShape.Line, Range = 15f, Width = 3f, Tell = 1.4f, MinTell = 0.7f, BaseDamage = 220f, Recovery = 2.0f, DamageType = DamageType.Physical, Knockback = 6f },
            new GuardianSkillDef { Id = "rings", Name = "Shock Rings", Shape = AreaShape.Ring, InnerRadius = 4f, Range = 12f, Tell = 1.8f, MinTell = 1.0f, BaseDamage = 180f, Recovery = 1.2f, DamageType = DamageType.Magic, Knockback = 3.5f },
            new GuardianSkillDef { Id = "embers", Name = "Embers", Shape = AreaShape.CirclesOnPlayer, Range = 3f, Tell = 1.0f, MinTell = 0.9f, BaseDamage = 120f, Recovery = 0.8f, DamageType = DamageType.Magic, Pulses = 3, PulseInterval = 0.6f, Knockback = 1.5f },
            new GuardianSkillDef { Id = "fury", Name = "Fury", Shape = AreaShape.None, Tell = 1.0f, MinTell = 0.5f, Recovery = 0f, BuffDuration = 8f, BuffDamageMultiplier = 1.5f },
            // Crowd control [DECIDED 2026-11-28]: little damage, but they set up the next skill (Combo leads with them).
            new GuardianSkillDef { Id = "frost", Name = "Frost Wave", Shape = AreaShape.Cone, AngleDegrees = 120f, Range = 9f, Tell = 1.1f, MinTell = 0.7f, BaseDamage = 60f, Recovery = 0.6f, DamageType = DamageType.Magic, PlayerStatus = PlayerStatus.Slow, StatusDuration = 3f, SlowFraction = 0.5f, Knockback = 2f },
            new GuardianSkillDef { Id = "bind", Name = "Binding Glyph", Shape = AreaShape.CirclesOnPlayer, Range = 2.5f, Tell = 1.0f, MinTell = 0.8f, BaseDamage = 40f, Recovery = 0.5f, DamageType = DamageType.Magic, PlayerStatus = PlayerStatus.Root, StatusDuration = 1.6f },
            // The pools' further skills [DECIDED 2026-12-01 by the student: four basic skills for each creature type and
            // each nature; which skills, and their numbers, are proposed]. All use the shapes and effects above.
            // Beast (with Cleave, Charge, Fury)
            new GuardianSkillDef { Id = "maul", Name = "Maul", Shape = AreaShape.Circle, Range = 4f, Tell = 1.1f, MinTell = 0.7f, BaseDamage = 210f, Recovery = 1.0f, DamageType = DamageType.Physical, Knockback = 3f },
            // Undead (with Binding Glyph, Frost Wave)
            new GuardianSkillDef { Id = "bone_spikes", Name = "Bone Spikes", Shape = AreaShape.Line, Stays = true, Range = 14f, Width = 2.6f, Tell = 1.2f, MinTell = 0.7f, BaseDamage = 210f, Recovery = 1.0f, DamageType = DamageType.Physical, Knockback = 2f },
            // Deathly Wail [DECIDED 2026-12-07 by the student: a circle, where it was a ring of 3 to 10 m that slowed, so
            // that the Undead have a skill that covers the ground round them; its numbers are proposed]. A plain blow
            // without the slow, so that it may be brought at T1 too, where crowd control is kept out.
            new GuardianSkillDef { Id = "wail", Name = "Deathly Wail", Shape = AreaShape.Circle, Range = 6f, Tell = 1.4f, MinTell = 0.9f, BaseDamage = 170f, Recovery = 0.8f, DamageType = DamageType.Magic },
            // Construct (with Slam)
            new GuardianSkillDef { Id = "stomp", Name = "Stomp", Shape = AreaShape.Circle, Range = 7f, Tell = 1.8f, MinTell = 1.0f, BaseDamage = 180f, Recovery = 1.4f, DamageType = DamageType.Physical, Knockback = 4f },
            new GuardianSkillDef { Id = "crushing_blow", Name = "Crushing Blow", Shape = AreaShape.Cone, AngleDegrees = 60f, Range = 8f, Tell = 1.5f, MinTell = 0.8f, BaseDamage = 300f, Recovery = 1.6f, DamageType = DamageType.Physical, Knockback = 3f },
            new GuardianSkillDef { Id = "rubble_throw", Name = "Rubble Throw", Shape = AreaShape.CirclesOnPlayer, Range = 3f, Tell = 1.1f, MinTell = 0.9f, BaseDamage = 150f, Recovery = 1.0f, DamageType = DamageType.Physical, Pulses = 2, PulseInterval = 0.7f, Knockback = 1.5f },
            // Elemental
            new GuardianSkillDef { Id = "arc_burst", Name = "Arc Burst", Shape = AreaShape.Circle, Range = 6f, Tell = 1.3f, MinTell = 0.8f, BaseDamage = 220f, Recovery = 1.2f, DamageType = DamageType.Magic },
            new GuardianSkillDef { Id = "prism_beam", Name = "Prism Beam", Shape = AreaShape.Line, Stays = true, Range = 20f, Width = 2.2f, Tell = 1.1f, MinTell = 0.7f, BaseDamage = 230f, Recovery = 1.0f, DamageType = DamageType.Magic },
            new GuardianSkillDef { Id = "flux_ring", Name = "Flux Ring", Shape = AreaShape.Ring, InnerRadius = 5f, Range = 13f, Tell = 1.7f, MinTell = 1.0f, BaseDamage = 190f, Recovery = 1.2f, DamageType = DamageType.Magic },
            new GuardianSkillDef { Id = "surge", Name = "Surge", Shape = AreaShape.None, Tell = 1.0f, MinTell = 0.5f, Recovery = 0f, BuffDuration = 6f, BuffDamageMultiplier = 1.4f },
            // Metal
            new GuardianSkillDef { Id = "iron_sweep", Name = "Iron Sweep", Shape = AreaShape.Cone, AngleDegrees = 140f, Range = 5f, Tell = 1.3f, MinTell = 0.7f, BaseDamage = 180f, Recovery = 1.0f, DamageType = DamageType.Physical, Knockback = 3f },
            new GuardianSkillDef { Id = "shrapnel", Name = "Shrapnel", Shape = AreaShape.CirclesOnPlayer, Range = 2.2f, Tell = 1.0f, MinTell = 0.9f, BaseDamage = 80f, Recovery = 0.8f, DamageType = DamageType.Physical, Pulses = 4, PulseInterval = 0.4f },
            new GuardianSkillDef { Id = "resonance", Name = "Resonance", Shape = AreaShape.Ring, InnerRadius = 3f, Range = 9f, Tell = 1.4f, MinTell = 0.9f, BaseDamage = 100f, Recovery = 0.8f, DamageType = DamageType.Magic, PlayerStatus = PlayerStatus.Slow, StatusDuration = 2f, SlowFraction = 0.4f },
            new GuardianSkillDef { Id = "tempered", Name = "Tempered", Shape = AreaShape.None, Tell = 1.0f, MinTell = 0.5f, Recovery = 0f, BuffDuration = 8f, BuffDamageMultiplier = 1.3f },
            // Mage (with Embers, Shock Rings)
            new GuardianSkillDef { Id = "arcane_lance", Name = "Arcane Lance", Shape = AreaShape.Line, Stays = true, Range = 22f, Width = 2f, Tell = 1.2f, MinTell = 0.7f, BaseDamage = 240f, Recovery = 1.0f, DamageType = DamageType.Magic },
            new GuardianSkillDef { Id = "hex", Name = "Hex", Shape = AreaShape.CirclesOnPlayer, Range = 3f, Tell = 1.0f, MinTell = 0.8f, BaseDamage = 60f, Recovery = 0.5f, DamageType = DamageType.Magic, PlayerStatus = PlayerStatus.Slow, StatusDuration = 3f, SlowFraction = 0.5f },
            // Earth
            new GuardianSkillDef { Id = "quake", Name = "Quake", Shape = AreaShape.Circle, Range = 9f, Tell = 2.0f, MinTell = 1.2f, BaseDamage = 200f, Recovery = 1.5f, DamageType = DamageType.Physical, Knockback = 2f },
            new GuardianSkillDef { Id = "rockfall", Name = "Rockfall", Shape = AreaShape.CirclesOnPlayer, Range = 3f, Tell = 1.0f, MinTell = 0.9f, BaseDamage = 130f, Recovery = 0.8f, DamageType = DamageType.Physical, Pulses = 3, PulseInterval = 0.5f, Knockback = 1.5f },
            new GuardianSkillDef { Id = "fissure", Name = "Fissure", Shape = AreaShape.Line, Stays = true, Range = 16f, Width = 3f, Tell = 1.3f, MinTell = 0.7f, BaseDamage = 230f, Recovery = 1.2f, DamageType = DamageType.Physical, Knockback = 2f },
            new GuardianSkillDef { Id = "mire", Name = "Mire", Shape = AreaShape.Cone, AngleDegrees = 120f, Range = 9f, Tell = 1.1f, MinTell = 0.7f, BaseDamage = 60f, Recovery = 0.6f, DamageType = DamageType.Physical, PlayerStatus = PlayerStatus.Slow, StatusDuration = 3f, SlowFraction = 0.5f },
        };

        /// <summary>
        /// The four basic skills of each creature type and of each nature [DECIDED 2026-12-01 by the student]. A Guardian
        /// is designed by giving it a type, a nature and the artifacts it wears: its skills follow (<see cref="PoolFor"/>).
        /// </summary>
        public static readonly IReadOnlyDictionary<CreatureType, string[]> SpeciesPools = new Dictionary<CreatureType, string[]>
        {
            { CreatureType.Beast, new[] { "cleave", "maul", "charge", "fury" } },
            { CreatureType.Undead, new[] { "bone_spikes", "wail", "frost", "bind" } },
            { CreatureType.Construct, new[] { "slam", "stomp", "crushing_blow", "rubble_throw" } },
            { CreatureType.Elemental, new[] { "arc_burst", "prism_beam", "flux_ring", "surge" } },
        };
        public static readonly IReadOnlyDictionary<GuardianNature, string[]> NaturePools = new Dictionary<GuardianNature, string[]>
        {
            { GuardianNature.None, new string[0] },
            { GuardianNature.Metal, new[] { "iron_sweep", "shrapnel", "resonance", "tempered" } },
            { GuardianNature.Mage, new[] { "embers", "rings", "arcane_lance", "hex" } },
            { GuardianNature.Earth, new[] { "quake", "rockfall", "fissure", "mire" } },
        };

        /// <summary>
        /// Everything a Guardian can bring to a fight, which is what the in-game agent chooses its setup from: the four
        /// skills of its creature type, the four of its nature, and the skills of the artifacts it wears (up to ten).
        /// </summary>
        public static IReadOnlyList<GuardianSkillDef> PoolFor(GuardianProfile guardian) =>
            SpeciesPools[guardian.Type].Concat(NaturePools[guardian.Nature]).Select(id => Skills.First(s => s.Id == id))
                .Concat(HeldSkills(guardian)).ToArray();

        /// <summary>
        /// The look and sound of a Guardian's skill: its creature type's or its nature's when it comes from one of
        /// those pools, Artifact for any other (a worn item's skill).
        /// </summary>
        public static SkillTheme ThemeOf(string skillId)
        {
            foreach (var pool in SpeciesPools)
                if (pool.Value.Contains(skillId))
                    return pool.Key switch
                    {
                        CreatureType.Beast => SkillTheme.Beast,
                        CreatureType.Undead => SkillTheme.Undead,
                        CreatureType.Construct => SkillTheme.Construct,
                        _ => SkillTheme.Elemental,
                    };
            foreach (var pool in NaturePools)
                if (pool.Value.Contains(skillId))
                    return pool.Key switch
                    {
                        GuardianNature.Metal => SkillTheme.Metal,
                        GuardianNature.Mage => SkillTheme.Mage,
                        _ => SkillTheme.Earth,
                    };
            return SkillTheme.Artifact;
        }

        /// <summary>
        /// The strategies a Guardian fights with [DECIDED 2026-12-07 by the student: Steady is gone from them; with it a
        /// new account's fight was the same fixed rotation whatever the agent chose]. The plain rotation itself stays in
        /// the rules under its old id "steady" for the training's Echo, whose lessons need it to do the same thing each
        /// time, and for the rule tests; no Guardian's setup can have it.
        /// </summary>
        public static readonly IReadOnlyList<string> StrategyIds = new[] { "aggressive", "combo", "reactive" };

        /// <summary>The Columbia Lion's roar (its gimmick, never chosen by a setup): it slows whoever is near.</summary>
        public static readonly GuardianSkillDef LionRoar = new GuardianSkillDef { Id = "lion_roar", Name = "Roar", Shape = AreaShape.Circle,
            Range = 13f, Tell = 1.0f, MinTell = 0.8f, BaseDamage = 0f, Recovery = 0.1f, DamageType = DamageType.Magic,
            PlayerStatus = PlayerStatus.Slow, StatusDuration = 2.5f, SlowFraction = 0.5f };
        /// <summary>The pounce that follows the roar: a wide, heavy blow, then a long opening.</summary>
        public static readonly GuardianSkillDef LionPounce = new GuardianSkillDef { Id = "lion_pounce", Name = "Pounce", Shape = AreaShape.Circle,
            Range = 8f, Tell = 2.2f, MinTell = 1.8f, BaseDamage = 320f, Recovery = 2.2f, DamageType = DamageType.Physical, Knockback = 5f };

        // (Declared before the artifacts and the Guardians that use them: static fields are set in this order.)
        // The Origin Sage's two skills, defined once for whoever holds his staff or his sword. They have a wind-up and
        // can miss, so they hit hard [DECIDED 2026-12-01 by the student: an expected damage near Ultimate Slash's].
        // Judgement's twelve swords are each worth one blow of Ultimate Slash (1 x Strength; no crit, but the Sword's
        // +20%); Holy Arrow gives about as much for each second of its shorter cooldown (5 x Intelligence every 15 s).
        static readonly WieldedSkill HolyArrow = new WieldedSkill
        {
            Id = "holy_arrow", Name = "Holy Arrow", Kind = WieldedKind.Shot, Damage = DamageType.Magic, Element = Element.Holy,
            Stat = StatKind.Intelligence, Coefficient = 5f, Windup = 0.8f, Range = 34f, Width = 2.4f, Speed = 30f, Recovery = 1.0f,
        };
        static readonly WieldedSkill Judgement = new WieldedSkill
        {
            Id = "judgement", Name = "Judgement", Kind = WieldedKind.Rain, Damage = DamageType.Physical, Element = Element.Holy,
            Stat = StatKind.Strength, Coefficient = 1f, Windup = 1.0f, Radius = 2.6f, Count = 12, Interval = 0.25f, Recovery = 1.4f,
        };
        // Steel Bind (the Staff of Alma Mater), the same way: one strike of steel vines on the spot where the target stood.
        static readonly WieldedSkill SteelBind = new WieldedSkill
        {
            Id = "steel_bind", Name = "Steel Bind", Kind = WieldedKind.Rain, Damage = DamageType.Magic,
            Stat = StatKind.Intelligence, Coefficient = 0.5f, Windup = 0.8f, Radius = 2.5f, Count = 1, BindSeconds = 2f, Recovery = 0.5f,
        };
        // What each Guardian wears, which is also what it drops. (The Book Keeper wears nothing: the one exception.)
        static readonly string[] SageItems = { "sage_staff", "sage_sword" };
        static readonly string[] AlmaItems = { "wreath_of_alma_mater", "staff_of_alma_mater" };
        static readonly string[] LionItems = { "columbia_lions_fang", "columbia_lions_pelt" };

        /// <summary>The six Columbia landmark artifacts (Combat Spec 5.3), grouped by the landmark that drops them.</summary>
        public static readonly IReadOnlyList<ArtifactDef> Artifacts = new[]
        {
            // Alma Mater statue
            // Heirloom since 2026-11-30 (the student; it was a Relic with +150 HP, +10 Res): its stats rise to the
            // Heirloom budget of 32 points.
            new ArtifactDef { Id = "wreath_of_alma_mater", Name = "Scholar's Wreath", Description = "Max MP +30%",
                Slot = ArtifactSlot.Helm, Rarity = Rarity.Heirloom, Hp = 200f, Res = 12f,
                Trait = new[] { Passive(new TraitEffect { Kind = TraitEffectKind.MultiplyStat, Stat = StatKind.Mp, Value = 1.3f }) } },
            // Mythic since 2026-11-30 (the student; it was a Relic with +25 Intelligence): the game's ranged weapon. Its
            // stats rise to the Mythic budget of 55 points, it keeps Intelligence +30%, and it gains the skill Steel Bind:
            // the Guardian is bound in steel for 2 s (GuardianStatus.Bind: it cannot walk or charge, but still uses its
            // other skills) and takes light damage (0.5 × Intelligence, magic). The stats, the damage and the cooldown are
            // proposed.
            new ArtifactDef { Id = "staff_of_alma_mater", Name = "Scholar's Staff",
                Description = "Intelligence +30%. Regenerates 3 MP a second. Skill: Steel Bind, 0.8 s after it is called steel vines rise where the Guardian stood; if it is still there they hold it in place for 2 s (it can still use skills that do not move it) and deal light damage (25 s cooldown)",
                Slot = ArtifactSlot.RightHand, Rarity = Rarity.Mythic, Intelligence = 45f, Mp = 100f, MpRegen = 3f, Ranged = true, Weapon = WeaponKind.Staff,
                Trait = new[]
                {
                    Passive(new TraitEffect { Kind = TraitEffectKind.MultiplyStat, Stat = StatKind.Intelligence, Value = 1.3f }),
                    new TraitPart { Mode = TraitMode.EquipmentSkill, Cooldown = 25f, Effects = new[]
                    {
                        new TraitEffect { Kind = TraitEffectKind.UseSkill, Skill = SteelBind },
                    } },
                } },

            // The Origin Sage (the boss) [DECIDED 2026-12-01 by the student: the two items, their grade, their traits and
            // skills; the flat stats, coefficients and cooldowns are proposed].
            // His staff: magic damage +30%, and Holy Arrow, a shaft of holy light (magic; Holy doubles against Undead).
            new ArtifactDef { Id = "sage_staff", Name = "Staff of the Origin Sage",
                Description = "Magic damage +30%. Regenerates 3 MP a second. Skill: Holy Arrow, after a 0.8 s cast a shaft of holy light flies straight where you aim; very heavy magic damage if it hits, doubled against the Undead (15 s cooldown)",
                Slot = ArtifactSlot.RightHand, Rarity = Rarity.Mythic, Intelligence = 50f, Mp = 100f, MpRegen = 3f, Ranged = true, Weapon = WeaponKind.Staff,
                Trait = new[]
                {
                    Passive(new TraitEffect { Kind = TraitEffectKind.DamageDealt, Damage = DamageType.Magic, Value = 0.3f }),
                    new TraitPart { Mode = TraitMode.EquipmentSkill, Cooldown = 15f, Effects = new[]
                    {
                        new TraitEffect { Kind = TraitEffectKind.UseSkill, Skill = HolyArrow },
                    } },
                } },
            // His sword (a one-handed sword, so it may be held in the off hand): her physical damage becomes Holy and
            // rises 20%, and Judgement drops twelve swords of light on the Guardian.
            new ArtifactDef { Id = "sage_sword", Name = "Sword of the Origin Sage",
                Description = "Physical damage is Holy (doubled against the Undead) and +20%. Skill: Judgement, twelve swords of light fall one after another, each on the spot where the Guardian stood a second before, each as heavy as a blow of Ultimate Slash (40 s cooldown)",
                Slot = ArtifactSlot.RightHand, Rarity = Rarity.Mythic, Strength = 45f, Precision = 15f, Weapon = WeaponKind.Sword,
                Trait = new[]
                {
                    Passive(new TraitEffect { Kind = TraitEffectKind.HolyStrikes }),
                    Passive(new TraitEffect { Kind = TraitEffectKind.DamageDealt, Damage = DamageType.Physical, Value = 0.2f }),
                    new TraitPart { Mode = TraitMode.EquipmentSkill, Cooldown = 40f, Effects = new[]
                    {
                        new TraitEffect { Kind = TraitEffectKind.UseSkill, Skill = Judgement },
                    } },
                } },

            // Columbia Lion statue
            new ArtifactDef { Id = "columbia_lions_fang", Name = "Bronze Lion's Fang", Description = "20% more damage to Beasts",
                Slot = ArtifactSlot.RightHand, Rarity = Rarity.Heirloom, Strength = 20f, Precision = 12f, Weapon = WeaponKind.Dagger,
                Trait = new[] { Passive(new TraitEffect { Kind = TraitEffectKind.DamageDealtVsType, Creature = CreatureType.Beast, Value = 0.2f }) } },
            // The Pelt's trait [DECIDED 2026-11-30 by the student]: 10% less damage, always, and the skill Beast Form,
            // which raises her stats for 10 s (which stats and by how much: Strength +30% and run speed +20%, 45 s
            // cooldown, proposed). Its first trait (survive a killing blow once) went to the Columbia Blue Robe.
            new ArtifactDef { Id = "columbia_lions_pelt", Name = "Bronze Lion's Pelt",
                Description = "Take 10% less damage. Skill: Beast Form, Strength +30% and run 20% faster for 10 s (45 s cooldown)",
                Slot = ArtifactSlot.Helm, Rarity = Rarity.Mythic, Hp = 200f, Def = 15f, Speed = 10f,
                Trait = new[]
                {
                    Passive(new TraitEffect { Kind = TraitEffectKind.DamageTaken, Value = -0.1f }),
                    new TraitPart { Mode = TraitMode.EquipmentSkill, Cooldown = 45f, SkillId = "beast_form", SkillName = "Beast Form", Effects = new[]
                    {
                        new TraitEffect { Kind = TraitEffectKind.StatBuff, Stat = StatKind.Strength, Value = 1.3f, Duration = 10f },
                        new TraitEffect { Kind = TraitEffectKind.StatBuff, Stat = StatKind.Speed, Value = 1.2f, Duration = 10f },
                    } },
                } },

            // Columbia bookstore
            new ArtifactDef { Id = "columbia_blue_mortarboard", Name = "Blue Mortarboard", Description = "20% more damage to Undead",
                Slot = ArtifactSlot.Helm, Rarity = Rarity.Relic, Precision = 25f,
                Trait = new[] { Passive(new TraitEffect { Kind = TraitEffectKind.DamageDealtVsType, Creature = CreatureType.Undead, Value = 0.2f }) } },
            // The Robe's trait [DECIDED 2026-11-30 by the student]: it was an equipment skill (30% less damage for 4 s),
            // which did little in a fight won by not being hit; it now saves her once (the Lion's Pelt's first trait).
            new ArtifactDef { Id = "columbia_blue_robe", Name = "Blue Robe", Description = "Once per fight, survive a killing blow at 1 HP",
                Slot = ArtifactSlot.Armor, Rarity = Rarity.Treasure, Hp = 200f, Def = 8f, Res = 12f,
                Trait = new[]
                {
                    new TraitPart { Mode = TraitMode.Triggered, Trigger = TraitTrigger.LethalDamage, OncePerFight = true,
                        Effects = new[] { new TraitEffect { Kind = TraitEffectKind.SurviveAtOneHp } } },
                } },
        };

        /// <summary>What a Guardian has from the artifacts it wears (<see cref="GuardianProfile.Held"/>), worked out as a player's build is.</summary>
        public sealed class GuardianGear
        {
            /// <summary>Flat health, Def, Res and Speed the artifacts add (Speed in percent of its move speed, as the player's).</summary>
            public float Hp, Def, Res, Speed;
            /// <summary>Product of (1 + Value) of the artifacts' passives on all damage taken.</summary>
            public float DamageTaken = 1f;
            /// <summary>Its Strength and Intelligence with the artifacts' flat stats and multipliers.</summary>
            public float Strength, Intelligence;
            /// <summary>The artifacts' skills in the form its other skills have, each with the item's cooldown.</summary>
            public IReadOnlyList<(GuardianSkillDef Skill, float Cooldown)> Skills = new (GuardianSkillDef, float)[0];
        }

        /// <summary>
        /// A Guardian's gear: the flat stats and passives of what it wears, and the skills those artifacts give, as it
        /// uses them. A <see cref="WieldedSkill"/> is the same skill the player gets from the item, with the Guardian's
        /// stat in place of hers and the same passives, shown as a tell on the floor: a Shot is a lane it does not move
        /// down, a Rain is circles laid one by one where the player stands, and a strike that binds roots her. A skill
        /// that only raises the user's stats for a time (Beast Form) raises its damage by the Strength it gives and
        /// its move speed by the Speed.
        /// </summary>
        public static GuardianGear GearOf(GuardianProfile guardian)
        {
            var held = guardian.Held.Select(Artifact).ToArray();
            var passives = held.SelectMany(a => a.Trait).Where(p => p.Mode == TraitMode.Passive).SelectMany(p => p.Effects).ToArray();
            float Multiplied(StatKind stat) => passives.Where(e => e.Kind == TraitEffectKind.MultiplyStat && e.Stat == stat).Aggregate(1f, (m, e) => m * e.Value);
            var gear = new GuardianGear
            {
                Hp = held.Sum(a => a.Hp) * Multiplied(StatKind.Hp), Def = held.Sum(a => a.Def) * Multiplied(StatKind.Def),
                Res = held.Sum(a => a.Res) * Multiplied(StatKind.Res), Speed = held.Sum(a => a.Speed),
                DamageTaken = passives.Where(e => e.Kind == TraitEffectKind.DamageTaken).Aggregate(1f, (m, e) => m * (1f + e.Value)),
                Strength = (guardian.Strength + held.Sum(a => a.Strength)) * Multiplied(StatKind.Strength),
                Intelligence = (guardian.Intelligence + held.Sum(a => a.Intelligence)) * Multiplied(StatKind.Intelligence),
            };
            var skills = new List<(GuardianSkillDef, float)>();
            foreach (var item in held)
            foreach (var part in item.Trait.Where(p => p.Mode == TraitMode.EquipmentSkill))
            {
                var skill = part.Effects.FirstOrDefault(e => e.Kind == TraitEffectKind.UseSkill)?.Skill;
                if (skill != null)
                {
                    var more = passives.Where(e => e.Kind == TraitEffectKind.DamageDealt && e.Damage == skill.Damage).Aggregate(1f, (m, e) => m * (1f + e.Value));
                    var damage = skill.Coefficient * (skill.Stat == StatKind.Strength ? gear.Strength : gear.Intelligence) * more;
                    skills.Add((skill.Kind == WieldedKind.Shot
                        ? new GuardianSkillDef { Id = skill.Id, Name = skill.Name, Shape = AreaShape.Line, Stays = true, Range = skill.Range, Width = skill.Width,
                            Tell = skill.Windup, MinTell = Math.Min(skill.Windup, 0.7f), BaseDamage = damage, Recovery = skill.Recovery,
                            DamageType = skill.Damage, Element = skill.Element, Knockback = 2f }
                        : new GuardianSkillDef { Id = skill.Id, Name = skill.Name, Shape = AreaShape.CirclesOnPlayer, Range = skill.Radius,
                            Tell = skill.Windup, MinTell = skill.Windup * 0.9f, BaseDamage = damage, Recovery = skill.Recovery,
                            DamageType = skill.Damage, Element = skill.Element, Pulses = skill.Count, PulseInterval = skill.Interval,
                            PlayerStatus = skill.BindSeconds > 0f ? PlayerStatus.Root : PlayerStatus.None, StatusDuration = skill.BindSeconds }, part.Cooldown));
                }
                else if (part.Effects.Count > 0 && part.Effects.All(e => e.Kind == TraitEffectKind.StatBuff))
                {
                    float Buff(StatKind stat) => part.Effects.Where(e => e.Stat == stat).Aggregate(1f, (m, e) => m * e.Value);
                    skills.Add((new GuardianSkillDef { Id = part.SkillId ?? item.Id, Name = part.SkillName ?? item.Name, Shape = AreaShape.None,
                        Tell = 1.0f, MinTell = 0.5f, Recovery = 0f, BuffDuration = part.Effects.Max(e => e.Duration),
                        BuffDamageMultiplier = Buff(StatKind.Strength) * Buff(StatKind.Intelligence), BuffSpeedMultiplier = Buff(StatKind.Speed) }, part.Cooldown));
                }
            }
            gear.Skills = skills;
            return gear;
        }

        /// <summary>The skills of what a Guardian wears, as it uses them (<see cref="GearOf"/>).</summary>
        public static IReadOnlyList<GuardianSkillDef> HeldSkills(GuardianProfile guardian) => GearOf(guardian).Skills.Select(s => s.Skill).ToArray();

        static TraitPart Passive(TraitEffect effect) =>
            new TraitPart { Mode = TraitMode.Passive, Effects = new[] { effect } };

        /// <summary>The three prototype Guardians (GDD 6.4, Combat Spec 4.5). Def and Res are per Guardian, not per tier.</summary>
        public static readonly IReadOnlyList<GuardianProfile> Guardians = new[]
        {
            new GuardianProfile { Id = "alma_mater", Name = "Verdigris Scholar", Type = CreatureType.Undead, Nature = GuardianNature.Mage, Res = 400f, BodyRadius = 0.8f,
                SkillPace = 0.75f,  // the caster: a quarter less time between its skills
                Gimmick = GuardianGimmick.OwlWard,
                Landmark = "Scholar statue", LootPool = AlmaItems, Held = AlmaItems,
                StoryCard = "The sculptor hid a small owl, the bird of wisdom, in the folds of the scholar's robe. Students say " +
                    "the first of each class to find it will graduate at the top. The owl still peeks out now and then: " +
                    "watch the robe.",
                // Lore (GDD 6.7): a small owl hides in the folds of the statue's robe. When it peeks out, strike it.
                WeakPoints = new[]
                {
                    new WeakPoint { Id = "owl", Name = "Owl", FirstAppearance = 12f, Interval = 15f, Duration = 3f, DamageMultiplier = 2f },
                } },
            new GuardianProfile { Id = "columbia_lion", Name = "Bronze Lion", Type = CreatureType.Beast, Nature = GuardianNature.Metal, BodyRadius = 1.8f,
                SkillDamage = 1.25f,  // the heavy hitter: a quarter more damage from its skills and its own blow
                Gimmick = GuardianGimmick.Roar,
                Landmark = "Lion statue", LootPool = LionItems, Held = LionItems,
                StoryCard = "The lion has stood watch over the campus for more than a century. It keeps no secrets and plays no tricks: " +
                    "read its moves, step out of its reach, and strike when it tires." },
            new GuardianProfile { Id = "book_keeper", Name = "Book Keeper", Type = CreatureType.Construct, Nature = GuardianNature.Earth, BodyRadius = 1.8f,
                Gimmick = GuardianGimmick.SpreadingFire,
                Landmark = "Campus bookstore", LootPool = new[] { "columbia_blue_mortarboard", "columbia_blue_robe" },
                StoryCard = "The keeper has guarded these shelves longer than anyone remembers, and it fears for its books " +
                    "far more than for itself. Fire near the shelves would break its nerve.",
                // Lore (GDD 6.7): the keeper fears for its books. Burning a shelf behind it makes it flee in fear.
                LoreTargets = new[]
                {
                    Bookshelf("bookshelf_left", -8f, 14f),
                    Bookshelf("bookshelf_center", 0f, 16f),
                    Bookshelf("bookshelf_right", 8f, 14f),
                } },
            // The boss [DECIDED 2026-12-01 by the student]: the Origin Sage, the source of every artifact's power and
            // the one whose ring the hunter wears. Seven metres tall, in an arena twice as wide, with half again the
            // health of his tier; he plays by the Guardians' rules (the same skill pool, tiers and adaptive setup) and
            // has no lore mechanic. He also uses the skills his staff and sword give the player (Holy Arrow, Judgement),
            // and a win gives one of the two. Beating him is the ending of the course build.
            new GuardianProfile { Id = "origin_sage", Name = "The Origin Sage", Type = CreatureType.Elemental, Nature = GuardianNature.Mage, BodyRadius = 2.5f,
                Boss = true, ArenaRadius = 40f, HpMultiplier = 1.5f, Def = 40f, Res = 40f,
                // He holds his staff and his sword: he uses their skills, and a win gives one of them.
                Landmark = "Main Gate", Held = SageItems, LootPool = SageItems,
                StoryCard = "Every artifact draws on one source: the Sage who made the first of them, the ring on your hand. " +
                    "Three Guardians have yielded to it. Now its maker waits at the gate to see who wears it. He is vast and " +
                    "unhurried: keep moving, give his staff and his sword room, and strike while he recovers." },
        };

        /// <summary>
        /// The training fight's opponent [DECIDED 2026-12-03 by the student: a practice fight for a first-time player]:
        /// an echo of the Columbia Lion with a fraction of its health, nothing worn, no mechanic of its own and no
        /// reward. Not one of <see cref="Guardians"/>: it has no landmark, dungeon or record.
        /// </summary>
        public static readonly GuardianProfile TrainingGuardian = new GuardianProfile
        {
            Id = "training_echo", Name = "Lion's Echo", Type = CreatureType.Beast, Nature = GuardianNature.Metal, BodyRadius = 1.8f,
            HpMultiplier = 0.3f,
        };

        /// <summary>Experience for beating a Guardian [PROPOSED 2026-12-18]: the boss gives more.</summary>
        public static int XpFor(GuardianProfile guardian) => guardian.Boss ? 400 : 150;

        /// <summary>The training fight's setup: the lowest tier (the longest warnings) and two plain skills.</summary>
        public static GuardianSetup TrainingSetup => new GuardianSetup("T1", new[] { "slam", "cleave" }, "steady");

        /// <summary>The boss, fought once every other Guardian has been beaten.</summary>
        public static GuardianProfile Boss => Guardians.First(g => g.Boss);

        /// <summary>Fear from a burning bookshelf, in seconds. The panicked keeper is also open to crits.</summary>
        public const float BookshelfFearDuration = 6f;

        static LoreTarget Bookshelf(string id, float x, float y) => new LoreTarget
        {
            Id = id, Name = "Bookshelf", Position = new Vec2(x, y), Element = Element.Fire,
            Status = GuardianStatus.Fear, Duration = BookshelfFearDuration, GrantsOpening = true,
        };

        /// <summary>The Guardian a fight uses when none is given: the Columbia Lion, which hosts the comparison (GDD Q16).</summary>
        public static GuardianProfile Guardian => GuardianById("columbia_lion");

        public static IReadOnlyList<ArtifactDef> LootPool(string guardianId) =>
            GuardianById(guardianId).LootPool.Select(Artifact).ToArray();

        public static GuardianProfile GuardianById(string id) => Guardians.FirstOrDefault(g => g.Id == id)
            ?? throw new ArgumentException($"Unknown Guardian '{id}'.");

        public static TierDef Tier(string id) => Tiers.FirstOrDefault(t => t.Id == id);
        /// <summary>A skill by id: the setup skills, then the Guardians' own (the lion's roar and pounce).</summary>
        public static GuardianSkillDef Skill(string id) =>
            Skills.FirstOrDefault(s => s.Id == id) ?? Guardians.SelectMany(HeldSkills).FirstOrDefault(s => s.Id == id)
            ?? (id == LionRoar.Id ? LionRoar : id == LionPounce.Id ? LionPounce : null);
        /// <summary>An equippable item by id: an artifact or a general item.</summary>
        public static ArtifactDef Artifact(string id) => Artifacts.FirstOrDefault(a => a.Id == id)
            ?? GeneralItems.FirstOrDefault(a => a.Id == id)
            ?? throw new ArgumentException($"Unknown artifact '{id}'.");

        /// <summary>
        /// Starter gear [DECIDED 2026-11-30 by the student]: three Standard general items (GDD 6.6: 5 points each, no
        /// trait) that every account owns from the start, so nobody has to fight a Guardian bare-handed before the full
        /// game's tutorial exists to hand them out. They are owned, not worn: the player puts them on from the equipment
        /// page. They are not artifacts: no gear score, never in a loot pool. The sword and the tunic share a slot with
        /// an artifact (one or the other); nothing else fills the boots slot yet.
        /// </summary>
        public static readonly IReadOnlyList<ArtifactDef> GeneralItems = new[]
        {
            new ArtifactDef { Id = "hunters_dagger", Name = "Hunter's Dagger", Description = "A plain, reliable dagger. No trait.",
                Slot = ArtifactSlot.RightHand, General = GeneralGrade.Standard, Strength = 5f, Weapon = WeaponKind.Dagger },
            new ArtifactDef { Id = "hunters_vest", Name = "Hunter's Vest", Description = "Quilted canvas and leather. No trait.",
                Slot = ArtifactSlot.Armor, General = GeneralGrade.Standard, Hp = 50f },
            new ArtifactDef { Id = "hunters_boots", Name = "Hunter's Boots", Description = "Sturdy leather ankle boots. No trait.",
                Slot = ArtifactSlot.Boots, General = GeneralGrade.Standard, Def = 5f },
            // The basic staff [2026-12-06, the student: the staff is the one ranged weapon for now, and items for magic
            // regenerate mana]: 1 point of Intelligence and 2 MP a second (4 points); with less its bearer ran dry within a fight. Held like the artifact staffs.
            new ArtifactDef { Id = "hunters_staff", Name = "Hunter's Staff", Description = "A plain ash staff. Regenerates 2 MP a second. No trait.",
                Slot = ArtifactSlot.RightHand, General = GeneralGrade.Standard, Intelligence = 1f, MpRegen = 2f, Ranged = true, Weapon = WeaponKind.Staff },
            // The first item with a skill of its own [DECIDED 2026-12-06 by the student: Mana Bolt is not an ability
            // of hers but the skill of an item every new account is given, which the training presents as the first of
            // many items with powers to collect; its name, slot and stats are proposed]. A general item, so it does not
            // move the Guardian's tier.
            new ArtifactDef { Id = CharmId, Name = "Hunter's Charm",
                Description = "A charm of blue glass on a cord. Skill: Mana Bolt, a bolt of plain mana that follows the Guardian and always lands; weak, and soon ready again (3 s cooldown)",
                Slot = ArtifactSlot.Trinket, General = GeneralGrade.Standard, Mp = 50f,
                Trait = new[]
                {
                    new TraitPart { Mode = TraitMode.EquipmentSkill, Cooldown = PlayerRules.ManaBoltCooldown, SkillId = "mana_bolt", SkillName = "Mana Bolt", Effects = new[]
                    {
                        new TraitEffect { Kind = TraitEffectKind.ManaBolt },
                    } },
                } },
        };

        /// <summary>The Hunter's Charm: the item with Mana Bolt that every account is given.</summary>
        public const string CharmId = "hunters_charm";

        /// <summary>Ids the starter gear had for a few hours on 2026-11-30, before the student's designs; saves are renamed on load.</summary>
        public static readonly IReadOnlyDictionary<string, string> RenamedItemIds = new Dictionary<string, string>
        {
            { "training_sword", "hunters_dagger" }, { "padded_tunic", "hunters_vest" }, { "leather_boots", "hunters_boots" },
        };

        /// <summary>The beginner's items, all of them: what an account owns once it has been through both trainings.</summary>
        public static readonly IReadOnlyList<string> BeginnerItemIds = GeneralItems.Select(a => a.Id).ToArray();

        /// <summary>
        /// What a new account owns (not worn until the player equips it): the vest, the boots and the Charm. The two
        /// weapons are not among them [DECIDED 2026-12-06 by the student]: a training lends its weapon, and gives it
        /// as a gift to whoever finishes that training (<see cref="TrainingWeapon"/>).
        /// </summary>
        public static readonly IReadOnlyList<string> StarterItemIds = new[] { "hunters_vest", "hunters_boots", CharmId };

        /// <summary>The weapon a training lends, and gives when it is finished: the staff for the ranged one, the dagger for the blade's.</summary>
        public static string TrainingWeapon(bool ranged) => ranged ? "hunters_staff" : "hunters_dagger";

        /// <summary>These items plus the beginner's items for every slot they leave empty: a player who has earned and put on all of them.</summary>
        public static string[] WithStarterGear(params string[] artifactIds)
        {
            var worn = artifactIds.ToList();
            foreach (var id in BeginnerItemIds)
            {
                // It goes on if, worn with the rest, every slot still holds no more than it can.
                var with = worn.Append(id).Select(Artifact).ToList();
                var slots = SlotsOf(with);
                if (with.GroupBy(a => slots[a]).All(g => g.Count() <= PlayerBuild.SlotCapacity(g.Key))) worn.Add(id);
            }
            return worn.ToArray();
        }

        /// <summary>
        /// The slot each of these items is worn in when they are worn together [main and off hand, DECIDED 2026-12-01 by
        /// the student]. An item is in its own slot, except a second weapon: of the items whose slot is the right hand,
        /// the first in the list is her main weapon and stays there; one after it is her off-hand weapon, in the left
        /// hand, if its kind may be one (<see cref="ArtifactDef.CanOffHand"/>). So a single weapon is always in her
        /// right hand, and the order of the list says which of two is the main one.
        /// </summary>
        public static Dictionary<ArtifactDef, ArtifactSlot> SlotsOf(IEnumerable<ArtifactDef> items)
        {
            var main = false;
            var slots = new Dictionary<ArtifactDef, ArtifactSlot>();
            foreach (var a in items)
            {
                if (a.Slot != ArtifactSlot.RightHand) slots[a] = a.Slot;
                else if (!main) { slots[a] = ArtifactSlot.RightHand; main = true; }
                else slots[a] = a.CanOffHand ? ArtifactSlot.LeftHand : ArtifactSlot.RightHand;
            }
            return slots;
        }

        public static PlayerBuild Build(params string[] artifactIds) =>
            new PlayerBuild(Base, artifactIds.Select(Artifact));

        /// <summary>Her base stats at a level: health, mana, Strength and Intelligence grow with it (<see cref="Account.Leveling.StatScale"/>).</summary>
        public static BaseStats BaseAt(int level)
        {
            var scale = Account.Leveling.StatScale(level);
            var b = Base;
            return new BaseStats { Hp = b.Hp * scale, Mp = b.Mp * scale, Strength = b.Strength * scale, Intelligence = b.Intelligence * scale };
        }

        /// <summary>A build at a character level (<see cref="BaseAt"/>); level 1 is <see cref="Build"/>.</summary>
        public static PlayerBuild BuildAt(int level, params string[] artifactIds) =>
            new PlayerBuild(BaseAt(level), artifactIds.Select(Artifact));

        /// <summary>
        /// Starter test build: no items at all (Combat Spec 3.3), which is also what a new account wears until the player
        /// equips the starter gear (<see cref="StarterItemIds"/>).
        /// </summary>
        public static PlayerBuild StarterBuild => Build();

        /// <summary>Geared test build: one artifact from each landmark (Combat Spec 3.3, 5.3).</summary>
        public static PlayerBuild GearedBuild => Build("wreath_of_alma_mater", "columbia_lions_fang", "columbia_blue_robe");

        /// <summary>The scripted baseline for rule checks and the bot comparison (Combat Spec 4.4): three plain skills, whatever the Guardian.</summary>
        public static GuardianSetup DefaultSetup => new GuardianSetup("T3", new[] { "cleave", "slam", "charge" }, "steady");

        /// <summary>
        /// A Guardian's own scripted setup, used when the agent is not asked (the scripted mode): T3, Reactive, and
        /// the first three skills of its creature type's pool. The same for every challenger.
        /// </summary>
        public static GuardianSetup DefaultSetupFor(string guardianId) =>
            new GuardianSetup("T3", SpeciesPools[GuardianById(guardianId).Type].Take(3).ToArray(), "reactive");

        /// <summary>
        /// The setup used when the adaptive Guardian was asked for and the agent did not give a usable answer (no service,
        /// too late, a setup outside what is allowed). Since 2026-12-14 [DECIDED by the student, on the G2/G3 reviewer's
        /// point that the fallback should adapt to a weaker player, and after a new account lost to it at T2]: the tier of
        /// the challenger's gear score, as the engine gives it with the agent (<see cref="TierFor"/>: T1 up to 2, T2 up to
        /// 5, T3 from 6; one lower when eased), Reactive, and the first skills of the Guardian's own pool, as many as that
        /// tier brings (its creature type's four; at T3 the first of its nature's too). From 2026-12-06 until then it was
        /// T2 for every challenger. The scripted mode keeps <see cref="DefaultSetupFor"/>.
        /// </summary>
        public static GuardianSetup FallbackSetupFor(string guardianId, int gearScore, bool eased = false)
        {
            var tier = TierFor(gearScore, eased);
            return new GuardianSetup(tier, PoolFor(GuardianById(guardianId)).Take(SkillCountFor(tier)).Select(k => k.Id).ToArray(), "reactive");
        }

        /// <summary>The fewest and the most skills an adaptive setup has (up to T2, and from T3; see <see cref="SkillCountFor"/>).</summary>
        public const int MinSkills = 4;
        public const int MaxSkills = 5;

        // Open Guardian tuning (Combat Spec 4.6) [DECIDED 2026-11-30 by the student]: the engine sets how hard the fight
        // is from the challenger's gear score (the stat tier, how many skills, which strategies may be used), and the
        // agent chooses only what takes judgement: which skills from the pool, and the strategy among those allowed.

        /// <summary>
        /// The stat tier a challenger of this gear score fights: T1 up to 2, T2 up to 5, T3 from 6. When easing is
        /// unlocked (<see cref="IsEased"/>) it is the tier below, if there is one: easing is a single step.
        /// </summary>
        public static string TierFor(int gearScore, bool eased = false)
        {
            var index = gearScore <= 2 ? 0 : gearScore <= 5 ? 1 : 2;
            if (eased && index > 0) index--;
            return Tiers[index].Id;
        }

        /// <summary>How many skills the Guardian brings at a tier: 4 up to T2, 5 from T3 (of its pool of up to 10).</summary>
        public static int SkillCountFor(string tier) => tier == "T1" || tier == "T2" ? 4 : 5;

        /// <summary>
        /// The strategies allowed at a tier: Reactive or Aggressive at T1, and all three from T2 (Combo, which chains
        /// crowd control into a second skill, is kept from a new account) [2026-12-07; proposed with Steady's removal].
        /// </summary>
        public static IReadOnlyList<string> StrategiesFor(string tier) =>
            tier == "T1" ? new[] { "reactive", "aggressive" } : StrategyIds;

        /// <summary>
        /// What the agent may choose for this challenger against this Guardian (the Columbia Lion when none is given):
        /// the one tier the engine set, with its skill count and strategies, and the Guardian's own pool of skills.
        /// </summary>
        public static AllowedSetupSpace AllowedSpaceFor(int gearScore, bool eased = false, GuardianProfile guardian = null)
        {
            var tier = TierFor(gearScore, eased);
            var count = SkillCountFor(tier);
            return new AllowedSetupSpace(new[] { tier }, PoolFor(guardian ?? Guardian).Select(s => s.Id), StrategiesFor(tier), count, count);
        }

        /// <summary>Failed attempts before easing unlocks on a Guardian whose best reward is Heirloom or lower.</summary>
        public const int EasingThresholdUpToHeirloom = 10;
        /// <summary>Failed attempts before easing unlocks on a Guardian whose pool has a Treasure or Mythic.</summary>
        public const int EasingThresholdAboveHeirloom = 50;

        /// <summary>Failed attempts on this Guardian that unlock its single easing step (GDD 6.4).</summary>
        public static int EasingThreshold(string guardianId) =>
            // The boss eases early whatever he drops: the ending must stay within reach.
            GuardianById(guardianId).Boss || LootPool(guardianId).Select(a => a.Rarity).DefaultIfEmpty(Rarity.Relic).Max() <= Rarity.Heirloom
                ? EasingThresholdUpToHeirloom : EasingThresholdAboveHeirloom;

        public static bool IsEased(string guardianId, int failedAttempts) => failedAttempts >= EasingThreshold(guardianId);

        /// <summary>Gear score at which the Guardian greets the challenger as strong (the top tuning band).</summary>
        public const int StrongChallengerGearScore = 6;

        /// <summary>
        /// What the adaptive Guardian says at the start of a fight, so the player sees that it adapted (GDD 6.4):
        /// a strong challenger is greeted, and an unlocked easing step is announced. Null when there is nothing to say.
        /// </summary>
        public static string Announcement(int gearScore, bool eased)
        {
            if (gearScore >= StrongChallengerGearScore) return "At last, a worthy challenger. I will not hold back.";
            if (eased) return "You keep coming back... Very well, I will ease my guard.";
            return null;
        }

        /// <summary>
        /// What the player is told at the start of a fight about the setup the agent chose, so that its choice can be
        /// seen and named [DECIDED 2026-12-14 by the student, on a classmate's point at G2/G3 that an adapted Guardian
        /// could not be told from a scripted one; the wording is proposed]: how it means to fight (its strategy, in
        /// plain words) and the skills it brings. Text of the engine's, from its own names: the model writes none of it.
        /// </summary>
        public static string PlanLine(GuardianSetup setup)
        {
            var how = setup.StrategyId switch
            {
                "aggressive" => "It means to press you hard at close range",
                "combo" => "It means to pin you down, then strike",
                "reactive" => "It means to answer wherever you stand, near or far",
                _ => "It keeps to its own rotation",
            };
            return $"{how}. It brings {string.Join(", ", setup.SkillIds.Select(SkillName))}.";
        }

        /// <summary>A Guardian skill's name as shown: one of the pool's, or an artifact's skill it wears.</summary>
        static string SkillName(string id) => Skill(id)?.Name ?? id;

        /// <summary>Gated variant (stretch): T4–T5 for every gear score.</summary>
        public static AllowedSetupSpace GatedSpace() =>
            new AllowedSetupSpace(new[] { "T4", "T5" }, Skills.Select(s => s.Id), StrategyIds, MinSkills, MaxSkills);
    }
}
