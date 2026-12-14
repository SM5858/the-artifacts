using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;
using static TheArtifacts.Core.Tests.Combat.CombatTestUtil;

namespace TheArtifacts.Core.Tests.Combat
{
    public class CombatRulesTests
    {
        /// <summary>Player damage after the T3 tier's Def (plus any Guardian Def), as most rules tests fight at T3.</summary>
        static float AtT3(float damage, float guardianDef = 0f) =>
            damage * (1f - PlayerRules.Rating(PrototypeContent.Tier("T3").Def + guardianDef));

        // ---------- Content ----------

        [Test]
        public void TestBuilds_MatchCombatSpec()
        {
            var starter = PrototypeContent.StarterBuild;
            var geared = PrototypeContent.GearedBuild;

            Assert.That((starter.MaxHp, starter.MaxMp, starter.Strength, starter.Intelligence, starter.GearScore), Is.EqualTo((1000f, 100f, 40f, 40f, 0)));
            Assert.That((starter.PhysicalReduction, starter.CooldownReduction, starter.CritChance), Is.EqualTo((0f, 0f, 0f)));
            // Wreath of Alma Mater + Columbia Lion's Fang + Columbia Blue Robe.
            Assert.That((geared.MaxHp, geared.Strength, geared.Intelligence), Is.EqualTo((1400f, 60f, 40f)));
            Assert.That(geared.MaxMp, Is.EqualTo(130f).Within(1e-3));
            Assert.That((geared[StatKind.Def], geared[StatKind.Res], geared[StatKind.Precision]), Is.EqualTo((8f, 24f, 12f)));
            Assert.That(geared.GearScore, Is.EqualTo(7), "Wreath (Heirloom 2) + Fang (Heirloom 2) + Robe (Treasure 3)");
        }

        [TestCase(0f, 0f)]
        [TestCase(25f, 0.2f)]
        [TestCase(100f, 0.5f)]
        [TestCase(400f, 0.8f)]
        public void StatRating_HasDiminishingReturns(float value, float expected)
        {
            Assert.That(PlayerRules.Rating(value), Is.EqualTo(expected).Within(1e-6));
        }

        [Test]
        public void RelicMultipliers_ApplyAfterFlatBonuses()
        {
            Assert.That(PrototypeContent.Build("staff_of_alma_mater").Intelligence, Is.EqualTo(85f * 1.3f).Within(1e-3));
            Assert.That(PrototypeContent.Build("wreath_of_alma_mater").MaxMp, Is.EqualTo(100f * 1.3f).Within(1e-3));
        }

        [Test]
        public void EachGuardian_DropsItsLandmarksArtifacts()
        {
            Assert.That(PrototypeContent.LootPool("alma_mater").Select(a => a.Id), Is.EqualTo(new[] { "wreath_of_alma_mater", "staff_of_alma_mater" }));
            Assert.That(PrototypeContent.LootPool("columbia_lion").Select(a => a.Rarity), Is.EqualTo(new[] { Rarity.Heirloom, Rarity.Mythic }));
            Assert.That(PrototypeContent.LootPool("book_keeper").Select(a => a.Rarity), Is.EqualTo(new[] { Rarity.Relic, Rarity.Treasure }));
            Assert.That(PrototypeContent.Guardians.SelectMany(g => g.LootPool), Is.EquivalentTo(PrototypeContent.Artifacts.Select(a => a.Id)));
        }

        /// <summary>Design guardrail: every authored artifact stays within the ×2 per-artifact multiplier cap.</summary>
        [Test]
        public void EveryArtifact_RespectsTheMultiplierCap()
        {
            foreach (var artifact in PrototypeContent.Artifacts)
                Assert.DoesNotThrow(() => new PlayerBuild(PrototypeContent.Base, new[] { artifact }), artifact.Id);
        }

        [Test]
        public void OneArtifact_CannotMultiplyAStatPastTwo()
        {
            var greedy = new ArtifactDef
            {
                Id = "test_greedy", Slot = ArtifactSlot.Helm, Rarity = Rarity.Mythic,
                Trait = new[]
                {
                    new TraitPart { Mode = TraitMode.Passive, Effects = new[]
                    {
                        new TraitEffect { Kind = TraitEffectKind.MultiplyStat, Stat = StatKind.Strength, Value = 1.5f },
                        new TraitEffect { Kind = TraitEffectKind.MultiplyStat, Stat = StatKind.Strength, Value = 1.5f },
                    } },
                },
            };
            Assert.Throws<System.ArgumentException>(() => new PlayerBuild(PrototypeContent.Base, new[] { greedy }));
        }

        [Test]
        public void OffHandFlatStats_AreAddedBeforeTheMainWeaponsMultiplier()
        {
            // The Staff multiplies Intelligence by 1.3. An off-hand item's flat Intelligence is added first, so the
            // Staff multiplies it too, whichever of the two is listed first.
            var staff = PrototypeContent.Artifact("staff_of_alma_mater");
            var tome = new ArtifactDef { Id = "test_tome", Name = "Test Tome", Slot = ArtifactSlot.LeftHand, Weapon = WeaponKind.Tome, Intelligence = 10f };
            var expected = (PrototypeContent.Base.Intelligence + staff.Intelligence + 10f) * 1.3f;
            Assert.That(new PlayerBuild(PrototypeContent.Base, new[] { staff, tome }).Intelligence, Is.EqualTo(expected).Within(1e-3f));
            Assert.That(new PlayerBuild(PrototypeContent.Base, new[] { tome, staff }).Intelligence, Is.EqualTo(expected).Within(1e-3f));
        }

        [Test]
        public void OneArtifactPerSlot()
        {
            Assert.Throws<System.ArgumentException>(() => PrototypeContent.Build("wreath_of_alma_mater", "columbia_lions_pelt"), "two helms");
            // Two weapons are a main and an off-hand one, when the second is of a kind that may be off-hand.
            Assert.Throws<System.ArgumentException>(() => PrototypeContent.Build("columbia_lions_fang", "staff_of_alma_mater"), "a staff is no off-hand weapon");
            var both = PrototypeContent.Build("staff_of_alma_mater", "columbia_lions_fang");
            Assert.That(both.SlotOf(PrototypeContent.Artifact("staff_of_alma_mater")), Is.EqualTo(ArtifactSlot.RightHand));
            Assert.That(both.SlotOf(PrototypeContent.Artifact("columbia_lions_fang")), Is.EqualTo(ArtifactSlot.LeftHand), "a dagger may be");
        }

        [Test]
        public void DefaultSetup_IsTheScriptedBaseline_NotOneTheAgentCouldChoose()
        {
            // The fallback is used as it is, without validation: T3 with three skills is outside every adaptive range now
            // (four skills up to T2, five from T3), which keeps the scripted baseline the same for every challenger.
            Assert.That(PrototypeContent.DefaultSetup.ToString(), Is.EqualTo("tier=T3, skills=[cleave,slam,charge], strategy=steady"));
            for (var score = 0; score <= 12; score++)
                Assert.That(GuardianSetupValidator.Check(PrototypeContent.DefaultSetup, System.TimeSpan.Zero, PrototypeContent.AllowedSpaceFor(score)),
                    Is.Not.EqualTo(FallbackReason.None), $"gear score {score}");
        }

        [TestCase(0, "T1", 4, "reactive,aggressive")]
        [TestCase(2, "T1", 4, "reactive,aggressive")]
        [TestCase(3, "T2", 4, "aggressive,combo,reactive")]
        [TestCase(5, "T2", 4, "aggressive,combo,reactive")]
        [TestCase(6, "T3", 5, "aggressive,combo,reactive")]
        [TestCase(9, "T3", 5, "aggressive,combo,reactive")]
        public void Tuning_IsSetByGearScore_TheAgentChoosesOnlySkillsAndStrategy(int gearScore, string tier, int skills, string strategies)
        {
            var space = PrototypeContent.AllowedSpaceFor(gearScore);
            Assert.That(space.StatTiers, Is.EqualTo(new[] { tier }), "one tier: the engine's");
            Assert.That(PrototypeContent.TierFor(gearScore), Is.EqualTo(tier));
            Assert.That((space.MinSkills, space.MaxSkills), Is.EqualTo((skills, skills)));
            Assert.That(space.Strategies, Is.EquivalentTo(strategies.Split(',')));
            Assert.That(space.SkillPool, Is.EquivalentTo(new[] { "cleave", "maul", "charge", "fury", "iron_sweep", "shrapnel", "resonance", "tempered", "beast_form" }),
                "the Lion's whole pool to choose from: a Beast's four, Metal's four, and the Pelt's skill");
        }

        [Test]
        public void EveryGuardian_GetsItsSkillsFromItsCreatureTypeItsNatureAndWhatItWears()
        {
            // Four basic skills for each creature type and each nature, no skill in two pools.
            foreach (var pool in PrototypeContent.SpeciesPools.Values.Concat(PrototypeContent.NaturePools.Values.Where(v => v.Length > 0)))
                Assert.That(pool, Has.Length.EqualTo(4));
            var pooled = PrototypeContent.SpeciesPools.Values.Concat(PrototypeContent.NaturePools.Values).SelectMany(v => v).ToArray();
            Assert.That(pooled, Is.Unique);
            Assert.That(pooled, Is.EquivalentTo(PrototypeContent.Skills.Select(k => k.Id)), "every basic skill belongs to a pool");
            // Every skill gives time to get out: its shortest tell is not above its tell.
            foreach (var k in PrototypeContent.Skills) Assert.That(k.MinTell, Is.GreaterThan(0f).And.LessThanOrEqualTo(k.Tell), k.Id);

            string[] Pool(string id) => PrototypeContent.PoolFor(PrototypeContent.GuardianById(id)).Select(k => k.Id).ToArray();
            Assert.That(Pool("alma_mater"), Is.EqualTo(new[] { "bone_spikes", "wail", "frost", "bind", "embers", "rings", "arcane_lance", "hex", "steel_bind" }), "Undead + Mage + her Staff");
            Assert.That(Pool("columbia_lion"), Is.EqualTo(new[] { "cleave", "maul", "charge", "fury", "iron_sweep", "shrapnel", "resonance", "tempered", "beast_form" }), "Beast + Metal + its Pelt");
            Assert.That(Pool("book_keeper"), Is.EqualTo(new[] { "slam", "stomp", "crushing_blow", "rubble_throw", "quake", "rockfall", "fissure", "mire" }), "Construct + Earth; it wears nothing");
            Assert.That(Pool("origin_sage"), Is.EqualTo(new[] { "arc_burst", "prism_beam", "flux_ring", "surge", "embers", "rings", "arcane_lance", "hex", "holy_arrow", "judgement" }), "Elemental + Mage + his Staff and Sword");

            // A skill looks and sounds like the pool it comes from; a worn item's skill has a look of its own.
            Assert.That(Pool("columbia_lion").Select(PrototypeContent.ThemeOf), Is.EqualTo(Enumerable.Repeat(SkillTheme.Beast, 4)
                .Concat(Enumerable.Repeat(SkillTheme.Metal, 4)).Append(SkillTheme.Artifact)));
            Assert.That(Pool("book_keeper").Select(PrototypeContent.ThemeOf), Is.EqualTo(Enumerable.Repeat(SkillTheme.Construct, 4)
                .Concat(Enumerable.Repeat(SkillTheme.Earth, 4))));
            Assert.That(Pool("origin_sage").Select(PrototypeContent.ThemeOf), Is.EqualTo(Enumerable.Repeat(SkillTheme.Elemental, 4)
                .Concat(Enumerable.Repeat(SkillTheme.Mage, 4)).Concat(Enumerable.Repeat(SkillTheme.Artifact, 2))));
            Assert.That(PrototypeContent.ThemeOf("bone_spikes"), Is.EqualTo(SkillTheme.Undead));

            foreach (var g in PrototypeContent.Guardians)
            {
                // What the agent may choose is that pool, and the Guardian's own scripted setup is its type's first three.
                Assert.That(PrototypeContent.AllowedSpaceFor(9, guardian: g).SkillPool, Is.EquivalentTo(Pool(g.Id)), g.Id);
                var scripted = PrototypeContent.DefaultSetupFor(g.Id);
                Assert.That(scripted.SkillIds, Is.EqualTo(PrototypeContent.SpeciesPools[g.Type].Take(3)), g.Id);
                Assert.That((scripted.StatTier, scripted.StrategyId), Is.EqualTo(("T3", "reactive")));
                // A fight can be run with any five of its pool.
                Assert.DoesNotThrow(() => new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", Pool(g.Id).Reverse().Take(5).ToArray(), "combo"), 1, g), g.Id);
            }
        }

        [TestCase(0, "T1")]  // already at the lowest tier: nothing below
        [TestCase(3, "T1")]
        [TestCase(6, "T2")]
        public void Easing_LowersTheTierByOneStep(int gearScore, string easedTier)
        {
            var eased = PrototypeContent.AllowedSpaceFor(gearScore, eased: true);
            Assert.That(eased.StatTiers, Is.EqualTo(new[] { easedTier }));
            Assert.That(eased.MaxSkills, Is.EqualTo(PrototypeContent.SkillCountFor(easedTier)), "with that tier's skill count");
            Assert.That(eased.Strategies, Is.EquivalentTo(PrototypeContent.StrategiesFor(easedTier)), "and strategies");
        }

        [TestCase("alma_mater", 50)]     // has a Mythic (the Staff, since 2026-11-30; before, Relics only and 10)
        [TestCase("book_keeper", 50)]    // has a Treasure
        [TestCase("columbia_lion", 50)]  // has a Mythic
        public void EasingThreshold_FollowsThePoolsBestGrade(string guardianId, int threshold)
        {
            Assert.That(PrototypeContent.EasingThreshold(guardianId), Is.EqualTo(threshold));
            Assert.That(PrototypeContent.IsEased(guardianId, threshold - 1), Is.False);
            Assert.That(PrototypeContent.IsEased(guardianId, threshold), Is.True);
        }

        // ---------- Player abilities ----------

        [Test]
        public void DoubleStrike_HitsTwice_ForCoefficientTimesStrength_AndGoesOnCooldown()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);

            Use(sim, Ability.DoubleStrike);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.EqualTo(AtT3(PlayerRules.DoubleStrikeCoefficient * 40f)).Within(1e-3), "the first hit");
            Assert.That(sim.IsCommitted, Is.True);
            RunUntil(sim, s => !s.IsCommitted, 1f);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.EqualTo(AtT3(2f * PlayerRules.DoubleStrikeCoefficient * 40f)).Within(1e-3));
            var hits = sim.Events.Where(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "double_strike").ToArray();
            Assert.That(hits.Length, Is.EqualTo(2));
            Assert.That(hits[1].Time - hits[0].Time, Is.EqualTo(PlayerRules.DoubleStrikeInterval).Within(Dt));

            RunFor(sim, 1.1f);
            Use(sim, Ability.DoubleStrike);
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("DoubleStrike:cooldown"));

            RunFor(sim, 5f);
            sim.ApplyGuardianStatus(GuardianStatus.Stun, 3f);  // no opening, so no crit, whatever the Guardian was doing
            RunUntil(sim, s => !s.IsKnockedDown, 1f);
            Engage(sim);  // a hit may have thrown her back
            Finish(sim, Ability.DoubleStrike);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.EqualTo(AtT3(4f * PlayerRules.DoubleStrikeCoefficient * 40f)).Within(1e-3));
        }

        [Test]
        public void GuardianDef_ReducesPhysicalDamage()
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1,
                new GuardianProfile { Id = "test", Type = CreatureType.Beast, Def = 100f });
            Engage(sim);

            Finish(sim, Ability.DoubleStrike);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.EqualTo(AtT3(2f * PlayerRules.DoubleStrikeCoefficient * 40f, guardianDef: 100f)).Within(1e-3));
        }

        // ---------- Lightning Bolt, Agility, Precision, Speed (Combat Spec 2, 3.2) ----------

        [TestCase("columbia_lion")]  // base + coefficient × Intelligence 40, only the tier's Res
        [TestCase("alma_mater")]     // the lich: Res 400 on top → about 80% less
        public void LightningBolt_IsRangedMagic_ResistedByHighRes(string guardianId)
        {
            var res = PrototypeContent.GuardianById(guardianId).Res + PrototypeContent.Tier("T3").Res;
            var expected = (PlayerRules.LightningBoltBaseDamage + PlayerRules.LightningBoltCoefficient * 40f) * (1f - PlayerRules.Rating(res));
            var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1, Bare(guardianId));
            Assert.That(sim.BlockReason(Ability.LightningBolt), Is.EqualTo("range"), "the burst reaches only around her");
            RunUntil(sim, s => s.DistanceToGuardian <= PlayerRules.LightningBoltRadius - 1f, 5f,
                s => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized()));
            Assert.That(sim.DistanceToGuardian, Is.GreaterThan(PlayerRules.MeleeRange));

            Use(sim, Ability.LightningBolt);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "lightning_bolt"), Is.EqualTo(expected).Within(1e-3));
            Assert.That(sim.PlayerMp, Is.EqualTo(100f - PlayerRules.LightningBoltManaCost).Within(0.1f));
        }

        [Test]
        public void LightningBolt_NeedsMana()
        {
            var poor = new BaseStats { Hp = 1000f, Mp = 10f, Strength = 40f, Intelligence = 40f };
            var sim = Sim(new PlayerBuild(poor, null), "T3", "steady", "cleave", "slam", "charge");

            Use(sim, Ability.LightningBolt);

            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("LightningBolt:mana"));
        }

        // ---------- Fire Bolt and lore targets (Combat Spec 3.2, GDD 6.7) ----------

        static CombatSim BookKeeper() => new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1,
            PrototypeContent.GuardianById("book_keeper"));

        static PlayerInput Cast(Ability ability, string target) => new PlayerInput(Vec2.Zero, ability, target: target);

        /// <summary>Walks toward a bookshelf until both spells can reach it.</summary>
        static LoreTarget WalkIntoRangeOf(CombatSim sim, string id)
        {
            var shelf = sim.FindLoreTarget(id);
            var range = System.Math.Min(PlayerRules.FireBoltRange, PlayerRules.LightningBoltRange) - 0.5f;
            // Veer a little to the side: the Guardian's body stands between the start and the shelf (Combat Spec 4.8).
            RunUntil(sim, s => Vec2.Distance(s.PlayerPosition, shelf.Position) <= range, 8f,
                s => new PlayerInput(((shelf.Position - s.PlayerPosition).Normalized() + new Vec2(0.3f, 0f)).Normalized()));
            return shelf;
        }

        [Test]
        public void FireBolt_DamagesTheGuardian()  // base + coefficient × Intelligence 40, only the tier's Res
        {
            var sim = BookKeeper();
            Use(sim, Ability.FireBolt);
            Assert.That(sim.PlayerMp, Is.EqualTo(100f - PlayerRules.FireBoltManaCost).Within(0.1f));
            Assert.That(sim.Projectiles.Count, Is.EqualTo(1), "a fireball in flight, not an instant hit");
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "fire_bolt"), Is.Zero);
            RunUntil(sim, s => s.Projectiles.Count == 0, 1.5f);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "fire_bolt"),
                Is.EqualTo((PlayerRules.FireBoltBaseDamage + PlayerRules.FireBoltCoefficient * 40f) * (1f - PlayerRules.Rating(PrototypeContent.Tier("T3").Res))).Within(1e-3));
        }

        [Test]
        public void FireBolt_OnABookshelf_FearsTheBookKeeper_AndInterruptsItsTell()
        {
            var sim = BookKeeper();
            WalkIntoRangeOf(sim, "bookshelf_center");
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Tell));
            var hp = sim.GuardianHp;
            var autos = DamageTo(sim, CombatEventType.GuardianDamaged, "auto");

            sim.Step(Dt, Cast(Ability.FireBolt, "bookshelf_center"));
            RunUntil(sim, s => s.Projectiles.Count == 0, 1.5f);

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.TellInterrupted));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.LoreTriggered && e.Id == "bookshelf_center"));
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Incapacitated));
            Assert.That(sim.ActiveStatus, Is.EqualTo(GuardianStatus.Fear));
            Assert.That(sim.ActiveTelegraphs, Is.Empty);
            Assert.That(sim.IsLoreSpent("bookshelf_center"));
            Assert.That(sim.IsOpening, "the panicked keeper is open to crits");
            Assert.That(sim.CritChance, Is.EqualTo(sim.Build.CritChance + PlayerRules.OpeningCritBonus).Within(1e-6));
            Assert.That(sim.GuardianHp, Is.EqualTo(hp - (DamageTo(sim, CombatEventType.GuardianDamaged, "auto") - autos)).Within(1e-3),
                "the bolt hits the shelf, not the Guardian");

            // Fear lasts its duration, then the Guardian fights again; a burned shelf cannot be used twice.
            RunFor(sim, PrototypeContent.BookshelfFearDuration + 0.1f);
            Assert.That(sim.Phase, Is.Not.EqualTo(GuardianPhase.Incapacitated));
            Assert.That(sim.Phase == GuardianPhase.Recovery || !sim.IsOpening, "the fear opening ends with the fear");
            RunFor(sim, PlayerRules.FireBoltCooldown);
            sim.Step(Dt, Cast(Ability.FireBolt, "bookshelf_center"));
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("FireBolt:target"));
        }

        [Test]
        public void LightningBolt_OnABookshelf_HasNoEffect()
        {
            var sim = BookKeeper();
            WalkIntoRangeOf(sim, "bookshelf_center");

            sim.Step(Dt, Cast(Ability.LightningBolt, "bookshelf_center"));

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.LoreNoEffect && e.Id == "bookshelf_center:LightningBolt"));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.StatusApplied), Is.False);
            Assert.That(sim.IsLoreSpent("bookshelf_center"), Is.False);
        }

        [TestCase("book_keeper", "bookshelf_center", "range")]  // 28 m from the start, beyond the 25 m range
        [TestCase("columbia_lion", "bookshelf_center", "target")]  // only the Book Keeper has bookshelves
        public void FireBolt_AtALoreTarget_NeedsRangeAndAKnownTarget(string guardianId, string target, string reason)
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1,
                PrototypeContent.GuardianById(guardianId));

            sim.Step(Dt, Cast(Ability.FireBolt, target));

            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo($"FireBolt:{reason}"));
        }

        [Test]
        public void FireBolt_AimedAway_Misses()
        {
            var sim = BookKeeper();
            var away = sim.PlayerPosition + new Vec2(10f, 0f);  // to her side, nowhere near the Guardian
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.FireBolt, aim: away));
            RunUntil(sim, s => s.Projectiles.Count == 0, 2f);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "fire_bolt"), Is.Zero);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.SpellMissed && e.Id == "fire_bolt"));
        }

        [Test]
        public void LightningBolt_BurstsAroundThePlayer_IgnoringTheAim()
        {
            var sim = BookKeeper();
            RunUntil(sim, s => s.DistanceToGuardian <= PlayerRules.LightningBoltRadius - 0.5f, 5f,
                s => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized()));
            // Aimed far away: it still bursts from her and reaches the Guardian.
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.LightningBolt, aim: sim.PlayerPosition + new Vec2(0f, -20f)));
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "lightning_bolt"), Is.GreaterThan(0f));
            Assert.That(Vec2.Distance(sim.LastLightningPoint, sim.PlayerPosition), Is.LessThan(0.01f));
        }

        [Test]
        public void FireBolt_HitsHarderThanLightningBolt()
        {
            Assert.That(PlayerRules.FireBoltBaseDamage + PlayerRules.FireBoltCoefficient * 40f,
                Is.GreaterThan(1.5f * (PlayerRules.LightningBoltBaseDamage + PlayerRules.LightningBoltCoefficient * 40f)));
        }

        // ---------- Evade and Guardian crowd control (2026-11-28) ----------

        [Test]
        public void Evade_DashesInTheMoveDirection_OffTheGcd()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            var start = sim.PlayerPosition;
            sim.Step(Dt, new PlayerInput(new Vec2(1f, 0f), Ability.Evade));
            Assert.That(sim.IsEvading);
            RunFor(sim, PlayerRules.EvadeTime + Dt);
            Assert.That(sim.PlayerPosition.X - start.X, Is.EqualTo(PlayerRules.EvadeDistance).Within(0.3f));
            Assert.That(sim.CooldownRemaining(Ability.Evade), Is.GreaterThan(0f));
            Assert.That(sim.GcdRemaining, Is.Zero);
        }

        [Test]
        public void Evade_PassesThroughAHit()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);
            var hitAt = sim.ActiveTelegraphs[0].HitTime;
            RunUntil(sim, s => s.Time >= hitAt - PlayerRules.EvadeTime * 0.5f, 3f);
            var hp = sim.PlayerHp;
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.Evade));
            RunFor(sim, PlayerRules.EvadeTime);

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.Evaded && e.Id == "slam"));
            Assert.That(sim.PlayerHp, Is.EqualTo(hp));
        }

        [Test]
        public void BindingGlyph_RootsThePlayer_AndEvadeBreaksIt()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "bind", "slam", "cleave");
            Engage(sim);
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.PlayerStatusApplied), 15f);
            Assert.That(sim.IsRooted);
            var p = sim.PlayerPosition;
            RunFor(sim, 0.3f, s => new PlayerInput(new Vec2(1f, 0f)));
            Assert.That(Vec2.Distance(sim.PlayerPosition, p), Is.LessThan(1e-3f), "rooted: she cannot move");

            sim.Step(Dt, new PlayerInput(new Vec2(1f, 0f), Ability.Evade));
            Assert.That(sim.IsRooted, Is.False);
            RunFor(sim, PlayerRules.EvadeTime);
            Assert.That(Vec2.Distance(sim.PlayerPosition, p), Is.GreaterThan(PlayerRules.EvadeDistance - 1f));
        }

        [Test]
        public void FrostWave_SlowsThePlayer()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "frost", "slam", "cleave");
            Engage(sim);
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.PlayerStatusApplied && e.Id == "Slow"), 15f);
            Assert.That(sim.SlowRemaining, Is.GreaterThan(0f));
            var p = sim.PlayerPosition;
            RunFor(sim, 0.5f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));
            Assert.That(Vec2.Distance(sim.PlayerPosition, p), Is.EqualTo(sim.Build.RunSpeed * 0.5f * 0.5f).Within(0.3f));
        }

        [Test]
        public void Combo_LeadsWithCrowdControl_ThenADamagingSkill()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "combo", "slam", "bind", "cleave");
            RunFor(sim, 30f);
            var tells = sim.Events.Where(e => e.Type == CombatEventType.TellStarted).Select(e => e.Id).ToArray();
            Assert.That(tells.Length, Is.GreaterThanOrEqualTo(2));
            Assert.That(tells[0], Is.EqualTo("bind"));
            Assert.That(new[] { "slam", "cleave" }, Does.Contain(tells[1]));
        }

        [Test]
        public void GuardianHit_KnocksThePlayerBack_AndBriefly_TakesControl()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.PlayerKnockedBack), 15f);
            Assert.That(sim.IsKnockedDown);
            Assert.That(sim.BlockReason(Ability.DoubleStrike), Is.EqualTo("knocked down"));
            var before = sim.DistanceToGuardian;
            RunUntil(sim, s => !s.IsKnockedDown, 1f, s => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized()));
            Assert.That(sim.DistanceToGuardian, Is.GreaterThan(before + 3f), "thrown away from the Guardian, whatever she pressed");
        }

        // ---------- Weak points: Alma Mater's owl (GDD 6.7) ----------

        static CombatSim AlmaMater() => new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1,
            PrototypeContent.GuardianById("alma_mater"));

        [Test]
        public void Owl_PeeksOutOnItsSchedule()
        {
            // A player who cannot fall, so the fight runs long enough to watch the schedule.
            var tank = new PlayerBuild(new BaseStats { Hp = 1e7f, Mp = 100f, Strength = 40f, Intelligence = 40f }, null);
            var sim = new CombatSim(tank, PrototypeContent.DefaultSetup, seed: 1, PrototypeContent.GuardianById("alma_mater"));
            var owl = sim.FindWeakPoint("owl");
            bool At(float t) { RunUntil(sim, s => s.Time >= t, 60f); return sim.IsWeakPointExposed("owl"); }

            Assert.That(At(owl.FirstAppearance - 0.5f), Is.False);
            Assert.That(At(owl.FirstAppearance + 0.5f), Is.True);
            Assert.That(At(owl.FirstAppearance + owl.Duration + 0.5f), Is.False);
            Assert.That(At(owl.FirstAppearance + owl.Interval + 0.5f), Is.True);
        }

        /// <summary>Two identical fights up to <paramref name="time"/>; then Double Strike's first hit, aimed at the body and at the owl.</summary>
        static PlayerInput StayClose(CombatSim s) =>
            new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized() * (s.DistanceToGuardian > 2.6f ? 1f : 0.01f));

        static (float Body, float Owl, CombatSim OwlSim) DoubleStrikeAt(float time)
        {
            float Strike(string target, out CombatSim sim)
            {
                sim = AlmaMater();
                sim.GuardianDamageScale = 1f;  // not about damage: at the listed damage she lives to the strike
                Engage(sim);
                // Keep close (a skill's knockback may have thrown her off), then strike when she is free to.
                RunUntil(sim, s => s.Time >= time, 60f, StayClose);
                RunUntil(sim, s => s.DistanceToGuardian <= 2.6f && !s.IsCommitted && s.BlockReason(Ability.DoubleStrike, target) == null, 3f, StayClose);
                var before = DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike");
                sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.DoubleStrike, target: target));
                return DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike") - before;
            }
            var body = Strike(null, out _);
            var owl = Strike("owl", out var owlSim);
            return (body, owl, owlSim);
        }

        [Test]
        public void Owl_WhileOut_AttacksAimedAtItDealDoubleDamage()
        {
            var (body, owl, sim) = DoubleStrikeAt(12.5f);
            Assert.That(body, Is.GreaterThan(0f));
            // The owl's peeking raised Alma Mater's ward (Combat Spec 4.9), which cut the body hit; the owl hit is double, unwarded.
            Assert.That(owl, Is.EqualTo(2f * body / (1f - GuardianRules.WardReduction)).Within(1e-2));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.WeakPointHit && e.Id == "owl"));
        }

        [Test]
        public void Owl_WhileHidden_AttacksAimedAtItHitTheBody()
        {
            var (body, owl, sim) = DoubleStrikeAt(17.5f);  // between the skills at 15 s and 20 s; the owl hides from 15 s to 27 s
            Assert.That(body, Is.GreaterThan(0f));
            Assert.That(owl, Is.EqualTo(body).Within(1e-3));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.WeakPointHit), Is.False);
        }

        [Test]
        public void Owl_SpellsCanAimAtIt()
        {
            var sim = AlmaMater();
            Assert.That(sim.BlockReason(Ability.FireBolt, "owl"), Is.Null);
        }

        [Test]
        public void Agility_ShortensCooldowns()
        {
            var quick = new BaseStats { Hp = 1000f, Mp = 100f, Strength = 40f, Intelligence = 40f, Agility = 100f };
            var sim = Sim(new PlayerBuild(quick, null), "T3", "steady", "cleave", "slam", "charge");

            Use(sim, Ability.Guard);

            Assert.That(sim.CooldownRemaining(Ability.Guard), Is.EqualTo(PlayerRules.GuardCooldown * 0.5f).Within(Dt));
        }

        [Test]
        public void Precision_CritsForOneAndAHalf()
        {
            // Precision this high makes a crit all but certain.
            var sharp = new BaseStats { Hp = 1000f, Mp = 100f, Strength = 40f, Intelligence = 40f, Precision = 1e9f };
            var sim = Sim(new PlayerBuild(sharp, null), "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);

            Finish(sim, Ability.DoubleStrike);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.EqualTo(AtT3(2f * PlayerRules.DoubleStrikeCoefficient * 40f * 1.5f)).Within(1e-3));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.CriticalHit && e.Id == "double_strike"), Is.True);
        }

        [Test]
        public void Speed_RaisesRunSpeed()
        {
            var fast = new BaseStats { Hp = 1000f, Mp = 100f, Strength = 40f, Intelligence = 40f, Speed = 50f };
            Assert.That(new PlayerBuild(fast, null).RunSpeed, Is.EqualTo(10.5f).Within(1e-4));
        }

        [Test]
        public void MagicGuardianSkills_AreReducedByRes()
        {
            // Embers is magic: 120 at T3, Res 100 halves it; Def does nothing.
            var warded = new BaseStats { Hp = 1000f, Mp = 100f, Strength = 40f, Intelligence = 40f, Def = 1000f, Res = 100f };
            var sim = Sim(new PlayerBuild(warded, null), "T3", "steady", "embers", "slam", "cleave");

            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "embers"), 15f);

            Assert.That(sim.Events.First(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "embers").Amount, Is.EqualTo(60f * GuardianRules.DamageScale).Within(1e-3));
        }

        [Test]
        public void GlobalCooldown_BlocksTheNextSkillForAMoment()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);

            Use(sim, Ability.DoubleStrike);
            Use(sim, Ability.Lunge);

            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("Lunge:gcd"));
        }

        [Test]
        public void ASpell_FollowsAnother_AQuarterSecondLater_AndRightAfterEvade()
        {
            // 2026-12-14, after a playtest: the second between skills got in the way of Evade then Fire Bolt.
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);

            Use(sim, Ability.LightningBolt);
            RunFor(sim, 0.3f);
            Use(sim, Ability.FireBolt);
            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.AbilityUsed && e.Id == "FireBolt"), Is.EqualTo(1));

            RunFor(sim, PlayerRules.FireBoltCooldown + 0.1f);
            Use(sim, Ability.Evade);
            Use(sim, Ability.FireBolt);
            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.AbilityUsed && e.Id == "FireBolt"), Is.EqualTo(2));
        }

        [Test]
        public void ASkill_WaitsForUltimateSlashToEnd()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);

            Use(sim, Ability.UltimateSlash);
            RunFor(sim, PlayerRules.GlobalCooldown + 0.05f);
            Assert.That(sim.BlockReason(Ability.LightningBolt), Is.EqualTo("busy"), "blows are still to land");

            RunUntil(sim, s => !s.IsUltimateActive, 3f);
            Assert.That(sim.BlockReason(Ability.LightningBolt), Is.Not.EqualTo("busy"));
        }

        [Test]
        public void MeleeSkills_NeedRange()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");

            Use(sim, Ability.DoubleStrike);

            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("DoubleStrike:range"));
        }

        [Test]
        public void KeenEdge_ShortensDoubleStrikeCooldown()
        {
            var sim = Sim(TestArtifacts.With(TestArtifacts.KeenEdge), "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);

            Use(sim, Ability.DoubleStrike);

            Assert.That(sim.CooldownRemaining(Ability.DoubleStrike), Is.EqualTo(4.5f).Within(1e-4));
        }

        [Test]
        public void Lunge_LeapsInOverTime_AndStrikesOnLanding()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            WaitUntilAt(sim, 8f);
            var start = sim.PlayerPosition;

            Use(sim, Ability.Lunge);
            Assert.That(sim.IsDashing, Is.True);
            Assert.That(sim.LeapProgress, Is.GreaterThanOrEqualTo(0f).And.LessThan(0.2f));
            Assert.That(Vec2.Distance(sim.PlayerPosition, start), Is.LessThan(1.5f), "a leap, not a jump cut");
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "lunge"), Is.Zero);

            // Movement input does nothing in the air.
            RunUntil(sim, s => !s.IsDashing, 1f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));

            Assert.That(sim.Time - sim.Events.Last(e => e.Type == CombatEventType.AbilityUsed && e.Id == "Lunge").Time,
                Is.EqualTo(PlayerRules.LungeLeapTime).Within(Dt));
            Assert.That(sim.InMeleeRange, Is.True);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "lunge"), Is.GreaterThan(0f));
        }

        [Test]
        public void Lunge_GoesAtMostItsDistance()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            sim.ApplyGuardianStatus(GuardianStatus.Stun, 5f);  // it stays put while she backs off
            RunFor(sim, 2.5f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));
            Assert.That(sim.DistanceToGuardian, Is.GreaterThan(PlayerRules.LungeDistance + PlayerRules.DashStopDistance + 1f));
            var start = sim.PlayerPosition;

            Finish(sim, Ability.Lunge);

            Assert.That(Vec2.Distance(sim.PlayerPosition, start), Is.EqualTo(PlayerRules.LungeDistance).Within(0.05));
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "lunge"), Is.Zero);
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("Lunge:range"));
        }

        [Test]
        public void UltimateSlash_OnlyWhileTheGuardianIsOpen()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            Assert.That(sim.BlockReason(Ability.UltimateSlash), Is.EqualTo("opening"));
            Use(sim, Ability.UltimateSlash);
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("UltimateSlash:opening"));

            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);
            Assert.That(sim.BlockReason(Ability.UltimateSlash), Is.Null);
        }

        [Test]
        public void UltimateSlash_BlinksAroundTheGuardian_TwelveTimes_Untouchable()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);
            var hp = sim.PlayerHp;
            var positions = new System.Collections.Generic.List<Vec2>();

            Use(sim, Ability.UltimateSlash);
            Assert.That(sim.CooldownRemaining(Ability.UltimateSlash), Is.EqualTo(PlayerRules.UltimateSlashCooldown).Within(Dt));
            RunUntil(sim, s => { positions.Add(s.PlayerPosition); return !s.IsUltimateActive; }, 3f);

            var hits = sim.Events.Where(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "ultimate_slash").ToArray();
            Assert.That(hits.Length, Is.EqualTo(PlayerRules.UltimateSlashHits));
            var plain = AtT3(PlayerRules.UltimateSlashCoefficient * 40f);
            foreach (var h in hits)
                Assert.That(h.Amount, Is.EqualTo(plain).Within(1e-3).Or.EqualTo(plain * PlayerRules.CritMultiplier).Within(1e-3));
            Assert.That(positions.Distinct().Count(), Is.GreaterThan(6), "she blinks from side to side");
            Assert.That(sim.PlayerHp, Is.EqualTo(hp));
        }

        // ---------- Dash-in and stagger (Combat Spec 2) ----------

        /// <summary>Stands still until the chasing Guardian is about this far from the player.</summary>
        static void WaitUntilAt(CombatSim sim, float distance) => RunUntil(sim, s => s.DistanceToGuardian <= distance, 5f);

        [Test]
        public void DoubleStrike_WithinDashRange_DashesInAndStrikesOnArrival()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            WaitUntilAt(sim, 6.5f);
            Assert.That(sim.InMeleeRange, Is.False);

            Use(sim, Ability.DoubleStrike);
            Assert.That(sim.IsDashing, Is.True);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.Zero, "it lands on arrival, not at once");
            Assert.That(sim.CooldownRemaining(Ability.DoubleStrike), Is.Zero);
            RunUntil(sim, s => !s.IsDashing, PlayerRules.DashMaxTime);

            Assert.That(sim.InMeleeRange, Is.True);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.GreaterThan(0f));
            Assert.That(sim.CooldownRemaining(Ability.DoubleStrike), Is.GreaterThan(0f));
        }

        [Test]
        public void Dash_IgnoresMovementInput()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            WaitUntilAt(sim, 6.5f);
            Use(sim, Ability.DoubleStrike);
            var away = (sim.PlayerPosition - sim.GuardianPosition).Normalized();

            RunUntil(sim, s => !s.IsDashing, PlayerRules.DashMaxTime, _ => new PlayerInput(away));

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.GreaterThan(0f));
        }

        [Test]
        public void AutoAttack_DashesInWhileStanding_ButNotWhileMoving()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            sim.Step(Dt, PlayerInput.None.WithToggleAutoAttack());
            WaitUntilAt(sim, 9f);
            // Backing off keeps her out: a swing never pulls a moving (dodging) player in.
            RunFor(sim, 0.5f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.DashStarted), Is.False);

            WaitUntilAt(sim, 6.5f);
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "auto"), 1f);

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.DashStarted && e.Id == "auto"), Is.True);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "auto"), Is.GreaterThan(0f));
        }

        [Test]
        public void MeleeSkills_BeyondDashRange_AreRejected()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Assert.That(sim.DistanceToGuardian, Is.GreaterThan(PlayerRules.DashInRange));

            Use(sim, Ability.DoubleStrike);

            Assert.That(sim.IsDashing, Is.False);
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("DoubleStrike:range"));
        }

        [Test]
        public void Hit_StaggersTheGuardian_SoItNeitherChasesNorStrikesBack()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle));

            Use(sim, Ability.DoubleStrike);
            Assert.That(sim.IsStaggered, Is.True);
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.GuardianStaggered).Amount, Is.EqualTo(PlayerRules.DoubleStrikeStagger));
            var at = sim.GuardianPosition;
            var hp = sim.PlayerHp;

            // Back off while it reels: it does not follow or swing.
            RunUntil(sim, s => !s.IsStaggered, 2f, s => new PlayerInput((s.PlayerPosition - s.GuardianPosition).Normalized()));

            Assert.That(Vec2.Distance(sim.GuardianPosition, at), Is.LessThan(1e-4f));
            Assert.That(sim.PlayerHp, Is.EqualTo(hp));
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle));
        }

        [Test]
        public void Hit_DoesNotStaggerATell()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 10f);
            var skill = sim.CurrentSkill;

            Use(sim, Ability.DoubleStrike);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "double_strike"), Is.GreaterThan(0f));
            Assert.That(sim.IsStaggered, Is.False);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Tell));
            Assert.That(sim.CurrentSkill, Is.SameAs(skill));
        }

        [Test]
        public void Stagger_DelaysASkillThatCameDue_UntilItRecovers()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            // Strike just before its first skill is due (the steady strategy's first skill comes after one interval).
            var due = GuardianStrategy.Create("steady").Interval;
            RunUntil(sim, s => s.Time >= due - 0.35f, due);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle));
            Finish(sim, Ability.DoubleStrike);
            Assert.That(sim.IsStaggered, Is.True);
            Assert.That(sim.Time, Is.LessThan(due));

            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 3f);

            var staggered = sim.Events.Last(e => e.Type == CombatEventType.GuardianStaggered);
            var tell = sim.Events.First(e => e.Type == CombatEventType.TellStarted);
            Assert.That(tell.Time, Is.GreaterThanOrEqualTo(staggered.Time + PlayerRules.DoubleStrikeStagger - 1e-3f));
            Assert.That(tell.Time, Is.LessThan(staggered.Time + PlayerRules.DoubleStrikeStagger + 0.1f));
        }

        // ---------- Body radius (Combat Spec 4.8) ----------

        static CombatSim Lion(params string[] skills) => new CombatSim(PrototypeContent.StarterBuild,
            skills.Length == 0 ? PrototypeContent.DefaultSetup : new GuardianSetup("T3", skills, "steady"), seed: 1,
            PrototypeContent.GuardianById("columbia_lion"));

        [Test]
        public void BodyRadius_TheGuardianStopsItsChaseAtItsBody_NotItsCentre()
        {
            var sim = Lion();
            var radius = sim.Guardian.BodyRadius;
            Assert.That(radius, Is.GreaterThan(1f), "the lion is long; the player should not stand under its chin");

            RunUntil(sim, s => s.Phase != GuardianPhase.Idle, 4f);  // stand still while it closes in
            var centre = Vec2.Distance(sim.PlayerPosition, sim.GuardianPosition);

            Assert.That(centre, Is.EqualTo(GuardianRules.ChaseStopDistance + radius).Within(0.2));
            Assert.That(sim.DistanceToGuardian, Is.EqualTo(GuardianRules.ChaseStopDistance).Within(0.2));
            Assert.That(sim.InMeleeRange, Is.True);
        }

        [Test]
        public void BodyRadius_GrowsAreasCentredOnTheGuardian()
        {
            var sim = Lion("slam");
            RunUntil(sim, s => s.ActiveTelegraphs.Count > 0, 20f);

            var slam = (CircleArea)sim.ActiveTelegraphs[0].Area;
            Assert.That(slam.Radius, Is.EqualTo(PrototypeContent.Skill("slam").Range + sim.Guardian.BodyRadius).Within(1e-4));
        }

        [Test]
        public void BodyRadius_ThePlayerCannotWalkIntoTheBody()
        {
            var sim = Lion();
            RunFor(sim, 3f, s => new PlayerInput((s.GuardianPosition - s.PlayerPosition).Normalized()));

            Assert.That(Vec2.Distance(sim.PlayerPosition, sim.GuardianPosition), Is.GreaterThanOrEqualTo(sim.Guardian.BodyRadius - 1e-3));
            Assert.That(sim.DistanceToGuardian, Is.EqualTo(0f).Within(1e-3));
        }

        // ---------- Guardian skills, tells, recovery ----------

        [Test]
        public void StandingInCleave_TakesFullDamage_ThenTheOpeningRaisesCritChance()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            Assert.That(sim.CritChance, Is.Zero);

            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);

            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "cleave"), Is.EqualTo(200f * GuardianRules.DamageScale));
            Assert.That(sim.CritChance, Is.EqualTo(PlayerRules.OpeningCritBonus));
        }

        [Test]
        public void UltimateSlash_OutHitsOverpower()
        {
            Assert.That(PlayerRules.UltimateSlashHits * PlayerRules.UltimateSlashCoefficient, Is.GreaterThan(8f), "Overpower was 8 × Strength");
        }

        [Test]
        public void Opening_CritsAboutHalfTheTime()
        {
            var crits = 0;
            const int fights = 200;
            for (var seed = 1; seed <= fights; seed++)
            {
                var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed);
                Engage(sim);
                RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);
                Finish(sim, Ability.DoubleStrike);  // it dashes back in (the hit threw her back); the first hit lands in the opening
                var first = sim.Events.First(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "double_strike");
                if (sim.Events.Any(e => e.Type == CombatEventType.CriticalHit && e.Id == "double_strike" && e.Time == first.Time)) crits++;
            }
            Assert.That(crits / (double)fights, Is.EqualTo(PlayerRules.OpeningCritBonus).Within(0.1));
        }

        [Test]
        public void WalkingOutOfSlam_DuringTheTell_AvoidsIt()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            var away = (sim.PlayerPosition - sim.GuardianPosition).Normalized();
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 3f, _ => new PlayerInput(away));

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.SkillMissed && e.Id == "slam"), Is.True);
            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "slam"), Is.Zero);
        }

        [Test]
        public void StandingInSlam_TakesBaseDamage_AtAnyTier()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T5", "steady", "slam", "cleave", "charge");
            Engage(sim);

            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);

            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "slam"), Is.EqualTo(250f * GuardianRules.DamageScale).Within(1e-3));
        }

        // Tells scale by tier (Combat Spec 4.1) but never drop below the skill's fair minimum.
        [TestCase("T1", "slam", 1.6f * 1.4f * GuardianRules.TellSpeed)]
        [TestCase("T3", "slam", 1.6f * GuardianRules.TellSpeed)]
        [TestCase("T5", "slam", 1.6f * 0.8f * GuardianRules.TellSpeed)]
        [TestCase("T5", "embers", 0.9f)]   // 1.0 × 0.8 × 0.85 = 0.68 is below Embers' minimum of 0.9
        public void Tells_ScaleByTier_WithAFloor(string tier, string skill, float expected)
        {
            var sim = Sim(PrototypeContent.StarterBuild, tier, "steady", skill, "cleave", "charge");

            RunUntil(sim, s => s.ActiveTelegraphs.Count > 0, 15f);

            var t = sim.ActiveTelegraphs[0];
            Assert.That(t.Tell, Is.EqualTo(expected).Within(1e-4));
            Assert.That(t.HitTime - sim.Time, Is.EqualTo(expected).Within(Dt * 1.5f));
        }

        [Test]
        public void ShockRings_AreSafeUpClose()
        {
            // With nothing else to use, the ring is still used, and misses her in its hole.
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "rings");
            Engage(sim);

            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.SkillMissed && e.Id == "rings"), Is.True);
        }

        [Test]
        public void EachGuardianFightsItsOwnWay_TheLionHitsHarder_AndTheScholarCastsSooner()
        {
            Assert.That(PrototypeContent.GuardianById("columbia_lion").SkillDamage, Is.EqualTo(1.25f));
            Assert.That(PrototypeContent.GuardianById("alma_mater").SkillPace, Is.EqualTo(0.75f));
            var keeper = PrototypeContent.GuardianById("book_keeper");
            Assert.That((keeper.SkillDamage, keeper.SkillPace), Is.EqualTo((1f, 1f)), "the one of many areas, as it was");

            float FirstCleave(float skillDamage)
            {
                var lion = Bare("columbia_lion");
                lion.SkillDamage = skillDamage;
                var sim = new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", new[] { "cleave" }, "steady"), seed: 1, lion);
                Engage(sim);
                RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "cleave"), 20f);
                return sim.Events.First(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "cleave").Amount;
            }
            Assert.That(FirstCleave(1.25f) / FirstCleave(1f), Is.EqualTo(1.25f).Within(0.01f));

            var scholar = Bare("alma_mater");
            scholar.SkillPace = 0.75f;
            var fast = new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", new[] { "bone_spikes" }, "steady"), seed: 1, scholar);
            Assert.That(fast.SkillInterval, Is.EqualTo(5f * 0.75f).Within(1e-4f));
            RunUntil(fast, s => s.Phase == GuardianPhase.Tell, 10f);
            Assert.That(fast.Time, Is.EqualTo(3.75f).Within(0.1f), "its first skill comes a quarter sooner");
            Assert.That(fast.TellFor(PrototypeContent.Skill("bone_spikes")), Is.EqualTo(Sim(PrototypeContent.StarterBuild, "T3", "steady", "bone_spikes").TellFor(PrototypeContent.Skill("bone_spikes"))), "the tell is the tier's, untouched");
        }

        [TestCase("steady")]
        [TestCase("reactive")]
        [TestCase("aggressive")]
        [TestCase("combo")]
        public void ARing_GivesWayToAnotherSkill_WhileSheStandsInItsHole(string strategy)
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T1", strategy, "rings", "bone_spikes", "embers", "arcane_lance");
            sim.Training = new TrainingRules { PlayerHpFloor = 1f };  // she stands and takes it
            Engage(sim);
            int seen = 0, others = 0;
            for (var k = 0; k < 60f / Dt; k++)
            {
                sim.Step(Dt, new PlayerInput((sim.GuardianPosition - sim.PlayerPosition).Normalized()));
                for (; seen < sim.Events.Count; seen++)
                {
                    var e = sim.Events[seen];
                    if (e.Type != CombatEventType.TellStarted) continue;
                    if (e.Id == "rings") Assert.That(sim.DistanceToGuardian, Is.GreaterThanOrEqualTo(PrototypeContent.Skill("rings").InnerRadius - 0.2f), "only when it can reach her");
                    else others++;
                }
            }
            Assert.That(others, Is.GreaterThan(5), "it keeps attacking with what can hit her");
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.PlayerDamaged && e.Id != "guardian_auto"), "standing against it is not safe");
        }

        // Def 18 (18/118 ≈ 15.3% less); Guard: 60% less. Cleave is physical.
        [Test]
        public void EveryGuardianSkill_DoesAQuarterMoreThanItsListedDamage_InEveryFight()
        {
            // 2026-12-14: fights were to be shorter both ways (her basic skills went up about 30% the same day).
            Assert.That(GuardianRules.DamageScale, Is.EqualTo(1.25f));
            float Cleave(float? scale)
            {
                var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
                if (scale.HasValue) sim.GuardianDamageScale = scale.Value;
                Engage(sim);
                RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f);
                return DamageTo(sim, CombatEventType.PlayerDamaged, "cleave");
            }
            Assert.That(Cleave(null), Is.EqualTo(Cleave(1f) * 1.25f).Within(1e-3), "the default is the scale");
            Assert.That(Cleave(1f), Is.EqualTo(PrototypeContent.Skill("cleave").BaseDamage).Within(1e-3));
        }

        [Test]
        public void DefAndGuard_ReducePhysicalDamage()
        {
            var expected = 200f * GuardianRules.DamageScale * (1f - 18f / 118f) * 0.4f;
            var tough = new BaseStats { Hp = 1000f, Mp = 100f, Strength = 40f, Intelligence = 40f, Def = 18f };
            var sim = Sim(new PlayerBuild(tough, null), "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            Use(sim, Ability.Guard);
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 3f);

            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "cleave"), Is.EqualTo(expected).Within(1e-3));
        }

        [Test]
        public void TypeTraits_OnlyApplyToTheirCreatureType()
        {
            var fang = PrototypeContent.Build("columbia_lions_fang");
            Assert.That(fang.VersusType(TraitEffectKind.DamageDealtVsType, CreatureType.Beast), Is.EqualTo(1.2f).Within(1e-6));
            Assert.That(fang.VersusType(TraitEffectKind.DamageDealtVsType, CreatureType.Undead), Is.EqualTo(1f));
        }

        // ---------- Columbia artifact traits ----------

        [Test]
        public void ArtifactSkill_CutsDamageTaken()
        {
            // Slam 250 at T3; the cloak's Def 8 → 8/108 less; its skill takes 30% off for 4 s.
            var sim = Sim(TestArtifacts.With(TestArtifacts.WardCloak), "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 3f);

            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "slam"), Is.EqualTo(250f * GuardianRules.DamageScale * (1f - 8f / 108f) * 0.7f).Within(1e-2));
            Assert.That(sim.ArtifactSkillCooldownRemaining(SkillBarSlot.Slot1), Is.GreaterThan(20f));
            Assert.That(sim.GcdRemaining, Is.Zero);
        }

        [Test]
        public void SkillBarSlot_WithNoSkill_IsRejected()
        {
            var sim = Sim(PrototypeContent.Build("wreath_of_alma_mater"), "T3", "steady", "slam", "cleave", "charge");
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.AbilityRejected).Id, Is.EqualTo("Slot1:none"));
        }

        // ---------- Skill bar and auto-attack toggle (Combat Spec 3.2) ----------

        [Test]
        public void SkillBar_DefaultsToArtifactsWithSkills_AndCanBeRearranged()
        {
            Assert.That(Sim(PrototypeContent.GearedBuild, "T3", "steady", "slam", "cleave", "charge").ArtifactSkillBar, Is.All.Null,
                "no Columbia artifact has a skill now: the Wreath, the Fang and the Robe are passive or triggered");

            var build = TestArtifacts.With(PrototypeContent.Artifact("wreath_of_alma_mater"), PrototypeContent.Artifact("columbia_lions_fang"), TestArtifacts.WardCloak);
            var sim = Sim(build, "T3", "steady", "slam", "cleave", "charge");
            Assert.That(sim.ArtifactSkillBar, Is.EqualTo(new[] { "ward_cloak", null, null, null, null, null }),
                "only the cloak has an artifact skill; the Wreath and Fang are passive");

            sim.SwapArtifactSkills(SkillBarSlot.Slot1, SkillBarSlot.Slot6);
            Assert.That(sim.ArtifactAt(SkillBarSlot.Slot6).Id, Is.EqualTo("ward_cloak"));
            Assert.That(sim.ArtifactAt(SkillBarSlot.Slot1), Is.Null);

            sim.SetArtifactSkillBar(new[] { null, "ward_cloak" });
            Assert.That(sim.ArtifactAt(SkillBarSlot.Slot2).Id, Is.EqualTo("ward_cloak"));
            Assert.Throws<System.ArgumentException>(() => sim.SetArtifactSkillBar(new[] { "wreath_of_alma_mater" }), "no skill");
            Assert.Throws<System.ArgumentException>(() => sim.SetArtifactSkillBar(new[] { "ward_cloak", "ward_cloak" }));
            Assert.Throws<System.ArgumentException>(() => sim.SetArtifactSkillBar(new string[7]));
        }

        [Test]
        public void AutoAttack_IsOffUntilToggled()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunFor(sim, 3f);
            Assert.That(sim.AutoAttacking, Is.False);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "auto"), Is.Zero);

            sim.Step(Dt, PlayerInput.None.WithToggleAutoAttack());
            RunFor(sim, 3f);
            Assert.That(sim.AutoAttacking, Is.True);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "auto"), Is.GreaterThan(0f));

            sim.Step(Dt, PlayerInput.None.WithToggleAutoAttack());
            Assert.That(sim.AutoAttacking, Is.False);
        }

        [Test]
        public void LionsPelt_TakesATenthOffAllDamage()
        {
            var pelt = PrototypeContent.Build("columbia_lions_pelt");
            Assert.That(pelt.DamageTaken, Is.EqualTo(0.9f).Within(1e-6));
            Assert.That(PrototypeContent.StarterBuild.DamageTaken, Is.EqualTo(1f));

            // Slam 250 at T3, physical: the Pelt's Def 15 takes 15/115 off, its trait a tenth of the rest.
            var sim = Sim(pelt, "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "slam"), 15f);
            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "slam"), Is.EqualTo(250f * GuardianRules.DamageScale * (1f - 15f / 115f) * 0.9f).Within(1e-2));
        }

        [Test]
        public void LionsPelt_BeastForm_RaisesStrengthAndRunSpeedForTenSeconds()
        {
            var sim = Sim(PrototypeContent.Build("columbia_lions_pelt"), "T3", "steady", "slam", "cleave", "charge");
            Assert.That(sim.ArtifactSkillBar[0], Is.EqualTo("columbia_lions_pelt"));
            var speed = sim.PlayerRunSpeed;
            Assert.That(sim.PlayerStrength, Is.EqualTo(40f));
            Assert.That(sim.StatBuffRemaining, Is.Zero);

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(sim.PlayerStrength, Is.EqualTo(52f).Within(1e-3));
            Assert.That(sim.PlayerRunSpeed, Is.EqualTo(speed * 1.2f).Within(1e-3));
            Assert.That(sim.PlayerIntelligence, Is.EqualTo(40f), "only Strength and speed");
            Assert.That(sim.StatBuffRemaining, Is.EqualTo(10f).Within(0.1f));
            Assert.That(sim.ArtifactSkillCooldownRemaining(SkillBarSlot.Slot1), Is.GreaterThan(40f));
            Assert.That(sim.GcdRemaining, Is.Zero);

            // A second press while it is on cooldown does nothing.
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.AbilityUsed && e.Id == "columbia_lions_pelt"), Is.EqualTo(1));

            RunFor(sim, 10.2f);
            Assert.That(sim.PlayerStrength, Is.EqualTo(40f));
            Assert.That(sim.PlayerRunSpeed, Is.EqualTo(speed).Within(1e-3));
            Assert.That(sim.StatBuffRemaining, Is.Zero);
        }

        [Test]
        public void ManaBolt_IsTheHuntersCharmsSkill_FliesAfterTheGuardian_AndAlwaysLands()
        {
            var bare = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Assert.That(bare.BlockReason(Ability.FireBolt), Is.Null);
            Assert.That(bare.ArtifactSkillBlockReason(SkillBarSlot.Slot1), Is.EqualTo("none"), "without the Charm there is no Mana Bolt");

            var sim = Sim(PrototypeContent.Build(PrototypeContent.CharmId), "T3", "steady", "cleave", "slam", "charge");
            var mp = sim.PlayerMp;
            // Cast from where she starts, out of melee; no aim is given.
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(sim.Projectiles.Single().Kind, Is.EqualTo(Ability.ManaBolt));
            Assert.That(sim.PlayerMp, Is.GreaterThanOrEqualTo(mp), "an item's skill costs no mana");

            RunUntil(sim, s => s.Projectiles.Count == 0, 3f);
            // 60 + 1 × 40 Intelligence, magic, against T3's Res 10.
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "mana_bolt"), Is.EqualTo(100f * (1f - PlayerRules.Rating(10f))).Within(1e-2));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.SpellMissed), Is.False);
            Assert.That(sim.ArtifactSkillCooldownRemaining(SkillBarSlot.Slot1), Is.GreaterThan(0f).And.LessThanOrEqualTo(PlayerRules.ManaBoltCooldown));
        }

        [Test]
        public void ManaBolt_HasNoElement_ALoreTargetIgnoresIt()
        {
            // Aimed at a bookshelf, it still goes for the Book Keeper and burns nothing.
            var sim = new CombatSim(PrototypeContent.Build(PrototypeContent.CharmId), new GuardianSetup("T3", new[] { "cleave" }, "steady"), 1, PrototypeContent.GuardianById("book_keeper"));
            var shelf = sim.Guardian.LoreTargets[0].Id;
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1, shelf));
            RunUntil(sim, s => s.Projectiles.Count == 0, 3f);

            Assert.That(sim.IsLoreSpent(shelf), Is.False);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.LoreTriggered), Is.False);
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "mana_bolt"), Is.GreaterThan(0f));
        }

        [Test]
        public void StaffOfAlmaMater_SteelBind_HoldsTheGuardianForTwoSecondsAndDealsLightDamage()
        {
            var staff = PrototypeContent.Build("staff_of_alma_mater");
            Assert.That((staff.GearScore, staff.MaxMp), Is.EqualTo((4, 200f)), "Mythic: +45 Intelligence, +100 MP");
            var sim = Sim(staff, "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            // The vines are called on the spot where the Guardian stands and rise 0.8 s later.
            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(sim.IsGuardianBound, Is.False, "not yet");
            Assert.That(sim.PlayerStrikes.Single().SkillId, Is.EqualTo("steel_bind"));
            RunFor(sim, 0.8f);

            Assert.That(sim.IsGuardianBound, Is.True);
            Assert.That(sim.BindRemaining, Is.EqualTo(2f).Within(0.1f));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.TellInterrupted), Is.False, "a bind is not a stun: its skill goes on");
            // 0.5 × 110.5 Intelligence, magic, against T3's Res 10.
            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "staff_of_alma_mater"),
                Is.EqualTo(0.5f * 110.5f * (1f - PlayerRules.Rating(10f))).Within(1e-2));
            RunFor(sim, 2.1f);
            Assert.That(sim.IsGuardianBound, Is.False);
            Assert.That(sim.ArtifactSkillCooldownRemaining(SkillBarSlot.Slot1), Is.GreaterThan(20f));
        }

        static CombatSim SimVs(string guardianId, PlayerBuild build) =>
            // The boss as he is; the others without what they wear, for plain numbers.
            new CombatSim(build, new GuardianSetup("T3", new[] { "slam", "cleave", "rings" }, "steady"), 1,
                PrototypeContent.GuardianById(guardianId).Boss ? PrototypeContent.GuardianById(guardianId) : Bare(guardianId));

        [Test]
        public void Guardians_WearTheArtifactsTheyDrop_AndHaveTheirStatsPassivesAndSkills()
        {
            // Every Guardian but the Book Keeper wears its loot.
            foreach (var g in PrototypeContent.Guardians)
                Assert.That(g.Held, g.Id == "book_keeper" ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Empty : Is.EqualTo(g.LootPool), g.Id);

            // Alma Mater: the Wreath (+200 HP, +12 Res) and the Staff (+45 Intelligence x1.3, Steel Bind).
            var alma = PrototypeContent.GearOf(PrototypeContent.GuardianById("alma_mater"));
            Assert.That((alma.Hp, alma.Res, alma.Def, alma.DamageTaken), Is.EqualTo((200f, 12f, 0f, 1f)));
            Assert.That(alma.Intelligence, Is.EqualTo(45f * 1.3f).Within(1e-3f));
            var bind = alma.Skills.Single();
            Assert.That((bind.Skill.Id, bind.Cooldown, bind.Skill.Shape, bind.Skill.Pulses, bind.Skill.Range, bind.Skill.Tell),
                Is.EqualTo(("steel_bind", 25f, AreaShape.CirclesOnPlayer, 1, 2.5f, 0.8f)));
            Assert.That((bind.Skill.PlayerStatus, bind.Skill.StatusDuration), Is.EqualTo((PlayerStatus.Root, 2f)), "it roots her as it binds a Guardian");
            Assert.That(bind.Skill.BaseDamage, Is.EqualTo(0.5f * 45f * 1.3f).Within(1e-3f));

            // The Columbia Lion: the Fang (+20 Strength) and the Pelt (+200 HP, +15 Def, +10 Speed, 10% less damage, Beast Form).
            var lionProfile = PrototypeContent.GuardianById("columbia_lion");
            var lion = PrototypeContent.GearOf(lionProfile);
            Assert.That((lion.Hp, lion.Def, lion.Speed, lion.Strength), Is.EqualTo((200f, 15f, 10f, 20f)));
            Assert.That(lion.DamageTaken, Is.EqualTo(0.9f).Within(1e-6f));
            var beast = lion.Skills.Single();
            Assert.That((beast.Skill.Id, beast.Skill.Name, beast.Cooldown, beast.Skill.Shape, beast.Skill.BuffDuration), Is.EqualTo(("beast_form", "Beast Form", 45f, AreaShape.None, 10f)));
            Assert.That((beast.Skill.BuffDamageMultiplier, beast.Skill.BuffSpeedMultiplier), Is.EqualTo((1.3f, 1.2f)));

            // In a fight: more health, and a hit is cut by its Def and by the Pelt's 10%.
            var worn = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, 1, lionProfile);
            var bare = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, 1, Bare("columbia_lion"));
            Assert.That(worn.GuardianMaxHp, Is.EqualTo(bare.GuardianMaxHp + 200f));
            Assert.That(worn.GuardianMoveSpeed, Is.EqualTo(GuardianRules.MoveSpeed * 1.1f).Within(1e-4f));
            foreach (var sim in new[] { worn, bare }) { Engage(sim); Finish(sim, Ability.DoubleStrike); }
            var tierDef = PrototypeContent.Tier("T3").Def;
            Assert.That(DamageTo(worn, CombatEventType.GuardianDamaged, "double_strike") / DamageTo(bare, CombatEventType.GuardianDamaged, "double_strike"),
                Is.EqualTo(0.9f * (1f - PlayerRules.Rating(tierDef + 15f)) / (1f - PlayerRules.Rating(tierDef))).Within(1e-3f));

            // Beast Form is in its setup and comes round every third skill, but only when the Pelt's 45 s cooldown allows
            // (another of its skills is used in its place meanwhile).
            var used = new System.Collections.Generic.List<(float At, string Id)>();
            var fight = new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", new[] { "maul", "cleave", "beast_form" }, "steady"), 1, lionProfile);
            fight.GuardianDamageScale = 1f;  // not about damage: at the listed damage she lives through the script
            for (var t = 0f; t < 55f && fight.Outcome == CombatOutcome.Ongoing; t += Dt)
            {
                var id = fight.Phase == GuardianPhase.Tell ? fight.CurrentSkill?.Id : null;
                if (id == "beast_form" && (used.Count == 0 || fight.Time - used[used.Count - 1].At > 5f)) used.Add((fight.Time, id));
                fight.Step(Dt, new PlayerInput(new Vec2(1f, 0f)));
            }
            Assert.That(used.Count, Is.InRange(1, 2));
            if (used.Count == 2) Assert.That(used[1].At - used[0].At, Is.GreaterThanOrEqualTo(45f - 1f));
        }

        [Test]
        public void SageStaff_HolyArrow_IsCastThenFliesWhereItWasAimed_AndCanMiss()
        {
            var build = PrototypeContent.Build("sage_staff");
            Assert.That((build.GearScore, build.IsRanged, build.Intelligence), Is.EqualTo((4, true, 90f)), "Mythic staff: +50 Intelligence");
            Assert.That((build.DamageDealt(DamageType.Magic), build.DamageDealt(DamageType.Physical)), Is.EqualTo((1.3f, 1f)));

            // Aimed at the Guardian (no aim point given): 0.8 s of cast, then a shot down the lane; 5 x Intelligence, magic,
            // +30% from the staff; the Lion (a Beast, Res 0 + T3's 10) takes it as it is.
            var lion = SimVs("columbia_lion", build);
            lion.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(lion.IsWielding, Is.True);
            RunFor(lion, 0.7f);
            Assert.That(lion.Projectiles, Is.Empty, "still casting");
            Assert.That(DamageTo(lion, CombatEventType.GuardianDamaged, "sage_staff"), Is.EqualTo(0f));
            RunFor(lion, 0.2f);
            Assert.That(lion.Projectiles.Count(p => p.Skill != null && p.Skill.Id == "holy_arrow"), Is.EqualTo(1), "loosed");
            RunFor(lion, 1.5f);
            Assert.That(DamageTo(lion, CombatEventType.GuardianDamaged, "sage_staff"),
                Is.EqualTo(5f * 90f * 1.3f * (1f - PlayerRules.Rating(10f))).Within(0.05f));
            Assert.That(lion.ArtifactSkillCooldownRemaining(SkillBarSlot.Slot1), Is.EqualTo(15f - 2.4f).Within(0.2f));

            // Aimed away from the Guardian, it flies its 34 m and misses.
            var miss = SimVs("columbia_lion", build);
            miss.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1, aim: miss.PlayerPosition + new Vec2(10f, 0f)));
            RunFor(miss, 0.8f + 34f / 30f + 0.2f);
            Assert.That(DamageTo(miss, CombatEventType.GuardianDamaged, "sage_staff"), Is.EqualTo(0f));
            Assert.That(miss.Events.Any(e => e.Type == CombatEventType.SpellMissed && e.Id == "sage_staff"), Is.True);

            // Alma Mater is Undead (Res 400 + 10): the same arrow, doubled.
            var alma = SimVs("alma_mater", build);
            alma.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            RunFor(alma, 2.5f);
            Assert.That(DamageTo(alma, CombatEventType.GuardianDamaged, "sage_staff"),
                Is.EqualTo(5f * 90f * 1.3f * 2f * (1f - PlayerRules.Rating(410f))).Within(0.05f));
        }

        [Test]
        public void SageSword_MakesPhysicalDamageHoly_AndJudgementFallsWhereTheGuardianStood()
        {
            var build = PrototypeContent.Build("sage_sword");
            Assert.That((build.GearScore, build.IsRanged, build.HolyStrikes, build.Strength), Is.EqualTo((4, false, true, 85f)));
            Assert.That((build.DamageDealt(DamageType.Physical), build.DamageDealt(DamageType.Magic)), Is.EqualTo((1.2f, 1f)));
            Assert.That(PrototypeContent.Artifact("sage_sword").CanOffHand, Is.True, "a one-handed sword");
            Assert.That(PrototypeContent.Build("sage_staff", "sage_sword").SlotOf(PrototypeContent.Artifact("sage_sword")), Is.EqualTo(ArtifactSlot.LeftHand));

            // Judgement: twelve swords called 0.25 s apart, each landing 1 s after its call on the spot where the Guardian
            // stood when it was called: 1 x Strength each (a blow of Ultimate Slash), physical, +20%, no crit.
            var blow = 85f * 1.2f * (1f - PlayerRules.Rating(10f));
            Assert.That(12f * 85f * 1.2f, Is.EqualTo(ItemBudget.StrongestHit(85f) / PlayerRules.CritMultiplier * 1.2f).Within(1e-2f), "twelve Ultimate Slash blows, +20%");
            var lion = SimVs("columbia_lion", build);
            lion.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            Assert.That(lion.PlayerStrikes, Has.Count.EqualTo(1), "the first is called at once");
            Assert.That(Vec2.Distance(lion.PlayerStrikes[0].Position, lion.GuardianPosition), Is.LessThan(0.3f), "where the Guardian stood when it was called (it has taken a step since)");
            Assert.That(DamageTo(lion, CombatEventType.GuardianDamaged, "sage_sword"), Is.EqualTo(0f), "it has not landed yet");
            var landed = 0;
            var missed = 0;
            for (var t = 0f; t < 11 * 0.25f + 1.2f; t += Dt)
            {
                lion.Step(Dt, new PlayerInput(Vec2.Zero));
                landed = lion.Events.Count(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "sage_sword");
                missed = lion.Events.Count(e => e.Type == CombatEventType.SpellMissed && e.Id == "sage_sword");
            }
            Assert.That(landed + missed, Is.EqualTo(12), "every sword lands or misses");
            Assert.That(lion.IsWielding, Is.False);
            Assert.That(DamageTo(lion, CombatEventType.GuardianDamaged, "sage_sword"), Is.EqualTo(landed * blow).Within(0.05f * 12));

            // Held still (Steel Bind is the combo; here Alma Mater simply has not moved yet), every sword that falls in the
            // first seconds lands; against the Undead each is doubled, her physical damage being Holy.
            var alma = SimVs("alma_mater", build);
            alma.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.Slot1));
            var stood = alma.GuardianPosition;
            RunFor(alma, 1.05f);
            if (Vec2.Distance(alma.GuardianPosition, stood) <= 2.6f + PrototypeContent.GuardianById("alma_mater").BodyRadius)
                Assert.That(alma.Events.First(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "sage_sword").Amount,
                    Is.EqualTo(85f * 1.2f * 2f * (1f - PlayerRules.Rating(PrototypeContent.GuardianById("alma_mater").Def + 10f))).Within(0.05f));
        }

        [Test]
        public void OriginSage_UsesTheSkillsOfWhatHeHolds_OnTheirCooldowns_AndHisArrowDoesNotMoveHim()
        {
            var sage = PrototypeContent.Boss;
            Assert.That(sage.Held, Is.EqualTo(new[] { "sage_staff", "sage_sword" }));
            Assert.That(PrototypeContent.LootPool(sage.Id).Select(a => a.Id), Is.EqualTo(sage.Held), "a win gives what he holds");
            Assert.That(PrototypeContent.Skills.Select(s => s.Id), Has.No.Member("holy_arrow").And.No.Member("judgement"), "not basic skills: they come with the items");

            // His skills are the items' own, with the stats the items give him (Intelligence 50, Strength 45; he has none
            // of his own) and the items' passives.
            var held = PrototypeContent.HeldSkills(sage);
            Assert.That(held.Select(s => s.Id), Is.EqualTo(new[] { "holy_arrow", "judgement" }));
            var (arrow, judgement) = (held[0], held[1]);
            Assert.That((arrow.Shape, arrow.Stays, arrow.Range, arrow.Width, arrow.Tell), Is.EqualTo((AreaShape.Line, true, 34f, 2.4f, 0.8f)));
            Assert.That(arrow.BaseDamage, Is.EqualTo(5f * 50f * 1.3f).Within(1e-3f), "the staff's +50 Intelligence and +30% magic are his too");
            Assert.That((judgement.Shape, judgement.Range, judgement.Pulses, judgement.PulseInterval, judgement.Tell),
                Is.EqualTo((AreaShape.CirclesOnPlayer, 2.6f, 12, 0.25f, 1.0f)));
            Assert.That(judgement.BaseDamage, Is.EqualTo(1f * 45f * 1.2f).Within(1e-3f), "the sword's +45 Strength and +20% physical are his too");

            // In a setup, his artifact skills take their turn like any other, on the items' cooldowns: Judgement (40 s)
            // is not used again while it is not ready, and another skill is used in its place.
            var sim = new CombatSim(PrototypeContent.StarterBuild, new GuardianSetup("T3", new[] { "arc_burst", "holy_arrow", "judgement" }, "steady"), 1, sage);
            sim.GuardianDamageScale = 1f;  // not about damage: at the listed damage she lives through the script
            var used = new System.Collections.Generic.List<(float At, string Id)>();
            Vec2? before = null;
            var movedByArrow = 0f;
            for (var t = 0f; t < 36f && sim.Outcome == CombatOutcome.Ongoing; t += Dt)
            {
                var skill = sim.Phase == GuardianPhase.Tell ? sim.CurrentSkill?.Id : null;
                if (skill != null && (used.Count == 0 || used[used.Count - 1].Id != skill || sim.Time - used[used.Count - 1].At > 4f)) used.Add((sim.Time, skill));
                if (skill == "holy_arrow") before ??= sim.GuardianPosition;
                else if (before != null) { movedByArrow = Vec2.Distance(before.Value, sim.GuardianPosition); before = null; }
                sim.Step(Dt, new PlayerInput(new Vec2(1f, 0f), Ability.None));
            }
            Assert.That(used.Select(u => u.Id).Take(3), Is.EqualTo(new[] { "arc_burst", "holy_arrow", "judgement" }));
            Assert.That(used.Count(u => u.Id == "judgement"), Is.EqualTo(1), "its 40 s cooldown holds for him too");
            Assert.That(used.Count, Is.GreaterThanOrEqualTo(4), "he goes on with his other skills meanwhile");
            Assert.That(used.Skip(3).Select(u => u.Id), Has.No.Member("judgement"));
            Assert.That(movedByArrow, Is.LessThan(0.5f), "an arrow is shot, not charged");
        }

        [Test]
        public void RangedWeapon_ChangesOnlyHowSheMoves_EveryAbilityAndAutoAttackStillWork()
        {
            Assert.That(PrototypeContent.Build("staff_of_alma_mater").IsRanged, Is.True);
            Assert.That(PrototypeContent.GearedBuild.IsRanged, Is.False, "the Fang is a blade");
            Assert.That(PrototypeContent.StarterBuild.IsRanged, Is.False);

            var sim = Sim(PrototypeContent.Build("staff_of_alma_mater"), "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            foreach (var ability in new[] { Ability.DoubleStrike, Ability.Lunge, Ability.Evade, Ability.LightningBolt, Ability.FireBolt })
                Assert.That(sim.BlockReason(ability), Is.Null, ability.ToString());

            sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.None, null, toggleAutoAttack: true));
            Assert.That(sim.AutoAttacking, Is.True);
            RunFor(sim, 3f);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "auto"), Is.True);
        }

        [Test]
        public void RangedWeapon_StrikesSlower_EachBlowLandsAfterItsWindUp()
        {
            float[] AutoHits(PlayerBuild build)
            {
                var sim = Sim(build, "T3", "steady", "slam", "cleave", "charge");
                Engage(sim);
                sim.Step(Dt, new PlayerInput(Vec2.Zero, Ability.None, SkillBarSlot.None, null, toggleAutoAttack: true));
                // Stand still and swing; the Guardian's skills may knock her about, so only the first three blows are read.
                RunUntil(sim, s => s.Events.Count(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "auto") >= 2, 12f);
                return sim.Events.Where(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "auto").Select(e => e.Time).ToArray();
            }

            var blade = AutoHits(PrototypeContent.StarterBuild);
            var staff = AutoHits(PrototypeContent.Build("staff_of_alma_mater"));
            Assert.That(blade[1] - blade[0], Is.EqualTo(PlayerRules.AutoSwing).Within(0.1f));
            Assert.That(staff[1] - staff[0], Is.EqualTo(PlayerRules.AutoSwing * PlayerRules.RangedSwingSlow).Within(0.1f), "35% longer between blows");
            Assert.That(staff[0] - blade[0], Is.EqualTo(PlayerRules.RangedWindup).Within(0.06f), "the first lands after the wind-up");

            // Double Strike: both hits later, and further apart.
            var sim2 = Sim(PrototypeContent.Build("staff_of_alma_mater"), "T3", "steady", "slam", "cleave", "charge");
            Engage(sim2);
            var cast = sim2.Time;
            Use(sim2, Ability.DoubleStrike);
            Assert.That(sim2.Events.Any(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "double_strike"), Is.False, "not yet: the staff is still coming down");
            RunUntil(sim2, s => s.Events.Count(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "double_strike") == 2, 2f);
            var hits = sim2.Events.Where(e => e.Type == CombatEventType.GuardianDamaged && e.Id == "double_strike").Select(e => e.Time).ToArray();
            Assert.That(hits[0] - cast, Is.EqualTo(PlayerRules.RangedWindup).Within(0.06f));
            Assert.That(hits[1] - hits[0], Is.EqualTo(PlayerRules.DoubleStrikeInterval * PlayerRules.RangedSwingSlow).Within(Dt * 1.5f));
        }

        [Test]
        public void Bind_HoldsTheGuardianInPlace_ButItStillUsesSkillsThatDoNotMoveIt()
        {
            // She starts out of its reach, so an unbound Guardian walks toward her.
            var free = Sim(PrototypeContent.StarterBuild, "T3", "steady", "charge", "slam", "cleave");
            var start = free.GuardianPosition;
            RunFor(free, 1.5f);
            Assert.That(Vec2.Distance(free.GuardianPosition, start), Is.GreaterThan(1f), "unbound, it chases");

            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "charge", "slam", "cleave");
            sim.ApplyGuardianStatus(GuardianStatus.Bind, 12f);
            Assert.That(sim.Phase, Is.Not.EqualTo(GuardianPhase.Incapacitated));
            RunFor(sim, 11.5f);

            Assert.That(Vec2.Distance(sim.GuardianPosition, start), Is.LessThan(1e-3f), "bound, it neither walks nor charges");
            var used = sim.Events.Where(e => e.Type == CombatEventType.TellStarted).Select(e => e.Id).ToArray();
            Assert.That(used, Is.Not.Empty, "it still attacks");
            Assert.That(used, Has.No.Member("charge"), "but not with the skill that would carry it across the floor");

            RunFor(sim, 12f);
            Assert.That(sim.Events.Where(e => e.Type == CombatEventType.TellStarted).Select(e => e.Id), Has.Member("charge"), "free again, Charge is back");
        }

        [Test]
        public void Bind_BreaksOffACharge_AndAnImmuneGuardianResistsIt()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "charge", "slam", "cleave");
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell && s.CurrentSkill.Id == "charge", 15f);
            sim.ApplyGuardianStatus(GuardianStatus.Bind, 2f);

            Assert.That(sim.Events.Last(e => e.Type == CombatEventType.TellInterrupted).Id, Is.EqualTo("charge"));
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Idle));
            Assert.That(sim.ActiveTelegraphs, Is.Empty);

            var immune = new GuardianProfile { Id = "rooted_oak", Name = "Rooted Oak", Type = CreatureType.Elemental, Immunities = new[] { GuardianStatus.Bind } };
            var oak = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1, immune);
            oak.ApplyGuardianStatus(GuardianStatus.Bind, 2f);
            Assert.That(oak.IsGuardianBound, Is.False);
            Assert.That(oak.Events.Last().Type, Is.EqualTo(CombatEventType.StatusResisted));
        }

        [Test]
        public void BlueRobe_SurvivesOneKillingBlowPerFight()
        {
            // 200 HP (the Robe's); Slam hits for 250 × (1 − 8/108) ≈ 231, so each Slam would kill.
            var frail = new BaseStats { Hp = 0f, Mp = 100f, Strength = 40f, Intelligence = 40f };
            var sim = Sim(new PlayerBuild(frail, new[] { PrototypeContent.Artifact("columbia_blue_robe") }), "T5", "steady", "slam", "cleave", "charge");
            Engage(sim);

            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.SurvivedLethal), 15f);
            Assert.That(sim.PlayerHp, Is.LessThanOrEqualTo(1f));
            Assert.That(sim.Outcome, Is.EqualTo(CombatOutcome.Ongoing));

            RunFor(sim, 20f);
            Assert.That(sim.Outcome, Is.EqualTo(CombatOutcome.Loss));
            Assert.That(sim.Events.Where(e => e.Type == CombatEventType.SurvivedLethal).Select(e => e.Id), Is.EqualTo(new[] { "columbia_blue_robe" }));
        }

        [Test]
        public void Stillstone_ReflectsBlockedDamage()
        {
            // Cleave 200, no armor; Guard blocks 120; Stillstone reflects 30% of that = 36.
            var sim = Sim(TestArtifacts.With(TestArtifacts.Stillstone), "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            Use(sim, Ability.Guard);
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 3f);

            Assert.That(DamageTo(sim, CombatEventType.GuardianDamaged, "stillstone_reflect"), Is.EqualTo(AtT3(36f * GuardianRules.DamageScale)).Within(1e-3));
        }

        [Test]
        public void EchoBlade_UltimateSlashInAnOpeningResetsLunge()
        {
            var sim = Sim(TestArtifacts.With(TestArtifacts.EchoBlade), "T3", "steady", "cleave", "slam", "charge");
            Use(sim, Ability.Lunge);
            Assert.That(sim.CooldownRemaining(Ability.Lunge), Is.GreaterThan(0f));
            Engage(sim);

            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);
            Use(sim, Ability.UltimateSlash);

            Assert.That(sim.CooldownRemaining(Ability.Lunge), Is.Zero);
        }

        [Test]
        public void WardensPlate_GuardHealsFivePercentOfMaxHp()
        {
            // Max HP 1150 after the plate; standing in Slam leaves the player well below full.
            var sim = Sim(TestArtifacts.With(TestArtifacts.WardensPlate), "T3", "steady", "slam", "cleave", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Recovery, 15f); RunUntil(sim, s => !s.IsKnockedDown, 1f);

            Use(sim, Ability.Guard);

            Assert.That(DamageTo(sim, CombatEventType.PlayerHealed, "wardens_plate"), Is.EqualTo(57.5f).Within(1e-3));
        }

        // ---------- Guardian statuses (Combat Spec 4.5, 5.4) ----------

        [Test]
        public void Status_InterruptsTheTell_ThenTheGuardianRecovers()
        {
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "cleave", "slam", "charge");
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            sim.ApplyGuardianStatus(GuardianStatus.Petrify, 1f);

            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Incapacitated));
            Assert.That(sim.ActiveTelegraphs, Is.Empty);
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.TellInterrupted && e.Id == "cleave"), Is.True);

            RunFor(sim, 1.1f);
            Assert.That(sim.ActiveStatus, Is.Null);
            Assert.That(sim.Phase, Is.Not.EqualTo(GuardianPhase.Incapacitated));
            Assert.That(DamageTo(sim, CombatEventType.PlayerDamaged, "cleave"), Is.Zero);
        }

        [Test]
        public void Status_IsResisted_ByAnImmuneGuardian()
        {
            var sim = new CombatSim(PrototypeContent.StarterBuild, PrototypeContent.DefaultSetup, seed: 1,
                new GuardianProfile { Type = CreatureType.Construct, Immunities = new[] { GuardianStatus.Petrify } });
            Engage(sim);
            RunUntil(sim, s => s.Phase == GuardianPhase.Tell, 15f);

            sim.ApplyGuardianStatus(GuardianStatus.Petrify, 1f);

            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Tell));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.StatusResisted), Is.True);
        }

        [Test]
        public void HitTakenTrait_PetrifiesAndCancelsTheRestOfTheSkill()
        {
            // A test-only artifact: every hit taken petrifies the Guardian for 1 s.
            var aegis = new ArtifactDef
            {
                Id = "test_aegis", Name = "Test Aegis", Slot = ArtifactSlot.LeftHand, Rarity = Rarity.Mythic,
                Trait = new[]
                {
                    new TraitPart
                    {
                        Mode = TraitMode.Triggered, Trigger = TraitTrigger.HitTaken,
                        Effects = new[] { new TraitEffect { Kind = TraitEffectKind.ApplyStatus, Status = GuardianStatus.Petrify, Value = 1f } },
                    },
                },
            };
            var sim = Sim(new PlayerBuild(PrototypeContent.Base, new[] { aegis }), "T3", "steady", "embers", "slam", "cleave");

            // Stand still: the first of three Embers circles lands on the player and interrupts the rest.
            RunUntil(sim, s => s.Events.Any(e => e.Type == CombatEventType.TellInterrupted && e.Id == "embers"), 20f);

            Assert.That(sim.Events.Count(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "embers"), Is.EqualTo(1));
            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.RecoveryStarted && e.Id == "embers"), Is.False);
            Assert.That(sim.Phase, Is.EqualTo(GuardianPhase.Incapacitated));
        }

        [Test]
        public void Fury_RaisesGuardianSkillDamage()
        {
            // Fury now strengthens the skills [DECIDED 2026-11-28]: the Guardian no longer auto-attacks.
            var sim = Sim(PrototypeContent.StarterBuild, "T3", "steady", "fury", "slam");
            Engage(sim);
            RunFor(sim, 14f);

            Assert.That(sim.Events.Any(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "guardian_auto"), Is.False);
            var slams = sim.Events.Where(e => e.Type == CombatEventType.PlayerDamaged && e.Id == "slam").Select(e => e.Amount).ToArray();
            Assert.That(slams.Length, Is.GreaterThanOrEqualTo(1));
            // The Slam comes one interval after Fury, inside its 8 s, so it hits 1.5 times as hard as a plain one.
            var plain = PrototypeContent.Skill("slam").BaseDamage * GuardianRules.DamageScale * (1f - PrototypeContent.StarterBuild.PhysicalReduction);
            Assert.That(slams.Max(), Is.EqualTo(plain * 1.5f).Within(1f));
        }

        // ---------- Strategies ----------

        [Test]
        public void Steady_UsesFixedRotationOnItsInterval()
        {
            var every = GuardianStrategy.Create("steady").Interval;  // 5 s since 2026-11-28 (8 s, then 6 s, before)
            // A Guardian without a gimmick of its own (the lion's roar would cut into the rotation).
            var sim = new CombatSim(PrototypeContent.GearedBuild, new GuardianSetup("T1", new[] { "cleave", "slam", "charge" }, "steady"), seed: 1,
                new GuardianProfile { Id = "plain", Type = CreatureType.Beast, BodyRadius = 1.8f });
            RunFor(sim, 4f * every + 1f);

            var tells = sim.Events.Where(e => e.Type == CombatEventType.TellStarted).ToArray();
            Assert.That(tells.Select(e => e.Id).Take(4), Is.EqualTo(new[] { "cleave", "slam", "charge", "cleave" }));
            Assert.That(tells.Select(e => e.Time).Take(4), Is.EqualTo(new[] { every, 2f * every, 3f * every, 4f * every }).Within(Dt * 1.5f));
        }

        [Test]
        public void Combo_UsesTwoSkillsBackToBack()
        {
            var sim = Sim(PrototypeContent.GearedBuild, "T1", "combo", "cleave", "slam", "charge");
            RunFor(sim, 17f);

            var tells = sim.Events.Where(e => e.Type == CombatEventType.TellStarted).Take(2).ToArray();
            Assert.That(tells.Select(e => e.Id), Is.EqualTo(new[] { "cleave", "slam" }));
            // cleave: 1.2 s tell × the T1 multiplier + 1.0 s recovery, then 0.5 s gap.
            var cleaveTell = 1.2f * PrototypeContent.Tier("T1").TellMultiplier * GuardianRules.TellSpeed;
            Assert.That(tells[1].Time - tells[0].Time, Is.EqualTo(cleaveTell + 1.5f).Within(Dt * 2));
        }

        [TestCase(10f, "charge")]
        [TestCase(2f, "slam")]
        public void Reactive_PicksByDistance(float distance, string expected)
        {
            var strategy = GuardianStrategy.Create("reactive");
            var skills = new[] { "charge", "slam", "cleave" };

            var pick = strategy.Pick(new StrategyContext(skills, distance, new System.Random(1)));

            Assert.That(pick, Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void Reactive_FallsBackToRotation_WhenNoPreferredSkill()
        {
            var strategy = GuardianStrategy.Create("reactive");
            var skills = new[] { "cleave", "fury", "rings" };

            var pick = strategy.Pick(new StrategyContext(skills, 10f, new System.Random(1)));

            Assert.That(pick, Is.EqualTo(new[] { "cleave" }));
        }

        [Test]
        public void SameSeedAndInputs_GiveTheSameFight()
        {
            var setup = new GuardianSetup("T2", new[] { "cleave", "slam", "charge", "embers" }, "aggressive");
            var a = TestBot.Play(PrototypeContent.StarterBuild, setup, seed: 42);
            var b = TestBot.Play(PrototypeContent.StarterBuild, setup, seed: 42);

            Assert.That(a.Events.Select(e => e.ToString()), Is.EqualTo(b.Events.Select(e => e.ToString())));
        }

        [Test]
        public void UnknownSetupIds_AreRejected()
        {
            Assert.Throws<System.ArgumentException>(() => Sim(PrototypeContent.StarterBuild, "T9", "steady", "cleave"));
            Assert.Throws<System.ArgumentException>(() => Sim(PrototypeContent.StarterBuild, "T1", "steady", "laser"));
            Assert.Throws<System.ArgumentException>(() => Sim(PrototypeContent.StarterBuild, "T1", "berserk", "cleave"));
        }
    }
}
