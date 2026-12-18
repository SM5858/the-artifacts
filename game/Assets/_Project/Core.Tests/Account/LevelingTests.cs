using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;

namespace TheArtifacts.Core.Tests.Account
{
    public class LevelingTests
    {
        [Test]
        public void A_new_account_is_level_one_with_the_base_stats()
        {
            var profile = new PlayerProfile();
            Assert.That(Progress.Level(profile), Is.EqualTo(1));
            Assert.That(Progress.Build(profile).MaxHp, Is.EqualTo(PrototypeContent.Base.Hp));
            Assert.That(Progress.Build(profile).Strength, Is.EqualTo(PrototypeContent.Base.Strength));
        }

        [Test]
        public void Each_level_asks_more_experience_than_the_last()
        {
            var steps = Enumerable.Range(1, Leveling.MaxLevel - 1).Select(l => Leveling.XpForLevel(l + 1) - Leveling.XpForLevel(l)).ToArray();
            Assert.That(steps, Is.Ordered.Ascending);
            Assert.That(steps.Distinct().Count(), Is.EqualTo(steps.Length));
            Assert.That(Leveling.XpForLevel(1), Is.EqualTo(0));
        }

        [Test]
        public void Experience_raises_the_level_at_its_threshold_and_not_before()
        {
            var profile = new PlayerProfile();
            Assert.That(Progress.GainXp(profile, Leveling.XpForLevel(2) - 1), Is.EqualTo(0));
            Assert.That(Progress.Level(profile), Is.EqualTo(1));
            Assert.That(Progress.GainXp(profile, 1), Is.EqualTo(1));
            Assert.That(Progress.Level(profile), Is.EqualTo(2));
            Assert.That(Leveling.Within(profile.Xp).have, Is.EqualTo(0));
        }

        [Test]
        public void A_level_raises_health_mana_Strength_and_Intelligence_and_nothing_else()
        {
            var one = PrototypeContent.BuildAt(1);
            var five = PrototypeContent.BuildAt(5);
            var scale = Leveling.StatScale(5);
            Assert.That(scale, Is.EqualTo(1f + 4 * Leveling.StatPerLevel).Within(1e-6));
            foreach (var stat in new[] { StatKind.Hp, StatKind.Mp, StatKind.Strength, StatKind.Intelligence })
                Assert.That(five[stat], Is.EqualTo(one[stat] * scale).Within(1e-3), stat.ToString());
            foreach (var stat in new[] { StatKind.Agility, StatKind.Def, StatKind.Res, StatKind.Precision, StatKind.Speed })
                Assert.That(five[stat], Is.EqualTo(one[stat]), stat.ToString());
        }

        [Test]
        public void Levels_stop_at_the_cap_and_experience_with_them()
        {
            var profile = new PlayerProfile();
            Progress.GainXp(profile, 1_000_000);
            Assert.That(Progress.Level(profile), Is.EqualTo(Leveling.MaxLevel));
            Assert.That(profile.Xp, Is.EqualTo(Leveling.XpForLevel(Leveling.MaxLevel)));
            Assert.That(Leveling.Within(profile.Xp), Is.EqualTo((0, 0)));
        }

        [Test]
        public void A_level_does_not_change_gear_score_so_the_Guardians_tier_stays()
        {
            var worn = PrototypeContent.GearedBuild.Artifacts.Select(a => a.Id).ToArray();
            Assert.That(PrototypeContent.BuildAt(Leveling.MaxLevel, worn).GearScore, Is.EqualTo(PrototypeContent.BuildAt(1, worn).GearScore));
        }

        [Test]
        public void A_Guardian_gives_more_experience_than_a_field_monster_and_the_boss_most()
        {
            var field = FieldRules.Monsters.Max(m => m.Xp);
            var guardian = PrototypeContent.XpFor(PrototypeContent.Guardian);
            Assert.That(guardian, Is.GreaterThan(field));
            Assert.That(PrototypeContent.XpFor(PrototypeContent.Boss), Is.GreaterThan(guardian));
        }
    }
}
