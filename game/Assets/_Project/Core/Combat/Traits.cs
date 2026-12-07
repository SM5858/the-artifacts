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
        /// <summary>Deal Value × Intelligence magic damage to the Guardian, of <see cref="TraitEffect.Element"/>.</summary>
        DealDamage,
        /// <summary>Passive: damage dealt of <see cref="TraitEffect.Damage"/> type (physical or magic) × (1 + Value).</summary>
        DamageDealt,
        /// <summary>Passive: her physical damage is Holy (<see cref="Element.Holy"/>: doubled against the Undead).</summary>
        HolyStrikes,
        /// <summary>Uses <see cref="TraitEffect.Skill"/>, a skill the item gives whoever holds it (<see cref="WieldedSkill"/>).</summary>
        UseSkill,
        /// <summary>
        /// For Duration seconds, <see cref="TraitEffect.Stat"/> × Value. Strength, Intelligence, Agility, Def, Res and
        /// Precision are multiplied as stats; Speed multiplies her run speed itself; HP and MP are not buffed.
        /// </summary>
        StatBuff,
        /// <summary>Throws a Mana Bolt (PlayerRules.ManaBolt*): a bolt of plain mana that follows the Guardian and always lands.</summary>
        ManaBolt,
        /// <summary>With <see cref="TraitTrigger.LethalDamage"/>: the player is left at 1 HP instead of dying.</summary>
        SurviveAtOneHp,
    }

    public enum StatKind { Hp, Mp, Strength, Intelligence, Agility, Def, Res, Precision, Speed }

    /// <summary>Guardian and field-monster families that conditional traits target. The full list is open.</summary>
    public enum CreatureType { Construct, Beast, Elemental, Undead }

    /// <summary>
    /// What a Guardian's skill looks and sounds like [DECIDED 2026-12-01 by the student]: the creature type or the
    /// nature whose pool it comes from, or Artifact for a worn item's skill, which has a look of its own. A skill's
    /// shape gives the effect its form and this gives it colour, particles and sound, so no skill needs its own design.
    /// </summary>
    public enum SkillTheme { Beast, Undead, Construct, Elemental, Metal, Mage, Earth, Artifact }

    /// <summary>
    /// A Guardian's second tag beside its creature type [DECIDED 2026-12-01 by the student]: what it is made of or how
    /// it fights. Each creature type and each nature has a pool of four basic skills (PrototypeContent.SpeciesPools,
    /// NaturePools); a Guardian's skills are those two pools and the skills of the artifacts it wears. The list is open.
    /// </summary>
    public enum GuardianNature { None, Metal, Mage, Earth }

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
        /// <summary>Its second tag (<see cref="GuardianNature"/>): with <see cref="Type"/> it sets its basic skills.</summary>
        public GuardianNature Nature;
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
        /// <summary>
        /// The boss [DECIDED 2026-12-01 by the student]: not opened by a visit but by beating every other Guardian
        /// (<see cref="Account.Progress.OpenBoss"/>); it stays open once it is, and beating it ends the game's story
        /// (PlayerProfile.StoryCleared). It may have no loot pool.
        /// </summary>
        public bool Boss;
        /// <summary>The arena's radius in metres for this Guardian's fight; 0 uses <see cref="GuardianRules.ArenaRadius"/>.</summary>
        public float ArenaRadius;
        /// <summary>Its health is its tier's (Combat Spec 4.1) times this.</summary>
        public float HpMultiplier = 1f;
        /// <summary>
        /// What sets one Guardian's fight apart from another's at the same tier [DECIDED 2026-12-07 by the student, after
        /// fighting all three: the Book Keeper is the one of many areas to read, the Lion should hit harder and the
        /// Scholar cast faster; the numbers are proposed]. <see cref="SkillDamage"/> multiplies the damage of its skills
        /// and of its own blow; <see cref="SkillPace"/> multiplies its strategy's time from one skill to the next
        /// (under 1: skills come sooner). Tells are not touched: how long she has to read an attack stays the tier's.
        /// </summary>
        public float SkillDamage = 1f, SkillPace = 1f;
        /// <summary>
        /// The artifacts it wears [DECIDED 2026-12-01 by the student]: a Guardian is made stronger by artifacts exactly
        /// as the player is, and beating it gives one of them. Their flat stats, passives and skills are its own
        /// (PrototypeContent.GearOf): more health, Def, Res and speed, less damage taken, and their skills, used as the
        /// player uses them and on the items' own cooldowns. Those skills join its two basic pools as what the in-game
        /// agent chooses its setup from (PrototypeContent.PoolFor).
        /// The Book Keeper is the one exception: it wears nothing, and its loot is its own list.
        /// Whether the model shows them is a matter of art (the Sage's staff and sword are in his hands; the lion's
        /// fang and pelt are simply counted as worn).
        /// </summary>
        public IReadOnlyList<string> Held = new string[0];
        /// <summary>Strength and Intelligence of its own, before what it wears adds to them (0: all from the artifacts).</summary>
        public float Strength, Intelligence;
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
        /// <summary>For <see cref="TraitEffectKind.DamageDealt"/>: which damage it raises.</summary>
        public DamageType Damage;
        /// <summary>For <see cref="TraitEffectKind.DealDamage"/>.</summary>
        public Element Element;
        public float Value;
        public float Duration;
        /// <summary>For <see cref="TraitEffectKind.UseSkill"/>.</summary>
        public WieldedSkill Skill;
    }

    public enum WieldedKind
    {
        /// <summary>After the wind-up, a shot down a straight lane from the user, the way it was aimed when the skill was called.</summary>
        Shot,
        /// <summary>A number of strikes from above, one after another: each falls on the spot where the target stood when it was called.</summary>
        Rain,
    }

    /// <summary>
    /// A skill an item gives whoever holds it [DECIDED 2026-12-01 by the student]: the player who wears the item and a
    /// Guardian that holds it use the same skill, defined once here. Its damage is a coefficient of the user's own stat,
    /// and what the user holds (the item's passives) applies to it for both. It has a wind-up and can miss.
    /// The one difference is not the item's: a Guardian's use is shown on the floor as a tell, as all its skills are
    /// (and its tell follows its tier, Combat Spec 4.1), and its shot strikes its whole lane at once where the player's
    /// flies down it.
    /// </summary>
    public sealed class WieldedSkill
    {
        public string Id, Name;
        public WieldedKind Kind;
        public DamageType Damage;
        public Element Element;
        /// <summary>The user's stat its damage comes from: Strength or Intelligence.</summary>
        public StatKind Stat;
        /// <summary>Damage of one strike = this × the user's stat (× what the user's items add to that kind of damage).</summary>
        public float Coefficient;
        /// <summary>Seconds from the call to the strike: a Shot's cast, each Rain strike's fall.</summary>
        public float Windup;
        /// <summary>Shot: the lane's length and width, metres, and how fast the player's shot flies down it.</summary>
        public float Range, Width, Speed;
        /// <summary>Rain: each strike's radius, how many strikes, and the seconds between their calls.</summary>
        public float Radius;
        public int Count = 1;
        public float Interval;
        /// <summary>A Guardian's recovery after it.</summary>
        public float Recovery;
        /// <summary>
        /// A strike that lands also holds its target in place for this long: the Guardian is bound (GuardianStatus.Bind:
        /// it cannot move but still uses skills that do not move it), the player rooted (she cannot move or leap).
        /// </summary>
        public float BindSeconds;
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
        /// <summary>For <see cref="TraitMode.EquipmentSkill"/>: seconds before it can be cast again (by a Guardian that holds the item too).</summary>
        public float Cooldown;
        /// <summary>For an equipment skill that is not a <see cref="WieldedSkill"/> (a buff): its id and name when a Guardian uses it.</summary>
        public string SkillId, SkillName;
        public IReadOnlyList<TraitEffect> Effects = new TraitEffect[0];
    }
}
