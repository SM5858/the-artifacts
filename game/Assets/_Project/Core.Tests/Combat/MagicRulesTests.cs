using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using static TheArtifacts.Core.Tests.Combat.CombatTestUtil;

namespace TheArtifacts.Core.Tests.Combat
{
    /// <summary>The passive skill, mana regeneration from items, and Meteor (Combat Spec 3.2, 2026-12-06).</summary>
    public class MagicRulesTests
    {
        static CombatSim Fight(PlayerBuild build) => Sim(build, "T1", "steady", "cleave");

        // ---------- Mana regeneration ----------

        [Test]
        public void AStaffRegeneratesMana_AndMeditationAddsHalfAgainToAllOfIt()
        {
            Assert.That(PrototypeContent.StarterBuild.MpRegen, Is.EqualTo(PlayerRules.MpRegenPerSecond));
            Assert.That(PrototypeContent.Build("hunters_staff").MpRegen, Is.EqualTo(4f), "her own 2 and the staff's 2");
            Assert.That(PrototypeContent.Build("staff_of_alma_mater").MpRegen, Is.EqualTo(5f));
            Assert.That(PrototypeContent.Build("hunters_staff").IsRanged, "held and swung as a staff");

            var plain = Fight(PrototypeContent.Build("hunters_staff"));
            var meditating = Fight(PrototypeContent.Build("hunters_staff").With(PassiveSkill.Meditation));
            Assert.That(plain.MpRegen, Is.EqualTo(4f));
            Assert.That(meditating.MpRegen, Is.EqualTo(6f));

            Use(meditating, Ability.FireBolt);
            var mp = meditating.PlayerMp;
            RunFor(meditating, 2f);
            Assert.That(meditating.PlayerMp - mp, Is.EqualTo(12f).Within(0.2f), "6 MP a second");
        }

        // ---------- Passive skills on a melee hit ----------

        [Test]
        public void ManaVamp_GivesManaForEachMeleeHitThatLands()
        {
            var sim = Fight(PrototypeContent.StarterBuild.With(PassiveSkill.ManaVamp));
            Engage(sim);
            Use(sim, Ability.LightningBolt);
            RunFor(sim, PlayerRules.GlobalCooldown + 0.1f);
            var mp = sim.PlayerMp;
            var time = sim.Time;

            Use(sim, Ability.DoubleStrike);
            RunFor(sim, PlayerRules.DoubleStrikeInterval + 0.1f);

            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "double_strike"), Is.EqualTo(2));
            var regenerated = (sim.Time - time) * sim.MpRegen;
            Assert.That(sim.PlayerMp - mp - regenerated, Is.EqualTo(2f * PlayerRules.ManaVampPerHit).Within(0.05f), "both cuts");

            var without = Fight(PrototypeContent.StarterBuild);
            Engage(without);
            Use(without, Ability.LightningBolt);
            RunFor(without, PlayerRules.GlobalCooldown + 0.1f);
            mp = without.PlayerMp;
            time = without.Time;
            Use(without, Ability.DoubleStrike);
            Assert.That(without.PlayerMp - mp, Is.EqualTo((without.Time - time) * without.MpRegen).Within(0.05f), "no passive, no mana from a hit");
        }

        [Test]
        public void Momentum_TakesHalfASecondOffRunningCooldowns_ButNotAnUltimates()
        {
            var sim = Fight(PrototypeContent.StarterBuild.With(PassiveSkill.Momentum));
            Engage(sim);
            Use(sim, Ability.Meteor);
            RunFor(sim, PlayerRules.GlobalCooldown + 0.1f);
            Use(sim, Ability.FireBolt);
            RunFor(sim, PlayerRules.GlobalCooldown + 0.1f);
            var fire = sim.CooldownRemaining(Ability.FireBolt);
            var meteor = sim.CooldownRemaining(Ability.Meteor);
            Assert.That(fire, Is.GreaterThan(1f));

            Use(sim, Ability.DoubleStrike);  // its first cut lands at once

            Assert.That(fire - sim.CooldownRemaining(Ability.FireBolt), Is.EqualTo(Dt + PlayerRules.MomentumSeconds).Within(1e-3));
            Assert.That(meteor - sim.CooldownRemaining(Ability.Meteor), Is.EqualTo(Dt).Within(1e-3), "an ultimate's cooldown is left alone");
        }

        // ---------- Meteor ----------

        [Test]
        public void Meteor_IsAnUltimate_AndFallsAfterItsDelayOnTheMarkedSpot()
        {
            Assert.That(PlayerRules.IsUltimate(Ability.Meteor));
            var sim = Fight(PrototypeContent.StarterBuild);
            Engage(sim);
            var spot = sim.GuardianPosition;

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.Meteor, aim: spot));

            Assert.That(sim.PlayerMp, Is.EqualTo(100f - PlayerRules.MeteorManaCost).Within(0.1f));
            Assert.That(sim.CooldownRemaining(Ability.Meteor), Is.EqualTo(PlayerRules.MeteorCooldown).Within(0.1f));
            var fall = sim.Meteors.Single();
            Assert.That(Vec2.Distance(fall.Position, spot), Is.LessThan(1e-3f));
            Assert.That(fall.HitTime - fall.PlacedAt, Is.EqualTo(PlayerRules.MeteorDelay).Within(1e-3));
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "meteor"), Is.Zero, "nothing until it lands");

            RunUntil(sim, s => s.Meteors.Count == 0, PlayerRules.MeteorDelay + 0.2f);

            // Intelligence 40, a bare T1 Guardian (no Res): one blow as heavy as Ultimate Slash's twelve.
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "meteor"), Is.EqualTo(PlayerRules.MeteorBaseDamage + PlayerRules.MeteorCoefficient * 40f).Within(1e-2));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.MeteorLanded));
            Assert.That(sim.Burning.Single().Until - sim.Time, Is.EqualTo(PlayerRules.MeteorBurnSeconds).Within(0.1f));

            // The ground burns: the Guardian standing on it keeps taking fire.
            RunFor(sim, PlayerRules.MeteorBurnTick + 0.1f);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "meteor_burn"), Is.EqualTo(PlayerRules.MeteorBurnCoefficient * 40f).Within(1e-2));
            RunFor(sim, PlayerRules.MeteorBurnSeconds);
            Assert.That(sim.Burning, Is.Empty);
        }

        [Test]
        public void Meteor_MarkedWhereTheGuardianIsNot_Misses_AndIsNeverFartherThanItsRange()
        {
            var sim = Fight(PrototypeContent.StarterBuild);
            var far = sim.PlayerPosition + new Vec2(60f, 0f);

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.Meteor, aim: far));
            var fall = sim.Meteors.Single();
            Assert.That(Vec2.Distance(fall.Position, sim.PlayerPosition), Is.EqualTo(PlayerRules.MeteorRange).Within(0.2f));
            RunUntil(sim, s => s.Meteors.Count == 0, PlayerRules.MeteorDelay + 0.2f);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "meteor"), Is.Zero);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.SpellMissed && e.Id == "meteor"));
        }

        [Test]
        public void Meteor_SetsOffFireLoreTargetsInItsBlast()
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1, PrototypeContent.GuardianById("book_keeper"));
            var shelf = sim.FindLoreTarget("bookshelf_center");
            RunUntil(sim, s => Vec2.Distance(s.PlayerPosition, shelf.Position) <= PlayerRules.MeteorRange - 1f, 8f,
                s => new PlayerInput(((shelf.Position - s.PlayerPosition).Normalized() + new Vec2(0.3f, 0f)).Normalized()));

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.Meteor, aim: shelf.Position));
            RunUntil(sim, s => s.Meteors.Count == 0, PlayerRules.MeteorDelay + 0.2f);

            Assert.That(sim.IsLoreSpent("bookshelf_center"));
            Assert.That(sim.ActiveStatus, Is.EqualTo(GuardianStatus.Fear));
        }

        // ---------- Repel ----------

        [Test]
        public void Repel_ThrowsAGuardianNearHerBack_WithoutHurtingIt()
        {
            var sim = Fight(PrototypeContent.StarterBuild);
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Idle && s.BlockReason(Ability.Repel) == null, 20f);
            var mp = sim.PlayerMp;
            var hp = sim.GuardianHp;
            var from = sim.GuardianPosition;
            var away = (sim.GuardianPosition - sim.PlayerPosition).Normalized();

            Use(sim, Ability.Repel);
            Assert.That(sim.PlayerMp, Is.EqualTo(mp - PlayerRules.RepelManaCost).Within(0.1f));
            Assert.That(sim.GuardianPushed, Is.True);
            RunUntil(sim, s => !s.GuardianPushed, 2f);

            var moved = sim.GuardianPosition - from;
            Assert.That(moved.Length, Is.EqualTo(PlayerRules.RepelDistance).Within(0.3f));
            Assert.That(Vec2.Dot(moved.Normalized(), away), Is.GreaterThan(0.99f), "straight away from her");
            Assert.That(sim.GuardianHp, Is.EqualTo(hp), "it does no damage");
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle), "it began nothing while it slid");
            Assert.That(sim.BlockReason(Ability.Repel), Is.Not.Null, "on cooldown, and the Guardian is out of reach");
        }

        [Test]
        public void Repel_IsNotSpentOnAGuardianItCannotMove()
        {
            var far = Fight(PrototypeContent.StarterBuild);
            Assert.That(far.DistanceToGuardian, Is.GreaterThan(PlayerRules.RepelRadius));
            var mp = far.PlayerMp;
            Use(far, Ability.Repel);
            Assert.That(far.Events.Any(e => e.Type == CombatEventType.AbilityRejected && e.Id == "Repel:range"));
            Assert.That(far.PlayerMp, Is.EqualTo(mp));

            var braced = Fight(PrototypeContent.StarterBuild);
            Engage(braced);
            RunUntil(braced, s => s.Phase == GuardianPhase.Tell, 20f);
            Assert.That(braced.BlockReason(Ability.Repel), Is.EqualTo("braced"), "in a skill's tell it holds its ground");

            var bound = Fight(PrototypeContent.StarterBuild);
            Engage(bound);
            RunUntil(bound, s => s.Phase == GuardianPhase.Idle && s.BlockReason(Ability.Repel) == null, 20f);
            bound.ApplyGuardianStatus(GuardianStatus.Bind, 3f);
            Assert.That(bound.BlockReason(Ability.Repel), Is.EqualTo("bound"));
        }

        // ---------- Frost Field ----------

        [Test]
        public void FrostField_FreezesTheMarkedGroundAtOnce_AndTheGuardianOnItWalksSlowly()
        {
            var sim = Fight(PrototypeContent.StarterBuild);
            var mp = sim.PlayerMp;
            var speed = sim.GuardianMoveSpeed;
            Assert.That(PlayerRules.IsUltimate(Ability.FrostField), Is.False);

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.FrostField, aim: sim.GuardianPosition));

            Assert.That(sim.PlayerMp, Is.EqualTo(mp - PlayerRules.FrostFieldManaCost).Within(0.1f));
            Assert.That(sim.Frost, Has.Count.EqualTo(1));
            Assert.That(sim.GuardianOnFrost, Is.True);
            Assert.That(sim.GuardianMoveSpeed, Is.EqualTo(speed * PlayerRules.FrostFieldSlow).Within(1e-3f));
            Assert.That(sim.GuardianHp, Is.EqualTo(sim.GuardianMaxHp), "it does no damage");

            RunFor(sim, PlayerRules.FrostFieldSeconds + 0.1f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));
            Assert.That(sim.Frost, Is.Empty, "it thaws");
            Assert.That(sim.GuardianMoveSpeed, Is.EqualTo(speed).Within(1e-3f));
        }

        [Test]
        public void FrostField_AwayFromTheGuardian_SlowsNothing_AndIsNeverFartherThanItsRange()
        {
            var sim = Fight(PrototypeContent.StarterBuild);
            var far = sim.PlayerPosition + (sim.PlayerPosition - sim.GuardianPosition).Normalized() * 100f;

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.FrostField, aim: far));

            Assert.That(Vec2.Distance(sim.Frost[0].Position, sim.PlayerPosition), Is.EqualTo(PlayerRules.FrostFieldRange).Within(0.2f));
            Assert.That(sim.GuardianOnFrost, Is.False);
        }

        [Test]
        public void FrostField_KeepsTheGuardianUnderAMeteor_ThatItWouldHaveWalkedOutOf()
        {
            // The Guardian walks after her as she backs away; she marks the ground it stands on.
            bool Struck(bool frost)
            {
                var sim = Sim(PrototypeContent.StarterBuild, "T1", "steady", "cleave");
                sim.Training = new TrainingRules { GuardianHolds = true, GuardianWalks = true, ExtraMpRegen = 50f };
                PlayerInput Back(Ability ability = Ability.None) =>
                    new PlayerInput((sim.PlayerPosition - sim.GuardianPosition).Normalized(), ability, aim: sim.GuardianPosition);
                if (frost)
                {
                    sim.Step(Dt, Back(Ability.FrostField));
                    RunUntil(sim, s => s.BlockReason(Ability.Meteor) == null, 3f, _ => Back());
                }
                sim.Step(Dt, Back(Ability.Meteor));
                RunFor(sim, PlayerRules.MeteorDelay + 0.2f, _ => Back());
                Assert.That(sim.Events.Count(e => e.Type == CombatEventType.MeteorLanded), Is.EqualTo(1));
                return sim.Events.Any(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "meteor");
            }
            Assert.That(Struck(frost: false), Is.False, "at full speed it has left the circle in two seconds");
            Assert.That(Struck(frost: true), Is.True, "on the ice it has not");
        }
    }
}
