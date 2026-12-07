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

        /// <summary>Her abilities as the model is told of them: what kind each is and how it reaches the Guardian.</summary>
        static readonly (Ability ability, string id, string kind, string reach)[] AbilityFacts =
        {
            (Ability.DoubleStrike, "double_strike", "melee", "two cuts within 3 m; dashes in from 8 m"),
            (Ability.Evade, "evade", "movement", "a 7 m dash through an attack; breaks a slow or a root"),
            (Ability.Lunge, "lunge", "melee", "a 12 m leap onto the Guardian"),
            (Ability.UltimateSlash, "ultimate_slash", "melee ultimate", "twelve blows, only while the Guardian recovers from a skill and within 8 m"),
            (Ability.LightningBolt, "lightning_bolt", "magic", "a burst 7 m around the player; costs mana"),
            (Ability.FireBolt, "fire_bolt", "magic", "an aimed fireball in a straight line, 25 m; costs mana; can miss"),
            (Ability.ManaBolt, "mana_bolt", "magic", "a weak bolt that follows the Guardian, 25 m; costs mana"),
            (Ability.FrostField, "frost_field", "magic", "freezes a marked spot within 20 m for 5 s (5 m radius): the Guardian walks at half speed on it; no damage; costs mana"),
            (Ability.Meteor, "meteor", "magic ultimate", "a marked spot within 25 m is struck 2 s later (5 m radius): very heavy if the Guardian is still there; costs much mana"),
        };

        /// <summary>The abilities on her buttons, as the ids the model sees; the default layout (no Meteor) when none are given.</summary>
        static IEnumerable<string> AbilitiesOn(IEnumerable<string> skillIds)
        {
            var on = skillIds == null ? null : new HashSet<string>(skillIds, StringComparer.OrdinalIgnoreCase);
            return AbilityFacts.Where(a => on == null ? a.ability != Ability.Meteor : on.Contains(a.ability.ToString())).Select(a => a.id);
        }

        static string PassiveId(string passiveSkill) =>
            Enum.TryParse<PassiveSkill>(passiveSkill, ignoreCase: true, out var p) ? p switch
            {
                PassiveSkill.Meditation => "meditation",
                PassiveSkill.ManaVamp => "mana_vamp",
                PassiveSkill.Momentum => "momentum",
                _ => null,
            } : null;

        static string PassiveEffect(string id) => id switch
        {
            "meditation" => "mana regenerates half as fast again: chosen by a caster",
            "mana_vamp" => "each melee hit gives mana: chosen by one who mixes blade and spell",
            "momentum" => "each melee hit shortens cooldowns: chosen by a melee fighter",
            _ => null,
        };

        /// <summary>The allowed snapshot for a challenger wearing these artifacts, with these skills on her buttons and this passive skill.</summary>
        public static ChallengerSnapshot Snapshot(PlayerBuild build, bool eased, IEnumerable<string> skillIds = null, string passiveSkill = null) =>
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
                AbilitiesOn(skillIds),
                // General items (the starter gear) are not artifacts: their stats are in the totals above.
                build.Artifacts.Where(a => !a.IsGeneral).Select(a => a.Id),
                eased,
                PassiveId(passiveSkill));

        /// <param name="guardian">The Guardian being fought; the comparison Guardian when null.</param>
        public static GuardianRequest Build(ChallengerSnapshot snapshot, AllowedSetupSpace space, GuardianProfile guardian = null)
        {
            guardian ??= PrototypeContent.Guardian;
            // `trait` is the artifact's tooltip text: what the item does beyond its stats, so the model can see how
            // the build fights and not only how strong it is.
            var equipped = snapshot.EquippedArtifactIds
                .Select(PrototypeContent.Artifact)
                .Select(a => new { id = a.Id, name = a.Name, slot = a.Slot.ToString().ToLowerInvariant(), rarity = a.Rarity.ToString().ToLowerInvariant(),
                    weapon = a.Weapon == WeaponKind.None ? null : a.Weapon.ToString().ToLowerInvariant(), trait = a.Description });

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
                    // The skills she has put on her buttons for this fight: what she means to fight with.
                    abilities = snapshot.SkillIds.Select(id => AbilityFacts.First(a => a.id == id)).Select(a => new { a.id, a.kind, a.reach }),
                    passive = snapshot.PassiveSkill == null ? null : new { id = snapshot.PassiveSkill, effect = PassiveEffect(snapshot.PassiveSkill) },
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
