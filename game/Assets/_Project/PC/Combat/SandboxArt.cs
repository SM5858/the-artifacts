using System;
using System.Linq;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Materials the graybox sandbox uses when they exist (GDD 9, visual direction). Built by
    /// The Artifacts → Build Sandbox Materials from the CC0 textures in Art/Materials. Any missing
    /// material falls back to the flat graybox colors, and a Guardian without a model stays a capsule.
    /// </summary>
    [CreateAssetMenu(menuName = "The Artifacts/Sandbox Art")]
    public sealed class SandboxArt : ScriptableObject
    {
        [Serializable]
        public struct GuardianMaterial
        {
            public string GuardianId;
            public Material Material;
            /// <summary>
            /// Blockout model from tools/blender/guardian_blockouts.py: origin at the feet, facing +Z. A child named
            /// "Owl" is the Guardian's weak point.
            /// </summary>
            public GameObject Model;
            /// <summary>Humanoid clips for it (a bought pack's); null, or without an idle and a move clip, it moves by code.</summary>
            public GuardianClipSet Clips;
        }

        /// <summary>
        /// An artifact the player wears (tools/blender/prepare_artifact.py). The FBX's root carries its pose in the player
        /// model's rest space, so attaching it is: instantiate under the model at rest, reparent to the slot's bone.
        /// </summary>
        [Serializable]
        public struct ArtifactModel
        {
            public string ArtifactId;
            public GameObject Model;
            public Material Material;
        }

        /// <summary>
        /// A bought effect for one theme of Guardian skill (Core: SkillTheme, by name): placed at each impact of a
        /// skill of that theme instead of the particles made in code (GuardianSkillEffects.cs). None is assigned yet.
        /// </summary>
        [Serializable]
        public struct SkillEffect
        {
            public string Theme;
            public GameObject Impact;
        }

        public Material Arena;
        public Material Bookshelf;
        public GuardianMaterial[] Guardians = new GuardianMaterial[0];
        /// <summary>The player's rigged model (Art/Models/Player, origin at the feet) and its material; null keeps the capsule.</summary>
        public GameObject PlayerModel;
        public Material Player;
        public ArtifactModel[] Artifacts = new ArtifactModel[0];
        /// <summary>Humanoid clips for the player (a bought pack's, assigned by hand); null or without an idle and a run, she moves by code.</summary>
        public PlayerClipSet PlayerClips;

        public SkillEffect[] SkillEffects = new SkillEffect[0];

        /// <summary>The bought impact effect for this theme, or null.</summary>
        public GameObject ImpactFor(string theme) =>
            SkillEffects?.FirstOrDefault(e => e.Theme == theme).Impact;

        /// <summary>The material for this Guardian, or null.</summary>
        public Material ForGuardian(string guardianId) =>
            Guardians?.FirstOrDefault(g => g.GuardianId == guardianId).Material;

        /// <summary>The worn model for this artifact (Model null when it has none).</summary>
        public ArtifactModel ArtifactFor(string artifactId) =>
            Artifacts == null ? default : Artifacts.FirstOrDefault(a => a.ArtifactId == artifactId);

        /// <summary>The clip set for this Guardian, or null.</summary>
        public GuardianClipSet ClipsFor(string guardianId) =>
            Guardians?.FirstOrDefault(g => g.GuardianId == guardianId).Clips;

        /// <summary>The model for this Guardian, or null.</summary>
        public GameObject ModelFor(string guardianId) =>
            Guardians?.FirstOrDefault(g => g.GuardianId == guardianId).Model;
    }
}
