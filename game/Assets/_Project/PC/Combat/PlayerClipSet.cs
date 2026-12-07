using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// The humanoid animation clips the player is shown with (bought or made elsewhere; they must be imported as
    /// Humanoid). An empty slot keeps that move as it was: nothing is played for it. With no idle or no run clip the
    /// whole set is ignored and she moves by PlayerMotion's own code, as before.
    /// </summary>
    [CreateAssetMenu(menuName = "The Artifacts/Player Clip Set", fileName = "PlayerClips")]
    public sealed class PlayerClipSet : ScriptableObject
    {
        [Header("Moving (looping)")]
        public AnimationClip Idle;
        public AnimationClip Run;
        [Tooltip("Metres a second the Run clip was made for; her run speed is matched to it. 0 plays it at its own speed.")]
        public float RunClipSpeed;
        [Tooltip("On campus, with her weapons put away. Empty uses Idle and Run there too.")]
        public AnimationClip CampusIdle;
        public AnimationClip CampusRun;

        [Header("Blows")]
        [Tooltip("Auto-attack and each blow of Ultimate Slash; played in turn.")]
        public AnimationClip[] Attacks = new AnimationClip[0];
        public AnimationClip DoubleStrike;
        public AnimationClip Lunge;
        [Tooltip("One clip for the whole of Ultimate Slash; empty plays an Attack for each of its blows.")]
        public AnimationClip Ultimate;
        [Tooltip("How fast each is played, so that it fits the time the fight gives the move.")]
        public float AttackSpeed = 1.2f, DoubleStrikeSpeed = 1.3f, LungeSpeed = 1.6f, UltimateSpeed = 2.2f;

        [Header("Other moves")]
        public AnimationClip Evade;
        public AnimationClip Cast;
        public AnimationClip Hit;
        public AnimationClip Death;

        /// <summary>A spell's own move when she casts it with a staff in hand.</summary>
        [System.Serializable]
        public struct SpellClip
        {
            [Tooltip("The ability's name (FireBolt, Meteor), as the fight reports its use.")]
            public string SkillId;
            public AnimationClip Clip;
            [Tooltip("How fast it is played: a spell takes effect at once, so its move is quick.")]
            public float Speed;
        }

        [Header("Spells cast with a staff")]
        [Tooltip("A spell with no clip here keeps the plain cast (the staff levelled at the foe).")]
        public SpellClip[] StaffCasts = new SpellClip[0];

        public bool Usable => Idle != null && Run != null;
    }
}
