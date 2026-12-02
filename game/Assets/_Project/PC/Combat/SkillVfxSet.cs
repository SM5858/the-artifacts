using System;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Bought effects for skills [DECIDED 2026-12-02 by the student: where a bought effect fits, it replaces the one
    /// made in code]: one prefab to a key, with what is needed to fit it to the skill's area and to time it. A key is
    /// a Guardian skill's id (maul, fissure, ...), an artifact skill's (judgement, beast_form), or one of the player's
    /// spells' (fire_bolt, fire_bolt_hit). Filled by The Artifacts → Build Sandbox Materials from a pack kept out of
    /// git (Assets/ThirdParty); a skill without an entry, or whose prefab is missing, keeps the effect made in code
    /// (GuardianSkillEffects.cs, SpellEffects.cs).
    /// </summary>
    public sealed class SkillVfxSet : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Key;
            public GameObject Prefab;
            [Tooltip("Metres the effect covers as made: its radius for a circle or ring, its reach for a cone, its length for a line.")]
            public float Size;
            [Tooltip("Lines only: metres wide as made. Then it is stretched to the lane's length and width separately.")]
            public float Wide;
            [Tooltip("Seconds from its start to its blow. It is started this long before the skill lands (and played faster when the tell is shorter).")]
            public float Lead;
            [Tooltip("Degrees to turn it so that its own forward is the skill's.")]
            public float Yaw;
            [Tooltip("Seconds until it is removed.")]
            public float Life;
            [Tooltip("Lines only: it is made about its middle, not from its start.")]
            public bool Centered;
        }

        public Entry[] Entries = new Entry[0];

        public bool TryGet(string key, out Entry entry)
        {
            if (Entries != null)
                foreach (var e in Entries)
                    if (e.Key == key && e.Prefab != null) { entry = e; return true; }
            entry = default;
            return false;
        }
    }
}
