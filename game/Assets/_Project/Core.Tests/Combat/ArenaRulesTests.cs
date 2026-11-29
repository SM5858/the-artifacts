using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;
using static TheArtifacts.Core.Tests.Combat.CombatTestUtil;

namespace TheArtifacts.Core.Tests.Combat
{
    /// <summary>
    /// The fight's added challenge [DECIDED 2026-11-28 by the student]: phase two (Combat Spec 4.10), the closing rift
    /// (4.11), each Guardian's gimmick (4.9), and the campus structures inside the arena (4.12).
    /// </summary>
    public class ArenaRulesTests
    {
        static readonly GuardianProfile Plain = new GuardianProfile { Id = "plain", Type = CreatureType.Beast, BodyRadius = 1.8f };

        static CombatSim PlainSim(params string[] skills) =>
            new CombatSim(PrototypeContent.GearedBuild, new GuardianSetup("T1", skills, "steady"), seed: 1, Plain);

        static void SetGuardianHp(CombatSim sim, float hp) =>
            typeof(CombatSim).GetProperty(nameof(CombatSim.GuardianHp)).GetSetMethod(true).Invoke(sim, new object[] { hp });

        static PlayerInput Toward(CombatSim s, Vec2 p) => new PlayerInput((p - s.PlayerPosition).Normalized());

        // ---------- Phase two ----------

        [Test]
        public void Enraged_AtHalfHp_TellsAreShorter_AndASecondSkillIsChained()
        {
            var sim = PlainSim("fury", "slam");
            var slam = PrototypeContent.Skill("slam");
            var calm = sim.TellFor(slam);
            SetGuardianHp(sim, sim.GuardianMaxHp * 0.4f);
            Assert.That(sim.IsEnraged);
            Assert.That(sim.TellFor(slam), Is.EqualTo(System.Math.Max(slam.MinTell, calm * GuardianRules.EnragedTellScale)).Within(1e-4));

            RunFor(sim, 14f, s => Toward(s, new Vec2(0f, -18f)));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.Enraged));
            var tells = sim.Events.Where(e => e.Type == CombatEventType.TellStarted).ToArray();
            Assert.That(tells.Length, Is.GreaterThanOrEqualTo(2));
            // The first pick and the skill chained after it come within one cadence, and differ.
            Assert.That(tells[1].Id, Is.Not.EqualTo(tells[0].Id));
            Assert.That(tells[1].Time - tells[0].Time, Is.LessThan(GuardianStrategy.Create("steady").Interval));
        }

        // ---------- The closing rift ----------

        [Test]
        public void Rift_ClosesAfterAMinute_PushingInAndBurningWhoeverTouchesIt()
        {
            var sim = PlainSim("fury", "bind");
            RunFor(sim, GuardianRules.RiftCloseStart - 1f, s => Toward(s, new Vec2(0f, -30f)));
            Assert.That(sim.ArenaRadiusNow, Is.EqualTo(GuardianRules.ArenaRadius));
            Assert.That(sim.Events.Any(e => e.Id == "rift"), Is.False);

            RunFor(sim, 11f, s => Toward(s, new Vec2(0f, -30f)));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.RiftClosing));
            Assert.That(sim.ArenaRadiusNow, Is.LessThan(GuardianRules.ArenaRadius - 1f));
            Assert.That(sim.PlayerPosition.Length, Is.LessThanOrEqualTo(sim.ArenaRadiusNow + 1e-3f));
            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "rift"), Is.GreaterThan(5));
        }

        [Test]
        public void Rift_StopsAtItsSmallestRadius()
        {
            var sim = PlainSim("fury", "bind");
            RunFor(sim, 300f, s => new PlayerInput(Vec2.Zero, Ability.Guard));
            var expected = System.Math.Max(GuardianRules.RiftMinRadius,
                GuardianRules.ArenaRadius - (sim.Time - GuardianRules.RiftCloseStart) * GuardianRules.RiftCloseSpeed);
            Assert.That(sim.Time, Is.GreaterThan(GuardianRules.RiftCloseStart + 20f));
            Assert.That(sim.ArenaRadiusNow, Is.EqualTo(expected).Within(1e-3));
            Assert.That(sim.ArenaRadiusNow, Is.GreaterThanOrEqualTo(GuardianRules.RiftMinRadius));
        }

        // ---------- Gimmicks ----------

        [Test]
        public void AlmaMater_WardRisesWhenTheOwlPeeksOut_AndStrikingTheOwlBreaksIt()
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1, PrototypeContent.GuardianById("alma_mater"));
            var owl = sim.Guardian.WeakPoints[0];
            Engage(sim);
            RunUntil(sim, s => s.Time >= owl.FirstAppearance - 0.5f, 30f, s => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized() * 0.01f));
            Assert.That(sim.IsWarded, Is.False);
            RunUntil(sim, s => s.Time >= owl.FirstAppearance + 0.3f, 5f, s => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized() * 0.01f));
            Assert.That(sim.IsWarded);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.Ward && e.Id == "ward"));

            // Close in (a skill may have knocked her off) and strike the owl once she is free to.
            PlayerInput close(CombatSim s) => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized() * (s.DistanceToGuardian > 2.6f ? 1f : 0.01f));
            RunUntil(sim, s => s.DistanceToGuardian <= 2.6f && !s.IsCommitted && s.BlockReason(Ability.DoubleStrike, "owl") == null, 2.5f, close);
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.DoubleStrike, target: "owl"));
            RunUntil(sim, s => !s.IsCommitted, 2f);
            Assert.That(sim.IsWarded, Is.False);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.Ward && e.Id == "ward_broken"));
        }

        [Test]
        public void ColumbiaLion_RoarsThenPounces()
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", new[] { "fury", "bind" }, "steady"), seed: 1,
                PrototypeContent.GuardianById("columbia_lion"));
            RunFor(sim, GuardianRules.FirstRoar + 6f, s => Toward(s, new Vec2(0f, -18f)));
            var tells = sim.Events.Where(e => e.Type == CombatEventType.TellStarted).Select(e => e.Id).ToList();
            var roar = tells.IndexOf("lion_roar");
            Assert.That(roar, Is.GreaterThanOrEqualTo(0));
            Assert.That(tells[roar + 1], Is.EqualTo("lion_pounce"));
            var at = sim.Events.First(e => e.Type == CombatEventType.TellStarted && e.Id == "lion_roar").Time;
            Assert.That(at, Is.EqualTo(GuardianRules.FirstRoar).Within(1f));
        }

        [Test]
        public void BookKeeper_LeavesFireUnderThePlayer_WhichBurnsAfterItsWarning()
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", new[] { "fury", "bind" }, "steady"), seed: 1,
                PrototypeContent.GuardianById("book_keeper"));
            RunUntil(sim, s => s.Fires.Count > 0, GuardianRules.FirstFire + 3f);
            Assert.That(sim.Fires.Count, Is.EqualTo(1));
            var fire = sim.Fires[0];
            Assert.That(Vec2.Distance(fire.Position, sim.PlayerPosition), Is.LessThan(0.5f));
            Assert.That(fire.BurnsFrom, Is.EqualTo(sim.Time + GuardianRules.FireIgnite).Within(0.1f));

            RunFor(sim, GuardianRules.FireIgnite + 1.2f);
            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "spreading_fire"), Is.GreaterThanOrEqualTo(2));
        }

        // ---------- Structures in the arena ----------

        [Test]
        public void Structures_BlockThePlayer()
        {
            var sim = PlainSim("fury", "bind");
            sim.SetObstacles(new[] { (new Vec2(-3f, -8f), new Vec2(3f, -6f)) });
            RunFor(sim, 0.6f, _ => new PlayerInput(new Vec2(0f, 1f)));
            Assert.That(sim.PlayerPosition.Y, Is.LessThanOrEqualTo(-8f - GuardianRules.PlayerRadius + 1e-3f));
        }

        [Test]
        public void Structures_TheStartIsMovedOutOfOne()
        {
            var sim = PlainSim("fury", "bind");
            sim.SetObstacles(new[] { (new Vec2(-2f, -14f), new Vec2(2f, -10f)) });
            Assert.That(sim.PlayerPosition.Length, Is.EqualTo(GuardianRules.StartDistance).Within(1e-3));
            Assert.That(System.Math.Abs(sim.PlayerPosition.X), Is.GreaterThan(2f));
        }

        [Test]
        public void Structures_TwoFireBoltsBreakOne_AndTheBoltsBurstOnIt()
        {
            var sim = PlainSim("fury", "bind");
            sim.SetObstacles(new[] { (new Vec2(4f, -13f), new Vec2(6f, -11f)) });
            var aim = new PlayerInput(Vec2.Zero, Ability.FireBolt, aim: new Vec2(5f, -12f));
            sim.Step(Dt, aim);
            RunFor(sim, 1f);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.ObstacleDamaged));
            Assert.That(sim.Obstacles[0].IsBroken, Is.False);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "fire_bolt"), Is.False);

            RunUntil(sim, s => s.CooldownRemaining(Ability.FireBolt) <= 0f && s.GcdRemaining <= 0f, 10f);
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.FireBolt, aim: sim.Obstacles[0].Min + new Vec2(1f, 1f)));
            RunFor(sim, 1f);
            Assert.That(sim.Obstacles[0].IsBroken);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.ObstacleBroken));
        }

        [Test]
        public void Structures_AGuardianSkillSmashesThem()
        {
            var sim = PlainSim("slam", "fury");
            // Beside its path to her, inside its Slam once it stops in front of her.
            sim.SetObstacles(new[] { (new Vec2(3f, -8f), new Vec2(4f, -7f)) });
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.TellStarted), 15f);
            Assert.That(sim.Obstacles[0].IsBroken, Is.False);
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.SkillHit || e.Type == CombatEventType.SkillMissed), 5f);
            Assert.That(sim.Obstacles[0].IsBroken);
        }
    }
}
