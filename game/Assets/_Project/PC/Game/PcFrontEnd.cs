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
        enum Page { None, SignIn, Quests, Equipment }

        readonly Action<string> _startFight;
        /// <summary>The campus hub is the home screen: closing a page goes back to it (otherwise to the quest list).</summary>
        readonly bool _hub;
        Page _page;
        string _username = "", _password = "", _status;
        bool _online, _busy;
        /// <summary>The Guardian whose story card is open after an unlock, or null.</summary>
        string _card;
        GUIStyle _label, _title, _wrap, _small, _faint, _tile;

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
            if (!(_hub && _page == Page.Equipment)) Fill(new Rect(0f, 0f, w, h), new Color(0.03f, 0.03f, 0.05f, 0.82f));
            panel = new Rect(w * 0.5f - 420f, 40f, 840f, h - 80f);
            GUI.enabled = !_busy;
            switch (_page)
            {
                case Page.SignIn: SignIn(panel); break;
                case Page.Quests: Quests(panel); break;
                case Page.Equipment: Equipment(new Rect(0f, 0f, w, h)); break;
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
                var box = new Rect(panel.x, y, panel.width, 150f);
                var state = Progress.State(profile, g.Id, DateTime.UtcNow);
                var unlocked = state == DungeonState.Open;
                Fill(box, unlocked ? new Color(0.14f, 0.12f, 0.08f, 0.95f) : new Color(0.08f, 0.08f, 0.09f, 0.95f));
                GUI.Label(new Rect(box.x + 14f, box.y + 8f, 600f, 28f), $"{g.Landmark}: {g.Name}", _title);
                if (unlocked)
                {
                    var record = Progress.Record(profile, g.Id);
                    GUI.Label(new Rect(box.x + 14f, box.y + 38f, 600f, 20f),
                        $"Unlocked   wins {record.Wins}   failed attempts since last win {record.FailedSinceWin}   " +
                        $"drops: {string.Join(", ", g.LootPool.Select(id => PrototypeContent.Artifact(id).Name))}", _small);
                    GUI.Label(new Rect(box.x + 14f, box.y + 62f, box.width - 180f, 80f), g.StoryCard, _wrap);
                    if (GUI.Button(new Rect(box.xMax - 140f, box.y + 60f, 120f, 44f), "Fight")) _startFight(g.Id);
                }
                else if (state == DungeonState.Resting)
                {
                    var wait = Progress.ReopensAt(profile, g.Id).Value - DateTime.UtcNow;
                    GUI.Label(new Rect(box.x + 14f, box.y + 44f, box.width - 200f, 40f),
                        $"Beaten. The Guardian rests; visit the {g.Landmark} again in {wait.Days} d {wait.Hours} h to challenge it again.", _label);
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
                y += 160f;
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

        // Equipment [DECIDED 2026-11-28]: the character on the left (the campus camera frames her there), the slots
        // top right, the unequipped artifacts bottom right; drag an artifact onto a slot to equip it, out of its slot
        // to take it off.
        static readonly (ArtifactSlot slot, int index, string label)[] Slots =
        {
            (ArtifactSlot.Helm, 0, "Helm"), (ArtifactSlot.Armor, 0, "Armor"), (ArtifactSlot.Gloves, 0, "Gloves"),
            (ArtifactSlot.Boots, 0, "Boots"), (ArtifactSlot.LeftHand, 0, "Left hand"), (ArtifactSlot.RightHand, 0, "Right hand"),
            (ArtifactSlot.Trinket, 0, "Trinket"), (ArtifactSlot.Trinket, 1, "Trinket"),
        };
        const float Tile = 118f, TileHeight = 86f, Gap = 10f;
        /// <summary>The artifact being dragged and whether it came out of a slot; null when nothing is.</summary>
        string _dragging;
        bool _dragFromSlot;
        Vector2 _dragOffset;

        /// <summary>True while the equipment page is open (the campus frames the character for it).</summary>
        public bool ShowingEquipment => _page == Page.Equipment;

        void Equipment(Rect screen)
        {
            var profile = GameSession.Profile;
            var build = Progress.Build(profile);
            var e = Event.current;
            // With the campus the character stands on the left; the page takes the right.
            var panel = _hub ? new Rect(screen.xMax - 560f, 20f, 540f, screen.height - 40f) : new Rect(screen.center.x - 270f, 20f, 540f, screen.height - 40f);
            Fill(panel, new Color(0.04f, 0.04f, 0.06f, 0.88f));
            var x = panel.x + 16f;
            GUI.Label(new Rect(x, panel.y + 8f, 300f, 36f), "Equipment", _title);
            if (GUI.Button(new Rect(panel.xMax - 136f, panel.y + 12f, 120f, 30f), _hub ? "Campus (Esc)" : "Back")) _page = Home;

            // Slots: four across, two rows.
            var slotRects = new List<(Rect rect, ArtifactSlot slot, int index, string id)>();
            var top = panel.y + 56f;
            for (var i = 0; i < Slots.Length; i++)
            {
                var (slot, index, label) = Slots[i];
                var rect = new Rect(x + (i % 4) * (Tile + Gap), top + (i / 4) * (TileHeight + 22f), Tile, TileHeight);
                var inSlot = profile.Equipped.Where(id => PrototypeContent.Artifact(id).Slot == slot).ToList();
                var id = index < inSlot.Count ? inSlot[index] : null;
                GUI.Label(new Rect(rect.x, rect.y - 2f, rect.width, 18f), label, _small);
                var box = new Rect(rect.x, rect.y + 16f, rect.width, rect.height - 16f);
                var dragged = _dragging != null ? PrototypeContent.Artifact(_dragging) : null;
                var hint = dragged == null ? (Color?)null : dragged.Slot == slot ? new Color(0.2f, 0.55f, 0.25f, 0.9f) : new Color(0.25f, 0.08f, 0.08f, 0.6f);
                Fill(box, hint ?? new Color(0.12f, 0.12f, 0.15f, 0.95f));
                if (id != null && !(_dragFromSlot && _dragging == id)) ArtifactTile(box, PrototypeContent.Artifact(id));
                else if (id == null) GUI.Label(box, "empty", _faint);
                slotRects.Add((box, slot, index, id));
            }

            var statsY = top + 2f * (TileHeight + 22f) + 4f;
            GUI.Label(new Rect(x, statsY, panel.width - 32f, 20f),
                $"Gear score {build.GearScore}   HP {build.MaxHp:0}   MP {build.MaxMp:0}   Str {build.Strength:0}   Int {build.Intelligence:0}", _small);
            GUI.Label(new Rect(x, statsY + 18f, panel.width - 32f, 20f),
                $"Def {build[StatKind.Def]:0}   Res {build[StatKind.Res]:0}   Crit {build.CritChance:P0}", _small);

            // The bag: owned artifacts not worn.
            var bagTop = statsY + 50f;
            GUI.Label(new Rect(x, bagTop, panel.width - 32f, 24f), "Bag   (drag onto a slot to equip; drag out of a slot to take off)", _label);
            var bag = new Rect(x, bagTop + 28f, panel.width - 32f, panel.yMax - bagTop - 110f);
            Fill(bag, new Color(0.08f, 0.08f, 0.1f, 0.9f));
            var loose = profile.Artifacts.Where(a => !profile.Equipped.Contains(a.Id)).ToList();
            if (profile.Artifacts.Count == 0) GUI.Label(bag, "No artifacts yet. Beat a Guardian to earn one.", _faint);
            var tiles = new List<(Rect rect, string id)>();
            for (var i = 0; i < loose.Count; i++)
            {
                var rect = new Rect(bag.x + 8f + (i % 4) * (Tile + Gap), bag.y + 8f + (i / 4) * (TileHeight - 16f + Gap), Tile, TileHeight - 16f);
                if (!(!_dragFromSlot && _dragging == loose[i].Id))
                {
                    Fill(rect, new Color(0.14f, 0.14f, 0.17f, 0.95f));
                    ArtifactTile(rect, PrototypeContent.Artifact(loose[i].Id), loose[i].Count);
                }
                tiles.Add((rect, loose[i].Id));
            }

            // What the pointer is over: its full description.
            string hover = _dragging;
            if (hover == null)
            {
                foreach (var t in tiles) if (t.rect.Contains(e.mousePosition)) hover = t.id;
                foreach (var t in slotRects) if (t.id != null && t.rect.Contains(e.mousePosition)) hover = t.id;
            }
            if (hover != null)
            {
                var a = PrototypeContent.Artifact(hover);
                var info = new Rect(x, panel.yMax - 76f, panel.width - 32f, 64f);
                Fill(info, new Color(0.16f, 0.13f, 0.08f, 0.95f));
                GUI.Label(new Rect(info.x + 8f, info.y + 4f, info.width - 16f, 20f), $"{a.Name}   {a.Rarity} {Progress.SlotName(a.Slot)}", _label);
                GUI.Label(new Rect(info.x + 8f, info.y + 24f, info.width - 16f, 20f), a.Description, _small);
                GUI.Label(new Rect(info.x + 8f, info.y + 42f, info.width - 16f, 20f), StatLine(a), _small);
            }

            // Drag and drop.
            if (_busy) return;
            if (e.type == EventType.MouseDown && e.button == 0 && _dragging == null)
            {
                foreach (var t in tiles)
                    if (t.rect.Contains(e.mousePosition)) { StartDrag(t.id, false, t.rect, e); return; }
                foreach (var t in slotRects)
                    if (t.id != null && t.rect.Contains(e.mousePosition)) { StartDrag(t.id, true, t.rect, e); return; }
            }
            else if (e.type == EventType.MouseDrag && _dragging != null) e.Use();
            else if (e.type == EventType.MouseUp && _dragging != null)
            {
                var id = _dragging;
                var fromSlot = _dragFromSlot;
                _dragging = null;
                e.Use();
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
                var a = PrototypeContent.Artifact(_dragging);
                var r = new Rect(e.mousePosition.x - _dragOffset.x, e.mousePosition.y - _dragOffset.y, Tile, TileHeight - 16f);
                Fill(r, new Color(0.25f, 0.22f, 0.12f, 0.9f));
                ArtifactTile(r, a);
            }
        }

        void StartDrag(string id, bool fromSlot, Rect rect, Event e)
        {
            _dragging = id;
            _dragFromSlot = fromSlot;
            _dragOffset = e.mousePosition - rect.position;
            _status = null;
            e.Use();
        }

        /// <summary>An artifact's tile: a band in its grade's colour, its name, its grade.</summary>
        void ArtifactTile(Rect r, ArtifactDef a, int count = 1)
        {
            Fill(new Rect(r.x, r.y, r.width, 4f), RarityColor(a.Rarity));
            GUI.Label(new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.height - 26f), a.Name, _tile);
            GUI.Label(new Rect(r.x + 6f, r.yMax - 20f, r.width - 12f, 18f), a.Rarity + (count > 1 ? $"  x{count}" : ""), _small);
        }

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
            Add("HP", a.Hp); Add("MP", a.Mp); Add("Str", a.Strength); Add("Int", a.Intelligence); Add("Agi", a.Agility);
            Add("Def", a.Def); Add("Res", a.Res); Add("Prec", a.Precision); Add("Speed", a.Speed);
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
