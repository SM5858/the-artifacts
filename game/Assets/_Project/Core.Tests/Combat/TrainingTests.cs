using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using static TheArtifacts.Core.Tests.Combat.CombatTestUtil;

namespace TheArtifacts.Core.Tests.Combat
{
    /// <summary>The training fight (the tutorial): what its lessons control in the fight.</summary>
    public class TrainingTests
    {
        static CombatSim Training(TrainingRules rules) =>
            new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.TrainingSetup, seed: 1, PrototypeContent.TrainingGuardian) { Training = rules };

        /// <summary>Stays on the Guardian and cuts whenever Double Strike is ready.</summary>
        static PlayerInput Attack(CombatSim s) =>
            new PlayerInput(s.DistanceToGuardian > 2f ? (s.GuardianPosition - s.PlayerPosition).Normalized() : Vec2.Zero, Ability.DoubleStrike);

        [Test]
        public void TheOpponent_IsNotAGuardianOfTheGame_AndIsFarWeakerThanOne()
        {
            Assert.That(PrototypeContent.Guardians.Select(g => g.Id), Has.No.Member(PrototypeContent.TrainingGuardian.Id));
            var sim = Training(new TrainingRules());
            Assert.That(sim.GuardianMaxHp, Is.LessThan(PrototypeContent.Tier("T1").MaxHp * 0.5f));
            Assert.That(sim.Guardian.LootPool, Is.Empty);
        }

        [Test]
        public void HeldGuardian_NeitherMovesNorAttacks_UntilItIsLetGo()
        {
            var rules = new TrainingRules { GuardianHolds = true };
            var sim = Training(rules);
            var start = sim.GuardianPosition;

            RunFor(sim, 30f);

            Assert.That(sim.GuardianPosition, Is.EqualTo(start));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.TellStarted), Is.False);
            Assert.That(sim.PlayerHp, Is.EqualTo(sim.PlayerMaxHp));

            rules.GuardianHolds = false;
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.TellStarted), 15f);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.TellStarted), Is.True, "let go, it fights as its setup says");
        }

        [Test]
        public void CastNow_StartsTheSkillWhileHeld_AndOnlyWhenItIsFree()
        {
            var sim = Training(new TrainingRules { GuardianHolds = true });
            RunFor(sim, 1f);

            Assert.That(sim.CastNow("slam"), Is.True);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Tell));
            Assert.That(sim.CurrentSkill.Id, Is.EqualTo("slam"));
            Assert.That(sim.CastNow("slam"), Is.False, "it is already casting");

            RunUntil(sim, s => s.Phase == GuardianPhase.Idle, 10f);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle), "after its recovery it is held again");
            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.TellStarted), Is.EqualTo(1));
        }

        [Test]
        public void CastNow_DoesNothingInARealFight()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T1", "steady", "slam");
            Assert.That(sim.CastNow("slam"), Is.False);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle));
        }

        [Test]
        public void HealthFloors_KeepBothAlive_UntilTheyAreLowered()
        {
            var rules = new TrainingRules { GuardianHolds = true, GuardianHpFloor = 300f, PlayerHpFloor = 1f };
            var sim = Training(rules);
            Engage(sim);

            RunUntil(sim, s => s.GuardianHp <= 300f, 300f, Attack);
            RunFor(sim, 5f, Attack);
            Assert.That(sim.GuardianHp, Is.EqualTo(300f));
            Assert.That(sim.Outcome, Is.EqualTo(CombatOutcome.Ongoing));

            // Standing in every attack cannot kill her either.
            rules.GuardianHolds = false;
            RunFor(sim, 120f);
            Assert.That(sim.PlayerHp, Is.GreaterThanOrEqualTo(1f));
            Assert.That(sim.Outcome, Is.EqualTo(CombatOutcome.Ongoing));

            rules.GuardianHpFloor = 0f;
            RunUntil(sim, s => s.Outcome != CombatOutcome.Ongoing, 120f, Attack);
            Assert.That(sim.Outcome, Is.EqualTo(CombatOutcome.Win));
        }

        [Test]
        public void InTraining_TheGuardianIsNeverEnraged_AndTheRiftStaysOpen()
        {
            var sim = Training(new TrainingRules { GuardianHolds = true, GuardianHpFloor = 100f });
            Engage(sim);
            RunFor(sim, GuardianRules.RiftCloseStart + 30f, Attack);

            Assert.That(sim.GuardianHp, Is.LessThan(sim.GuardianMaxHp * GuardianRules.EnrageAtHpShare));
            Assert.That(sim.IsEnraged, Is.False);
            Assert.That(sim.ArenaRadiusNow, Is.EqualTo(sim.ArenaRadius));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.Enraged || e.Type == CombatEventType.RiftClosing), Is.False);
        }

        [Test]
        public void AWalkingGuardian_FollowsHer_ButNeverAttacks()
        {
            var sim = Training(new TrainingRules { GuardianHolds = true, GuardianWalks = true });
            var start = sim.GuardianPosition;

            RunFor(sim, 20f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));

            Assert.That(Vec2.Distance(sim.GuardianPosition, start), Is.GreaterThan(5f));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.TellStarted), Is.False);
            Assert.That(sim.PlayerHp, Is.EqualTo(sim.PlayerMaxHp));
        }

        [Test]
        public void TheSpellLessons_GiveManaBackFaster_AndShortenCooldowns()
        {
            var sim = Training(new TrainingRules { GuardianHolds = true, ExtraMpRegen = 8f, CooldownScale = 0.3f });
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.FireBolt, aim: sim.GuardianPosition));
            var mp = sim.PlayerMp;

            Assert.That(sim.CooldownRemaining(Ability.FireBolt), Is.EqualTo(PlayerRules.FireBoltCooldown * 0.3f).Within(0.3f));
            RunFor(sim, 1f);
            Assert.That(sim.PlayerMp - mp, Is.EqualTo(PlayerRules.MpRegenPerSecond + 8f).Within(0.3f));
        }
    }
}
