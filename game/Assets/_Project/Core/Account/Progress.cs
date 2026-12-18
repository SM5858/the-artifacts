using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TheArtifacts.Core.Combat;

namespace TheArtifacts.Core.Account
{
    public enum CheckInResult
    {
        Unlocked,
        AlreadyUnlocked,
        /// <summary>Won less than a week ago: the visit is recorded but the dungeon stays closed until the week is out.</summary>
        TooSoon,
    }

    /// <summary>Where a dungeon stands for this player.</summary>
    public enum DungeonState
    {
        /// <summary>Never opened: visit the landmark.</summary>
        Locked,
        /// <summary>Open: the Guardian can be fought (and lost to) until it is beaten.</summary>
        Open,
        /// <summary>Beaten less than a week ago: no rematch until the week is out (GDD 6.6).</summary>
        Resting,
        /// <summary>Beaten, and the week is out: visit the landmark again to reopen it.</summary>
        Revisit,
    }

    /// <summary>The rules that change a <see cref="PlayerProfile"/>: unlock → win → equip → revisit (GDD 2, 6.1, 6.6, 7).</summary>
    /// <summary>The steps a new player is guided through on the campus (<see cref="Progress.NextFirstStep"/>).</summary>
    public enum FirstStep { PutOnGear, ChallengeGuardian }

    public static class Progress
    {
        /// <summary>
        /// After a win the dungeon closes; a visit this long after the win reopens it [DECIDED 2026-11-25]. One artifact
        /// per landmark per week keeps a travel day worth a fixed number of artifacts (GDD 6.6, the daily balance rule).
        /// </summary>
        public static readonly TimeSpan RevisitAfter = TimeSpan.FromDays(7);

        /// <summary>
        /// A verified visit opens the landmark's dungeon. A repeat visit is recorded but adds no second quest (GDD 7),
        /// and a visit within a week of the last win leaves it closed. How the visit is verified (radius, cooldown,
        /// spoofing; Q2) is the check-in client's job.
        /// </summary>
        public static CheckInResult CheckIn(PlayerProfile profile, string guardianId, string source, DateTime utcNow)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            // The boss is no landmark: beating the other Guardians opens it (OpenBoss), a visit does nothing.
            if (PrototypeContent.GuardianById(guardianId).Boss)  // throws on an unknown landmark
                return IsUnlocked(profile, guardianId) ? CheckInResult.AlreadyUnlocked : CheckInResult.TooSoon;
            profile.Visits.Add(new VisitRecord { GuardianId = guardianId, Source = source, AtUtc = Stamp(utcNow) });
            if (profile.UnlockedGuardians.Contains(guardianId)) return CheckInResult.AlreadyUnlocked;
            if (ReopensAt(profile, guardianId) is DateTime reopens && utcNow.ToUniversalTime() < reopens) return CheckInResult.TooSoon;
            profile.UnlockedGuardians.Add(guardianId);
            return CheckInResult.Unlocked;
        }

        public static bool IsUnlocked(PlayerProfile profile, string guardianId) => profile.UnlockedGuardians.Contains(guardianId);

        /// <summary>When the last win was, or null before the first.</summary>
        public static DateTime? LastWin(PlayerProfile profile, string guardianId)
        {
            var stamp = Record(profile, guardianId).LastWinUtc;
            return string.IsNullOrEmpty(stamp) ? (DateTime?)null
                : DateTime.Parse(stamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime();
        }

        /// <summary>From when a visit reopens the dungeon after a win; null if it has never been won.</summary>
        public static DateTime? ReopensAt(PlayerProfile profile, string guardianId) => LastWin(profile, guardianId) + RevisitAfter;

        /// <summary>Every Guardian but the boss has been beaten at least once.</summary>
        public static bool BossReady(PlayerProfile profile) =>
            PrototypeContent.Guardians.Where(g => !g.Boss).All(g => Record(profile, g.Id).Wins > 0);

        /// <summary>
        /// Opens the boss once every other Guardian has been beaten; it then stays open, won or not. Called after each
        /// win and when a save is loaded (a save from before the boss existed may already qualify). Returns true if
        /// the profile changed and needs saving.
        /// </summary>
        public static bool OpenBoss(PlayerProfile profile)
        {
            var boss = PrototypeContent.Boss.Id;
            if (profile.UnlockedGuardians.Contains(boss) || !BossReady(profile)) return false;
            profile.UnlockedGuardians.Add(boss);
            return true;
        }

        public static DungeonState State(PlayerProfile profile, string guardianId, DateTime utcNow)
        {
            if (IsUnlocked(profile, guardianId)) return DungeonState.Open;
            if (PrototypeContent.GuardianById(guardianId).Boss) return DungeonState.Locked;
            var reopens = ReopensAt(profile, guardianId);
            if (reopens == null) return DungeonState.Locked;
            return utcNow.ToUniversalTime() < reopens ? DungeonState.Resting : DungeonState.Revisit;
        }

        public static GuardianRecord Record(PlayerProfile profile, string guardianId) =>
            profile.Guardians.FirstOrDefault(g => g.GuardianId == guardianId) ?? new GuardianRecord { GuardianId = guardianId };

        public static int FailedAttempts(PlayerProfile profile, string guardianId) => Record(profile, guardianId).FailedSinceWin;

        /// <summary>
        /// A loss counts toward easing. A forfeit (closing the client mid-fight) is not reported, so it does not
        /// count (GDD 7, Q6).
        /// </summary>
        public static void RecordLoss(PlayerProfile profile, string guardianId)
        {
            RequireUnlocked(profile, guardianId);
            Upsert(profile, guardianId).FailedSinceWin++;
        }

        /// <summary>
        /// A win rolls this landmark's reward (Combat Spec 5.1; the first win on this Guardian is the better roll),
        /// stores it on the account, resets the failed attempts, and closes the dungeon: a visit a week or more later
        /// reopens it (<see cref="RevisitAfter"/>). Returns the artifact. Beating the last of the Guardians opens the
        /// boss (<see cref="OpenBoss"/>). A win over the boss gives one of his artifacts, leaves him open, and marks
        /// the story cleared.
        /// </summary>
        public static ArtifactDef RecordWin(PlayerProfile profile, string guardianId, Random rng, DateTime utcNow)
        {
            RequireUnlocked(profile, guardianId);
            var record = Upsert(profile, guardianId);
            var boss = PrototypeContent.GuardianById(guardianId).Boss;
            var artifact = Rewards.Roll(PrototypeContent.LootPool(guardianId), firstWin: record.Wins == 0, rng);
            record.Wins++;
            record.FailedSinceWin = 0;
            record.LastWinUtc = Stamp(utcNow);
            // The boss stays open, and beating him clears the story.
            if (boss) profile.StoryCleared = true;
            else profile.UnlockedGuardians.Remove(guardianId);

            var owned = profile.Artifacts.FirstOrDefault(a => a.Id == artifact.Id);
            if (owned == null) profile.Artifacts.Add(new OwnedArtifact { Id = artifact.Id, Count = 1 });
            else owned.Count++;
            OpenBoss(profile);
            return artifact;
        }

        /// <summary>
        /// Gives the starter gear once (new accounts, and saves from before it existed): each item is owned but not
        /// worn; the player puts it on from the equipment page. Returns true if the profile changed and needs saving.
        /// </summary>
        public static bool GrantStarterGear(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            var renamed = RenameItems(profile);
            // Each change to the starter gear raises this; an account that was handed an earlier set is handed what it
            // lacks of today's (the Charm, 2026-12-06) and keeps what it has (the dagger, and a staff, from when the
            // weapons were starter gear).
            if (profile.StarterGearGranted && profile.StarterGearSet >= StarterGearVersion) return renamed;
            foreach (var id in PrototypeContent.StarterItemIds)
                if (!Owns(profile, id)) profile.Artifacts.Add(new OwnedArtifact { Id = id, Count = 1 });
            profile.StarterGearGranted = true;
            profile.StarterGearSet = StarterGearVersion;
            return true;
        }

        const int StarterGearVersion = 6;

        /// <summary>
        /// The gift for finishing the training [DECIDED 2026-12-06 by the student; one training with both weapons
        /// since 2026-12-07]: the dagger and the staff it lent (PrototypeContent.TrainingWeapon) become hers, and the
        /// one she chose at its end goes into her hand, if that is empty or holds the other of the two. Choosing the
        /// staff before she has ever arranged her skills also gives her a caster's set (<see cref="SetCasterSkills"/>). Returns the items given now (none if she had them already).
        /// </summary>
        public static List<ArtifactDef> GrantTrainingWeapons(PlayerProfile profile, bool wieldStaff)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            var both = new[] { PrototypeContent.TrainingWeapon(false), PrototypeContent.TrainingWeapon(true) };
            var given = new List<ArtifactDef>();
            foreach (var id in both)
            {
                if (Owns(profile, id)) continue;
                profile.Artifacts.Add(new OwnedArtifact { Id = id, Count = 1 });
                given.Add(PrototypeContent.Artifact(id));
            }
            var chosen = PrototypeContent.TrainingWeapon(wieldStaff);
            if (!profile.Equipped.Contains(chosen)
                && !profile.Equipped.Any(e => !both.Contains(e) && PrototypeContent.Artifact(e).Slot is ArtifactSlot.RightHand or ArtifactSlot.LeftHand))
                TryEquip(profile, profile.Equipped.Where(e => !both.Contains(e)).Append(chosen));
            if (wieldStaff && profile.Equipped.Contains(chosen) && profile.SkillKeys.Count == 0) SetCasterSkills(profile);
            return given;
        }

        /// <summary>
        /// A caster's set on her buttons [DECIDED 2026-12-07 by the student]: Meteor on R, Frost Field in Lunge's
        /// place and Repel in Double Strike's, so that the set keeps no skill of the blade (Q Repel, W Evade,
        /// E Frost Field, R Meteor, T Lightning, F Fire Bolt from the first layout).
        /// </summary>
        public static void SetCasterSkills(PlayerProfile profile)
        {
            SetSkillKey(profile, Ability.Meteor.ToString(), UltimateButton);
            foreach (var (spell, blade) in new[] { (Ability.FrostField, Ability.Lunge), (Ability.Repel, Ability.DoubleStrike) })
            {
                var button = Array.IndexOf(SkillKeys(profile), blade.ToString());
                if (button >= 0) SetSkillKey(profile, spell.ToString(), button);
            }
        }

        // ---------------- Training [DECIDED 2026-12-03 by the student: a practice fight for a first-time player] ----------------

        /// <summary>
        /// A new account is offered the training fight once: until it is finished or skipped. A save from before the
        /// training existed that has already fought a Guardian is not asked.
        /// </summary>
        public static bool NeedsTutorial(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            return !profile.TutorialDone && !profile.Guardians.Any(g => g.Wins > 0 || g.FailedSinceWin > 0);
        }

        /// <summary>The training was finished or skipped; returns true if the profile changed and needs saving.</summary>
        public static bool FinishTutorial(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (profile.TutorialDone) return false;
            profile.TutorialDone = true;
            return true;
        }

        /// <summary>
        /// What a player who has not won yet should do next on the campus, for the line that guides her there:
        /// put on the starter gear, then challenge a Guardian. Null once she has won a fight.
        /// </summary>
        public static FirstStep? NextFirstStep(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (profile.Guardians.Any(g => g.Wins > 0)) return null;
            if (profile.Equipped.Count == 0 && profile.Artifacts.Count > 0) return FirstStep.PutOnGear;
            return FirstStep.ChallengeGuardian;
        }

        // ---------------- Skill buttons [DECIDED 2026-11-30 by the student: she chooses which button casts which skill] ----------------

        /// <summary>
        /// The ten skill buttons, in the order <see cref="SkillKeys"/> lists them [DECIDED 2026-12-07 by the student:
        /// fixed for now at Q W E R T F for her own skills and 1 2 3 4 for her items' skills; with more skills than
        /// buttons she gives one up to bring another. More buttons may come when there are many more skills].
        /// </summary>
        public static readonly IReadOnlyList<string> SkillButtonNames = new[] { "Q", "W", "E", "R", "T", "F", "1", "2", "3", "4" };

        /// <summary>The first of the buttons for her items' skills (the 1 key); the buttons before it are for her own.</summary>
        public const int FirstItemButton = 6;

        /// <summary>
        /// The R button [DECIDED 2026-12-06 by the student]: it takes only an ultimate skill (<see cref="IsUltimate"/>),
        /// and an ultimate goes nowhere else, so she brings one ultimate to a fight: the one she has put on R.
        /// </summary>
        public const int UltimateButton = 3;

        /// <summary>Whether a skill on the buttons (an ability's name, or an artifact's id) is an ultimate. No artifact's skill is one today.</summary>
        public static bool IsUltimate(string skillId) =>
            Enum.TryParse<Ability>(skillId, out var ability) && PlayerRules.IsUltimate(ability);

        /// <summary>Her own abilities, in their default button order (Q W E R T F); Frost Field and Repel, more than the buttons hold, and Meteor, the second ultimate, wait off the buttons.</summary>
        public static readonly IReadOnlyList<Ability> Abilities = new[]
        {
            Ability.DoubleStrike, Ability.Evade, Ability.Lunge, Ability.UltimateSlash, Ability.LightningBolt, Ability.FireBolt,
            Ability.FrostField, Ability.Repel, Ability.Meteor,
        };

        /// <summary>Equipped artifacts that have a skill, in equip order (at most the six the fight's skill bar holds).</summary>
        static IEnumerable<string> ArtifactSkills(PlayerProfile profile) =>
            profile.Equipped.Where(id => PrototypeContent.Artifact(id).Trait.Any(p => p.Mode == TraitMode.EquipmentSkill))
                .Take(PlayerRules.SkillBarSize);

        /// <summary>Every skill she has: her abilities, then her equipped artifacts' skills.</summary>
        static List<string> Skills(PlayerProfile profile) =>
            Abilities.Select(a => a.ToString()).Concat(ArtifactSkills(profile)).ToList();

        /// <summary>
        /// The skill on each button now, null for an empty one: the saved layout, without skills she no longer has (an
        /// artifact taken off), and with every skill she has and has not placed put on a free button (her abilities from
        /// Q, an artifact's skill from 1). R holds only an ultimate and an ultimate sits only on R: of two ultimates one
        /// is on R (the first, until she chooses) and the other is off the buttons (<see cref="SkillsOff"/>); any other
        /// skill has a button as long as one of its own kind's is free.
        /// </summary>
        public static string[] SkillKeys(PlayerProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            var abilities = Abilities.Select(a => a.ToString()).ToList();
            var artifacts = ArtifactSkills(profile).ToList();
            var keys = new string[SkillButtonNames.Count];
            for (var i = 0; i < keys.Length && i < profile.SkillKeys.Count; i++)
            {
                var id = profile.SkillKeys[i];
                if (!string.IsNullOrEmpty(id) && (abilities.Contains(id) || artifacts.Contains(id)) && !keys.Contains(id)
                    && ButtonRefusal(id, i) == null) keys[i] = id;  // also mends a layout saved before these rules
            }
            // Her own skills go on Q W E (R) T F and her items' skills on 1 2 3 4, and neither on the other's
            // [DECIDED 2026-12-07 by the student]: a skill that finds its buttons full waits off them.
            var own = new[] { 0, 1, 2, 4, 5 };
            var items = new[] { 6, 7, 8, 9 };
            void Place(string id, int[] order)
            {
                if (keys.Contains(id)) return;
                if (IsUltimate(id))
                {
                    if (keys[UltimateButton] == null) keys[UltimateButton] = id;
                    return;
                }
                foreach (var i in order)
                {
                    if (keys[i] != null) continue;
                    keys[i] = id;
                    return;
                }
            }
            foreach (var id in abilities) Place(id, own);
            foreach (var id in artifacts) Place(id, items);
            return keys;
        }

        /// <summary>
        /// Why a skill cannot go on a button, or null when it can: an ultimate goes only on R and R takes only an
        /// ultimate; her own skills go on Q W E R T F and her items' skills on 1 2 3 4.
        /// </summary>
        public static string ButtonRefusal(string skillId, int button)
        {
            if (IsUltimate(skillId) != (button == UltimateButton))
                return IsUltimate(skillId) ? "An ultimate skill goes on R." : "Only an ultimate skill can go on R.";
            var own = Enum.TryParse<Ability>(skillId, out _);
            if (own != (button < FirstItemButton))
                return own ? "Your own skills go on Q W E R T F." : "An item's skill goes on 1, 2, 3 or 4.";
            return null;
        }

        /// <summary>The skills she has that are on no button: the ultimate she has not chosen, and any skill that found its buttons full (Frost Field, until she gives another up for it).</summary>
        public static List<string> SkillsOff(PlayerProfile profile)
        {
            var keys = SkillKeys(profile);
            return Skills(profile).Where(id => !keys.Contains(id)).ToList();
        }

        /// <summary>
        /// Puts a skill on a button (0–9), if it may go there (<see cref="ButtonRefusal"/>). It swaps with the skill
        /// there, or, coming from off the buttons, takes its place, and that one comes off the buttons. Returns null
        /// on success, or why it was refused.
        /// </summary>
        public static string SetSkillKey(PlayerProfile profile, string skillId, int button)
        {
            var keys = SkillKeys(profile);
            if (button < 0 || button >= keys.Length) return "No such skill button.";
            if (!Skills(profile).Contains(skillId)) return "You do not have that skill.";
            var refusal = ButtonRefusal(skillId, button);
            if (refusal != null) return refusal;
            var from = Array.IndexOf(keys, skillId);
            if (from >= 0) (keys[from], keys[button]) = (keys[button], keys[from]);
            else keys[button] = skillId;
            profile.SkillKeys = keys.Select(k => k ?? "").ToList();
            return null;
        }

        // ---------------- The passive skill [DECIDED 2026-12-06 by the student: one at a time, chosen in the skill window] ----------------

        /// <summary>The passive skills she can choose from: all three from the start.</summary>
        public static readonly IReadOnlyList<PassiveSkill> Passives = new[] { PassiveSkill.Meditation, PassiveSkill.ManaVamp, PassiveSkill.Momentum };

        /// <summary>The passive skill she has chosen (none until she chooses).</summary>
        public static PassiveSkill Passive(PlayerProfile profile) =>
            Enum.TryParse<PassiveSkill>(profile?.PassiveSkill, out var passive) ? passive : PassiveSkill.None;

        public static void SetPassive(PlayerProfile profile, PassiveSkill passive)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            profile.PassiveSkill = passive == PassiveSkill.None ? "" : passive.ToString();
        }

        /// <summary>Gives items whose id changed (PrototypeContent.RenamedItemIds) their new id. Returns true if any did.</summary>
        static bool RenameItems(PlayerProfile profile)
        {
            var changed = false;
            foreach (var owned in profile.Artifacts)
                if (PrototypeContent.RenamedItemIds.TryGetValue(owned.Id, out var id)) { owned.Id = id; changed = true; }
            for (var i = 0; i < profile.Equipped.Count; i++)
                if (PrototypeContent.RenamedItemIds.TryGetValue(profile.Equipped[i], out var id)) { profile.Equipped[i] = id; changed = true; }
            return changed;
        }

        public static bool Owns(PlayerProfile profile, string artifactId) => profile.Artifacts.Any(a => a.Id == artifactId);

        /// <summary>Equips exactly these artifacts, in this order. Returns null on success, or why it was refused.</summary>
        public static string TryEquip(PlayerProfile profile, IEnumerable<string> artifactIds)
        {
            var ids = (artifactIds ?? Enumerable.Empty<string>()).ToList();
            if (ids.Distinct().Count() != ids.Count) return "An artifact can be equipped only once.";
            var missing = ids.FirstOrDefault(id => !Owns(profile, id));
            if (missing != null) return $"You do not own '{missing}'.";
            try { PrototypeContent.Build(ids.ToArray()); }
            catch (ArgumentException e) { return e.Message; }
            profile.Equipped = ids;
            return null;
        }

        // ---------------- Hands: a main weapon in the right, an off-hand weapon in the left [DECIDED 2026-12-01 by the student] ----------------

        static bool HeldInAHand(string id)
        {
            var slot = PrototypeContent.Artifact(id).Slot;
            return slot == ArtifactSlot.RightHand || slot == ArtifactSlot.LeftHand;
        }

        /// <summary>The slot each of these item ids is worn in when worn together.</summary>
        static Dictionary<string, ArtifactSlot> Slots(IEnumerable<string> ids) =>
            PrototypeContent.SlotsOf(ids.Select(PrototypeContent.Artifact)).ToDictionary(kv => kv.Key.Id, kv => kv.Value);

        /// <summary>The slot an equipped item is worn in (her off-hand weapon is in the left hand); its own slot if it is not on.</summary>
        public static ArtifactSlot SlotOf(PlayerProfile profile, string artifactId) =>
            Slots(profile.Equipped).TryGetValue(artifactId, out var slot) ? slot : PrototypeContent.Artifact(artifactId).Slot;

        /// <summary>The ids of her main weapon and her off-hand item, null for an empty hand.</summary>
        public static (string main, string off) Hands(PlayerProfile profile)
        {
            var slots = Slots(profile.Equipped);
            return (profile.Equipped.FirstOrDefault(id => slots[id] == ArtifactSlot.RightHand),
                    profile.Equipped.FirstOrDefault(id => slots[id] == ArtifactSlot.LeftHand));
        }

        /// <summary>Puts these two in her hands (either may be null), leaving the rest of what she wears as it is.</summary>
        static string SetHands(PlayerProfile profile, string main, string off)
        {
            var next = profile.Equipped.Where(id => !HeldInAHand(id)).ToList();
            if (main != null) next.Add(main);  // the main weapon is listed before the off-hand one (PrototypeContent.SlotsOf)
            if (off != null) next.Add(off);
            return TryEquip(profile, next);
        }

        static int Grade(string id) => (int)PrototypeContent.Artifact(id).Rarity;  // 0 for a general item

        /// <summary>
        /// Puts an owned item on, or takes it off if it is on. A weapon goes in her right hand if it is empty. With a
        /// main weapon already there and the left hand free, the two are held together when one of them may be an
        /// off-hand weapon, the higher grade as the main one; otherwise the new weapon replaces the main one. Anything
        /// else replaces whatever filled its slot (a trinket replaces the older trinket when both are taken). Returns
        /// null on success, or why it was refused. (Dragging onto a hand's slot chooses the hand: <see cref="EquipAt"/>.)
        /// </summary>
        public static string ToggleEquip(PlayerProfile profile, string artifactId)
        {
            if (profile.Equipped.Contains(artifactId)) return Unequip(profile, artifactId);
            var artifact = PrototypeContent.Artifact(artifactId);
            var (main, off) = Hands(profile);
            if (artifact.Slot == ArtifactSlot.LeftHand)
                return main == null ? "An off-hand item needs a main weapon in the right hand." : SetHands(profile, main, artifactId);
            if (artifact.Slot == ArtifactSlot.RightHand)
            {
                if (main == null) return SetHands(profile, artifactId, off);
                if (off != null) return SetHands(profile, artifactId, off);
                var old = PrototypeContent.Artifact(main);
                var newIsMain = !artifact.CanOffHand || (old.CanOffHand && Grade(artifactId) >= Grade(main));
                if (newIsMain) return SetHands(profile, artifactId, old.CanOffHand ? main : null);
                return SetHands(profile, main, artifactId);
            }

            var next = profile.Equipped.ToList();
            var sameSlot = next.Where(id => PrototypeContent.Artifact(id).Slot == artifact.Slot).ToList();
            if (sameSlot.Count >= PlayerBuild.SlotCapacity(artifact.Slot)) next.Remove(sameSlot[0]);
            next.Add(artifactId);
            return TryEquip(profile, next);
        }

        /// <summary>
        /// Puts an owned item into a slot the player dropped it on (the equipment screen's drag and drop), replacing
        /// what was there: for the two trinket slots, <paramref name="index"/> (0 or 1) says which. Returns null on
        /// success, or why it was refused (a helm cannot go in the boots slot).
        ///
        /// Hands: the right hand takes any weapon, as her main weapon (the one it replaces becomes her off-hand weapon
        /// if it may be one and that hand is free). The left hand takes only a dagger, a one-handed sword, a shield or a
        /// magic off-hand, and only beside a main weapon: with one weapon, it is in her right hand. Dropping her main
        /// weapon on the left hand swaps the two when the other can be a main weapon.
        /// </summary>
        public static string EquipAt(PlayerProfile profile, string artifactId, ArtifactSlot slot, int index = 0)
        {
            var artifact = PrototypeContent.Artifact(artifactId);
            if (slot == ArtifactSlot.RightHand || slot == ArtifactSlot.LeftHand)
            {
                if (!HeldInAHand(artifactId)) return $"{artifact.Name} goes in the {SlotName(artifact.Slot)} slot.";
                if (!Owns(profile, artifactId)) return $"You do not own '{artifactId}'.";
                var (main, off) = Hands(profile);
                if (slot == ArtifactSlot.RightHand)
                {
                    if (artifact.IsOffHandOnly) return $"{artifact.Name} is an off-hand item: it goes in the left hand, beside a main weapon.";
                    if (main == artifactId) return null;
                    if (off == artifactId) off = null;
                    // The weapon she was holding moves to her other hand if it can and that hand is free.
                    if (off == null && main != null && PrototypeContent.Artifact(main).CanOffHand) off = main;
                    return SetHands(profile, artifactId, off);
                }
                if (!artifact.CanOffHand)
                    return $"{artifact.Name} cannot be worn in the off hand (a dagger, a one-handed sword, a shield or a magic off-hand can).";
                if (off == artifactId) return null;
                if (main == artifactId)
                {
                    // Her only weapon stays in her right hand; with a second that can lead, the two swap.
                    if (off == null || PrototypeContent.Artifact(off).IsOffHandOnly) return "With one weapon, it is held in the right hand.";
                    return SetHands(profile, off, artifactId);
                }
                if (main == null) return "With one weapon, it is held in the right hand: equip a main weapon first.";
                return SetHands(profile, main, artifactId);
            }

            if (artifact.Slot != slot) return $"{artifact.Name} goes in the {SlotName(artifact.Slot)} slot.";
            var next = profile.Equipped.Where(id => id != artifactId).ToList();
            var inSlot = next.Where(id => PrototypeContent.Artifact(id).Slot == slot).ToList();
            var at = next.Count;
            if (index < inSlot.Count)
            {
                at = next.IndexOf(inSlot[index]);
                next.RemoveAt(at);
            }
            else if (inSlot.Count >= PlayerBuild.SlotCapacity(slot))
                next.Remove(inSlot[0]);
            next.Insert(Math.Min(at, next.Count), artifactId);
            return TryEquip(profile, next);
        }

        /// <summary>
        /// Takes an item off (dragged out of its slot). Returns null on success. With her main weapon gone, an off-hand
        /// weapon becomes the main one (a single weapon is in her right hand); an off-hand-only item comes off with it.
        /// </summary>
        public static string Unequip(PlayerProfile profile, string artifactId)
        {
            var next = profile.Equipped.Where(id => id != artifactId).ToList();
            if (next.All(id => PrototypeContent.Artifact(id).Slot != ArtifactSlot.RightHand))
                next.RemoveAll(id => PrototypeContent.Artifact(id).Slot == ArtifactSlot.LeftHand);
            return TryEquip(profile, next);
        }

        public static string SlotName(ArtifactSlot slot) => slot switch
        {
            ArtifactSlot.LeftHand => "left hand",
            ArtifactSlot.RightHand => "right hand",
            _ => slot.ToString().ToLowerInvariant(),
        };

        public static PlayerBuild Build(PlayerProfile profile) => PrototypeContent.BuildAt(Level(profile), profile.Equipped.ToArray());

        /// <summary>Her level (1 to <see cref="Leveling.MaxLevel"/>), from the experience she has earned.</summary>
        public static int Level(PlayerProfile profile) => Leveling.LevelAt(profile.Xp);

        /// <summary>Adds experience (never past what the top level needs). Returns how many levels she gained by it.</summary>
        public static int GainXp(PlayerProfile profile, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            var before = Level(profile);
            profile.Xp = Math.Min(Leveling.XpForLevel(Leveling.MaxLevel), profile.Xp + amount);
            return Level(profile) - before;
        }

        static string Stamp(DateTime utc) => utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

        static void RequireUnlocked(PlayerProfile profile, string guardianId)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (!IsUnlocked(profile, guardianId))
                throw new InvalidOperationException($"'{guardianId}' is not unlocked; visit its landmark first.");
        }

        static GuardianRecord Upsert(PlayerProfile profile, string guardianId)
        {
            var record = profile.Guardians.FirstOrDefault(g => g.GuardianId == guardianId);
            if (record != null) return record;
            record = new GuardianRecord { GuardianId = guardianId };
            profile.Guardians.Add(record);
            return record;
        }
    }
}
