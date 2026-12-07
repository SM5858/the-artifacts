using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;

namespace TheArtifacts.Core.Tests.Combat
{
    /// <summary>
    /// A bot that fights from range with spells, for comparing a caster's numbers with the melee bot's (2026-12-06):
    /// it keeps its distance, steps out of telegraphs as <see cref="TestBot"/> does, never auto-attacks, and casts
    /// Meteor while the Guardian is busy with a skill, Fire Bolt whenever it can, and Mana Bolt with what mana is
    /// left. A share of its aimed spells (Fire Bolt, Meteor) is aimed badly and misses. Not a playtest.
    /// </summary>
    static class CasterBot
    {
        static readonly Vec2[] Directions = Enumerable.Range(0, 16)
            .Select(i => new Vec2((float)Math.Cos(i * Math.PI / 8), (float)Math.Sin(i * Math.PI / 8))).ToArray();
        const float Near = 9f, Far = 15f;

        public static CombatSim Play(PlayerBuild build, GuardianSetup setup, int seed, float reactionTime, float missChance,
            float aimSkill, GuardianProfile guardian = null, float maxSeconds = 600f, bool meteor = true)
        {
            var sim = new CombatSim(build, setup, seed, guardian);
            var rng = new Random(seed * 7919 + 17);
            var seen = new HashSet<Telegraph>();
            var missed = new HashSet<Telegraph>();
            CombatTestUtil.RunFor(sim, maxSeconds, s =>
            {
                foreach (var t in s.ActiveTelegraphs)
                    if (seen.Add(t) && rng.NextDouble() < missChance) missed.Add(t);
                return Decide(s, reactionTime, missed, aimSkill, rng, meteor);
            });
            return sim;
        }

        static PlayerInput Decide(CombatSim sim, float reactionTime, ISet<Telegraph> missed, float aimSkill, Random rng, bool meteor)
        {
            var pos = sim.PlayerPosition;
            var threats = sim.ActiveTelegraphs
                .Where(t => t.Area != null && sim.Time - (t.HitTime - t.Tell) >= reactionTime && !missed.Contains(t)).ToArray();
            bool Danger(Vec2 p) => threats.Any(t => t.Area.Contains(p));
            var away = (pos - sim.GuardianPosition).Normalized();

            var move = Vec2.Zero;
            var act = Ability.None;
            if (Danger(pos))
            {
                // The direction that leaves every telegraph soonest; of equals, the one farthest from the Guardian.
                var bestTime = float.MaxValue;
                var bestDist = float.MinValue;
                foreach (var dir in Directions)
                    for (var t = 0.05f; t <= 2f; t += 0.05f)
                    {
                        var p = pos + dir * (PlayerRules.RunSpeed * t);
                        if (Danger(p)) continue;
                        var d = Vec2.Distance(p, sim.GuardianPosition);
                        if (t < bestTime - 1e-4f || (Math.Abs(t - bestTime) < 1e-4f && d > bestDist)) { move = dir; bestTime = t; bestDist = d; }
                        break;
                    }
                var nextHit = threats.Where(t => t.Area.Contains(pos)).Min(t => t.HitTime) - sim.Time;
                if ((bestTime > nextHit || sim.IsRooted) && sim.BlockReason(Ability.Evade) == null) return new PlayerInput(move, Ability.Evade);
            }
            else if (sim.DistanceToGuardian < Near && !Danger(pos + away * (PlayerRules.RunSpeed * CombatTestUtil.Dt))) move = away;
            else if (sim.DistanceToGuardian > Far) move = -away;

            static SkillBarSlot CharmSlot(CombatSim s)
            {
                for (var n = 1; n <= PlayerRules.SkillBarSize; n++)
                    if (s.ArtifactAt((SkillBarSlot)n)?.Id == PrototypeContent.CharmId && s.ArtifactSkillBlockReason((SkillBarSlot)n) == null) return (SkillBarSlot)n;
                return SkillBarSlot.None;
            }
            // An aimed spell goes where the Guardian stands, or, aimed badly, well to one side of it.
            Vec2 Aim()
            {
                if (rng.NextDouble() < aimSkill) return sim.GuardianPosition;
                var side = new Vec2(-away.Y, away.X) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                return sim.GuardianPosition + side * (sim.Guardian.BodyRadius + PlayerRules.MeteorRadius + 2f);
            }
            var busy = sim.Phase == GuardianPhase.Tell || sim.Phase == GuardianPhase.Recovery;
            if (meteor && busy && sim.BlockReason(Ability.Meteor) == null) act = Ability.Meteor;
            else if (sim.BlockReason(Ability.FireBolt) == null) act = Ability.FireBolt;
            // The Hunter's Charm's Mana Bolt, whenever it is ready (it costs nothing).
            var charm = act == Ability.None ? CharmSlot(sim) : SkillBarSlot.None;
            return new PlayerInput(move, act, charm, aim: act == Ability.FireBolt || act == Ability.Meteor ? Aim() : (Vec2?)null);
        }
    }

    public class CasterBotTests
    {
        static float Dealt(CombatSim sim) => sim.Events.Where(e => e.Type == CombatEventType.GuardianDamaged).Sum(e => e.Amount);

        /// <summary>
        /// The caster beside the fighter, at each tier's fallback-like setup on the Bronze Lion: damage a second, and
        /// how the fight ended. Printed as MAGIC lines. The fighter wears the starter blade and has Momentum; the caster
        /// holds a staff and has Meditation. Dodging: a 0.6 s reaction, 30% of telegraphs missed.
        /// </summary>
        [Test]
        public void Report_CasterBesideFighter()
        {
            var lion = PrototypeContent.GuardianById("columbia_lion");
            var builds = new (string name, bool caster, string[] items)[]
            {
                ("fighter_starter", false, new[] { "hunters_dagger", "hunters_vest", "hunters_boots", "hunters_charm" }),
                ("caster_starter", true, new[] { "hunters_staff", "hunters_vest", "hunters_boots", "hunters_charm" }),
                ("fighter_fang_robe", false, new[] { "columbia_lions_fang", "columbia_blue_robe", "hunters_boots", "hunters_charm" }),
                ("caster_scholar_staff", true, new[] { "staff_of_alma_mater", "hunters_vest", "hunters_boots", "hunters_charm" }),
            };
            TestContext.WriteLine("MAGIC|build|tier|aim|outcome|seconds|dps|hp_left|meteor_hits|meteor_casts|fire_hits|fire_casts|mp_end");
            foreach (var (name, caster, items) in builds)
            foreach (var tier in new[] { "T1", "T2", "T3" })
            foreach (var aim in caster ? new[] { 1f, 0.7f, 0.5f } : new[] { 1f })
            {
                var setup = new GuardianSetup(tier, new[] { "cleave", "maul", "charge", "fury" }, "steady");
                float seconds = 0f, dps = 0f, hp = 0f, mp = 0f;
                int wins = 0, meteorHits = 0, meteorCasts = 0, fireHits = 0, fireCasts = 0;
                const int Seeds = 5;
                for (var seed = 1; seed <= Seeds; seed++)
                {
                    var build = PrototypeContent.Build(items).With(caster ? PassiveSkill.Meditation : PassiveSkill.Momentum);
                    var sim = caster ? CasterBot.Play(build, setup, seed, 0.6f, 0.3f, aim, lion)
                        : TestBot.Play(build, setup, seed, 0.6f, guardian: lion, missChance: 0.3f);
                    Assert.That(sim.Outcome, Is.Not.EqualTo(CombatOutcome.Ongoing), "every fight must end");
                    if (sim.Outcome == CombatOutcome.Win) wins++;
                    seconds += sim.Time; dps += Dealt(sim) / sim.Time; hp += sim.PlayerHp / sim.PlayerMaxHp; mp += sim.PlayerMp;
                    meteorHits += sim.Events.Count(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "meteor");
                    meteorCasts += sim.Events.Count(e => e.Type == CombatEventType.AbilityUsed && e.Id == "Meteor");
                    fireHits += sim.Events.Count(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "fire_bolt");
                    fireCasts += sim.Events.Count(e => e.Type == CombatEventType.AbilityUsed && e.Id == "FireBolt");
                }
                TestContext.WriteLine(string.Join("|", "MAGIC", name, tier, aim.ToString("0.0"), $"{wins}/{Seeds}", (seconds / Seeds).ToString("0"),
                    (dps / Seeds).ToString("0.0"), (hp / Seeds).ToString("0.00"), meteorHits, meteorCasts, fireHits, fireCasts, (mp / Seeds).ToString("0")));
            }
        }
    }
}
