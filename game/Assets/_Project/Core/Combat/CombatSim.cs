using System;
using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Guardian;

namespace TheArtifacts.Core.Combat
{
    public enum Ability { None, DoubleStrike, Guard, Lunge, UltimateSlash, LightningBolt, FireBolt, Evade, ManaBolt, Meteor, FrostField, Repel }  // ManaBolt: no longer hers to cast (an item's skill since 2026-12-06); it names the bolt in flight

    /// <summary>
    /// The six artifact skill bar slots (Combat Spec 3.2); the four with a button are cast from 1, 2, 3, 4. The player chooses which
    /// equipped artifact's skill sits in each slot; artifact skills that do not fit cannot be used.
    /// </summary>
    public enum SkillBarSlot { None, Slot1, Slot2, Slot3, Slot4, Slot5, Slot6 }

    /// <summary>
    /// One tick of player input. Move is a direction on the floor; length above 1 is clamped.
    /// Target is a lore target id for a spell, or a weak point id for any attack (GDD 6.7); null means the Guardian.
    /// </summary>
    public readonly struct PlayerInput
    {
        public readonly Vec2 Move;
        public readonly Ability Ability;
        public readonly SkillBarSlot ArtifactSkill;
        public readonly string Target;
        /// <summary>Turns auto-attack on or off (key A).</summary>
        public readonly bool ToggleAutoAttack;
        /// <summary>Where a spell is aimed on the floor (the mouse); null aims at the lore target, else the Guardian.</summary>
        public readonly Vec2? Aim;

        public PlayerInput(Vec2 move, Ability ability = Ability.None, SkillBarSlot artifactSkill = SkillBarSlot.None,
            string target = null, bool toggleAutoAttack = false, Vec2? aim = null)
        {
            Move = move;
            Ability = ability;
            ArtifactSkill = artifactSkill;
            Target = target;
            ToggleAutoAttack = toggleAutoAttack;
            Aim = aim;
        }

        public PlayerInput WithToggleAutoAttack() => new PlayerInput(Move, Ability, ArtifactSkill, Target, true, Aim);

        public static readonly PlayerInput None = new PlayerInput(Vec2.Zero);
    }

    public enum GuardianPhase
    {
        /// <summary>Chasing and auto-attacking.</summary>
        Idle,
        /// <summary>Telegraph shown; the player can react.</summary>
        Tell,
        /// <summary>Opening after a skill; player attacks gain crit chance (Combat Spec 2).</summary>
        Recovery,
        /// <summary>Combo: short pause before the second skill's tell.</summary>
        ComboGap,
        /// <summary>Under a player-applied status (stun, petrify, fear): no skills, chase, or auto-attacks.</summary>
        Incapacitated,
    }

    public enum CombatOutcome { Ongoing, Win, Loss }

    /// <summary>What the training fight's lessons control (<see cref="CombatSim.Training"/>).</summary>
    public sealed class TrainingRules
    {
        /// <summary>While set, a Guardian with nothing in hand stands still: no chase, no skill of its own choosing.</summary>
        public bool GuardianHolds;
        /// <summary>Damage does not take the Guardian, or the player, below this much health (0: it can fall).</summary>
        public float GuardianHpFloor, PlayerHpFloor;
        /// <summary>Seconds added to the Guardian's recovery after each skill: a longer opening to learn Ultimate Slash in.</summary>
        public float LongerRecovery;
        /// <summary>While held (<see cref="GuardianHolds"/>), it still walks after her: no skill and no blow. For the lessons fought from afar.</summary>
        public bool GuardianWalks;
        /// <summary>Mana she gets back each second on top of her own, so a lesson on spells is not spent waiting.</summary>
        public float ExtraMpRegen;
        /// <summary>Her skills' cooldowns are this share of their length (1: as in a fight), so a missed spell can soon be tried again.</summary>
        public float CooldownScale = 1f;
    }

    public enum CombatEventType
    {
        AbilityUsed,
        AbilityRejected,
        PlayerDamaged,
        PlayerHealed,
        GuardianDamaged,
        TellStarted,
        TelegraphPlaced,
        SkillHit,
        SkillMissed,
        BuffStarted,
        RecoveryStarted,
        Win,
        Loss,
        StatusApplied,
        StatusResisted,
        TellInterrupted,
        /// <summary>A player hit was critical; Id is its source, Amount the damage after armor.</summary>
        CriticalHit,
        /// <summary>A trait left the player at 1 HP instead of dying; Id is the artifact.</summary>
        SurvivedLethal,
        /// <summary>A spell of the right element hit a lore target; Id is the target. Its status follows.</summary>
        LoreTriggered,
        /// <summary>A spell of another element hit a lore target and did nothing; Id is "target:ability".</summary>
        LoreNoEffect,
        /// <summary>A meteor of the player's struck the ground (whether or not it hit); Amount is its radius.</summary>
        MeteorLanded,
        /// <summary>A Guardian skill threw the player back; Id is the skill, Amount the distance.</summary>
        PlayerKnockedBack,
        /// <summary>A Guardian skill put crowd control on the player; Id is the status (Slow, Root), Amount its duration.</summary>
        PlayerStatusApplied,
        /// <summary>A Guardian hit passed through the player during Evade; Id is its source.</summary>
        Evaded,
        /// <summary>A spell hit nothing (a fireball flew past, a lightning strike landed on empty floor); Id is the spell.</summary>
        SpellMissed,
        /// <summary>A player attack struck an exposed weak point; Id is the weak point, Amount the damage dealt.</summary>
        WeakPointHit,
        /// <summary>The player dashes in for a melee attack; Id is the ability ("auto" for an auto-attack swing).</summary>
        DashStarted,
        /// <summary>A hit staggered the Guardian; Id is the hit's source, Amount the stagger in seconds.</summary>
        GuardianStaggered,
        /// <summary>The Guardian fell to half HP and is enraged (phase two, Combat Spec 4.10).</summary>
        Enraged,
        /// <summary>The arena's edge began to close (Combat Spec 4.11).</summary>
        RiftClosing,
        /// <summary>Alma Mater's ward rose (Id "ward") or broke (Id "ward_broken"), Combat Spec 4.9.</summary>
        Ward,
        /// <summary>A fire patch was laid (Id its index, Amount the seconds before it burns).</summary>
        FireLaid,
        /// <summary>A structure in the arena was struck; Id its index, Amount the damage.</summary>
        ObstacleDamaged,
        /// <summary>A structure in the arena broke; Id its index.</summary>
        ObstacleBroken,
    }

    /// <summary>A piece of a building inside the arena (Combat Spec 4.12): it blocks the way and Fire Bolts until it breaks.</summary>
    public sealed class ArenaObstacle
    {
        public int Index { get; internal set; }
        public Vec2 Min { get; internal set; }
        public Vec2 Max { get; internal set; }
        public float Hp { get; internal set; }
        public bool IsBroken => Hp <= 0f;
    }

    /// <summary>The Book Keeper's fire on the floor (Combat Spec 4.9): it burns from <see cref="BurnsFrom"/> to the end.</summary>
    public sealed class FirePatch
    {
        public Vec2 Position { get; internal set; }
        public float Radius { get; internal set; }
        public float BurnsFrom { get; internal set; }
    }

    /// <summary>Feedback for the UI and the per-attempt trace.</summary>
    public readonly struct CombatEvent
    {
        public readonly float Time;
        public readonly CombatEventType Type;
        public readonly string Id;
        public readonly float Amount;

        public CombatEvent(float time, CombatEventType type, string id, float amount)
        {
            Time = time;
            Type = type;
            Id = id;
            Amount = amount;
        }

        public override string ToString() => $"{Time,7:0.00}s {Type} {Id} {Amount:0.#}";
    }

    /// <summary>
    /// A bolt in flight (Combat Spec 3.2). A Fire Bolt moves in a straight line and hits the first thing in its path; a
    /// Mana Bolt turns after the Guardian and always reaches it.
    /// </summary>
    public sealed class SpellProjectile
    {
        public int Id { get; internal set; }
        /// <summary>FireBolt or ManaBolt.</summary>
        public Ability Kind { get; internal set; } = Ability.FireBolt;
        public Vec2 Position { get; internal set; }
        public Vec2 Direction { get; internal set; }
        internal float Travelled;
        internal WeakPoint Aim;
        /// <summary>A held item's shot (<see cref="WieldedSkill"/>, such as Holy Arrow), with the item it came from; null for a spell.</summary>
        public WieldedSkill Skill { get; internal set; }
        public string Source { get; internal set; }
        /// <summary>A lore target it was aimed at: it flies to that target and passes the Guardian.</summary>
        internal LoreTarget LoreAim;
    }

    /// <summary>A telegraphed area waiting to hit. The area is fixed when it is placed.</summary>
    public sealed class Telegraph
    {
        public GuardianSkillDef Skill { get; }
        public Area Area { get; }
        public float HitTime { get; }
        /// <summary>This telegraph's tell after tier scaling (Combat Spec 4.1).</summary>
        public float Tell { get; }

        public Telegraph(GuardianSkillDef skill, Area area, float hitTime, float tell)
        {
            Skill = skill;
            Area = area;
            HitTime = hitTime;
            Tell = tell;
        }
    }

    /// <summary>
    /// One real-time fight: one player versus one Guardian. Engine-free and deterministic for a given
    /// seed and input sequence. The Guardian's setup is fixed for the whole fight and no model is called.
    /// </summary>
    public sealed class CombatSim
    {
        // ---- Public state (read by the UI and tests) ----
        public float Time { get; private set; }
        public CombatOutcome Outcome { get; private set; } = CombatOutcome.Ongoing;

        public PlayerBuild Build { get; }
        public Vec2 PlayerPosition { get; private set; }
        public float PlayerHp { get; private set; }
        public float PlayerMaxHp => Build.MaxHp;
        /// <summary>Her stats now: the build's, times any timed buff (a trait's StatBuff, such as the Pelt's Beast Form).</summary>
        public float PlayerStrength => Stat(StatKind.Strength);
        public float PlayerIntelligence => Stat(StatKind.Intelligence);
        public float PlayerRunSpeed => Build.RunSpeed * StatMultiplier(StatKind.Speed);
        /// <summary>Seconds of timed stat buff left (the longest), 0 with none.</summary>
        public float StatBuffRemaining => _statBuffs.Count == 0 ? 0f : Math.Max(0f, _statBuffs.Max(b => b.End) - Time);
        float StatMultiplier(StatKind stat) => _statBuffs.Where(b => b.Stat == stat).Aggregate(1f, (m, b) => m * b.Multiplier);
        float Stat(StatKind stat) => Build[stat] * (stat == StatKind.Speed ? 1f : StatMultiplier(stat));
        float CooldownReduction => PlayerRules.Rating(Stat(StatKind.Agility));
        public float PlayerMp { get; private set; }
        public float PlayerMaxMp => Build.MaxMp;
        /// <summary>MP she regenerates a second now: her own and her items', and half as much again with Meditation.</summary>
        public float MpRegen => Build.MpRegen * (Build.PassiveSkill == PassiveSkill.Meditation ? PlayerRules.MeditationRegen : 1f);
        public float GcdRemaining { get; private set; }
        public float GuardRemaining { get; private set; }
        /// <summary>Crowd control on the player (Guardian Frost Wave, Binding Glyph): seconds left of each.</summary>
        public float SlowRemaining { get; private set; }
        public float RootRemaining { get; private set; }
        public bool IsRooted => RootRemaining > 0f;
        /// <summary>Thrown back by a Guardian hit, then getting up: she cannot move or act until this runs out.</summary>
        public float KnockdownRemaining { get; private set; }
        public bool IsKnockedDown => KnockdownRemaining > 0f;
        public bool IsEvading => _evadeLeft > 0f;
        /// <summary>Ultimate Slash is under way (blows still to land): she blinks around the Guardian, untouchable.</summary>
        public bool IsUltimateActive => _strikes.Any(s => s.Ability == Ability.UltimateSlash);
        /// <summary>Guardian hits pass through her (Evade, Ultimate Slash).</summary>
        public bool IsUntouchable => IsEvading || IsUltimateActive;
        /// <summary>Fire Bolts in flight.</summary>
        public IReadOnlyList<SpellProjectile> Projectiles => _projectiles;
        /// <summary>The last Lightning Bolt strike's centre and time (the PC client draws it).</summary>
        public Vec2 LastLightningPoint { get; private set; }
        public float LastLightningTime { get; private set; } = float.NegativeInfinity;
        /// <summary>Auto-attack swings while this is on and the Guardian is in melee range. Off at the start.</summary>
        public bool AutoAttacking { get; private set; }
        /// <summary>Artifact ids in skill bar slots 1–6 (null for an empty slot).</summary>
        public IReadOnlyList<string> ArtifactSkillBar => _skillBar;

        public GuardianSetup Setup { get; }
        public TierDef Tier { get; }
        public Vec2 GuardianPosition { get; private set; }
        public Vec2 GuardianFacing { get; private set; }
        public float GuardianHp { get; private set; }
        public float GuardianMaxHp => Tier.MaxHp * Guardian.HpMultiplier + Gear.Hp;
        /// <summary>What the Guardian has from the artifacts it wears (PrototypeContent.GearOf).</summary>
        public PrototypeContent.GuardianGear Gear { get; }
        /// <summary>Its move speed now: the artifacts' Speed, and a speed buff (Beast Form) while it lasts.</summary>
        public float GuardianMoveSpeed => GuardianRules.MoveSpeed * (1f + Gear.Speed / 100f) * (Time < _speedBuffEnd ? _speedBuff : 1f)
            * (GuardianOnFrost ? PlayerRules.FrostFieldSlow : 1f);
        float _speedBuffEnd = float.NegativeInfinity, _speedBuff = 1f;
        /// <summary>The arena's radius at the start of this fight: the Guardian's own, or the usual one.</summary>
        public float ArenaRadius => Guardian.ArenaRadius > 0f ? Guardian.ArenaRadius : GuardianRules.ArenaRadius;
        public GuardianPhase Phase { get; private set; } = GuardianPhase.Idle;
        public GuardianSkillDef CurrentSkill { get; private set; }
        public bool IsFuryActive => Time < _furyEnd;
        public GuardianStatus? ActiveStatus { get; private set; }
        /// <summary>Seconds the Guardian is still bound in place (GuardianStatus.Bind): it cannot walk or charge.</summary>
        public float BindRemaining => Math.Max(0f, _bindEnd - Time);
        public bool IsGuardianBound => Time < _bindEnd;
        float _bindEnd = float.NegativeInfinity;
        public GuardianProfile Guardian { get; }
        /// <summary>A hit has the Guardian reeling: it does not chase, auto-attack, or start a skill.</summary>
        public float StaggerRemaining { get; private set; }
        public bool IsStaggered => StaggerRemaining > 0f;
        /// <summary>The player is dashing in for a melee attack or leaping (movement input is ignored meanwhile).</summary>
        public bool IsDashing => _dash.HasValue;
        /// <summary>Through a Lunge leap, 0 at take-off to 1 on landing; -1 when not leaping.</summary>
        public float LeapProgress => _dash == Ability.Lunge ? Math.Min(1f, _dashTime / PlayerRules.LungeLeapTime) : -1f;
        /// <summary>The player is committed to an attack (dashing, leaping, or with a blow still to land): she cannot move.</summary>
        public bool IsCommitted => _dash.HasValue || _strikes.Count > 0;

        public IReadOnlyList<Telegraph> ActiveTelegraphs => _telegraphs;
        /// <summary>Pieces of buildings inside the arena (Combat Spec 4.12), broken or whole.</summary>
        public IReadOnlyList<ArenaObstacle> Obstacles => _obstacles;
        /// <summary>The Book Keeper's fire patches (Combat Spec 4.9).</summary>
        public IReadOnlyList<FirePatch> Fires => _fires;
        /// <summary>Phase two: at or below half HP (Combat Spec 4.10).</summary>
        public bool IsEnraged => Training == null && GuardianHp <= GuardianMaxHp * GuardianRules.EnrageAtHpShare;
        /// <summary>Alma Mater's ward is up: she takes less damage until the owl is struck (Combat Spec 4.9).</summary>
        public bool IsWarded { get; private set; }
        /// <summary>The arena's radius now: the full radius until the rift starts closing (Combat Spec 4.11).</summary>
        public float ArenaRadiusNow => Training != null || Time < GuardianRules.RiftCloseStart ? ArenaRadius
            : Math.Max(GuardianRules.RiftMinRadius, ArenaRadius - (Time - GuardianRules.RiftCloseStart) * GuardianRules.RiftCloseSpeed);
        public IReadOnlyList<CombatEvent> Events => _events;

        /// <summary>
        /// Set for the training fight only (null in every real fight): its lessons hold the Guardian still and keep
        /// both sides alive until the last one. In training the Guardian is never enraged and the rift does not close.
        /// </summary>
        public TrainingRules Training { get; set; }

        /// <summary>
        /// Training: the Guardian starts this skill now, if it is doing nothing else (held or not). Returns whether it did.
        /// </summary>
        public bool CastNow(string skillId)
        {
            var skill = PrototypeContent.Skill(skillId) ?? throw new ArgumentException($"Unknown skill '{skillId}'.");
            if (Training == null || Outcome != CombatOutcome.Ongoing || Phase != GuardianPhase.Idle || IsStaggered) return false;
            StartSkill(skill);
            return true;
        }

        // ---- Private state ----
        readonly Dictionary<Ability, float> _cooldowns = new Dictionary<Ability, float>
        {
            { Ability.DoubleStrike, 0f }, { Ability.Guard, 0f }, { Ability.Lunge, 0f }, { Ability.UltimateSlash, 0f }, { Ability.LightningBolt, 0f },
            { Ability.FireBolt, 0f }, { Ability.Evade, 0f }, { Ability.Meteor, 0f }, { Ability.FrostField, 0f }, { Ability.Repel, 0f },
        };
        float _slowFraction, _evadeLeft, _knockLeft, _knockSpeed;
        Vec2 _knockDir;
        Vec2 _evadeDir, _moveInput, _aimInput;
        bool _hasAim;
        int _nextProjectileId, _blinkCount;
        readonly List<SpellProjectile> _projectiles = new List<SpellProjectile>();
        float _playerAutoTimer;
        /// <summary>When a ranged weapon's auto-attack swing, already begun, will land; negative when none is in the air.</summary>
        float _autoHitAt = -1f;
        /// <summary>A time between blows, stretched for a ranged weapon (PlayerRules.RangedSwingSlow).</summary>
        float SwingTime(float seconds) => Build.IsRanged ? seconds * PlayerRules.RangedSwingSlow : seconds;
        readonly Dictionary<string, float> _equipmentCooldowns = new Dictionary<string, float>();
        readonly string[] _skillBar;
        readonly List<(float Multiplier, float End)> _damageTakenBuffs = new List<(float, float)>();
        readonly HashSet<TraitPart> _usedOncePerFight = new HashSet<TraitPart>();
        readonly List<(StatKind Stat, float Multiplier, float End)> _statBuffs = new List<(StatKind, float, float)>();
        readonly HashSet<string> _spentLore = new HashSet<string>();
        float _loreOpeningEnd = float.NegativeInfinity;
        /// <summary>This tick's aimed weak point, or null.</summary>
        WeakPoint _aimedWeakPoint;
        /// <summary>The melee attack the player is dashing in to make (<see cref="Ability.None"/> for an auto-attack swing).</summary>
        Ability? _dash;
        float _dashTime, _leapTravelled;
        /// <summary>Blows still to land: Double Strike's second hit, Ultimate Slash's blinks; each keeps its aim.</summary>
        readonly List<(float Time, Ability Ability, WeakPoint Aim)> _strikes = new List<(float, Ability, WeakPoint)>();

        readonly GuardianStrategy _strategy;
        readonly Random _rng;
        readonly Queue<GuardianSkillDef> _queued = new Queue<GuardianSkillDef>();
        readonly List<Telegraph> _telegraphs = new List<Telegraph>();
        readonly List<CombatEvent> _events = new List<CombatEvent>();
        float _nextSkillTime;
        float _phaseEnd;
        int _pulsesLeft;
        float _nextPulseTime;
        float _guardianAutoTimer;
        float _furyEnd = float.NegativeInfinity;
        float _furyMultiplier = 1f;
        readonly List<ArenaObstacle> _obstacles = new List<ArenaObstacle>();
        readonly List<FirePatch> _fires = new List<FirePatch>();
        bool _enragedAnnounced, _riftAnnounced, _owlWasOut;
        float _nextGimmick, _riftBurn, _fireBurn;
        readonly float _dealtVsType;
        /// <summary>The skills of the items this Guardian holds, in its own form (PrototypeContent.HeldSkills).</summary>
        IReadOnlyList<(GuardianSkillDef Skill, float Cooldown)> _heldSkills = new (GuardianSkillDef, float)[0];
        /// <summary>When each of them can be used again: the items' cooldowns hold for a Guardian too.</summary>
        readonly Dictionary<string, float> _heldReadyAt = new Dictionary<string, float>();
        readonly float _takenVsType;

        /// <param name="guardian">The Guardian's type and immunities; defaults to the prototype Guardian.</param>
        /// <summary>
        /// What every Guardian skill and blow is multiplied by: <see cref="GuardianRules.DamageScale"/> in every fight of the
        /// game. A rule test that is not about damage may set it to 1 so that she lives through a long script.
        /// </summary>
        public float GuardianDamageScale { get; set; } = GuardianRules.DamageScale;

        public CombatSim(PlayerBuild build, GuardianSetup setup, int seed, GuardianProfile guardian = null)
        {
            Guardian = guardian ?? PrototypeContent.Guardian;
            Build = build ?? throw new ArgumentNullException(nameof(build));
            Setup = setup ?? throw new ArgumentNullException(nameof(setup));
            Tier = PrototypeContent.Tier(setup.StatTier) ?? throw new ArgumentException($"Unknown tier '{setup.StatTier}'.");
            if (setup.SkillIds == null || setup.SkillIds.Count == 0)
                throw new ArgumentException("A setup needs at least one skill.");
            foreach (var id in setup.SkillIds)
                if (PrototypeContent.Skill(id) == null) throw new ArgumentException($"Unknown skill '{id}'.");

            _strategy = GuardianStrategy.Create(setup.StrategyId);
            _rng = new Random(seed);
            _dealtVsType = build.VersusType(TraitEffectKind.DamageDealtVsType, Guardian.Type);
            _takenVsType = build.VersusType(TraitEffectKind.DamageTakenVsType, Guardian.Type);

            PlayerHp = build.MaxHp;
            PlayerMp = build.MaxMp;
            Gear = PrototypeContent.GearOf(Guardian);
            GuardianHp = GuardianMaxHp;
            _heldSkills = Gear.Skills;
            GuardianPosition = Vec2.Zero;
            PlayerPosition = new Vec2(0f, -GuardianRules.StartDistance);
            GuardianFacing = new Vec2(0f, -1f);
            _nextSkillTime = SkillInterval;
            _skillBar = build.DefaultSkillBar.ToArray();
            _nextGimmick = Guardian.Gimmick == GuardianGimmick.Roar ? GuardianRules.FirstRoar
                : Guardian.Gimmick == GuardianGimmick.SpreadingFire ? GuardianRules.FirstFire : float.PositiveInfinity;
        }

        /// <summary>
        /// Puts pieces of buildings in the arena (Combat Spec 4.12), as rectangles in arena coordinates, before the fight
        /// starts. The player is moved round the Guardian, at the same distance, to the nearest clear spot if her start is
        /// inside one.
        /// </summary>
        public void SetObstacles(IEnumerable<(Vec2 Min, Vec2 Max)> rects)
        {
            if (Time > 0f) throw new InvalidOperationException("Structures are placed before the fight starts.");
            _obstacles.Clear();
            foreach (var (min, max) in rects)
                _obstacles.Add(new ArenaObstacle { Index = _obstacles.Count, Min = min, Max = max, Hp = GuardianRules.ObstacleHp });
            if (!InObstacle(PlayerPosition, GuardianRules.PlayerRadius)) return;
            for (var step = 1; step <= 36; step++)
                foreach (var sign in new[] { 1, -1 })
                {
                    var a = -Math.PI / 2 + sign * step * Math.PI / 36;
                    var p = new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * GuardianRules.StartDistance;
                    if (InObstacle(p, GuardianRules.PlayerRadius)) continue;
                    PlayerPosition = p;
                    return;
                }
        }

        bool InObstacle(Vec2 p, float radius)
        {
            foreach (var o in _obstacles)
                if (!o.IsBroken && p.X > o.Min.X - radius && p.X < o.Max.X + radius && p.Y > o.Min.Y - radius && p.Y < o.Max.Y + radius)
                    return true;
            return false;
        }

        /// <summary>Slides a body of this radius out of every whole structure it overlaps (the shortest way out).</summary>
        Vec2 PushOut(Vec2 p, float radius, Action<ArenaObstacle> touched = null)
        {
            for (var pass = 0; pass < 3; pass++)
            {
                var moved = false;
                foreach (var o in _obstacles)
                {
                    if (o.IsBroken) continue;
                    float x0 = o.Min.X - radius, x1 = o.Max.X + radius, y0 = o.Min.Y - radius, y1 = o.Max.Y + radius;
                    if (p.X <= x0 || p.X >= x1 || p.Y <= y0 || p.Y >= y1) continue;
                    touched?.Invoke(o);
                    if (o.IsBroken) continue;
                    float left = p.X - x0, right = x1 - p.X, down = p.Y - y0, up = y1 - p.Y;
                    var least = Math.Min(Math.Min(left, right), Math.Min(down, up));
                    p = least == left ? new Vec2(x0, p.Y) : least == right ? new Vec2(x1, p.Y) : least == down ? new Vec2(p.X, y0) : new Vec2(p.X, y1);
                    moved = true;
                }
                if (!moved) break;
            }
            return p;
        }

        void DamageObstacle(ArenaObstacle o, float amount)
        {
            if (o.IsBroken || amount <= 0f) return;
            o.Hp = Math.Max(0f, o.Hp - amount);
            Emit(CombatEventType.ObstacleDamaged, o.Index.ToString(), amount);
            if (o.IsBroken) Emit(CombatEventType.ObstacleBroken, o.Index.ToString(), 0f);
        }

        /// <summary>Where along the segment (0–1) it first enters a whole structure grown by <paramref name="radius"/>, or null.</summary>
        ArenaObstacle FirstObstacleOn(Vec2 a, Vec2 b, float radius, out float at)
        {
            at = float.PositiveInfinity;
            ArenaObstacle first = null;
            var d = b - a;
            foreach (var o in _obstacles)
            {
                if (o.IsBroken) continue;
                float t0 = 0f, t1 = 1f;
                if (!Slab(a.X, d.X, o.Min.X - radius, o.Max.X + radius, ref t0, ref t1)) continue;
                if (!Slab(a.Y, d.Y, o.Min.Y - radius, o.Max.Y + radius, ref t0, ref t1)) continue;
                if (t0 < at)
                {
                    at = t0;
                    first = o;
                }
            }
            return first;
        }

        static bool Slab(float start, float delta, float min, float max, ref float t0, ref float t1)
        {
            if (Math.Abs(delta) < 1e-8f) return start >= min && start <= max;
            float ta = (min - start) / delta, tb = (max - start) / delta;
            if (ta > tb) (ta, tb) = (tb, ta);
            t0 = Math.Max(t0, ta);
            t1 = Math.Min(t1, tb);
            return t0 <= t1;
        }

        /// <summary>From the player to the Guardian's body (its centre less <see cref="GuardianProfile.BodyRadius"/>).</summary>
        public float DistanceToGuardian => Math.Max(0f, Vec2.Distance(PlayerPosition, GuardianPosition) - Guardian.BodyRadius);
        public bool InMeleeRange => DistanceToGuardian <= PlayerRules.MeleeRange;
        /// <summary>A skill's tell at this fight's tier: base × tier multiplier, never below the skill's fair minimum.</summary>
        /// <summary>Seconds from one of its skills to the next: its strategy's, at this Guardian's pace (GuardianProfile.SkillPace).</summary>
        public float SkillInterval => _strategy.Interval * Guardian.SkillPace;
        public float TellFor(GuardianSkillDef skill) => Math.Max(skill.MinTell,
            skill.Tell * Tier.TellMultiplier * GuardianRules.TellSpeed * (IsEnraged ? GuardianRules.EnragedTellScale : 1f));

        /// <summary>
        /// An opening: the Guardian is recovering from a skill, or under a lore status that grants one
        /// (the Book Keeper's fear, GDD 6.7).
        /// </summary>
        public bool IsOpening =>
            Phase == GuardianPhase.Recovery || (Phase == GuardianPhase.Incapacitated && Time < _loreOpeningEnd);

        /// <summary>Crit chance right now: the Precision rating, plus the opening bonus during an opening.</summary>
        public float CritChance =>
            Math.Min(1f, PlayerRules.Rating(Stat(StatKind.Precision)) + (IsOpening || IsUltimateActive ? PlayerRules.OpeningCritBonus : 0f));

        /// <summary>This Guardian's lore target with the given id, or null.</summary>
        public LoreTarget FindLoreTarget(string id) => Guardian.LoreTargets.FirstOrDefault(t => t.Id == id);

        /// <summary>This Guardian's weak point with the given id, or null.</summary>
        public WeakPoint FindWeakPoint(string id) => Guardian.WeakPoints.FirstOrDefault(w => w.Id == id);

        /// <summary>Whether the weak point is out right now (its fixed schedule).</summary>
        public bool IsWeakPointExposed(string id)
        {
            var w = FindWeakPoint(id);
            if (w == null) return false;
            var t = Time - w.FirstAppearance;
            return t >= 0f && t % w.Interval < w.Duration;
        }

        /// <summary>A lore target works once per fight.</summary>
        public bool IsLoreSpent(string id) => _spentLore.Contains(id);

        public float CooldownRemaining(Ability ability) => _cooldowns.TryGetValue(ability, out var t) ? t : 0f;

        /// <summary>Advances the fight by <paramref name="dt"/> seconds with this tick's input.</summary>
        public void Step(float dt, PlayerInput input)
        {
            if (Outcome != CombatOutcome.Ongoing) return;
            if (dt <= 0f) throw new ArgumentOutOfRangeException(nameof(dt));

            Time += dt;
            TickPlayerTimers(dt);
            _aimedWeakPoint = input.Target != null ? FindWeakPoint(input.Target) : null;
            _moveInput = input.Move;
            _hasAim = input.Aim.HasValue;
            _aimInput = input.Aim ?? Vec2.Zero;
            if (IsKnockedDown) KnockStep(dt);
            else if (_dash.HasValue) Dash(dt);
            else if (IsEvading) EvadeStep(dt);
            else if (_strikes.Count == 0) MovePlayer(input.Move, dt);
            LandStrikes();
            UpdateWielded();
            UpdateMeteors();
            UpdateProjectiles(dt);
            UpdateArena(dt);
            if (CheckEnd()) return;
            if (input.ToggleAutoAttack)
            {
                AutoAttacking = !AutoAttacking;
                Emit(CombatEventType.AbilityUsed, AutoAttacking ? "auto_attack_on" : "auto_attack_off", 0f);
            }
            if (input.Ability != Ability.None) TryUse(input.Ability, input.Target);
            if (input.ArtifactSkill != SkillBarSlot.None && !IsKnockedDown) TryUseArtifactSkill(input.ArtifactSkill);
            PlayerAutoAttack(standing: input.Move.LengthSquared < 1e-8f);
            if (CheckEnd()) return;

            UpdateGuardian(dt);
            CheckEnd();
        }

        // ---------------- Player ----------------

        void TickPlayerTimers(float dt)
        {
            foreach (var key in _cooldowns.Keys.ToArray())
                _cooldowns[key] = Math.Max(0f, _cooldowns[key] - dt);
            GcdRemaining = Math.Max(0f, GcdRemaining - dt);
            GuardRemaining = Math.Max(0f, GuardRemaining - dt);
            SlowRemaining = Math.Max(0f, SlowRemaining - dt);
            RootRemaining = Math.Max(0f, RootRemaining - dt);
            _playerAutoTimer = Math.Max(0f, _playerAutoTimer - dt);
            PlayerMp = Math.Min(Build.MaxMp, PlayerMp + (MpRegen + (Training?.ExtraMpRegen ?? 0f)) * dt);
            foreach (var key in _equipmentCooldowns.Keys.ToArray())
                _equipmentCooldowns[key] = Math.Max(0f, _equipmentCooldowns[key] - dt);
            _damageTakenBuffs.RemoveAll(b => b.End <= Time);
            _statBuffs.RemoveAll(b => b.End <= Time);
        }

        // ---------------- Equipment skills (Combat Spec 3.2, 5.4) ----------------

        static TraitPart EquipmentSkill(ArtifactDef artifact) =>
            artifact?.Trait.FirstOrDefault(p => p.Mode == TraitMode.EquipmentSkill);

        /// <summary>The equipped artifact whose skill sits in this bar slot, or null.</summary>
        public ArtifactDef ArtifactAt(SkillBarSlot slot)
        {
            var i = (int)slot - 1;
            if (i < 0 || i >= _skillBar.Length || _skillBar[i] == null) return null;
            return Build.Artifacts.FirstOrDefault(a => a.Id == _skillBar[i]);
        }

        /// <summary>
        /// Rearranges the skill bar (the player's choice, Combat Spec 3.2): up to six ids, null for an empty slot.
        /// Each id must be an equipped artifact with an equipment skill, at most once. Cooldowns follow the artifact.
        /// </summary>
        public void SetArtifactSkillBar(IReadOnlyList<string> ids)
        {
            if (ids == null) throw new ArgumentNullException(nameof(ids));
            if (ids.Count > PlayerRules.SkillBarSize) throw new ArgumentException($"At most {PlayerRules.SkillBarSize} slots.");
            var placed = ids.Where(id => id != null).ToArray();
            if (placed.Distinct().Count() != placed.Length) throw new ArgumentException("An artifact can sit in only one slot.");
            foreach (var id in placed)
                if (EquipmentSkill(Build.Artifacts.FirstOrDefault(a => a.Id == id)) == null)
                    throw new ArgumentException($"'{id}' is not an equipped artifact with an equipment skill.");
            for (var i = 0; i < _skillBar.Length; i++) _skillBar[i] = i < ids.Count ? ids[i] : null;
        }

        /// <summary>Swaps two skill bar slots.</summary>
        public void SwapArtifactSkills(SkillBarSlot a, SkillBarSlot b)
        {
            int i = (int)a - 1, j = (int)b - 1;
            if (i < 0 || j < 0 || i >= _skillBar.Length || j >= _skillBar.Length) return;
            (_skillBar[i], _skillBar[j]) = (_skillBar[j], _skillBar[i]);
        }

        public float ArtifactSkillCooldownRemaining(SkillBarSlot slot)
        {
            var artifact = ArtifactAt(slot);
            return artifact != null && _equipmentCooldowns.TryGetValue(artifact.Id, out var t) ? t : 0f;
        }

        /// <summary>Why this slot's artifact skill cannot be cast now ("none" if the slot is empty), or null.</summary>
        public string ArtifactSkillBlockReason(SkillBarSlot slot)
        {
            if (EquipmentSkill(ArtifactAt(slot)) == null) return "none";
            if (ArtifactSkillCooldownRemaining(slot) > 0f) return "cooldown";
            return null;
        }

        /// <summary>Artifact skills cost no MP and neither need nor trigger the GCD.</summary>
        void TryUseArtifactSkill(SkillBarSlot slot)
        {
            var reason = ArtifactSkillBlockReason(slot);
            if (reason != null)
            {
                Emit(CombatEventType.AbilityRejected, $"{slot}:{reason}", 0f);
                return;
            }

            var artifact = ArtifactAt(slot);
            var part = EquipmentSkill(artifact);
            foreach (var effect in part.Effects) ApplyTraitEffect(artifact, effect, 0f);
            _equipmentCooldowns[artifact.Id] = part.Cooldown * (1f - CooldownReduction);
            Emit(CombatEventType.AbilityUsed, artifact.Id, 0f);
        }

        void MovePlayer(Vec2 move, float dt)
        {
            if (move.LengthSquared < 1e-8f || IsRooted) return;
            var dir = move.LengthSquared > 1f ? move.Normalized() : move;
            var slow = SlowRemaining > 0f ? 1f - _slowFraction : 1f;
            PlayerPosition = KeepOutOfBody(ClampToArena(PlayerPosition + dir * (PlayerRunSpeed * slow * dt)));
        }

        /// <summary>Evade: a straight dash, ignoring movement input, that slides around the Guardian's body.</summary>
        void EvadeStep(float dt)
        {
            var step = Math.Min(dt, _evadeLeft);
            _evadeLeft -= step;
            PlayerPosition = KeepOutOfBody(ClampToArena(PlayerPosition + _evadeDir * (PlayerRules.EvadeDistance / PlayerRules.EvadeTime * step)));
        }

        /// <summary>Flying back from a hit (sliding round the Guardian's body and stopping at the arena edge), then getting up.</summary>
        void KnockStep(float dt)
        {
            if (_knockLeft > 0f)
            {
                var step = Math.Min(dt, _knockLeft);
                _knockLeft -= step;
                PlayerPosition = KeepOutOfBody(ClampToArena(PlayerPosition + _knockDir * (_knockSpeed * step)));
            }
            KnockdownRemaining = Math.Max(0f, KnockdownRemaining - dt);
        }

        /// <summary>A Guardian hit throws her straight away from the Guardian (along the line for Charge).</summary>
        void KnockBack(GuardianSkillDef skill, Area area)
        {
            if (skill.Knockback <= 0f) return;
            var dir = area is LineArea line ? line.End - GuardianPosition : PlayerPosition - GuardianPosition;
            if (dir.LengthSquared < 1e-8f) dir = GuardianFacing;
            _knockDir = dir.Normalized();
            _knockSpeed = skill.Knockback / GuardianRules.KnockbackTime;
            _knockLeft = GuardianRules.KnockbackTime;
            KnockdownRemaining = GuardianRules.KnockbackTime + GuardianRules.KnockdownRecovery;
            // A hit cancels what she was doing: a dash-in, a leap, a blow still to land.
            _dash = null;
            _strikes.Clear();
            Emit(CombatEventType.PlayerKnockedBack, skill.Id, skill.Knockback);
        }

        void StartEvade()
        {
            var dir = _moveInput.LengthSquared > 1e-8f ? _moveInput : PlayerPosition - GuardianPosition;
            _evadeDir = dir.LengthSquared > 1e-8f ? dir.Normalized() : -GuardianFacing;
            _evadeLeft = PlayerRules.EvadeTime;
            SlowRemaining = RootRemaining = 0f;  // it breaks free of crowd control
            _cooldowns[Ability.Evade] = Cooldown(Ability.Evade, PlayerRules.EvadeCooldown);
            Emit(CombatEventType.AbilityUsed, Ability.Evade.ToString(), 0f);
            FireTraits(TraitTrigger.AbilityUsed, Ability.Evade, 0f, Phase == GuardianPhase.Recovery);
        }

        /// <summary>Puts a slow or a root from a Guardian skill on the player (a longer one replaces a shorter).</summary>
        void ApplyPlayerStatus(GuardianSkillDef skill)
        {
            if (!skill.IsCrowdControl) return;
            if (skill.PlayerStatus == PlayerStatus.Slow)
            {
                SlowRemaining = Math.Max(SlowRemaining, skill.StatusDuration);
                _slowFraction = skill.SlowFraction;
            }
            else RootRemaining = Math.Max(RootRemaining, skill.StatusDuration);
            Emit(CombatEventType.PlayerStatusApplied, skill.PlayerStatus.ToString(), skill.StatusDuration);
        }

        /// <summary>The player slides around the Guardian's body instead of walking into it.</summary>
        Vec2 KeepOutOfBody(Vec2 p)
        {
            var r = Guardian.BodyRadius;
            var away = p - GuardianPosition;
            if (r <= 0f || away.LengthSquared >= r * r) return p;
            return away.LengthSquared > 1e-8f ? GuardianPosition + away.Normalized() * r : GuardianPosition - GuardianFacing * r;
        }

        static bool IsSpell(Ability ability) =>
            ability == Ability.LightningBolt || ability == Ability.FireBolt || ability == Ability.Meteor || ability == Ability.FrostField || ability == Ability.Repel;

        static (float ManaCost, float Range) SpellCost(Ability ability) => ability switch
        {
            Ability.FireBolt => (PlayerRules.FireBoltManaCost, PlayerRules.FireBoltRange),
            Ability.Meteor => (PlayerRules.MeteorManaCost, PlayerRules.MeteorRange),
            Ability.FrostField => (PlayerRules.FrostFieldManaCost, PlayerRules.FrostFieldRange),
            Ability.Repel => (PlayerRules.RepelManaCost, PlayerRules.RepelRadius),
            _ => (PlayerRules.LightningBoltManaCost, PlayerRules.LightningBoltRange),
        };

        /// <summary>
        /// Why an ability cannot be used right now, or null if it can. A spell may target a lore target by id
        /// ("target" if it is unknown or spent); other abilities always hit the Guardian.
        /// </summary>
        public string BlockReason(Ability ability, string target = null)
        {
            if (target != null && FindWeakPoint(target) != null) target = null;  // a weak point is on the Guardian
            if (ability == Ability.FrostField || ability == Ability.Repel) target = null;  // no element: never at a lore target
            if (CooldownRemaining(ability) > 0f) return "cooldown";
            if (IsKnockedDown) return "knocked down";
            if (ability == Ability.Evade) return IsCommitted || IsEvading ? "busy" : null;  // off the GCD
            if (GcdRemaining > 0f) return "gcd";
            // Short as the global cooldown is, a new skill waits for a dash or for blows still to land (Double Strike, Ultimate Slash).
            if (IsCommitted) return "busy";
            if (IsDashMelee(ability) && DistanceToGuardian > PlayerRules.DashInRange) return "range";
            if (IsRooted && (ability == Ability.Lunge || (IsDashMelee(ability) && !InMeleeRange))) return "rooted";
            if (ability == Ability.UltimateSlash)
            {
                if (DistanceToGuardian > PlayerRules.UltimateSlashRange) return "range";
                if (!IsOpening) return "opening";
            }
            if (IsSpell(ability))
            {
                var (manaCost, range) = SpellCost(ability);
                if (PlayerMp < manaCost) return "mana";
                if (target != null)
                {
                    var lore = FindLoreTarget(target);
                    if (lore == null || IsLoreSpent(target)) return "target";
                    if (Vec2.Distance(PlayerPosition, lore.Position) > range) return "range";
                }
                // Fire Bolt flies wherever it is aimed; Lightning Bolt aimed at the Guardian needs it within range.
                else if (ability == Ability.LightningBolt && DistanceToGuardian > PlayerRules.LightningBoltRadius) return "range";
                else if (ability == Ability.Repel)
                {
                    // Not spent on a Guardian it cannot move: one out of reach, one braced in a skill's tell, one bound.
                    if (DistanceToGuardian > PlayerRules.RepelRadius) return "range";
                    if (Phase == GuardianPhase.Tell) return "braced";
                    if (IsGuardianBound) return "bound";
                }
            }
            return null;
        }

        void TryUse(Ability ability, string target = null)
        {
            if (!IsSpell(ability) || ability == Ability.FrostField || ability == Ability.Repel || (target != null && FindWeakPoint(target) != null)) target = null;
            var reason = BlockReason(ability, target);
            if (reason != null)
            {
                Emit(CombatEventType.AbilityRejected, $"{ability}:{reason}", 0f);
                return;
            }

            if (ability == Ability.Evade)
            {
                StartEvade();
                return;
            }

            // Out of melee range but close enough: dash in and strike on arrival. The GCD starts now, so nothing else is used
            // on the way; the cooldown starts when the attack lands.
            if (IsDashMelee(ability) && !InMeleeRange)
            {
                StartDash(ability);
                GcdRemaining = PlayerRules.GlobalCooldown;
                return;
            }
            Perform(ability, target);
        }

        static bool IsDashMelee(Ability ability) => ability == Ability.DoubleStrike;

        void StartDash(Ability ability)
        {
            _dash = ability;
            _dashTime = _leapTravelled = 0f;
            if (ability != Ability.Lunge) Emit(CombatEventType.DashStarted, ability == Ability.None ? "auto" : ability.ToString(), 0f);
        }

        /// <summary>Runs the player at the Guardian; on arrival the attack lands, and a dash too long is called off.</summary>
        void Dash(float dt)
        {
            if (_dash == Ability.Lunge)
            {
                Leap(dt);
                return;
            }
            _dashTime += dt;
            var toGuardian = GuardianPosition - PlayerPosition;
            var gap = DistanceToGuardian - PlayerRules.DashStopDistance;
            if (gap > 0f && toGuardian.LengthSquared > 1e-8f)
                PlayerPosition = KeepOutOfBody(ClampToArena(PlayerPosition + toGuardian.Normalized() * Math.Min(gap, PlayerRules.DashSpeed * dt)));
            var ability = _dash.Value;
            if (DistanceToGuardian <= PlayerRules.DashStopDistance + 0.05f)
            {
                _dash = null;
                if (ability == Ability.None) _playerAutoTimer = 0f;  // the swing follows in PlayerAutoAttack this tick
                else Perform(ability, null);
            }
            else if (_dashTime >= PlayerRules.DashMaxTime)
            {
                _dash = null;
                Emit(CombatEventType.AbilityRejected, $"{(ability == Ability.None ? "auto" : ability.ToString())}:range", 0f);
            }
        }

        /// <summary>
        /// Lunge's leap: toward the Guardian's body (re-aimed each tick, as it may move) at a pace that lands on time, at
        /// most <see cref="PlayerRules.LungeDistance"/> in all; in place when she is already there. It strikes on landing.
        /// </summary>
        void Leap(float dt)
        {
            var left = Math.Max(dt, PlayerRules.LungeLeapTime - _dashTime);
            _dashTime += dt;
            var gap = Math.Min(DistanceToGuardian - PlayerRules.DashStopDistance, PlayerRules.LungeDistance - _leapTravelled);
            var toGuardian = GuardianPosition - PlayerPosition;
            if (gap > 0f && toGuardian.LengthSquared > 1e-8f)
            {
                var step = gap * Math.Min(1f, dt / left);
                PlayerPosition = KeepOutOfBody(ClampToArena(PlayerPosition + toGuardian.Normalized() * step));
                _leapTravelled += step;
            }
            if (_dashTime < PlayerRules.LungeLeapTime - 1e-4f) return;
            _dash = null;
            Land(Ability.Lunge, _aimedWeakPoint);
        }

        /// <summary>Lands the blows that are due.</summary>
        void LandStrikes()
        {
            // A staff's auto-attack swing coming down: it hits only if the Guardian is still in reach.
            if (_autoHitAt >= 0f && Time >= _autoHitAt - 1e-4f)
            {
                _autoHitAt = -1f;
                if (InMeleeRange && !IsKnockedDown)
                {
                    DamageGuardian(PlayerRules.AutoCoefficient * PlayerStrength, "auto", DamageType.Physical, canCrit: true,
                        stagger: PlayerRules.AutoStagger);
                    MeleeHitLanded();
                }
                else Emit(CombatEventType.AbilityRejected, "AutoAttack:range", 0f);
            }
            for (var i = 0; i < _strikes.Count;)
            {
                if (_strikes[i].Time > Time + 1e-4f) { i++; continue; }
                var (_, ability, aim) = _strikes[i];
                _strikes.RemoveAt(i);
                Land(ability, aim);
            }
        }

        /// <summary>A melee blow: it hits if the Guardian is in reach, keeping the aim it was made with; otherwise it whiffs.</summary>
        void Land(Ability ability, WeakPoint aim)
        {
            if (ability == Ability.UltimateSlash)
            {
                BlinkStrike(aim);
                return;
            }
            if (!InMeleeRange)
            {
                Emit(CombatEventType.AbilityRejected, $"{ability}:range", 0f);
                return;
            }
            var aimed = _aimedWeakPoint;
            _aimedWeakPoint = aim;
            switch (ability)
            {
                case Ability.DoubleStrike:
                    DamageGuardian(PlayerRules.DoubleStrikeCoefficient * PlayerStrength, "double_strike", DamageType.Physical, canCrit: true,
                        stagger: PlayerRules.DoubleStrikeStagger);
                    break;
                case Ability.Lunge:
                    DamageGuardian(PlayerRules.LungeCoefficient * PlayerStrength, "lunge", DamageType.Physical, canCrit: true,
                        stagger: PlayerRules.LungeStagger);
                    break;
            }
            _aimedWeakPoint = aimed;
            MeleeHitLanded();
        }

        /// <summary>
        /// A melee blow of hers has landed (an auto-attack, one of Double Strike's cuts, Lunge; Ultimate Slash's blows
        /// do not count): what her passive skill gives for it.
        /// </summary>
        void MeleeHitLanded()
        {
            if (Build.PassiveSkill == PassiveSkill.ManaVamp)
                PlayerMp = Math.Min(Build.MaxMp, PlayerMp + PlayerRules.ManaVampPerHit);
            else if (Build.PassiveSkill == PassiveSkill.Momentum)
            {
                foreach (var key in _cooldowns.Keys.ToArray())
                    if (!PlayerRules.IsUltimate(key)) _cooldowns[key] = Math.Max(0f, _cooldowns[key] - PlayerRules.MomentumSeconds);
                foreach (var key in _equipmentCooldowns.Keys.ToArray())
                    _equipmentCooldowns[key] = Math.Max(0f, _equipmentCooldowns[key] - PlayerRules.MomentumSeconds);
            }
        }

        void Perform(Ability ability, string target)
        {
            var inRecovery = Phase == GuardianPhase.Recovery;
            switch (ability)
            {
                case Ability.DoubleStrike:
                    // The first hit now, the second a moment later; she holds her ground between them. With a ranged
                    // weapon the first lands after its wind-up and the second follows more slowly.
                    if (Build.IsRanged) _strikes.Add((Time + PlayerRules.RangedWindup, ability, _aimedWeakPoint));
                    else Land(ability, _aimedWeakPoint);
                    _strikes.Add(((Build.IsRanged ? Time + PlayerRules.RangedWindup : Time) + SwingTime(PlayerRules.DoubleStrikeInterval), ability, _aimedWeakPoint));
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.DoubleStrikeCooldown);
                    break;

                case Ability.Guard:
                    GuardRemaining = Build.Passive(TraitEffectKind.SetGuardDuration)?.Value ?? PlayerRules.GuardDuration;
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.GuardCooldown);
                    break;

                case Ability.Lunge:
                    // Leaps up and toward the Guardian, cutting down as she lands (Leap).
                    StartDash(ability);
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.LungeCooldown);
                    break;

                case Ability.UltimateSlash:
                    // Twelve blinking strikes, the first at once.
                    _blinkCount = 0;
                    for (var i = 0; i < PlayerRules.UltimateSlashHits; i++)
                        _strikes.Add((Time + i * SwingTime(PlayerRules.UltimateSlashInterval), ability, _aimedWeakPoint));
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.UltimateSlashCooldown);
                    break;

                case Ability.LightningBolt:
                    PlayerMp -= PlayerRules.LightningBoltManaCost;
                    StrikeLightning(target != null ? FindLoreTarget(target) : null);
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.LightningBoltCooldown);
                    break;

                case Ability.FireBolt:
                    PlayerMp -= PlayerRules.FireBoltManaCost;
                    LaunchFireBolt(target != null ? FindLoreTarget(target) : null);
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.FireBoltCooldown);
                    break;

                case Ability.Meteor:
                {
                    // The marked spot: the aimed point (no farther than its range), else where the Guardian stands.
                    PlayerMp -= PlayerRules.MeteorManaCost;
                    var spot = target != null ? FindLoreTarget(target).Position : _hasAim ? _aimInput : GuardianPosition;
                    var reach = spot - PlayerPosition;
                    if (reach.Length > PlayerRules.MeteorRange) spot = PlayerPosition + reach.Normalized() * PlayerRules.MeteorRange;
                    _meteors.Add(new MeteorFall { Id = ++_nextMeteorId, Position = spot, Radius = PlayerRules.MeteorRadius, PlacedAt = Time, HitTime = Time + PlayerRules.MeteorDelay });
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.MeteorCooldown);
                    break;
                }

                case Ability.Repel:
                {
                    PlayerMp -= PlayerRules.RepelManaCost;
                    var away = GuardianPosition - PlayerPosition;
                    _pushDir = away.LengthSquared > 1e-8f ? away.Normalized() : -GuardianFacing;
                    _pushLeft = PlayerRules.RepelSeconds;
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.RepelCooldown);
                    break;
                }

                case Ability.FrostField:
                {
                    // The ground freezes at once at the aimed point (no farther than its range), else under the Guardian.
                    PlayerMp -= PlayerRules.FrostFieldManaCost;
                    var spot = _hasAim ? _aimInput : GuardianPosition;
                    var reach = spot - PlayerPosition;
                    if (reach.Length > PlayerRules.FrostFieldRange) spot = PlayerPosition + reach.Normalized() * PlayerRules.FrostFieldRange;
                    _frost.Add(new FrozenGround { Id = ++_nextMeteorId, Position = spot, Radius = PlayerRules.FrostFieldRadius, Until = Time + PlayerRules.FrostFieldSeconds });
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.FrostFieldCooldown);
                    break;
                }
            }

            GcdRemaining = PlayerRules.GlobalCooldown;
            Emit(CombatEventType.AbilityUsed, ability.ToString(), 0f);
            FireTraits(TraitTrigger.AbilityUsed, ability, 0f, inRecovery);
        }

        // ---------------- Meteor ----------------

        /// <summary>A meteor on its way down: where it will land, how wide, and when.</summary>
        public sealed class MeteorFall
        {
            public int Id { get; internal set; }
            public Vec2 Position { get; internal set; }
            public float Radius { get; internal set; }
            public float PlacedAt { get; internal set; }
            public float HitTime { get; internal set; }
        }

        /// <summary>Ground a meteor has struck, burning until <see cref="Until"/>.</summary>
        public sealed class BurningGround
        {
            public int Id { get; internal set; }
            public Vec2 Position { get; internal set; }
            public float Radius { get; internal set; }
            public float Until { get; internal set; }
            internal float NextTick;
        }

        /// <summary>Ground frozen by Frost Field until <see cref="Until"/>: the Guardian on it walks slowly.</summary>
        public sealed class FrozenGround
        {
            public int Id { get; internal set; }
            public Vec2 Position { get; internal set; }
            public float Radius { get; internal set; }
            public float Until { get; internal set; }
        }

        readonly List<FrozenGround> _frost = new List<FrozenGround>();
        public IReadOnlyList<FrozenGround> Frost => _frost;
        /// <summary>The Guardian stands on frozen ground and walks at PlayerRules.FrostFieldSlow of its speed.</summary>
        public bool GuardianOnFrost
        {
            get
            {
                foreach (var f in _frost) if (f.Until > Time && OnGround(f.Position, f.Radius)) return true;
                return false;
            }
        }

        readonly List<MeteorFall> _meteors = new List<MeteorFall>();
        readonly List<BurningGround> _burning = new List<BurningGround>();
        int _nextMeteorId;
        public IReadOnlyList<MeteorFall> Meteors => _meteors;
        public IReadOnlyList<BurningGround> Burning => _burning;

        /// <summary>Repel: the Guardian is sliding away from her for this long yet, and does nothing else meanwhile.</summary>
        float _pushLeft;
        Vec2 _pushDir;
        public bool GuardianPushed => _pushLeft > 0f;

        bool OnGround(Vec2 centre, float radius) => Vec2.Distance(GuardianPosition, centre) <= radius + Guardian.BodyRadius;

        void UpdateMeteors()
        {
            _frost.RemoveAll(f => f.Until <= Time);
            for (var i = 0; i < _meteors.Count;)
            {
                var m = _meteors[i];
                if (m.HitTime > Time + 1e-6f) { i++; continue; }
                _meteors.RemoveAt(i);
                Emit(CombatEventType.MeteorLanded, "meteor", m.Radius);
                foreach (var t in Guardian.LoreTargets)
                    if (!IsLoreSpent(t.Id) && t.Element == Element.Fire && Vec2.Distance(t.Position, m.Position) <= m.Radius)
                        HitLore(t, Element.Fire, Ability.Meteor);
                if (OnGround(m.Position, m.Radius))
                    DamageGuardian(PlayerRules.MeteorBaseDamage + PlayerRules.MeteorCoefficient * PlayerIntelligence, "meteor", DamageType.Magic,
                        stagger: PlayerRules.MeteorStagger, element: Element.Fire);
                else Emit(CombatEventType.SpellMissed, "meteor", 0f);
                _burning.Add(new BurningGround { Id = m.Id, Position = m.Position, Radius = m.Radius, Until = Time + PlayerRules.MeteorBurnSeconds, NextTick = Time + PlayerRules.MeteorBurnTick });
            }
            for (var i = _burning.Count - 1; i >= 0; i--)
            {
                var b = _burning[i];
                while (b.NextTick <= Time + 1e-6f && b.NextTick <= b.Until + 1e-6f)
                {
                    b.NextTick += PlayerRules.MeteorBurnTick;
                    if (OnGround(b.Position, b.Radius))
                        DamageGuardian(PlayerRules.MeteorBurnCoefficient * PlayerIntelligence, "meteor_burn", DamageType.Magic, element: Element.Fire);
                }
                if (b.Until <= Time) _burning.RemoveAt(i);
            }
        }

        /// <summary>Where a spell is aimed: the input's floor point, else the lore target, else the Guardian.</summary>
        Vec2 SpellAim(LoreTarget lore) => lore != null ? lore.Position : _hasAim ? _aimInput : GuardianPosition;

        /// <summary>Lightning Bolt: electricity bursts out from the player over a large circle, hitting all it covers at once.</summary>
        void StrikeLightning(LoreTarget lore)
        {
            var centre = PlayerPosition;
            LastLightningPoint = centre;
            LastLightningTime = Time;

            var hitSomething = false;
            foreach (var t in Guardian.LoreTargets)
            {
                if (IsLoreSpent(t.Id) || Vec2.Distance(t.Position, centre) > PlayerRules.LightningBoltRadius) continue;
                // A matching target is set off; a mismatched one reports no effect only when it was the one aimed at.
                if (t.Element == Element.Lightning || t == lore)
                {
                    HitLore(t, Element.Lightning, Ability.LightningBolt);
                    hitSomething = true;
                }
            }
            if (Vec2.Distance(centre, GuardianPosition) <= PlayerRules.LightningBoltRadius + Guardian.BodyRadius)
            {
                DamageGuardian(PlayerRules.LightningBoltBaseDamage + PlayerRules.LightningBoltCoefficient * PlayerIntelligence,
                    "lightning_bolt", DamageType.Magic, canCrit: true, stagger: PlayerRules.SpellStagger);
                hitSomething = true;
            }
            if (!hitSomething) Emit(CombatEventType.SpellMissed, "lightning_bolt", 0f);
        }

        void LaunchFireBolt(LoreTarget lore)
        {
            var dir = SpellAim(lore) - PlayerPosition;
            if (dir.LengthSquared < 1e-6f) dir = GuardianPosition - PlayerPosition;
            if (dir.LengthSquared < 1e-6f) dir = -GuardianFacing;
            _projectiles.Add(new SpellProjectile
            {
                Id = ++_nextProjectileId, Position = PlayerPosition, Direction = dir.Normalized(), Aim = _aimedWeakPoint, LoreAim = lore,
            });
        }

        /// <summary>A Mana Bolt's flight: it turns toward the Guardian every step and lands on its body; a structure in the way stops it.</summary>
        bool UpdateManaBolt(SpellProjectile p, float dt)
        {
            var damage = PlayerRules.ManaBoltBaseDamage + PlayerRules.ManaBoltCoefficient * PlayerIntelligence;
            var gap = GuardianPosition - p.Position;
            var reach = Math.Max(0f, gap.Length - Guardian.BodyRadius);
            if (gap.LengthSquared > 1e-6f) p.Direction = gap.Normalized();
            var step = Math.Min(PlayerRules.ManaBoltSpeed * dt, reach);
            var from = p.Position;
            var to = from + p.Direction * step;
            p.Travelled += step;
            var wall = FirstObstacleOn(from, to, PlayerRules.ManaBoltRadius, out var wallAt);
            if (wall != null)
            {
                p.Position = from + (to - from) * wallAt;
                DamageObstacle(wall, damage);
                return true;
            }
            p.Position = to;
            if (reach - step > 1e-3f) return false;
            var aimed = _aimedWeakPoint;
            _aimedWeakPoint = p.Aim;
            DamageGuardian(damage, "mana_bolt", DamageType.Magic, canCrit: true);
            _aimedWeakPoint = aimed;
            return true;
        }

        /// <summary>Moves each fireball along its line; it hits the first thing it passes (the aimed lore target, or the Guardian).</summary>
        void UpdateProjectiles(float dt)
        {
            for (var i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                if (p.Kind == Ability.ManaBolt)
                {
                    if (UpdateManaBolt(p, dt)) _projectiles.RemoveAt(i);
                    continue;
                }
                if (p.Skill != null)
                {
                    if (UpdateShot(p, dt)) _projectiles.RemoveAt(i);
                    continue;
                }
                var step = Math.Min(PlayerRules.FireBoltSpeed * dt, PlayerRules.FireBoltRange - p.Travelled);
                var from = p.Position;
                var to = from + p.Direction * step;
                p.Travelled += step;

                bool done;
                var wall = FirstObstacleOn(from, to, PlayerRules.FireBoltRadius, out var wallAt);
                if (wall != null && (p.LoreAim != null || Approach(from, from + (to - from) * wallAt, GuardianPosition) > Guardian.BodyRadius + PlayerRules.FireBoltRadius))
                {
                    // A structure stands between: the bolt bursts on it (Combat Spec 4.12).
                    p.Position = from + (to - from) * wallAt;
                    DamageObstacle(wall, PlayerRules.FireBoltBaseDamage + PlayerRules.FireBoltCoefficient * PlayerIntelligence);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                if (p.LoreAim != null)
                {
                    done = Approach(from, to, p.LoreAim.Position) <= PlayerRules.LoreHitRadius;
                    if (done)
                    {
                        to = p.LoreAim.Position;
                        if (!IsLoreSpent(p.LoreAim.Id)) HitLore(p.LoreAim, Element.Fire, Ability.FireBolt);
                    }
                }
                else
                {
                    done = Approach(from, to, GuardianPosition) <= Guardian.BodyRadius + PlayerRules.FireBoltRadius;
                    if (done)
                    {
                        to = GuardianPosition - p.Direction * Guardian.BodyRadius;
                        var aimed = _aimedWeakPoint;
                        _aimedWeakPoint = p.Aim;
                        DamageGuardian(PlayerRules.FireBoltBaseDamage + PlayerRules.FireBoltCoefficient * PlayerIntelligence,
                            "fire_bolt", DamageType.Magic, canCrit: true, stagger: PlayerRules.SpellStagger);
                        _aimedWeakPoint = aimed;
                    }
                }
                p.Position = to;
                if (!done && p.Travelled >= PlayerRules.FireBoltRange - 1e-4f)
                {
                    Emit(CombatEventType.SpellMissed, "fire_bolt", 0f);
                    done = true;
                }
                if (done) _projectiles.RemoveAt(i);
            }
        }

        /// <summary>Closest distance from <paramref name="point"/> to the segment from a to b.</summary>
        static float Approach(Vec2 a, Vec2 b, Vec2 point)
        {
            var ab = b - a;
            var len2 = ab.LengthSquared;
            var t = len2 < 1e-12f ? 0f : Math.Max(0f, Math.Min(1f, ((point.X - a.X) * ab.X + (point.Y - a.Y) * ab.Y) / len2));
            return Vec2.Distance(a + ab * t, point);
        }

        /// <summary>One Ultimate Slash blow: she blinks to a new side of the Guardian (each about 150° round from the last) and strikes.</summary>
        void BlinkStrike(WeakPoint aim)
        {
            var toPlayer = PlayerPosition - GuardianPosition;
            var baseAngle = toPlayer.LengthSquared > 1e-8f ? (float)Math.Atan2(toPlayer.Y, toPlayer.X) : 0f;
            var angle = baseAngle + 150f * (float)Math.PI / 180f * (_blinkCount == 0 ? 0f : 1f);
            _blinkCount++;
            var r = Guardian.BodyRadius + PlayerRules.UltimateSlashBlinkGap;
            PlayerPosition = ClampToArena(GuardianPosition + new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle)) * r);
            var aimed = _aimedWeakPoint;
            _aimedWeakPoint = aim;
            DamageGuardian(PlayerRules.UltimateSlashCoefficient * PlayerStrength, "ultimate_slash", DamageType.Physical, canCrit: true,
                stagger: PlayerRules.UltimateSlashStagger);
            _aimedWeakPoint = aimed;
        }

        /// <summary>A spell of the lore target's element spends it and puts its status on the Guardian (GDD 6.7).</summary>
        void HitLore(LoreTarget lore, Element element, Ability ability)
        {
            if (lore.Element != element)
            {
                Emit(CombatEventType.LoreNoEffect, $"{lore.Id}:{ability}", 0f);
                return;
            }
            _spentLore.Add(lore.Id);
            Emit(CombatEventType.LoreTriggered, lore.Id, 0f);
            ApplyGuardianStatus(lore.Status, lore.Duration);
            if (lore.GrantsOpening && Phase == GuardianPhase.Incapacitated)
                _loreOpeningEnd = Math.Max(_loreOpeningEnd, Time + lore.Duration);
        }

        /// <summary>The ability's cooldown (a trait may replace the base), shortened by Agility.</summary>
        float Cooldown(Ability ability, float baseCooldown) =>
            (Build.Passive(TraitEffectKind.SetCooldown, ability)?.Value ?? baseCooldown) * (1f - CooldownReduction) * (Training?.CooldownScale ?? 1f);

        /// <param name="standing">No movement input this tick: a swing that is due may dash in. While the player moves
        /// (dodging) or the Guardian is telegraphing a skill, auto-attack never pulls her in.</param>
        void PlayerAutoAttack(bool standing)
        {
            if (!AutoAttacking || _playerAutoTimer > 0f || IsCommitted || IsKnockedDown) return;
            if (!InMeleeRange)
            {
                if (standing && !IsRooted && !IsEvading && Phase != GuardianPhase.Tell && DistanceToGuardian <= PlayerRules.DashInRange) StartDash(Ability.None);
                return;
            }
            if (Build.IsRanged)
            {
                // The swing begins now and lands after its wind-up (LandStrikes); the next comes later than a blade's.
                _autoHitAt = Time + PlayerRules.RangedWindup;
                Emit(CombatEventType.AbilityUsed, "auto_swing", 0f);
                _playerAutoTimer = SwingTime(PlayerRules.AutoSwing);
                return;
            }
            DamageGuardian(PlayerRules.AutoCoefficient * PlayerStrength, "auto", DamageType.Physical, canCrit: true,
                stagger: PlayerRules.AutoStagger);
            MeleeHitLanded();
            _playerAutoTimer = PlayerRules.AutoSwing;
        }

        /// <summary>
        /// All player damage, reflects included, is scaled by type traits and reduced by the Guardian's Def or Res
        /// (Combat Spec 2). Attacks may crit; the roll is skipped when the chance is 0 (no Precision, no opening).
        /// </summary>
        /// <param name="stagger">How long the hit staggers the Guardian (0 for reflects and other indirect damage).</param>
        void DamageGuardian(float amount, string source, DamageType type, bool canCrit = false, float stagger = 0f, Element element = Element.None)
        {
            // What she wears: more damage of this type, and physical damage made Holy; Holy doubles against the Undead.
            amount *= Build.DamageDealt(type);
            if (type == DamageType.Physical && Build.HolyStrikes) element = Element.Holy;
            if (element == Element.Holy && Guardian.Type == CreatureType.Undead) amount *= PlayerRules.HolyVsUndead;
            var chance = CritChance;
            var crit = canCrit && chance > 0f && _rng.NextDouble() < chance;
            if (crit) amount *= PlayerRules.CritMultiplier;
            var weakPoint = canCrit && _aimedWeakPoint != null && IsWeakPointExposed(_aimedWeakPoint.Id) ? _aimedWeakPoint : null;
            if (weakPoint != null) amount *= weakPoint.DamageMultiplier;
            else if (IsWarded) amount *= 1f - GuardianRules.WardReduction;
            // The Guardian's own defences, its tier's, and those of the artifacts it wears; then their passives on damage taken.
            var resist = type == DamageType.Physical ? Guardian.Def + Tier.Def + Gear.Def : Guardian.Res + Tier.Res + Gear.Res;
            amount *= _dealtVsType * (1f - PlayerRules.Rating(resist)) * Gear.DamageTaken;
            GuardianHp = Math.Max(Math.Min(GuardianHp, Training?.GuardianHpFloor ?? 0f), GuardianHp - amount);
            Emit(CombatEventType.GuardianDamaged, source, amount);
            if (crit) Emit(CombatEventType.CriticalHit, source, amount);
            if (weakPoint != null) Emit(CombatEventType.WeakPointHit, weakPoint.Id, amount);
            if (weakPoint != null && IsWarded)
            {
                IsWarded = false;
                Emit(CombatEventType.Ward, "ward_broken", 0f);
            }
            if (stagger > 0f && amount > 0f && CanStagger && stagger > StaggerRemaining)
            {
                StaggerRemaining = stagger;
                Emit(CombatEventType.GuardianStaggered, source, stagger);
            }
        }

        /// <summary>
        /// Whether a hit staggers the Guardian now. Not during a tell: it is committed to a telegraphed skill, so the
        /// player cannot cancel it by hitting (only a status interrupts a tell, Section 4.5). Not while incapacitated, which
        /// already stops it. A Guardian guard stance or damage immunity, when added, belongs here too.
        /// </summary>
        public bool CanStagger => Phase != GuardianPhase.Tell && Phase != GuardianPhase.Incapacitated;

        void HealPlayer(float amount, string source)
        {
            var healed = Math.Min(amount, Build.MaxHp - PlayerHp);
            PlayerHp += healed;
            Emit(CombatEventType.PlayerHealed, source, healed);
        }

        /// <summary>Damage taken = base × (1 − Def or Res rating) × damage-taken traits, reduced by Guard (Combat Spec 2). Tiers do not scale damage.</summary>
        void DamagePlayer(float baseDamage, string source, DamageType type)
        {
            if (IsUntouchable)
            {
                Emit(CombatEventType.Evaded, source, 0f);
                return;
            }
            var reduction = PlayerRules.Rating(Stat(type == DamageType.Physical ? StatKind.Def : StatKind.Res));
            var amount = baseDamage * (1f - reduction) * _takenVsType * Build.DamageTaken;
            foreach (var buff in _damageTakenBuffs) amount *= buff.Multiplier;
            if (GuardRemaining > 0f)
            {
                var blocked = amount * PlayerRules.GuardReduction;
                amount -= blocked;
                FireTraits(TraitTrigger.DamageBlocked, Ability.None, blocked, Phase == GuardianPhase.Recovery);
            }
            if (amount >= PlayerHp && TrySurviveLethal()) amount = PlayerHp - 1f;
            PlayerHp = Math.Max(Math.Min(PlayerHp, Training?.PlayerHpFloor ?? 0f), PlayerHp - amount);
            Emit(CombatEventType.PlayerDamaged, source, amount);
            FireTraits(TraitTrigger.HitTaken, Ability.None, amount, Phase == GuardianPhase.Recovery);
        }

        // ---------------- Traits (Combat Spec 5.4) ----------------

        /// <summary>A lethal-damage trait that is still available leaves the player at 1 HP.</summary>
        bool TrySurviveLethal()
        {
            foreach (var (artifact, part) in Build.TraitParts)
            {
                if (part.Mode != TraitMode.Triggered || part.Trigger != TraitTrigger.LethalDamage) continue;
                if (part.OncePerFight && _usedOncePerFight.Contains(part)) continue;
                if (!part.Effects.Any(e => e.Kind == TraitEffectKind.SurviveAtOneHp)) continue;
                if (part.OncePerFight) _usedOncePerFight.Add(part);
                Emit(CombatEventType.SurvivedLethal, artifact.Id, 0f);
                return true;
            }
            return false;
        }

        // ---------------- Skills of held items, used by the player (WieldedSkill) ----------------

        /// <summary>A strike of the player's on its way down (Judgement's swords): where, how wide, and when it lands.</summary>
        public sealed class PlayerStrike
        {
            public int Id { get; internal set; }
            public string Source { get; internal set; }
            public Vec2 Position { get; internal set; }
            public float Radius { get; internal set; }
            public float PlacedAt { get; internal set; }
            public float HitTime { get; internal set; }
            public string SkillId => Skill.Id;
            internal WieldedSkill Skill;
        }

        readonly List<PlayerStrike> _playerStrikes = new List<PlayerStrike>();
        /// <summary>The player's strikes that have been called and not yet landed.</summary>
        public IReadOnlyList<PlayerStrike> PlayerStrikes => _playerStrikes;
        /// <summary>Calls still to come (a Rain's later strikes, a Shot being cast): when, and for a Shot which way.</summary>
        readonly List<(float Time, string Source, WieldedSkill Skill, Vec2 Direction)> _wieldedCalls = new List<(float, string, WieldedSkill, Vec2)>();
        int _nextStrikeId;
        /// <summary>A held item's skill is being cast or is still calling its strikes.</summary>
        public bool IsWielding => _wieldedCalls.Count > 0;

        float WieldedDamage(WieldedSkill skill) =>
            skill.Coefficient * (skill.Stat == StatKind.Strength ? PlayerStrength : PlayerIntelligence);

        /// <summary>
        /// The player uses a held item's skill. A Shot is aimed now (at the aimed point, else at the Guardian) and
        /// loosed when its wind-up is over, from wherever she then stands. A Rain calls its strikes one by one.
        /// </summary>
        void UseWielded(ArtifactDef artifact, WieldedSkill skill)
        {
            if (skill.Kind == WieldedKind.Shot)
            {
                var dir = (_hasAim ? _aimInput : GuardianPosition) - PlayerPosition;
                if (dir.LengthSquared < 1e-6f) dir = GuardianPosition - PlayerPosition;
                if (dir.LengthSquared < 1e-6f) dir = -GuardianFacing;
                _wieldedCalls.Add((Time + skill.Windup, artifact.Id, skill, dir.Normalized()));
            }
            else
                for (var i = 0; i < skill.Count; i++) _wieldedCalls.Add((Time + i * skill.Interval, artifact.Id, skill, Vec2.Zero));
            _wieldedCalls.Sort((a, b) => a.Time.CompareTo(b.Time));
            UpdateWielded();
        }

        void UpdateWielded()
        {
            while (_wieldedCalls.Count > 0 && _wieldedCalls[0].Time <= Time + 1e-6f)
            {
                var (_, source, skill, direction) = _wieldedCalls[0];
                _wieldedCalls.RemoveAt(0);
                if (skill.Kind == WieldedKind.Shot)
                    _projectiles.Add(new SpellProjectile
                    {
                        Id = ++_nextProjectileId, Kind = Ability.None, Skill = skill, Source = source, Position = PlayerPosition, Direction = direction,
                    });
                else
                    // The strike falls on the spot where the Guardian stands now.
                    _playerStrikes.Add(new PlayerStrike
                    {
                        Id = ++_nextStrikeId, Source = source, Skill = skill, Position = GuardianPosition, Radius = skill.Radius,
                        PlacedAt = Time, HitTime = Time + skill.Windup,
                    });
            }
            for (var i = 0; i < _playerStrikes.Count;)
            {
                var strike = _playerStrikes[i];
                if (strike.HitTime > Time + 1e-6f) { i++; continue; }
                _playerStrikes.RemoveAt(i);
                // It lands: on the Guardian if its body is still within the strike's radius.
                if (Vec2.Distance(GuardianPosition, strike.Position) <= strike.Radius + Guardian.BodyRadius)
                {
                    DamageGuardian(WieldedDamage(strike.Skill), strike.Source, strike.Skill.Damage, element: strike.Skill.Element);
                    if (strike.Skill.BindSeconds > 0f) ApplyGuardianStatus(GuardianStatus.Bind, strike.Skill.BindSeconds);
                }
                else Emit(CombatEventType.SpellMissed, strike.Source, 0f);
            }
        }

        /// <summary>A held item's shot in flight: straight on, stopped by the first structure or the Guardian's body.</summary>
        bool UpdateShot(SpellProjectile p, float dt)
        {
            var skill = p.Skill;
            var radius = skill.Width * 0.5f;
            var step = Math.Min(skill.Speed * dt, skill.Range - p.Travelled);
            var from = p.Position;
            var to = from + p.Direction * step;
            p.Travelled += step;
            var wall = FirstObstacleOn(from, to, radius, out var wallAt);
            var onGuardian = Approach(from, to, GuardianPosition) <= Guardian.BodyRadius + radius;
            if (wall != null && !(onGuardian && Approach(from, from + (to - from) * wallAt, GuardianPosition) <= Guardian.BodyRadius + radius))
            {
                p.Position = from + (to - from) * wallAt;
                DamageObstacle(wall, WieldedDamage(skill));
                return true;
            }
            if (onGuardian)
            {
                p.Position = GuardianPosition - p.Direction * Guardian.BodyRadius;
                DamageGuardian(WieldedDamage(skill), p.Source, skill.Damage, stagger: PlayerRules.SpellStagger, element: skill.Element);
                return true;
            }
            p.Position = to;
            if (p.Travelled < skill.Range - 1e-4f) return false;
            Emit(CombatEventType.SpellMissed, p.Source, 0f);
            return true;
        }

        /// <param name="amount">The trigger's amount: damage taken or blocked, 0 for an ability.</param>
        void FireTraits(TraitTrigger trigger, Ability ability, float amount, bool guardianInRecovery)
        {
            foreach (var (artifact, part) in Build.TraitParts)
            {
                if (part.Mode != TraitMode.Triggered || part.Trigger != trigger) continue;
                if (trigger == TraitTrigger.AbilityUsed && part.Ability != ability) continue;
                if (part.RequiresGuardianRecovery && !guardianInRecovery) continue;
                if (part.OncePerFight && _usedOncePerFight.Contains(part)) continue;
                if (part.Chance < 1f && _rng.NextDouble() >= part.Chance) continue;
                if (part.OncePerFight) _usedOncePerFight.Add(part);
                foreach (var effect in part.Effects) ApplyTraitEffect(artifact, effect, amount);
            }
        }

        void ApplyTraitEffect(ArtifactDef artifact, TraitEffect effect, float amount)
        {
            switch (effect.Kind)
            {
                case TraitEffectKind.HealPercentMaxHp:
                    HealPlayer(effect.Value * Build.MaxHp, artifact.Id);
                    break;
                case TraitEffectKind.ResetCooldown:
                    _cooldowns[effect.Ability] = 0f;
                    break;
                case TraitEffectKind.ReflectPercent:
                    DamageGuardian(effect.Value * amount, $"{artifact.Id}_reflect", DamageType.Physical);
                    break;
                case TraitEffectKind.ApplyStatus:
                    ApplyGuardianStatus(effect.Status, effect.Value);
                    break;
                case TraitEffectKind.DamageTakenBuff:
                    _damageTakenBuffs.Add((1f + effect.Value, Time + effect.Duration));
                    break;
                case TraitEffectKind.DealDamage:
                    DamageGuardian(effect.Value * PlayerIntelligence, artifact.Id, DamageType.Magic, element: effect.Element);
                    break;
                case TraitEffectKind.UseSkill:
                    UseWielded(artifact, effect.Skill);
                    break;
                case TraitEffectKind.ManaBolt:
                {
                    // A bolt of plain mana that flies after the Guardian: no aim, no element (lore targets ignore it).
                    var toward = GuardianPosition - PlayerPosition;
                    _projectiles.Add(new SpellProjectile
                    {
                        Id = ++_nextProjectileId, Kind = Ability.ManaBolt, Position = PlayerPosition, Aim = _aimedWeakPoint,
                        Direction = toward.LengthSquared > 1e-6f ? toward.Normalized() : -GuardianFacing,
                    });
                    break;
                }
                case TraitEffectKind.StatBuff:
                    // Casting it again while it runs restarts it; it does not stack with itself.
                    _statBuffs.RemoveAll(b => b.Stat == effect.Stat);
                    _statBuffs.Add((effect.Stat, effect.Value, Time + effect.Duration));
                    break;
                // SetCooldown and SetGuardDuration are passive and read where the rule applies.
            }
        }

        /// <summary>A status interrupts the Guardian's current skill unless the Guardian is immune (Combat Spec 4.5).</summary>
        public void ApplyGuardianStatus(GuardianStatus status, float duration)
        {
            if (Guardian.Immunities.Contains(status))
            {
                Emit(CombatEventType.StatusResisted, status.ToString(), 0f);
                return;
            }

            if (status == GuardianStatus.Bind)
            {
                // Held in place, not stopped: only a skill that moves it (a charge) is broken off.
                _bindEnd = Math.Max(_bindEnd, Time + duration);
                if (Phase == GuardianPhase.Tell && Moves(CurrentSkill))
                {
                    Emit(CombatEventType.TellInterrupted, CurrentSkill.Id, 0f);
                    _telegraphs.Clear();
                    _queued.Clear();
                    _pulsesLeft = 0;
                    CurrentSkill = null;
                    Phase = GuardianPhase.Idle;
                }
                Emit(CombatEventType.StatusApplied, status.ToString(), duration);
                return;
            }

            if (Phase == GuardianPhase.Tell) Emit(CombatEventType.TellInterrupted, CurrentSkill.Id, 0f);
            _telegraphs.Clear();
            _queued.Clear();
            _pulsesLeft = 0;
            CurrentSkill = null;
            StaggerRemaining = 0f;

            var end = Time + duration;
            _phaseEnd = Phase == GuardianPhase.Incapacitated ? Math.Max(_phaseEnd, end) : end;
            Phase = GuardianPhase.Incapacitated;
            ActiveStatus = status;
            Emit(CombatEventType.StatusApplied, status.ToString(), duration);
        }

        // ---------------- Guardian ----------------

        void UpdateGuardian(float dt)
        {
            if (_pushLeft > 0f)
            {
                var step = Math.Min(dt, _pushLeft);
                _pushLeft -= step;
                var to = GuardianPosition + _pushDir * (PlayerRules.RepelDistance / PlayerRules.RepelSeconds * step);
                var wall = ArenaRadiusNow;
                GuardianPosition = to.LengthSquared <= wall * wall ? to : to.Normalized() * wall;
                if (_obstacles.Count > 0) GuardianPosition = PushOut(GuardianPosition, Guardian.BodyRadius, o => { });
                if (Phase == GuardianPhase.Idle) return;  // it neither walks nor starts a skill while it slides
            }
            if (StaggerRemaining > 0f)
            {
                StaggerRemaining = Math.Max(0f, StaggerRemaining - dt);
                // Reeling: no chase, no auto-attack (its swing timer waits too, so it cannot strike back the moment it
                // recovers), and no new skill; a skill whose time came starts as soon as the stagger ends.
                if (Phase == GuardianPhase.Idle) return;
                if (Phase == GuardianPhase.ComboGap)
                {
                    _phaseEnd = Math.Max(_phaseEnd, Time + StaggerRemaining);
                    return;
                }
            }
            _guardianAutoTimer = Math.Max(0f, _guardianAutoTimer - dt);

            switch (Phase)
            {
                case GuardianPhase.Idle:
                    if (Training != null && Training.GuardianHolds)
                    {
                        // Held by the lesson: it stands and waits, and its next skill is not owed for the time it stood.
                        _nextSkillTime = Math.Max(_nextSkillTime, Time + SkillInterval);
                        if (Training.GuardianWalks) Chase(dt);
                        break;
                    }
                    if (TryGimmick()) break;
                    if (Time >= _nextSkillTime)
                    {
                        var picks = _strategy.Pick(new StrategyContext(Setup.SkillIds, DistanceToGuardian, _rng)).ToList();
                        // A skill of an artifact it wears keeps the artifact's cooldown: while it is not ready, another
                        // of its skills is used in its place (the next in its setup that is ready and not already picked).
                        for (var n = picks.Count - 1; n >= 0; n--)
                        {
                            if (!_heldReadyAt.TryGetValue(picks[n], out var ready) || Time >= ready) continue;
                            var other = Setup.SkillIds.FirstOrDefault(id => !picks.Contains(id) && !(_heldReadyAt.TryGetValue(id, out var r) && Time < r));
                            if (other != null) picks[n] = other;
                            else picks.RemoveAt(n);
                        }
                        // She stands in a ring's hole, where it cannot touch her: another of its skills that can takes the
                        // ring's place (ready, not already picked, with an area of its own), whatever the strategy
                        // [DECIDED 2026-12-07 by the student: standing against a Guardian was safe from its rings].
                        for (var n = 0; n < picks.Count; n++)
                        {
                            if (!GuardianStrategy.Spares(PrototypeContent.Skill(picks[n]), DistanceToGuardian)) continue;
                            var others = Setup.SkillIds.Where(id => !picks.Contains(id) && !(_heldReadyAt.TryGetValue(id, out var r) && Time < r)
                                && PrototypeContent.Skill(id) is { } s && s.Shape != AreaShape.None && !GuardianStrategy.Spares(s, DistanceToGuardian)
                                && !(IsGuardianBound && Moves(s))).ToArray();
                            if (others.Length > 0) picks[n] = others[_rng.Next(others.Length)];
                        }
                        foreach (var id in picks)
                        {
                            var held = _heldSkills.FirstOrDefault(h => h.Skill.Id == id);
                            if (held.Skill != null) _heldReadyAt[id] = Time + held.Cooldown;
                        }
                        // Enraged, a single skill gets a different one chained after it (Combat Spec 4.10).
                        if (IsEnraged && picks.Count == 1 && Setup.SkillIds.Count > 1)
                        {
                            var others = Setup.SkillIds.Where(id => id != picks[0]).ToArray();
                            picks.Add(others[_rng.Next(others.Length)]);
                        }
                        // Bound in place, it cannot use a skill that moves it: it takes another of its skills instead
                        // (one not already picked), or lets that one go.
                        if (IsGuardianBound)
                            for (var n = picks.Count - 1; n >= 0; n--)
                            {
                                if (!Moves(PrototypeContent.Skill(picks[n]))) continue;
                                var other = Setup.SkillIds.FirstOrDefault(id => !picks.Contains(id) && !Moves(PrototypeContent.Skill(id)));
                                if (other != null) picks[n] = other;
                                else picks.RemoveAt(n);
                            }
                        foreach (var id in picks) _queued.Enqueue(_heldSkills.Select(h => h.Skill).FirstOrDefault(h => h.Id == id) ?? PrototypeContent.Skill(id));
                        // Start-to-start cadence on a fixed schedule, so tick size does not drift it.
                        // If a skill ran past its slot, restart the cadence from now.
                        _nextSkillTime += SkillInterval;
                        if (_nextSkillTime < Time) _nextSkillTime = Time + SkillInterval;
                        if (_queued.Count > 0) StartSkill(_queued.Dequeue());
                    }
                    else
                    {
                        Chase(dt);
                        if (GuardianRules.AutoAttacks) GuardianAutoAttack();
                    }
                    break;

                case GuardianPhase.Tell:
                    UpdateTell();
                    break;

                case GuardianPhase.Recovery:
                    if (Time >= _phaseEnd)
                    {
                        if (_queued.Count > 0)
                        {
                            Phase = GuardianPhase.ComboGap;
                            _phaseEnd = Time + GuardianStrategy.ComboGap;
                        }
                        else
                        {
                            Phase = GuardianPhase.Idle;
                            CurrentSkill = null;
                        }
                    }
                    break;

                case GuardianPhase.ComboGap:
                    if (Time < _phaseEnd) break;
                    // A combo's second skill that would move it is dropped if it was bound meanwhile.
                    if (IsGuardianBound && Moves(_queued.Peek()))
                    {
                        _queued.Clear();
                        Phase = GuardianPhase.Idle;
                        CurrentSkill = null;
                    }
                    else StartSkill(_queued.Dequeue());
                    break;

                case GuardianPhase.Incapacitated:
                    if (Time >= _phaseEnd)
                    {
                        Phase = GuardianPhase.Idle;
                        ActiveStatus = null;
                    }
                    break;
            }
        }

        /// <summary>A skill that carries the Guardian across the floor (Charge runs to the end of its line).</summary>
        static bool Moves(GuardianSkillDef skill) => skill != null && skill.Shape == AreaShape.Line && !skill.Stays;

        void Chase(float dt)
        {
            var toPlayer = PlayerPosition - GuardianPosition;
            if (toPlayer.LengthSquared > 1e-8f) GuardianFacing = toPlayer.Normalized();
            if (IsGuardianBound) return;  // it turns to face her, but cannot follow
            if (DistanceToGuardian <= GuardianRules.ChaseStopDistance) return;
            var target = PlayerPosition - GuardianFacing * (GuardianRules.ChaseStopDistance + Guardian.BodyRadius);
            GuardianPosition = Vec2.MoveTowards(GuardianPosition, target, GuardianMoveSpeed * dt);
            // It shoulders through structures in its way (Combat Spec 4.12), held back while they stand.
            if (_obstacles.Count > 0)
                GuardianPosition = PushOut(GuardianPosition, Guardian.BodyRadius, o => DamageObstacle(o, GuardianRules.BulldozePerSecond * dt));
        }

        void GuardianAutoAttack()
        {
            if (_guardianAutoTimer > 0f || DistanceToGuardian > GuardianRules.MeleeRange) return;
            DamagePlayer(GuardianRules.AutoBaseDamage * GuardianDamageScale * Guardian.SkillDamage * (IsFuryActive ? _furyMultiplier : 1f), "guardian_auto", DamageType.Physical);
            _guardianAutoTimer = GuardianRules.AutoSwing;
        }

        void StartSkill(GuardianSkillDef skill)
        {
            Phase = GuardianPhase.Tell;
            CurrentSkill = skill;
            var toPlayer = PlayerPosition - GuardianPosition;
            if (toPlayer.LengthSquared > 1e-8f) GuardianFacing = toPlayer.Normalized();
            Emit(CombatEventType.TellStarted, skill.Id, TellFor(skill));

            _pulsesLeft = 0;
            // Areas centred on the Guardian reach the same distance past its body, whatever its size (Combat Spec 4.8).
            var body = Guardian.BodyRadius;
            switch (skill.Shape)
            {
                case AreaShape.Cone:
                    Place(skill, new ConeArea(GuardianPosition, GuardianFacing, skill.AngleDegrees, skill.Range + body), Time);
                    break;
                case AreaShape.Circle:
                    Place(skill, new CircleArea(GuardianPosition, skill.Range + body), Time);
                    break;
                case AreaShape.Ring:
                    Place(skill, new RingArea(GuardianPosition, skill.InnerRadius + body, skill.Range + body), Time);
                    break;
                case AreaShape.Line:
                    Place(skill, new LineArea(GuardianPosition, GuardianFacing, skill.Range + body, skill.Width), Time);
                    break;
                case AreaShape.CirclesOnPlayer:
                    Place(skill, new CircleArea(PlayerPosition, skill.Range), Time);
                    _pulsesLeft = skill.Pulses - 1;
                    _nextPulseTime = Time + skill.PulseInterval;
                    break;
                case AreaShape.None:
                    Place(skill, null, Time);
                    break;
            }
        }

        void Place(GuardianSkillDef skill, Area area, float placedAt)
        {
            var tell = TellFor(skill);
            _telegraphs.Add(new Telegraph(skill, area, placedAt + tell, tell));
            if (area != null) Emit(CombatEventType.TelegraphPlaced, skill.Id, tell);
        }

        void UpdateTell()
        {
            var skill = CurrentSkill;

            while (_pulsesLeft > 0 && Time >= _nextPulseTime)
            {
                Place(skill, new CircleArea(PlayerPosition, skill.Range), _nextPulseTime);
                _pulsesLeft--;
                _nextPulseTime += skill.PulseInterval;
            }

            for (var i = 0; i < _telegraphs.Count;)
            {
                var t = _telegraphs[i];
                if (t.HitTime > Time) { i++; continue; }
                _telegraphs.RemoveAt(i);
                Resolve(t);
                // A hit can kill the player, or a trait can interrupt the tell with a status.
                if (PlayerHp <= 0f || Phase != GuardianPhase.Tell) return;
            }

            if (_telegraphs.Count == 0 && _pulsesLeft == 0)
            {
                Phase = GuardianPhase.Recovery;
                var recovery = skill.Recovery + (Training?.LongerRecovery ?? 0f);
                _phaseEnd = Time + recovery;
                Emit(CombatEventType.RecoveryStarted, skill.Id, recovery);
            }
        }

        void Resolve(Telegraph t)
        {
            var skill = t.Skill;
            if (t.Area == null)
            {
                _furyEnd = Time + skill.BuffDuration;
                _furyMultiplier = skill.BuffDamageMultiplier;
                if (skill.BuffSpeedMultiplier != 1f) (_speedBuffEnd, _speedBuff) = (Time + skill.BuffDuration, skill.BuffSpeedMultiplier);
                Emit(CombatEventType.BuffStarted, skill.Id, skill.BuffDuration);
                return;
            }

            foreach (var o in _obstacles)
                if (!o.IsBroken && Touches(t.Area, o)) DamageObstacle(o, o.Hp);

            if (t.Area.Contains(PlayerPosition) && IsUntouchable)
            {
                Emit(CombatEventType.Evaded, skill.Id, 0f);
                Emit(CombatEventType.SkillMissed, skill.Id, 0f);
            }
            else if (t.Area.Contains(PlayerPosition))
            {
                Emit(CombatEventType.SkillHit, skill.Id, 0f);
                DamagePlayer(skill.BaseDamage * GuardianDamageScale * Guardian.SkillDamage * (IsFuryActive ? _furyMultiplier : 1f), skill.Id, skill.DamageType);
                if (PlayerHp > 0f)
                {
                    ApplyPlayerStatus(skill);
                    KnockBack(skill, t.Area);
                }
            }
            else
            {
                Emit(CombatEventType.SkillMissed, skill.Id, 0f);
            }

            if (t.Area is LineArea line && Moves(skill)) GuardianPosition = ClampToArena(line.End);
        }

        /// <summary>Whether a skill's area reaches a structure: any of a grid of points over it.</summary>
        static bool Touches(Area area, ArenaObstacle o)
        {
            for (var i = 0; i <= 4; i++)
                for (var j = 0; j <= 4; j++)
                    if (area.Contains(new Vec2(o.Min.X + (o.Max.X - o.Min.X) * i / 4f, o.Min.Y + (o.Max.Y - o.Min.Y) * j / 4f)))
                        return true;
            return false;
        }

        // ---------------- Shared ----------------

        /// <summary>Keeps the player (or a point) inside the arena as it is now, and out of whole structures.</summary>
        Vec2 ClampToArena(Vec2 p)
        {
            var r = ArenaRadiusNow;
            p = p.LengthSquared <= r * r ? p : p.Normalized() * r;
            return _obstacles.Count == 0 ? p : PushOut(p, GuardianRules.PlayerRadius);
        }

        /// <summary>
        /// The arena's own rules each tick: the rift closing in and burning whoever touches it (Combat Spec 4.11), the
        /// Book Keeper's fire burning underfoot, Alma Mater's ward rising when the owl peeks out (4.9), and phase two (4.10).
        /// </summary>
        void UpdateArena(float dt)
        {
            if (!_enragedAnnounced && IsEnraged)
            {
                _enragedAnnounced = true;
                Emit(CombatEventType.Enraged, Guardian.Id, GuardianHp);
            }
            if (Training == null && Time >= GuardianRules.RiftCloseStart)
            {
                if (!_riftAnnounced)
                {
                    _riftAnnounced = true;
                    Emit(CombatEventType.RiftClosing, null, GuardianRules.RiftCloseSpeed);
                }
                // The closing edge pushes both inward.
                var r = ArenaRadiusNow;
                if (PlayerPosition.LengthSquared > r * r) PlayerPosition = PlayerPosition.Normalized() * r;
                if (GuardianPosition.LengthSquared > r * r) GuardianPosition = GuardianPosition.Normalized() * r;
                var touching = PlayerPosition.Length >= r - 0.3f;
                _riftBurn = touching ? _riftBurn + dt : 0f;
                if (_riftBurn >= GuardianRules.RiftTick)
                {
                    _riftBurn -= GuardianRules.RiftTick;
                    DamagePlayer(GuardianRules.RiftDamage, "rift", DamageType.Magic);
                }
            }
            var burning = false;
            foreach (var f in _fires)
                if (Time >= f.BurnsFrom && Vec2.Distance(f.Position, PlayerPosition) <= f.Radius) burning = true;
            _fireBurn = burning ? _fireBurn + dt : 0f;
            if (_fireBurn >= GuardianRules.RiftTick)
            {
                _fireBurn -= GuardianRules.RiftTick;
                DamagePlayer(GuardianRules.FireDamage, "spreading_fire", DamageType.Magic);
            }
            if (Guardian.Gimmick == GuardianGimmick.OwlWard)
            {
                var owl = Guardian.WeakPoints.FirstOrDefault();
                var outNow = owl != null && IsWeakPointExposed(owl.Id);
                if (outNow && !_owlWasOut && !IsWarded)
                {
                    IsWarded = true;
                    Emit(CombatEventType.Ward, "ward", 0f);
                }
                _owlWasOut = outNow;
            }
        }

        /// <summary>The Guardian's own timed mechanic, when it is free to act: the lion's roar, the keeper's fire.</summary>
        bool TryGimmick()
        {
            if (Time < _nextGimmick) return false;
            _nextGimmick = Time + (Guardian.Gimmick == GuardianGimmick.Roar ? GuardianRules.RoarInterval : GuardianRules.FireInterval);
            if (Guardian.Gimmick == GuardianGimmick.Roar)
            {
                _queued.Enqueue(PrototypeContent.LionPounce);
                StartSkill(PrototypeContent.LionRoar);
                return true;
            }
            if (Guardian.Gimmick == GuardianGimmick.SpreadingFire && _fires.Count < GuardianRules.MaxFires)
            {
                _fires.Add(new FirePatch { Position = PlayerPosition, Radius = GuardianRules.FireRadius, BurnsFrom = Time + GuardianRules.FireIgnite });
                Emit(CombatEventType.FireLaid, (_fires.Count - 1).ToString(), GuardianRules.FireIgnite);
            }
            return false;
        }

        bool CheckEnd()
        {
            if (GuardianHp <= 0f)
            {
                Outcome = CombatOutcome.Win;
                Emit(CombatEventType.Win, null, Time);
                return true;
            }
            if (PlayerHp <= 0f)
            {
                Outcome = CombatOutcome.Loss;
                Emit(CombatEventType.Loss, null, Time);
                return true;
            }
            return false;
        }

        void Emit(CombatEventType type, string id, float amount) => _events.Add(new CombatEvent(Time, type, id, amount));
    }
}
