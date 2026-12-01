using System.Collections.Generic;

namespace TheArtifacts.Core.Combat
{
    /// <summary>How a trait part is active (Combat Spec 5.4).</summary>
    public enum TraitMode
    {
        /// <summary>Always on; read when the rule it changes is applied.</summary>
        Passive,
        /// <summary>Cast with the slot's equipment-skill key (Combat Spec 3.2); costs no MP and ignores the GCD.</summary>
        EquipmentSkill,
        /// <summary>Fires when its trigger happens and its conditions hold.</summary>
        Triggered,
    }

    public enum TraitTrigger
    {
        None,
        /// <summary>The player used <see cref="TraitPart.Ability"/>.</summary>
        AbilityUsed,
        /// <summary>A Guardian hit landed on the player; amount is the damage taken.</summary>
        HitTaken,
        /// <summary>Guard blocked damage; amount is the damage blocked.</summary>
        DamageBlocked,
        /// <summary>A hit would bring the player to 0 HP. Checked before the damage lands.</summary>
        LethalDamage,
    }

    public enum TraitEffectKind
    {
        /// <summary>Passive: <see cref="TraitEffect.Ability"/>'s cooldown becomes Value seconds.</summary>
        SetCooldown,
        /// <summary>Passive: Guard lasts Value seconds.</summary>
        SetGuardDuration,
        /// <summary>Heal Value × max HP.</summary>
        HealPercentMaxHp,
        /// <summary><see cref="TraitEffect.Ability"/> comes off cooldown.</summary>
        ResetCooldown,
        /// <summary>Deal Value × the trigger amount to the Guardian.</summary>
        ReflectPercent,
        /// <summary>Apply <see cref="TraitEffect.Status"/> to the Guardian for Value seconds.</summary>
        ApplyStatus,
        /// <summary>Passive: multiply <see cref="TraitEffect.Stat"/> by Value, after flat bonuses. At most ×2 per artifact.</summary>
        MultiplyStat,
        /// <summary>Passive: damage dealt to a Guardian of <see cref="TraitEffect.Creature"/> × (1 + Value).</summary>
        DamageDealtVsType,
        /// <summary>Passive: damage taken from a Guardian of <see cref="TraitEffect.Creature"/> × (1 + Value); negative reduces.</summary>
        DamageTakenVsType,
        /// <summary>For Duration seconds, damage taken × (1 + Value); negative reduces.</summary>
        DamageTakenBuff,
        /// <summary>Passive: all damage taken × (1 + Value), from any Guardian; negative reduces.</summary>
        DamageTaken,
        /// <summary>Deal Value × Intelligence magic damage to the Guardian.</summary>
        DealDamage,
        /// <summary>
        /// For Duration seconds, <see cref="TraitEffect.Stat"/> × Value. Strength, Intelligence, Agility, Def, Res and
        /// Precision are multiplied as stats; Speed multiplies her run speed itself; HP and MP are not buffed.
        /// </summary>
        StatBuff,
        /// <summary>With <see cref="TraitTrigger.LethalDamage"/>: the player is left at 1 HP instead of dying.</summary>
        SurviveAtOneHp,
    }

    public enum StatKind { Hp, Mp, Strength, Intelligence, Agility, Def, Res, Precision, Speed }

    /// <summary>Guardian and field-monster families that conditional traits target. The full list is open.</summary>
    public enum CreatureType { Construct, Beast, Elemental, Undead }

    /// <summary>
    /// Statuses the player can put on a Guardian; a Guardian may be immune. Stun, Petrify and Fear interrupt its tell
    /// and leave it unable to act. Bind [DECIDED 2026-11-30 by the student] only holds it where it stands: it cannot
    /// walk or charge, but it still turns and uses its other skills.
    /// </summary>
    public enum GuardianStatus { Stun, Petrify, Fear, Bind }

    /// <summary>Per-Guardian identity, fixed for the Guardian and never part of the adaptive setup (Combat Spec 4.5).</summary>
    public sealed class GuardianProfile
    {
        public string Id;
        public string Name;
        public CreatureType Type;
        /// <summary>The real-world landmark whose visit unlocks this Guardian's dungeon.</summary>
        public string Landmark;
        /// <summary>
        /// The story card shown when the dungeon is unlocked and in the quest list (GDD 6.7 fairness): the place's
        /// lore, and the hint that makes its mechanic learnable without knowing the place.
        /// </summary>
        public string StoryCard;
        /// <summary>
        /// Body radius in metres (Combat Spec 4.8): distances to the Guardian (melee, spells, chase, auto-attacks) are
        /// measured to its body, not its centre, and its skill areas grow by this much, so a large Guardian is fought
        /// in front of its face instead of under it. The player cannot walk into it.
        /// </summary>
        public float BodyRadius;
        /// <summary>Reduce physical / magic damage taken as value / (value + 100), like the player's (Combat Spec 2).</summary>
        public float Def, Res;
        /// <summary>Artifact ids a win here can give (GDD 6.5, Combat Spec 5.3).</summary>
        public IReadOnlyList<string> LootPool = new string[0];
        public IReadOnlyCollection<GuardianStatus> Immunities = new GuardianStatus[0];
        /// <summary>Objects in the arena tied to the place's lore (GDD 6.7). Fixed for the Guardian, like immunities.</summary>
        public IReadOnlyList<LoreTarget> LoreTargets = new LoreTarget[0];
        /// <summary>Lore weak points on the Guardian's body (GDD 6.7), such as Alma Mater's hidden owl.</summary>
        public IReadOnlyList<WeakPoint> WeakPoints = new WeakPoint[0];
        /// <summary>The Guardian's own mechanic (Combat Spec 4.9) [DECIDED 2026-11-28 by the student].</summary>
        public GuardianGimmick Gimmick;
    }

    /// <summary>
    /// Each Guardian's own mechanic (Combat Spec 4.9) [DECIDED 2026-11-28 by the student, to make the adaptive fight
    /// challenging but learnable]: something to read and answer, not just more damage.
    /// </summary>
    public enum GuardianGimmick
    {
        None,
        /// <summary>Alma Mater: when the owl peeks out a ward rises (damage taken cut); striking the owl breaks it.</summary>
        OwlWard,
        /// <summary>Columbia Lion: a roar that slows whoever is near, then a great pounce around it.</summary>
        Roar,
        /// <summary>Book Keeper: fire left where the player stands, more and more of the floor burning.</summary>
        SpreadingFire,
    }

    /// <summary>
    /// A weak point on the Guardian that shows itself on a fixed schedule: first at <see cref="FirstAppearance"/>,
    /// then every <see cref="Interval"/> seconds, for <see cref="Duration"/> seconds each time. While it is out,
    /// player attacks aimed at it deal <see cref="DamageMultiplier"/> × damage. Aimed at it while hidden, they hit the body.
    /// </summary>
    public sealed class WeakPoint
    {
        public string Id;
        public string Name;
        public float FirstAppearance;
        public float Interval;
        public float Duration;
        public float DamageMultiplier;
    }

    /// <summary>
    /// An arena object that a spell of the right element can hit once per fight to put a status on the Guardian
    /// (the Book Keeper's bookshelves: fire causes fear). Other elements have no effect, so the player can learn by trying.
    /// </summary>
    public sealed class LoreTarget
    {
        public string Id;
        public string Name;
        public Vec2 Position;
        public Element Element;
        public GuardianStatus Status;
        public float Duration;
        /// <summary>While the status lasts, the Guardian is also open: player attacks gain the opening crit bonus.</summary>
        public bool GrantsOpening;
    }

    public sealed class TraitEffect
    {
        public TraitEffectKind Kind;
        public Ability Ability;
        public GuardianStatus Status;
        public StatKind Stat;
        public CreatureType Creature;
        public float Value;
        public float Duration;
    }

    /// <summary>
    /// One rule of an artifact's trait: a mode, an optional trigger with conditions, and effects.
    /// A trait is one or more parts (Stillstone: a passive longer Guard plus a triggered reflect).
    /// </summary>
    public sealed class TraitPart
    {
        public TraitMode Mode;
        public TraitTrigger Trigger;
        /// <summary>For <see cref="TraitTrigger.AbilityUsed"/>: which ability.</summary>
        public Ability Ability;
        /// <summary>Condition: only while the Guardian is in a recovery window.</summary>
        public bool RequiresGuardianRecovery;
        /// <summary>Condition: chance to fire, 0–1.</summary>
        public float Chance = 1f;
        /// <summary>Condition: fires at most once per fight.</summary>
        public bool OncePerFight;
        /// <summary>For <see cref="TraitMode.EquipmentSkill"/>: seconds before it can be cast again.</summary>
        public float Cooldown;
        public IReadOnlyList<TraitEffect> Effects = new TraitEffect[0];
    }
}
