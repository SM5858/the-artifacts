using System;
using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.Shared;
using UnityEngine;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// The PC screens around a fight (GDD 9): sign in, the quest list with each landmark's story card, and equipment.
    /// IMGUI, drawn by the combat scene at the 1280×720 reference size, in the game's one look (<see cref="GameUi"/>).
    /// It also holds what a first-time player is shown: the offer of the training fight, and the help page (H).
    /// </summary>
    public sealed class PcFrontEnd
    {
        /// <summary>None: no page is open, the campus hub is showing.</summary>
        enum Page { None, SignIn, Quests, Equipment, Stats, Skills, Ending, Help }

        readonly Action<string> _startFight;
        /// <summary>Starts the training fight (the welcome card's and the help page's button); null where there is none.</summary>
        readonly Action _startTraining;
        /// <summary>The campus hub is the home screen: closing a page goes back to it (otherwise to the quest list).</summary>
        readonly bool _hub;
        Page _page;
        string _username = "", _password = "", _status;
        bool _online, _busy;
        /// <summary>The Guardian whose story card is open after an unlock, or null.</summary>
        string _card;
        GUIStyle _label, _title, _wrap, _small, _faint, _tile, _bonus, _faintLabel, _wrapPlain, _cardTitle, _bigTitle, _centreBody;

        /// <param name="startFight">Called with a Guardian id when the player picks a quest.</param>
        public PcFrontEnd(Action<string> startFight, bool hub = false, Action startTraining = null)
        {
            _startFight = startFight;
            _startTraining = startTraining;
            _hub = hub;
            _online = Accounts.Online != null;
            _page = GameSession.SignedIn ? Home : Page.SignIn;
        }

        Page Home => _hub ? Page.None : Page.Quests;

        /// <summary>A page or the story card is open (with the hub, nothing is open while she walks the campus).</summary>
        public bool Open => _page != Page.None || _card != null || Welcoming;
        /// <summary>
        /// The welcome card is up: a new account, on its home screen, is offered the training fight (Progress.NeedsTutorial).
        /// </summary>
        public bool Welcoming => _startTraining != null && GameSession.SignedIn && !_busy && (_page == Page.None || _page == Page.Quests)
            && _card == null && Progress.NeedsTutorial(GameSession.Profile);

        /// <summary>The welcome card's first button (Enter): the training fight, with the blade and then with the staff.</summary>
        public void BeginTraining()
        {
            _page = Home;
            _startTraining?.Invoke();
        }

        /// <summary>The welcome card's second button (Esc): no training; it stays on the help page (H).</summary>
        public void SkipTraining()
        {
            if (Progress.FinishTutorial(GameSession.Profile)) SaveEquip(null);
        }

        /// <summary>
        /// The Guardian the player asked to be shown the way to (the quest list's button), or null: the campus draws
        /// an arrow toward its landmark and marks it on the map.
        /// </summary>
        public string Tracked { get; set; }

        /// <summary>The quest list's "Show the way" button, on the campus only: guide to this Guardian (or stop), and back to the campus.</summary>
        void GuideButton(Rect r, string guardianId)
        {
            if (!_hub) return;
            var on = Tracked == guardianId;
            if (!GameUi.Button(r, on ? "Stop guiding" : "Show the way")) return;
            Tracked = on ? null : guardianId;
            if (!on) _page = Page.None;
        }

        /// <summary>The help page (H): opens it, or closes it if it is open.</summary>
        public void ToggleHelp() => Toggle(Page.Help);
        public bool SigningIn => _page == Page.SignIn;

        public void ShowQuests() => _page = GameSession.SignedIn ? Page.Quests : Page.SignIn;
        public void ShowEquipment() => _page = GameSession.SignedIn ? Page.Equipment : Page.SignIn;
        /// <summary>The ending, shown after the boss is beaten; closing it goes back to the game, which goes on.</summary>
        public void ShowEnding() => _page = Page.Ending;
        /// <summary>The stats window (S on campus): opens it, or closes it if it is open.</summary>
        public void ToggleStats() => Toggle(Page.Stats);
        /// <summary>The skill window (K on campus): opens it, or closes it if it is open.</summary>
        public void ToggleSkills() => Toggle(Page.Skills);

        void Toggle(Page page)
        {
            if (!GameSession.SignedIn) return;
            _skillPressed = _skillDragging = null;
            _page = _page == page ? Home : page;
        }

        /// <summary>Back to the home screen (the hub or the quest list); the sign-in page stays until she signs in.</summary>
        public void Close()
        {
            if (_card != null) _card = null;
            else if (_page != Page.SignIn) _page = Home;
        }

        /// <summary>The simulated landmark visit (stands in for the mobile check-in): opens the dungeon and shows its story card.</summary>
        public void Visit(string guardianId) => SimulateVisit(guardianId);

        public void Draw(float w, float h)
        {
            _label ??= GameUi.Label;
            _title ??= GameUi.Title;
            _wrap ??= GameUi.WrapItalic;
            _small ??= GameUi.Small;
            _faint ??= GameUi.With(GameUi.SmallCenter, color: GameUi.Faint);
            _bonus ??= GameUi.With(GameUi.Bold, size: 15, color: GameUi.Good);
            _faintLabel ??= GameUi.SmallCenter;
            _wrapPlain ??= GameUi.Wrap;
            _tile ??= GameUi.With(GameUi.Tile, anchor: TextAnchor.UpperLeft);
            _cardTitle ??= GameUi.With(GameUi.Title, size: 22);
            _bigTitle ??= GameUi.With(GameUi.Title, size: 44, anchor: TextAnchor.MiddleCenter);
            _centreBody ??= GameUi.With(GameUi.Wrap, size: 17, anchor: TextAnchor.UpperCenter);

            var panel = new Rect(w * 0.5f - 420f, 40f, 840f, h - 80f);
            if (_page == Page.None)
            {
                if (_card != null) StoryCard(w, h);
                else if (Welcoming) WelcomeCard(w, h);
                if (_status != null || GameSession.SaveError != null) StatusLine(w, 150f);
                return;
            }
            // On campus the equipment page leaves the left of the screen to the character.
            // The stats and skill windows also lie over the campus, which stays in view.
            if (!(_hub && (_page == Page.Equipment || _page == Page.Stats || _page == Page.Skills)))
                GameUi.Veil(w, h, _page == Page.SignIn ? 0.55f : 0.8f);
            GUI.enabled = !_busy;
            switch (_page)
            {
                case Page.SignIn: SignIn(w, h); break;
                case Page.Quests: Quests(panel); break;
                case Page.Equipment: Equipment(new Rect(0f, 0f, w, h)); break;
                case Page.Stats: StatsPage(); break;
                case Page.Skills: SkillsPage(new Rect(0f, 0f, w, h)); break;
                case Page.Ending: Ending(w, h); break;
                case Page.Help: if (DrawHelp(w, h, Progress.SkillKeys(GameSession.Profile), inFight: false)) _page = Home; break;
            }
            GUI.enabled = true;
            if (_card != null) StoryCard(w, h);
            else if (Welcoming) WelcomeCard(w, h);

            if (_busy || _status != null || GameSession.SaveError != null) StatusLine(w, h - 34f);
        }

        /// <summary>What went wrong (a refused equip, a failed save, a wrong password), on a strip of its own.</summary>
        void StatusLine(float w, float y)
        {
            var failed = GameSession.SaveError != null;
            var text = _busy ? "Working..." : failed ? $"Not saved: {GameSession.SaveError}" : _status;
            if (text == null) return;
            var width = Mathf.Min(w - 40f, GameUi.Center.CalcSize(new GUIContent(text)).x + 48f);
            GameUi.Banner(new Rect(w * 0.5f - width * 0.5f, y, width, 28f), text, _busy ? GameUi.Blue : GameUi.Bad);
        }

        // ---------------- Welcome and help (for a first-time player) ----------------

        /// <summary>Shown once to a new account: the offer of the training fight [DECIDED 2026-12-03 by the student].</summary>
        void WelcomeCard(float w, float h)
        {
            GameUi.Veil(w, h, 0.55f);
            var r = new Rect(w * 0.5f - 340f, h * 0.5f - 190f, 680f, 380f);
            GameUi.Panel(r, 0.97f, GameUi.Gold);
            GUI.Label(new Rect(r.x, r.y + 22f, r.width, 44f), "Welcome, Traveler", GameUi.With(_bigTitle, size: 34));
            GameUi.Fill(new Rect(r.x + 60f, r.y + 72f, r.width - 120f, 1f), GameUi.GoldDim);
            GUI.Label(new Rect(r.x + 44f, r.y + 90f, r.width - 88f, 150f),
                "The ring on your hand wakes the Guardians of this campus. Each one guards an artifact, and each one " +
                "studies whoever comes to take it.\n\n" +
                "Before you face one, the ring can call up an echo of the Lion to practise on, and lend you its weapons: " +
                "first a <b>blade</b>, to fight up close, then a <b>staff</b>, to fight from afar. Finish the training and both " +
                "are yours, and you choose which to carry. It takes about five minutes, and stays on the help page (H).", _centreBody);
            if (GameUi.Button(new Rect(r.center.x - 230f, r.yMax - 70f, 250f, 44f), "Start the training   (Enter)", primary: true)) BeginTraining();
            if (GameUi.Button(new Rect(r.center.x + 40f, r.yMax - 70f, 190f, 44f), "Skip   (Esc)")) SkipTraining();
        }

        static readonly (string id, string name)[] HelpSkills =
        {
            (nameof(Ability.DoubleStrike), "Double Strike: two quick cuts"),
            (nameof(Ability.Evade), "Evade: dash through an attack"),
            (nameof(Ability.Lunge), "Lunge: leap onto the Guardian"),
            (nameof(Ability.UltimateSlash), "Ultimate Slash: only while it glows green"),
            (nameof(Ability.LightningBolt), "Lightning: a burst around you"),
            (nameof(Ability.FireBolt), "Fire Bolt: hold, aim with the mouse, release"),
            (nameof(Ability.FrostField), "Frost Field: hold, mark the ground, release; it slows the Guardian"),
            (nameof(Ability.Repel), "Repel: throws a Guardian near you back"),
        };

        /// <summary>
        /// The help page (H, on the campus and in a fight): the keys, and how a fight works. The skill keys shown are
        /// the player's own layout. Returns true when its Close button was pressed.
        /// </summary>
        public bool DrawHelp(float w, float h, string[] skillKeys, bool inFight)
        {
            var r = new Rect(w * 0.5f - 540f, h * 0.5f - 320f, 1080f, 640f);
            GameUi.Panel(r, 0.97f);
            GameUi.Header(r, "How to Play");
            var close = GameUi.Button(new Rect(r.xMax - 156f, r.y + 14f, 136f, 32f), inFight ? "Resume   (H)" : "Close   (H)");
            if (!inFight && _startTraining != null)
            {
                if (GameUi.Button(new Rect(r.xMax - 322f, r.y + 14f, 156f, 32f), "Training")) BeginTraining();
            }
            var heading = _cardTitle;
            float x = r.x + 28f, y = r.y + 70f;
            void Head(string text)
            {
                GUI.Label(new Rect(x, y, 480f, 28f), text, heading);
                y += 34f;
            }
            void Row(string key, string what)
            {
                var kw = Mathf.Max(30f, 14f + key.Length * 9f);
                GameUi.Key(new Rect(x, y, kw, 22f), key);
                GUI.Label(new Rect(x + Mathf.Max(kw + 10f, 150f), y - 1f, 340f, 24f), what, _label);
                y += 28f;
            }

            Head("On the campus");
            Row("Arrow keys", "Walk");
            Row("Right-drag", "Turn the camera (or Option + drag); the wheel zooms");
            Row("Enter", "Challenge the Guardian at a pillar of light");
            Row("Q W E R…", "East of the campus (College Walk's east end): hunt the faded for experience, with your skills and auto-attack (A)");
            Row("I", "Equipment: drag an item onto its slot");
            Row("K", "Skills: choose which button casts which skill");
            Row("S", "Stats");
            Row("Tab", "Quests: every Guardian, its story, and Show the way");
            Row("M", "Map of the campus");
            y += 10f;
            Head("In a fight");
            Row("Arrow keys", "Move (or hold the mouse button on the floor)");
            Row("A", "Auto-attack on or off");
            Row("Left-click", "Aim at a weak point or an object; Esc clears it");

            x = r.x + 560f;
            y = r.y + 70f;
            Head("Your skills");
            foreach (var (id, name) in HelpSkills)
            {
                var i = Array.IndexOf(skillKeys, id);
                Row(i < 0 ? "-" : Progress.SkillButtonNames[i], name);
            }
            y += 10f;
            Head("How a fight works");
            var tips = new[]
            {
                "<b>Red on the floor</b> is where the Guardian's attack will land. Walk out of it, or Evade through it.",
                "<b>After its attack the Guardian glows green</b>: it is open. Your hits crit more, and Ultimate Slash works only then.",
                "<b>Skills have cooldowns</b>, and spells cost MP (the blue bar), which comes back with time.",
                "<b>The Guardian prepares for you</b>: it looks at what you wear and how often you have failed. Change your gear and it changes its plan.",
                "<b>A win gives you one of its artifacts.</b> Wear it (I) to grow stronger and to gain its skill.",
            };
            foreach (var tip in tips)
            {
                var height = _wrapPlain.CalcHeight(new GUIContent(tip), 470f);
                GameUi.Fill(new Rect(x, y + 7f, 5f, 5f), GameUi.Gold, 2.5f);
                GUI.Label(new Rect(x + 16f, y, 470f, height), tip, _wrapPlain);
                y += height + 8f;
            }
            return close;
        }

        // ---------------- Sign in ----------------

        void SignIn(float w, float h)
        {
            var r = new Rect(w * 0.5f - 230f, h * 0.5f - 235f, 460f, 470f);
            GameUi.Panel(r, 0.96f, GameUi.Gold);
            GUI.Label(new Rect(r.x, r.y + 26f, r.width, 54f), "The Artifacts", _bigTitle);
            GUI.Label(new Rect(r.x, r.y + 82f, r.width, 22f), "Sign in with the account you use in the mobile game.", _faintLabel);
            GameUi.Fill(new Rect(r.x + 50f, r.y + 116f, r.width - 100f, 1f), GameUi.GoldDim);
            float x = r.x + 50f, width = r.width - 100f, y = r.y + 134f;
            GUI.Label(new Rect(x, y, width, 22f), "Username", _small);
            _username = GameUi.TextField(new Rect(x, y + 24f, width, 34f), _username, AccountRules.MaxUsername);
            GUI.Label(new Rect(x, y + 70f, width, 22f), "Password", _small);
            _password = GameUi.TextField(new Rect(x, y + 94f, width, 34f), _password, AccountRules.MaxPassword, password: true);
            if (Accounts.Online != null)
                _online = GameUi.Toggle(new Rect(x, y + 142f, width, 28f), _online, _online ? "Online account (Unity)" : "Offline account (this computer only)");
            else
                GUI.Label(new Rect(x, y + 142f, width, 28f), "Offline accounts only (this computer).", _small);
            if (GameUi.Button(new Rect(x, y + 190f, width * 0.5f - 6f, 42f), "Sign in", primary: true)) SubmitAsync(create: false);
            if (GameUi.Button(new Rect(x + width * 0.5f + 6f, y + 190f, width * 0.5f - 6f, 42f), "Create account")) SubmitAsync(create: true);
            GUI.Label(new Rect(x, y + 246f, width, 40f), "New here? Type a name and a password, then Create account.", GameUi.With(_faintLabel, size: 13));
        }

        async void SubmitAsync(bool create)
        {
            var account = _online && Accounts.Online != null ? Accounts.Online : Accounts.Offline;
            _busy = true;
            _status = null;
            try
            {
                await GameSession.SignInAsync(account, _username.Trim(), _password, create);
                _password = "";
                _page = Home;
                if (create) await GameSession.SaveAsync();
            }
            catch (AccountException e) { _status = e.Message; }
            catch (Exception e) { _status = $"Sign-in failed: {e.Message}"; }
            finally { _busy = false; }
        }

        // ---------------- Ending ----------------

        /// <summary>The course build's ending [DECIDED 2026-12-01 by the student: beating the Origin Sage ends the story].</summary>
        void Ending(float w, float h)
        {
            GameUi.Veil(w, h, 0.94f);
            var column = new Rect(w * 0.5f - 360f, h * 0.5f - 250f, 720f, 500f);
            var centredTitle = _bigTitle;
            var body = _centreBody;
            GUI.Label(new Rect(column.x, column.y, column.width, 48f), "The Ring Is Yours", centredTitle);
            GUI.Label(new Rect(column.x, column.y + 70f, column.width, 240f),
                "The Origin Sage lowers his staff.\n\n" +
                "\"Every artifact you carry began with me, and the ring before all of them. I gave it away long ago, " +
                "to see what a traveler would make of it. You calmed the scholar, the lion and the keeper, and you did " +
                "not turn from me. I have my answer.\"\n\n" +
                "He fades into the stone of the plaza. The ring is warm on your hand, and for the first time it is " +
                "wholly yours. There are other cities, and other places that remember.", body);
            GameUi.Fill(new Rect(column.center.x - 120f, column.y + 322f, 240f, 1f), GameUi.GoldDim);
            GUI.Label(new Rect(column.x, column.y + 336f, column.width, 30f), "The Artifacts", GameUi.With(_bigTitle, size: 24));
            GUI.Label(new Rect(column.x, column.y + 368f, column.width, 30f), "Thank you for playing. The Guardians will return, and so can you.", body);
            if (GameUi.Button(new Rect(w * 0.5f - 120f, column.y + 420f, 240f, 44f), _hub ? "Back to campus   (Esc)" : "Continue   (Esc)", primary: true)) _page = Home;
        }

        // ---------------- Quests ----------------

        void Quests(Rect panel)
        {
            var profile = GameSession.Profile;
            var build = Progress.Build(profile);
            GUI.Label(new Rect(panel.x, panel.y - 6f, 300f, 40f), "Quests", _title);
            GUI.Label(new Rect(panel.x, panel.y + 36f, 600f, 22f),
                $"{GameSession.Account.Username} ({(GameSession.Account.IsOnline ? "online" : "offline")})   gear score {build.GearScore}   " +
                $"{profile.UnlockedGuardians.Count}/{PrototypeContent.Guardians.Count} dungeons open", _small);
            if (_hub && GameUi.Button(new Rect(panel.xMax - 404f, panel.y + 2f, 136f, 32f), "Campus   (Esc)")) _page = Page.None;
            if (GameUi.Button(new Rect(panel.xMax - 260f, panel.y + 2f, 126f, 32f), "Equipment")) _page = Page.Equipment;
            if (GameUi.Button(new Rect(panel.xMax - 126f, panel.y + 2f, 126f, 32f), "Sign out"))
            {
                GameSession.SignOut();
                _page = Page.SignIn;
                return;
            }

            var y = panel.y + 72f;
            foreach (var g in PrototypeContent.Guardians)
            {
                var box = new Rect(panel.x, y, panel.width, 132f);
                var state = Progress.State(profile, g.Id, DateTime.UtcNow);
                var unlocked = state == DungeonState.Open;
                GameUi.Panel(box, unlocked ? 0.95f : 0.8f, unlocked ? GameUi.Gold : new Color(1f, 1f, 1f, 0.12f));
                // On the campus: the way to its landmark, whatever its state (a locked one is opened by going there).
                GuideButton(new Rect(box.xMax - (unlocked ? 290f : 160f), box.y + 66f, 140f, 44f), g.Id);
                var textWidth = box.width - (_hub ? unlocked ? 330f : 200f : 180f);
                GUI.Label(new Rect(box.x + 14f, box.y + 6f, 600f, 30f), g.Name, _cardTitle);
                GUI.Label(new Rect(box.x + 14f, box.y + 6f, box.width - 28f, 30f), g.Landmark, GameUi.With(_small, anchor: TextAnchor.MiddleRight));
                if (unlocked)
                {
                    var record = Progress.Record(profile, g.Id);
                    GUI.Label(new Rect(box.x + 14f, box.y + 38f, 600f, 20f),
                        $"Unlocked   wins {record.Wins}   failed attempts since last win {record.FailedSinceWin}   " +
                        (g.LootPool.Count > 0 ? $"drops: {string.Join(", ", g.LootPool.Select(id => PrototypeContent.Artifact(id).Name))}" : "the last fight"), _small);
                    GUI.Label(new Rect(box.x + 14f, box.y + 62f, textWidth, 80f), g.StoryCard, _wrap);
                    if (GameUi.Button(new Rect(box.xMax - 140f, box.y + 66f, 120f, 44f), "Fight", primary: true)) _startFight(g.Id);
                }
                else if (state == DungeonState.Resting)
                {
                    var wait = Progress.ReopensAt(profile, g.Id).Value - DateTime.UtcNow;
                    GUI.Label(new Rect(box.x + 14f, box.y + 44f, box.width - 200f, 40f),
                        $"Beaten. The Guardian rests; visit the {g.Landmark} again in {wait.Days} d {wait.Hours} h to challenge it again.", _label);
                }
                else if (g.Boss)
                {
                    GUI.Label(new Rect(box.x + 14f, box.y + 44f, box.width - 200f, 40f), $"{g.Name} sleeps. Beat every Guardian to wake him.", _label);
                }
                else
                {
                    GUI.Label(new Rect(box.x + 14f, box.y + 44f, box.width - 200f, 40f),
                        state == DungeonState.Revisit
                            ? $"The Guardian has returned. Visit the {g.Landmark} in the mobile game to challenge it again."
                            : $"Locked. Visit the {g.Landmark} in the mobile game to open this dungeon.", _label);
                    // Stands in for the mobile game's check-in until it exists (GDD 6.1 first cut).
                    if (GameUi.Button(new Rect(box.xMax - (_hub ? 340f : 190f), box.y + 66f, 170f, 44f), "Simulate visit (dev)")) SimulateVisit(g.Id);
                }
                y += 140f;
            }
        }

        async void SimulateVisit(string guardianId)
        {
            Progress.CheckIn(GameSession.Profile, guardianId, "simulated", DateTime.UtcNow);
            Debug.Log($"check_in user={GameSession.Account.Username} guardian={guardianId} source=simulated");
            _card = guardianId;
            _busy = true;
            try { await GameSession.SaveAsync(); }
            finally { _busy = false; }
        }

        /// <summary>The card shown on an unlock (GDD 6.7): the place's story, which carries the hint to its mechanic.</summary>
        void StoryCard(float w, float h)
        {
            var g = PrototypeContent.GuardianById(_card);
            var rect = new Rect(w * 0.5f - 300f, h * 0.5f - 150f, 600f, 300f);
            GameUi.Veil(w, h, 0.5f);
            GameUi.Panel(rect, 0.97f, GameUi.Gold);
            GameUi.Header(rect, "Dungeon Unlocked");
            GUI.Label(new Rect(rect.x + 24f, rect.y + 62f, 552f, 26f), $"{g.Landmark}: {g.Name}", GameUi.Bold);
            GUI.Label(new Rect(rect.x + 24f, rect.y + 96f, 552f, 140f), g.StoryCard, _wrap);
            if (GameUi.Button(new Rect(rect.xMax - 144f, rect.yMax - 54f, 120f, 38f), "OK", primary: true)) _card = null;
        }

        // ---------------- Equipment ----------------

        // Equipment [DECIDED 2026-11-28]: the character in the middle-left (the campus camera frames her there) with her
        // stats above-left of her, the slots top right laid out where each is worn, the unequipped artifacts bottom
        // right as pictures; drag an artifact onto a slot to equip it, out of its slot to take it off; click one for
        // its stats and effect.
        static readonly (ArtifactSlot slot, int index, string label, int col, int row)[] Slots =
        {
            (ArtifactSlot.Trinket, 0, "Trinket", 0, 0), (ArtifactSlot.Helm, 0, "Helm", 1, 0), (ArtifactSlot.Trinket, 1, "Trinket", 2, 0),
            (ArtifactSlot.LeftHand, 0, "Off hand", 0, 1), (ArtifactSlot.Armor, 0, "Armor", 1, 1), (ArtifactSlot.RightHand, 0, "Main hand", 2, 1),
            (ArtifactSlot.Gloves, 0, "Gloves", 0, 2), (ArtifactSlot.Boots, 0, "Boots", 1, 2),
        };
        const float SlotSize = 84f, BagSize = 76f, Gap = 10f, DragStart = 6f;
        static readonly (StatKind stat, string name)[] Stats =
        {
            (StatKind.Hp, "HP"), (StatKind.Mp, "MP"), (StatKind.Strength, "Strength"), (StatKind.Intelligence, "Intelligence"),
            (StatKind.Agility, "Agility"), (StatKind.Def, "Defense"), (StatKind.Res, "Resistance"), (StatKind.Precision, "Precision"),
            (StatKind.Speed, "Speed"),
        };
        /// <summary>The artifact under the pressed mouse button, before it moves far enough to become a drag.</summary>
        string _pressed;
        bool _pressedFromSlot;
        Vector2 _pressedAt, _dragOffset;
        /// <summary>The artifact being dragged; null when nothing is.</summary>
        string _dragging;
        bool _dragFromSlot;
        /// <summary>The artifact whose details are shown in a popup (clicked), or null.</summary>
        string _popup;

        /// <summary>True while the equipment page is open (the campus frames the character for it).</summary>
        public bool ShowingEquipment => _page == Page.Equipment;

        void Equipment(Rect screen)
        {
            var profile = GameSession.Profile;
            var build = Progress.Build(profile);
            var e = Event.current;
            StatsWindow(new Rect(20f, 20f, 270f, 300f), build);

            var panel = _hub ? new Rect(screen.xMax - 480f, 20f, 460f, screen.height - 40f) : new Rect(screen.center.x - 130f, 20f, 460f, screen.height - 40f);
            GameUi.Panel(panel, 0.9f);
            GameUi.Header(panel, "Equipment");
            if (GameUi.Button(new Rect(panel.xMax - 156f, panel.y + 14f, 136f, 32f), _hub ? "Campus   (Esc)" : "Back")) _page = Home;

            // Slots, laid out like the body: helm on top, hands either side of the armor, boots below.
            var dollLeft = panel.center.x - (3f * SlotSize + 2f * Gap * 2f) * 0.5f;
            var slotRects = new List<(Rect rect, ArtifactSlot slot, int index, string id)>();
            var dragged = _dragging != null ? PrototypeContent.Artifact(_dragging) : null;
            foreach (var (slot, index, label, col, row) in Slots)
            {
                var box = new Rect(dollLeft + col * (SlotSize + Gap * 2f), panel.y + 86f + row * (SlotSize + 26f), SlotSize, SlotSize);
                var inSlot = profile.Equipped.Where(id => Progress.SlotOf(profile, id) == slot).ToList();
                var id = index < inSlot.Count ? inSlot[index] : null;
                GUI.Label(new Rect(box.x - 10f, box.y - 19f, box.width + 20f, 18f), label, _faintLabel);
                var hint = dragged == null ? (Color?)null : dragged.Slot == slot || (dragged.CanOffHand && slot == ArtifactSlot.LeftHand) ? new Color(0.2f, 0.6f, 0.28f, 0.55f) : new Color(0.4f, 0.08f, 0.08f, 0.35f);
                GameUi.Slot(box, hint, empty: id == null && hint == null);
                if (id != null && !(_dragFromSlot && _dragging == id)) IconTile(box, PrototypeContent.Artifact(id));
                slotRects.Add((box, slot, index, id));
            }

            // The bag: owned artifacts not worn, as pictures.
            var bagTop = panel.y + 86f + 3f * (SlotSize + 26f) - 8f;
            GUI.Label(new Rect(panel.x + 20f, bagTop, 60f, 22f), "Bag", GameUi.Bold);
            GUI.Label(new Rect(panel.x + 60f, bagTop, panel.width - 80f, 22f), "Drag onto a slot to wear, off a slot to remove. Click for details.", GameUi.With(_small, anchor: TextAnchor.MiddleRight));
            var bag = new Rect(panel.x + 16f, bagTop + 26f, panel.width - 32f, panel.yMax - bagTop - 42f);
            GameUi.Inset(bag);
            var loose = profile.Artifacts.Where(a => !profile.Equipped.Contains(a.Id)).ToList();
            if (profile.Artifacts.Count == 0) GUI.Label(bag, "No artifacts yet. Beat a Guardian to earn one.", _faint);
            var perRow = Mathf.Max(1, Mathf.FloorToInt((bag.width - 8f) / (BagSize + Gap)));
            var tiles = new List<(Rect rect, string id)>();
            for (var i = 0; i < loose.Count; i++)
            {
                var rect = new Rect(bag.x + 8f + (i % perRow) * (BagSize + Gap), bag.y + 8f + (i / perRow) * (BagSize + Gap), BagSize, BagSize);
                GameUi.Slot(rect);
                if (!(!_dragFromSlot && _dragging == loose[i].Id)) IconTile(rect, PrototypeContent.Artifact(loose[i].Id), loose[i].Count);
                tiles.Add((rect, loose[i].Id));
            }

            if (_popup != null) Popup(screen, PrototypeContent.Artifact(_popup), e);
            if (_busy) return;

            // Press, then either drag (moved a little) or click (released in place: details).
            if (e.type == EventType.MouseDown && e.button == 0 && _popup == null)
            {
                foreach (var t in tiles) if (t.rect.Contains(e.mousePosition)) Press(t.id, false, t.rect, e);
                foreach (var t in slotRects) if (t.id != null && t.rect.Contains(e.mousePosition)) Press(t.id, true, t.rect, e);
            }
            else if (e.type == EventType.MouseDrag && _pressed != null)
            {
                if (_dragging == null && (e.mousePosition - _pressedAt).magnitude > DragStart)
                {
                    _dragging = _pressed;
                    _dragFromSlot = _pressedFromSlot;
                }
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _pressed != null)
            {
                var id = _pressed;
                var wasDrag = _dragging != null;
                var fromSlot = _dragFromSlot;
                _pressed = _dragging = null;
                e.Use();
                if (!wasDrag)
                {
                    _popup = id;
                    return;
                }
                foreach (var t in slotRects)
                    if (t.rect.Contains(e.mousePosition))
                    {
                        if (t.id != id) SaveEquip(Progress.EquipAt(profile, id, t.slot, t.index));
                        return;
                    }
                if (fromSlot) SaveEquip(Progress.Unequip(profile, id));
            }
            if (_dragging != null)
            {
                var r = new Rect(e.mousePosition.x - _dragOffset.x, e.mousePosition.y - _dragOffset.y, BagSize, BagSize);
                GameUi.Slot(r, new Color(0.5f, 0.4f, 0.15f, 0.35f));
                IconTile(r, PrototypeContent.Artifact(_dragging));
            }
        }

        void Press(string id, bool fromSlot, Rect rect, Event e)
        {
            _pressed = id;
            _pressedFromSlot = fromSlot;
            _pressedAt = e.mousePosition;
            _dragOffset = new Vector2(BagSize * 0.5f, BagSize * 0.5f);
            _status = null;
            e.Use();
        }

        // ---------------- Stats window (S) ----------------

        void StatsPage()
        {
            var r = new Rect(20f, 20f, 270f, 348f);
            StatsWindow(r, Progress.Build(GameSession.Profile));
            GameUi.KeyHint(r.x + 16f, r.yMax - 32f, "S", "Close");
        }

        // ---------------- Skill window (K) ----------------

        // Skills [DECIDED 2026-11-30 by the student]: the ten skill buttons with the skill on each. Drag a skill onto
        // another button to cast it from there in the next fight; the skill that was on that button takes the one it
        // came from. Her abilities and her equipped artifacts' skills share the same buttons.
        static readonly Dictionary<string, (string name, string text)> AbilityText = new Dictionary<string, (string, string)>
        {
            [nameof(Ability.DoubleStrike)] = ("Double Strike", "Two quick cuts."),
            [nameof(Ability.Evade)] = ("Evade", "A dash that carries her through an attack, and out of a slow or a root."),
            [nameof(Ability.Lunge)] = ("Lunge", "A leap onto the Guardian and a downward cut."),
            [nameof(Ability.UltimateSlash)] = ("Ultimate Slash", "A storm of blows. Only while the Guardian is open after its attack (it glows green)."),
            [nameof(Ability.LightningBolt)] = ("Lightning Bolt", "A burst of lightning around her (7 m). Costs MP."),
            [nameof(Ability.FireBolt)] = ("Fire Bolt", "Hold the button, aim with the mouse, release: a strong fireball in a straight line. Costs MP."),
            [nameof(Ability.FrostField)] = ("Frost Field", "Hold the button, mark a spot with the mouse, release: the ground there freezes for five seconds, and a Guardian on it walks at under a third of its speed. No damage: it keeps the Guardian off her, or under a meteor. Costs MP."),
            [nameof(Ability.Repel)] = ("Repel", "A burst of force: a Guardian within 6 m of her is thrown 9 m back. No damage. Not while it is winding up a skill, or bound. Costs MP."),
            [nameof(Ability.Meteor)] = ("Meteor", "Hold the button, mark a spot with the mouse, release: two seconds later a meteor falls there. A very heavy blow of fire if the Guardian is still in the circle, nothing if it has walked out; the ground then burns. Costs much MP."),
        };
        // The passive skill [DECIDED 2026-12-06 by the student]: one at a time, chosen here.
        static readonly Dictionary<PassiveSkill, (string name, string text)> PassiveText = new Dictionary<PassiveSkill, (string, string)>
        {
            [PassiveSkill.Meditation] = ("Meditation", "Mana comes back half as fast again: her own and what her items regenerate. For a caster."),
            [PassiveSkill.ManaVamp] = ("Mana Vamp", "Each melee hit that lands gives 4 MP (an auto-attack, Double Strike's cuts, Lunge; not Ultimate Slash's blows). For one who fights with blade and spell."),
            [PassiveSkill.Momentum] = ("Momentum", "Each melee hit that lands takes half a second off every cooldown that is running, except an ultimate's. For a fighter."),
        };
        const float KeyTile = 104f;
        /// <summary>The skill under the pressed mouse button, and the one being dragged (after it moved a little).</summary>
        string _skillPressed, _skillDragging;
        Vector2 _skillPressedAt;

        /// <summary>How many skills that are on no button the skill window shows.</summary>
        const int OffShown = 3;

        void SkillsPage(Rect screen)
        {
            var profile = GameSession.Profile;
            var keys = Progress.SkillKeys(profile);
            var e = Event.current;
            var panel = new Rect(screen.center.x - 360f, screen.center.y - 300f, 720f, 600f);
            GameUi.Panel(panel, 0.94f);
            GameUi.Header(panel, "Skills");
            if (GameUi.Button(new Rect(panel.xMax - 156f, panel.y + 14f, 136f, 32f), _hub ? "Campus   (Esc)" : "Back")) _page = Home;
            GUI.Label(new Rect(panel.x + 20f, panel.y + 56f, panel.width - 40f, 22f),
                "Drag a skill onto a button: your own on Q W E T F, one ultimate on R, an item's on 1 to 4. A skill dropped on a full button replaces it.", _small);

            var left = panel.center.x - (6f * KeyTile + 5f * Gap) * 0.5f;
            var tiles = new Rect[keys.Length];
            string hovered = null;
            for (var i = 0; i < keys.Length; i++)
            {
                var r = new Rect(left + (i % 6) * (KeyTile + Gap), panel.y + 84f + (i / 6) * (KeyTile + Gap + 6f), KeyTile, KeyTile);
                tiles[i] = r;
                var over = r.Contains(e.mousePosition);
                var target = _skillDragging != null && over;
                // R takes only an ultimate: a drop that would leave another skill there shows red and is refused.
                var refused = target && Progress.ButtonRefusal(_skillDragging, i) != null;
                GameUi.Slot(r, refused ? new Color(0.7f, 0.2f, 0.2f, 0.55f) : target ? new Color(0.2f, 0.6f, 0.28f, 0.55f)
                    : i == Progress.UltimateButton ? new Color(0.5f, 0.4f, 0.15f, 0.3f) : (Color?)null, empty: keys[i] == null && !target);
                if (keys[i] != null && keys[i] != _skillDragging) SkillTile(r, keys[i]);
                // The key cap, top left.
                GameUi.Key(new Rect(r.x + 5f, r.y + 5f, 24f, 20f), Progress.SkillButtonNames[i]);
                if (i == Progress.UltimateButton)
                    GUI.Label(new Rect(r.x + 32f, r.y + 5f, r.width - 38f, 20f), "Ultimate", GameUi.With(_small, size: 12, color: GameUi.Gold, anchor: TextAnchor.MiddleRight));
                if (over && keys[i] != null) hovered = keys[i];
            }

            // Under the buttons: the skills on no button (the ultimate she has not chosen), and her passive skill.
            var rowY = panel.y + 84f + 2f * (KeyTile + Gap + 6f) + 22f;
            // Three fit (she has three more abilities than buttons: with the first layout Frost Field, Repel and Meteor,
            // of which only two were shown until 2026-12-14, so Meteor could not be chosen); an ultimate comes first.
            var off = Progress.SkillsOff(profile).OrderBy(id => Progress.IsUltimate(id) ? 0 : 1).ToList();
            GUI.Label(new Rect(left, rowY - 22f, OffShown * KeyTile + (OffShown - 1) * Gap, 20f),
                off.Count > OffShown ? $"Not on a button (+{off.Count - OffShown} more: free a button to see them)" : "Not on a button", _small);
            var offTiles = new Rect[System.Math.Min(off.Count, OffShown)];
            for (var j = 0; j < offTiles.Length; j++)
            {
                var r = offTiles[j] = new Rect(left + j * (KeyTile + Gap), rowY, KeyTile, KeyTile);
                GameUi.Slot(r, Progress.IsUltimate(off[j]) ? new Color(0.5f, 0.4f, 0.15f, 0.3f) : (Color?)null);
                if (off[j] != _skillDragging) SkillTile(r, off[j]);
                if (Progress.IsUltimate(off[j]))
                    GUI.Label(new Rect(r.x + 6f, r.y + 5f, r.width - 12f, 20f), "Ultimate", GameUi.With(_small, size: 12, color: GameUi.Gold, anchor: TextAnchor.MiddleRight));
                if (r.Contains(e.mousePosition)) hovered = off[j];
            }
            if (off.Count == 0) GUI.Label(new Rect(left, rowY + 40f, OffShown * KeyTile + (OffShown - 1) * Gap, 20f), "Every skill has a button.", _faint);
            var passiveLeft = left + OffShown * (KeyTile + Gap) + 14f;
            var passiveWidth = (left + 6f * KeyTile + 5f * Gap - passiveLeft - 2f * Gap) / 3f;
            var chosen = Progress.Passive(profile);
            PassiveSkill? hoveredPassive = null;
            GUI.Label(new Rect(passiveLeft, rowY - 22f, 3f * passiveWidth + 2f * Gap, 20f), "Passive (click to choose one)", _small);
            for (var j = 0; j < Progress.Passives.Count; j++)
            {
                var passive = Progress.Passives[j];
                var r = new Rect(passiveLeft + j * (passiveWidth + Gap), rowY, passiveWidth, KeyTile);
                var on = passive == chosen;
                GameUi.Slot(r, on ? new Color(0.5f, 0.4f, 0.15f, 0.55f) : (Color?)null, empty: !on);
                GUI.Label(new Rect(r.x + 6f, r.y + 30f, r.width - 12f, r.height - 60f), PassiveText[passive].name, GameUi.Tile);
                if (on) GUI.Label(new Rect(r.x + 6f, r.yMax - 26f, r.width - 12f, 20f), "chosen", GameUi.With(_small, size: 12, color: GameUi.Gold, anchor: TextAnchor.MiddleCenter));
                if (r.Contains(e.mousePosition)) hoveredPassive = passive;
                if (!_busy && _skillDragging == null && e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
                {
                    Progress.SetPassive(profile, on ? PassiveSkill.None : passive);
                    e.Use();
                    SaveEquip(null);
                }
            }

            // What the skill under the cursor (or in hand) does.
            var shown = _skillDragging ?? hovered;
            var info = new Rect(panel.x + 16f, rowY + KeyTile + 12f, panel.width - 32f, 96f);
            GameUi.Inset(info);
            if (shown == null && hoveredPassive is PassiveSkill described)
            {
                GUI.Label(new Rect(info.x + 12f, info.y + 8f, info.width - 24f, 24f), PassiveText[described].name + "  ·  Passive", GameUi.Bold);
                GUI.Label(new Rect(info.x + 12f, info.y + 34f, info.width - 24f, 56f), PassiveText[described].text, _wrapPlain);
            }
            else if (shown != null)
            {
                var (name, text) = SkillText(shown);
                GUI.Label(new Rect(info.x + 12f, info.y + 8f, info.width - 24f, 24f), Progress.IsUltimate(shown) ? name + "  ·  Ultimate (goes on R)" : name, GameUi.Bold);
                GUI.Label(new Rect(info.x + 12f, info.y + 34f, info.width - 24f, 56f), text, _wrapPlain);
            }
            else GUI.Label(info, "Point at a skill to see what it does.", _faint);
            var hx = panel.x + 20f;
            hx += GameUi.KeyHint(hx, panel.yMax - 32f, "K", "Close");
            GameUi.KeyHint(hx, panel.yMax - 32f, "A", "Auto-attack on or off in a fight (not a skill button)");
            if (_busy) return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                for (var i = 0; i < tiles.Length; i++)
                    if (keys[i] != null && tiles[i].Contains(e.mousePosition))
                    {
                        _skillPressed = keys[i];
                        _skillPressedAt = e.mousePosition;
                        _status = null;
                        e.Use();
                    }
                for (var j = 0; j < offTiles.Length; j++)
                    if (offTiles[j].Contains(e.mousePosition))
                    {
                        _skillPressed = off[j];
                        _skillPressedAt = e.mousePosition;
                        _status = null;
                        e.Use();
                    }
            }
            else if (e.type == EventType.MouseDrag && _skillPressed != null)
            {
                if (_skillDragging == null && (e.mousePosition - _skillPressedAt).magnitude > DragStart) _skillDragging = _skillPressed;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _skillPressed != null)
            {
                var id = _skillDragging;
                _skillPressed = _skillDragging = null;
                e.Use();
                if (id == null) return;
                for (var i = 0; i < tiles.Length; i++)
                    if (tiles[i].Contains(e.mousePosition) && keys[i] != id)
                    {
                        SaveEquip(Progress.SetSkillKey(profile, id, i));
                        return;
                    }
            }
            if (_skillDragging != null)
            {
                var r = new Rect(e.mousePosition.x - KeyTile * 0.5f, e.mousePosition.y - KeyTile * 0.5f, KeyTile, KeyTile);
                GameUi.Slot(r, new Color(0.5f, 0.4f, 0.15f, 0.35f));
                SkillTile(r, _skillDragging);
            }
        }

        /// <summary>A skill's name and what it does: an ability's own text, or the artifact's name and trait.</summary>
        static (string name, string text) SkillText(string id)
        {
            if (AbilityText.TryGetValue(id, out var ability)) return ability;
            var artifact = PrototypeContent.Artifact(id);
            return ($"{artifact.Name} (artifact skill)", artifact.Description);
        }

        /// <summary>A skill on its button: an artifact's picture when it has one, and the skill's name.</summary>
        void SkillTile(Rect r, string id)
        {
            var icon = AbilityText.ContainsKey(id) ? null : Icon(id);
            if (icon != null) GUI.DrawTexture(new Rect(r.x + 22f, r.y + 6f, r.width - 44f, r.height - 44f), icon, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(r.x + 6f, icon != null ? r.yMax - 38f : r.y + 30f, r.width - 12f, icon != null ? 34f : r.height - 36f),
                AbilityText.ContainsKey(id) ? SkillText(id).name : PrototypeContent.Artifact(id).Name, GameUi.Tile);
        }

        /// <summary>Current stats, each with how much the equipped artifacts add to the bare character (+100).</summary>
        void StatsWindow(Rect r, PlayerBuild build)
        {
            var bare = PrototypeContent.Build(new string[0]);
            GameUi.Panel(r, 0.88f);
            GUI.Label(new Rect(r.x + 16f, r.y + 8f, r.width - 32f, 30f), GameSession.Profile != null ? $"Stats  ·  Lv {Progress.Level(GameSession.Profile)}" : "Stats", _cardTitle);
            GUI.Label(new Rect(r.x + 16f, r.y + 8f, r.width - 32f, 30f), $"gear score {build.GearScore}", GameUi.With(_small, anchor: TextAnchor.MiddleRight));
            GameUi.Fill(new Rect(r.x + 16f, r.y + 42f, r.width - 32f, 1f), GameUi.GoldDim);
            var y = r.y + 50f;
            void Row(string name, string value, string bonus)
            {
                GUI.Label(new Rect(r.x + 16f, y, 110f, 22f), name, _small);
                GUI.Label(new Rect(r.x + 124f, y, 70f, 22f), value, _label);
                if (bonus != null) GUI.Label(new Rect(r.x + 186f, y, 80f, 22f), bonus, _bonus);
                y += 24f;
            }
            foreach (var (stat, name) in Stats)
            {
                var gain = build[stat] - bare[stat];
                Row(name, $"{build[stat]:0}", Mathf.Abs(gain) >= 0.5f ? $"({gain:+0;-0})" : null);
            }
            var crit = (build.CritChance - bare.CritChance) * 100f;
            Row("Crit chance", $"{build.CritChance:P0}", Mathf.Abs(crit) >= 0.5f ? $"({crit:+0;-0}%)" : null);
        }

        /// <summary>An artifact's picture with a band in its grade's colour (its name if there is no picture).</summary>
        void IconTile(Rect r, ArtifactDef a, int count = 1)
        {
            var icon = Icon(a.Id);
            if (icon != null) GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f), icon, ScaleMode.ScaleToFit);
            else GUI.Label(new Rect(r.x + 4f, r.y + 6f, r.width - 8f, r.height - 12f), a.Name, _tile);
            GameUi.Fill(new Rect(r.x + 6f, r.yMax - 5f, r.width - 12f, 3f), GradeColor(a), 1.5f);
            if (count > 1) GUI.Label(new Rect(r.xMax - 34f, r.y + 2f, 30f, 18f), $"x{count}", GameUi.With(GameUi.Bold, size: 13, anchor: TextAnchor.MiddleRight));
        }

        /// <summary>The clicked artifact's details: grade, slot, effect, stats.</summary>
        void Popup(Rect screen, ArtifactDef a, Event e)
        {
            var r = new Rect(screen.center.x - 190f, screen.center.y - 130f, 380f, 250f);
            GameUi.Panel(r, 0.98f, GradeColor(a));
            var icon = Icon(a.Id);
            if (icon != null) GUI.DrawTexture(new Rect(r.x + 14f, r.y + 14f, 96f, 96f), icon, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(r.x + 122f, r.y + 14f, r.width - 136f, 48f), a.Name, GameUi.With(_cardTitle, size: 19, color: GradeColor(a)));
            GUI.Label(new Rect(r.x + 122f, r.y + 62f, r.width - 136f, 22f), $"{(a.IsGeneral ? $"{a.General} (general item)" : a.Rarity.ToString())}   {Progress.SlotName(a.Slot)}", _small);
            GUI.Label(new Rect(r.x + 14f, r.y + 120f, r.width - 28f, 44f), a.Description, _wrapPlain);
            GUI.Label(new Rect(r.x + 14f, r.y + 166f, r.width - 28f, 40f), StatLine(a), _wrapPlain);
            if (GameUi.Button(new Rect(r.xMax - 104f, r.yMax - 42f, 90f, 30f), "Close")
                || e.type == EventType.MouseDown && !r.Contains(e.mousePosition))
            {
                _popup = null;
                if (e.type == EventType.MouseDown) e.Use();
            }
        }

        static Texture2D Icon(string id) => GameUi.Icon(id);

        /// <summary>A general item is plain white; an artifact has its grade's colour.</summary>
        static Color GradeColor(ArtifactDef a) => a.IsGeneral ? new Color(0.9f, 0.9f, 0.9f) : RarityColor(a.Rarity);

        static Color RarityColor(Rarity rarity) => rarity switch
        {
            Rarity.Relic => new Color(0.65f, 0.65f, 0.6f),
            Rarity.Heirloom => new Color(0.3f, 0.6f, 1f),
            Rarity.Treasure => new Color(0.7f, 0.4f, 1f),
            _ => new Color(1f, 0.65f, 0.2f),
        };

        static string StatLine(ArtifactDef a)
        {
            var parts = new List<string>();
            void Add(string name, float v) { if (v != 0f) parts.Add($"{name} +{v:0}"); }
            Add("HP", a.Hp); Add("MP", a.Mp); Add("Strength", a.Strength); Add("Intelligence", a.Intelligence); Add("Agility", a.Agility);
            Add("Defense", a.Def); Add("Resistance", a.Res); Add("Precision", a.Precision); Add("Speed", a.Speed);
            return string.Join("   ", parts);
        }

        async void SaveEquip(string refusal)
        {
            _status = refusal;
            if (refusal != null) return;
            _busy = true;
            try { await GameSession.SaveAsync(); }
            finally { _busy = false; }
        }
    }
}
