using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;

namespace GuardianModule
{
    /// <summary>
    /// Everything sent to the model for one attempt: the system prompt, the user message
    /// (allowed challenger snapshot + allowed options), and the tool schema with enums filled in.
    /// Built only from the allowed snapshot fields (Configuration Document 2.2), plus the Guardian's name and creature
    /// type, which the challenger's traits are read against ("20% more damage to Beasts").
    /// </summary>
    public sealed class GuardianRequest
    {
        public const string ToolName = "configure_guardian";

        public string SystemPrompt { get; }
        public string UserMessage { get; }
        public JsonObject ToolInputSchema { get; }
        public string ToolDescription { get; }
        public string SnapshotHash { get; }
        public AllowedSetupSpace Space { get; }

        GuardianRequest(string system, string user, JsonObject schema, string description, AllowedSetupSpace space)
        {
            SystemPrompt = system;
            UserMessage = user;
            ToolInputSchema = schema;
            ToolDescription = description;
            Space = space;
            SnapshotHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user))).ToLowerInvariant()[..16];
        }

        /// <summary>The allowed snapshot for a challenger wearing these artifacts.</summary>
        public static ChallengerSnapshot Snapshot(PlayerBuild build, bool eased) =>
            new ChallengerSnapshot(
                new Dictionary<string, int>
                {
                    ["max_hp"] = (int)Math.Round(build.MaxHp),
                    ["max_mp"] = (int)Math.Round(build.MaxMp),
                    ["strength"] = (int)Math.Round(build.Strength),
                    ["intelligence"] = (int)Math.Round(build.Intelligence),
                    ["agility"] = (int)Math.Round(build[StatKind.Agility]),
                    ["def"] = (int)Math.Round(build[StatKind.Def]),
                    ["res"] = (int)Math.Round(build[StatKind.Res]),
                    ["precision"] = (int)Math.Round(build[StatKind.Precision]),
                    ["speed"] = (int)Math.Round(build[StatKind.Speed]),
                },
                new[] { "double_strike", "evade", "lunge", "ultimate_slash", "lightning_bolt", "fire_bolt", "mana_bolt" },
                // General items (the starter gear) are not artifacts: their stats are in the totals above.
                build.Artifacts.Where(a => !a.IsGeneral).Select(a => a.Id),
                eased);

        /// <param name="guardian">The Guardian being fought; the comparison Guardian when null.</param>
        public static GuardianRequest Build(ChallengerSnapshot snapshot, AllowedSetupSpace space, GuardianProfile guardian = null)
        {
            guardian ??= PrototypeContent.Guardian;
            // `trait` is the artifact's tooltip text: what the item does beyond its stats, so the model can see how
            // the build fights and not only how strong it is.
            var equipped = snapshot.EquippedArtifactIds
                .Select(PrototypeContent.Artifact)
                .Select(a => new { id = a.Id, name = a.Name, slot = a.Slot.ToString().ToLowerInvariant(), rarity = a.Rarity.ToString().ToLowerInvariant(), trait = a.Description });

            // Tiers in content order (weakest first), restricted to what this challenger may face.
            var tiers = PrototypeContent.Tiers.Where(t => space.StatTiers.Contains(t.Id)).ToArray();
            var skills = PrototypeContent.PoolFor(guardian).Where(s => space.SkillPool.Contains(s.Id)).ToArray();
            var strategies = PrototypeContent.StrategyIds.Where(space.Strategies.Contains).ToArray();

            var message = new
            {
                guardian = new
                {
                    name = guardian.Name,
                    creature_type = guardian.Type.ToString().ToLowerInvariant(),
                    nature = guardian.Nature.ToString().ToLowerInvariant(),
                    // Set by the engine from the challenger's gear score; shown so the model knows how hard the fight is.
                    stat_tier = tiers.Select(t => new { id = t.Id, max_hp = t.MaxHp, tell_multiplier = t.TellMultiplier, def = t.Def, res = t.Res }).FirstOrDefault(),
                },
                challenger = new
                {
                    stats = snapshot.Stats,
                    abilities = snapshot.SkillIds,
                    equipped_artifacts = equipped,
                    eased = snapshot.Eased,
                },
                allowed = new
                {
                    skills = skills.Select(s => new { id = s.Id, name = s.Name, source = SourceOf(s, guardian), shape = s.Shape.ToString().ToLowerInvariant(), hits = s.Pulses, tell_seconds = s.Tell, base_damage = s.BaseDamage, damage_type = s.DamageType.ToString().ToLowerInvariant(), recovery_seconds = s.Recovery, avoid = HowToAvoid(s), crowd_control = CrowdControl(s) }),
                    strategies = strategies.Select(id => new { id, behavior = StrategyBehavior(id) }),
                    skill_count = space.MaxSkills,
                },
            };
            var user = JsonSerializer.Serialize(message);

            var tool = JsonNode.Parse(ReadResource("Guardian.configure_guardian.schema.json"))!.AsObject();
            var schema = tool["input_schema"]!.AsObject();
            var props = schema["properties"]!.AsObject();
            props["skill_ids"]!["items"]!["enum"] = new JsonArray(skills.Select(s => (JsonNode)s.Id).ToArray());
            props["strategy_id"]!["enum"] = new JsonArray(strategies.Select(s => (JsonNode)s).ToArray());

            return new GuardianRequest(ReadResource("Guardian.system_prompt.md"), user,
                (JsonObject)schema.DeepClone(), tool["description"]!.GetValue<string>(), space);
        }

        /// <summary>How the player gets out of a skill, from its shape (the pools grow; no skill is described by name).</summary>
        static string HowToAvoid(GuardianSkillDef s)
        {
            var escape = s.PlayerStatus == PlayerStatus.Slow ? "; Evade breaks the slow" : s.PlayerStatus == PlayerStatus.Root ? "; Evade breaks the root" : "";
            return s.Shape switch
            {
                AreaShape.Cone => (s.AngleDegrees > 90f ? "step out of the wide cone" : "step to the side or behind") + escape,
                AreaShape.Circle => "run out of the circle around the Guardian" + escape,
                AreaShape.Ring => "move in close to the Guardian" + escape,
                AreaShape.Line => (s.Stays ? "sidestep the lane (the Guardian stays where it is)" : "sidestep the line (the Guardian rushes down it)") + escape,
                AreaShape.CirclesOnPlayer => (s.Pulses > 1 ? $"keep moving ({s.Pulses} areas, one after another, each where the player stands)" : "move off the marked spot") + escape,
                _ => "back off while the Guardian's attacks are stronger",
            };
        }

        /// <summary>Where a skill in the Guardian's pool comes from: its creature type, its nature, or an artifact it wears.</summary>
        static string SourceOf(GuardianSkillDef s, GuardianProfile guardian) =>
            PrototypeContent.SpeciesPools[guardian.Type].Contains(s.Id) ? "creature_type"
            : PrototypeContent.NaturePools[guardian.Nature].Contains(s.Id) ? "nature" : "artifact";

        /// <summary>What a skill does to the player beyond damage, or null.</summary>
        static string CrowdControl(GuardianSkillDef s) => s.PlayerStatus switch
        {
            PlayerStatus.Slow => $"slows the player by {s.SlowFraction:P0} for {s.StatusDuration:0.#} s; sets up the next skill",
            PlayerStatus.Root => $"roots the player in place for {s.StatusDuration:0.#} s; sets up the next skill",
            _ => null,
        };

        static string StrategyBehavior(string id) => id switch
        {
            "steady" => "one skill every 5 s in a fixed rotation (most predictable)",
            "aggressive" => "one skill every 3.8 s, favoring narrow cones and rushes",
            "combo" => "every 7.5 s, two skills back to back, crowd control first when the set has it",
            "reactive" => "every 4.6 s, picks by distance to the player: lines and areas laid on the player when far, circles, rings and wide cones when close",
            _ => "",
        };

        static string ReadResource(string name)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"Missing embedded resource {name}.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }
}
