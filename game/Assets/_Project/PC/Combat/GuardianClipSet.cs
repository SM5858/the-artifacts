using System;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Clips for a Guardian: humanoid ones for one that stands like a person (the lich, the Origin Sage, the golem), or
    /// another animal's with its rig for one on four legs (the lion: <see cref="SourceRig"/>): what it stands
    /// and moves in, a clip for each skill with the moment in it when the blow lands, and clips for its own blow, a
    /// hit taken and its fall. Filled by The Artifacts → Build Sandbox Materials from bought packs kept out of git
    /// (Assets/ThirdParty); a Guardian without a set, or whose set has lost its clips, moves by GuardianMotion's code.
    /// </summary>
    public sealed class GuardianClipSet : ScriptableObject
    {
        [Serializable]
        public struct SkillClip
        {
            [Tooltip("A Guardian skill's id (cleave, slam, ...), shape:Cone (Line, Circle, Ring, CirclesOnPlayer, None) for any skill of that shape, or * for any skill without a clip of its own.")]
            public string SkillId;
            public AnimationClip Clip;
            [Tooltip("Seconds into the clip when its blow lands: the tell winds the clip up to here, and it runs on from here when the skill lands.")]
            public float Impact;
        }

        public AnimationClip Idle, Move;
        [Tooltip("Metres a second the Move clip was made for, at the Guardian's size; 0 plays it at its own speed.")]
        public float MoveClipSpeed;
        public SkillClip[] Skills = new SkillClip[0];
        [Tooltip("Its own blow between skills (the auto-attack).")]
        public AnimationClip Auto;
        public float AutoImpact;
        public AnimationClip Hit, Death;

        [Tooltip("For clips that are not humanoid: the model they were made for (a bought pack's animal). It is kept hidden, moved by the clips, and its pose is carried onto the Guardian's own skeleton each frame (QuadrupedRetarget).")]
        public GameObject SourceRig;

        public bool Usable => Idle != null && Move != null;

        /// <summary>The clip for a skill: its own, or its shape's, or the * entry; Clip is null when there is none.</summary>
        public SkillClip For(string skillId, string shape = null)
        {
            SkillClip any = default, shaped = default;
            foreach (var s in Skills)
            {
                if (s.Clip == null) continue;
                if (s.SkillId == skillId) return s;
                if (shape != null && s.SkillId == "shape:" + shape) shaped = s;
                if (s.SkillId == "*") any = s;
            }
            return shaped.Clip != null ? shaped : any;
        }
    }
}
