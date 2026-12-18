using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Combat;

namespace TheArtifacts.Core.Tests.Combat
{
    /// <summary>The hunting ground (FieldRules, FieldSim): many monsters fought at once where she walks.</summary>
    public class FieldSimTests
    {
        const float Dt = 1f / 60f;
        static readonly Vec2 Min = new Vec2(-200f, -200f), Max = new Vec2(200f, 200f);

        static FieldSim Sim(params (string, Vec2)[] spots) => new FieldSim(PrototypeContent.BuildAt(1), spots, 7, Min, Max);

        static void Run(FieldSim sim, float seconds, Vec2 at, Ability first = Ability.None, Vec2? aim = null)
        {
            sim.Step(Dt, at, new FieldInput(first, aim));
            for (var t = Dt; t < seconds; t += Dt) sim.Step(Dt, at, new FieldInput());
        }

        [Test]
        public void A_monster_far_away_drifts_round_its_spot_and_leaves_her_alone()
        {
            var home = new Vec2(60f, 0f);
            var sim = Sim(("faded_hound", home));
            Run(sim, 20f, Vec2.Zero);
            Assert.That(sim.Mobs[0].State, Is.EqualTo(FieldMobState.Wander));
            Assert.That(Vec2.Distance(sim.Mobs[0].Position, home), Is.LessThanOrEqualTo(FieldRules.WanderRadius + 0.01f));
            Assert.That(sim.PlayerHp, Is.EqualTo(sim.PlayerMaxHp));
            Assert.That(sim.InFight, Is.False);
        }

        [Test]
        public void A_monster_that_sees_her_comes_and_its_blow_hurts_her_if_she_stands_in_it()
        {
            var sim = Sim(("faded_hound", new Vec2(8f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(toggleAutoAttack: true));  // auto-attack off: she only stands there
            Run(sim, 4f, Vec2.Zero);
            Assert.That(sim.Events.Any(e => e.Type == FieldEventType.MobWindup));
            Assert.That(sim.Events.Any(e => e.Type == FieldEventType.PlayerDamaged));
            Assert.That(sim.PlayerHp, Is.LessThan(sim.PlayerMaxHp));
        }

        [Test]
        public void Stepping_out_of_the_blow_before_it_lands_avoids_it()
        {
            var sim = Sim(("faded_sentinel", new Vec2(6f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(toggleAutoAttack: true));
            var at = Vec2.Zero;
            var guard = 0;
            while (!sim.Events.Any(e => e.Type == FieldEventType.MobWindup) && guard++ < 2000) sim.Step(Dt, at, new FieldInput());
            var strike = sim.Events.First(e => e.Type == FieldEventType.MobWindup);
            // She walks straight away from it, out of the circle, within the wind-up.
            at = strike.At + new Vec2(-(strike.Amount + 1f), 0f);
            Run(sim, FieldRules.Monster("faded_sentinel").Windup + 0.1f, at);
            Assert.That(sim.Events.Any(e => e.Type == FieldEventType.MobStruck));
            Assert.That(sim.PlayerHp, Is.EqualTo(sim.PlayerMaxHp));
        }

        [Test]
        public void One_swing_of_a_blade_hurts_every_monster_in_reach_in_front_of_her()
        {
            var sim = Sim(("faded_hound", new Vec2(2f, 0.8f)), ("faded_hound", new Vec2(2f, -0.8f)), ("faded_hound", new Vec2(30f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput());
            var hurt = sim.Events.Where(e => e.Type == FieldEventType.MobDamaged && e.Id == "auto").Select(e => e.Mob).ToArray();
            Assert.That(hurt, Is.EquivalentTo(new[] { 0, 1 }));
        }

        [Test]
        public void Lightning_jumps_from_the_monster_it_strikes_to_two_more_beside_it()
        {
            var sim = Sim(("faded_sentinel", new Vec2(10f, 0f)), ("faded_sentinel", new Vec2(13f, 0f)), ("faded_sentinel", new Vec2(16f, 0f)), ("faded_sentinel", new Vec2(19f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(Ability.LightningBolt));
            var struck = sim.Events.Where(e => e.Type == FieldEventType.LightningStruck).Select(e => e.Mob).ToArray();
            Assert.That(struck, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(sim.PlayerMp, Is.EqualTo(sim.PlayerMaxMp - PlayerRules.LightningBoltManaCost).Within(0.5f));
        }

        [Test]
        public void A_meteor_lands_after_its_delay_on_everything_inside_it()
        {
            var sim = Sim(("faded_hound", new Vec2(20f, 1f)), ("faded_hound", new Vec2(20f, -1f)), ("faded_hound", new Vec2(40f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(toggleAutoAttack: true));
            var aim = new Vec2(20f, 0f);
            sim.Step(Dt, Vec2.Zero, new FieldInput(Ability.Meteor, aim));
            Assert.That(sim.Blasts.Count, Is.EqualTo(1));
            Assert.That(sim.Mobs.Count(m => m.Alive), Is.EqualTo(3));
            // She is far off meanwhile, so the two only drift, and the meteor finds them.
            var downs = 0;
            for (var t = 0f; t < PlayerRules.MeteorDelay + 0.1f; t += Dt)
            {
                sim.ClearEvents();
                sim.Step(Dt, new Vec2(-30f, 0f), new FieldInput());
                downs += sim.Events.Count(e => e.Type == FieldEventType.MobDown);
            }
            Assert.That(downs, Is.EqualTo(2));
            Assert.That(sim.Mobs[2].Alive);
        }

        [Test]
        public void A_beaten_monster_gives_its_experience_once_and_returns_after_a_while()
        {
            var sim = Sim(("faded_hound", new Vec2(2f, 0f)));
            var xp = 0f;
            for (var t = 0f; t < 20f && sim.Mobs[0].Alive; t += Dt)
            {
                sim.ClearEvents();
                sim.Step(Dt, Vec2.Zero, new FieldInput());
                xp += sim.Events.Where(e => e.Type == FieldEventType.MobDown).Sum(e => e.Amount);
            }
            Assert.That(sim.Mobs[0].Alive, Is.False);
            Assert.That(xp, Is.EqualTo(FieldRules.Monster("faded_hound").Xp));
            Run(sim, FieldRules.RespawnSeconds + 0.5f, new Vec2(-100f, 0f));
            Assert.That(sim.Mobs[0].Alive);
            Assert.That(sim.Mobs[0].Hp, Is.EqualTo(sim.Mobs[0].Def.Hp));
        }

        [Test]
        public void Beaten_she_loses_nothing_and_wakes_whole_where_the_caller_puts_her()
        {
            var pack = Enumerable.Range(0, 8).Select(i => ("faded_sentinel", new Vec2(3f + i * 0.1f, i - 4f))).ToArray();
            var sim = Sim(pack);
            sim.Step(Dt, Vec2.Zero, new FieldInput(toggleAutoAttack: true));
            for (var t = 0f; t < 120f && !sim.ReadyToWake; t += Dt) sim.Step(Dt, Vec2.Zero, new FieldInput());
            Assert.That(sim.ReadyToWake);
            Assert.That(sim.PlayerDown);
            var spot = new Vec2(-150f, 0f);
            sim.Wake(spot);
            Assert.That(sim.PlayerDown, Is.False);
            Assert.That(sim.PlayerHp, Is.EqualTo(sim.PlayerMaxHp));
            Assert.That(sim.PlayerPosition, Is.EqualTo(spot));
        }

        [Test]
        public void Evade_carries_her_its_distance_and_nothing_lands_on_her_meanwhile()
        {
            var sim = Sim(("faded_hound", new Vec2(50f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(Ability.Evade, move: new Vec2(0f, 1f)));
            Assert.That(sim.IsDashing);
            Assert.That(sim.IsUntouchable);
            Assert.That(sim.DashVelocity.Length * PlayerRules.EvadeTime, Is.EqualTo(PlayerRules.EvadeDistance).Within(0.01f));
            Run(sim, PlayerRules.EvadeTime + 0.05f, Vec2.Zero);
            Assert.That(sim.IsDashing, Is.False);
            Assert.That(sim.CooldownRemaining(Ability.Evade), Is.GreaterThan(0f));
        }

        [Test]
        public void A_skill_with_nothing_to_hit_or_no_mana_is_refused_and_not_spent()
        {
            var sim = Sim(("faded_hound", new Vec2(80f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(Ability.DoubleStrike));
            Assert.That(sim.Events.Any(e => e.Type == FieldEventType.AbilityRejected));
            Assert.That(sim.CooldownRemaining(Ability.DoubleStrike), Is.EqualTo(0f));
            Assert.That(sim.BlockReason(Ability.ManaBolt), Is.Not.Null);
        }

        [Test]
        public void Repel_throws_back_the_monsters_round_her_and_breaks_off_a_blow()
        {
            var sim = Sim(("faded_sentinel", new Vec2(4f, 0f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(toggleAutoAttack: true));
            var guard = 0;
            while (sim.Mobs[0].State != FieldMobState.Windup && guard++ < 2000) sim.Step(Dt, Vec2.Zero, new FieldInput());
            var before = Vec2.Distance(sim.Mobs[0].Position, Vec2.Zero);
            Run(sim, PlayerRules.RepelSeconds + 0.05f, Vec2.Zero, Ability.Repel);
            Assert.That(Vec2.Distance(sim.Mobs[0].Position, Vec2.Zero), Is.GreaterThan(before + PlayerRules.RepelDistance * 0.8f));
            Assert.That(sim.PlayerHp, Is.EqualTo(sim.PlayerMaxHp));
        }

        [Test]
        public void A_higher_level_hits_harder_on_the_field()
        {
            float FirstHit(int level)
            {
                var sim = new FieldSim(PrototypeContent.BuildAt(level), new[] { ("faded_sentinel", new Vec2(2f, 0f)) }, 7, Min, Max);
                sim.Step(Dt, Vec2.Zero, new FieldInput());
                return sim.Events.First(e => e.Type == FieldEventType.MobDamaged).Amount / (sim.Events.First(e => e.Type == FieldEventType.MobDamaged).Crit ? PlayerRules.CritMultiplier : 1f);
            }
            Assert.That(FirstHit(10), Is.GreaterThan(FirstHit(1)));
        }

        [Test]
        public void A_new_account_with_nothing_on_beats_a_pack_of_three_hounds_by_auto_attack_alone_without_dodging()
        {
            var sim = Sim(("faded_hound", new Vec2(2f, 1.2f)), ("faded_hound", new Vec2(2.4f, 0f)), ("faded_hound", new Vec2(2f, -1.2f)));
            for (var t = 0f; t < 60f && sim.Mobs.Any(m => m.Alive) && !sim.PlayerDown; t += Dt) sim.Step(Dt, Vec2.Zero, new FieldInput());
            Assert.That(sim.PlayerDown, Is.False);
            Assert.That(sim.Mobs.Any(m => m.Alive), Is.False);
            Assert.That(sim.PlayerHp, Is.GreaterThan(sim.PlayerMaxHp * 0.25f));
        }

        static FieldSim Wearing(string[] items, params (string, Vec2)[] spots) => new FieldSim(PrototypeContent.BuildAt(1, items), spots, 7, Min, Max);

        [Test]
        public void The_charms_mana_bolt_strikes_the_monster_aimed_at_and_costs_no_mana()
        {
            var sim = Wearing(new[] { PrototypeContent.CharmId }, ("faded_sentinel", new Vec2(12f, 0f)), ("faded_sentinel", new Vec2(0f, 12f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(aim: new Vec2(0f, 12f), item: PrototypeContent.CharmId));
            Assert.That(sim.Events.Single(e => e.Type == FieldEventType.MobDamaged).Mob, Is.EqualTo(1));
            Assert.That(sim.PlayerMp, Is.EqualTo(sim.PlayerMaxMp));
            Assert.That(sim.ItemCooldownRemaining(PrototypeContent.CharmId), Is.GreaterThan(0f));
        }

        [Test]
        public void An_items_shot_goes_through_every_monster_in_its_lane_and_no_other()
        {
            var sim = Wearing(new[] { "sage_staff" }, ("faded_sentinel", new Vec2(15f, 0f)), ("faded_sentinel", new Vec2(25f, 0.5f)), ("faded_sentinel", new Vec2(15f, 9f)));
            sim.Step(Dt, Vec2.Zero, new FieldInput(toggleAutoAttack: true));
            var hurt = new System.Collections.Generic.List<int>();
            sim.Step(Dt, Vec2.Zero, new FieldInput(aim: new Vec2(15f, 0f), item: "sage_staff"));
            for (var t = 0f; t < 1.2f; t += Dt)
            {
                sim.ClearEvents();
                sim.Step(Dt, Vec2.Zero, new FieldInput());
                hurt.AddRange(sim.Events.Where(e => e.Type == FieldEventType.MobDamaged && e.Id == "holy_arrow").Select(e => e.Mob));
            }
            Assert.That(hurt, Is.EquivalentTo(new[] { 0, 1 }));
        }

        [Test]
        public void Steel_Bind_holds_the_monster_it_lands_on_where_it_stands()
        {
            var sim = Wearing(new[] { "staff_of_alma_mater" }, ("faded_sentinel", new Vec2(40f, 0f)));
            sim.Step(Dt, new Vec2(22f, 0f), new FieldInput(toggleAutoAttack: true));
            sim.Step(Dt, new Vec2(22f, 0f), new FieldInput(item: "staff_of_alma_mater"));
            var bound = false;
            for (var t = 0f; t < 1.2f && !bound; t += Dt)
            {
                sim.ClearEvents();
                sim.Step(Dt, new Vec2(22f, 0f), new FieldInput());
                bound = sim.Events.Any(e => e.Type == FieldEventType.MobBound);
            }
            Assert.That(bound);
            var held = sim.Mobs[0].Position;
            Run(sim, 1.5f, new Vec2(30f, 0f));  // she walks into its sight: it would come, but it is held
            Assert.That(Vec2.Distance(sim.Mobs[0].Position, held), Is.LessThan(0.01f));
        }

        [Test]
        public void Beast_Form_makes_her_blows_heavier_and_her_run_faster_while_it_lasts()
        {
            var sim = Wearing(new[] { "columbia_lions_pelt" }, ("faded_sentinel", new Vec2(80f, 0f)));
            var before = sim.Strength;
            sim.Step(Dt, Vec2.Zero, new FieldInput(item: "columbia_lions_pelt"));
            Assert.That(sim.Strength, Is.EqualTo(before * 1.3f).Within(0.01f));
            Assert.That(sim.SpeedMultiplier, Is.EqualTo(1.2f).Within(0.001f));
            Run(sim, 10.2f, Vec2.Zero);
            Assert.That(sim.Strength, Is.EqualTo(before).Within(0.01f));
            Assert.That(sim.SpeedMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void An_item_she_does_not_wear_gives_no_skill()
        {
            var sim = Sim(("faded_hound", new Vec2(5f, 0f)));
            Assert.That(sim.ItemBlockReason("sage_sword"), Is.Not.Null);
            Assert.That(sim.ItemSkillName("sage_sword"), Is.Null);
        }
    }
}
