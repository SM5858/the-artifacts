using System;

namespace TheArtifacts.Core.Account
{
    /// <summary>
    /// Character levels [DECIDED 2026-12-18 by the student: levels enter the game; the curve is proposed]. In the story
    /// they are the ring's gift (GDD 6.8). Experience comes from field monsters and Guardians; a level raises health,
    /// mana, Strength and Intelligence, never Speed (GDD 6.2). General power has a ceiling (GDD 6.6): the level cap.
    /// Levels do not count toward gear score, so they do not change the tier of the Guardian she meets.
    /// </summary>
    public static class Leveling
    {
        public const int MaxLevel = 10;
        /// <summary>Each level adds this share of the level-1 stats.</summary>
        public const float StatPerLevel = 0.04f;
        const int XpStep = 60;

        /// <summary>Experience in all needed to be this level: 0, 60, 180, 360 ... (each level asks 60 more than the last).</summary>
        public static int XpForLevel(int level)
        {
            if (level < 1 || level > MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            return XpStep * level * (level - 1) / 2;
        }

        public static int LevelAt(int xp)
        {
            var level = 1;
            while (level < MaxLevel && xp >= XpForLevel(level + 1)) level++;
            return level;
        }

        /// <summary>What her level-1 health, mana, Strength and Intelligence are multiplied by at a level.</summary>
        public static float StatScale(int level) => 1f + StatPerLevel * (Math.Min(Math.Max(level, 1), MaxLevel) - 1);

        /// <summary>Experience earned within the current level and what the next one asks; (0, 0) at the top level.</summary>
        public static (int have, int need) Within(int xp)
        {
            var level = LevelAt(xp);
            if (level >= MaxLevel) return (0, 0);
            return (xp - XpForLevel(level), XpForLevel(level + 1) - XpForLevel(level));
        }
    }
}
