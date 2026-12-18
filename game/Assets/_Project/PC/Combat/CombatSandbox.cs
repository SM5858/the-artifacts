using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.Core.Guardian;
using TheArtifacts.PC.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = TheArtifacts.Core.Combat.PlayerInput;

namespace TheArtifacts.PC.Combat
{
    public enum TestBuild { Starter, Geared }

    /// <summary>
    /// Who picks the Guardian's setup: the scripted default (Combat Spec 4.4), the custom fields below, or the
    /// adaptive Guardian on the server (Configuration Document 2), which falls back to the default without it.
    /// </summary>
    public enum GuardianMode { Default, Custom, Adaptive }

    /// <summary>
    /// Graybox PC fight: drives a Core <see cref="CombatSim"/> at a fixed step, builds primitive visuals,
    /// follows the player with a lock-on camera, and draws a minimal HUD (tells, HP, cooldowns, outcome).
    /// Before each attempt the Guardian's setup comes from <see cref="GuardianMode"/>; in Adaptive mode the server is
    /// asked once, and the fight waits for it at most <see cref="GuardianClient.ClientTimeout"/>.
    /// </summary>
    public sealed class CombatSandbox : MonoBehaviour
    {
        [Header("Game")]
        [Tooltip("On: the game loop (sign in, quest list, equipment; the account's build and unlocks). " +
                 "Off: test fights with the build and Guardian below.")]
        [SerializeField] bool accountLoop = true;
        [Tooltip("On (with the game loop): home is a small walkable campus, with each " +
                 "Guardian at its landmark. Off: home is the quest list.")]
        [SerializeField] bool campusHub = true;
        [Tooltip("Off [DECIDED 2026-11-28, until the mobile check-in exists]: every dungeon is open without a visit. " +
                 "On: a dungeon opens only after a (simulated) visit to its landmark. The weekly rest after a win applies either way.")]
        [SerializeField] bool visitRequired = false;
        [Tooltip("Off [DECIDED 2026-11-28, for now]: a won dungeon stays open. On: it rests a week, then needs a new visit (GDD 6.6).")]
        [SerializeField] bool weeklyRest = false;

        [Header("Fight")]
        [SerializeField] TestBuild build = TestBuild.Starter;
        [SerializeField] int seed = 1;
        [Tooltip("alma_mater (Undead lich), columbia_lion (Beast), or book_keeper (Construct golem).")]
        [SerializeField] string guardianId = "columbia_lion";
        [Tooltip("Default: the scripted Guardian (Combat Spec 4.4). Custom: the setup below. Adaptive: ask the Guardian server " +
                 "(falls back to Default when it is not set up). M on the result screen cycles the mode.")]
        [SerializeField] GuardianMode guardianMode = GuardianMode.Adaptive;
        [SerializeField] string customTier = "T2";
        [SerializeField] string[] customSkills = { "cleave", "slam", "charge", "embers" };
        [SerializeField] string customStrategy = "aggressive";

        [Header("Art")]
        [Tooltip("CC0 materials from The Artifacts → Build Sandbox Materials. Empty: flat graybox colors.")]
        [SerializeField] SandboxArt art;

        [Header("Camera")]
        [SerializeField] float cameraDistance = 8f;
        [SerializeField] float cameraHeight = 5f;

        const float SimStep = 1f / 60f;
        const float TelegraphY = 0.02f;

        static readonly Color PlayerColor = new Color(0.25f, 0.55f, 0.95f);
        static readonly Color GuardianIdle = new Color(0.45f, 0.12f, 0.12f);
        static readonly Color GuardianTell = new Color(1f, 0.55f, 0.1f);
        static readonly Color GuardianRecovery = new Color(0.3f, 0.9f, 0.35f);
        static readonly Color GuardianHit = new Color(1.4f, 1.3f, 1.2f);  // a brief white flash when a hit lands
        static readonly Color GuardianFury = new Color(0.75f, 0.15f, 0.6f);
        static readonly Color EyeColor = new Color(0.35f, 1f, 0.9f);
        // The lich's material slots (concept: blue-grey gown, verdigris mantle, bone, gilded bronze).
        static readonly Color RobeTint = new Color(0.62f, 0.72f, 0.95f);
        static readonly Color HairTint = new Color(0.6f, 0.65f, 0.6f);
        static readonly Color BoneColor = new Color(0.78f, 0.74f, 0.64f);
        static readonly Color BronzeColor = new Color(0.72f, 0.56f, 0.3f);
        // The Book Keeper's slots (concept: cream marble, leather books, page edges, pale blue ribbons).
        static readonly Color MarbleColor = new Color(0.86f, 0.81f, 0.7f);
        static readonly Color LeatherColor = new Color(0.45f, 0.28f, 0.16f);
        static readonly Color PagesColor = new Color(0.92f, 0.86f, 0.72f);
        static readonly Color RibbonColor = new Color(0.62f, 0.76f, 0.8f);
        static readonly Color TelegraphStart = new Color(0.55f, 0.25f, 0.05f);
        static readonly Color TelegraphHit = new Color(1f, 0.1f, 0.05f);
        // Crowd-control skills (Frost Wave, Binding Glyph) telegraph in cold blue to violet, so a slow or root reads apart.
        static readonly Color ControlStart = new Color(0.15f, 0.3f, 0.6f);
        static readonly Color ControlHit = new Color(0.55f, 0.2f, 1f);

        CombatSim _sim;
        /// <summary>Test fights (account loop off) record into this throwaway profile, with every dungeon open.</summary>
        PlayerProfile _testProfile;
        PcFrontEnd _frontEnd;
        /// <summary>The walkable campus (home screen with the game loop), or null when the quest list is home.</summary>
        CampusHub _hub;
        /// <summary>The equipped artifacts the player wears on campus, to re-dress her when they change.</summary>
        string _hubWorn;
        /// <summary>Shown on the campus after a win: the artifact earned, and where to find it.</summary>
        string _rewardNotice;
        /// <summary>The quest list or another menu is open; no fight is running.</summary>
        bool _inMenu;
        /// <summary>The current attempt's setup and where it came from; null while the server is being asked.</summary>
        FightSetup _fight;
        /// <summary>Bumped on every restart so a late answer for an older attempt is ignored.</summary>
        int _attemptToken;
        bool _outcomeRecorded;
        /// <summary>The Guardian's opening line stays on screen until this time.</summary>
        float _announcementUntil;
        // Feedback added after the first external playtest (2026-11-28): the tester mashed Q not knowing about cooldowns,
        // never found when Ultimate Slash works, and rarely used T and F.
        readonly Dictionary<Ability, float> _cooldownTotal = new Dictionary<Ability, float>();
        readonly Dictionary<Ability, float> _rejectedAt = new Dictionary<Ability, float>();
        string _notice;
        float _noticeUntil, _shakeUntil, _shakeAmount, _shakeLength;

        static string SkillName(Ability a) => a switch
        {
            Ability.DoubleStrike => "Q Double Strike",
            Ability.Evade => "W Evade",
            Ability.Lunge => "E Lunge",
            Ability.UltimateSlash => "R Ultimate Slash",
            Ability.LightningBolt => "T Lightning",
            Ability.FireBolt => "F Fire Bolt",
            Ability.Meteor => "Meteor",
            Ability.FrostField => "Frost Field",
            Ability.Repel => "Repel",
            _ => a.ToString(),
        };

        void Shake(float amount, float seconds)
        {
            if (Time.time < _shakeUntil && _shakeAmount > amount) return;
            _shakeAmount = amount;
            _shakeLength = seconds;
            _shakeUntil = Time.time + seconds;
        }

        void Notice(string text)
        {
            _notice = text;
            _noticeUntil = Time.time + 1.8f;
        }

        /// <summary>Says why a skill key did nothing, so a new player learns about cooldowns, ranges, and Ultimate Slash's rule.</summary>
        void ExplainRejection(string id)
        {
            var parts = id.Split(':');
            if (parts.Length != 2 || !System.Enum.TryParse<Ability>(parts[0], out var ability)) return;
            _rejectedAt[ability] = Time.time;
            var name = SkillName(ability);
            switch (parts[1])
            {
                case "cooldown": Notice($"{name} is on cooldown: ready in {_sim.CooldownRemaining(ability):0.0} s"); break;
                case "busy": Notice("Wait: she is still striking"); break;
                case "opening": Notice("Ultimate Slash works only while the Guardian glows GREEN (right after its attack)"); break;
                case "range": Notice(ability == Ability.LightningBolt ? "T Lightning reaches 7 m around you: get closer" : $"{name}: too far from the Guardian"); break;
                case "mana": Notice($"{name}: not enough MP"); break;
                case "rooted": Notice("Rooted! W Evade breaks free"); break;
            }
        }
        const float AnnouncementSeconds = 4f;
        /// <summary>How long the line naming the agent's plan stays: longer, since it is to be read.</summary>
        const float PlanSeconds = 7f;
        string _planLine;
        float _accumulator;
        Ability _pendingAbility;
        SkillBarSlot _pendingArtifactSkill;
        bool _pendingAutoToggle;
        /// <summary>
        /// The skill on each of the ten skill buttons for this fight (Progress.SkillButtonNames; null for none): an
        /// ability's name or an artifact's id, as the player laid them out in the campus skill window (K).
        /// </summary>
        string[] _skillKeys = new string[Progress.SkillButtonNames.Count];
        /// <summary>Screen areas of the HUD (GUI coordinates); clicks there do not aim at the floor.</summary>
        readonly List<Rect> _hudRects = new List<Rect>();
        string _reward;
        Vec2? _moveTarget;
        bool _leftMoveHeld;
        /// <summary>
        /// Picked with left-click: a lore target (spells 5 and 6 go to it) or a weak point on the Guardian (every attack
        /// aims at it). Null is the Guardian's body.
        /// </summary>
        string _spellTarget;
        int _eventCursor;
        readonly List<string> _log = new List<string>();

        Camera _camera;
        Vector3 _cameraBack = Vector3.back;
        Transform _player, _guardian, _moveMarker;
        /// <summary>Damage numbers floating up from the Guardian [DECIDED 2026-11-28 by the student]: where, what, when, crit.</summary>
        readonly List<(Vector3 at, float amount, float born, bool crit, string id)> _numbers = new List<(Vector3, float, float, bool, string)>();
        const float NumberSeconds = 1.4f;
        /// <summary>Distance walked since the last footstep, metres; and the last position it was measured from.</summary>
        float _stepDistance;
        Vec2 _stepFrom;
        bool _equipmentWasOpen;
        /// <summary>The player's melee hits: a blade striking (the other damage is spells and traits).</summary>
        static readonly HashSet<string> BladeHits = new HashSet<string> { "auto", "double_strike", "lunge", "ultimate_slash", "overpower" };
        /// <summary>The plain arena floor; hidden when the fight is on campus (the campus ground is the floor).</summary>
        GameObject _arenaFloor;
        /// <summary>Alma Mater's ward (Combat Spec 4.9): a shimmering shell around her while it holds.</summary>
        Transform _ward;
        Material _wardMaterial;
        /// <summary>The Book Keeper's fire patches, by index.</summary>
        readonly List<(Transform circle, Material circleMat, Transform glow, Material glowMat)> _fireViews =
            new List<(Transform, Material, Transform, Material)>();
        Material _playerMaterial;
        /// <summary>The player flashes red until this time after taking damage.</summary>
        float _hurtUntil, _guardianHitUntil;
        int _doubleHits;
        /// <summary>Height above the floor of the Guardian's chest, metres (melee strikes rise to it).</summary>
        float _guardianChest = 2.4f, _guardianTop = 4f;
        int _ultimateHits;
        float _ultimateDamage;
        Material _guardianMaterial, _telegraphTemplate;
        /// <summary>The model's materials, one per slot kind; all of them glow with the tell.</summary>
        readonly List<Material> _guardianSlots = new List<Material>();
        readonly Dictionary<Telegraph, (GameObject go, Material mat)> _telegraphViews =
            new Dictionary<Telegraph, (GameObject, Material)>();
        readonly Dictionary<string, (GameObject go, Material mat)> _loreViews = new Dictionary<string, (GameObject, Material)>();
        Shader _lit;
        /// <summary>The weak point shown while exposed: the model's "Owl" child, or the capsule's sphere.</summary>
        Transform _weakPoint;
        Transform _nose, _owlSphere;
        GameObject _guardianModel;
        /// <summary>Procedural motion for the model; null for the capsule.</summary>
        GuardianMotion _motion;
        PlayerMotion _playerMotion;
        PlayerEffects _playerEffects;
        SpellEffects _spellEffects;
        /// <summary>The spell whose aim is held (F or T down); it is cast on release at the mouse.</summary>
        Ability _aiming;
        Vec2? _pendingAim;
        string _pendingSpellTarget;
        Material _playerModelMaterial;
        Transform _playerModel;
        readonly List<GameObject> _wornArtifacts = new List<GameObject>();
        Material _weakPointMaterial;
        /// <summary>Textured materials show state through emission or a tint instead of a flat color.</summary>
        bool _guardianTextured, _loreTextured;

        static readonly Color LoreIdle = new Color(0.45f, 0.3f, 0.15f);
        static readonly Color LoreTargeted = new Color(1f, 0.85f, 0.3f);
        static readonly Color LoreSpent = new Color(0.08f, 0.06f, 0.05f);

        PlayerProfile Profile => accountLoop ? GameSession.Profile : _testProfile;

        PlayerBuild CurrentBuild => _trainingRequested && _trainingProfile != null ? Progress.Build(_trainingProfile) : accountLoop ? Progress.Build(GameSession.Profile).With(Progress.Passive(GameSession.Profile))
            : build == TestBuild.Geared ? PrototypeContent.GearedBuild : PrototypeContent.StarterBuild;

        void Start()
        {
            _testProfile = new PlayerProfile();
            Progress.GrantStarterGear(_testProfile);
            foreach (var g in PrototypeContent.Guardians) Progress.CheckIn(_testProfile, g.Id, "sandbox", System.DateTime.UtcNow);
            _testProfile.UnlockedGuardians.Add(PrototypeContent.Boss.Id);  // the test profile may fight the boss at once
            _frontEnd = new PcFrontEnd(StartQuest, campusHub && accountLoop, accountLoop ? StartTraining : (System.Action)null);
            BuildWorld();
            if (campusHub && accountLoop)
            {
                try { _hub = new CampusHub(transform, _player, _playerMotion, Statue); }
                catch (System.Exception e)
                {
                    // The quest list still works without the hub: never lose the game loop to a campus error.
                    Debug.LogException(e);
                    _hub = null;
                    _frontEnd = new PcFrontEnd(StartQuest, startTraining: StartTraining);
                }
            }
            if (accountLoop) _inMenu = true;
            else Restart();
        }

        /// <summary>The player picked a quest in the list: fight that landmark's Guardian with the account's build.</summary>
        void StartQuest(string id)
        {
            _inMenu = false;
            _trainingRequested = false;
            // She has reached the Guardian she was being guided to.
            if (_frontEnd.Tracked == id) _frontEnd.Tracked = null;
            if (id != guardianId)
            {
                guardianId = id;
                ApplyGuardianLook();
            }
            // Fight where the quest began: the campus around the arena, in another dimension.
            _hub?.Battle(id, ArenaRadiusOf(id));
            if (_arenaFloor != null) _arenaFloor.SetActive(_hub == null);
            Restart();
        }

        /// <summary>What the last fight's end gave in experience, for the result panel; null when nothing.</summary>
        string _xpLine;

        // ---------------- Training [DECIDED 2026-12-03 by the student: a practice fight for a first-time player] ----------------

        /// <summary>The next fight to start is the training fight (and, once it has started, the one running).</summary>
        bool _trainingRequested;
        /// <summary>Which part of the training: its second, fought with the staff (ranged), or its first, with the blade.</summary>
        bool _trainingRanged;
        /// <summary>The lent gear and the skill buttons of the training fight; her own profile is not touched.</summary>
        PlayerProfile _trainingProfile;
        /// <summary>The training fight's lessons while it runs; null in every other fight.</summary>
        TrainingFight _training;
        /// <summary>Esc was pressed in the training: until this time a second press skips it.</summary>
        float _skipAskedUntil;
        /// <summary>The help page is open over the fight (H), which waits.</summary>
        bool _helpOpen;
        /// <summary>F1: the developer's lines on the fight (who set the Guardian up, the event log).</summary>
        bool _debugHud;
        /// <summary>The Guardian's model and place the training borrows: the Lion's.</summary>
        const string TrainingLook = "columbia_lion";

        /// <summary>
        /// The training fight (the welcome card, or the help page's button): the Lion's Echo, at the Lion's landmark.
        /// It asks no server, gives no reward and leaves no record.
        /// </summary>
        void StartTraining()
        {
            _trainingRequested = true;
            LendTrainingGear(false);
            _inMenu = false;
            if (guardianId != TrainingLook)
            {
                guardianId = TrainingLook;
                ApplyGuardianLook();
            }
            _hub?.Battle(TrainingLook, GuardianRules.ArenaRadius);
            if (_arenaFloor != null) _arenaFloor.SetActive(_hub == null);
            Debug.Log($"training_started user={GameSession.Account?.Username}");
            Restart();
        }

        /// <summary>
        /// What she fights a part of the training with, whatever she owns and wears: the weapon the ring lends her (the
        /// dagger, then the staff; both hers to keep if she finishes) and the Hunter's Charm, with the skills on their
        /// usual buttons and, for the staff, a caster's set. So each part uses no more skills than a real fight allows.
        /// </summary>
        void LendTrainingGear(bool ranged)
        {
            _trainingRanged = ranged;
            _trainingProfile = new PlayerProfile();
            foreach (var id in new[] { PrototypeContent.TrainingWeapon(ranged), PrototypeContent.CharmId })
            {
                _trainingProfile.Artifacts.Add(new OwnedArtifact { Id = id, Count = 1 });
                _trainingProfile.Equipped.Add(id);
            }
            if (ranged)
            {
                // The staff's training brings a caster's set: Meteor on R, and Frost Field in Lunge's place
                // [DECIDED 2026-12-07 by the student], so that it too uses no more buttons than a real fight.
                // and Repel in Double Strike's [2026-12-07].
                Progress.SetCasterSkills(_trainingProfile);
            }
        }

        /// <summary>The training is over (won, or skipped): it is not offered again, and she is back on the campus.</summary>
        /// <param name="wieldStaff">Finished: she chose to carry the staff, not the dagger.</param>
        void EndTraining(bool finished, bool wieldStaff = false)
        {
            Debug.Log($"training_ended user={GameSession.Account?.Username} finished={finished} lesson={_training?.Number}");
            _trainingRequested = false;
            _training = null;
            var gifts = new List<ArtifactDef>();
            if (accountLoop && GameSession.SignedIn)
            {
                var changed = Progress.FinishTutorial(GameSession.Profile);
                // The Hunter's Charm she was given in the training goes on, if she finished it and a slot is free.
                var profile = GameSession.Profile;
                if (finished && Progress.Owns(profile, PrototypeContent.CharmId) && !profile.Equipped.Contains(PrototypeContent.CharmId)
                    && Progress.TryEquip(profile, profile.Equipped.Append(PrototypeContent.CharmId)) == null) changed = true;
                // The gift for finishing: both weapons the ring lent are hers now, and the one she chose is in her hand.
                if (finished) gifts = Progress.GrantTrainingWeapons(profile, wieldStaff);
                if (changed || finished) _ = GameSession.SaveAsync();
            }
            BackToQuests();
            _trainingProfile = null;
            var carried = wieldStaff ? "staff" : "dagger";
            _hub?.Notify(!finished ? "Training skipped. Its weapons are the gift for finishing it: it stays on the help page (H)."
                : gifts.Count > 0 ? $"A gift from the ring: the {string.Join(" and the ", gifts.Select(g => g.Name))} {(gifts.Count > 1 ? "are" : "is")} yours to keep. You carry the {carried}; change it any time (I)."
                : $"Training complete. You carry the {carried}; change it any time (I).");
        }

        /// <summary>The arena's radius for this Guardian's fight (the boss's is wider).</summary>
        static float ArenaRadiusOf(string id)
        {
            var radius = PrototypeContent.GuardianById(id).ArenaRadius;
            return radius > 0f ? radius : GuardianRules.ArenaRadius;
        }

        void BackToQuests()
        {
            _attemptToken++;  // drop an answer still on its way for the attempt being left
            _inMenu = true;
            if (_hub != null)
            {
                if (_rewardNotice != null) _hub.Notify(_rewardNotice);
                _rewardNotice = null;
                _frontEnd.Close();
                _hub.Enter(guardianId);
                _hubWorn = null;  // dress her again for the campus
            }
            else _frontEnd.ShowQuests();
            // The boss was just beaten: the ending, then the game goes on.
            if (_ending) _frontEnd.ShowEnding();
            _ending = false;
        }
        bool _ending;

        /// <summary>
        /// Until the mobile check-in exists, every dungeon that waits for a visit is opened as if visited (source
        /// "auto_unlock", logged like a check-in); with the weekly rest off, a won dungeon reopens at once too.
        /// </summary>
        void OpenEveryDungeon()
        {
            if (!GameSession.SignedIn) return;
            // Profiles saved before 2026-12-06 can hold tens of thousands of these (one a frame, see below): keep one each.
            var visits = GameSession.Profile.Visits;
            if (visits.Count > 64)
            {
                var kept = new System.Collections.Generic.HashSet<string>();
                for (var i = visits.Count - 1; i >= 0; i--)
                    if (visits[i].Source == "auto_unlock" && !kept.Add(visits[i].GuardianId)) visits.RemoveAt(i);
            }
            var opened = false;
            foreach (var g in PrototypeContent.Guardians)
            {
                var state = Progress.State(GameSession.Profile, g.Id, System.DateTime.UtcNow);
                var waits = !visitRequired && (state == DungeonState.Locked || state == DungeonState.Revisit);
                var rests = !weeklyRest && state == DungeonState.Resting;
                if (g.Boss || (!waits && !rests)) continue;  // the boss opens by wins, not visits
                // A visit does not reopen a dungeon that rests (Progress.CheckIn: too soon), so with the rest off it is
                // reopened here; asking for a visit instead added one every frame and never opened it.
                if (rests) GameSession.Profile.UnlockedGuardians.Add(g.Id);
                else Progress.CheckIn(GameSession.Profile, g.Id, "auto_unlock", System.DateTime.UtcNow);
                Debug.Log($"check_in user={GameSession.Account.Username} guardian={g.Id} source={(rests ? "auto_reopen" : "auto_unlock")}");
                opened = true;
            }
            if (opened) _ = GameSession.SaveAsync();
        }

        /// <summary>A Guardian's model as a statue for its campus landmark, in its stone or bronze; null without art.</summary>
        GameObject Statue(string id)
        {
            var model = art != null ? art.ModelFor(id) : null;
            if (model == null) return null;
            var statue = Instantiate(model);
            var material = art.ForGuardian(id);
            foreach (var c in statue.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in statue.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "Owl") r.gameObject.SetActive(false);
                if (material != null) r.sharedMaterials = r.sharedMaterials.Select(_ => material).ToArray();
                if (r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            }
            ArmGuardian(statue.transform, id);
            // A statue stands as the Guardian does at rest (the Sage's model is a T-pose until he is posed). The pose
            // is made about the way the model faces: its own -Z.
            if (PrototypeContent.GuardianById(id).Boss)
            {
                var facing = new GameObject("Statue facing").transform;
                facing.SetPositionAndRotation(statue.transform.position, statue.transform.rotation * Quaternion.Euler(0f, 180f, 0f));
                new GuardianMotion(statue.transform, facing, id).PoseOnce();
                Destroy(facing.gameObject);
            }
            return statue;
        }

        /// <summary>How often, on the campus with an online account, the profile is loaded again for what the phone has done.</summary>
        const float RefreshEvery = 20f;
        float _nextRefresh;

        /// <summary>
        /// Loads the profile again and tells of each dungeon a check-in on the phone has opened since. A failure is
        /// only logged: the profile in hand is kept and the next turn tries again.
        /// </summary>
        async void RefreshProfile()
        {
            try
            {
                var before = GameSession.Profile;
                var visits = before.Visits.Count;
                if (!await GameSession.ReloadAsync() || _hub == null) return;
                var after = GameSession.Profile;
                foreach (var visit in after.Visits.Skip(visits))
                {
                    if (visit.Source != "gps" || before.UnlockedGuardians.Contains(visit.GuardianId) || !after.UnlockedGuardians.Contains(visit.GuardianId)) continue;
                    var g = PrototypeContent.GuardianById(visit.GuardianId);
                    Debug.Log($"check_in_received user={GameSession.Account.Username} guardian={visit.GuardianId} source={visit.Source} at={visit.AtUtc}");
                    if (g != null && _inMenu) _hub.Notify($"You checked in at the {g.Landmark}: {g.Name}'s dungeon is open.");
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"profile_refresh_failed: {e.Message}"); }
        }

        /// <summary>The campus: walk, visit a landmark (E), challenge its open dungeon (Enter), equipment (I), quest list (Tab).</summary>
        void UpdateHub(Keyboard kb)
        {
            // Opening the equipment page opens her bag.
            var equipment = _frontEnd.ShowingEquipment;
            if (equipment && !_equipmentWasOpen) GameAudio.Play(GameAudio.Sound.Bag);
            _equipmentWasOpen = equipment;
            // Dressed in what is equipped, at once, so the equipment page shows each change on her.
            if (GameSession.SignedIn)
            {
                var worn = string.Join(",", GameSession.Profile.Equipped);
                if (worn != _hubWorn)
                {
                    if (_hubWorn != null) GameAudio.Play(GameAudio.Sound.Equip);
                    _hubWorn = worn;
                    _playerMotion?.Reset();
                    try { WearArtifacts(Progress.Build(GameSession.Profile)); }
                    catch (System.Exception e) { Debug.LogException(e); }
                }
            }
            if (_frontEnd.Welcoming)
            {
                // A new account's welcome: Enter takes the training, Esc goes without.
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) _frontEnd.BeginTraining();
                else if (kb.escapeKey.wasPressedThisFrame) _frontEnd.SkipTraining();
                return;
            }
            if (_frontEnd.Open)
            {
                if (kb.escapeKey.wasPressedThisFrame && !_frontEnd.SigningIn) _frontEnd.Close();
                else if (kb.hKey.wasPressedThisFrame && !_frontEnd.SigningIn) _frontEnd.ToggleHelp();
                // S and K also close their own windows, or switch from another page (never while typing a sign-in).
                else if (kb.sKey.wasPressedThisFrame && !_frontEnd.SigningIn) _frontEnd.ToggleStats();
                else if (kb.kKey.wasPressedThisFrame && !_frontEnd.SigningIn) _frontEnd.ToggleSkills();
                else if (_frontEnd.ShowingEquipment) _hub.Showcase(Time.deltaTime);
                return;
            }
            if (!GameSession.SignedIn) return;
            _hub.Tracked = _frontEnd.Tracked;
            if (kb.mKey.wasPressedThisFrame) _hub.FullMap = !_hub.FullMap;
            else if (kb.escapeKey.wasPressedThisFrame) _hub.FullMap = false;
            // The hunting ground fights with her build as it is now, and her skill buttons as she set them.
            var fieldBuild = $"{string.Join(",", GameSession.Profile.Equipped)}|{Progress.Level(GameSession.Profile)}|{Progress.Passive(GameSession.Profile)}";
            if (fieldBuild != _fieldBuild)
            {
                _fieldBuild = fieldBuild;
                try { _hub.FieldBuild(Progress.Build(GameSession.Profile).With(Progress.Passive(GameSession.Profile))); }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            _hub.FieldSkillKeys = Progress.SkillKeys(GameSession.Profile);
            _hub.MonsterDown ??= FieldKill;
            _hub.Update(kb, Time.deltaTime);
            if (accountLoop && GameSession.Account.IsOnline && Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshEvery;
                RefreshProfile();
            }
            if (kb.iKey.wasPressedThisFrame)
            {
                _frontEnd.ShowEquipment();
                _hub.ClearNotice();
            }
            else if (kb.tabKey.wasPressedThisFrame) _frontEnd.ShowQuests();
            else if (kb.hKey.wasPressedThisFrame)
            {
                _frontEnd.ToggleHelp();
                _hub.ClearNotice();
            }
            else if (kb.sKey.wasPressedThisFrame)
            {
                _frontEnd.ToggleStats();
                _hub.ClearNotice();
            }
            else if (kb.kKey.wasPressedThisFrame)
            {
                _frontEnd.ToggleSkills();
                _hub.ClearNotice();
            }
            else if (_hub.Nearby != null)
            {
                var state = Progress.State(GameSession.Profile, _hub.Nearby, System.DateTime.UtcNow);
                if (state == DungeonState.Open && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    StartQuest(_hub.Nearby);
                else if ((state == DungeonState.Locked || state == DungeonState.Revisit) && kb.eKey.wasPressedThisFrame
                         && !PrototypeContent.GuardianById(_hub.Nearby).Boss)  // the boss is woken by wins, not a visit
                    _frontEnd.Visit(_hub.Nearby);
            }
        }

        async void Restart()
        {
            var token = ++_attemptToken;
            _fight = null;
            _announcementUntil = 0f;
            _outcomeRecorded = false;
            FightSetup fight;
            _helpOpen = false;
            _skipAskedUntil = 0f;
            _xpLine = null;
            if (_trainingRequested)
                fight = new FightSetup(PrototypeContent.TrainingSetup, SetupSource.Scripted, null, null, false, 0);
            else if (guardianMode == GuardianMode.Custom)
                fight = new FightSetup(new GuardianSetup(customTier, customSkills, customStrategy), SetupSource.Scripted, null, null, false, 0);
            else
                fight = await GameSession.Guardian.ConfigureAsync(new GuardianCall(guardianId, CurrentBuild.Artifacts.Select(a => a.Id),
                    Progress.FailedAttempts(Profile, guardianId), adaptive: guardianMode == GuardianMode.Adaptive,
                    skillIds: accountLoop ? Progress.SkillKeys(Profile) : null,
                    passiveSkill: accountLoop && Progress.Passive(Profile) != PassiveSkill.None ? Progress.Passive(Profile).ToString() : null));
            if (token != _attemptToken || this == null) return;  // restarted again, or the scene closed, while waiting

            _fight = fight;
            // The agent's own setup is named to the player (2026-12-14); a scripted or fallback Guardian says nothing.
            _planLine = fight.Source == SetupSource.Server && fight.FallbackReason == nameof(FallbackReason.None) ? PrototypeContent.PlanLine(fight.Setup) : null;
            if (fight.Announcement != null || _planLine != null) _announcementUntil = Time.time + (_planLine != null ? PlanSeconds : AnnouncementSeconds);

            foreach (var view in _telegraphViews.Values) Destroy(view.go);
            _telegraphViews.Clear();
            _log.Clear();
            _eventCursor = 0;
            _numbers.Clear();
            _accumulator = 0f;
            _pendingAbility = Ability.None;
            _pendingArtifactSkill = SkillBarSlot.None;
            _pendingAutoToggle = false;
            _reward = null;
            _rewardNotice = null;
            _moveTarget = null;
            _spellTarget = null;
            _training = _trainingRequested ? new TrainingFight(KeyOf, _trainingRanged) : null;
            _sim = new CombatSim(CurrentBuild, fight.Setup, seed, _training != null ? PrototypeContent.TrainingGuardian : PrototypeContent.GuardianById(guardianId))
            {
                Training = _training?.Rules,
            };
            _training?.Begin(_sim);
            // On campus the buildings inside the arena stand in the fight, whole again for each attempt (Combat Spec 4.12).
            if (_hub != null && _hub.InBattle)
            {
                _hub.ResetStructures();
                _sim.SetObstacles(_hub.BattleObstacles.Select(o => (new Vec2(o.min.x, o.min.y), new Vec2(o.max.x, o.max.y))));
            }
            foreach (var view in _fireViews)
            {
                Destroy(view.circle.gameObject);
                Destroy(view.glow.gameObject);
            }
            _fireViews.Clear();
            _stepFrom = _sim.PlayerPosition;
            _motion?.Reset();
            _playerMotion?.Reset();
            _playerEffects?.Reset();
            _spellEffects?.Reset();
            _aiming = Ability.None;
            // Worn artifacts are cosmetic: a failure there must never stop the fight or its HUD from starting.
            try { WearArtifacts(_sim.Build); }
            catch (System.Exception e) { Debug.LogException(e); }
            _skillKeys = FightSkillKeys();
            if (_training != null) Notice(_trainingRanged ? "The ring lends you a staff now: your skills have changed with it" : "The ring lends you a dagger: finish the training and it is yours, with a staff");
            BuildLoreViews();
            SyncViews();
        }

        // ---------------- Loop ----------------

        void Update()
        {
            var kb = Keyboard.current;
            if (_inMenu && (!visitRequired || !weeklyRest)) OpenEveryDungeon();
            if (kb != null && _inMenu && _hub != null) UpdateHub(kb);
            if (kb == null || _inMenu || _sim == null || _fight == null) return;

            if (kb.f1Key.wasPressedThisFrame) _debugHud = !_debugHud;
            if (_training != null && _training.BetweenParts)
            {
                // The Echo fell to the blade: after a moment the fight starts again with the staff, for the second part.
                _training.Update();
                SyncViews();
                CollectEvents();
                if (_training.PartDone)
                {
                    LendTrainingGear(true);
                    Restart();
                }
                return;
            }
            if (_training != null && _sim.Outcome != CombatOutcome.Ongoing)
            {
                // The training's end leaves no record and gives no reward.
                // She chooses which of the two weapons to carry (both are hers).
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) EndTraining(finished: true, wieldStaff: false);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) EndTraining(finished: true, wieldStaff: true);
                return;
            }
            if (_sim.Outcome != CombatOutcome.Ongoing)
            {
                if (!_outcomeRecorded)
                {
                    _outcomeRecorded = true;
                    RecordOutcome();
                }
                // A won dungeon closes for a week (GDD 6.6), so on the account a win goes back to the quest list.
                var closed = accountLoop && !Progress.IsUnlocked(Profile, guardianId);
                if (accountLoop && (closed && kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                {
                    BackToQuests();
                    return;
                }
                if (kb.rKey.wasPressedThisFrame) Restart();
                if (!closed && kb.mKey.wasPressedThisFrame)
                {
                    guardianMode = (GuardianMode)(((int)guardianMode + 1) % 3);
                    Restart();
                }
                if (!accountLoop && kb.bKey.wasPressedThisFrame)
                {
                    build = build == TestBuild.Starter ? TestBuild.Geared : TestBuild.Starter;
                    Restart();
                }
                return;
            }

            // The help page (H) lies over the fight, which waits for it to close.
            if (kb.hKey.wasPressedThisFrame || (_helpOpen && kb.escapeKey.wasPressedThisFrame))
            {
                _helpOpen = !_helpOpen;
                return;
            }
            if (_helpOpen) return;
            // Esc twice leaves the training.
            if (_training != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (Time.time < _skipAskedUntil)
                {
                    EndTraining(finished: false);
                    return;
                }
                _skipAskedUntil = Time.time + 3f;
                Notice("Press Esc again to skip the training");
            }

            // Ten skill buttons, Q W E R T F and 1 2 3 4, each casting the skill the player put on it (her
            // abilities and her artifacts' skills alike; Combat Spec 3.2); the auto-attack toggle stays on A. Fire Bolt
            // is aimed while its button is held (ReadSpellAim).
            var buttons = SkillButtons(kb);
            for (var i = 0; i < buttons.Length; i++)
            {
                var id = _skillKeys[i];
                if (id == null || IsAimed(id) || !buttons[i].wasPressedThisFrame) continue;
                if (System.Enum.TryParse<Ability>(id, out var ability))
                {
                    if (_pendingAbility == Ability.None) _pendingAbility = ability;
                }
                else if (_pendingArtifactSkill == SkillBarSlot.None)
                    _pendingArtifactSkill = Enumerable.Range(1, PlayerRules.SkillBarSize).Select(n => (SkillBarSlot)n)
                        .FirstOrDefault(slot => _sim.ArtifactAt(slot)?.Id == id);
            }
            ReadSpellAim(kb);
            if (kb.aKey.wasPressedThisFrame) _pendingAutoToggle = !_pendingAutoToggle;
            if (kb.escapeKey.wasPressedThisFrame) _spellTarget = null;

            ReadSpellTarget();
            ReadMoveTarget();
            _accumulator = Mathf.Min(_accumulator + Time.deltaTime, 0.25f);
            while (_accumulator >= SimStep && _sim.Outcome == CombatOutcome.Ongoing)
            {
                var spell = IsAimed(_pendingAbility.ToString());
                _sim.Step(SimStep, new PlayerInput(MoveInput(), _pendingAbility, _pendingArtifactSkill,
                    spell ? _pendingSpellTarget : _spellTarget, _pendingAutoToggle,
                    // A held item's shot (Holy Arrow) is aimed where the mouse is when its key is pressed.
                    spell ? _pendingAim : _pendingArtifactSkill != SkillBarSlot.None ? MouseFloor() : null));
                if (_spellTarget != null && _sim.IsLoreSpent(_spellTarget)) _spellTarget = null;
                if (_sim.IsDashing) _moveTarget = null;  // a dash-in attack replaces the walk
                _pendingAbility = Ability.None;
                _pendingArtifactSkill = SkillBarSlot.None;
                _pendingAutoToggle = false;
                _accumulator -= SimStep;
            }

            _training?.Update();
            SyncViews();
            CollectEvents();
        }

        /// <summary>The keys of the ten skill buttons, in Progress.SkillButtonNames' order.</summary>
        static UnityEngine.InputSystem.Controls.KeyControl[] SkillButtons(Keyboard kb) => new[]
        {
            kb.qKey, kb.wKey, kb.eKey, kb.rKey, kb.tKey, kb.fKey,
            kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key,
        };

        /// <summary>
        /// This fight's skill buttons: the account's layout (the campus skill window), or for the sandbox's test builds
        /// the default one (abilities on Q W E R T F, the build's artifact skills from 1).
        /// </summary>
        string[] FightSkillKeys()
        {
            if (_training != null && _trainingProfile != null) return Progress.SkillKeys(_trainingProfile);
            if (accountLoop && GameSession.Profile != null) return Progress.SkillKeys(GameSession.Profile);
            var keys = Progress.SkillKeys(_testProfile);
            foreach (var id in _sim.ArtifactSkillBar)
            {
                var free = System.Array.FindIndex(keys, 6, k => k == null);
                if (id != null && free >= 0) keys[free] = id;
            }
            return keys;
        }

        /// <summary>The button a skill is on ("Q", "3"), or "-" when it is on none.</summary>
        string KeyOf(string skillId)
        {
            var i = skillId != null ? System.Array.IndexOf(_skillKeys, skillId) : -1;
            return i < 0 ? "-" : Progress.SkillButtonNames[i];
        }

        string KeyOf(Ability ability) => KeyOf(ability.ToString());

        string _fieldBuild;

        /// <summary>A field monster fell (the hunting ground, CampusHub.Field): its experience goes to the account, which is saved.</summary>
        void FieldKill(FieldMonsterDef monster)
        {
            var profile = GameSession.Profile;
            if (profile == null || _hub == null) return;
            var before = Progress.Level(profile);
            GiveXp(profile, monster.Xp);
            _xpLine = null;
            var level = Progress.Level(profile);
            if (level > before)
            {
                // A level gained fills her health and mana where she stands.
                _fieldBuild = $"{string.Join(",", profile.Equipped)}|{level}|{Progress.Passive(profile)}";
                try { _hub.FieldBuild(Progress.Build(profile).With(Progress.Passive(profile)), refill: true); }
                catch (System.Exception e) { Debug.LogException(e); }
                _hub.Notify($"Level {level}!  Health, mana, Strength and Intelligence rise.");
                GameAudio.Play(GameAudio.Sound.Victory, 0.6f);
            }
            if (accountLoop) _ = GameSession.SaveAsync();
        }

        /// <summary>Adds a win's experience to the profile and words it for the result panel and the campus notice.</summary>
        void GiveXp(PlayerProfile profile, int amount)
        {
            var gained = Progress.GainXp(profile, amount);
            var level = Progress.Level(profile);
            _xpLine = gained > 0 ? $"+{amount} XP.  <b>Level {level}!</b>  Health, mana, Strength and Intelligence rise."
                : level >= Leveling.MaxLevel ? "Top level: no more experience to gain." : $"+{amount} XP";
            Debug.Log($"xp_gained user={GameSession.Account?.Username} amount={amount} xp={profile.Xp} level={level}");
        }

        /// <summary>
        /// A win rolls this landmark's reward onto the profile (Combat Spec 5.1; the first win on a Guardian is the
        /// better roll); a loss counts toward easing. The account's profile is then saved.
        /// </summary>
        void RecordOutcome()
        {
            var profile = Profile;
            if (_sim.Outcome == CombatOutcome.Win)
            {
                GiveXp(profile, PrototypeContent.XpFor(PrototypeContent.GuardianById(guardianId)));
                var now = System.DateTime.UtcNow;
                var artifact = Progress.RecordWin(profile, guardianId, new System.Random(seed + Progress.Record(profile, guardianId).Wins), now);
                var boss = PrototypeContent.GuardianById(guardianId).Boss;
                _reward = $"{artifact.Name} ({artifact.Rarity})  -  {artifact.Description}";
                _rewardNotice = $"You've earned an artifact: {artifact.Name}! Check your equipment (I).";
                // The boss's defeat is the ending (shown on leaving the fight); he stays open.
                if (boss) _ending = accountLoop;
                else
                {
                    if (accountLoop && Progress.IsUnlocked(profile, PrototypeContent.Boss.Id) && Progress.Record(profile, PrototypeContent.Boss.Id).Wins == 0)
                        _rewardNotice += $"  The ring stirs: {PrototypeContent.Boss.Name} waits at the {PrototypeContent.Boss.Landmark}.";
                }
                // With the weekly rest off, the won dungeon reopens at once (saved below with the win).
                if (!boss && accountLoop && !weeklyRest) Progress.CheckIn(profile, guardianId, "auto_unlock", now);
                // The test profile stands in for a visit a week on, so the sandbox can keep fighting the same Guardian.
                if (!boss && !accountLoop) Progress.CheckIn(profile, guardianId, "sandbox", now + Progress.RevisitAfter);
            }
            else Progress.RecordLoss(profile, guardianId);
            if (accountLoop) _ = GameSession.SaveAsync();
        }

        /// <summary>
        /// Control + left button counts as a right-click, as on a Mac trackpad without two-finger click
        /// (macOS turns Control-click into a right-click, but the Input System reports the raw left button).
        /// </summary>
        static bool ControlHeld => Keyboard.current != null && Keyboard.current.ctrlKey.isPressed;

        /// <summary>
        /// Right-click (or hold) sets the move target on the arena floor; Control-click does the same; so does holding the
        /// left button on the floor (a mouse or a trackpad without a right-click), unless that click picked a spell target
        /// or landed on the HUD. The arrow keys move directly instead (see <see cref="MoveInput"/>).
        /// </summary>
        void ReadMoveTarget()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (!mouse.leftButton.isPressed) _leftMoveHeld = false;
            if (!mouse.rightButton.isPressed && !(ControlHeld && mouse.leftButton.isPressed) && !_leftMoveHeld) return;

            var ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var enter))
            {
                var hit = ray.GetPoint(enter);
                _moveTarget = new Vec2(hit.x, hit.z);
            }
        }

        /// <summary>The spells aimed with the mouse: Fire Bolt (a line), Meteor and Frost Field (a spot).</summary>
        static readonly Ability[] Aimed = { Ability.FireBolt, Ability.Meteor, Ability.FrostField };
        static bool IsAimed(string skillId) => Aimed.Any(a => a.ToString() == skillId);

        /// <summary>
        /// Fire Bolt and Meteor are aimed with the mouse: hold the spell's button to see the fireball's line or the
        /// meteor's circle, release to cast at the point under the cursor. A cursor on a bookshelf aims at that shelf;
        /// on the Guardian while its weak point is out, at the weak point. (Lightning Bolt bursts around her and needs no aim.)
        /// </summary>
        void ReadSpellAim(Keyboard kb)
        {
            UnityEngine.InputSystem.Controls.KeyControl KeyFor(Ability a)
            {
                var at = System.Array.IndexOf(_skillKeys, a.ToString());
                return at >= 0 ? SkillButtons(kb)[at] : null;
            }
            if (_aiming == Ability.None)
            {
                foreach (var a in Aimed)
                    if (KeyFor(a) is { } pressed && pressed.wasPressedThisFrame) { _aiming = a; break; }
                return;
            }
            var key = KeyFor(_aiming);
            if ((key != null && key.isPressed) || _pendingAbility != Ability.None) return;

            _pendingAbility = _aiming;
            _aiming = Ability.None;
            _pendingAim = MouseFloor();
            _pendingSpellTarget = null;
            if (_pendingAim is not Vec2 point || _pendingAbility != Ability.FireBolt) return;  // a meteor falls, and the ground freezes, where it is aimed
            var shelf = _sim.Guardian.LoreTargets
                .Where(t => !_sim.IsLoreSpent(t.Id) && Vec2.Distance(t.Position, point) <= 2f)
                .OrderBy(t => Vec2.Distance(t.Position, point))
                .FirstOrDefault();
            var weakPoint = _sim.Guardian.WeakPoints.FirstOrDefault(wp => _sim.IsWeakPointExposed(wp.Id));
            if (shelf != null) _pendingSpellTarget = shelf.Id;
            else if (weakPoint != null && Vec2.Distance(_sim.GuardianPosition, point) <= _sim.Guardian.BodyRadius + 1f)
                _pendingSpellTarget = weakPoint.Id;
        }

        /// <summary>The floor point under the mouse, or null.</summary>
        Vec2? MouseFloor()
        {
            var mouse = Mouse.current;
            if (mouse == null || _camera == null) return null;
            var ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var enter)) return null;
            var hit = ray.GetPoint(enter);
            return new Vec2(hit.x, hit.z);
        }

        /// <summary>Left-click on a lore target (a bookshelf) to aim spells at it; left-click elsewhere aims at the Guardian.</summary>
        void ReadSpellTarget()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || ControlHeld) return;
            var screen = mouse.position.ReadValue();
            var gui = new Vector2(screen.x, Screen.height - screen.y) / _guiScale;
            if (_hudRects.Any(r => r.Contains(gui))) return;  // a click on the HUD, not the floor
            _leftMoveHeld = true;  // a floor click moves too, unless it picks a target below

            var ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out var enter)) return;
            var hit = ray.GetPoint(enter);
            var point = new Vec2(hit.x, hit.z);
            // Clicking the Guardian while its weak point is out aims at the weak point; it stays aimed until Esc.
            var weakPoint = _sim.Guardian.WeakPoints.FirstOrDefault(wp => _sim.IsWeakPointExposed(wp.Id));
            if (weakPoint != null && Vec2.Distance(_sim.GuardianPosition, point) <= 2.5f)
            {
                _spellTarget = weakPoint.Id;
                _leftMoveHeld = false;
                return;
            }
            _spellTarget = _sim.Guardian.LoreTargets
                .Where(t => !_sim.IsLoreSpent(t.Id) && Vec2.Distance(t.Position, point) <= 2f)
                .OrderBy(t => Vec2.Distance(t.Position, point))
                .Select(t => t.Id)
                .FirstOrDefault();
            if (_spellTarget != null) _leftMoveHeld = false;
        }

        /// <summary>
        /// The arrow keys, relative to the camera (up runs away from the camera), override the click target while held;
        /// otherwise the walk toward the clicked point.
        /// </summary>
        Vec2 MoveInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                float x = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                float y = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
                if (x != 0f || y != 0f)
                {
                    _moveTarget = null;
                    var forward = _camera.transform.forward;
                    forward.y = 0f;
                    forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
                    var right = new Vector3(forward.z, 0f, -forward.x);
                    var dir = forward * y + right * x;
                    return new Vec2(dir.x, dir.z).Normalized();
                }
            }
            return MoveTowardTarget();
        }

        /// <summary>Unit direction to the target, shortened on the last step so the player stops on it.</summary>
        Vec2 MoveTowardTarget()
        {
            if (_moveTarget is not Vec2 target) return Vec2.Zero;
            var delta = target - _sim.PlayerPosition;
            var step = PlayerRules.RunSpeed * SimStep;
            if (delta.Length <= step)
            {
                _moveTarget = null;
                return delta * (1f / step);
            }
            return delta.Normalized();
        }

        void LateUpdate()
        {
            if (_camera != null && _inMenu && _hub != null)
            {
                _hub.LateUpdate(_camera, GameSession.Profile, Time.deltaTime, _frontEnd.ShowingEquipment);
                return;
            }
            // While the Guardian is being configured she is still on campus: leave the camera there.
            if (_camera == null || _sim == null || _fight == null) return;
            // Animation and effects are presentation: an error in them must not stop the camera following her below.
            try
            {
                if (!_inMenu) _motion?.Update(_sim, Time.deltaTime);
                if (_playerMotion != null)
                {
                    _playerMotion.ReachHeight = _guardianChest;
                    _playerMotion.GuardianTop = _guardianTop;
                }
                if (_playerEffects != null) _playerEffects.Ultimate = _sim.IsUltimateActive;
                _hub?.BattleTick(_sim.ArenaRadiusNow);
                if (!_inMenu) Footsteps();
                if (_playerMotion != null) _playerMotion.Empowered = !_inMenu && _sim != null && _sim.StatBuffRemaining > 0f;
                if (!_inMenu) _playerMotion?.Update(_sim, Time.deltaTime);
                if (!_inMenu && _playerMotion != null) _playerEffects?.Update(_playerMotion);
                if (!_inMenu)
                {
                    if (_spellEffects == null)
                    {
                        _spellEffects = new SpellEffects(transform, _camera);
                        if (art != null) _spellEffects.Vfx = art.SkillVfx;
                    }
                    var mouse = MouseFloor();
                    _spellEffects.Update(_sim, _aiming, mouse.HasValue ? new Vector2(mouse.Value.X, mouse.Value.Y) : (Vector2?)null);
                }
            }
            catch (System.Exception e) { Debug.LogException(e); }

            var away = _player.position - _guardian.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.25f) _cameraBack = Vector3.Slerp(_cameraBack, away.normalized, 1f - Mathf.Exp(-6f * Time.deltaTime));

            var target = _player.position + _cameraBack * cameraDistance + Vector3.up * cameraHeight;
            // Arriving from the campus, 3 km away: cut to the arena instead of flying there.
            if ((_camera.transform.position - target).sqrMagnitude > 400f * 400f) _camera.transform.position = target;
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
            var lookAt = Vector3.Lerp(_player.position, _guardian.position, 0.5f) + Vector3.up;
            _camera.transform.rotation = Quaternion.LookRotation(lookAt - _camera.transform.position);
            // A wall between the camera and either of them turns see-through [DECIDED 2026-12-07 by the student].
            _hub?.SeeThroughWalls(_camera, _sim.ArenaRadiusNow, _player.position + Vector3.up, _guardian.position + Vector3.up * _guardianChest);
            if (Time.time < _shakeUntil)
            {
                var left = (_shakeUntil - Time.time) / Mathf.Max(0.01f, _shakeLength);
                _camera.transform.position += Random.insideUnitSphere * (_shakeAmount * left);
            }
        }

        // ---------------- Visuals ----------------

        void BuildWorld()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                _camera = new GameObject("Main Camera").AddComponent<Camera>();
                _camera.tag = "MainCamera";
            }
            // The sun, the sky and post-processing: presentation only, so a failure there must not stop the game.
            try { GameLook.Apply(_camera); }
            catch (System.Exception e) { Debug.LogException(e); }

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            _lit = lit;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");

            // A flat disc with planar UVs (0–1 across the arena), so a floor material tiles evenly.
            var floor = new GameObject("Arena");
            _arenaFloor = floor;
            floor.transform.SetParent(transform, false);
            floor.AddComponent<MeshFilter>().sharedMesh = Disc(GuardianRules.ArenaRadius, 96);
            floor.AddComponent<MeshRenderer>().sharedMaterial =
                art != null && art.Arena != null ? art.Arena : Lit(lit, new Color(0.35f, 0.35f, 0.38f));

            _playerMaterial = Lit(lit, PlayerColor);
            _player = Primitive(PrimitiveType.Capsule, "Player", _playerMaterial);
            AttachPlayerModel();
            // A textured Guardian (stone or bronze) shows its phase by glowing instead of changing color.
            _guardian = Primitive(PrimitiveType.Capsule, "Guardian", null);
            _guardian.localScale = Vector3.one * 2f;

            // A nose so the capsule's facing is readable.
            _nose = Primitive(PrimitiveType.Cube, "Facing", Lit(lit, Color.black));
            _nose.SetParent(_guardian, false);
            _nose.localPosition = new Vector3(0f, 0.3f, 0.5f);
            _nose.localScale = new Vector3(0.3f, 0.2f, 0.4f);

            // Alma Mater's owl on the capsule: a small sphere, shown only while it is out. A model brings its own.
            _weakPointMaterial = Lit(lit, LoreIdle);
            _owlSphere = Primitive(PrimitiveType.Sphere, "Owl", _weakPointMaterial);
            _owlSphere.SetParent(_guardian, false);
            _owlSphere.localPosition = new Vector3(0.35f, 0.1f, -0.45f);
            _owlSphere.localScale = Vector3.one * 0.3f;
            ApplyGuardianLook();

            _moveMarker = Primitive(PrimitiveType.Cylinder, "Move Target", Lit(lit, PlayerColor));
            _moveMarker.localScale = new Vector3(0.5f, 0.01f, 0.5f);

            // Guardian areas as glowing magic circles, alpha-blended so they read on any floor.
            _telegraphTemplate = PlayerEffects.Additive(TelegraphMeshes.MagicCircle());
            _telegraphTemplate.SetFloat("_Blend", 0f);
            _telegraphTemplate.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }

        /// <summary>
        /// The Guardian's look for <see cref="guardianId"/>: its blockout model if one is built, otherwise the capsule,
        /// in stone or bronze when the CC0 art is built.
        /// </summary>
        void ApplyGuardianLook()
        {
            var guardianArt = art != null ? art.ForGuardian(guardianId) : null;
            _guardianTextured = guardianArt != null;
            _guardianMaterial = _guardianTextured ? new Material(guardianArt) : Lit(_lit, GuardianIdle);
            if (_guardianTextured) _guardianMaterial.EnableKeyword("_EMISSION");
            _guardian.GetComponent<Renderer>().sharedMaterial = _guardianMaterial;

            if (_guardianModel != null) Destroy(_guardianModel);
            _motion?.UseClips(null, null);  // frees its clip graph
            _motion = null;
            var model = art != null ? art.ModelFor(guardianId) : null;
            _guardianModel = model != null ? Instantiate(model, _guardian, false) : null;
            _guardian.GetComponent<Renderer>().enabled = _guardianModel == null;
            _nose.gameObject.SetActive(_guardianModel == null);
            _owlSphere.gameObject.SetActive(false);
            _weakPoint = _owlSphere;
            _guardianChest = 2.4f;  // the 4 m capsule
            _guardianTop = 4f;
            if (_guardianModel == null) return;

            // The capsule is scaled ×2 around its centre; undo that so the model stands at its own size on the floor.
            _guardianModel.transform.localScale = Vector3.one * ModelScale(guardianId) / _guardian.localScale.y;
            _guardianModel.transform.localPosition = new Vector3(0f, -1f, 0f);
            // The FBX models face -Z in Unity (Blender's -Y front comes through backwards); the Guardian faces +Z.
            _guardianModel.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            // Skinned models bend away from their rest bounds (a lunge, a raised sceptre): never cull them early.
            foreach (var skin in _guardianModel.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
            _guardianSlots.Clear();
            var bySlot = new Dictionary<string, Material>();
            foreach (var r in _guardianModel.GetComponentsInChildren<Renderer>(true))
            {
                var isOwl = r.name == "Owl";
                var special = isOwl ? _weakPointMaterial : r.name == "Eyes" ? EyeGlow() : null;
                // Each slot is coloured by its Blender material's name (Robe, Mantle, Bone, Metal, Hair); others
                // take the Guardian material as it is.
                r.sharedMaterials = r.sharedMaterials
                    .Select(m => special ?? SlotMaterial(m != null ? m.name : "", bySlot))
                    .ToArray();
                if (isOwl) _weakPoint = r.transform;
            }
            if (_weakPoint != _owlSphere) _weakPoint.gameObject.SetActive(false);
            ArmGuardian(_guardianModel.transform, guardianId);
            // The sandbox's own floor (no campus) is as wide as this Guardian's arena.
            if (_arenaFloor != null) _arenaFloor.transform.localScale = Vector3.one * (ArenaRadiusOf(guardianId) / GuardianRules.ArenaRadius);
            _motion = new GuardianMotion(_guardianModel.transform, _guardian, guardianId);
            // Bought humanoid clips, when the art has a set for this Guardian and its clips are in the project.
            var clips = art != null ? art.ClipsFor(guardianId) : null;
            if (clips != null && clips.Usable)
            {
                string problem;
                if (clips.SourceRig != null)
                {
                    // Another animal's clips (the lion): its rig stands hidden where the Guardian does, facing the
                    // same way, and the pose it is given is carried onto the Guardian's own skeleton.
                    var rig = Instantiate(clips.SourceRig, _guardian, false);
                    rig.name = "Clip source rig";
                    rig.transform.localPosition = new Vector3(0f, -1f, 0f);
                    rig.transform.localRotation = Quaternion.identity;
                    foreach (var r in rig.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    foreach (var c in rig.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    var retarget = new QuadrupedRetarget(rig.transform, _guardianModel.transform, _guardian, QuadrupedRetarget.WolfToLion, -1f);
                    problem = "the rig's bones are not the ones expected";
                    var player = retarget.Valid ? PlayerClipPlayer.CreateGeneric(rig, clips.Idle, clips.Move, out problem) : null;
                    if (player != null) _motion.UseClips(player, clips, rig, retarget);
                    else { Destroy(rig); Debug.LogWarning($"Guardian clips not used for {guardianId}: {problem}"); }
                }
                else
                {
                    var player = PlayerClipPlayer.Create(_guardianModel, clips.Idle, clips.Move, out problem);
                    if (player != null) _motion.UseClips(player, clips);
                    else Debug.LogWarning($"Guardian clips not used for {guardianId}: {problem}");
                }
            }

            // Chest height: about 65% of the model's standing height, where the player's melee strikes reach.
            var top = float.MinValue;
            foreach (var r in _guardianModel.GetComponentsInChildren<Renderer>(true))
                if (r.name != "Owl") top = Mathf.Max(top, r.bounds.max.y);
            if (top > 0f) _guardianChest = Mathf.Clamp(top * 0.65f, 1.2f, 4.5f);
            if (top > 0f) _guardianTop = top;
        }

        /// <summary>
        /// Swaps the player capsule for the rigged hunter model when the art asset has one: the capsule (2 m, centred
        /// at 1 m) stays as the transform that moves and turns, its renderer hidden.
        /// </summary>
        void AttachPlayerModel()
        {
            if (art == null || art.PlayerModel == null) return;
            var model = Instantiate(art.PlayerModel, _player, false);
            model.transform.localPosition = new Vector3(0f, -1f, 0f);
            // The FBX faces -Z in Unity like the Guardians' models; the player faces +Z.
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
            // Her own copy of the material, so a hit can tint it red like the capsule.
            if (art.Player != null)
            {
                _playerModelMaterial = new Material(art.Player);
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = r.sharedMaterials.Select(_ => _playerModelMaterial).ToArray();
            }
            _player.GetComponent<Renderer>().enabled = false;
            _playerModel = model.transform;
            _playerMotion = new PlayerMotion(model.transform, _player);
            // With a set of humanoid clips (SandboxArt.PlayerClips) her limbs are moved by them instead of by code. Any
            // trouble setting that up leaves her as she was.
            if (art.PlayerClips != null && art.PlayerClips.Usable)
            {
                try
                {
                    var clips = PlayerClipPlayer.Create(model, art.PlayerClips.Idle, art.PlayerClips.Run, out var problem);
                    if (clips != null) _playerMotion.UseClips(clips, art.PlayerClips);
                    else Debug.LogWarning($"player_clips_not_used: {problem}");
                }
                catch (System.Exception e) { Debug.LogException(e); }
            }
            _playerEffects = new PlayerEffects(model.transform);
        }

        /// <summary>
        /// Puts the build's artifacts that have a model on the player: each FBX's root is its pose in the model's rest
        /// space (tools/blender/prepare_artifact.py), so it is placed under the model while she is at rest, then moved
        /// to its slot's bone keeping that pose. Clothing (the vest, the boots; tools/blender/prepare_clothing.py) is
        /// instead skinned to her own skeleton: its bones carry her bones' names, so its mesh is bound to hers and
        /// bends with her. Call right after PlayerMotion.Reset, which puts her at rest.
        /// </summary>
        void WearArtifacts(PlayerBuild build)
        {
            // Her own bones by name. What she wore until now still hangs under her until the end of this frame (Destroy is
            // deferred), so its bones are left out: counted as hers, a cape's bones made the next cape look like clothing
            // skinned to her, which bound it to bones about to be destroyed.
            var ownBones = new Dictionary<string, Transform>();
            if (_playerModel != null)
                foreach (var t in _playerModel.GetComponentsInChildren<Transform>(true))
                    if (!ownBones.ContainsKey(t.name) && !_wornArtifacts.Any(w => w != null && t.IsChildOf(w.transform))) ownBones[t.name] = t;
            foreach (var worn in _wornArtifacts) Destroy(worn);
            _wornArtifacts.Clear();
            _playerMotion?.Unwear();
            if (art == null || _playerModel == null) return;
            var gripping = false;
            foreach (var artifact in build.Artifacts)
            {
                var model = art.ArtifactFor(artifact.Id);
                if (model.Model == null) continue;
                var skins = model.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var clothing = skins.Length > 0 && skins.All(s => s.bones.Length > 0 && s.bones.All(b => b != null && ownBones.ContainsKey(b.name)));
                var slot = build.SlotOf(artifact);  // her off-hand weapon is in her left hand
                var bone = BoneFor(slot);
                var socket = bone != null && ownBones.TryGetValue(bone, out var found) ? found : null;
                if (!clothing && socket == null) continue;
                var worn = Instantiate(model.Model, _playerModel, false);
                if (clothing)
                {
                    foreach (var skin in worn.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        skin.bones = skin.bones.Select(b => ownBones[b.name]).ToArray();
                        if (skin.rootBone != null && ownBones.TryGetValue(skin.rootBone.name, out var root)) skin.rootBone = root;
                    }
                    // Its own copy of the skeleton now moves nothing.
                    foreach (Transform child in worn.transform)
                        if (child.GetComponentInChildren<SkinnedMeshRenderer>(true) == null) Destroy(child.gameObject);
                }
                else
                {
                    // A weapon's FBX is posed in her right hand. Worn in the left, it is mirrored across her body: the
                    // same offset from the left hand as it had from the right, turned and flipped to match.
                    if (slot == ArtifactSlot.LeftHand && artifact.Slot == ArtifactSlot.RightHand
                        && ownBones.TryGetValue("Hand_R", out var rightHand) && ownBones.TryGetValue("Hand_L", out var leftHand))
                    {
                        var t = worn.transform;
                        var offset = t.localPosition - _playerModel.InverseTransformPoint(rightHand.position);
                        t.localPosition = _playerModel.InverseTransformPoint(leftHand.position) + new Vector3(-offset.x, offset.y, offset.z);
                        var q = t.localRotation;
                        t.localRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
                        t.localScale = new Vector3(-t.localScale.x, t.localScale.y, t.localScale.z);
                    }
                    worn.transform.SetParent(socket, true);
                }
                foreach (var skin in worn.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
                if (model.Material != null)
                    foreach (var r in worn.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterials = r.sharedMaterials.Select(_ => model.Material).ToArray();
                _wornArtifacts.Add(worn);
                gripping |= slot == ArtifactSlot.RightHand;
                _playerMotion.Wear(worn.transform);
            }
            _playerMotion.Gripping = gripping;
            // A staff is carried and cast with differently from a blade (PlayerMotion).
            _playerMotion.Ranged = build.IsRanged;
            _playerMotion.HoldStaff(null, Vector3.zero);
            AttachBladeTip();
            if (build.IsRanged) GlowOnStaff();
        }

        /// <summary>
        /// One Ultimate Slash blow: a gold flash where she blinked in, a gold slash mark across the Guardian at a fresh angle,
        /// and on the twelfth blow a great burst.
        /// </summary>
        void UltimateBlow(float amount)
        {
            _ultimateHits++;
            _ultimateDamage += amount;
            if (_sim == null) return;
            var guardian = TelegraphMeshes.ToWorld(_sim.GuardianPosition, 0f);
            var player = TelegraphMeshes.ToWorld(_sim.PlayerPosition, 0f);
            var toward = player - guardian;
            toward.y = 0f;
            var radius = _sim.Guardian.BodyRadius;
            var height = Mathf.Lerp(_guardianChest * 0.6f, _guardianTop * 0.9f, Random.value);
            var centre = guardian + toward.normalized * radius * 0.7f + Vector3.up * height;
            _spellEffects?.Blink(player + Vector3.up * 1f);
            _playerEffects?.SlashMark(centre, toward, Random.Range(0f, 360f), 1.3f + radius * 0.7f, new Color(1f, 0.82f, 0.35f), 0.35f);
            if (_ultimateHits == PlayerRules.UltimateSlashHits)
                _spellEffects?.UltimateFinish(guardian + Vector3.up * _guardianChest, guardian);
        }

        /// <summary>
        /// A large slash mark across the Guardian's body for each Double Strike hit: the first cuts from high right to low
        /// left, the second rises back the other way, matching the two cuts in PlayerMotion's clip.
        /// </summary>
        void DoubleStrikeMark()
        {
            if (_playerEffects == null || _sim == null) return;
            var guardian = TelegraphMeshes.ToWorld(_sim.GuardianPosition, 0f);
            var player = TelegraphMeshes.ToWorld(_sim.PlayerPosition, 0f);
            var toward = player - guardian;
            toward.y = 0f;
            var radius = _sim.Guardian.BodyRadius;
            var centre = guardian + toward.normalized * radius * 0.7f + Vector3.up * _guardianChest;
            var tilt = _doubleHits++ % 2 == 0 ? 35f : 180f - 35f;
            _playerEffects.SlashMark(centre, toward, tilt, 1.1f + radius * 0.6f, new Color(0.6f, 0.85f, 1f));
        }

        /// <summary>
        /// The glow in the head of a staff: at the middle of the top fifth of its mesh (the crystal over the open book of
        /// the Staff of Alma Mater), measured from the grip along the staff.
        /// </summary>
        void GlowOnStaff()
        {
            var weapon = _wornArtifacts.FirstOrDefault(w => w.transform.parent != null && w.transform.parent.name == "Hand_R");
            if (weapon == null) return;
            var renderers = weapon.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            // She is at rest and the staff is upright: its head is the top of its bounds.
            var head = new Vector3(bounds.center.x, bounds.max.y - 0.11f * bounds.size.y, bounds.center.z);
            PlayerEffects.WeaponGlow(weapon.transform, head, new Color(0.45f, 0.75f, 1f));
            // The same head tells PlayerMotion which end of the staff is which (it is turned over as she runs on the campus).
            _playerMotion.HoldStaff(weapon.transform, weapon.transform.InverseTransformPoint(head));
        }

        /// <summary>
        /// Puts the blade trail's anchor on the tip of the weapon in her right hand (its mesh's point farthest from the
        /// grip, the artifact's origin), or a hand's length past her fingers when she is unarmed.
        /// </summary>
        void AttachBladeTip()
        {
            if (_playerEffects == null || _playerModel == null) return;
            var bones = _playerModel.GetComponentsInChildren<Transform>(true);
            var weapon = _wornArtifacts.FirstOrDefault(w => w.transform.parent != null && w.transform.parent.name == "Hand_R");
            if (weapon != null)
            {
                var grip = weapon.transform.position;
                var tip = grip;
                foreach (var filter in weapon.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null) continue;
                    if (mesh.isReadable)
                    {
                        foreach (var v in mesh.vertices)
                        {
                            var w = filter.transform.TransformPoint(v);
                            if ((w - grip).sqrMagnitude > (tip - grip).sqrMagnitude) tip = w;
                        }
                    }
                    else
                    {
                        // No vertex access: the blade runs from the grip through the middle of its bounds.
                        var centre = filter.GetComponent<Renderer>().bounds.center;
                        tip = grip + 2f * (centre - grip);
                    }
                }
                _playerEffects.AttachBladeTip(weapon.transform, tip);
                return;
            }
            var hand = bones.FirstOrDefault(t => t.name == "Hand_R");
            var fingers = bones.FirstOrDefault(t => t.name == "Fingers_R");
            if (hand != null && fingers != null)
                _playerEffects.AttachBladeTip(hand, fingers.position + (fingers.position - hand.position).normalized * 0.2f);
        }

        /// <summary>The player model's bone an artifact in this slot rides on; null for slots with no worn model yet.</summary>
        static string BoneFor(ArtifactSlot slot) => slot switch
        {
            ArtifactSlot.RightHand => "Hand_R",
            ArtifactSlot.LeftHand => "Hand_L",
            ArtifactSlot.Armor => "Chest",  // the cape, hung from her shoulders
            _ => null,
        };

        /// <summary>
        /// How much larger than its FBX a Guardian is drawn. The golem is 1.3× (5.5 m) so its short legs take steps
        /// long enough for its walking speed; its BodyRadius matches (Content.cs).
        /// </summary>
        /// <summary>
        /// Holy Arrow and Judgement, hers (the Staff and the Sword of the Origin Sage) and the Sage's own: the arrow is
        /// a shaft of light, Judgement a sword of light falling for each of its twelve blows.
        /// </summary>
        void HolyEffects(CombatEvent e)
        {
            if (_spellEffects == null) return;
            var guardian = TelegraphMeshes.ToWorld(_sim.GuardianPosition, _guardianChest);
            switch (e.Type)
            {
                // Hers: the shot and the falling swords are drawn from the fight itself (SpellEffects.Update); here, their sounds.
                case CombatEventType.AbilityUsed when e.Id == "sage_staff" || e.Id == "sage_sword":
                    GameAudio.Play(GameAudio.Sound.Whoosh, 0.9f, 0.1f);
                    break;
                case CombatEventType.GuardianDamaged when e.Id == "sage_staff":
                    GameAudio.Play(GameAudio.Sound.Lightning, 0.9f, 0.1f);
                    break;
                case CombatEventType.GuardianDamaged when e.Id == "sage_sword":
                    GameAudio.Play(GameAudio.Sound.Clang, 0.6f, 0.25f);
                    break;
                // His: the arrow fills its lane when it lands, from his staff to the lane's end.
                case CombatEventType.SkillHit when e.Id == "holy_arrow":
                case CombatEventType.SkillMissed when e.Id == "holy_arrow":
                {
                    var skill = PrototypeContent.Skill("holy_arrow");
                    var facing = new Vector3(_sim.GuardianFacing.X, 0f, _sim.GuardianFacing.Y).normalized;
                    var from = TelegraphMeshes.ToWorld(_sim.GuardianPosition, 1.4f);
                    _spellEffects.HolyArrow(from + facing * _sim.Guardian.BodyRadius, from + facing * (skill.Range + _sim.Guardian.BodyRadius), skill.Width);
                    GameAudio.Play(GameAudio.Sound.Whoosh, 1f, 0.1f);
                    break;
                }
                // His: each circle of Judgement is laid where she stands; its sword lands there when the tell runs out.
                case CombatEventType.TelegraphPlaced when e.Id == "judgement":
                    _spellEffects.FallingSword(TelegraphMeshes.ToWorld(_sim.PlayerPosition, 0f), 2.2f, e.Amount);
                    break;
            }
        }

        /// <summary>
        /// Weapons a Guardian holds that are models of their own: (Guardian, the model posed in its hand, the item whose
        /// material it wears, the bone that holds it). The Sage's are his staff and sword at his size; the player's
        /// copies of the same items (sage_staff, sage_sword) are posed in her hand instead.
        /// </summary>
        static (string Guardian, string Model, string Material, string Bone)[] GuardianWeapons =>
            // What a Guardian holds (GuardianProfile.Held): the first item in its right hand, the second in its left, each
            // a model at the Guardian's size named boss_<item>.
            PrototypeContent.Guardians.SelectMany(g => g.Held.Take(2).Select((item, i) => (g.Id, "boss_" + item, item, i == 0 ? "Hand_R" : "Hand_L"))).ToArray();

        /// <summary>
        /// Puts a Guardian's weapons in its hands. Each weapon's FBX carries its pose in the Guardian model's rest space
        /// (tools/blender/prepare_artifact.py), so: instantiate it under the model while the model is at rest, then
        /// hand it to the bone, keeping its place. Call before anything has moved the bones.
        /// </summary>
        void ArmGuardian(Transform model, string id)
        {
            if (art == null) return;
            foreach (var (guardian, item, look, boneName) in GuardianWeapons)
            {
                if (guardian != id) continue;
                var weapon = art.ArtifactFor(item);
                if (weapon.Model == null) continue;
                weapon.Material = art.ArtifactFor(look).Material;
                Transform bone = null;
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    if (t.name == boneName) { bone = t; break; }
                if (bone == null) continue;
                var held = Instantiate(weapon.Model, model, false);
                held.transform.SetParent(bone, true);
                foreach (var c in held.GetComponentsInChildren<Collider>(true)) Destroy(c);
                if (weapon.Material != null)
                    foreach (var r in held.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterials = r.sharedMaterials.Select(_ => weapon.Material).ToArray();
            }
        }

        static float ModelScale(string guardianId) => guardianId == "book_keeper" ? 1.3f : 1f;

        Material SlotMaterial(string slot, Dictionary<string, Material> bySlot)
        {
            var kinds = new[] { "Robe", "Bone", "Metal", "Hair", "Marble", "Leather", "Pages", "Ribbon" };
            var kind = kinds.FirstOrDefault(slot.StartsWith) ?? "Main";
            if (bySlot.TryGetValue(kind, out var existing)) return existing;
            Material m;
            switch (kind)
            {
                case "Robe":
                case "Hair":
                    m = new Material(_guardianMaterial);
                    m.SetColor("_BaseColor", _guardianMaterial.GetColor("_BaseColor") * (kind == "Robe" ? RobeTint : HairTint));
                    break;
                case "Bone":
                    m = Lit(_lit, BoneColor);
                    m.SetFloat("_Smoothness", 0.25f);
                    break;
                case "Metal":
                    m = Lit(_lit, BronzeColor);
                    m.SetFloat("_Metallic", 0.85f);
                    m.SetFloat("_Smoothness", 0.55f);
                    break;
                case "Marble":
                    // The stone's relief (normal map) in marble's colour: the stone texture itself is too dark.
                    m = new Material(_guardianMaterial);
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
                    m.SetColor("_BaseColor", MarbleColor);
                    m.SetFloat("_Smoothness", 0.45f);
                    break;
                case "Leather":
                case "Pages":
                case "Ribbon":
                    m = Lit(_lit, kind == "Leather" ? LeatherColor : kind == "Pages" ? PagesColor : RibbonColor);
                    m.SetFloat("_Smoothness", kind == "Leather" ? 0.35f : 0.15f);
                    break;
                default:
                    m = _guardianMaterial;
                    break;
            }
            m.EnableKeyword("_EMISSION");
            bySlot[kind] = m;
            _guardianSlots.Add(m);
            return m;
        }

        /// <summary>The lich's glowing eyes (concept: verdigris lich scholar): unlit, so they read in any light.</summary>
        Material EyeGlow()
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(unlit != null ? unlit : _lit);
            mat.SetColor("_BaseColor", EyeColor);
            return mat;
        }

        /// <summary>One box per lore target of this fight's Guardian (the Book Keeper's bookshelves).</summary>
        void BuildLoreViews()
        {
            foreach (var view in _loreViews.Values) Destroy(view.go);
            _loreViews.Clear();
            foreach (var lore in _sim.Guardian.LoreTargets)
            {
                _loreTextured = art != null && art.Bookshelf != null;
                var mat = _loreTextured ? new Material(art.Bookshelf) : Lit(_lit, LoreIdle);
                var shelf = Primitive(PrimitiveType.Cube, lore.Name, mat);
                shelf.localScale = new Vector3(3f, 3f, 1f);
                shelf.position = TelegraphMeshes.ToWorld(lore.Position, 1.5f);
                shelf.rotation = Quaternion.LookRotation(new Vector3(-lore.Position.X, 0f, -lore.Position.Y));
                _loreViews[lore.Id] = (shelf.gameObject, mat);
            }
        }

        /// <summary>A flat disc on the floor (y = 0) facing up, with UVs mapping its square bounds to 0–1.</summary>
        static Mesh Disc(float radius, int segments)
        {
            var verts = new Vector3[segments + 1];
            var uvs = new Vector2[segments + 1];
            var tris = new int[segments * 3];
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (var i = 0; i < segments; i++)
            {
                var a = 2f * Mathf.PI * i / segments;
                var x = Mathf.Cos(a) * radius;
                var z = Mathf.Sin(a) * radius;
                verts[i + 1] = new Vector3(x, 0f, z);
                uvs[i + 1] = new Vector2(x / (2f * radius) + 0.5f, z / (2f * radius) + 0.5f);
                // Clockwise seen from above, so the face points up.
                tris[i * 3] = 0;
                tris[i * 3 + 1] = (i + 1) % segments + 1;
                tris[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "Arena Disc", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Lit(Shader shader, Color color)
        {
            var m = new Material(shader);
            m.SetColor("_BaseColor", color);
            return m;
        }

        Transform Primitive(PrimitiveType type, string name, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(transform, false);
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        /// <summary>Alma Mater's ward shell and the Book Keeper's fire (Combat Spec 4.9).</summary>
        void SyncGimmicks()
        {
            if (_ward == null)
            {
                _wardMaterial = PlayerEffects.Additive(PlayerEffects.SoftDot(64));
                _ward = Primitive(PrimitiveType.Sphere, "Ward", _wardMaterial);
                var mesh = Instantiate(_ward.GetComponent<MeshFilter>().sharedMesh);
                mesh.colors = Enumerable.Repeat(Color.white, mesh.vertexCount).ToArray();
                _ward.GetComponent<MeshFilter>().sharedMesh = mesh;
            }
            _ward.gameObject.SetActive(_sim.IsWarded);
            if (_sim.IsWarded)
            {
                var size = Mathf.Max(3.2f, _guardianTop * 1.2f);
                _ward.position = TelegraphMeshes.ToWorld(_sim.GuardianPosition, _guardianTop * 0.5f);
                _ward.localScale = Vector3.one * size * (1f + 0.03f * Mathf.Sin(Time.time * 4f));
                _wardMaterial.SetColor("_BaseColor", new Color(0.5f, 0.8f, 1f) * (0.45f + 0.15f * Mathf.Sin(Time.time * 6f)));
            }

            while (_fireViews.Count < _sim.Fires.Count)
            {
                var fire = _sim.Fires[_fireViews.Count];
                var circleMat = new Material(_telegraphTemplate);
                var circle = new GameObject("Fire warning");
                circle.transform.SetParent(transform, false);
                circle.AddComponent<MeshFilter>().sharedMesh = TelegraphMeshes.Build(new CircleArea(fire.Position, fire.Radius), TelegraphY + 0.01f);
                circle.AddComponent<MeshRenderer>().sharedMaterials = new[] { circleMat, circleMat };
                var glowMat = PlayerEffects.Additive(PlayerEffects.SoftDot(64));
                var glow = Primitive(PrimitiveType.Quad, "Fire", glowMat);
                var mesh = Instantiate(glow.GetComponent<MeshFilter>().sharedMesh);
                mesh.colors = Enumerable.Repeat(Color.white, mesh.vertexCount).ToArray();
                glow.GetComponent<MeshFilter>().sharedMesh = mesh;
                glow.position = TelegraphMeshes.ToWorld(fire.Position, 0.06f);
                glow.rotation = Quaternion.Euler(90f, 0f, 0f);
                glow.localScale = Vector3.one * fire.Radius * 2.6f;
                _fireViews.Add((circle.transform, circleMat, glow, glowMat));
            }
            for (var i = 0; i < _fireViews.Count; i++)
            {
                var fire = _sim.Fires[i];
                var view = _fireViews[i];
                var burning = _sim.Time >= fire.BurnsFrom;
                var flicker = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 6f, i * 3.1f);
                view.circleMat.SetColor("_BaseColor", burning ? new Color(1f, 0.35f, 0.05f) * 0.9f
                    : new Color(1f, 0.6f, 0.1f) * (1.2f + 0.6f * Mathf.Sin(Time.time * 14f)));
                view.glowMat.SetColor("_BaseColor", burning ? new Color(1f, 0.45f, 0.1f) * flicker : new Color(0f, 0f, 0f, 0f));
            }
        }

        void SyncViews()
        {
            _player.position = TelegraphMeshes.ToWorld(_sim.PlayerPosition, 1f);
            _playerMaterial.SetColor("_BaseColor", Time.time < _hurtUntil ? new Color(1f, 0.15f, 0.1f) : PlayerColor);
            if (_playerModelMaterial != null)
                _playerModelMaterial.SetColor("_BaseColor", Time.time < _hurtUntil ? new Color(1f, 0.45f, 0.4f) : Color.white);
            _guardian.position = TelegraphMeshes.ToWorld(_sim.GuardianPosition, 2f);
            _moveMarker.gameObject.SetActive(_moveTarget.HasValue);
            if (_moveTarget is Vec2 target) _moveMarker.position = TelegraphMeshes.ToWorld(target, TelegraphY);

            var f = _sim.GuardianFacing;
            if (f.LengthSquared > 1e-6f) _guardian.rotation = Quaternion.LookRotation(new Vector3(f.X, 0f, f.Y));

            if (_guardianTextured)
            {
                var glow = Time.time < _guardianHitUntil ? GuardianHit : _sim.Phase switch
                {
                    GuardianPhase.Tell => GuardianTell * 1.5f,
                    GuardianPhase.Recovery => GuardianRecovery,
                    _ => _sim.IsOpening ? GuardianRecovery : _sim.IsFuryActive ? GuardianFury : Color.black,
                };
                _guardianMaterial.SetColor("_EmissionColor", glow);
                foreach (var m in _guardianSlots) m.SetColor("_EmissionColor", glow);
            }
            else
            {
                var color = Time.time < _guardianHitUntil ? GuardianHit : _sim.Phase switch
                {
                    GuardianPhase.Tell => GuardianTell,
                    GuardianPhase.Recovery => GuardianRecovery,
                    _ => _sim.IsOpening ? GuardianRecovery : _sim.IsFuryActive ? GuardianFury : GuardianIdle,
                };
                _guardianMaterial.SetColor("_BaseColor", color);
            }

            SyncGimmicks();

            var exposed = _sim.Guardian.WeakPoints.FirstOrDefault(wp => _sim.IsWeakPointExposed(wp.Id));
            _weakPoint.gameObject.SetActive(exposed != null);
            if (exposed != null) _weakPointMaterial.SetColor("_BaseColor", exposed.Id == _spellTarget ? LoreTargeted : LoreIdle);

            var shelfIdle = _loreTextured ? Color.white : LoreIdle;  // a textured shelf keeps its wood color
            foreach (var pair in _loreViews)
                pair.Value.mat.SetColor("_BaseColor",
                    _sim.IsLoreSpent(pair.Key) ? LoreSpent : pair.Key == _spellTarget ? LoreTargeted : shelfIdle);

            var active = new HashSet<Telegraph>(_sim.ActiveTelegraphs.Where(t => t.Area != null));
            foreach (var gone in _telegraphViews.Keys.Where(t => !active.Contains(t)).ToArray())
            {
                // It ran out (the skill lands, in its bought effect or in its shape and theme) or was broken off. Holy
                // Arrow and Judgement are drawn by HolyEffects, the same as the player's own.
                if (gone.Skill.Id != "holy_arrow" && gone.Skill.Id != "judgement")
                    _spellEffects?.TelegraphGone(gone, _sim.Time >= gone.HitTime - 0.05f, EffectTheme(gone.Skill.Id), gone.Skill.Shape == AreaShape.Line && !gone.Skill.Stays);
                Destroy(_telegraphViews[gone].go);
                _telegraphViews.Remove(gone);
            }

            foreach (var t in active)
            {
                if (!_telegraphViews.TryGetValue(t, out var view))
                {
                    var go = new GameObject($"Telegraph {t.Skill.Id}");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = TelegraphMeshes.Build(t.Area, TelegraphY + 0.005f * (_telegraphViews.Count % 4));
                    var mat = new Material(_telegraphTemplate);
                    go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mat, mat };
                    view = (go, mat);
                    _telegraphViews[t] = view;
                }

                if (t.Skill.Id != "holy_arrow" && t.Skill.Id != "judgement") _spellEffects?.TelegraphShown(t, _sim.Time);
                var placed = t.HitTime - t.Tell;
                var progress = Mathf.Clamp01((_sim.Time - placed) / t.Tell);
                var tint = t.Skill.IsCrowdControl
                    ? Color.Lerp(ControlStart, ControlHit, progress * progress)
                    : Color.Lerp(TelegraphStart, TelegraphHit, progress * progress);
                // Brighter as the hit nears, with a quickening pulse.
                tint *= 1.3f + 0.5f * progress + 0.25f * Mathf.Sin(Time.time * (6f + 14f * progress));
                tint.a = 1f;
                view.mat.SetColor("_BaseColor", tint);
            }
        }

        // ---------------- HUD ----------------

        /// <summary>
        /// The theme a Guardian's skill is drawn and heard in: its pool's, and for the artifact skills without an effect
        /// of their own, the one nearest what they are (Steel Bind is steel, Beast Form a beast's).
        /// </summary>
        static SkillTheme EffectTheme(string skillId) => skillId switch
        {
            "steel_bind" => SkillTheme.Metal,
            "beast_form" => SkillTheme.Beast,
            _ => PrototypeContent.ThemeOf(skillId),
        };

        static GameAudio.Sound ThemeSound(SkillTheme theme) => theme switch
        {
            SkillTheme.Beast => GameAudio.Sound.SkillBeast,
            SkillTheme.Undead => GameAudio.Sound.SkillUndead,
            SkillTheme.Construct => GameAudio.Sound.SkillConstruct,
            SkillTheme.Elemental => GameAudio.Sound.SkillElemental,
            SkillTheme.Metal => GameAudio.Sound.SkillMetal,
            SkillTheme.Mage => GameAudio.Sound.SkillMage,
            SkillTheme.Earth => GameAudio.Sound.SkillEarth,
            _ => GameAudio.Sound.GuardianSkill,
        };

        /// <summary>The fight's sounds: blades on a melee hit, a cry with Lunge and Ultimate Slash, wind with Evade, stone falling.</summary>
        static void PlaySound(CombatEvent e)
        {
            switch (e.Type)
            {
                case CombatEventType.GuardianDamaged when BladeHits.Contains(e.Id) && e.Amount > 0f:
                    GameAudio.Play(GameAudio.Sound.Clang, e.Id == "auto" ? 0.55f : 0.8f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "Lunge":
                    GameAudio.Play(GameAudio.Sound.Cry, 0.9f, 0.5f);
                    GameAudio.Play(GameAudio.Sound.Swish, 0.6f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "UltimateSlash":
                    GameAudio.Play(GameAudio.Sound.UltimateCry, 1f, 0.5f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "LightningBolt":
                    GameAudio.Play(GameAudio.Sound.Lightning, 0.85f, 0.3f);
                    break;
                // Steel Bind: a ring of metal as the vines take hold.
                case CombatEventType.StatusApplied when e.Id == "Bind":
                    GameAudio.Play(GameAudio.Sound.Clang, 0.6f, 0.2f);
                    break;
                // Mana Bolt: a light whoosh as it leaves her hand.
                case CombatEventType.AbilityUsed when e.Id == PrototypeContent.CharmId:
                    GameAudio.Play(GameAudio.Sound.Whoosh, 0.55f, 0.1f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "FireBolt":
                    GameAudio.Play(GameAudio.Sound.Fire, 0.8f, 0.3f);
                    break;
                // Meteor: a rush of air as she calls it, and a blast that shakes the view when it lands.
                case CombatEventType.AbilityUsed when e.Id == "Meteor":
                    GameAudio.Play(GameAudio.Sound.Whoosh, 0.9f, 0.1f);
                    break;
                // Frost Field: the ground freezing over.
                case CombatEventType.AbilityUsed when e.Id == "Repel":
                    GameAudio.Play(GameAudio.Sound.Whoosh, 1.2f, 0.1f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "FrostField":
                    GameAudio.Play(GameAudio.Sound.Whoosh, 0.7f, 0.1f);
                    GameAudio.Play(GameAudio.Sound.Clang, 0.35f, 0.3f);
                    break;
                case CombatEventType.MeteorLanded:
                    GameAudio.Play(GameAudio.Sound.Fire, 1f, 0.1f);
                    GameAudio.Play(GameAudio.Sound.Crumble, 0.9f, 0.1f);
                    break;
                // A Guardian skill landing (hit or dodged): the sound of its theme.
                case CombatEventType.SkillHit:
                case CombatEventType.SkillMissed:
                    GameAudio.Play(ThemeSound(EffectTheme(e.Id)), 0.9f, 0.25f);
                    break;
                // Struck by the Guardian; not the rift's or the fire's ticks.
                case CombatEventType.PlayerDamaged when e.Amount > 0f && e.Id != "rift" && e.Id != "spreading_fire":
                    GameAudio.Play(GameAudio.Sound.Hurt, e.Id == "guardian_auto" ? 0.6f : 0.9f, 0.4f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "DoubleStrike" || e.Id == "Overpower":
                    GameAudio.Play(GameAudio.Sound.Swish, 0.7f);
                    break;
                // Beast Form (the Lion's Pelt): a roar as it takes hold, hers or the lion's own (it wears the Pelt).
                case CombatEventType.BuffStarted when e.Id == "beast_form":
                case CombatEventType.AbilityUsed when e.Id == "columbia_lions_pelt":
                    GameAudio.Play(GameAudio.Sound.Roar, 1f, 0.5f);
                    break;
                // Any other buff: a beast's is a roar too, the rest sound of their theme.
                case CombatEventType.BuffStarted:
                    GameAudio.Play(EffectTheme(e.Id) == SkillTheme.Beast ? GameAudio.Sound.Roar : ThemeSound(EffectTheme(e.Id)), 0.9f, 0.5f);
                    break;
                case CombatEventType.AbilityUsed when e.Id == "Evade":
                    GameAudio.Play(GameAudio.Sound.Whoosh, 0.9f, 0.15f);
                    break;
                case CombatEventType.ObstacleBroken:
                    GameAudio.Play(GameAudio.Sound.Crumble, 1f, 0.1f);
                    break;
                case CombatEventType.Win:
                    GameAudio.Play(GameAudio.Sound.Victory, 0.9f, 1f);
                    break;
            }
        }

        /// <summary>A footstep each stride she runs (not while evading or leaping).</summary>
        void Footsteps()
        {
            var at = _sim.PlayerPosition;
            var moved = Vec2.Distance(at, _stepFrom);
            _stepFrom = at;
            if (_sim.IsEvading || moved > 2f) { _stepDistance = 0f; return; }
            _stepDistance += moved;
            if (_stepDistance < 1.5f) return;
            _stepDistance = 0f;
            GameAudio.Play(_hub != null ? GameAudio.Sound.StepStone : GameAudio.Sound.Step, 0.45f);
        }

        /// <summary>Each damage number rises and fades over about a second; crits are bigger and gold.</summary>
        void DrawDamageNumbers()
        {
            _numbers.RemoveAll(n => Time.time - n.born > NumberSeconds);
            if (_camera == null || _numbers.Count == 0) return;
            _numberStyle ??= GameUi.With(GameUi.Center, size: 28);
            foreach (var n in _numbers)
            {
                var age = (Time.time - n.born) / NumberSeconds;
                var screen = _camera.WorldToScreenPoint(n.at + Vector3.up * (1.4f * age));
                if (screen.z <= 0f) continue;
                var p = new Vector2(screen.x, Screen.height - screen.y) / _guiScale;
                var pop = age < 0.12f ? Mathf.Lerp(1.6f, 1f, age / 0.12f) : 1f;
                // Larger since 2026-12-14 (the student could not read them in play): a skill's hit is bigger than an
                // auto-attack's, a crit bigger still and gold, each with a dark outline so it reads over any ground.
                var skill = n.id != "auto_attack";
                var size = Mathf.RoundToInt((n.crit ? 58 : skill ? 44 : 32) * pop);
                _numberStyle.fontSize = size;
                _numberStyle.fontStyle = FontStyle.Bold;
                var alpha = age < 0.65f ? 1f : 1f - (age - 0.65f) / 0.35f;
                var color = n.crit ? new Color(1f, 0.8f, 0.15f, alpha) : skill ? new Color(1f, 0.97f, 0.85f, alpha) : new Color(0.92f, 0.92f, 0.92f, alpha);
                var text = n.amount.ToString("0") + (n.crit ? "!" : "");
                var r = new Rect(p.x - 160f, p.y - 45f, 320f, 90f);
                var old = _numberStyle.normal.textColor;
                _numberStyle.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.9f);
                foreach (var (dx, dy) in Outline) GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), text, _numberStyle);
                _numberStyle.normal.textColor = color;
                GUI.Label(r, text, _numberStyle);
                _numberStyle.normal.textColor = old;
            }
        }

        GUIStyle _numberStyle;
        static readonly (float, float)[] Outline = { (-2f, 0f), (2f, 0f), (0f, -2f), (0f, 2f), (-1.5f, -1.5f), (1.5f, -1.5f), (-1.5f, 1.5f), (1.5f, 1.5f), (0f, 3f) };

        void CollectEvents()
        {
            var events = _sim.Events;
            for (; _eventCursor < events.Count; _eventCursor++)
            {
                var e = events[_eventCursor];
                if (e.Type == CombatEventType.PlayerDamaged && e.Amount > 0f)
                {
                    _hurtUntil = Time.time + 0.15f;
                    Shake(e.Id == "guardian_auto" ? 0.08f : 0.2f, 0.2f);
                }
                if (e.Type == CombatEventType.PlayerKnockedBack) Shake(0.45f, 0.35f);
                if (e.Type == CombatEventType.MeteorLanded) Shake(0.5f, 0.45f);
                PlaySound(e);
                if (e.Type == CombatEventType.GuardianDamaged && e.Amount >= 0.5f)
                {
                    var jitter = new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(-0.2f, 0.4f), UnityEngine.Random.Range(-0.8f, 0.8f));
                    _numbers.Add((TelegraphMeshes.ToWorld(_sim.GuardianPosition, _guardianTop + 0.4f) + jitter, e.Amount, Time.time, false, e.Id));
                }
                if (e.Type == CombatEventType.CriticalHit)
                    for (var n = _numbers.Count - 1; n >= 0; n--)
                        if (_numbers[n].id == e.Id && !_numbers[n].crit)
                        {
                            var hit = _numbers[n];
                            _numbers[n] = (hit.at, hit.amount, hit.born, true, hit.id);
                            break;
                        }
                if (e.Type == CombatEventType.ObstacleBroken && int.TryParse(e.Id, out var broken))
                {
                    _hub?.BreakStructure(broken);
                    Shake(0.25f, 0.25f);
                }
                if (e.Type == CombatEventType.Enraged) Notice($"{_sim.Guardian.Name} is enraged: faster, and chaining skills!");
                if (e.Type == CombatEventType.RiftClosing) Notice("The rift is closing in! Its edge burns.");
                if (e.Type == CombatEventType.Ward) Notice(e.Id == "ward" ? "A ward shields the Scholar: strike the owl!" : "The ward breaks!");
                if (e.Type == CombatEventType.AbilityRejected) ExplainRejection(e.Id);
                // The model lunges when a skill lands (hit or dodged) and swings lighter for an auto-attack.
                if (e.Type == CombatEventType.SkillHit || e.Type == CombatEventType.SkillMissed) _motion?.Strike();
                if (e.Type == CombatEventType.PlayerDamaged && e.Id == "guardian_auto") _motion?.Strike(0.5f);
                if (e.Type == CombatEventType.GuardianDamaged && e.Amount > 0f)
                {
                    _motion?.Flinch();
                    _guardianHitUntil = Time.time + 0.1f;
                    if (e.Id == "double_strike") DoubleStrikeMark();
                    if (e.Id == "ultimate_slash") UltimateBlow(e.Amount);
                }
                if (e.Type == CombatEventType.AbilityUsed && e.Id == "Repel")
                        _spellEffects?.Repel(TelegraphMeshes.ToWorld(_sim.PlayerPosition, 0f), TelegraphMeshes.ToWorld(_sim.GuardianPosition, 0f));
                if (e.Type == CombatEventType.AbilityUsed && e.Id == "UltimateSlash")
                {
                    _ultimateHits = 0;
                    _ultimateDamage = 0f;
                }
                if (e.Type == CombatEventType.AbilityUsed && e.Id == "DoubleStrike") _doubleHits = 0;
                _playerMotion?.OnEvent(e);
                HolyEffects(e);
                // A Guardian's buff: its theme's light closes in on it and climbs it (Beast Form included).
                if (e.Type == CombatEventType.BuffStarted)
                    _spellEffects?.BuffAura(TelegraphMeshes.ToWorld(_sim.GuardianPosition, 0f), _sim.Guardian.BodyRadius, _guardianTop, EffectTheme(e.Id), e.Id);
                // Her own Beast Form (the Lion's Pelt): the same aura, round her.
                if (e.Type == CombatEventType.AbilityUsed && e.Id == "columbia_lions_pelt")
                    _spellEffects?.BuffAura(TelegraphMeshes.ToWorld(_sim.PlayerPosition, 0f), 0.45f, 1.8f, SkillTheme.Beast, "beast_form");
                // The Guardian's own Steel Bind catches her: the same vines, round her.
                if (e.Type == CombatEventType.SkillHit && e.Id == "steel_bind")
                    _spellEffects?.SteelBind(TelegraphMeshes.ToWorld(_sim.PlayerPosition, 0f), 0.45f, 1.8f, PrototypeContent.Skill("steel_bind").StatusDuration, onPlayer: true);
                // Steel Bind: vines of steel come up out of the floor and coil round the Guardian for as long as it is bound.
                if (e.Type == CombatEventType.StatusApplied && e.Id == "Bind")
                    _spellEffects?.SteelBind(TelegraphMeshes.ToWorld(_sim.GuardianPosition, 0f), _sim.Guardian.BodyRadius, _guardianTop, e.Amount);
                string line = e.Type switch
                {
                    CombatEventType.PlayerDamaged when e.Id == "guardian_auto" => $"Guardian strikes you {e.Amount:0}",
                    CombatEventType.TellStarted => $"Guardian readies {Name(e.Id)}",
                    CombatEventType.SkillHit => $"{Name(e.Id)} hits you",
                    CombatEventType.PlayerKnockedBack => "  knocked back!",
                    CombatEventType.SkillMissed => $"You avoid {Name(e.Id)}",
                    CombatEventType.Evaded => $"  evaded {Name(e.Id)}!",
                    CombatEventType.PlayerStatusApplied => e.Id == "Root" ? $"ROOTED for {e.Amount:0.#}s  (W Evade breaks it)" : $"SLOWED for {e.Amount:0.#}s  (W Evade breaks it)",
                    CombatEventType.SpellMissed => e.Id == "fire_bolt" ? "Fire Bolt missed" : e.Id == "meteor" ? "Meteor missed" : "Lightning hit nothing",
                    CombatEventType.AbilityUsed when e.Id == "Meteor" => "METEOR!",
                    CombatEventType.GuardianDamaged when e.Id == "meteor_burn" => null,
                    CombatEventType.BuffStarted => "Guardian is furious",
                    CombatEventType.AbilityRejected => $"Can't: {e.Id.Replace(":", " - ")}",
                    CombatEventType.AbilityUsed when e.Id == "UltimateSlash" => "ULTIMATE SLASH!",
                    CombatEventType.GuardianDamaged when e.Id == "ultimate_slash" =>
                        _ultimateHits == PlayerRules.UltimateSlashHits ? $"  x{_ultimateHits}  {_ultimateDamage:0} in all" : null,
                    CombatEventType.CriticalHit when e.Id == "ultimate_slash" => null,
                    CombatEventType.GuardianStaggered when e.Id == "ultimate_slash" => null,
                    CombatEventType.GuardianDamaged when e.Id != "auto" => $"{e.Id.Replace('_', ' ')} {e.Amount:0}",
                    CombatEventType.CriticalHit => "  critical!",
                    CombatEventType.GuardianStaggered when e.Amount >= PlayerRules.DoubleStrikeStagger => "  Guardian staggers!",
                    CombatEventType.StatusApplied => $"Guardian {e.Id.ToLowerInvariant()}",
                    CombatEventType.StatusResisted => $"Guardian resists {e.Id.ToLowerInvariant()}",
                    CombatEventType.WeakPointHit => $"  {_sim.FindWeakPoint(e.Id)?.Name.ToLowerInvariant()} struck!",
                    CombatEventType.LoreTriggered => $"The {_sim.FindLoreTarget(e.Id)?.Name.ToLowerInvariant()} burns!",
                    CombatEventType.LoreNoEffect => $"Nothing happens to the {_sim.FindLoreTarget(e.Id.Split(':')[0])?.Name.ToLowerInvariant()}",
                    CombatEventType.Enraged => "Guardian is ENRAGED",
                    CombatEventType.RiftClosing => "The rift closes in",
                    CombatEventType.Ward => e.Id == "ward" ? "A ward rises (strike the owl)" : "  the ward breaks!",
                    CombatEventType.FireLaid => "Fire spreads under you: move!",
                    CombatEventType.ObstacleBroken => "  a wall crumbles",
                    CombatEventType.PlayerDamaged when e.Id == "rift" || e.Id == "spreading_fire" => null,
                    CombatEventType.Win => "Guardian defeated",
                    CombatEventType.Loss => "You fell",
                    _ => null,
                };
                if (line == null) continue;
                _log.Add($"{e.Time,5:0.0}  {line}");
                if (_log.Count > 7) _log.RemoveAt(0);
            }
        }

        static string Name(string skillId) => PrototypeContent.Skill(skillId)?.Name ?? skillId;

        const float ReferenceWidth = 1280f, ReferenceHeight = 720f;
        float _guiScale = 1f;
        GUIStyle _slotNote, _cooldown, _logStyle, _nameSmall, _resultBody, _speaker;

        static readonly (Ability ability, string name)[] HotbarAbilities =
        {
            (Ability.DoubleStrike, "Double Strike"), (Ability.Evade, "Evade"), (Ability.Lunge, "Lunge"), (Ability.UltimateSlash, "Ultimate Slash"),
            (Ability.LightningBolt, "Lightning"), (Ability.FireBolt, "Fire Bolt"), (Ability.FrostField, "Frost Field"), (Ability.Repel, "Repel"), (Ability.Meteor, "Meteor"),
        };

        // The fight's HUD in the game's one look (GameUi) [DECIDED 2026-12-03 by the student]: the Guardian's plate at
        // the top, her bars and skills at the bottom, artifact skills on the right, what to do next in the middle.
        // The developer's lines (who set the Guardian up) are behind F1.
        void OnGUI()
        {
            GameUi.Begin();
            _slotNote ??= GameUi.With(GameUi.SmallCenter, size: 12);
            _cooldown ??= GameUi.With(GameUi.Center, size: 24);
            _logStyle ??= GameUi.With(GameUi.Small, size: 13);
            _nameSmall ??= GameUi.With(GameUi.Tile, size: 13);
            _resultBody ??= GameUi.With(GameUi.Wrap, size: 17, anchor: TextAnchor.UpperCenter);
            _speaker ??= GameUi.With(GameUi.Plate, size: 15, color: GameUi.Gold);

            // Lay the HUD out at 1280×720 and scale it to the Game view, so it fits a small window.
            _guiScale = Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_guiScale, _guiScale, 1f));
            float w = Screen.width / _guiScale, h = Screen.height / _guiScale;

            if (_inMenu)
            {
                // The campus's own HUD gives way to whatever page or card is open over it.
                if (_hub != null && !_frontEnd.Open) _hub.DrawGui(_camera, _guiScale, w, h, GameSession.Profile);
                _frontEnd.Draw(w, h);
                return;
            }
            if (_fight == null)
            {
                GameUi.Banner(new Rect(w * 0.5f - 260f, h * 0.4f, 520f, 56f), "The Guardian is sizing you up...", GameUi.Gold, GameUi.Quote);
                return;
            }
            if (_sim == null) return;

            // The Guardian: its name, health, and what it is doing.
            var top = new Rect(w * 0.5f - 270f, 40f, 540f, 20f);
            GameUi.Shadow(new Rect(top.x, 10f, top.width, 28f), _sim.Guardian.Name, GameUi.Plate, GameUi.Text);
            GameUi.Shadow(new Rect(top.x, 16f, top.width, 20f), $"{_sim.Guardian.Type}", GameUi.Small, GameUi.Dim);
            GameUi.Bar(top, _sim.GuardianHp / _sim.GuardianMaxHp, GameUi.Foe, $"{Mathf.Ceil(_sim.GuardianHp):0} / {_sim.GuardianMaxHp:0}");

            var cast = new Rect(w * 0.5f - 180f, 66f, 360f, 20f);
            if (_sim.Phase == GuardianPhase.Tell && _sim.ActiveTelegraphs.Count > 0)
            {
                var next = _sim.ActiveTelegraphs.Min(t => t.HitTime) - _sim.Time;
                var tell = _sim.TellFor(_sim.CurrentSkill);
                GameUi.Bar(cast, 1f - Mathf.Clamp01(next / tell), GuardianTell, $"{_sim.CurrentSkill.Name}   {next:0.0}s");
            }
            else if (_sim.Phase == GuardianPhase.Recovery)
                GameUi.Bar(cast, 1f, new Color(0.2f, 0.62f, 0.26f), "OPEN   ·   crit chance +50%");
            else if (_sim.IsStaggered)
                GameUi.Bar(cast, Mathf.Clamp01(_sim.StaggerRemaining / PlayerRules.LungeStagger), new Color(0.72f, 0.56f, 0.18f), "STAGGERED   ·   it cannot strike back");
            else if (_sim.Phase == GuardianPhase.Incapacitated)
                GameUi.Bar(cast, 1f, new Color(0.36f, 0.36f, 0.72f),
                    $"{_sim.ActiveStatus.ToString().ToUpperInvariant()}   ·   it cannot attack" + (_sim.IsOpening ? ", crit chance +50%" : ""));
            // Bound in place (Steel Bind): it can still attack, so this sits under whatever it is doing.
            if (_sim.IsGuardianBound)
                GameUi.Bar(new Rect(cast.x - 40f, cast.yMax + 4f, cast.width + 80f, 20f), Mathf.Clamp01(_sim.BindRemaining / 2f), new Color(0.45f, 0.47f, 0.53f),
                    $"BOUND {_sim.BindRemaining:0.0}s   ·   it cannot move, but it can still attack");

            DrawDamageNumbers();

            // Her health and mana, and her skills on their buttons.
            // Only the skills on a button are shown, in the order of their buttons (of two ultimates, the one on R).
            const float tileW = 80f, tileH = 72f, gap = 8f;
            var shown = HotbarAbilities.Where(a => System.Array.IndexOf(_skillKeys, a.ability.ToString()) >= 0)
                .OrderBy(a => System.Array.IndexOf(_skillKeys, a.ability.ToString())).ToArray();
            var barWidth = Mathf.Max(7, shown.Length) * tileW + (Mathf.Max(7, shown.Length) - 1) * gap;
            var left = w * 0.5f - barWidth * 0.5f;
            var hp = new Rect(left, h - 144f, barWidth, 22f);
            GameUi.Bar(hp, _sim.PlayerHp / _sim.PlayerMaxHp, GameUi.Health, $"HP   {Mathf.Ceil(_sim.PlayerHp):0} / {_sim.PlayerMaxHp:0}");
            GameUi.Bar(new Rect(left, h - 118f, barWidth, 16f), _sim.PlayerMp / _sim.PlayerMaxMp, GameUi.Mana, $"MP   {_sim.PlayerMp:0} / {_sim.PlayerMaxMp:0}", GameUi.SmallCenter);
            var state = (_sim.IsRooted ? "ROOTED     " : _sim.SlowRemaining > 0f ? "SLOWED     " : "") + (_sim.IsEvading ? "EVADING     " : "");
            if (state.Length > 0) GameUi.Shadow(new Rect(left, hp.y - 24f, barWidth, 22f), state, GameUi.Center, GameUi.Bad);
            var auto = new Rect(hp.xMax + 14f, hp.y - 1f, 190f, 24f);
            GameUi.Key(new Rect(auto.x, auto.y + 1f, 24f, 22f), "A");
            GameUi.Shadow(new Rect(auto.x + 32f, auto.y, 160f, 24f), _sim.AutoAttacking ? "Auto-attack on" : "Auto-attack off", GameUi.Label,
                _sim.AutoAttacking ? GameUi.Good : GameUi.Dim);

            var passive = _sim.Build.PassiveSkill;
            if (passive != PassiveSkill.None)
                GameUi.Shadow(new Rect(left - 204f, hp.y - 1f, 190f, 24f), passive == PassiveSkill.ManaVamp ? "Mana Vamp" : passive.ToString(),
                    GameUi.With(GameUi.Label, anchor: TextAnchor.MiddleRight), GameUi.Gold);
            for (var i = 0; i < shown.Length; i++)
            {
                var (ability, name) = shown[i];
                var slot = new Rect(left + i * (tileW + gap), h - 94f, tileW, tileH);
                var cd = _sim.CooldownRemaining(ability);
                var spell = ability == Ability.LightningBolt || ability == Ability.FireBolt;
                var blocked = _sim.BlockReason(ability, spell ? _spellTarget : null);
                // Ready skills light up (the spells in their colors, Ultimate Slash gold); a cooldown drains as a dark band.
                var accent = ability switch
                {
                    Ability.UltimateSlash => new Color(0.95f, 0.72f, 0.2f),
                    Ability.Meteor => new Color(1f, 0.38f, 0.1f),
                    Ability.LightningBolt => new Color(0.4f, 0.65f, 1f),
                    Ability.FireBolt => new Color(1f, 0.5f, 0.18f),
                    Ability.FrostField => new Color(0.55f, 0.9f, 1f),
                    Ability.Repel => new Color(0.75f, 0.6f, 1f),
                    _ => new Color(0.55f, 0.72f, 0.9f),
                };
                var ready = blocked == null;
                GameUi.Slot(slot, ready ? new Color(accent.r, accent.g, accent.b, 0.22f) : (Color?)null, empty: !ready);
                if (ready) GameUi.Fill(new Rect(slot.x + 8f, slot.y + 3f, slot.width - 16f, 3f), accent, 1.5f);
                GameUi.Key(new Rect(slot.x + 5f, slot.y + 9f, 22f, 18f), KeyOf(ability));
                var old = GUI.color;
                if (!ready) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(new Rect(slot.x + 3f, slot.y + 28f, slot.width - 6f, 30f), name, _nameSmall);
                GUI.color = old;
                if (cd > 0f)
                {
                    if (!_cooldownTotal.TryGetValue(ability, out var total) || cd > total) _cooldownTotal[ability] = total = cd;
                    GameUi.Fill(new Rect(slot.x, slot.y, slot.width * cd / total, slot.height), new Color(0f, 0f, 0f, 0.6f), 6f);
                    GameUi.Shadow(new Rect(slot.x, slot.y + 4f, slot.width, slot.height), $"{cd:0.0}", _cooldown, GameUi.Text);
                }
                else
                {
                    _cooldownTotal.Remove(ability);
                    var note = blocked == "opening" ? "when it is green" : blocked == "mana" ? "no MP" : blocked == "range" ? "too far"
                        : blocked == "target" ? "no target" : blocked == "rooted" ? "rooted" : null;
                    if (note != null) GUI.Label(new Rect(slot.x, slot.yMax - 17f, slot.width, 16f), note, _slotNote);
                }
                if (_rejectedAt.TryGetValue(ability, out var at) && Time.time - at < 0.35f)
                    GameUi.Fill(slot, new Color(1f, 0.15f, 0.1f, 0.45f * (1f - (Time.time - at) / 0.35f)), 6f);
            }
            if (_sim.GcdRemaining > 0f)
                GameUi.Fill(new Rect(left, h - 16f, barWidth * _sim.GcdRemaining / PlayerRules.GlobalCooldown, 3f), new Color(1f, 1f, 1f, 0.8f), 1.5f);

            // Ultimate Slash's moment: a pulsing gold call to press its button while the Guardian is open.
            if (_sim.Outcome == CombatOutcome.Ongoing && KeyOf(Ability.UltimateSlash) != "-" && _sim.BlockReason(Ability.UltimateSlash) == null)
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.7f + 0.3f * Mathf.Sin(Time.time * 10f));
                var call = new Rect(w * 0.5f - 230f, h - 216f, 460f, 40f);
                GameUi.Banner(call, "", GameUi.Gold);
                GameUi.Key(new Rect(call.x + 92f, call.y + 9f, 26f, 22f), KeyOf(Ability.UltimateSlash));
                GUI.Label(new Rect(call.x + 128f, call.y, 300f, call.height), "The Guardian is open:  Ultimate Slash!", GameUi.Bold);
                GUI.color = old;
            }
            // Why the last key did nothing.
            if (Time.time < _noticeUntil && _notice != null)
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01((_noticeUntil - Time.time) / 0.5f));
                var width = GameUi.Center.CalcSize(new GUIContent(_notice)).x + 48f;
                GameUi.Banner(new Rect(w * 0.5f - width * 0.5f, h - 252f, width, 28f), _notice, GameUi.Bad);
                GUI.color = old;
            }

            ArtifactSkillBar(w, h);

            // Top left: the training's lesson, or the way to the help page.
            if (_training != null && _sim.Outcome == CombatOutcome.Ongoing) _training.Draw(w, h);
            else if (_training == null)
            {
                GameUi.Strip(new Rect(16f, 16f, 176f, 34f));
                GameUi.KeyHint(28f, 22f, "H", "Help");
                GUI.Label(new Rect(110f, 22f, 72f, 22f), $"{(int)_sim.Time / 60}:{(int)_sim.Time % 60:00}", GameUi.With(GameUi.Small, anchor: TextAnchor.MiddleRight));
            }
            // The developer's lines (F1): who set the Guardian up and with what, for checking the adaptive Guardian.
            if (_debugHud)
            {
                var info = new Rect(16f, _training != null ? h * 0.5f : 58f, 620f, 66f);
                GameUi.Strip(info);
                GUI.Label(new Rect(info.x + 10f, info.y + 4f, info.width - 20f, info.height - 8f),
                    $"{(accountLoop ? GameSession.Account?.Username : build.ToString())} (gear {_sim.Build.GearScore})   {_sim.Time:0.0}s\n" +
                    $"Guardian: {_sim.Setup}\n[{SetupLine()}]" +
                    (_spellTarget != null ? $"   Target: {_sim.FindLoreTarget(_spellTarget)?.Name ?? _sim.FindWeakPoint(_spellTarget)?.Name} ({_spellTarget})" : ""),
                    _logStyle);
            }
            // What just happened, bottom left.
            for (var i = 0; i < _log.Count; i++)
                GameUi.Shadow(new Rect(18f, h - 30f - (_log.Count - i) * 19f, 380f, 19f), _log[i], _logStyle, new Color(0.9f, 0.88f, 0.82f, 0.55f + 0.45f * (i + 1) / _log.Count));

            // The adaptive Guardian's opening line (GDD 6.4): shown at fight start, then fades.
            var showFor = _announcementUntil - Time.time;
            if (showFor > 0f && _fight != null && (_fight.Announcement != null || _planLine != null))
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(showFor));
                var quote = _fight.Announcement != null;
                var box = new Rect(w * 0.5f - 380f, h * 0.2f, 760f, 34f + (quote ? 62f : 0f) + (_planLine != null ? 52f : 0f));
                GameUi.Panel(box, 0.85f, GameUi.Gold);
                GUI.Label(new Rect(box.x, box.y + 8f, box.width, 20f), _planLine != null ? $"{_sim.Guardian.Name} has read your build" : _sim.Guardian.Name, _speaker);
                var y = box.y + 28f;
                if (quote)
                {
                    GUI.Label(new Rect(box.x + 24f, y, box.width - 48f, 62f), $"“{_fight.Announcement}”", GameUi.Quote);
                    y += 62f;
                }
                if (_planLine != null) GUI.Label(new Rect(box.x + 24f, y, box.width - 48f, 50f), _planLine, _resultBody);
                GUI.color = old;
            }

            if (_training != null && _training.BetweenParts)
            {
                // Between the training's two parts: no result, only word of what comes next.
                var box = new Rect(w * 0.5f - 380f, h * 0.2f, 760f, 96f);
                GameUi.Panel(box, 0.9f, GameUi.Gold);
                GUI.Label(new Rect(box.x, box.y + 12f, box.width, 36f), "The Echo falls to your blade", GameUi.With(GameUi.Title, size: 26, anchor: TextAnchor.MiddleCenter));
                GUI.Label(new Rect(box.x + 24f, box.y + 52f, box.width - 48f, 30f), "The ring calls it up again. Now the staff.", GameUi.With(GameUi.Label, size: 16, anchor: TextAnchor.MiddleCenter));
            }
            else if (_sim.Outcome != CombatOutcome.Ongoing) Result(w, h);

            if (_helpOpen)
            {
                GameUi.Veil(w, h, 0.6f);
                if (_frontEnd.DrawHelp(w, h, _skillKeys, inFight: true)) _helpOpen = false;
            }
        }

        /// <summary>The fight is over: the word, what was won, and the keys that lead on.</summary>
        void Result(float w, float h)
        {
            var won = _sim.Outcome == CombatOutcome.Win;
            GameUi.Veil(w, h, 0.45f);
            var box = new Rect(w * 0.5f - 380f, h * 0.5f - 140f, 760f, 250f);
            GameUi.Panel(box, 0.95f, won ? GameUi.Gold : GameUi.Bad);
            var word = _training != null ? "Training Complete" : won ? "Victory" : "Defeat";
            GUI.Label(new Rect(box.x, box.y + 18f, box.width, 76f), word, GameUi.With(GameUi.Big, size: _training != null ? 46 : 60, color: won ? GameUi.Gold : GameUi.Bad));
            GameUi.Fill(new Rect(box.center.x - 150f, box.y + 100f, 300f, 1f), GameUi.GoldDim);

            var closed = accountLoop && !Progress.IsUnlocked(Profile, guardianId);
            string body;
            if (_training != null)
                body = "You know how a fight goes. The Guardians hit harder, and each has a trick of its own.\n" +
                       "The dagger and the staff are both yours. <b>Which will you carry?</b> You can change it any time (I on the campus).";
            else if (won)
                body = (_xpLine != null ? _xpLine + "\n" : "") + (_reward != null ? $"{(_ending ? "The Origin Sage yields.  " : "")}<b>Reward:</b>  {_reward}\n" : "") +
                       (closed ? $"The dungeon rests for {Progress.RevisitAfter.TotalDays:0} days; then visit the landmark again." : "");
            else
                body = "The Guardian remembers this. Each defeat makes it a little easier on you.\nChange what you wear (I on the campus) and it will change its plan.";
            if (accountLoop && GameSession.SaveError != null) body += $"\nNot saved: {GameSession.SaveError}";
            GUI.Label(new Rect(box.x + 40f, box.y + 114f, box.width - 80f, 84f), body, _resultBody);

            var hints = new List<(string key, string what)>();
            var home = _hub != null ? "Back to campus" : "Quest list";
            if (_training != null)
            {
                hints.Add(("1", "The dagger, up close"));
                hints.Add(("2", "The staff, from afar"));
            }
            else
            {
                if (!closed) hints.Add(("R", "Fight again"));
                if (accountLoop) hints.Add(("Enter", home));
                else hints.Add(("B", $"Switch build (now {build})"));
                if (!closed && _debugHud) hints.Add(("M", $"Guardian mode (now {guardianMode})"));
            }
            var total = hints.Sum(k => GameUi.KeyHintWidth(k.key, k.what)) - 18f;
            var x = box.center.x - total * 0.5f;
            foreach (var (key, what) in hints) x += GameUi.KeyHint(x, box.yMax - 40f, key, what);
            GUI.Label(new Rect(box.xMax - 110f, box.y + 12f, 96f, 20f), $"{(int)_sim.Time / 60}:{(int)_sim.Time % 60:00}", GameUi.With(GameUi.Small, anchor: TextAnchor.MiddleRight));
        }

        /// <summary>Where this attempt's setup came from, for the info line.</summary>
        string SetupLine()
        {
            var failed = Progress.FailedAttempts(Profile, guardianId);
            var where = _fight.Source switch
            {
                SetupSource.Server when _fight.FallbackReason == nameof(FallbackReason.None) => $"adaptive, server {_fight.LatencyMs} ms",
                SetupSource.Server => $"server fell back: {_fight.FallbackReason}",
                SetupSource.LocalFallback => $"default, server not used: {_fight.FallbackReason}" +
                    (GameSession.Guardian.SessionFlagged ? " (session flagged)" : ""),
                _ => guardianMode == GuardianMode.Custom ? "custom" : "scripted default",
            };
            return $"{guardianMode}: {where}" + (_fight.Eased ? ", eased" : "") + $"   failed attempts {failed}";
        }

        /// <summary>
        /// The artifact skills she wears, stacked at the right edge, each with its picture and the button it is on.
        /// </summary>
        void ArtifactSkillBar(float w, float h)
        {
            _hudRects.Clear();
            var worn = Enumerable.Range(1, PlayerRules.SkillBarSize).Select(n => (SkillBarSlot)n).Where(slot => _sim.ArtifactAt(slot) != null).ToList();
            for (var i = 0; i < worn.Count; i++)
            {
                var slot = worn[i];
                var rect = new Rect(w - 226f, h * 0.5f - worn.Count * 31f + i * 62f, 210f, 56f);
                _hudRects.Add(rect);
                var artifact = _sim.ArtifactAt(slot);
                var cd = _sim.ArtifactSkillCooldownRemaining(slot);
                var ready = cd <= 0f && _sim.ArtifactSkillBlockReason(slot) == null;
                GameUi.Slot(rect, ready ? new Color(0.84f, 0.69f, 0.4f, 0.16f) : (Color?)null, empty: !ready);
                var icon = GameUi.Icon(artifact.Id);
                if (icon != null) GUI.DrawTexture(new Rect(rect.x + 6f, rect.y + 6f, 44f, 44f), icon, ScaleMode.ScaleToFit);
                GameUi.Key(new Rect(rect.x + 56f, rect.y + 7f, 22f, 18f), KeyOf(artifact.Id));
                GUI.Label(new Rect(rect.x + 56f, rect.y + 26f, rect.width - 62f, 26f), artifact.Name, GameUi.With(_nameSmall, anchor: TextAnchor.MiddleLeft));
                if (cd > 0f)
                {
                    GameUi.Fill(rect, new Color(0f, 0f, 0f, 0.5f), 6f);
                    GameUi.Shadow(new Rect(rect.x + 6f, rect.y + 6f, 44f, 44f), $"{cd:0}", _cooldown, GameUi.Text);
                }
            }
        }
    }
}
