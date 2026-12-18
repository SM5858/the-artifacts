using System;
using System.Collections.Generic;

namespace TheArtifacts.Core.Account
{
    /// <summary>
    /// Everything the account keeps (GDD 6.1, 7): unlocked dungeons, the visits behind them, owned and equipped
    /// artifacts, and per-Guardian results. Plain public fields and lists so both Unity's JsonUtility (local saves) and
    /// Cloud Save can store it. Change it only through <see cref="Progress"/>.
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        /// <summary>
        /// Guardian ids whose dungeon is open now; each appears once. A visit opens it, a win closes it again, and a visit
        /// a week or more after that win reopens it (<see cref="Progress.RevisitAfter"/>).
        /// </summary>
        public List<string> UnlockedGuardians = new List<string>();
        /// <summary>Every check-in, including repeats, so a lost unlock can be traced (GDD 7, handoff failure).</summary>
        public List<VisitRecord> Visits = new List<VisitRecord>();
        public List<OwnedArtifact> Artifacts = new List<OwnedArtifact>();
        /// <summary>Equipped artifact ids, in equip order (the default skill bar follows it).</summary>
        public List<string> Equipped = new List<string>();
        public List<GuardianRecord> Guardians = new List<GuardianRecord>();
        /// <summary>The boss has been beaten at least once: the ending has been earned (<see cref="Progress.RecordWin"/>).</summary>
        public bool StoryCleared;
        /// <summary>The starter gear was handed out (<see cref="Progress.GrantStarterGear"/>); false in saves from before it existed.</summary>
        public bool StarterGearGranted;
        /// <summary>How many of the starter items were handed out; 0 in saves from before it was kept (then three, if any).</summary>
        public int StarterGearSet;
        /// <summary>The passive skill she has chosen (a <see cref="TheArtifacts.Core.Combat.PassiveSkill"/> name), "" for none; read it through <see cref="Progress.Passive"/>.</summary>
        public string PassiveSkill = "";
        /// <summary>
        /// The skill on each of the ten skill buttons (<see cref="Progress.SkillButtonNames"/>), "" for none: an
        /// ability's name or an equipped artifact's id. Empty until the player first rearranges them; read it through
        /// <see cref="Progress.SkillKeys"/>, which fills in the defaults and drops what is no longer worn.
        /// </summary>
        public List<string> SkillKeys = new List<string>();
        /// <summary>
        /// The training fight was finished or skipped (<see cref="Progress.FinishTutorial"/>); false for a new account,
        /// which is offered it once (<see cref="Progress.NeedsTutorial"/>).
        /// </summary>
        public bool TutorialDone;
        /// <summary>
        /// Experience earned in all (field monsters and Guardians); her level follows from it
        /// (<see cref="Leveling.LevelAt"/>). 0 in saves from before levels existed: level 1.
        /// </summary>
        public int Xp;
    }

    [Serializable]
    public sealed class VisitRecord
    {
        public string GuardianId;
        /// <summary>How the visit was verified: "gps", "npc", or "simulated" (development only).</summary>
        public string Source;
        /// <summary>UTC, ISO 8601.</summary>
        public string AtUtc;
    }

    [Serializable]
    public sealed class OwnedArtifact
    {
        public string Id;
        /// <summary>How many times it has dropped; only one copy can be equipped.</summary>
        public int Count;
    }

    [Serializable]
    public sealed class GuardianRecord
    {
        public string GuardianId;
        public int Wins;
        /// <summary>UTC, ISO 8601, of the last win (null before the first); the dungeon rests for a week after it.</summary>
        public string LastWinUtc;
        /// <summary>Failed attempts since the last win; sets the easing step (GDD 6.4).</summary>
        public int FailedSinceWin;
    }
}
