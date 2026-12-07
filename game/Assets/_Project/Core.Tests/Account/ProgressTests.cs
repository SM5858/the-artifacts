using System;
using System.Linq;
using NUnit.Framework;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;

namespace TheArtifacts.Core.Tests.Account
{
    public class ProgressTests
    {
        const string Lion = "columbia_lion";
        const string Bookstore = "book_keeper";
        static readonly DateTime Now = new DateTime(2026, 11, 20, 15, 0, 0, DateTimeKind.Utc);

        static PlayerProfile Unlocked(params string[] guardianIds)
        {
            var p = new PlayerProfile();
            foreach (var id in guardianIds) Progress.CheckIn(p, id, "simulated", Now);
            return p;
        }

        [Test]
        public void StarterGear_IsOwnedButNotWornByANewAccount_AndGivenOnlyOnce()
        {
            var p = new PlayerProfile();

            Assert.That(Progress.GrantStarterGear(p), Is.True);
            Assert.That(p.Artifacts.Select(a => a.Id), Is.EquivalentTo(PrototypeContent.StarterItemIds));
            Assert.That(p.Equipped, Is.Empty, "the player puts it on");

            Assert.That(Progress.GrantStarterGear(p), Is.False);
            Assert.That(p.Artifacts.Count, Is.EqualTo(PrototypeContent.StarterItemIds.Count));
            Assert.That(PrototypeContent.StarterItemIds, Has.No.Member("hunters_dagger").And.No.Member("hunters_staff"), "the weapons are the trainings' gifts");
        }

        [Test]
        public void TrainingWeapons_AreTheGiftForFinishingTheTraining_GivenOnce_AndTheChosenOneGoesIntoHerHand()
        {
            var p = new PlayerProfile();
            Progress.GrantStarterGear(p);

            Assert.That(Progress.GrantTrainingWeapons(p, wieldStaff: false).Select(a => a.Id), Is.EqualTo(new[] { "hunters_dagger", "hunters_staff" }));
            Assert.That(p.Equipped, Is.EqualTo(new[] { "hunters_dagger" }), "she chose the dagger");
            Assert.That(Progress.Build(p).Strength, Is.EqualTo(PrototypeContent.StarterBuild.Strength + 5f));
            Assert.That(p.Artifacts.Select(a => a.Id), Is.EquivalentTo(PrototypeContent.BeginnerItemIds));
            Assert.That(p.SkillKeys, Is.Empty, "her skills are as they were");

            // The training again, choosing the staff this time: nothing new is given, and the staff takes the dagger's place.
            Assert.That(Progress.GrantTrainingWeapons(p, wieldStaff: true), Is.Empty, "once");
            Assert.That(p.Equipped, Is.EqualTo(new[] { "hunters_staff" }));
            // With the staff, and her skills never arranged, she gets a caster's set.
            var keys = Progress.SkillKeys(p);
            Assert.That(keys[Progress.UltimateButton], Is.EqualTo("Meteor"));
            Assert.That(keys[2], Is.EqualTo("FrostField"));
            Assert.That(keys[0], Is.EqualTo("Repel"), "no skill of the blade is left in it");
            Assert.That(Progress.SkillsOff(p), Is.EquivalentTo(new[] { "DoubleStrike", "Lunge", "UltimateSlash" }));

            // A layout she arranged herself is left alone.
            Assert.That(Progress.SetSkillKey(p, "Lunge", 2), Is.Null);
            Progress.GrantTrainingWeapons(p, wieldStaff: false);
            Progress.GrantTrainingWeapons(p, wieldStaff: true);
            Assert.That(Progress.SkillKeys(p)[2], Is.EqualTo("Lunge"));
        }

        [Test]
        public void StarterGear_GivenToAnOlderSave_LeavesWhatItWearsAlone()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_fang", Count = 1 });
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_fang" }), Is.Null);

            Progress.GrantStarterGear(p);
            Progress.GrantTrainingWeapons(p, wieldStaff: false);

            Assert.That(p.Equipped, Is.EqualTo(new[] { "columbia_lions_fang" }));
            Assert.That(Progress.Owns(p, "hunters_dagger"), Is.True);
            Assert.That(Progress.ToggleEquip(p, "hunters_dagger"), Is.Null);
            Assert.That(p.Equipped, Is.EqualTo(new[] { "columbia_lions_fang", "hunters_dagger" }), "the dagger goes in her other hand");
        }

        [Test]
        public void Tutorial_IsOfferedToANewAccountOnce_AndNotToASaveThatHasFought()
        {
            var p = new PlayerProfile();
            Assert.That(Progress.NeedsTutorial(p), Is.True);
            Assert.That(Progress.FinishTutorial(p), Is.True);
            Assert.That(Progress.NeedsTutorial(p), Is.False);
            Assert.That(Progress.FinishTutorial(p), Is.False, "nothing more to save");

            var old = Unlocked(Lion);
            Progress.RecordLoss(old, Lion);
            Assert.That(Progress.NeedsTutorial(old), Is.False, "a save from before the training that has already fought");
        }

        [Test]
        public void FirstSteps_PutOnTheGear_ThenChallengeAGuardian_ThenNothingOnceSheHasWon()
        {
            var p = Unlocked(Lion);
            Progress.GrantStarterGear(p);
            Assert.That(Progress.NextFirstStep(p), Is.EqualTo(FirstStep.PutOnGear));

            Assert.That(Progress.ToggleEquip(p, "hunters_vest"), Is.Null);
            Assert.That(Progress.NextFirstStep(p), Is.EqualTo(FirstStep.ChallengeGuardian));

            Progress.RecordWin(p, Lion, new Random(1), Now);
            Assert.That(Progress.NextFirstStep(p), Is.Null);
        }

        static PlayerProfile Armed()
        {
            var p = new PlayerProfile();
            Progress.GrantStarterGear(p);
            foreach (var id in new[] { "hunters_dagger", "columbia_lions_fang", "staff_of_alma_mater" }) p.Artifacts.Add(new OwnedArtifact { Id = id, Count = 1 });
            return p;
        }

        [Test]
        public void Hands_OneWeaponIsInTheRightHand_ASecondMayBeAnOffHandWeapon()
        {
            var p = Armed();

            // One weapon: the right hand, whichever slot it is dropped on.
            Assert.That(Progress.EquipAt(p, "hunters_dagger", ArtifactSlot.LeftHand), Does.Contain("right hand"), "the off hand is not for a single weapon");
            Assert.That(p.Equipped, Is.Empty);
            Assert.That(Progress.EquipAt(p, "hunters_dagger", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("hunters_dagger", (string)null)));
            Assert.That(Progress.EquipAt(p, "hunters_dagger", ArtifactSlot.LeftHand), Does.Contain("right hand"), "still her only weapon");

            // The Fang dropped on the right hand becomes her main weapon; the dagger it replaces moves to her off hand.
            Assert.That(Progress.EquipAt(p, "columbia_lions_fang", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("columbia_lions_fang", "hunters_dagger")));
            Assert.That(Progress.SlotOf(p, "hunters_dagger"), Is.EqualTo(ArtifactSlot.LeftHand));
            Assert.That(Progress.Build(p).Strength, Is.EqualTo(PrototypeContent.StarterBuild.Strength + 20f + 5f), "both count");

            // Both are daggers, so they can change hands: dropping the main weapon on the off hand swaps them.
            Assert.That(Progress.EquipAt(p, "columbia_lions_fang", ArtifactSlot.LeftHand), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("hunters_dagger", "columbia_lions_fang")));
            Assert.That(Progress.EquipAt(p, "columbia_lions_fang", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("columbia_lions_fang", "hunters_dagger")));

            // With the main weapon taken off, the one left is in her right hand.
            Assert.That(Progress.Unequip(p, "columbia_lions_fang"), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("hunters_dagger", (string)null)));
        }

        [Test]
        public void Hands_OnlySomeKindsOfWeaponCanBeOffHand()
        {
            var p = Armed();
            Assert.That(PrototypeContent.Artifact("hunters_dagger").CanOffHand, Is.True);
            Assert.That(PrototypeContent.Artifact("columbia_lions_fang").CanOffHand, Is.True, "a dagger");
            Assert.That(PrototypeContent.Artifact("staff_of_alma_mater").CanOffHand, Is.False, "a staff is a main weapon");

            // The staff beside the dagger: fine as the main weapon, refused in the off hand.
            Assert.That(Progress.EquipAt(p, "hunters_dagger", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.EquipAt(p, "staff_of_alma_mater", ArtifactSlot.LeftHand), Does.Contain("cannot be worn in the off hand"));
            Assert.That(Progress.Hands(p), Is.EqualTo(("hunters_dagger", (string)null)));
            Assert.That(Progress.EquipAt(p, "staff_of_alma_mater", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("staff_of_alma_mater", "hunters_dagger")), "the dagger moves to her off hand");

            // The staff cannot change places with it, and a main weapon that cannot be off-hand is replaced, not moved.
            Assert.That(Progress.EquipAt(p, "staff_of_alma_mater", ArtifactSlot.LeftHand), Does.Contain("cannot be worn in the off hand"));
            Assert.That(Progress.Unequip(p, "hunters_dagger"), Is.Null);
            Assert.That(Progress.EquipAt(p, "columbia_lions_fang", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("columbia_lions_fang", (string)null)), "the staff came off");

            // Two main-only weapons can never be held together, and nothing but a hand item goes on a hand.
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_fang", "staff_of_alma_mater" }), Does.Contain("cannot be worn in the off hand"));
            Assert.That(Progress.EquipAt(p, "hunters_boots", ArtifactSlot.LeftHand), Does.Contain("boots slot"));
        }

        [Test]
        public void Hands_PuttingAWeaponOnByItself_LeadsWithTheHigherGrade()
        {
            var p = Armed();
            Assert.That(Progress.ToggleEquip(p, "columbia_lions_fang"), Is.Null);
            Assert.That(Progress.ToggleEquip(p, "hunters_dagger"), Is.Null);
            Assert.That(Progress.Hands(p), Is.EqualTo(("columbia_lions_fang", "hunters_dagger")), "the Fang leads whichever was put on first");

            var q = Armed();
            Assert.That(Progress.ToggleEquip(q, "hunters_dagger"), Is.Null);
            Assert.That(Progress.ToggleEquip(q, "columbia_lions_fang"), Is.Null);
            Assert.That(Progress.Hands(q), Is.EqualTo(("columbia_lions_fang", "hunters_dagger")));

            Assert.That(Progress.ToggleEquip(q, "staff_of_alma_mater"), Is.Null);
            Assert.That(Progress.Hands(q), Is.EqualTo(("staff_of_alma_mater", "hunters_dagger")), "a new main weapon replaces the old; the off hand stays");
        }

        [Test]
        public void Boss_OpensWhenEveryOtherGuardianIsBeaten_AndAWinClearsTheStory()
        {
            var boss = PrototypeContent.Boss.Id;
            Assert.That(boss, Is.EqualTo("origin_sage"));
            var p = new PlayerProfile();
            var others = PrototypeContent.Guardians.Where(g => !g.Boss).Select(g => g.Id).ToArray();
            Assert.That(others, Has.Length.EqualTo(3));

            // A visit does not open him, and he cannot be fought or beaten before the others.
            Assert.That(Progress.CheckIn(p, boss, "simulated", Now), Is.EqualTo(CheckInResult.TooSoon));
            Assert.That(p.Visits, Is.Empty);
            Assert.That(Progress.State(p, boss, Now), Is.EqualTo(DungeonState.Locked));
            Assert.Throws<InvalidOperationException>(() => Progress.RecordWin(p, boss, new Random(1), Now));

            foreach (var id in others)
            {
                Assert.That(Progress.IsUnlocked(p, boss), Is.False, $"before {id}");
                Progress.CheckIn(p, id, "simulated", Now);
                Progress.RecordWin(p, id, new Random(1), Now);
            }
            Assert.That(Progress.State(p, boss, Now), Is.EqualTo(DungeonState.Open), "the last win opened him");
            Assert.That(p.StoryCleared, Is.False);

            // A loss counts toward easing; a win gives his staff or his sword, clears the story and leaves him open.
            Progress.RecordLoss(p, boss);
            Assert.That(Progress.FailedAttempts(p, boss), Is.EqualTo(1));
            var owned = p.Artifacts.Sum(a => a.Count);
            var drops = Enumerable.Range(0, 40).Select(seed => Progress.RecordWin(p, boss, new Random(seed), Now)).ToList();
            Assert.That(drops.Select(a => a.Id).Distinct(), Is.EquivalentTo(new[] { "sage_staff", "sage_sword" }), "either may drop");
            Assert.That(drops.All(a => a.Rarity == Rarity.Mythic), Is.True);
            Assert.That(p.StoryCleared, Is.True);
            Assert.That(p.Artifacts.Sum(a => a.Count), Is.EqualTo(owned + 40));
            Assert.That(Progress.State(p, boss, Now.AddDays(30)), Is.EqualTo(DungeonState.Open));
            Assert.That(Progress.Record(p, boss).Wins, Is.EqualTo(40));
            Assert.That(PrototypeContent.EasingThreshold(boss), Is.EqualTo(10), "he eases early although his pool is Mythic");
        }

        [Test]
        public void Boss_OpensForASaveThatHadAlreadyBeatenTheOthers()
        {
            var p = new PlayerProfile();
            foreach (var g in PrototypeContent.Guardians.Where(g => !g.Boss))
                p.Guardians.Add(new GuardianRecord { GuardianId = g.Id, Wins = 1 });
            Assert.That(Progress.OpenBoss(p), Is.True);
            Assert.That(Progress.OpenBoss(p), Is.False, "once");
            Assert.That(Progress.IsUnlocked(p, PrototypeContent.Boss.Id), Is.True);
        }

        [Test]
        public void Boss_FightsInAWiderArenaWithMoreHealth()
        {
            var sage = PrototypeContent.Boss;
            var setup = PrototypeContent.DefaultSetup;
            var boss = new CombatSim(PrototypeContent.StarterBuild, setup, 1, sage);
            var lion = new CombatSim(PrototypeContent.StarterBuild, setup, 1, Combat.CombatTestUtil.Bare("columbia_lion"));
            Assert.That(lion.ArenaRadius, Is.EqualTo(GuardianRules.ArenaRadius));
            Assert.That(boss.ArenaRadius, Is.EqualTo(40f));
            Assert.That(boss.ArenaRadiusNow, Is.EqualTo(40f));
            Assert.That(boss.GuardianMaxHp, Is.EqualTo(lion.GuardianMaxHp * 1.5f).Within(1e-3f));
            Assert.That(boss.GuardianHp, Is.EqualTo(boss.GuardianMaxHp));
        }

        [Test]
        public void StarterGear_SavedUnderItsFirstIds_IsRenamedOnLoad()
        {
            var p = new PlayerProfile { StarterGearGranted = true };
            foreach (var id in new[] { "training_sword", "padded_tunic", "leather_boots" })
                p.Artifacts.Add(new OwnedArtifact { Id = id, Count = 1 });
            p.Equipped.AddRange(new[] { "training_sword", "leather_boots" });

            Assert.That(Progress.GrantStarterGear(p), Is.True, "the save changed and must be written back");
            Assert.That(p.Artifacts.Select(a => a.Id), Is.EquivalentTo(PrototypeContent.StarterItemIds.Append("hunters_dagger")));
            Assert.That(p.Equipped, Is.EqualTo(new[] { "hunters_dagger", "hunters_boots" }));
            Assert.That(Progress.Build(p).Strength, Is.EqualTo(PrototypeContent.StarterBuild.Strength + 5f));
            Assert.That(Progress.GrantStarterGear(p), Is.False);
        }

        [Test]
        public void SkillKeys_DefaultToAbilitiesOnQToF_AndArtifactSkillsFromOne()
        {
            var p = new PlayerProfile();
            Assert.That(Progress.SkillKeys(p), Is.EqualTo(new[]
                { "DoubleStrike", "Evade", "Lunge", "UltimateSlash", "LightningBolt", "FireBolt", null, null, null, null }));
            Assert.That(Progress.SkillsOff(p), Is.EqualTo(new[] { "FrostField", "Repel", "Meteor" }), "more skills than Q W E T F hold, and the second ultimate");

            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_pelt", Count = 1 });
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_blue_robe", Count = 1 });
            Assert.That(Progress.TryEquip(p, new[] { "columbia_blue_robe", "columbia_lions_pelt" }), Is.Null);
            Assert.That(Progress.SkillKeys(p)[6], Is.EqualTo("columbia_lions_pelt"), "the Pelt has a skill, on the 1 key; the Robe has none");
            Assert.That(Progress.SkillKeys(p).Count(k => k != null), Is.EqualTo(7));
        }

        [Test]
        public void SkillKeys_HerOwnSkillsGoOnQToF_AndHerItemsOnOneToFour_SoOneIsGivenUpForAnother()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_pelt", Count = 1 });
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_pelt" }), Is.Null);
            Assert.That(Progress.SkillButtonNames, Is.EqualTo(new[] { "Q", "W", "E", "R", "T", "F", "1", "2", "3", "4" }));

            // Neither kind goes on the other's buttons.
            Assert.That(Progress.SetSkillKey(p, "FrostField", 6), Does.Contain("Q W E R T F"));
            Assert.That(Progress.SetSkillKey(p, "columbia_lions_pelt", 0), Does.Contain("1, 2, 3 or 4"));
            Assert.That(Progress.SetSkillKey(p, "columbia_lions_pelt", 9), Is.Null);

            // Frost Field comes onto E: Lunge, which was there, comes off the buttons.
            Assert.That(Progress.SetSkillKey(p, "FrostField", 2), Is.Null);
            Assert.That(Progress.SkillKeys(p)[2], Is.EqualTo("FrostField"));
            Assert.That(Progress.SkillsOff(p), Is.EqualTo(new[] { "Lunge", "Repel", "Meteor" }));

            // A layout saved under the earlier rules (Frost Field on C, an ability on a number key) is mended.
            p.SkillKeys = new System.Collections.Generic.List<string> { "DoubleStrike", "Evade", "", "UltimateSlash", "LightningBolt", "FireBolt", "Lunge", "", "", "", "FrostField", "" };
            var keys = Progress.SkillKeys(p);
            Assert.That(keys.Length, Is.EqualTo(10));
            Assert.That(keys[2], Is.EqualTo("Lunge"), "it went back to a button of its own kind");
            Assert.That(keys[6], Is.EqualTo("columbia_lions_pelt"));
            Assert.That(Progress.SkillsOff(p), Is.EqualTo(new[] { "FrostField", "Repel", "Meteor" }));
        }

        [Test]
        public void SkillKeys_RTakesOnlyAnUltimate_AndAnUltimateGoesOnlyOnR()
        {
            var p = new PlayerProfile();
            Assert.That(Progress.IsUltimate("UltimateSlash"), Is.True);
            Assert.That(Progress.IsUltimate("Meteor"), Is.True);
            Assert.That(Progress.IsUltimate("FireBolt"), Is.False);
            Assert.That(Progress.IsUltimate("columbia_lions_pelt"), Is.False, "no artifact skill is an ultimate today");

            // Of her two ultimates the first is on R and the other waits off the buttons.
            Assert.That(Progress.SkillKeys(p)[Progress.UltimateButton], Is.EqualTo("UltimateSlash"));
            Assert.That(Progress.SkillsOff(p), Does.Contain("Meteor"));

            // Another skill cannot be dropped on R, and an ultimate cannot be put anywhere else.
            Assert.That(Progress.SetSkillKey(p, "FireBolt", Progress.UltimateButton), Is.Not.Null);
            Assert.That(Progress.SetSkillKey(p, "UltimateSlash", 0), Is.Not.Null);
            Assert.That(Progress.SetSkillKey(p, "Meteor", 9), Is.Not.Null);
            Assert.That(Progress.SkillKeys(p)[Progress.UltimateButton], Is.EqualTo("UltimateSlash"), "a refused move changes nothing");

            // Meteor onto R: Ultimate Slash comes off the buttons, and the choice is kept.
            Assert.That(Progress.SetSkillKey(p, "Meteor", Progress.UltimateButton), Is.Null);
            Assert.That(Progress.SkillKeys(p)[Progress.UltimateButton], Is.EqualTo("Meteor"));
            Assert.That(Progress.SkillsOff(p), Does.Contain("UltimateSlash"));
            Assert.That(Progress.SkillKeys(p).Count(k => k != null), Is.EqualTo(6), "five other abilities and one ultimate");

            // A layout saved before the rules, with another skill on R and the ultimate elsewhere: both are mended.
            p.SkillKeys = new System.Collections.Generic.List<string> { "UltimateSlash", "Evade", "Lunge", "DoubleStrike", "LightningBolt", "FireBolt", "ManaBolt" };
            var keys = Progress.SkillKeys(p);
            Assert.That(keys[Progress.UltimateButton], Is.EqualTo("UltimateSlash"));
            Assert.That(keys[0], Is.EqualTo("DoubleStrike"), "it found the free button");
            Assert.That(keys.Count(k => k == "DoubleStrike"), Is.EqualTo(1));
            Assert.That(keys.Count(k => k != null), Is.EqualTo(6));
        }

        [Test]
        public void PassiveSkill_IsNoneUntilChosen_AndIsKept()
        {
            var p = new PlayerProfile();
            Assert.That(Progress.Passive(p), Is.EqualTo(PassiveSkill.None));
            Assert.That(Progress.Passives, Is.EqualTo(new[] { PassiveSkill.Meditation, PassiveSkill.ManaVamp, PassiveSkill.Momentum }));
            Progress.SetPassive(p, PassiveSkill.ManaVamp);
            Assert.That(Progress.Passive(p), Is.EqualTo(PassiveSkill.ManaVamp));
            Assert.That(p.PassiveSkill, Is.EqualTo("ManaVamp"));
            Progress.SetPassive(p, PassiveSkill.None);
            Assert.That(Progress.Passive(p), Is.EqualTo(PassiveSkill.None));
        }

        [Test]
        public void StarterGear_AnAccountFromBeforeTheCharm_IsHandedItOnce_AndKeepsItsWeapons()
        {
            var p = new PlayerProfile { StarterGearGranted = true };
            foreach (var id in new[] { "hunters_dagger", "hunters_vest", "hunters_boots" }) p.Artifacts.Add(new OwnedArtifact { Id = id, Count = 1 });

            Assert.That(Progress.GrantStarterGear(p), Is.True);
            Assert.That(Progress.Owns(p, PrototypeContent.CharmId));
            Assert.That(Progress.Owns(p, "hunters_dagger"), "what it was handed earlier stays");
            Assert.That(Progress.Owns(p, "hunters_staff"), Is.False, "the staff is the staff training's gift");
            Assert.That(p.Artifacts.Count, Is.EqualTo(4));
            Assert.That(Progress.GrantStarterGear(p), Is.False, "once");

            var fresh = new PlayerProfile();
            Assert.That(Progress.GrantStarterGear(fresh), Is.True);
            Assert.That(fresh.Artifacts.Select(a => a.Id), Is.EqualTo(PrototypeContent.StarterItemIds));
        }

        [Test]
        public void SkillKeys_DraggingASkillOntoAButtonSwapsTheTwo_AndIsKept()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_pelt", Count = 1 });
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_pelt" }), Is.Null);

            Assert.That(Progress.SetSkillKey(p, "FireBolt", 0), Is.Null);              // Fire Bolt onto Q
            var keys = Progress.SkillKeys(p);
            Assert.That(keys[0], Is.EqualTo("FireBolt"));
            Assert.That(keys[5], Is.EqualTo("DoubleStrike"), "what was on Q went to where Fire Bolt was");

            Assert.That(Progress.SetSkillKey(p, "columbia_lions_pelt", 9), Is.Null);   // Beast Form onto the empty 4
            keys = Progress.SkillKeys(p);
            Assert.That((keys[6], keys[9]), Is.EqualTo(((string)null, "columbia_lions_pelt")));
            Assert.That(keys.Where(k => k != null), Is.Unique);
            Assert.That(keys.Count(k => k != null), Is.EqualTo(7), "no skill is lost");

            Assert.That(Progress.SetSkillKey(p, "Guard", 2), Does.Contain("do not have"));
            Assert.That(Progress.SetSkillKey(p, "Evade", 10), Does.Contain("No such"));
        }

        [Test]
        public void SkillKeys_AnArtifactTakenOffLeavesItsButtonEmpty_AndComesBackOnAFreeOne()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_pelt", Count = 1 });
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_pelt" }), Is.Null);
            Assert.That(Progress.SetSkillKey(p, "columbia_lions_pelt", 8), Is.Null);

            Assert.That(Progress.Unequip(p, "columbia_lions_pelt"), Is.Null);
            var keys = Progress.SkillKeys(p);
            Assert.That(keys[8], Is.Null);
            Assert.That(keys[0], Is.EqualTo("DoubleStrike"));

            Assert.That(Progress.ToggleEquip(p, "columbia_lions_pelt"), Is.Null);
            Assert.That(Progress.SkillKeys(p)[8], Is.EqualTo("columbia_lions_pelt"), "its saved button is still free");
        }

        [Test]
        public void CheckIn_UnlocksTheDungeon_AndARepeatAddsNoSecondQuest()
        {
            var p = new PlayerProfile();

            Assert.That(Progress.CheckIn(p, Lion, "simulated", Now), Is.EqualTo(CheckInResult.Unlocked));
            Assert.That(Progress.CheckIn(p, Lion, "simulated", Now.AddHours(1)), Is.EqualTo(CheckInResult.AlreadyUnlocked));

            Assert.That(p.UnlockedGuardians, Is.EqualTo(new[] { Lion }));
            Assert.That(p.Visits.Count, Is.EqualTo(2), "every visit is kept so a lost unlock can be traced");
            Assert.That(p.Visits[0].AtUtc, Does.StartWith("2026-11-20T15:00:00"));
        }

        [Test]
        public void CheckIn_AtAnUnknownLandmark_IsRejected()
        {
            Assert.Throws<ArgumentException>(() => Progress.CheckIn(new PlayerProfile(), "eiffel_tower", "simulated", Now));
        }

        [Test]
        public void Fights_NeedAnUnlockedDungeon()
        {
            var p = Unlocked(Bookstore);

            Assert.Throws<InvalidOperationException>(() => Progress.RecordLoss(p, Lion));
            Assert.Throws<InvalidOperationException>(() => Progress.RecordWin(p, Lion, new Random(1), Now));
        }

        [Test]
        public void Losses_CountUntilAWin_WhichGrantsAnArtifactFromThePool()
        {
            var p = Unlocked(Lion);
            Progress.RecordLoss(p, Lion);
            Progress.RecordLoss(p, Lion);
            Assert.That(Progress.FailedAttempts(p, Lion), Is.EqualTo(2));

            var artifact = Progress.RecordWin(p, Lion, new Random(1), Now);

            Assert.That(PrototypeContent.GuardianById(Lion).LootPool, Does.Contain(artifact.Id));
            Assert.That(Progress.Owns(p, artifact.Id), Is.True);
            Assert.That(Progress.FailedAttempts(p, Lion), Is.EqualTo(0));
            Assert.That(Progress.Record(p, Lion).Wins, Is.EqualTo(1));
        }

        [Test]
        public void FirstWin_AtTheBookstore_GivesTheRobe()
        {
            // Combat Spec 5.1: a first win gives Heirloom or better when the pool has one (the bookstore's is the Robe).
            for (var seed = 0; seed < 20; seed++)
                Assert.That(Progress.RecordWin(Unlocked(Bookstore), Bookstore, new Random(seed), Now).Id, Is.EqualTo("columbia_blue_robe"));
        }

        [Test]
        public void RepeatDrops_StackInsteadOfDuplicating()
        {
            var p = Unlocked(Bookstore);
            for (var i = 0; i < 30; i++)
            {
                var week = Now.AddDays(7 * i);
                Progress.CheckIn(p, Bookstore, "simulated", week);
                Progress.RecordWin(p, Bookstore, new Random(i), week);
            }

            Assert.That(p.Artifacts.Select(a => a.Id), Is.Unique);
            Assert.That(p.Artifacts.Sum(a => a.Count), Is.EqualTo(30));
        }

        [Test]
        public void AWin_ClosesTheDungeon_ForAWeek_ThenAVisitReopensIt()
        {
            var p = Unlocked(Lion);
            Progress.RecordLoss(p, Lion);
            Assert.That(Progress.State(p, Lion, Now), Is.EqualTo(DungeonState.Open), "a loss leaves it open");

            Progress.RecordWin(p, Lion, new Random(1), Now);
            Assert.That(Progress.State(p, Lion, Now.AddDays(6)), Is.EqualTo(DungeonState.Resting));
            Assert.Throws<InvalidOperationException>(() => Progress.RecordWin(p, Lion, new Random(2), Now.AddDays(1)), "no rematch");

            Assert.That(Progress.CheckIn(p, Lion, "gps", Now.AddDays(6.9)), Is.EqualTo(CheckInResult.TooSoon));
            Assert.That(Progress.State(p, Lion, Now.AddDays(6.9)), Is.EqualTo(DungeonState.Resting), "a visit too soon does not open it");

            Assert.That(Progress.State(p, Lion, Now.AddDays(7)), Is.EqualTo(DungeonState.Revisit), "the week alone does not reopen it");
            Assert.That(Progress.CheckIn(p, Lion, "gps", Now.AddDays(7)), Is.EqualTo(CheckInResult.Unlocked));
            Assert.That(Progress.State(p, Lion, Now.AddDays(7)), Is.EqualTo(DungeonState.Open));
            Assert.That(Progress.RecordWin(p, Lion, new Random(3), Now.AddDays(8)), Is.Not.Null);
            Assert.That(p.Visits.Count, Is.EqualTo(3), "every visit is kept, the early one too");
        }

        [Test]
        public void LastWin_SurvivesASaveAndLoad()
        {
            var p = Unlocked(Lion);
            Progress.RecordWin(p, Lion, new Random(1), Now);
            var copy = new PlayerProfile();
            copy.Guardians.Add(new GuardianRecord { GuardianId = Lion, Wins = 1, LastWinUtc = Progress.Record(p, Lion).LastWinUtc });

            Assert.That(Progress.LastWin(copy, Lion), Is.EqualTo(Now));
            Assert.That(Progress.State(copy, Lion, Now.AddDays(3)), Is.EqualTo(DungeonState.Resting));
        }

        [Test]
        public void Equip_OnlyOwnedArtifacts_OnePerSlot()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_fang", Count = 1 });
            p.Artifacts.Add(new OwnedArtifact { Id = "staff_of_alma_mater", Count = 1 });

            Assert.That(Progress.TryEquip(p, new[] { "columbia_blue_robe" }), Does.Contain("do not own"));
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_fang", "staff_of_alma_mater" }), Is.Not.Null, "both are right-hand");
            Assert.That(Progress.TryEquip(p, new[] { "columbia_lions_fang" }), Is.Null);
            Assert.That(Progress.Build(p).Artifacts.Single().Id, Is.EqualTo("columbia_lions_fang"));
        }

        [Test]
        public void ToggleEquip_ReplacesTheSameSlot_AndTakesOff()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_fang", Count = 1 });
            p.Artifacts.Add(new OwnedArtifact { Id = "staff_of_alma_mater", Count = 1 });
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_blue_robe", Count = 1 });

            Assert.That(Progress.ToggleEquip(p, "columbia_lions_fang"), Is.Null);
            Assert.That(Progress.ToggleEquip(p, "columbia_blue_robe"), Is.Null);
            Assert.That(Progress.ToggleEquip(p, "staff_of_alma_mater"), Is.Null);
            Assert.That(p.Equipped, Is.EqualTo(new[] { "columbia_blue_robe", "staff_of_alma_mater", "columbia_lions_fang" }),
                "the staff is her main weapon now; the Fang, a dagger, moves to her off hand");

            Assert.That(Progress.ToggleEquip(p, "columbia_blue_robe"), Is.Null);
            Assert.That(p.Equipped, Is.EqualTo(new[] { "staff_of_alma_mater", "columbia_lions_fang" }));
        }

        [Test]
        public void EquipAt_PutsItInTheDroppedSlot_ReplacingWhatWasThere_AndRefusesTheWrongSlot()
        {
            var p = new PlayerProfile();
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_lions_fang", Count = 1 });
            p.Artifacts.Add(new OwnedArtifact { Id = "staff_of_alma_mater", Count = 1 });
            p.Artifacts.Add(new OwnedArtifact { Id = "columbia_blue_robe", Count = 1 });

            Assert.That(Progress.EquipAt(p, "columbia_lions_fang", ArtifactSlot.RightHand), Is.Null);
            Assert.That(Progress.EquipAt(p, "columbia_blue_robe", ArtifactSlot.Armor), Is.Null);
            Assert.That(Progress.EquipAt(p, "staff_of_alma_mater", ArtifactSlot.RightHand), Is.Null);
            Assert.That(p.Equipped, Is.EquivalentTo(new[] { "staff_of_alma_mater", "columbia_blue_robe", "columbia_lions_fang" }));

            Assert.That(Progress.EquipAt(p, "columbia_lions_fang", ArtifactSlot.Boots), Does.Contain("right hand"));
            Assert.That(p.Equipped, Is.EquivalentTo(new[] { "staff_of_alma_mater", "columbia_blue_robe", "columbia_lions_fang" }), "a refused drop changes nothing");

            Assert.That(Progress.Unequip(p, "columbia_blue_robe"), Is.Null);
            Assert.That(p.Equipped, Is.EqualTo(new[] { "staff_of_alma_mater", "columbia_lions_fang" }));
        }

        [Test]
        public void EveryGuardian_HasAStoryCard()
        {
            foreach (var g in PrototypeContent.Guardians)
                Assert.That(g.StoryCard, Is.Not.Null.And.Not.Empty, g.Id);
        }

        [TestCase("ab", "Passw0rd!", "Username")]
        [TestCase("player one", "Passw0rd!", "Username")]
        [TestCase("player1", "short1!", "Password")]
        [TestCase("player1", "password1!", "uppercase")]
        [TestCase("player1", "Password1", "symbol")]
        public void AccountRules_RejectWeakCredentials(string username, string password, string expected)
        {
            Assert.That(AccountRules.Validate(username, password), Does.Contain(expected));
        }

        [Test]
        public void AccountRules_AcceptAValidPair()
        {
            Assert.That(AccountRules.Validate("lion_tamer", "Passw0rd!"), Is.Null);
        }
    }
}
