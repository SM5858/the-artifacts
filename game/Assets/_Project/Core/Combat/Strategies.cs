using System;
using System.Collections.Generic;
using System.Linq;

namespace TheArtifacts.Core.Combat
{
    /// <summary>What a strategy may look at when choosing the next skill.</summary>
    public readonly struct StrategyContext
    {
        public readonly IReadOnlyList<string> SkillIds;
        public readonly float DistanceToPlayer;
        public readonly Random Rng;

        public StrategyContext(IReadOnlyList<string> skillIds, float distanceToPlayer, Random rng)
        {
            SkillIds = skillIds;
            DistanceToPlayer = distanceToPlayer;
            Rng = rng;
        }
    }

    /// <summary>
    /// Decides only when and which skill the Guardian uses (Combat Spec 4.3).
    /// Tells, damage, and recovery belong to the skill and never change.
    /// </summary>
    public abstract class GuardianStrategy
    {
        /// <summary>Seconds from one skill start to the next.</summary>
        public abstract float Interval { get; }

        /// <summary>Skills to use now, in order (two for Combo, otherwise one).</summary>
        public abstract IReadOnlyList<string> Pick(StrategyContext ctx);

        /// <summary>Gap between the first skill's recovery and the second skill's tell (Combo).</summary>
        public const float ComboGap = 0.5f;

        public static GuardianStrategy Create(string id)
        {
            switch (id)
            {
                case "steady": return new Steady();
                case "aggressive": return new Aggressive();
                case "combo": return new Combo();
                case "reactive": return new Reactive();
                default: throw new ArgumentException($"Unknown strategy '{id}'.");
            }
        }

        static bool Direct(GuardianSkillDef s) =>
            s != null && ((s.Shape == AreaShape.Cone && s.AngleDegrees <= 90f) || (s.Shape == AreaShape.Line && !s.Stays));
        static bool Reaches(GuardianSkillDef s) => s.Shape == AreaShape.Line || s.Shape == AreaShape.CirclesOnPlayer;
        /// <summary>A ring with her inside its hole (her distance from the Guardian's body is under its inner radius): it cannot touch her where she stands.</summary>
        public static bool Spares(GuardianSkillDef s, float distance) => s != null && s.Shape == AreaShape.Ring && distance < s.InnerRadius;

        static bool Surrounds(GuardianSkillDef s) =>
            s.Shape == AreaShape.Circle || s.Shape == AreaShape.Ring || (s.Shape == AreaShape.Cone && s.AngleDegrees > 90f);

        sealed class Steady : GuardianStrategy
        {
            int _next;
            public override float Interval => 5f;

            public override IReadOnlyList<string> Pick(StrategyContext ctx)
            {
                var id = ctx.SkillIds[_next % ctx.SkillIds.Count];
                _next++;
                return new[] { id };
            }
        }

        sealed class Aggressive : GuardianStrategy
        {
            const int FavoredWeight = 3;
            public override float Interval => 3.8f;

            public override IReadOnlyList<string> Pick(StrategyContext ctx)
            {
                // It favours its quick, direct blows: a narrow cone (a cleave) and a rush (a charge).
                var weighted = ctx.SkillIds
                    .SelectMany(id => Enumerable.Repeat(id, Direct(PrototypeContent.Skill(id)) ? FavoredWeight : 1))
                    .ToArray();
                return new[] { weighted[ctx.Rng.Next(weighted.Length)] };
            }
        }

        sealed class Combo : GuardianStrategy
        {
            int _next;
            public override float Interval => 7.5f;

            int _nextControl, _nextFollow;

            public override IReadOnlyList<string> Pick(StrategyContext ctx)
            {
                // With crowd control in the set, each combo leads with it (a slow or a root) and follows with a damaging
                // skill, so the second hit is hard to escape without Evade [DECIDED 2026-11-28].
                var control = ctx.SkillIds.Where(id => PrototypeContent.Skill(id)?.IsCrowdControl == true).ToArray();
                var follow = ctx.SkillIds.Where(id => PrototypeContent.Skill(id) is { } s && !s.IsCrowdControl && s.BaseDamage > 0f).ToArray();
                if (control.Length > 0 && follow.Length > 0)
                    return new[] { control[_nextControl++ % control.Length], follow[_nextFollow++ % follow.Length] };

                var first = ctx.SkillIds[_next % ctx.SkillIds.Count];
                var second = ctx.SkillIds[(_next + 1) % ctx.SkillIds.Count];
                _next += 2;
                return new[] { first, second };
            }
        }

        sealed class Reactive : GuardianStrategy
        {
            const float FarDistance = 8f;
            int _fallback;
            public override float Interval => 4.6f;

            public override IReadOnlyList<string> Pick(StrategyContext ctx)
            {
                // Far from her, the skills that reach her wherever she is (a line, circles laid on her); close, the ones
                // around itself (a circle, a ring, a wide cone).
                var far = ctx.DistanceToPlayer > FarDistance;
                // A ring is no answer to her standing in its hole: close in, the skills around itself are those that reach her there.
                var available = ctx.SkillIds.Where(id => PrototypeContent.Skill(id) is { } s && (far ? Reaches(s) : Surrounds(s) && !Spares(s, ctx.DistanceToPlayer))).ToArray();
                if (available.Length > 0)
                    return new[] { available[ctx.Rng.Next(available.Length)] };

                // None of the preferred skills are in this setup: rotate through what it has.
                var id = ctx.SkillIds[_fallback % ctx.SkillIds.Count];
                _fallback++;
                return new[] { id };
            }
        }
    }
}
