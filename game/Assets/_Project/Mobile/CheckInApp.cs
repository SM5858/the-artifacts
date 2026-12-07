using System;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.PC.Game;
using TheArtifacts.Shared;
using UnityEngine;

namespace TheArtifacts.Mobile
{
    /// <summary>
    /// The mobile companion (GDD 6.1) [DECIDED 2026-12-03 by the student: no fights on the phone; it shows the campus
    /// under where you walk, what you have opened and earned, and where you have checked in]: sign in with the account
    /// the PC uses, then four pages. Map: the PC game's campus under the phone's position, with her walking where you
    /// walk, and a check-in at the landmark you stand by. Dungeons: each landmark's dungeon and its state. Artifacts:
    /// what the account owns. Globe: the places checked in at. A check-in that passes the test of place
    /// (<see cref="LocationRules"/>) is written to the shared profile, the landmark's story card is shown, and its
    /// dungeon is open on the PC. Drawn with the PC's interface pieces on a portrait page 390 points wide.
    /// </summary>
    public sealed partial class CheckInApp : MonoBehaviour
    {
        const float Width = 390f, TabBar = 58f;
        const string UserKey = "checkin.username";

        enum Tab { Map, Dungeons, Artifacts, Globe }
        static readonly string[] TabNames = { "Map", "Dungeons", "Artifacts", "Globe" };

        /// <summary>The PC game's models: her, and the Guardians as statues. Without it she is a capsule and the landmarks bare.</summary>
        [SerializeField] TheArtifacts.PC.Combat.SandboxArt art;
        /// <summary>
        /// The shaders the campus and the globe make their materials from by name. Held here so that a build of this
        /// one scene carries them: a shader nothing in the build refers to is left out of it.
        /// </summary>
        [SerializeField] Shader[] shaders;

        Tab _tab = Tab.Map;
        Camera _camera;
        /// <summary>The page on the screen: points to pixels, the column's left edge in pixels, the page's height in points, and the parts under the notch and the home bar.</summary>
        float _scale = 1f, _left, _h = 844f, _top, _bottom;

        ILocationSource _location;
        readonly DeviceLocation _device = new DeviceLocation();
        readonly TestLocation _test = new TestLocation();
        int _testStep;

        string _username = "", _password = "", _status;
        bool _busy;
        /// <summary>The Guardian whose story card is up, or null.</summary>
        string _card;
        /// <summary>What the last check-in came to, shown under the landmarks.</summary>
        string _notice;
        Color _noticeColor;
        GUIStyle _title, _name, _state, _body, _centre, _faint, _distance, _label, _fine, _status2;

        void Awake()
        {
            Application.targetFrameRate = 30;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _username = PlayerPrefs.GetString(UserKey, "");
            _location = _device;
            _camera = Camera.main;
        }

        void Update()
        {
            Layout();
            var world = GameSession.SignedIn && (_tab == Tab.Map || _tab == Tab.Globe);
            if (_camera != null)
            {
                // The 3D view fills the page's column; on the pages of lists nothing is drawn behind them.
                _camera.rect = new Rect(_left / Screen.width, 0f, Mathf.Min(1f, Width * _scale / Screen.width), 1f);
                _camera.cullingMask = world ? ~0 : 0;
            }
            if (!GameSession.SignedIn) return;
            var dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (_tab == Tab.Map) MapUpdate(dt);
            else if (_tab == Tab.Globe) GlobeUpdate(dt);
        }

        /// <summary>Where the page lies on this screen. On a wide one (the editor, a tablet on its side) it is a phone-shaped column in the middle.</summary>
        void Layout()
        {
            var wide = Screen.width > Screen.height;
            _scale = wide ? Screen.height / 844f : Screen.width / Width;
            _h = Screen.height / _scale;
            var safe = Screen.safeArea;
            // The part of the page clear of the notch and the home bar (OnGUI counts y from the top).
            _top = (Screen.height - safe.yMax) / _scale;
            _bottom = safe.yMin / _scale;
            _left = wide ? (Screen.width - Width * _scale) * 0.5f : 0f;
        }

        /// <summary>A point of the screen (pixels, y up, as the pointer gives it) on the page (points, y down).</summary>
        Vector2 OnPage(Vector2 screen) => new Vector2((screen.x - _left) / _scale, (Screen.height - screen.y) / _scale);

        void OnEnable() => _location?.Start();
        void OnDisable() => _device.Stop();

        async void OnApplicationFocus(bool focused)
        {
            // Back in the app: the position service again, and what the PC has written since (a win closes a dungeon).
            if (!focused) return;
            _location?.Start();
            if (GameSession.SignedIn && !_busy) await Reload();
        }

        // ---------------- Drawing ----------------

        void OnGUI()
        {
            GameUi.Begin();
            Styles();
            Layout();
            float h = _h, top = _top, bottom = _bottom;
            GUI.matrix = Matrix4x4.TRS(new Vector3(_left, 0f, 0f), Quaternion.identity, new Vector3(_scale, _scale, 1f));
            var signedIn = GameSession.SignedIn;
            var world = signedIn && (_tab == Tab.Map || _tab == Tab.Globe);
            if (!world)
            {
                GameUi.Fill(new Rect(0f, 0f, Width, h), GameUi.Ink);
                GameUi.Fill(new Rect(0f, 0f, Width, top + 150f), GameUi.InkLight);
            }

            GUI.enabled = !_busy && _card == null;
            if (!signedIn) SignIn(new Rect(16f, top + 12f, Width - 32f, h - top - bottom - 24f));
            else
            {
                var page = new Rect(16f, top + 12f, Width - 32f, h - top - bottom - TabBar - 24f);
                switch (_tab)
                {
                    case Tab.Map: MapTab(page); break;
                    case Tab.Dungeons: Landmarks(page); break;
                    case Tab.Artifacts: ArtifactsTab(page); break;
                    default: GlobeTab(page); break;
                }
                Tabs(h - bottom - TabBar);
            }
            GUI.enabled = true;
            if (_card != null) StoryCard(h);
            if (_busy) GUI.Label(new Rect(0f, h - bottom - TabBar - 30f, Width, 24f), "Working…", _faint);
        }

        /// <summary>The four pages' buttons along the bottom.</summary>
        void Tabs(float y)
        {
            GameUi.Fill(new Rect(0f, y, Width, _h - y), GameUi.Ink);
            GameUi.Fill(new Rect(0f, y, Width, 1f), GameUi.GoldDim);
            var w = Width / TabNames.Length;
            for (var i = 0; i < TabNames.Length; i++)
            {
                var r = new Rect(i * w, y + 1f, w, TabBar - 1f);
                var on = (int)_tab == i;
                if (on) GameUi.Fill(new Rect(r.x + 14f, y, r.width - 28f, 3f), GameUi.Gold, 1.5f);
                if (GUI.Button(r, TabNames[i], GameUi.With(GameUi.Bold, size: 15, anchor: TextAnchor.MiddleCenter, color: on ? GameUi.Gold : GameUi.Dim)) && !on)
                {
                    _tab = (Tab)i;
                    _scroll = 0f;
                }
            }
        }

        void Styles()
        {
            if (_title != null) return;
            _title = GameUi.With(GameUi.Title, size: 30, anchor: TextAnchor.MiddleCenter);
            _name = GameUi.With(GameUi.Bold, size: 18);
            _state = GameUi.With(GameUi.Small, size: 14);
            _body = GameUi.With(GameUi.Wrap, size: 16);
            _centre = GameUi.With(GameUi.Wrap, size: 15, anchor: TextAnchor.UpperCenter);
            _faint = GameUi.With(GameUi.SmallCenter, size: 13, color: GameUi.Faint);
            _distance = GameUi.With(GameUi.Bold, size: 16, anchor: TextAnchor.MiddleRight);
            _label = GameUi.With(GameUi.Bold, size: 13, anchor: TextAnchor.MiddleCenter);
            _fine = GameUi.With(GameUi.Wrap, size: 12, color: GameUi.Dim);
            _status2 = GameUi.With(GameUi.Wrap, size: 13, color: GameUi.Text, anchor: TextAnchor.MiddleLeft);
        }

        void SignIn(Rect page)
        {
            GUI.Label(new Rect(page.x, page.y + 30f, page.width, 44f), "The Artifacts", _title);
            GUI.Label(new Rect(page.x, page.y + 78f, page.width, 44f), "Check in at a landmark to open its dungeon on your PC.", _centre);
            var y = page.y + 160f;
            GUI.Label(new Rect(page.x, y, page.width, 22f), "Username", GameUi.Small);
            _username = GameUi.TextField(new Rect(page.x, y + 24f, page.width, 46f), _username, AccountRules.MaxUsername);
            GUI.Label(new Rect(page.x, y + 84f, page.width, 22f), "Password", GameUi.Small);
            _password = GameUi.TextField(new Rect(page.x, y + 108f, page.width, 46f), _password, AccountRules.MaxPassword, password: true);
            if (GameUi.Button(new Rect(page.x, y + 176f, page.width, 52f), "Sign in", primary: true)) Submit(create: false);
            if (GameUi.Button(new Rect(page.x, y + 240f, page.width, 52f), "Create account")) Submit(create: true);
            var note = Accounts.Online != null
                ? "Use the same account on the PC, with Online account ticked."
                : "This build has no online account: check-ins stay on this device.";
            GUI.Label(new Rect(page.x, y + 306f, page.width, 40f), note, _faint);
            if (_status != null) GUI.Label(new Rect(page.x, y + 352f, page.width, 80f), _status, GameUi.With(_centre, color: GameUi.Bad));
        }

        void Landmarks(Rect page)
        {
            var profile = GameSession.Profile;
            var now = DateTime.UtcNow;
            GUI.Label(new Rect(page.x, page.y, page.width, 36f), "Dungeons", GameUi.With(GameUi.Title, size: 24));
            GUI.Label(new Rect(page.x, page.y + 36f, page.width, 20f), $"{GameSession.Account.Username}  ·  {profile.UnlockedGuardians.Count} dungeon(s) open", _state);

            // Where the phone is.
            var fix = _location.Fix;
            var line = new Rect(page.x, page.y + 68f, page.width, 44f);
            GameUi.Strip(line, 0.9f);
            var where = fix is LocationFix f ? $"Position found, good to {f.Accuracy:0} m" : _location.Status ?? "No position yet.";
            GameUi.Fill(new Rect(line.x + 14f, line.y + 16f, 12f, 12f), fix != null ? GameUi.Good : GameUi.Bad, 6f);
            GUI.Label(new Rect(line.x + 36f, line.y, line.width - 44f, line.height), where, GameUi.With(_state, color: GameUi.Text));

            var y = page.y + 126f;
            foreach (var place in LocationRules.Places)
            {
                var card = new Rect(page.x, y, page.width, 136f);
                Landmark(card, place, profile, fix, now);
                y += 148f;
            }
            if (_notice != null) GUI.Label(new Rect(page.x, y, page.width, 60f), _notice, GameUi.With(_centre, color: _noticeColor));

            var foot = page.yMax - 48f;
            if (GameUi.Button(new Rect(page.x, foot, page.width * 0.5f - 6f, 46f), "Refresh")) _ = Reload();
            if (GameUi.Button(new Rect(page.x + page.width * 0.5f + 6f, foot, page.width * 0.5f - 6f, 46f), "Sign out"))
            {
                GameSession.SignOut();
                NearbyAlerts.Clear();
                _notice = null;
            }
        }

        /// <summary>A stand-in position, in the editor and development builds only.</summary>
        void TestPositionButton(Rect r)
        {
            if (Debug.isDebugBuild && GameUi.Button(r, $"Test position: {(_location == _test ? _test.Label : "the phone's own")}")) NextTestPosition();
        }

        void Landmark(Rect r, LandmarkPlace place, PlayerProfile profile, LocationFix? fix, DateTime now)
        {
            var g = PrototypeContent.GuardianById(place.GuardianId);
            var state = Progress.State(profile, place.GuardianId, now);
            var at = fix is LocationFix f ? LocationRules.Check(place.GuardianId, f.Latitude, f.Longitude, f.Accuracy) : LocationResult.PoorAccuracy;
            var here = at == LocationResult.InRange;
            GameUi.Panel(r, 0.95f, here ? GameUi.Gold : (Color?)null);
            GUI.Label(new Rect(r.x + 16f, r.y + 10f, r.width - 130f, 26f), g.Landmark, _name);
            GUI.Label(new Rect(r.x + 16f, r.y + 36f, r.width - 32f, 20f), $"{g.Name}  ·  {StateText(profile, place.GuardianId, state, now)}", GameUi.With(_state, color: StateColor(state)));
            if (fix is LocationFix p)
            {
                var metres = LocationRules.DistanceMetres(p.Latitude, p.Longitude, place.Latitude, place.Longitude);
                GUI.Label(new Rect(r.xMax - 126f, r.y + 10f, 110f, 26f), here ? "You are here" : Distance(metres),
                    GameUi.With(_distance, color: here ? GameUi.Gold : GameUi.Dim));
            }

            var button = new Rect(r.x + 16f, r.y + 72f, r.width - 32f, 50f);
            var canOpen = state == DungeonState.Locked || state == DungeonState.Revisit;
            if (!canOpen)
            {
                GUI.Label(button, state == DungeonState.Open ? "Its dungeon is open. Fight it on your PC." : "It rests after your win. Come back when the week is out.",
                    GameUi.With(_centre, anchor: TextAnchor.MiddleCenter, color: GameUi.Dim));
                return;
            }
            var was = GUI.enabled;
            GUI.enabled = was && here;
            var text = here ? "Check in"
                : at == LocationResult.PoorAccuracy && fix != null ? "Position too uncertain here"
                : fix == null ? "Waiting for your position"
                : $"Come within {place.RadiusMetres:0} m to check in";
            if (GameUi.Button(button, text, primary: here)) _ = CheckIn(place.GuardianId);
            GUI.enabled = was;
        }

        static string Distance(double metres) => metres < 1000 ? $"{metres:0} m" : $"{metres / 1000:0.0} km";

        static string StateText(PlayerProfile profile, string guardianId, DungeonState state, DateTime now) => state switch
        {
            DungeonState.Open => "dungeon open",
            DungeonState.Resting when Progress.ReopensAt(profile, guardianId) is DateTime reopens =>
                $"resting {Math.Max(1, (int)Math.Ceiling((reopens - now).TotalDays))} more day(s)",
            DungeonState.Resting => "resting",
            DungeonState.Revisit => "returned: check in again",
            _ => "locked: check in to open",
        };

        static Color StateColor(DungeonState state) => state switch
        {
            DungeonState.Open => GameUi.Gold,
            DungeonState.Resting => GameUi.Faint,
            _ => GameUi.Blue,
        };

        /// <summary>The landmark's story, which carries the hint to its Guardian's mechanic (GDD 6.7).</summary>
        void StoryCard(float h)
        {
            var g = PrototypeContent.GuardianById(_card);
            GameUi.Veil(Width, h, 0.75f);
            var r = new Rect(20f, h * 0.5f - 190f, Width - 40f, 380f);
            GameUi.Panel(r, 0.98f, GameUi.Gold);
            GUI.Label(new Rect(r.x, r.y + 18f, r.width, 34f), "Dungeon Unlocked", GameUi.With(GameUi.Title, size: 24, anchor: TextAnchor.MiddleCenter));
            GameUi.Fill(new Rect(r.x + 40f, r.y + 60f, r.width - 80f, 1f), GameUi.GoldDim);
            GUI.Label(new Rect(r.x + 20f, r.y + 74f, r.width - 40f, 26f), $"{g.Landmark}: {g.Name}", GameUi.With(_name, anchor: TextAnchor.MiddleCenter));
            GUI.Label(new Rect(r.x + 22f, r.y + 112f, r.width - 44f, 150f), g.StoryCard, _body);
            GUI.Label(new Rect(r.x + 20f, r.yMax - 116f, r.width - 40f, 40f), "Its dungeon is now open in the PC game.", GameUi.With(_centre, color: GameUi.Gold));
            if (GameUi.Button(new Rect(r.x + 20f, r.yMax - 68f, r.width - 40f, 50f), "OK", primary: true)) _card = null;
        }

        // ---------------- Doing ----------------

        async void Submit(bool create)
        {
            var account = Accounts.Online ?? Accounts.Offline;
            _busy = true;
            _status = null;
            try
            {
                await GameSession.SignInAsync(account, _username.Trim(), _password, create);
                PlayerPrefs.SetString(UserKey, _username.Trim());
                _password = "";
                if (create) await GameSession.SaveAsync();
                // The notices of landmarks near by: the player is asked once, and they are set for this profile.
                StartCoroutine(NearbyAlerts.Ask());
                NearbyAlerts.Set(GameSession.Profile, DateTime.UtcNow);
            }
            catch (AccountException e) { _status = e.Message; }
            catch (Exception e) { _status = $"Sign-in failed: {e.Message}"; }
            finally { _busy = false; }
        }

        async System.Threading.Tasks.Task Reload()
        {
            _busy = true;
            try
            {
                await GameSession.ReloadAsync();
                NearbyAlerts.Set(GameSession.Profile, DateTime.UtcNow);
                if (_notice != null && _noticeColor == GameUi.Bad) _notice = null;
            }
            catch (Exception e) { Notice($"Could not reach your account: {e.Message}", GameUi.Bad); }
            finally { _busy = false; }
        }

        /// <summary>
        /// The check-in: the profile is loaded afresh first, so a win the PC has saved since is not written over; then
        /// the test of place, the visit, and the save.
        /// </summary>
        async System.Threading.Tasks.Task CheckIn(string guardianId)
        {
            if (!(_location.Fix is LocationFix fix)) return;
            _busy = true;
            try
            {
                await GameSession.ReloadAsync();
                var (place, visit) = LocationRules.CheckIn(GameSession.Profile, guardianId, fix.Latitude, fix.Longitude, fix.Accuracy, DateTime.UtcNow);
                Debug.Log($"check_in user={GameSession.Account.Username} guardian={guardianId} source=gps place={place} visit={visit} " +
                          $"metres={LocationRules.DistanceTo(guardianId, fix.Latitude, fix.Longitude):0} accuracy={fix.Accuracy:0}");
                if (visit == null)
                {
                    Notice(place == LocationResult.TooFar ? "You are not close enough yet." : "Your position is too uncertain here. Try again in the open.", GameUi.Bad);
                    return;
                }
                await GameSession.SaveAsync();
                if (GameSession.SaveError != null)
                {
                    Notice($"The check-in could not be saved: {GameSession.SaveError}. Try again.", GameUi.Bad);
                    return;
                }
                NearbyAlerts.Set(GameSession.Profile, DateTime.UtcNow);
                switch (visit.Value)
                {
                    case CheckInResult.Unlocked: _notice = null; _card = guardianId; break;
                    case CheckInResult.AlreadyUnlocked: Notice("Its dungeon was already open. Fight it on your PC.", GameUi.Gold); break;
                    default: Notice("It still rests after your win. Come back when the week is out.", GameUi.Dim); break;
                }
            }
            catch (Exception e) { Notice($"Could not reach your account: {e.Message}", GameUi.Bad); }
            finally { _busy = false; }
        }

        void Notice(string text, Color color)
        {
            _notice = text;
            _noticeColor = color;
        }

        /// <summary>Steps the stand-in position: the phone's own, then at each landmark, just outside one, far off, and a walk along College Walk.</summary>
        void NextTestPosition()
        {
            var places = LocationRules.Places;
            _testStep = (_testStep + 1) % (places.Count + 4);
            if (_testStep == 0) { _location = _device; _device.Start(); return; }
            _location = _test;
            if (_testStep <= places.Count) _test.StandAt(places[_testStep - 1].GuardianId, 0);
            else if (_testStep == places.Count + 1) _test.StandAt(places[0].GuardianId, places[0].RadiusMetres + 20);
            else if (_testStep == places.Count + 2) _test.StandAt(places[0].GuardianId, 3000);
            else _test.Tour();
        }
    }
}
