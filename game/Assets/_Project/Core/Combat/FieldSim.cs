using System;
using System.Collections.Generic;
using System.Linq;

namespace TheArtifacts.Core.Combat
{
    /// <summary>One kind of field monster: what it can take, how it strikes, what beating it gives.</summary>
    public sealed class FieldMonsterDef
    {
        public string Id, Name;
        public float Hp, Damage;
        /// <summary>Metres a second when it comes for her; it drifts at <see cref="FieldRules.WanderPace"/> of that.</summary>
        public float Speed;
        public float BodyRadius;
        /// <summary>It starts a blow when she is this close to its body; the blow lands within <see cref="StrikeRadius"/> of where she stood.</summary>
        public float Reach, StrikeRadius;
        /// <summary>Seconds the blow is shown before it lands (she can step out of it), and seconds it rests after.</summary>
        public float Windup, Recover;
        public int Xp;
    }

    /// <summary>
    /// The hunting ground's rules [DECIDED 2026-12-18 by the student: ordinary monsters roam a field east of the
    /// campus, she fights them where she walks, several at once, and they give experience; every number here is
    /// proposed]. Her abilities are the ones she has, with their costs, cooldowns and damage, each made to reach more
    /// than one monster. An item's skill does what it does to a Guardian, to the monsters it reaches (<see cref="FieldSim.UseItem"/>);
    /// of an item's standing effects, more damage of a kind and less damage taken apply, and those against a creature
    /// type do not (the faded have none). Lore and the Guardians' rules have no part here.
    /// </summary>
    public static class FieldRules
    {
        public static readonly IReadOnlyList<FieldMonsterDef> Monsters = new[]
        {
            new FieldMonsterDef { Id = "faded_hound", Name = "Faded Hound", Hp = 320f, Damage = 38f, Speed = 6f, BodyRadius = 0.8f,
                Reach = 1.6f, StrikeRadius = 2.2f, Windup = 0.55f, Recover = 1.1f, Xp = 25 },
            new FieldMonsterDef { Id = "faded_sentinel", Name = "Faded Sentinel", Hp = 560f, Damage = 80f, Speed = 4f, BodyRadius = 1.1f,
                Reach = 2.2f, StrikeRadius = 3.4f, Windup = 0.95f, Recover = 1.6f, Xp = 40 },
        };

        public static FieldMonsterDef Monster(string id) => Monsters.FirstOrDefault(m => m.Id == id)
            ?? throw new ArgumentException($"Unknown field monster '{id}'.");

        /// <summary>A monster notices her within this many metres, or when she hurts it.</summary>
        public const float Aggro = 11f;
        /// <summary>It gives up and walks home (healing) this far from its spot.</summary>
        public const float Leash = 42f;
        public const float WanderRadius = 7f, WanderPace = 0.3f;
        public const float RespawnSeconds = 25f;
        /// <summary>A blade's swing reaches every monster this close to her (to its body) on the side she faces.</summary>
        public const float CleaveReach = 2.2f;
        /// <summary>A staff's blow reaches this far, and hurts everything within <see cref="StaffSplash"/> of what it hits.</summary>
        public const float StaffReach = 13f, StaffSplash = 2.5f;
        /// <summary>Lightning Bolt and Fire Bolt reach this far; lightning jumps to two more within <see cref="ChainReach"/>.</summary>
        public const float SpellReach = 18f, ChainReach = 6f;
        public const int ChainJumps = 2;
        public const float FireBoltBlast = 3.2f;
        public const float LungeBlast = 3.6f, LungeTime = 0.35f;
        /// <summary>With no blow given or taken for this long, her health comes back at this share a second.</summary>
        public const float RestAfter = 6f, RestHeal = 0.05f;
        /// <summary>Beaten, she wakes where she came in after this long, whole; nothing is lost.</summary>
        public const float WakeSeconds = 3f;
    }

    public enum FieldMobState { Wander, Chase, Windup, Recover, Down }

    public sealed class FieldMob
    {
        public int Index { get; internal set; }
        public FieldMonsterDef Def { get; internal set; }
        public Vec2 Home { get; internal set; }
        public Vec2 Position { get; internal set; }
        public Vec2 Facing { get; internal set; } = new Vec2(0f, 1f);
        public float Hp { get; internal set; }
        public FieldMobState State { get; internal set; }
        /// <summary>Seconds left in a wind-up, a rest, or before it returns.</summary>
        public float StateLeft { get; internal set; }
        /// <summary>Where the blow being wound up will land.</summary>
        public Vec2 StrikeAt { get; internal set; }
        public bool Alive => State != FieldMobState.Down;
        public bool Slowed { get; internal set; }
        internal Vec2 Waypoint;
        internal float WaypointLeft;
        internal Vec2 Push;
        internal float PushLeft;
        internal bool Homing;
        /// <summary>Held in place (an item's strike): it cannot walk, but still strikes what is in its reach.</summary>
        public float BoundLeft { get; internal set; }
    }

    public enum FieldEventType
    {
        /// <summary>She used an ability; Id is its name ("auto" for a swing).</summary>
        AbilityUsed,
        /// <summary>A press was refused; Id is the reason, in words.</summary>
        AbilityRejected,
        /// <summary>A monster was hurt; Id is the source, Amount the damage, Crit whether it was critical.</summary>
        MobDamaged,
        MobDown,
        MobReturned,
        /// <summary>A monster began a blow; At is where it will land, Amount its radius.</summary>
        MobWindup,
        MobStruck,
        PlayerDamaged,
        PlayerEvaded,
        PlayerDown,
        /// <summary>A blast is on its way (a fire bolt, a meteor); Id its ability, At its centre, Amount seconds until it lands.</summary>
        BlastCalled,
        /// <summary>It landed; Amount is its radius.</summary>
        BlastLanded,
        /// <summary>Lightning struck a monster (At), whether first or by a jump.</summary>
        LightningStruck,
        FrostLaid,
        Repelled,
        /// <summary>An item's bolt struck a monster (At); Id is the skill.</summary>
        BoltStruck,
        /// <summary>An item's shot flew from her to At, striking all in its lane; Amount is the lane's width.</summary>
        ShotFired,
        /// <summary>An item's skill raised her stats; Amount is the seconds.</summary>
        Empowered,
        /// <summary>A strike held a monster where it stands; Amount is the seconds.</summary>
        MobBound,
    }

    public readonly struct FieldEvent
    {
        public readonly FieldEventType Type;
        public readonly string Id;
        public readonly int Mob;
        public readonly float Amount;
        public readonly Vec2 At;
        public readonly bool Crit;

        public FieldEvent(FieldEventType type, string id, int mob, float amount, Vec2 at, bool crit = false)
        {
            Type = type;
            Id = id;
            Mob = mob;
            Amount = amount;
            At = at;
            Crit = crit;
        }
    }

    /// <summary>One tick of her input on the field. Where she stands is the caller's: the campus moves her.</summary>
    public readonly struct FieldInput
    {
        public readonly Ability Ability;
        /// <summary>Where a spell is aimed on the ground (the mouse); null aims at the nearest monster.</summary>
        public readonly Vec2? Aim;
        public readonly bool ToggleAutoAttack;
        /// <summary>The way she is walking (zero when standing); Evade goes this way.</summary>
        public readonly Vec2 Move;
        /// <summary>The worn item whose skill she uses this tick (its id), or null.</summary>
        public readonly string Item;

        public FieldInput(Ability ability = Ability.None, Vec2? aim = null, bool toggleAutoAttack = false, Vec2 move = default, string item = null)
        {
            Item = item;
            Ability = ability;
            Aim = aim;
            ToggleAutoAttack = toggleAutoAttack;
            Move = move;
        }
    }

    /// <summary>
    /// The hunting ground: many monsters, one player, fought where she walks (<see cref="FieldRules"/>). Deterministic
    /// for a seed. Distances are metres; the two axes are the map's (east, south). The caller moves her and passes
    /// where she is; while <see cref="IsDashing"/> it moves her by <see cref="DashVelocity"/> instead of by the keys.
    /// </summary>
    public sealed class FieldSim
    {
        readonly Random _rng;
        readonly List<FieldMob> _mobs = new List<FieldMob>();
        readonly List<FieldEvent> _events = new List<FieldEvent>();
        readonly Dictionary<Ability, float> _cooldowns = new Dictionary<Ability, float>();
        readonly List<(float At, Ability Ability)> _strikes = new List<(float, Ability)>();
        readonly List<Blast> _blasts = new List<Blast>();
        readonly List<Frost> _frost = new List<Frost>();
        readonly Vec2 _min, _max;
        float _autoTimer, _gcd, _lastFight = -100f, _evadeLeft, _dashLeft, _wakeLeft;
        bool _lungeLanding;
        readonly Dictionary<string, float> _itemCooldowns = new Dictionary<string, float>();
        readonly List<(StatKind Stat, float Value, float End)> _buffs = new List<(StatKind, float, float)>();
        readonly List<(float At, WieldedSkill Skill, Vec2? Aim, Vec2 Way)> _wielded = new List<(float, WieldedSkill, Vec2?, Vec2)>();
        float _morePhysical = 1f, _moreMagic = 1f, _damageTaken = 1f;

        float Buff(StatKind stat) => _buffs.Where(b => b.Stat == stat && b.End > Time).Aggregate(1f, (m, b) => m * b.Value);
        public float Strength => Build.Strength * Buff(StatKind.Strength);
        public float Intelligence => Build.Intelligence * Buff(StatKind.Intelligence);
        /// <summary>Her run speed against its usual (an item's skill may raise it): the caller walks her this much faster.</summary>
        public float SpeedMultiplier => Buff(StatKind.Speed);
        public bool IsEmpowered => _buffs.Any(b => b.End > Time);
        float Phys(float coefficient) => coefficient * Strength * _morePhysical;
        float Magic(float flat, float coefficient) => (flat + coefficient * Intelligence) * _moreMagic;

        void ReadPassives()
        {
            var passives = Build.Artifacts.SelectMany(a => a.Trait).Where(p => p.Mode == TraitMode.Passive).SelectMany(p => p.Effects).ToArray();
            _morePhysical = passives.Where(e => e.Kind == TraitEffectKind.DamageDealt && e.Damage == DamageType.Physical).Aggregate(1f, (m, e) => m * (1f + e.Value));
            _moreMagic = passives.Where(e => e.Kind == TraitEffectKind.DamageDealt && e.Damage == DamageType.Magic).Aggregate(1f, (m, e) => m * (1f + e.Value));
            _damageTaken = passives.Where(e => e.Kind == TraitEffectKind.DamageTaken).Aggregate(1f, (m, e) => m * (1f + e.Value));
        }

        static TraitPart ItemSkill(ArtifactDef item) => item?.Trait.FirstOrDefault(p => p.Mode == TraitMode.EquipmentSkill);
        ArtifactDef Worn(string id) => Build.Artifacts.FirstOrDefault(a => a.Id == id);

        /// <summary>The name of the skill a worn item gives, or null when she wears no such item.</summary>
        public string ItemSkillName(string itemId)
        {
            var item = Worn(itemId);
            var part = ItemSkill(item);
            return part == null ? null : part.SkillName ?? part.Effects.FirstOrDefault(e => e.Kind == TraitEffectKind.UseSkill)?.Skill?.Name ?? item.Name;
        }

        public float ItemCooldownRemaining(string itemId) => _itemCooldowns.TryGetValue(itemId ?? "", out var t) ? t : 0f;

        /// <summary>Why the worn item's skill cannot be used now, in words; null when it can.</summary>
        public string ItemBlockReason(string itemId, Vec2? aim = null)
        {
            if (PlayerDown) return "You are down";
            var part = ItemSkill(Worn(itemId));
            if (part == null) return "You are not wearing that";
            if (ItemCooldownRemaining(itemId) > 0f) return $"{ItemSkillName(itemId)} is not ready";
            foreach (var effect in part.Effects)
                switch (effect.Kind)
                {
                    case TraitEffectKind.StatBuff: break;
                    case TraitEffectKind.ManaBolt:
                        if (SpellTarget(aim, FieldRules.SpellReach) == null) return "No monster in range";
                        break;
                    case TraitEffectKind.UseSkill:
                        if (effect.Skill.Kind == WieldedKind.Rain && SpellTarget(aim, FieldRules.SpellReach) == null) return "No monster in range";
                        break;
                    default: return "That skill is not used on the field";
                }
            return null;
        }

        /// <summary>
        /// A worn item's skill, as against a Guardian but on the monsters it reaches: a bolt goes to the monster aimed
        /// at; a shot flies down its lane through all in it; strikes from above fall on the monster aimed at, each on
        /// all within its radius, and one that binds holds them where they stand; a boon to her stats is hers as it is.
        /// As against a Guardian it costs no mana and does not wait on her other skills.
        /// </summary>
        public void UseItem(string itemId, Vec2? aim)
        {
            var reason = ItemBlockReason(itemId, aim);
            if (reason != null)
            {
                Emit(FieldEventType.AbilityRejected, reason);
                return;
            }
            var part = ItemSkill(Worn(itemId));
            _itemCooldowns[itemId] = part.Cooldown * (1f - Build.CooldownReduction);
            _lastFight = Time;
            foreach (var effect in part.Effects)
                switch (effect.Kind)
                {
                    case TraitEffectKind.StatBuff:
                        _buffs.Add((effect.Stat, effect.Value, Time + effect.Duration));
                        Emit(FieldEventType.Empowered, itemId, -1, effect.Duration, PlayerPosition);
                        break;
                    case TraitEffectKind.ManaBolt:
                    {
                        var target = SpellTarget(aim, FieldRules.SpellReach);
                        Face(target);
                        Emit(FieldEventType.BoltStruck, "mana_bolt", target.Index, 0f, target.Position);
                        Hurt(target, Magic(PlayerRules.ManaBoltBaseDamage, PlayerRules.ManaBoltCoefficient), "mana_bolt", canCrit: true);
                        break;
                    }
                    case TraitEffectKind.UseSkill:
                    {
                        var skill = effect.Skill;
                        var toward = aim ?? Nearest(PlayerPosition, skill.Kind == WieldedKind.Shot ? skill.Range : FieldRules.SpellReach)?.Position;
                        if (toward.HasValue) FaceToward(toward.Value);
                        if (skill.Kind == WieldedKind.Shot) _wielded.Add((Time + skill.Windup, skill, null, PlayerFacing));
                        else
                            for (var i = 0; i < skill.Count; i++) _wielded.Add((Time + skill.Interval * i, skill, aim, PlayerFacing));
                        break;
                    }
                }
            Emit(FieldEventType.AbilityUsed, ItemSkillName(itemId), -1, 0f, PlayerPosition);
        }

        void Wielded()
        {
            for (var i = 0; i < _wielded.Count; i++)
            {
                var (at, skill, aim, way) = _wielded[i];
                if (at > Time) continue;
                _wielded.RemoveAt(i--);
                var damage = skill.Stat == StatKind.Strength ? Phys(skill.Coefficient) : Magic(0f, skill.Coefficient);
                if (skill.Kind == WieldedKind.Shot)
                {
                    // The shot flies down its lane from where she now stands, through every monster in it.
                    var end = PlayerPosition + way * skill.Range;
                    Emit(FieldEventType.ShotFired, skill.Id, -1, skill.Width, end);
                    foreach (var mob in Living.ToArray())
                    {
                        var along = Vec2.Dot(mob.Position - PlayerPosition, way);
                        if (along < 0f || along > skill.Range) continue;
                        var off = Vec2.Distance(mob.Position, PlayerPosition + way * along);
                        if (off <= skill.Width * 0.5f + mob.Def.BodyRadius) Hurt(mob, damage, skill.Id, canCrit: false);
                    }
                    continue;
                }
                // A strike from above: called on the monster aimed at, where it stands now; it falls after the wind-up.
                var target = SpellTarget(aim, FieldRules.SpellReach + 6f);
                if (target == null) continue;
                _blasts.Add(new Blast { Ability = Ability.None, Skill = skill.Id, At = target.Position, Radius = skill.Radius, Lands = Time + skill.Windup, Damage = damage, Bind = skill.BindSeconds });
                Emit(FieldEventType.BlastCalled, skill.Id, -1, skill.Windup, target.Position);
            }
        }

        public sealed class Blast
        {
            public Ability Ability { get; internal set; }
            public Vec2 At { get; internal set; }
            public float Radius { get; internal set; }
            public float Lands { get; internal set; }
            /// <summary>The item's skill it belongs to, or null for a spell of hers.</summary>
            public string Skill { get; internal set; }
            internal float Damage, Bind;
        }

        public sealed class Frost
        {
            public Vec2 At { get; internal set; }
            public float Radius { get; internal set; }
            public float Ends { get; internal set; }
        }

        public PlayerBuild Build { get; private set; }
        public float Time { get; private set; }
        public Vec2 PlayerPosition { get; private set; }
        public Vec2 PlayerFacing { get; private set; } = new Vec2(0f, 1f);
        public float PlayerHp { get; private set; }
        public float PlayerMp { get; private set; }
        public float PlayerMaxHp => Build.MaxHp;
        public float PlayerMaxMp => Build.MaxMp;
        public bool PlayerDown => _wakeLeft > 0f;
        /// <summary>She fell and the wait is over: the caller puts her where she came in and calls <see cref="Wake"/>.</summary>
        public bool ReadyToWake { get; private set; }
        public bool AutoAttacking { get; private set; } = true;
        public float GuardRemaining { get; private set; }
        public bool IsUltimateActive => _strikes.Any(s => s.Ability == Ability.UltimateSlash);
        public bool IsUntouchable => _evadeLeft > 0f || IsUltimateActive || _dashLeft > 0f;
        public bool IsDashing => _dashLeft > 0f;
        public Vec2 DashVelocity { get; private set; }
        public IReadOnlyList<FieldMob> Mobs => _mobs;
        public IReadOnlyList<FieldEvent> Events => _events;
        public IReadOnlyList<Blast> Blasts => _blasts;
        public IReadOnlyList<Frost> FrostFields => _frost;
        /// <summary>A monster is after her, or blows were exchanged a moment ago.</summary>
        public bool InFight => Time - _lastFight < 3f || _mobs.Any(m => m.State == FieldMobState.Chase && !m.Homing || m.State == FieldMobState.Windup || m.State == FieldMobState.Recover);

        public FieldSim(PlayerBuild build, IEnumerable<(string Monster, Vec2 Home)> spots, int seed, Vec2 min, Vec2 max)
        {
            Build = build ?? throw new ArgumentNullException(nameof(build));
            _rng = new Random(seed);
            _min = min;
            _max = max;
            foreach (var (monster, home) in spots ?? throw new ArgumentNullException(nameof(spots)))
            {
                var def = FieldRules.Monster(monster);
                _mobs.Add(new FieldMob { Index = _mobs.Count, Def = def, Home = home, Position = home, Hp = def.Hp, Waypoint = home });
            }
            PlayerHp = build.MaxHp;
            PlayerMp = build.MaxMp;
            ReadPassives();
        }

        /// <summary>Her build changed (a level gained, an item put on). A level gained fills her health and mana.</summary>
        public void SetBuild(PlayerBuild build, bool refill)
        {
            Build = build ?? throw new ArgumentNullException(nameof(build));
            PlayerHp = refill ? build.MaxHp : Math.Min(PlayerHp, build.MaxHp);
            PlayerMp = refill ? build.MaxMp : Math.Min(PlayerMp, build.MaxMp);
            ReadPassives();
        }

        public void ClearEvents() => _events.Clear();
        public float CooldownRemaining(Ability ability) => _cooldowns.TryGetValue(ability, out var t) ? t : 0f;

        /// <summary>She is back on her feet where she came in: whole, and the monsters go home.</summary>
        public void Wake(Vec2 at)
        {
            PlayerPosition = at;
            PlayerHp = Build.MaxHp;
            PlayerMp = Build.MaxMp;
            _wakeLeft = 0f;
            ReadyToWake = false;
        }

        float EdgeDistance(FieldMob mob, Vec2 from) => Math.Max(0f, Vec2.Distance(mob.Position, from) - mob.Def.BodyRadius);
        IEnumerable<FieldMob> Living => _mobs.Where(m => m.Alive);

        FieldMob Nearest(Vec2 from, float within) =>
            Living.Where(m => EdgeDistance(m, from) <= within).OrderBy(m => EdgeDistance(m, from)).FirstOrDefault();

        /// <summary>The monster a spell goes to: the one nearest the aim (within a few metres of it), else nearest her, within reach.</summary>
        FieldMob SpellTarget(Vec2? aim, float reach)
        {
            if (aim.HasValue)
            {
                var aimed = Living.Where(m => EdgeDistance(m, PlayerPosition) <= reach && EdgeDistance(m, aim.Value) <= 4f)
                    .OrderBy(m => EdgeDistance(m, aim.Value)).FirstOrDefault();
                if (aimed != null) return aimed;
            }
            return Nearest(PlayerPosition, reach);
        }

        /// <summary>A point on the ground for an aimed spell: the aim pulled inside its range, else the nearest monster, else in front of her.</summary>
        Vec2 SpellPoint(Vec2? aim, float range)
        {
            if (aim.HasValue)
            {
                var to = aim.Value - PlayerPosition;
                return to.Length <= range ? aim.Value : PlayerPosition + to.Normalized() * range;
            }
            return Nearest(PlayerPosition, range)?.Position ?? PlayerPosition + PlayerFacing * Math.Min(range, 8f);
        }

        void Emit(FieldEventType type, string id = null, int mob = -1, float amount = 0f, Vec2 at = default, bool crit = false) =>
            _events.Add(new FieldEvent(type, id, mob, amount, at, crit));

        float Cooldown(Ability ability, float seconds) =>
            (Build.Passive(TraitEffectKind.SetCooldown, ability)?.Value ?? seconds) * (1f - Build.CooldownReduction);

        float Swing(float seconds) => Build.IsRanged ? seconds * PlayerRules.RangedSwingSlow : seconds;

        /// <summary>Why the ability cannot be used now, in words; null when it can.</summary>
        public string BlockReason(Ability ability, Vec2? aim = null)
        {
            if (PlayerDown) return "You are down";
            if (CooldownRemaining(ability) > 0f) return $"{ability} is not ready";
            if (_gcd > 0f) return "Too soon after the last skill";
            if (IsUltimateActive || _dashLeft > 0f) return "Busy";
            switch (ability)
            {
                case Ability.DoubleStrike:
                    if (Nearest(PlayerPosition, Build.IsRanged ? FieldRules.StaffReach : FieldRules.CleaveReach) == null) return "No monster in reach";
                    break;
                case Ability.Lunge:
                    if (Nearest(PlayerPosition, PlayerRules.LungeDistance) == null) return "No monster to leap at";
                    break;
                case Ability.UltimateSlash:
                    if (Nearest(PlayerPosition, PlayerRules.UltimateSlashRange) == null) return "No monster in reach";
                    break;
                case Ability.LightningBolt:
                    if (PlayerMp < PlayerRules.LightningBoltManaCost) return "Not enough mana";
                    if (SpellTarget(aim, FieldRules.SpellReach) == null) return "No monster in range";
                    break;
                case Ability.FireBolt: if (PlayerMp < PlayerRules.FireBoltManaCost) return "Not enough mana"; break;
                case Ability.Meteor: if (PlayerMp < PlayerRules.MeteorManaCost) return "Not enough mana"; break;
                case Ability.FrostField: if (PlayerMp < PlayerRules.FrostFieldManaCost) return "Not enough mana"; break;
                case Ability.Repel:
                    if (PlayerMp < PlayerRules.RepelManaCost) return "Not enough mana";
                    if (Nearest(PlayerPosition, PlayerRules.RepelRadius) == null) return "No monster close enough to push";
                    break;
                case Ability.Guard: case Ability.Evade: break;
                default: return "That is not used on the field";
            }
            return null;
        }

        public void Step(float dt, Vec2 playerPosition, FieldInput input)
        {
            if (dt <= 0f) return;
            Time += dt;
            var moved = playerPosition - PlayerPosition;
            PlayerPosition = playerPosition;
            if (input.Move.LengthSquared > 1e-6f) PlayerFacing = input.Move.Normalized();
            else if (moved.LengthSquared > 1e-6f && moved.Length < 5f) PlayerFacing = moved.Normalized();

            foreach (var key in _cooldowns.Keys.ToArray()) _cooldowns[key] = Math.Max(0f, _cooldowns[key] - dt);
            foreach (var key in _itemCooldowns.Keys.ToArray()) _itemCooldowns[key] = Math.Max(0f, _itemCooldowns[key] - dt);
            _buffs.RemoveAll(b => b.End <= Time);
            _gcd = Math.Max(0f, _gcd - dt);
            _autoTimer = Math.Max(0f, _autoTimer - dt);
            _evadeLeft = Math.Max(0f, _evadeLeft - dt);
            GuardRemaining = Math.Max(0f, GuardRemaining - dt);

            if (PlayerDown)
            {
                _wakeLeft = Math.Max(0f, _wakeLeft - dt);
                if (_wakeLeft <= 0f)
                {
                    _wakeLeft = 1e-3f;  // stays down until the caller has moved her and called Wake
                    ReadyToWake = true;
                }
            }
            else
            {
                var regen = Build.MpRegen * (Build.PassiveSkill == PassiveSkill.Meditation ? PlayerRules.MeditationRegen : 1f);
                PlayerMp = Math.Min(PlayerMaxMp, PlayerMp + regen * dt);
                if (Time - _lastFight > FieldRules.RestAfter) PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + PlayerMaxHp * FieldRules.RestHeal * dt);
                if (input.ToggleAutoAttack) AutoAttacking = !AutoAttacking;
                if (input.Ability != Ability.None) Use(input.Ability, input.Aim, input.Move);
                if (input.Item != null) UseItem(input.Item, input.Aim);
                Wielded();
                Dash(dt);
                Strikes();
                AutoAttack();
            }
            Blasts_();
            _frost.RemoveAll(f => Time >= f.Ends);
            foreach (var mob in _mobs) StepMob(mob, dt);
            Separate();
        }

        void Use(Ability ability, Vec2? aim, Vec2 move)
        {
            var reason = BlockReason(ability, aim);
            if (reason != null)
            {
                Emit(FieldEventType.AbilityRejected, reason);
                return;
            }
            _gcd = PlayerRules.GlobalCooldown;
            switch (ability)
            {
                case Ability.DoubleStrike:
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.DoubleStrikeCooldown);
                    Face(Nearest(PlayerPosition, FieldRules.StaffReach));
                    _strikes.Add((Time + (Build.IsRanged ? PlayerRules.RangedWindup : 0f), ability));
                    _strikes.Add((Time + (Build.IsRanged ? PlayerRules.RangedWindup : 0f) + Swing(PlayerRules.DoubleStrikeInterval), ability));
                    break;
                case Ability.Guard:
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.GuardCooldown);
                    GuardRemaining = PlayerRules.GuardDuration;
                    break;
                case Ability.Evade:
                {
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.EvadeCooldown);
                    var way = move.LengthSquared > 1e-6f ? move.Normalized() : PlayerFacing;
                    _dashLeft = _evadeLeft = PlayerRules.EvadeTime;
                    DashVelocity = way * (PlayerRules.EvadeDistance / PlayerRules.EvadeTime);
                    _lungeLanding = false;
                    break;
                }
                case Ability.Lunge:
                {
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.LungeCooldown);
                    var target = Nearest(PlayerPosition, PlayerRules.LungeDistance);
                    Face(target);
                    var gap = Math.Max(0f, Vec2.Distance(target.Position, PlayerPosition) - target.Def.BodyRadius - 1.2f);
                    _dashLeft = FieldRules.LungeTime;
                    DashVelocity = PlayerFacing * (gap / FieldRules.LungeTime);
                    _lungeLanding = true;
                    break;
                }
                case Ability.UltimateSlash:
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.UltimateSlashCooldown);
                    for (var i = 0; i < PlayerRules.UltimateSlashHits; i++)
                        _strikes.Add((Time + Swing(PlayerRules.UltimateSlashInterval) * (i + 1), ability));
                    break;
                case Ability.LightningBolt:
                {
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.LightningBoltCooldown);
                    PlayerMp -= PlayerRules.LightningBoltManaCost;
                    var damage = Magic(PlayerRules.LightningBoltBaseDamage, PlayerRules.LightningBoltCoefficient);
                    var target = SpellTarget(aim, FieldRules.SpellReach);
                    Face(target);
                    var struck = new List<FieldMob>();
                    for (var jump = 0; target != null && jump <= FieldRules.ChainJumps; jump++)
                    {
                        struck.Add(target);
                        Emit(FieldEventType.LightningStruck, "LightningBolt", target.Index, 0f, target.Position);
                        var from = target.Position;
                        Hurt(target, damage, "LightningBolt", canCrit: true);
                        target = Living.Where(m => !struck.Contains(m) && EdgeDistance(m, from) <= FieldRules.ChainReach)
                            .OrderBy(m => EdgeDistance(m, from)).FirstOrDefault();
                    }
                    break;
                }
                case Ability.FireBolt:
                {
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.FireBoltCooldown);
                    PlayerMp -= PlayerRules.FireBoltManaCost;
                    var at = SpellTarget(aim, FieldRules.SpellReach)?.Position ?? SpellPoint(aim, FieldRules.SpellReach);
                    FaceToward(at);
                    Call(ability, at, FieldRules.FireBoltBlast, Vec2.Distance(at, PlayerPosition) / PlayerRules.FireBoltSpeed,
                        Magic(PlayerRules.FireBoltBaseDamage, PlayerRules.FireBoltCoefficient));
                    break;
                }
                case Ability.Meteor:
                {
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.MeteorCooldown);
                    PlayerMp -= PlayerRules.MeteorManaCost;
                    var at = SpellPoint(aim, PlayerRules.MeteorRange);
                    FaceToward(at);
                    Call(ability, at, PlayerRules.MeteorRadius, PlayerRules.MeteorDelay,
                        Magic(PlayerRules.MeteorBaseDamage, PlayerRules.MeteorCoefficient));
                    break;
                }
                case Ability.FrostField:
                {
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.FrostFieldCooldown);
                    PlayerMp -= PlayerRules.FrostFieldManaCost;
                    var at = SpellPoint(aim, PlayerRules.FrostFieldRange);
                    FaceToward(at);
                    _frost.Add(new Frost { At = at, Radius = PlayerRules.FrostFieldRadius, Ends = Time + PlayerRules.FrostFieldSeconds });
                    Emit(FieldEventType.FrostLaid, "FrostField", -1, PlayerRules.FrostFieldRadius, at);
                    break;
                }
                case Ability.Repel:
                    _cooldowns[ability] = Cooldown(ability, PlayerRules.RepelCooldown);
                    PlayerMp -= PlayerRules.RepelManaCost;
                    foreach (var mob in Living.Where(m => EdgeDistance(m, PlayerPosition) <= PlayerRules.RepelRadius).ToArray())
                    {
                        var away = mob.Position - PlayerPosition;
                        var way = away.LengthSquared > 1e-6f ? away.Normalized() : PlayerFacing;
                        mob.Push = way * (PlayerRules.RepelDistance / PlayerRules.RepelSeconds);
                        mob.PushLeft = PlayerRules.RepelSeconds;
                        // A blow being wound up is broken off.
                        if (mob.State == FieldMobState.Windup) Rest(mob, 0.6f);
                        Provoke(mob);
                    }
                    Emit(FieldEventType.Repelled, "Repel", -1, PlayerRules.RepelRadius, PlayerPosition);
                    break;
            }
            _lastFight = Time;
            Emit(FieldEventType.AbilityUsed, ability.ToString(), -1, 0f, PlayerPosition);
        }

        void Face(FieldMob mob)
        {
            if (mob != null) FaceToward(mob.Position);
        }

        void FaceToward(Vec2 at)
        {
            var to = at - PlayerPosition;
            if (to.LengthSquared > 1e-6f) PlayerFacing = to.Normalized();
        }

        void Call(Ability ability, Vec2 at, float radius, float delay, float damage)
        {
            _blasts.Add(new Blast { Ability = ability, At = at, Radius = radius, Lands = Time + delay, Damage = damage });
            Emit(FieldEventType.BlastCalled, ability.ToString(), -1, delay, at);
        }

        void Dash(float dt)
        {
            if (_dashLeft <= 0f) return;
            _dashLeft = Math.Max(0f, _dashLeft - dt);
            if (_dashLeft > 0f) return;
            DashVelocity = Vec2.Zero;
            if (!_lungeLanding) return;
            _lungeLanding = false;
            // The leap lands on everything around her.
            foreach (var mob in Living.Where(m => EdgeDistance(m, PlayerPosition) <= FieldRules.LungeBlast).ToArray())
                Hurt(mob, Phys(PlayerRules.LungeCoefficient), "Lunge", canCrit: true, melee: true);
        }

        /// <summary>Every monster a swing of hers reaches now: with a blade, those close on the side she faces; with a staff, the nearest and those beside it.</summary>
        List<FieldMob> Reached()
        {
            if (Build.IsRanged)
            {
                var target = Nearest(PlayerPosition, FieldRules.StaffReach);
                return target == null ? new List<FieldMob>()
                    : Living.Where(m => m == target || EdgeDistance(m, target.Position) <= FieldRules.StaffSplash).ToList();
            }
            return Living.Where(m => EdgeDistance(m, PlayerPosition) <= FieldRules.CleaveReach
                && (EdgeDistance(m, PlayerPosition) <= 0.5f || Vec2.Dot((m.Position - PlayerPosition).Normalized(), PlayerFacing) > -0.2f)).ToList();
        }

        void Strikes()
        {
            for (var i = 0; i < _strikes.Count; i++)
            {
                if (_strikes[i].At > Time) continue;
                var ability = _strikes[i].Ability;
                _strikes.RemoveAt(i--);
                switch (ability)
                {
                    case Ability.DoubleStrike:
                        Face(Nearest(PlayerPosition, Build.IsRanged ? FieldRules.StaffReach : FieldRules.CleaveReach));
                        foreach (var mob in Reached()) Hurt(mob, Phys(PlayerRules.DoubleStrikeCoefficient), "DoubleStrike", canCrit: true, melee: true);
                        break;
                    case Ability.UltimateSlash:
                    {
                        // Each blow finds the monster in reach with the most health left, so the twelve are shared out.
                        var mob = Living.Where(m => EdgeDistance(m, PlayerPosition) <= PlayerRules.UltimateSlashRange).OrderByDescending(m => m.Hp).FirstOrDefault();
                        if (mob != null) Hurt(mob, Phys(PlayerRules.UltimateSlashCoefficient), "UltimateSlash", canCrit: true);
                        break;
                    }
                    case Ability.None:  // a staff's auto-attack landing after its wind-up
                        foreach (var mob in Reached()) Hurt(mob, Phys(PlayerRules.AutoCoefficient), "auto", canCrit: true, melee: true);
                        break;
                }
            }
        }

        void AutoAttack()
        {
            if (!AutoAttacking || _autoTimer > 0f || IsUltimateActive || _dashLeft > 0f) return;
            var target = Nearest(PlayerPosition, Build.IsRanged ? FieldRules.StaffReach : FieldRules.CleaveReach);
            if (target == null) return;
            Face(target);
            _autoTimer = Swing(PlayerRules.AutoSwing);
            _lastFight = Time;
            Emit(FieldEventType.AbilityUsed, "auto", target.Index, 0f, target.Position);
            if (Build.IsRanged) _strikes.Add((Time + PlayerRules.RangedWindup, Ability.None));
            else foreach (var mob in Reached()) Hurt(mob, Phys(PlayerRules.AutoCoefficient), "auto", canCrit: true, melee: true);
        }

        void Blasts_()
        {
            for (var i = 0; i < _blasts.Count; i++)
            {
                var blast = _blasts[i];
                if (blast.Lands > Time) continue;
                _blasts.RemoveAt(i--);
                var id = blast.Skill ?? blast.Ability.ToString();
                Emit(FieldEventType.BlastLanded, id, -1, blast.Radius, blast.At);
                foreach (var mob in Living.Where(m => EdgeDistance(m, blast.At) <= blast.Radius).ToArray())
                {
                    Hurt(mob, blast.Damage, id, canCrit: false);
                    if (blast.Bind <= 0f || !mob.Alive) continue;
                    mob.BoundLeft = Math.Max(mob.BoundLeft, blast.Bind);
                    Emit(FieldEventType.MobBound, id, mob.Index, blast.Bind, mob.Position);
                }
            }
        }

        void Hurt(FieldMob mob, float damage, string source, bool canCrit, bool melee = false)
        {
            if (!mob.Alive) return;
            var crit = canCrit && _rng.NextDouble() < Build.CritChance;
            if (crit) damage *= PlayerRules.CritMultiplier;
            mob.Hp = Math.Max(0f, mob.Hp - damage);
            _lastFight = Time;
            Emit(FieldEventType.MobDamaged, source, mob.Index, damage, mob.Position, crit);
            if (melee)
            {
                if (Build.PassiveSkill == PassiveSkill.ManaVamp) PlayerMp = Math.Min(PlayerMaxMp, PlayerMp + PlayerRules.ManaVampPerHit);
                if (Build.PassiveSkill == PassiveSkill.Momentum)
                    foreach (var key in _cooldowns.Keys.Where(k => !PlayerRules.IsUltimate(k)).ToArray())
                        _cooldowns[key] = Math.Max(0f, _cooldowns[key] - PlayerRules.MomentumSeconds);
            }
            if (mob.Hp > 0f)
            {
                Provoke(mob);
                return;
            }
            mob.State = FieldMobState.Down;
            mob.StateLeft = FieldRules.RespawnSeconds;
            mob.PushLeft = 0f;
            Emit(FieldEventType.MobDown, mob.Def.Id, mob.Index, mob.Def.Xp, mob.Position);
        }

        void Provoke(FieldMob mob)
        {
            mob.Homing = false;
            if (mob.State == FieldMobState.Wander) mob.State = FieldMobState.Chase;
        }

        void Rest(FieldMob mob, float seconds)
        {
            mob.State = FieldMobState.Recover;
            mob.StateLeft = seconds;
        }

        Vec2 Clamp(Vec2 p) => new Vec2(Math.Min(_max.X, Math.Max(_min.X, p.X)), Math.Min(_max.Y, Math.Max(_min.Y, p.Y)));

        void Walk(FieldMob mob, Vec2 to, float speed, float dt)
        {
            var way = to - mob.Position;
            if (way.LengthSquared < 1e-6f) return;
            mob.Facing = way.Normalized();
            mob.Position = Clamp(Vec2.MoveTowards(mob.Position, to, speed * dt));
        }

        void StepMob(FieldMob mob, float dt)
        {
            if (mob.State == FieldMobState.Down)
            {
                mob.StateLeft -= dt;
                if (mob.StateLeft > 0f) return;
                mob.State = FieldMobState.Wander;
                mob.Position = mob.Waypoint = mob.Home;
                mob.Hp = mob.Def.Hp;
                mob.Homing = false;
                Emit(FieldEventType.MobReturned, mob.Def.Id, mob.Index, 0f, mob.Position);
                return;
            }
            mob.Slowed = _frost.Any(f => Vec2.Distance(f.At, mob.Position) <= f.Radius);
            if (mob.PushLeft > 0f)
            {
                mob.PushLeft -= dt;
                mob.Position = Clamp(mob.Position + mob.Push * dt);
                return;
            }
            mob.BoundLeft = Math.Max(0f, mob.BoundLeft - dt);
            var speed = mob.BoundLeft > 0f ? 0f : mob.Def.Speed * (mob.Slowed ? PlayerRules.FrostFieldSlow : 1f);
            var gap = EdgeDistance(mob, PlayerPosition);
            switch (mob.State)
            {
                case FieldMobState.Wander:
                    if (mob.Homing)
                    {
                        // Walking home, it mends and takes no notice of her until it is there.
                        mob.Hp = Math.Min(mob.Def.Hp, mob.Hp + mob.Def.Hp * 0.25f * dt);
                        Walk(mob, mob.Home, mob.BoundLeft > 0f ? 0f : mob.Def.Speed, dt);
                        if (Vec2.Distance(mob.Position, mob.Home) < 1f) mob.Homing = false;
                        return;
                    }
                    if (!PlayerDown && gap <= FieldRules.Aggro)
                    {
                        mob.State = FieldMobState.Chase;
                        return;
                    }
                    mob.WaypointLeft -= dt;
                    if (mob.WaypointLeft <= 0f || Vec2.Distance(mob.Position, mob.Waypoint) < 0.5f)
                    {
                        var angle = _rng.NextDouble() * Math.PI * 2.0;
                        var far = (float)(_rng.NextDouble() * FieldRules.WanderRadius);
                        mob.Waypoint = Clamp(mob.Home + new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle)) * far);
                        mob.WaypointLeft = 3f + (float)_rng.NextDouble() * 4f;
                    }
                    Walk(mob, mob.Waypoint, speed * FieldRules.WanderPace, dt);
                    return;
                case FieldMobState.Chase:
                    if (PlayerDown || Vec2.Distance(mob.Position, mob.Home) > FieldRules.Leash)
                    {
                        mob.State = FieldMobState.Wander;
                        mob.Homing = true;
                        return;
                    }
                    if (gap <= mob.Def.Reach)
                    {
                        mob.State = FieldMobState.Windup;
                        mob.StateLeft = mob.Def.Windup;
                        mob.StrikeAt = PlayerPosition;
                        var to = PlayerPosition - mob.Position;
                        if (to.LengthSquared > 1e-6f) mob.Facing = to.Normalized();
                        Emit(FieldEventType.MobWindup, mob.Def.Id, mob.Index, mob.Def.StrikeRadius, mob.StrikeAt);
                        return;
                    }
                    Walk(mob, PlayerPosition, speed, dt);
                    return;
                case FieldMobState.Windup:
                    mob.StateLeft -= dt;
                    if (mob.StateLeft > 0f) return;
                    Emit(FieldEventType.MobStruck, mob.Def.Id, mob.Index, mob.Def.StrikeRadius, mob.StrikeAt);
                    if (!PlayerDown && Vec2.Distance(PlayerPosition, mob.StrikeAt) <= mob.Def.StrikeRadius) HurtPlayer(mob);
                    Rest(mob, mob.Def.Recover);
                    return;
                case FieldMobState.Recover:
                    mob.StateLeft -= dt;
                    if (mob.StateLeft <= 0f) mob.State = FieldMobState.Chase;
                    return;
            }
        }

        void HurtPlayer(FieldMob mob)
        {
            if (IsUntouchable)
            {
                Emit(FieldEventType.PlayerEvaded, mob.Def.Id, mob.Index, 0f, PlayerPosition);
                return;
            }
            var damage = mob.Def.Damage * _damageTaken * (1f - Build.PhysicalReduction) * (GuardRemaining > 0f ? 1f - PlayerRules.GuardReduction : 1f);
            PlayerHp = Math.Max(0f, PlayerHp - damage);
            _lastFight = Time;
            Emit(FieldEventType.PlayerDamaged, mob.Def.Id, mob.Index, damage, PlayerPosition);
            if (PlayerHp > 0f) return;
            _wakeLeft = FieldRules.WakeSeconds;
            _strikes.Clear();
            _wielded.Clear();
            _dashLeft = 0f;
            DashVelocity = Vec2.Zero;
            Emit(FieldEventType.PlayerDown, mob.Def.Id, mob.Index, 0f, PlayerPosition);
        }

        /// <summary>Monsters do not stand inside one another.</summary>
        void Separate()
        {
            for (var i = 0; i < _mobs.Count; i++)
            for (var j = i + 1; j < _mobs.Count; j++)
            {
                var a = _mobs[i];
                var b = _mobs[j];
                if (!a.Alive || !b.Alive) continue;
                var apart = b.Position - a.Position;
                var need = a.Def.BodyRadius + b.Def.BodyRadius;
                var d = apart.Length;
                if (d >= need) continue;
                var way = d > 1e-4f ? apart * (1f / d) : new Vec2(1f, 0f);
                var half = (need - d) * 0.5f;
                a.Position = Clamp(a.Position - way * half);
                b.Position = Clamp(b.Position + way * half);
            }
        }
    }
}
