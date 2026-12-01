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
    /// IMGUI, drawn by the combat scene at the 1280×720 reference size.
    /// </summary>
    public sealed class PcFrontEnd
    {
        /// <summary>None: no page is open, the campus hub is showing.</summary>
        enum Page { None, SignIn, Quests, Equipment, Stats, Skills, Ending }

        readonly Action<string> _startFight;
        /// <summary>The campus hub is the home screen: closing a page goes back to it (otherwise to the quest list).</summary>
        readonly bool _hub;
        Page _page;
        string _username = "", _password = "", _status;
        bool _online, _busy;
        /// <summary>The Guardian whose story card is open after an unlock, or null.</summary>
        string _card;
        GUIStyle _label, _title, _wrap, _small, _faint, _tile, _bonus, _faintLabel, _wrapPlain;

        /// <param name="startFight">Called with a Guardian id when the player picks a quest.</param>
        public PcFrontEnd(Action<string> startFight, bool hub = false)
        {
            _startFight = startFight;
            _hub = hub;
            _online = Accounts.Online != null;
            _page = GameSession.SignedIn ? Home : Page.SignIn;
        }

        Page Home => _hub ? Page.None : Page.Quests;

        /// <summary>A page or the story card is open (with the hub, nothing is open while she walks the campus).</summary>
        public bool Open => _page != Page.None || _card != null;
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

        public void Draw(float w, float h, GUIStyle label)
        {
            _label ??= new GUIStyle(label) { alignment = TextAnchor.MiddleLeft };
            _title ??= new GUIStyle(label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _wrap ??= new GUIStyle(label) { wordWrap = true, alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Italic };
            _small ??= new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            _faint ??= new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 1f, 1f, 0.35f) } };
            _bonus ??= new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.45f, 0.95f, 0.45f) } };
            _faintLabel ??= new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 1f, 1f, 0.6f) } };
            _wrapPlain ??= new GUIStyle(label) { fontSize = 13, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _tile ??= new GUIStyle(label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true, alignment = TextAnchor.UpperLeft };

            var panel = new Rect(w * 0.5f - 420f, 40f, 840f, h - 80f);
            if (_page == Page.None)
            {
                if (_card != null) StoryCard(w, h);
                if (_status != null || GameSession.SaveError != null)
                    GUI.Label(new Rect(panel.x, 80f, panel.width, 24f), GameSession.SaveError != null ? $"Not saved: {GameSession.SaveError}" : _status, _label);
                return;
            }
            // On campus the equipment page leaves the left of the screen to the character.
            // The stats and skill windows also lie over the campus, which stays in view.
            if (!(_hub && (_page == Page.Equipment || _page == Page.Stats || _page == Page.Skills)))
                Fill(new Rect(0f, 0f, w, h), new Color(0.03f, 0.03f, 0.05f, 0.82f));
            panel = new Rect(w * 0.5f - 420f, 40f, 840f, h - 80f);
            GUI.enabled = !_busy;
            switch (_page)
            {
                case Page.SignIn: SignIn(panel); break;
                case Page.Quests: Quests(panel); break;
                case Page.Equipment: Equipment(new Rect(0f, 0f, w, h)); break;
                case Page.Stats: StatsPage(); break;
                case Page.Skills: SkillsPage(new Rect(0f, 0f, w, h)); break;
                case Page.Ending: Ending(w, h); break;
            }
            GUI.enabled = true;
            if (_card != null) StoryCard(w, h);

            var status = _busy ? "Working..." : GameSession.SaveError != null ? $"Not saved: {GameSession.SaveError}" : _status;
            if (status != null) GUI.Label(new Rect(panel.x, panel.yMax - 28f, panel.width, 24f), status, _label);
        }

        // ---------------- Sign in ----------------

        void SignIn(Rect panel)
        {
            GUILayout.BeginArea(new Rect(panel.x + 220f, panel.y + 80f, 400f, 360f));
            GUILayout.Label("The Artifacts", _title, GUILayout.Height(40f));
            GUILayout.Label("Sign in with the same account you use in the mobile game.", _small);
            GUILayout.Space(16f);
            GUILayout.Label("Username", _label);
            _username = GUILayout.TextField(_username, AccountRules.MaxUsername, GUILayout.Height(26f));
            GUILayout.Label("Password", _label);
            _password = GUILayout.PasswordField(_password, '*', AccountRules.MaxPassword, GUILayout.Height(26f));
            GUILayout.Space(8f);
            if (Accounts.Online != null)
                _online = GUILayout.Toggle(_online, _online ? " Online account (Unity)" : " Offline account (this computer only)");
            else
                GUILayout.Label("Offline accounts only: the Authentication and Cloud Save packages are not installed.", _small);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Sign in", GUILayout.Height(32f))) SubmitAsync(create: false);
            if (GUILayout.Button("Create account", GUILayout.Height(32f))) SubmitAsync(create: true);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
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
            Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.02f, 0.04f, 0.94f));
            var column = new Rect(w * 0.5f - 360f, h * 0.5f - 250f, 720f, 500f);
            var centredTitle = new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter, fontSize = 34 };
            var body = new GUIStyle(_wrapPlain) { alignment = TextAnchor.UpperCenter, fontSize = 16 };
            GUI.Label(new Rect(column.x, column.y, column.width, 48f), "The Ring Is Yours", centredTitle);
            GUI.Label(new Rect(column.x, column.y + 70f, column.width, 240f),
                "The Origin Sage lowers his staff.\n\n" +
                "\"Every artifact you carry began with me, and the ring before all of them. I gave it away long ago, " +
                "to see what a traveler would make of it. You calmed the scholar, the lion and the keeper, and you did " +
                "not turn from me. I have my answer.\"\n\n" +
                "He fades into the stone of the plaza. The ring is warm on your hand, and for the first time it is " +
                "wholly yours. There are other cities, and other places that remember.", body);
            GUI.Label(new Rect(column.x, column.y + 330f, column.width, 60f),
                "THE ARTIFACTS\nThank you for playing. The Guardians will return, and so can you.", new GUIStyle(body) { fontStyle = FontStyle.Bold });
            if (GUI.Button(new Rect(w * 0.5f - 110f, column.y + 420f, 220f, 44f), _hub ? "Back to campus (Esc)" : "Continue (Esc)")) _page = Home;
        }

        // ---------------- Quests ----------------

        void Quests(Rect panel)
        {
            var profile = GameSession.Profile;
            var build = Progress.Build(profile);
            GUI.Label(new Rect(panel.x, panel.y, 500f, 36f), "Quests", _title);
            GUI.Label(new Rect(panel.x, panel.y + 36f, 600f, 22f),
                $"{GameSession.Account.Username} ({(GameSession.Account.IsOnline ? "online" : "offline")})   gear score {build.GearScore}   " +
                $"{profile.UnlockedGuardians.Count}/{PrototypeContent.Guardians.Count} dungeons open", _small);
            if (_hub && GUI.Button(new Rect(panel.xMax - 380f, panel.y + 4f, 120f, 30f), "Campus (Esc)")) _page = Page.None;
            if (GUI.Button(new Rect(panel.xMax - 250f, panel.y + 4f, 120f, 30f), "Equipment")) _page = Page.Equipment;
            if (GUI.Button(new Rect(panel.xMax - 120f, panel.y + 4f, 120f, 30f), "Sign out"))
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
                Fill(box, unlocked ? new Color(0.14f, 0.12f, 0.08f, 0.95f) : new Color(0.08f, 0.08f, 0.09f, 0.95f));
                GUI.Label(new Rect(box.x + 14f, box.y + 8f, 600f, 28f), $"{g.Landmark}: {g.Name}", _title);
                if (unlocked)
                {
                    var record = Progress.Record(profile, g.Id);
                    GUI.Label(new Rect(box.x + 14f, box.y + 38f, 600f, 20f),
                        $"Unlocked   wins {record.Wins}   failed attempts since last win {record.FailedSinceWin}   " +
                        (g.LootPool.Count > 0 ? $"drops: {string.Join(", ", g.LootPool.Select(id => PrototypeContent.Artifact(id).Name))}" : "the last fight"), _small);
                    GUI.Label(new Rect(box.x + 14f, box.y + 62f, box.width - 180f, 80f), g.StoryCard, _wrap);
                    if (GUI.Button(new Rect(box.xMax - 140f, box.y + 60f, 120f, 44f), "Fight")) _startFight(g.Id);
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
                    if (GUI.Button(new Rect(box.xMax - 180f, box.y + 60f, 160f, 44f), "Simulate visit (dev)")) SimulateVisit(g.Id);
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
            Fill(rect, new Color(0.2f, 0.16f, 0.09f, 0.98f));
            GUI.Label(new Rect(rect.x + 24f, rect.y + 16f, 552f, 34f), "Dungeon unlocked", _title);
            GUI.Label(new Rect(rect.x + 24f, rect.y + 54f, 552f, 24f), $"{g.Landmark}: {g.Name}", _label);
            GUI.Label(new Rect(rect.x + 24f, rect.y + 88f, 552f, 150f), g.StoryCard, _wrap);
            if (GUI.Button(new Rect(rect.xMax - 144f, rect.yMax - 52f, 120f, 36f), "OK")) _card = null;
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
        readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();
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
            Fill(panel, new Color(0.04f, 0.04f, 0.06f, 0.88f));
            GUI.Label(new Rect(panel.x + 16f, panel.y + 8f, 300f, 36f), "Equipment", _title);
            if (GUI.Button(new Rect(panel.xMax - 136f, panel.y + 12f, 120f, 30f), _hub ? "Campus (Esc)" : "Back")) _page = Home;

            // Slots, laid out like the body: helm on top, hands either side of the armor, boots below.
            var dollLeft = panel.center.x - (3f * SlotSize + 2f * Gap * 2f) * 0.5f;
            var slotRects = new List<(Rect rect, ArtifactSlot slot, int index, string id)>();
            var dragged = _dragging != null ? PrototypeContent.Artifact(_dragging) : null;
            foreach (var (slot, index, label, col, row) in Slots)
            {
                var box = new Rect(dollLeft + col * (SlotSize + Gap * 2f), panel.y + 70f + row * (SlotSize + 26f), SlotSize, SlotSize);
                var inSlot = profile.Equipped.Where(id => Progress.SlotOf(profile, id) == slot).ToList();
                var id = index < inSlot.Count ? inSlot[index] : null;
                GUI.Label(new Rect(box.x - 10f, box.y - 19f, box.width + 20f, 18f), label, _faintLabel);
                var hint = dragged == null ? (Color?)null : dragged.Slot == slot || (dragged.CanOffHand && slot == ArtifactSlot.LeftHand) ? new Color(0.2f, 0.55f, 0.25f, 0.9f) : new Color(0.25f, 0.08f, 0.08f, 0.6f);
                Fill(box, hint ?? new Color(0.12f, 0.12f, 0.15f, 0.95f));
                if (id != null && !(_dragFromSlot && _dragging == id)) IconTile(box, PrototypeContent.Artifact(id));
                slotRects.Add((box, slot, index, id));
            }

            // The bag: owned artifacts not worn, as pictures.
            var bagTop = panel.y + 70f + 3f * (SlotSize + 26f) + 4f;
            GUI.Label(new Rect(panel.x + 16f, bagTop, panel.width - 32f, 22f), "Bag   drag onto a slot to equip, out of a slot to take off; click for details", _small);
            var bag = new Rect(panel.x + 16f, bagTop + 26f, panel.width - 32f, panel.yMax - bagTop - 42f);
            Fill(bag, new Color(0.08f, 0.08f, 0.1f, 0.9f));
            var loose = profile.Artifacts.Where(a => !profile.Equipped.Contains(a.Id)).ToList();
            if (profile.Artifacts.Count == 0) GUI.Label(bag, "No artifacts yet. Beat a Guardian to earn one.", _faint);
            var perRow = Mathf.Max(1, Mathf.FloorToInt((bag.width - 8f) / (BagSize + Gap)));
            var tiles = new List<(Rect rect, string id)>();
            for (var i = 0; i < loose.Count; i++)
            {
                var rect = new Rect(bag.x + 8f + (i % perRow) * (BagSize + Gap), bag.y + 8f + (i / perRow) * (BagSize + Gap), BagSize, BagSize);
                Fill(rect, new Color(0.14f, 0.14f, 0.17f, 0.95f));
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
                Fill(r, new Color(0.25f, 0.22f, 0.12f, 0.75f));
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
            var r = new Rect(20f, 20f, 270f, 330f);
            StatsWindow(r, Progress.Build(GameSession.Profile));
            GUI.Label(new Rect(r.x + 12f, r.yMax - 28f, r.width - 24f, 22f), "S or Esc: close", _small);
        }

        // ---------------- Skill window (K) ----------------

        // Skills [DECIDED 2026-11-30 by the student]: the twelve skill buttons with the skill on each. Drag a skill onto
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
            [nameof(Ability.ManaBolt)] = ("Mana Bolt", "A bolt of plain mana that follows the Guardian and always lands. Weak, cheap, quick to cast again. No element."),
        };
        const float KeyTile = 104f;
        /// <summary>The skill under the pressed mouse button, and the one being dragged (after it moved a little).</summary>
        string _skillPressed, _skillDragging;
        Vector2 _skillPressedAt;

        void SkillsPage(Rect screen)
        {
            var profile = GameSession.Profile;
            var keys = Progress.SkillKeys(profile);
            var e = Event.current;
            var panel = new Rect(screen.center.x - 360f, screen.center.y - 230f, 720f, 460f);
            Fill(panel, new Color(0.04f, 0.04f, 0.06f, 0.92f));
            GUI.Label(new Rect(panel.x + 16f, panel.y + 8f, 300f, 36f), "Skills", _title);
            if (GUI.Button(new Rect(panel.xMax - 136f, panel.y + 12f, 120f, 30f), _hub ? "Campus (Esc)" : "Back")) _page = Home;
            GUI.Label(new Rect(panel.x + 16f, panel.y + 46f, panel.width - 32f, 22f),
                "Drag a skill onto the button you want. The next fight uses this layout.", _small);

            var left = panel.center.x - (6f * KeyTile + 5f * Gap) * 0.5f;
            var tiles = new Rect[keys.Length];
            string hovered = null;
            for (var i = 0; i < keys.Length; i++)
            {
                var r = new Rect(left + (i % 6) * (KeyTile + Gap), panel.y + 84f + (i / 6) * (KeyTile + Gap + 6f), KeyTile, KeyTile);
                tiles[i] = r;
                var over = r.Contains(e.mousePosition);
                var target = _skillDragging != null && over;
                Fill(r, target ? new Color(0.2f, 0.55f, 0.25f, 0.9f) : keys[i] != null ? new Color(0.14f, 0.16f, 0.22f, 0.95f) : new Color(0.09f, 0.09f, 0.11f, 0.95f));
                if (keys[i] != null && keys[i] != _skillDragging) SkillTile(r, keys[i]);
                // The key cap, top left.
                Fill(new Rect(r.x + 4f, r.y + 4f, 24f, 22f), new Color(0f, 0f, 0f, 0.6f));
                GUI.Label(new Rect(r.x + 4f, r.y + 4f, 24f, 22f), Progress.SkillButtonNames[i], _faintLabel);
                if (over && keys[i] != null) hovered = keys[i];
            }

            // What the skill under the cursor (or in hand) does.
            var shown = _skillDragging ?? hovered;
            var info = new Rect(panel.x + 16f, panel.y + 84f + 2f * (KeyTile + Gap + 6f) + 6f, panel.width - 32f, 96f);
            Fill(info, new Color(0.08f, 0.08f, 0.1f, 0.9f));
            if (shown != null)
            {
                var (name, text) = SkillText(shown);
                GUI.Label(new Rect(info.x + 12f, info.y + 8f, info.width - 24f, 24f), name, _label);
                GUI.Label(new Rect(info.x + 12f, info.y + 34f, info.width - 24f, 56f), text, _wrapPlain);
            }
            else GUI.Label(info, "Point at a skill to see what it does.", _faint);
            GUI.Label(new Rect(panel.x + 16f, panel.yMax - 30f, panel.width - 32f, 22f), "K or Esc: close     A: auto-attack on/off (not a skill button)", _small);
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
                Fill(r, new Color(0.25f, 0.22f, 0.12f, 0.8f));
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
            GUI.Label(new Rect(r.x + 6f, icon != null ? r.yMax - 38f : r.y + 30f, r.width - 12f, icon != null ? 34f : r.height - 36f), SkillText(id).name, _tile);
        }

        /// <summary>Current stats, each with how much the equipped artifacts add to the bare character (+100).</summary>
        void StatsWindow(Rect r, PlayerBuild build)
        {
            var bare = PrototypeContent.Build(new string[0]);
            Fill(r, new Color(0.04f, 0.04f, 0.06f, 0.82f));
            GUI.Label(new Rect(r.x + 12f, r.y + 6f, r.width - 24f, 26f), $"Stats   gear score {build.GearScore}", _label);
            var y = r.y + 34f;
            void Row(string name, string value, string bonus)
            {
                GUI.Label(new Rect(r.x + 12f, y, 110f, 22f), name, _small);
                GUI.Label(new Rect(r.x + 120f, y, 70f, 22f), value, _label);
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
            Fill(new Rect(r.x, r.yMax - 4f, r.width, 4f), GradeColor(a));
            if (count > 1) GUI.Label(new Rect(r.xMax - 30f, r.y + 2f, 28f, 18f), $"x{count}", _small);
        }

        /// <summary>The clicked artifact's details: grade, slot, effect, stats.</summary>
        void Popup(Rect screen, ArtifactDef a, Event e)
        {
            var r = new Rect(screen.center.x - 190f, screen.center.y - 130f, 380f, 250f);
            Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), GradeColor(a));
            Fill(r, new Color(0.07f, 0.07f, 0.09f, 0.98f));
            var icon = Icon(a.Id);
            if (icon != null) GUI.DrawTexture(new Rect(r.x + 14f, r.y + 14f, 96f, 96f), icon, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(r.x + 122f, r.y + 14f, r.width - 136f, 48f), a.Name, _tile);
            GUI.Label(new Rect(r.x + 122f, r.y + 62f, r.width - 136f, 22f), $"{(a.IsGeneral ? $"{a.General} (general item)" : a.Rarity.ToString())}   {Progress.SlotName(a.Slot)}", _small);
            GUI.Label(new Rect(r.x + 14f, r.y + 120f, r.width - 28f, 44f), a.Description, _wrapPlain);
            GUI.Label(new Rect(r.x + 14f, r.y + 166f, r.width - 28f, 40f), StatLine(a), _wrapPlain);
            if (GUI.Button(new Rect(r.xMax - 100f, r.yMax - 40f, 86f, 28f), "Close")
                || e.type == EventType.MouseDown && !r.Contains(e.mousePosition))
            {
                _popup = null;
                if (e.type == EventType.MouseDown) e.Use();
            }
        }

        Texture2D Icon(string id)
        {
            if (_icons.TryGetValue(id, out var cached)) return cached;
            Texture2D icon = null;
            try
            {
                var path = System.IO.Path.Combine(Application.streamingAssetsPath, "icons", id + ".png");
                if (System.IO.File.Exists(path))
                {
                    icon = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!icon.LoadImage(System.IO.File.ReadAllBytes(path))) icon = null;
                }
            }
            catch (Exception ex) { Debug.LogWarning($"artifact_icon_missing id={id}: {ex.Message}"); }
            _icons[id] = icon;
            return icon;
        }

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

        static void Fill(Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
