using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheArtifacts.PC.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheArtifacts.PC.Editor
{
    /// <summary>
    /// Turns the CC0 texture sets in Art/Materials into URP Lit materials and a <see cref="SandboxArt"/> asset,
    /// and gives it to the combat sandbox. Each set is a folder named Name with Name_BaseColor, Name_Normal,
    /// Name_Roughness, and optionally Name_Metallic and Name_AO. Sources and licenses: GDD Section 12.
    /// </summary>
    public static class SandboxArtMenu
    {
        public const string MaterialsRoot = "Assets/_Project/Art/Materials";
        public const string ArtAssetPath = "Assets/_Project/Art/SandboxArt.asset";
        /// <summary>Guardian blockouts exported by tools/blender/guardian_blockouts.py, one FBX per Guardian id.</summary>
        public const string GuardianModelsRoot = "Assets/_Project/Art/Models/Guardians";
        /// <summary>The player's rigged model (tools/blender/prepare_generated.py and rig_guardians.py).</summary>
        public const string PlayerModelPath = "Assets/_Project/Art/Models/Player/player.fbx";
        /// <summary>Worn artifacts (tools/blender/prepare_artifact.py), one FBX per artifact id, posed in the player's rest space.</summary>
        public const string ArtifactModelsRoot = "Assets/_Project/Art/Models/Artifacts";
        static readonly string[] ArtifactModelIds = { "columbia_lions_fang", "columbia_blue_robe", "hunters_dagger", "hunters_vest", "hunters_boots", "hunters_staff", "staff_of_alma_mater", "columbia_lions_pelt",
            // The Origin Sage's staff and sword: the player's (a boss reward), and his own at his size, posed in his
            // hands (CombatSandbox.GuardianWeapons; they wear the player's items' materials).
            "sage_staff", "sage_sword", "boss_sage_staff", "boss_sage_sword" };
        /// <summary>
        /// Items imported with a skeleton: the cape has its own bones (tools/blender/make_cape.py), and clothing is
        /// skinned to the player's (tools/blender/prepare_clothing.py); the rest are rigid meshes.
        /// </summary>
        public static readonly string[] SkinnedArtifactIds = { "columbia_blue_robe", "hunters_vest", "hunters_boots", "columbia_lions_pelt" };

        // (texture set, tiling)
        static readonly (string Name, float Tiling)[] Sets =
        {
            ("StoneFloor", 10f), ("OakWood", 1f), ("GolemStone", 1f), ("AgedBronze", 1f), ("DarkBronze", 1f), ("Verdigris", 1f),
            // Generated Guardian models' own texture sets (UV-mapped, so no tiling): tools/blender/prepare_generated.py.
            ("AlmaMater", 1f), ("ColumbiaLion", 1f), ("BookKeeper", 1f), ("Player", 1f),
            ("ColumbiaLionsFang", 1f), ("ColumbiaBlueRobe", 1f), ("HuntersDagger", 1f), ("HuntersVest", 1f), ("HuntersBoots", 1f), ("HuntersStaff", 1f), ("StaffOfAlmaMater", 1f), ("ColumbiaLionsPelt", 1f),
            ("OriginSage", 1f), ("SageStaff", 1f), ("SageSword", 1f),
        };

        [MenuItem("The Artifacts/Build Sandbox Materials")]
        public static void Build()
        {
            foreach (var (name, tiling) in Sets) BuildMaterial(name, tiling);

            var art = AssetDatabase.LoadAssetAtPath<SandboxArt>(ArtAssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<SandboxArt>();
                AssetDatabase.CreateAsset(art, ArtAssetPath);
            }
            art.Arena = MaterialAt("StoneFloor");
            art.Bookshelf = MaterialAt("OakWood");
            foreach (var id in new[] { "alma_mater", "columbia_lion", "book_keeper", "origin_sage" }) EnsureImport($"{GuardianModelsRoot}/{id}.fbx");
            EnsureImport(PlayerModelPath);
            art.Guardians = new[]
            {
                new SandboxArt.GuardianMaterial { GuardianId = "alma_mater", Material = MaterialAt("AlmaMater"), Model = ModelAt("alma_mater") },
                new SandboxArt.GuardianMaterial { GuardianId = "columbia_lion", Material = MaterialAt("ColumbiaLion"), Model = ModelAt("columbia_lion") },
                new SandboxArt.GuardianMaterial { GuardianId = "book_keeper", Material = MaterialAt("BookKeeper"), Model = ModelAt("book_keeper") },
                new SandboxArt.GuardianMaterial { GuardianId = "origin_sage", Material = MaterialAt("OriginSage"), Model = ModelAt("origin_sage") },
            };
            for (var i = 0; i < art.Guardians.Length; i++) art.Guardians[i].Clips = BuildGuardianClips(art.Guardians[i].GuardianId);
            art.SkillVfx = BuildSkillVfx();
            art.PlayerModel = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            art.Player = MaterialAt("Player");
            art.Artifacts = ArtifactModelIds.Select(id =>
            {
                var path = $"{ArtifactModelsRoot}/{id}.fbx";
                EnsureImport(path, skinned: SkinnedArtifactIds.Contains(id));
                return new SandboxArt.ArtifactModel
                {
                    ArtifactId = id, Model = AssetDatabase.LoadAssetAtPath<GameObject>(path),
                    Material = MaterialAt(string.Concat(id.Split('_').Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)))),
                };
            }).Where(a => a.Model != null).ToArray();
            art.PlayerClips = BuildPlayerClips();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();

            var assigned = AssignToOpenSandbox(art);
            Debug.Log($"Built sandbox materials and {ArtAssetPath}." +
                      (assigned ? " Assigned to the open combat sandbox scene." : " Open the combat sandbox scene and run this again to assign it."));
        }

        /// <summary>
        /// The bought dual-sword animation set (Frank climax, "Frank Dual Sword"; Unity Asset Store), kept out of git in
        /// Assets/ThirdParty. Its clips are Humanoid; the player's avatar is built from her own skeleton (PlayerHumanoid).
        /// </summary>
        public const string DualSwordClips = "Assets/ThirdParty/Frank_RPG_Dual/Assets/Animations/FBX Animation/Root_Motion";
        public const string PlayerClipsPath = "Assets/_Project/Art/PlayerClips.asset";

        /// <summary>
        /// Fills the player's clip set from the dual-sword pack when it is in the project, first setting each clip it
        /// uses to play in place (see <see cref="InPlace"/>). Without the pack the set is left as it is (on a machine
        /// without the pack its clips are simply missing, and she moves by code).
        /// </summary>
        static PlayerClipSet BuildPlayerClips()
        {
            var set = AssetDatabase.LoadAssetAtPath<PlayerClipSet>(PlayerClipsPath);
            if (!AssetDatabase.IsValidFolder(DualSwordClips)) return set;
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<PlayerClipSet>();
                AssetDatabase.CreateAsset(set, PlayerClipsPath);
            }
            AnimationClip Clip(string name, bool loop = false)
            {
                var path = $"{DualSwordClips}/Frank_RPG_Dual_{name}.FBX";
                InPlace(path, loop);
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip == null) Debug.LogWarning($"Player clip not found: {path}");
                return clip;
            }
            set.Idle = Clip("Idle", loop: true);
            set.Run = Clip("Run01", loop: true);
            set.CampusIdle = Clip("Unequip_Idle", loop: true);
            set.CampusRun = Clip("Unequip_Run", loop: true);
            set.Attacks = new[] { Clip("Combo01_1"), Clip("Combo01_2"), Clip("Combo01_3"), Clip("Combo01_4") }.Where(c => c != null).ToArray();
            set.DoubleStrike = Clip("Combo02_1");
            set.Lunge = Clip("Air_Combo_3_ZeroHeight");
            set.Ultimate = Clip("Skill04_InfinitySlash");
            set.Evade = Clip("Evade_F");
            set.Hit = Clip("Hit01");
            set.Death = Clip("Die");
            // Spells cast with a staff take their moves from the Mage pack when it is in the project too [2026-12-08,
            // the student: livelier casting]: a thrust for Fire Bolt, a sweeping lunge for Lightning, a hand to the
            // ground for Frost Field, and the staff raised high from a crouch for Meteor.
            if (AssetDatabase.IsValidFolder(MageClips))
                set.StaffCasts = new (string Skill, string Clip, float Speed)[]
                    {
                        ("FireBolt", "Attack_Up_01", 1.7f), ("LightningBolt", "Skill_03", 2f),
                        ("FrostField", "Skill_04", 2.2f), ("Meteor", "Skill_05", 1.5f),
                    }
                    .Select(c =>
                    {
                        var clip = AssetDatabase.FindAssets($"{c.Clip} t:AnimationClip", new[] { MageClips }).Select(AssetDatabase.GUIDToAssetPath)
                            .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).FirstOrDefault(a => a != null && a.name == c.Clip);
                        if (clip != null) InPlace(clip, false);
                        else Debug.LogWarning($"Player spell clip not found: {c.Clip} in {MageClips}");
                        return new PlayerClipSet.SpellClip { SkillId = c.Skill, Clip = clip, Speed = c.Speed };
                    }).ToArray();
            EditorUtility.SetDirty(set);
            Debug.Log($"Player clips set from {DualSwordClips} ({(set.Usable ? "in use" : "idle or run missing: not used")}).");
            return set;
        }

        /// <summary>
        /// Two more bought animation sets (Unity Asset Store), kept out of git in Assets/ThirdParty like the player's:
        /// "Mage Animation Pack" (Studio9CG; humanoid .anim clips) for the lich and the Origin Sage, and "Giant Golem
        /// AnimSet" (wemakethegame; humanoid FBX clips, the in-place ones) for the Book Keeper.
        /// </summary>
        public const string MageClips = "Assets/ThirdParty/MageAnimationPack/Animation/Humanoid";
        public const string GolemClips = "Assets/ThirdParty/Gient_Golem_AnimSet/Animation/Humanoid/Inplace";

        // (skill id, clip, seconds into the clip when its blow lands). The moments were measured in a throwaway Unity
        // project as when a hand moves fastest in the clip played on that Guardian (2026-12-01); "*" is any other skill.
        // One clip to a skill, so no two skills of a Guardian look alike (chosen from strips of each clip on the Sage).
        static readonly (string Skill, string Clip, float Impact)[] MageSkills =
        {
            // Undead (Alma Mater)
            ("bone_spikes", "Combo_Attack_01_01", 0.18f), ("wail", "Attack_Up_01", 0.17f), ("frost", "Combo_Attack_01_02", 0.12f), ("bind", "Attack_02_01", 1.07f),
            // Mage (Alma Mater and the Origin Sage)
            ("embers", "Combo_Attack_04_01", 0.40f), ("rings", "Ultimate_Attack_All", 0.47f), ("arcane_lance", "Combo_Attack_05_01", 0.12f), ("hex", "Attack_01_02", 0.18f),
            // Elemental (the Origin Sage)
            ("arc_burst", "Skill_02_01_Start", 1.03f), ("prism_beam", "Parry_Counter_Attack_L", 0.18f), ("flux_ring", "Combo_Attack_04_03", 0.83f), ("surge", "Buff", 0.70f),
            // The artifacts' skills
            ("steel_bind", "Attack_01_01", 0.70f), ("holy_arrow", "Combo_Attack_02_01", 0.17f), ("judgement", "Skill_05", 0.33f),
            ("*", "Skill_03", 0.32f),
        };
        static readonly (string Skill, string Clip, float Impact)[] GolemSkills =
        {
            // Construct (the Book Keeper)
            ("slam", "attack_ground01", 1.85f), ("stomp", "attack_foot_left", 1.68f), ("crushing_blow", "attack01", 1.85f), ("rubble_throw", "attack_throwstone", 4.95f),
            // Earth
            ("quake", "attack_jumpAtk", 1.02f), ("rockfall", "attack04", 1.32f), ("fissure", "attack03", 1.67f), ("mire", "attack_whirlwind", 1.08f),
            ("*", "attack_ground02", 1.00f),
        };

        /// <summary>
        /// The lion's clips are a wolf's (Malbers' Animal Controller: only the Wolf Lite model and animation files are
        /// in the project, not the pack's scripts), carried onto its skeleton by QuadrupedRetarget. Its skills come from
        /// an adaptive pool, so a clip is chosen by the skill's shape; these keep the moves decided on 2026-12-01
        /// in kind (it lunges and bites for a cone, rears and comes down on both front paws for a circle, bellows for a ring, shakes itself for areas
        /// laid on the player, roars for a buff, and crouches and springs down a line).
        /// </summary>
        public const string WolfFolder = "Assets/ThirdParty/Malbers Animations/Wolf Lite";
        static readonly (string Skill, string Clip, float Impact)[] LionSkills =
        {
            ("shape:Line", "WL_Dash", 0.42f), ("shape:Cone", "WL_Attack_Bite_Right", 0.50f), ("shape:Circle", "WL_Attack_Claws", 0.62f),
            ("shape:Ring", "WL_Bark1", 0.40f), ("shape:CirclesOnPlayer", "WL_ShakeWater", 1.60f), ("shape:None", "WL_Howl", 1.10f),
            ("*", "WL_Attack_Claws", 0.62f),
        };

        static GuardianClipSet BuildLionClips()
        {
            const string path = "Assets/_Project/Art/GuardianClips_columbia_lion.asset";
            var set = AssetDatabase.LoadAssetAtPath<GuardianClipSet>(path);
            if (!AssetDatabase.IsValidFolder(WolfFolder)) return set;
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<GuardianClipSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            // The pack's clips are .anim files and clips inside FBX files: found by name.
            var byName = new Dictionary<string, AnimationClip>();
            foreach (var guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { WolfFolder }))
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<AnimationClip>())
                    if (!clip.name.StartsWith("__preview__") && !byName.ContainsKey(clip.name)) byName[clip.name] = clip;
            AnimationClip Clip(string name)
            {
                if (!byName.TryGetValue(name, out var clip)) Debug.LogWarning($"Guardian clip not found for columbia_lion: {name} in {WolfFolder}");
                return clip;
            }
            set.SourceRig = AssetDatabase.LoadAssetAtPath<GameObject>($"{WolfFolder}/Wolf Lite v2.fbx");
            set.Idle = Clip("WL_Combat_Idle");
            set.Move = Clip("WL_Trot 1");
            set.MoveClipSpeed = 7f;  // the trot at the lion's size covers about this much ground
            set.Skills = LionSkills.Select(s => new GuardianClipSet.SkillClip { SkillId = s.Skill, Clip = Clip(s.Clip), Impact = s.Impact })
                .Where(s => s.Clip != null).ToArray();
            set.Auto = Clip("WL_Melee_Swing2");
            set.AutoImpact = 0.40f;
            set.Hit = null;  // the pack's are two seconds long: too long for every blow she lands
            set.Death = Clip("WL_Death1");
            if (set.SourceRig == null) set.Idle = set.Move = null;
            EditorUtility.SetDirty(set);
            Debug.Log($"Guardian clips for columbia_lion set from {WolfFolder} ({(set.Usable ? "in use" : "rig, idle or move missing: not used")}, {set.Skills.Length} skills).");
            return set;
        }

        const string FxRoot = "Assets/ThirdParty/Piloto Studio";
        const string FxA = FxRoot + "/Super Realistic FX Bundle/ARPG Realistic ";
        const string FxB = FxRoot + "/Super Realistic FX Bundle 02/Realistic ";
        const string FxLightning = "Assets/ThirdParty/Hovl Studio/Realistic Lightning VFX - AoE, projectiles, strikes and more/Prefabs/";

        /// <summary>
        /// A bought effect for each skill that has one fitting it (Super Realistic FX Bundle, Piloto Studio), chosen
        /// and measured from renders of each: the key, the prefab, the metres it covers as made (and its width, for a
        /// line), the seconds from its start to its blow, a turn to face it forward, the seconds it is kept, and
        /// whether a line is made about its middle. Skills not listed keep the effect made in code: no effect in the
        /// bundle read as theirs (the claw sweep, the charge, the Elemental burst and beam, Holy Arrow, Steel Bind's
        /// vines), or the bundle's rendered too faintly to tell.
        /// </summary>
        static readonly (string Key, string Path, float Size, float Wide, float Lead, float Yaw, float Life, bool Centered)[] SkillVfx =
        {
            // Beast
            ("maul", FxB + "Druid/ARPG_Druid_Tiger_Bite", 2f, 0f, 0.1f, 0f, 2f, false),
            ("fury", FxA + "GroundSlams/ARPG_GroundSlams_Rage", 2.5f, 0f, 0f, 0f, 3f, false),
            ("beast_form", FxB + "Druid/ARPG_Druid_Wolf_Empower", 3.5f, 0f, 0f, 0f, 2f, false),
            // Undead
            ("bone_spikes", FxA + "Bonemist/SpikeLines", 30f, 12.5f, 1.3f, 0f, 3.5f, false),
            ("wail", FxA + "Necromancy Pack/Mid/Shockwave", 2.5f, 0f, 0.2f, 0f, 2.5f, false),
            ("frost", FxA + "Deathice/DeathIce_ConeFrezing", 12f, 0f, 0.15f, 0f, 2f, false),
            ("bind", FxA + "Bonemist/NecroPrison", 5f, 0f, 0f, 0f, 2.5f, false),
            // Construct
            ("slam", FxA + "GroundSlams/ARPG_GroundSlams_GroundHit_Stronger", 2f, 0f, 0.65f, 0f, 2.5f, false),
            ("stomp", FxA + "GroundSlams/ARPG_GroundSlams_Rocks_Out", 3.5f, 0f, 0.1f, 0f, 2f, false),
            ("crushing_blow", FxA + "GroundSlams/ARPG_GroundSlams_Cone_Burst", 3f, 0f, 0.1f, 0f, 1.5f, false),
            ("rubble_throw", FxA + "Earth Bending/Complex/Big Falling Rock", 3.5f, 0f, 2.4f, 0f, 4.5f, false),
            // Elemental
            ("flux_ring", FxA + "Wind Starter Pack/Simple/5) Circular AoE (out)", 2.5f, 0f, 1f, 0f, 3f, false),
            ("surge", FxA + "Lightning Starter Kit/Blue/10) Mini Shock Nova Buff blue", 3f, 0f, 0f, 0f, 3f, false),
            // Metal
            ("shrapnel", FxA + "Golden Spells/Silver/Silver_AmbarBlade", 2f, 0f, 1f, 0f, 3f, false),
            ("resonance", FxA + "Golden Spells/Silver/Silver_BladeStorm", 2.5f, 0f, 0.25f, 0f, 2f, false),
            // Mage
            ("embers", FxA + "Arcane/Simple/ARPG_Arcane__Explotion_Nova", 1.3f, 0f, 0.05f, 0f, 1.5f, false),
            ("hex", FxA + "Arcane/ARPG_Arcane_Curse", 3f, 0f, 0.1f, 0f, 2.5f, false),
            ("rings", FxA + "Arcane/ARPG_Arcane_Circle", 4f, 0f, 0.6f, 0f, 2.5f, false),
            ("arcane_lance", FxA + "Arcane/Simple/ARPG_Arcane__Big_Beam", 28f, 5f, 0.2f, 0f, 1.2f, false),
            // Earth
            ("quake", FxA + "Earth Bending/Small/Tectonic Slam", 3f, 0f, 0.2f, 0f, 2.5f, false),
            ("rockfall", FxA + "Earth Bending/Medium/Rock Cluster Explosions", 3f, 0f, 2.4f, 0f, 4.5f, false),
            ("fissure", FxA + "Earth Bending/Complex/Fissure", 18f, 9.4f, 2.4f, 90f, 4.5f, true),
            ("mire", FxA + "Earth Bending/Medium/Sunder", 13f, 0f, 0.4f, -90f, 2f, false),
            // The Sword of the Origin Sage, hers or his: each of Judgement's swords.
            ("judgement", FxA + "Paladin_Pack/ARPG_Paladin_Sword_Shock", 1.5f, 0f, 0.1f, 0f, 2f, false),
            // The player's Fire Bolt: in flight, and where it ends.
            ("fire_bolt", FxA + "Essentials Fire/Prefabs/Ranged/Red/Projectile_Orb", 1f, 0f, 0f, 0f, 0f, false),
            ("fire_bolt_hit", FxA + "Essentials Fire/Prefabs/AoE/Explotion_Nova", 1.3f, 0f, 0f, 0f, 2f, false),
            // The player's Meteor (2026-12-06, the student: the one made in code looked too weak): a rune of fire on
            // the marked spot while the meteor is on its way, and a pillar of fire where it lands (2.15 s in).
            ("meteor", FxA + "Essentials Fire/Prefabs/Complex_VFXs/Rune_Aoe/Rune_Aoe", 4f, 0f, 2.15f, 0f, 5f, false),
            // The player's Frost Field (2026-12-06, the student: the one made in code did not look natural): a burst
            // of ice as the ground freezes, and the frozen ground for as long as it lasts.
            ("frost_field_cast", FxA + "Ice and Water pack/Ice/Ice_Nova", 3.5f, 0f, 0f, 0f, 3.5f, false),
            ("frost_field", FxA + "Ice and Water pack/Ice/Frozen_ground", 2.2f, 0f, 0f, 0f, 8f, false),
            // The player's Lightning Bolt (Realistic Lightning VFX, Hovl Studio; 2026-12-03): a bolt from the sky,
            // several round its circle and one onto the Guardian when it is inside. (It began as a dome of arcs over
            // the circle; the student had it fall from above.)
            ("lightning_strike", FxLightning + "Lightning strike 1", 1f, 0f, 0f, 0f, 2.5f, false),
        };

        /// <summary>
        /// The set of bought skill effects, filled from the bundle when it is in the project. Without the bundle the
        /// set is left as it is: its prefabs are then missing and every skill is drawn by code.
        /// </summary>
        static SkillVfxSet BuildSkillVfx()
        {
            const string path = "Assets/_Project/Art/SkillVfx.asset";
            var set = AssetDatabase.LoadAssetAtPath<SkillVfxSet>(path);
            if (!AssetDatabase.IsValidFolder(FxRoot) && !AssetDatabase.IsValidFolder("Assets/ThirdParty/Hovl Studio")) return set;
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<SkillVfxSet>();
                AssetDatabase.CreateAsset(set, path);
            }
            set.Entries = SkillVfx.Select(v =>
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(v.Path + ".prefab");
                if (prefab == null) Debug.LogWarning($"Skill effect not found for {v.Key}: {v.Path}.prefab");
                return new SkillVfxSet.Entry { Key = v.Key, Prefab = prefab, Size = v.Size, Wide = v.Wide, Lead = v.Lead, Yaw = v.Yaw, Life = v.Life, Centered = v.Centered };
            }).Where(e => e.Prefab != null).ToArray();
            EditorUtility.SetDirty(set);
            return set;
        }

        /// <summary>
        /// The clip set for a Guardian that stands like a person, filled from its pack when the pack is in the project
        /// (the lion's are a wolf's: see BuildLionClips). Each clip used is first set to play in place. Without
        /// the pack the set is left as it is: its clips are then missing and the Guardian moves by code.
        /// </summary>
        static GuardianClipSet BuildGuardianClips(string guardianId)
        {
            if (guardianId == "columbia_lion") return BuildLionClips();
            var golem = guardianId == "book_keeper";
            if (!golem && guardianId != "alma_mater" && guardianId != "origin_sage") return null;
            var path = $"Assets/_Project/Art/GuardianClips_{guardianId}.asset";
            var set = AssetDatabase.LoadAssetAtPath<GuardianClipSet>(path);
            var folder = golem ? GolemClips : MageClips;
            if (!AssetDatabase.IsValidFolder(folder)) return set;
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<GuardianClipSet>();
                AssetDatabase.CreateAsset(set, path);
            }

            AnimationClip Clip(string name, bool loop = false)
            {
                AnimationClip clip = null;
                if (golem)
                {
                    var fbx = $"{folder}/{name}_inplace.fbx";
                    InPlace(fbx, loop);
                    clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                }
                else
                {
                    // The Mage pack's clips are .anim files in folders by kind: found by name.
                    clip = AssetDatabase.FindAssets($"{name} t:AnimationClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
                        .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).FirstOrDefault(c => c != null && c.name == name);
                    if (clip != null) InPlace(clip, loop);
                }
                if (clip == null) Debug.LogWarning($"Guardian clip not found for {guardianId}: {name} in {folder}");
                return clip;
            }

            set.Idle = Clip(golem ? "idle" : "Idle_Combat", loop: true);
            set.Move = Clip(golem ? "move_walk_front" : "Walk_Combat_F_0_Loop", loop: true);
            set.MoveClipSpeed = 0f;
            set.Skills = (golem ? GolemSkills : MageSkills)
                .Select(s => new GuardianClipSet.SkillClip { SkillId = s.Skill, Clip = Clip(s.Clip), Impact = s.Impact })
                .Where(s => s.Clip != null).ToArray();
            set.Auto = Clip(golem ? "attack02" : "Attack_02_02");
            set.AutoImpact = golem ? 1.98f : 0.30f;
            set.Hit = Clip(golem ? "hit_front" : "Hit_Combat_F");
            set.Death = Clip(golem ? "dead01" : "Hit_Combat_Death");
            EditorUtility.SetDirty(set);
            Debug.Log($"Guardian clips for {guardianId} set from {folder} ({(set.Usable ? "in use" : "idle or move missing: not used")}, {set.Skills.Length} skills).");
            return set;
        }

        /// <summary>The same for a clip that is its own .anim file: its settings are in the clip.</summary>
        static void InPlace(AnimationClip clip, bool loop)
        {
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            if (s.loopTime == loop && s.loopBlendOrientation && s.keepOriginalOrientation && s.loopBlendPositionY && s.keepOriginalPositionY && !s.loopBlendPositionXZ)
                return;
            s.loopTime = loop;
            s.loopBlendOrientation = true;
            s.keepOriginalOrientation = true;
            s.loopBlendPositionY = true;
            s.keepOriginalPositionY = true;
            s.loopBlendPositionXZ = false;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            EditorUtility.SetDirty(clip);
        }

        /// <summary>
        /// The fight moves and turns her itself, so a clip must not carry her away: its turning and its height are kept
        /// in the pose (she spins, and drops to the floor when she falls), its travel over the ground is left out.
        /// </summary>
        static void InPlace(string path, bool loop)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return;
            var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
            var changed = importer.clipAnimations.Length == 0;
            foreach (var c in clips)
            {
                if (!c.lockRootRotation || !c.keepOriginalOrientation || !c.lockRootHeightY || !c.keepOriginalPositionY || c.lockRootPositionXZ || c.loopTime != loop)
                    changed = true;
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = false;
                c.loopTime = loop;
            }
            if (!changed) return;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        /// <summary>Gives the art asset to the CombatSandbox in the open scene, if there is one, and saves the scene.</summary>
        public static bool AssignToOpenSandbox(SandboxArt art)
        {
            var sandbox = Object.FindFirstObjectByType<CombatSandbox>();
            if (sandbox == null || art == null) return false;
            var so = new SerializedObject(sandbox);
            so.FindProperty("art").objectReferenceValue = art;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(sandbox.gameObject.scene);
            EditorSceneManager.SaveScene(sandbox.gameObject.scene);
            return true;
        }

        static string Map(string name, string map) =>
            Directory.GetFiles(Path.Combine(MaterialsRoot, name), $"{name}_{map}.*")
                .Where(p => !p.EndsWith(".meta")).Select(p => p.Replace('\\', '/')).FirstOrDefault();

        /// <summary>
        /// Writes the model import settings into the FBX's .meta and reimports it if they differ. An older .meta with no
        /// rig (animationType None) imports a rigged model as a plain mesh, and its bones then move nothing.
        /// </summary>
        static void EnsureImport(string path, bool skinned = true)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return;
            var rig = skinned ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (importer.animationType == rig && importer.bakeAxisConversion &&
                !importer.optimizeGameObjects && !importer.importAnimation) return;
            ArtTextureImporter.ApplyGuardianModelSettings(importer);
            importer.animationType = rig;
            importer.SaveAndReimport();
            Debug.Log($"{path}: import settings set ({(skinned ? "generic rig, skinned" : "static")}) and reimported.");
        }

        static GameObject ModelAt(string guardianId) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{GuardianModelsRoot}/{guardianId}.fbx");

        static Material MaterialAt(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsRoot}/{name}/{name}.mat");

        static void BuildMaterial(string name, float tiling)
        {
            var baseColor = Map(name, "BaseColor");
            var normal = Map(name, "Normal");
            var roughness = Map(name, "Roughness");
            var metallic = Map(name, "Metallic");
            var ao = Map(name, "AO");
            if (baseColor == null) { Debug.LogWarning($"No base color for {name}; skipped."); return; }

            // Make sure the import settings from ArtTextureImporter are applied before the textures are used.
            foreach (var p in new[] { baseColor, normal, roughness, metallic, ao }.Where(p => p != null))
                AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);

            var packed = roughness != null ? PackMetallicSmoothness(name, metallic, roughness) : null;

            var path = $"{MaterialsRoot}/{name}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            SetTexture(mat, "_BaseMap", baseColor);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));

            if (normal != null)
            {
                SetTexture(mat, "_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (packed != null)
            {
                // URP Lit reads metallic from R and smoothness from A of this map.
                SetTexture(mat, "_MetallicGlossMap", packed);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_Metallic", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (ao != null)
            {
                SetTexture(mat, "_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }

            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// Sets a texture slot, keeping the current one if the file does not load as a texture
        /// (for example, a .meta file without texture import settings).
        /// </summary>
        static void SetTexture(Material mat, string property, string path)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) mat.SetTexture(property, tex);
            else Debug.LogWarning($"{path} did not load as a texture; {mat.name}.{property} left unchanged. Check its .meta import settings.");
        }

        /// <summary>Writes Name_MetallicSmoothness.png: R = metallic (0 without a map), A = 1 − roughness.</summary>
        static string PackMetallicSmoothness(string name, string metallicPath, string roughnessPath)
        {
            var rough = Load(roughnessPath);
            var metal = metallicPath != null ? Load(metallicPath) : null;
            if (metal != null && (metal.width != rough.width || metal.height != rough.height))
            {
                Debug.LogWarning($"{name}: metallic and roughness sizes differ; metallic ignored.");
                metal = null;
            }

            var r = rough.GetPixels32();
            var m = metal?.GetPixels32();
            var outPixels = new Color32[r.Length];
            for (var i = 0; i < r.Length; i++)
                outPixels[i] = new Color32(m != null ? m[i].r : (byte)0, 0, 0, (byte)(255 - r[i].r));

            var packed = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, false);
            packed.SetPixels32(outPixels);
            var path = $"{MaterialsRoot}/{name}/{name}_MetallicSmoothness.png";
            File.WriteAllBytes(path, packed.EncodeToPNG());
            Object.DestroyImmediate(packed);
            Object.DestroyImmediate(rough);
            if (metal != null) Object.DestroyImmediate(metal);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return path;
        }

        /// <summary>Reads the source file directly, so the texture's import settings do not matter.</summary>
        static Texture2D Load(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear: true);
            tex.LoadImage(File.ReadAllBytes(path));
            return tex;
        }
    }

    /// <summary>Import settings for the texture sets: normal maps as normal maps, data maps in linear space.</summary>
    public sealed class ArtTextureImporter : AssetPostprocessor
    {
        /// <summary>Guardian models: metres as exported, skinned to their bones (GuardianMotion turns them), no clips.</summary>
        void OnPreprocessModel()
        {
            var artifact = assetPath.StartsWith(SandboxArtMenu.ArtifactModelsRoot);
            if (!assetPath.StartsWith(SandboxArtMenu.GuardianModelsRoot) && assetPath != SandboxArtMenu.PlayerModelPath && !artifact) return;
            var importer = (ModelImporter)assetImporter;
            ApplyGuardianModelSettings(importer);
            // An artifact shares the player's axis conversion so its pose lands on her; most are one rigid mesh.
            if (artifact && !SandboxArtMenu.SkinnedArtifactIds.Contains(Path.GetFileNameWithoutExtension(assetPath)))
                importer.animationType = ModelImporterAnimationType.None;
        }

        public static void ApplyGuardianModelSettings(ModelImporter importer)
        {
            importer.useFileScale = true;
            importer.globalScale = 1f;
            // Keep the Blender material slot names (Robe, Mantle, Bone, Metal, Hair): CombatSandbox colours by them.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            // A generic rig keeps the skeleton (tools/blender/rig_guardians.py); the Animator has no controller, so
            // nothing overrides GuardianMotion. Axis conversion is baked so the bones are not under a -90° root turn.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.bakeAxisConversion = true;
            importer.optimizeGameObjects = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SandboxArtMenu.MaterialsRoot)) return;
            var importer = (TextureImporter)assetImporter;
            // Always a flat 2D texture: a meta written without import settings once imported these as cubemaps.
            importer.textureShape = TextureImporterShape.Texture2D;
            var file = Path.GetFileNameWithoutExtension(assetPath);
            if (file.EndsWith("_Normal")) importer.textureType = TextureImporterType.NormalMap;
            else if (file.EndsWith("_Roughness") || file.EndsWith("_Metallic") || file.EndsWith("_AO") || file.EndsWith("_MetallicSmoothness"))
                importer.sRGBTexture = false;
        }
    }
}
