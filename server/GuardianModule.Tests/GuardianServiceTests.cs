using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GuardianModule;
using NUnit.Framework;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;

namespace GuardianModule.Tests
{
    /// <summary>Stands in for Claude; never calls the network.</summary>
    sealed class FakeModel : IGuardianModel
    {
        readonly Func<GuardianRequest, CancellationToken, Task<ModelAnswer>> _answer;
        public int Calls;
        public GuardianRequest LastRequest;

        public FakeModel(Func<GuardianRequest, CancellationToken, Task<ModelAnswer>> answer) => _answer = answer;

        public static FakeModel Returning(string tier, string strategy, params string[] skills) =>
            new FakeModel((_, __) => Task.FromResult(new ModelAnswer
            {
                Proposal = new GuardianSetup(tier, skills, strategy), InputTokens = 900, OutputTokens = 40, StopReason = "tool_use",
            }));

        /// <summary>
        /// Answers inside whatever the request allows: as many skills as it asks for (the pool's first), the first allowed
        /// strategy, and no tier (the engine sets it).
        /// </summary>
        public static FakeModel Fitting() =>
            new FakeModel((request, __) => Task.FromResult(new ModelAnswer
            {
                Proposal = new GuardianSetup(null,
                    PrototypeContent.Skills.Select(s => s.Id).Where(request.Space.SkillPool.Contains).Take(request.Space.MaxSkills),
                    PrototypeContent.StrategyIds.First(request.Space.Strategies.Contains)),
                InputTokens = 900, OutputTokens = 40, StopReason = "tool_use",
            }));

        public string ModelId => "fake";

        public Task<ModelAnswer> ProposeAsync(GuardianRequest request, CancellationToken ct)
        {
            Calls++;
            LastRequest = request;
            return _answer(request, ct);
        }
    }

    public class GuardianServiceTests
    {
        static readonly string[] Starter = new string[0];
        static readonly string[] Geared = { "wreath_of_alma_mater", "columbia_lions_fang", "columbia_blue_robe" };

        [Test]
        public async Task ScriptedMode_UsesDefaultGuardian_WithoutCallingTheModel()
        {
            var model = FakeModel.Returning("T1", "reactive", "maul", "cleave", "charge");

            var d = await new GuardianService(model).DecideAsync(Starter, 0, adaptive: false);

            Assert.That(model.Calls, Is.Zero);
            Assert.That((d.StatTier, d.StrategyId), Is.EqualTo(("T3", "reactive")));
            Assert.That(d.SkillIds, Is.EqualTo(new[] { "cleave", "maul", "charge" }));
            Assert.That(d.UsedFallback, Is.False);
        }

        [Test]
        public async Task ValidProposal_IsUsed_AndTraced()
        {
            var model = FakeModel.Returning(null, "reactive", "maul", "cleave", "charge", "shrapnel");

            var d = await new GuardianService(model).DecideAsync(Starter, 2, adaptive: true);

            Assert.That(model.Calls, Is.EqualTo(1));
            Assert.That(d.UsedFallback, Is.False);
            Assert.That(d.StatTier, Is.EqualTo("T1"), "set by the engine from gear score 0");
            Assert.That(d.SkillIds, Is.EqualTo(new[] { "maul", "cleave", "charge", "shrapnel" }), "the model's skills, in its order");
            Assert.That(d.FallbackReason, Is.EqualTo("None"));
            Assert.That(d.InputTokens, Is.EqualTo(900));
            Assert.That(d.SnapshotHash, Has.Length.EqualTo(16));
            Assert.That(d.AttemptsOnThisGuardian, Is.EqualTo(2));
        }

        [Test]
        public async Task Easing_UnlocksOneTierBelowTheRange_AfterTheGuardiansThreshold()
        {
            // Every prototype pool now has a Treasure or a Mythic (Alma Mater's since the Staff became Mythic), so
            // easing unlocks after 50 failures everywhere; 10 is for a pool that tops out at Heirloom.
            // The boss eases after 10 whatever he drops: the ending must stay within reach.
            foreach (var g in PrototypeContent.Guardians) Assert.That(PrototypeContent.EasingThreshold(g.Id), Is.EqualTo(g.Boss ? 10 : 50), g.Id);

            var model = FakeModel.Fitting();
            var before = await new GuardianService(model).DecideAsync(Geared, 49, adaptive: true, "alma_mater");
            Assert.That(before.Eased, Is.False);
            Assert.That((before.UsedFallback, before.StatTier, before.SkillIds.Length), Is.EqualTo((false, "T3", 5)), "gear score 7");

            var after = await new GuardianService(model).DecideAsync(Geared, 50, adaptive: true, "alma_mater");
            Assert.That(after.Eased, Is.True);
            Assert.That((after.UsedFallback, after.StatTier, after.SkillIds.Length), Is.EqualTo((false, "T2", 4)), "one tier lower, with its four skills");
            Assert.That(model.LastRequest.UserMessage, Does.Contain("\"eased\":true"));

            var lion = await new GuardianService(model).DecideAsync(Geared, 10, adaptive: true, "columbia_lion");
            Assert.That(lion.Eased, Is.False);
        }

        [Test]
        public async Task StrongChallenger_IsGreeted_OnlyByTheAdaptiveGuardian()
        {
            var model = FakeModel.Fitting();

            var adaptive = await new GuardianService(model).DecideAsync(Geared, 0, adaptive: true);
            var scripted = await new GuardianService(model).DecideAsync(Geared, 0, adaptive: false);
            var starter = await new GuardianService(FakeModel.Fitting()).DecideAsync(Starter, 0, adaptive: true);

            Assert.That(adaptive.Announcement, Does.Contain("worthy challenger"));
            Assert.That(scripted.Announcement, Is.Null);
            Assert.That(starter.Announcement, Is.Null);
        }

        [Test]
        public async Task ForcedTimeout_UsesDefaultGuardian()
        {
            var model = new FakeModel(async (_, ct) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
                return null;
            });

            var d = await new GuardianService(model).DecideAsync(Starter, 0, adaptive: true);

            Assert.That(d.UsedFallback, Is.True);
            Assert.That(d.FallbackReason, Is.EqualTo("Timeout"));
            Assert.That(d.StatTier, Is.EqualTo(PrototypeContent.TierFor(d.GearScore, d.Eased)), "the fallback Guardian: the tier of her gear score (2026-12-14)");
            Assert.That(d.LatencyMs, Is.InRange(3000, 4500));
        }

        [Test]
        public async Task TierFromTheModel_IsIgnored_TheEngineSetsIt()
        {
            var model = FakeModel.Returning("T5", "reactive", "maul", "cleave", "charge", "shrapnel");

            var d = await new GuardianService(model).DecideAsync(Starter, 0, adaptive: true);

            Assert.That((d.UsedFallback, d.StatTier), Is.EqualTo((false, "T1")));
            Assert.That(d.ProposedSetup, Does.Contain("T1").And.Not.Contain("T5"));
        }

        // A starter (gear score 0) gets T1: exactly four skills from the pool, and Steady.
        [TestCase("SkillCountOutOfRange", "reactive", "maul", "cleave", "charge")]
        [TestCase("SkillCountOutOfRange", "reactive", "maul", "cleave", "charge", "shrapnel", "iron_sweep")]
        [TestCase("SkillOutOfRange", "reactive", "maul", "cleave", "charge", "meteor")]
        [TestCase("DuplicateSkill", "reactive", "maul", "cleave", "charge", "maul")]
        [TestCase("StrategyOutOfRange", "combo", "maul", "cleave", "charge", "shrapnel")]
        public async Task ForcedOutOfRange_UsesDefaultGuardian(string reason, string strategy, params string[] skills)
        {
            var d = await new GuardianService(FakeModel.Returning(null, strategy, skills)).DecideAsync(Starter, 0, adaptive: true);

            Assert.That(d.UsedFallback, Is.True);
            Assert.That(d.FallbackReason, Is.EqualTo(reason));
            Assert.That(d.StatTier, Is.EqualTo(PrototypeContent.TierFor(d.GearScore, d.Eased)), "the fallback Guardian: the tier of her gear score (2026-12-14)");
            Assert.That(d.SkillIds, Is.EqualTo(new[] { "cleave", "maul", "charge", "fury" }));
        }

        [Test]
        public async Task MalformedAnswer_UsesDefaultGuardian()
        {
            var model = FakeModel.Returning(null, null, "maul", "cleave", "charge", "shrapnel");

            var d = await new GuardianService(model).DecideAsync(Starter, 0, adaptive: true);

            Assert.That(d.FallbackReason, Is.EqualTo("Malformed"), "no strategy");
        }

        [Test]
        public async Task ServiceError_UsesDefaultGuardian()
        {
            var model = new FakeModel((_, __) => Task.FromException<ModelAnswer>(new InvalidOperationException("503")));

            var d = await new GuardianService(model).DecideAsync(Starter, 0, adaptive: true);

            Assert.That(d.FallbackReason, Is.EqualTo("ServiceUnavailable"));
            Assert.That(d.StatTier, Is.EqualTo(PrototypeContent.TierFor(d.GearScore, d.Eased)), "the fallback Guardian: the tier of her gear score (2026-12-14)");
        }

        [Test]
        public void UnknownArtifactFromClient_IsRejected()
        {
            var model = FakeModel.Returning("T1", "reactive", "maul", "cleave", "charge");

            Assert.ThrowsAsync<ArgumentException>(() => new GuardianService(model).DecideAsync(new[] { "god_sword" }, 0, true));
        }

        // ---------- What the model sees ----------

        [Test]
        public async Task Request_ContainsOnlyAllowedChallengerFields()
        {
            var model = FakeModel.Returning("T3", "reactive", "maul", "cleave", "charge");
            await new GuardianService(model).DecideAsync(Geared, 1, adaptive: true);

            using var doc = JsonDocument.Parse(model.LastRequest.UserMessage);
            var root = doc.RootElement.EnumerateObject().Select(p => p.Name);
            var challenger = doc.RootElement.GetProperty("challenger").EnumerateObject().Select(p => p.Name);

            var guardian = doc.RootElement.GetProperty("guardian").EnumerateObject().Select(p => p.Name);
            var artifact = doc.RootElement.GetProperty("challenger").GetProperty("equipped_artifacts")[0].EnumerateObject().Select(p => p.Name);

            Assert.That(root, Is.EquivalentTo(new[] { "guardian", "challenger", "allowed" }));
            Assert.That(guardian, Is.EquivalentTo(new[] { "name", "creature_type", "nature", "stat_tier" }));
            Assert.That(doc.RootElement.GetProperty("guardian").GetProperty("stat_tier").GetProperty("id").GetString(), Is.EqualTo("T3"));
            Assert.That(doc.RootElement.GetProperty("allowed").EnumerateObject().Select(p => p.Name),
                Is.EquivalentTo(new[] { "skills", "strategies", "skill_count" }));
            Assert.That(doc.RootElement.GetProperty("allowed").GetProperty("skill_count").GetInt32(), Is.EqualTo(5));
            Assert.That(challenger, Is.EquivalentTo(new[] { "stats", "abilities", "passive", "equipped_artifacts", "eased" }));
            Assert.That(artifact, Is.EquivalentTo(new[] { "id", "name", "slot", "rarity", "weapon", "trait" }));

            var text = model.LastRequest.UserMessage.ToLowerInvariant();
            foreach (var blocked in new[] { "gps", "latitude", "longitude", "location", "inventory", "reward", "email", "player_id" })
                Assert.That(text, Does.Not.Contain(blocked), blocked);
        }

        [Test]
        public async Task Request_ShowsTheSkillsOnHerButtons_HerPassive_AndHerWeapon()
        {
            var model = FakeModel.Returning("T2", "reactive", "maul", "cleave", "charge", "fury");
            // A caster's layout as the game sends it: Meteor on R (Ultimate Slash off the buttons), and an artifact's id among them.
            var keys = new[] { "DoubleStrike", "Evade", "Lunge", "Meteor", "LightningBolt", "FireBolt", "FrostField", "staff_of_alma_mater" };
            await new GuardianService(model).DecideAsync(new[] { "staff_of_alma_mater" }, 0, adaptive: true, guardianId: "columbia_lion", skillIds: keys, passiveSkill: "Meditation");

            using var doc = JsonDocument.Parse(model.LastRequest.UserMessage);
            var challenger = doc.RootElement.GetProperty("challenger");
            var abilities = challenger.GetProperty("abilities").EnumerateArray().ToDictionary(a => a.GetProperty("id").GetString(), a => a.GetProperty("kind").GetString());
            Assert.That(abilities.Keys, Is.EquivalentTo(new[] { "double_strike", "evade", "lunge", "meteor", "lightning_bolt", "fire_bolt", "frost_field" }));
            Assert.That(abilities["meteor"], Is.EqualTo("magic ultimate"));
            Assert.That(challenger.GetProperty("passive").GetProperty("id").GetString(), Is.EqualTo("meditation"));
            Assert.That(challenger.GetProperty("equipped_artifacts")[0].GetProperty("weapon").GetString(), Is.EqualTo("staff"));

            // With no layout given: the default one, Ultimate Slash and no Meteor, and no passive.
            await new GuardianService(model).DecideAsync(Geared, 0, adaptive: true);
            using var plain = JsonDocument.Parse(model.LastRequest.UserMessage);
            var ids = plain.RootElement.GetProperty("challenger").GetProperty("abilities").EnumerateArray().Select(a => a.GetProperty("id").GetString()).ToArray();
            Assert.That(ids, Has.Member("ultimate_slash").And.No.Member("meteor"));
            Assert.That(plain.RootElement.GetProperty("challenger").GetProperty("passive").ValueKind, Is.EqualTo(JsonValueKind.Null));
        }

        [Test]
        public async Task Request_ShowsEachArtifactsTraitAndTheGuardianFought()
        {
            var model = FakeModel.Returning("T3", "reactive", "maul", "cleave", "charge");
            await new GuardianService(model).DecideAsync(Geared, 0, adaptive: true, guardianId: "alma_mater");

            using var doc = JsonDocument.Parse(model.LastRequest.UserMessage);
            var traits = doc.RootElement.GetProperty("challenger").GetProperty("equipped_artifacts").EnumerateArray()
                .ToDictionary(a => a.GetProperty("id").GetString(), a => a.GetProperty("trait").GetString());

            foreach (var id in Geared)
                Assert.That(traits[id], Is.EqualTo(PrototypeContent.Artifact(id).Description).And.Not.Empty, id);
            Assert.That(doc.RootElement.GetProperty("guardian").GetProperty("name").GetString(), Is.EqualTo("Verdigris Scholar"));
            Assert.That(doc.RootElement.GetProperty("guardian").GetProperty("creature_type").GetString(), Is.EqualTo("undead"));
        }

        [Test]
        public async Task Request_LeavesStarterGearOutOfTheArtifacts_ButCountsItsStats()
        {
            var model = FakeModel.Fitting();
            var d = await new GuardianService(model).DecideAsync(PrototypeContent.WithStarterGear(), 0, adaptive: true);

            using var doc = JsonDocument.Parse(model.LastRequest.UserMessage);
            var challenger = doc.RootElement.GetProperty("challenger");

            Assert.That(challenger.GetProperty("equipped_artifacts").GetArrayLength(), Is.Zero);
            Assert.That(challenger.GetProperty("stats").GetProperty("strength").GetInt32(), Is.EqualTo(45));
            Assert.That(d.GearScore, Is.Zero);
            Assert.That(d.UsedFallback, Is.False, "T1 is still in a new account's range");
        }

        [Test]
        public async Task Request_DiffersByGuardianForTheSameBuild()
        {
            var model = FakeModel.Returning("T3", "reactive", "maul", "cleave", "charge");
            var service = new GuardianService(model);

            var lion = await service.DecideAsync(Geared, 0, adaptive: true, guardianId: "columbia_lion");
            var keeper = await service.DecideAsync(Geared, 0, adaptive: true, guardianId: "book_keeper");

            Assert.That(lion.SnapshotHash, Is.Not.EqualTo(keeper.SnapshotHash));
        }

        [Test]
        public async Task Request_ToolEnumsMatchTheChallengersAllowedRange()
        {
            var model = FakeModel.Returning("T3", "reactive", "maul", "cleave", "charge");
            await new GuardianService(model).DecideAsync(Geared, 0, adaptive: true);

            var props = model.LastRequest.ToolInputSchema["properties"]!.AsObject();
            Assert.That(props.ContainsKey("stat_tier"), Is.False, "the engine sets the tier; the model is not asked for it");
            Assert.That(props["strategy_id"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()),
                Is.EqualTo(new[] { "aggressive", "combo", "reactive" }), "gear score 7: every strategy");
            Assert.That(props["skill_ids"]!["items"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()),
                Is.EqualTo(new[] { "cleave", "maul", "charge", "fury", "iron_sweep", "shrapnel", "resonance", "tempered", "beast_form" }),
                "the Lion's own pool: a Beast's four, Metal's four, and its Pelt's skill");

            await new GuardianService(model).DecideAsync(Starter, 0, adaptive: true);
            Assert.That(model.LastRequest.ToolInputSchema["properties"]!["strategy_id"]!["enum"]!.AsArray().Select(n => n!.GetValue<string>()),
                Is.EqualTo(new[] { "aggressive", "reactive" }), "gear score 0: Reactive or Aggressive");
            Assert.That(model.LastRequest.ToolInputSchema["additionalProperties"]!.GetValue<bool>(), Is.False);
            Assert.That(model.LastRequest.ToolInputSchema.ToJsonString(), Does.Not.Contain("$ALLOWED"));
        }

        [Test]
        public void Request_IsDeterministic()
        {
            var build = PrototypeContent.GearedBuild;
            var a = GuardianRequest.Build(GuardianRequest.Snapshot(build, false), PrototypeContent.AllowedSpaceFor(build.GearScore));
            var b = GuardianRequest.Build(GuardianRequest.Snapshot(build, false), PrototypeContent.AllowedSpaceFor(build.GearScore));

            Assert.That(a.UserMessage, Is.EqualTo(b.UserMessage));
            Assert.That(a.SnapshotHash, Is.EqualTo(b.SnapshotHash));
            Assert.That(a.SystemPrompt, Does.Contain("configure_guardian"));
        }

        // ---------- Parsing the tool call ----------

        [Test]
        public void Parse_ReadsAWellFormedToolCall()
        {
            var input = Input(@"{""stat_tier"":""T2"",""skill_ids"":[""maul"",""cleave""],""strategy_id"":""reactive""}");

            var setup = ClaudeGuardianModel.Parse(input);

            Assert.That(setup.StatTier, Is.EqualTo("T2"));
            Assert.That(setup.SkillIds, Is.EqualTo(new[] { "maul", "cleave" }));
            Assert.That(setup.StrategyId, Is.EqualTo("reactive"));
        }

        [Test]
        public void Parse_WrongTypesBecomeMalformed()
        {
            var input = Input(@"{""stat_tier"":3,""skill_ids"":""maul"",""strategy_id"":null}");

            var setup = ClaudeGuardianModel.Parse(input);
            var reason = GuardianSetupValidator.Check(setup, TimeSpan.Zero, PrototypeContent.AllowedSpaceFor(0));

            Assert.That(reason, Is.EqualTo(FallbackReason.Malformed));
        }

        static IReadOnlyDictionary<string, JsonElement> Input(string json) =>
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
    }
}
