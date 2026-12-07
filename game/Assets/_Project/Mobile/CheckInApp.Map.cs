using System;
using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.PC.Combat;
using TheArtifacts.PC.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheArtifacts.Mobile
{
    /// <summary>
    /// The map page [DECIDED 2026-12-03 by the student: the PC game's own campus, not a street map]: the campus the PC
    /// game builds (<see cref="CampusHub"/>), seen from above and behind her, with her standing where the phone is
    /// (<see cref="CampusGeo"/>) and walking as it moves. Each Guardian's statue stands at its landmark under the light
    /// that shows its dungeon's state. A drag turns the view, a pinch zooms. Off campus the whole campus is shown from
    /// high up, without her.
    /// </summary>
    public sealed partial class CheckInApp
    {
        const float Pitch = 48f, FarPitch = 58f, FarDistance = 300f, MinDistance = 9f, MaxDistance = 110f;

        CampusHub _hub;
        Transform _avatar, _glow;
        Material _glowMaterial;
        PlayerMotion _motion;
        bool _worldBuilt, _onCampus, _placed, _dragging;
        string _worldProblem;
        /// <summary>Where she is and where the phone says she should be, in campus map units.</summary>
        Vector2 _mapAt, _mapGoal;
        float _yaw, _zoom = 20f, _pinch;
        /// <summary>How far the view is swung round her from where the player turned it, so that no building hides her.</summary>
        float _swing, _swingGoal, _clearSince;
        static readonly float[] Swings = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
        Vector3 _focus, _focusVelocity;
        float _viewDistance = FarDistance, _viewPitch = FarPitch;
        /// <summary>The part of the page a drag turns the map in (clear of the strips and the card), in points.</summary>
        Rect _mapFree;

        /// <summary>Builds the campus, her and the statues, once, when the map is first shown.</summary>
        void BuildWorld()
        {
            if (_worldBuilt) return;
            _worldBuilt = true;
            try
            {
                if (!FindObjectsByType<Light>(FindObjectsSortMode.None).Any(l => l.type == LightType.Directional))
                    new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;
                GameLook.Apply(_camera);
                _avatar = new GameObject("Her").transform;
                _avatar.SetParent(transform, false);
                if (art != null && art.PlayerModel != null)
                {
                    // As on the PC: her transform is a point 1 m up, and the model (which faces -Z) hangs from it.
                    var model = Instantiate(art.PlayerModel, _avatar, false);
                    model.transform.localPosition = new Vector3(0f, -1f, 0f);
                    model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
                    if (art.Player != null)
                        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                            r.sharedMaterials = r.sharedMaterials.Select(_ => art.Player).ToArray();
                    _motion = new PlayerMotion(model.transform, _avatar);
                    if (art.PlayerClips != null && art.PlayerClips.Usable)
                    {
                        var clips = PlayerClipPlayer.Create(model, art.PlayerClips.Idle, art.PlayerClips.Run, out var problem);
                        if (clips != null) _motion.UseClips(clips, art.PlayerClips);
                        else Debug.LogWarning($"player_clips_not_used: {problem}");
                    }
                }
                else
                {
                    var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    Destroy(body.GetComponent<Collider>());
                    body.transform.SetParent(_avatar, false);
                }
                // A pool of light under her, so she is found at a glance from this far up.
                _glowMaterial = PlayerEffects.Additive(PlayerEffects.SoftDot(64));
                var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(glow.GetComponent<Collider>());
                glow.name = "Her light";
                glow.GetComponent<Renderer>().sharedMaterial = _glowMaterial;
                _glow = glow.transform;
                _glow.SetParent(_avatar, false);
                _glow.localPosition = new Vector3(0f, -0.9f, 0f);
                _glow.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _hub = new CampusHub(transform, _avatar, _motion, Statue);
                _focus = _hub.Middle;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _worldProblem = e.Message;
            }
        }

        /// <summary>A Guardian's model as a statue, in its stone or bronze (as the PC makes it, without its weapon); null without art.</summary>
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
            if (PrototypeContent.GuardianById(id).Boss)
            {
                // The Sage's model is a T-pose until he is posed, about the way the model faces: its own -Z.
                var facing = new GameObject("Statue facing").transform;
                facing.SetPositionAndRotation(statue.transform.position, statue.transform.rotation * Quaternion.Euler(0f, 180f, 0f));
                new GuardianMotion(statue.transform, facing, id).PoseOnce();
                Destroy(facing.gameObject);
            }
            return statue;
        }

        void MapUpdate(float dt)
        {
            BuildWorld();
            if (_hub == null) return;
            ShowWorld(map: true);
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.fieldOfView = 60f;
            // The campus's haze begins beyond what she stands in, however far up the view is.
            RenderSettings.fog = true;
            RenderSettings.fogStartDistance = _viewDistance + 70f;
            RenderSettings.fogEndDistance = _viewDistance + 700f;

            // Where the phone is, on the map.
            _onCampus = false;
            string at = null;
            if (_location.Fix is LocationFix fix)
            {
                var (x, y) = CampusGeo.ToMap(fix.Latitude, fix.Longitude);
                if (CampusGeo.OnCampus(x, y))
                {
                    _onCampus = true;
                    _mapGoal = new Vector2((float)x, (float)y);
                }
                foreach (var place in LocationRules.Places)
                    if (LocationRules.Check(place.GuardianId, fix.Latitude, fix.Longitude, fix.Accuracy) == LocationResult.InRange) at = place.GuardianId;
            }
            _hub.Mark(at);
            _hub.ShowStates(GameSession.Profile);

            // She walks to where the phone is: faster the farther behind she is, so a jump of the fix is caught up in
            // a second or so; set down at once when she was not on the map, or is a long way off.
            _avatar.gameObject.SetActive(_onCampus);
            if (_onCampus)
            {
                var before = _avatar.position;
                var gap = Vector2.Distance(_mapAt, _mapGoal);
                var jump = !_placed || gap > 120f;
                _mapAt = jump ? _mapGoal : Vector2.MoveTowards(_mapAt, _mapGoal, Mathf.Min(gap * 1.2f, 60f) * dt);
                _avatar.position = _hub.Stand(_mapAt.x, _mapAt.y);
                var moved = jump ? Vector3.zero : (_avatar.position - before) / Mathf.Max(dt, 1e-4f);
                if (_motion != null) _motion.Walk(new Vector2(moved.x, moved.z), dt);
                else if (moved.sqrMagnitude > 0.05f) _avatar.rotation = Quaternion.LookRotation(new Vector3(moved.x, 0f, moved.z));
                if (jump && !_placed) _focus = _avatar.position;
                _placed = true;
                if (_glow != null)
                {
                    var pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 3f);
                    _glow.rotation = Quaternion.Euler(90f, 0f, 0f);
                    _glow.localScale = Vector3.one * (4.5f + _zoom * 0.06f) * pulse;
                    _glowMaterial.SetColor("_BaseColor", new Color(1f, 0.82f, 0.45f) * 0.9f);
                }
            }
            else _placed = false;

            TurnAndZoom();
            var focus = _onCampus ? _avatar.position : _hub.Middle;
            _focus = Vector3.SmoothDamp(_focus, focus, ref _focusVelocity, 0.25f, Mathf.Infinity, dt);
            var ease = 1f - Mathf.Exp(-4f * dt);
            _viewDistance = Mathf.Lerp(_viewDistance, _onCampus ? _zoom : FarDistance, ease);
            _viewPitch = Mathf.Lerp(_viewPitch, _onCampus ? Pitch : FarPitch, ease);
            if (_onCampus) Unhide(dt);
            var turn = Quaternion.Euler(_viewPitch, _yaw + _swing, 0f);
            _camera.transform.SetPositionAndRotation(_focus + turn * new Vector3(0f, 0f, -_viewDistance), turn);
        }

        /// <summary>
        /// Keeps her in sight: when a building stands between the view and her (the phone is indoors, and she waits at
        /// the wall), the view swings round her to the nearest side from which she is seen, and back once the
        /// player's own direction has been clear for a moment.
        /// </summary>
        void Unhide(float dt)
        {
            var her = _avatar.position + Vector3.up * 0.4f;
            bool Clear(float swing) => !_hub.Hidden(her + Quaternion.Euler(Pitch, _yaw + swing, 0f) * new Vector3(0f, 0f, -_zoom), her);
            if (!Clear(_swingGoal))
            {
                foreach (var swing in Swings)
                    if (Clear(swing)) { _swingGoal = swing; break; }
                _clearSince = 0f;
            }
            else if (_swingGoal != 0f)
            {
                _clearSince = Clear(0f) ? _clearSince + dt : 0f;
                if (_clearSince > 1.5f) _swingGoal = 0f;
            }
            _swing = Mathf.MoveTowardsAngle(_swing, _swingGoal, 150f * dt);
        }

        /// <summary>Which of the two worlds is there to be seen: the campus (and her) or the globe.</summary>
        void ShowWorld(bool map)
        {
            foreach (Transform child in transform)
            {
                var on = child == _globeRoot ? !map : map && (child != _avatar || _onCampus);
                if (child.gameObject.activeSelf != on) child.gameObject.SetActive(on);
            }
        }

        /// <summary>A drag on the map turns the view about her; two fingers (or the wheel) zoom.</summary>
        void TurnAndZoom()
        {
            if (_card != null) return;
            var touches = Touchscreen.current;
            var down = 0;
            Vector2 first = default, second = default;
            if (touches != null)
                foreach (var touch in touches.touches)
                {
                    if (!touch.press.isPressed) continue;
                    if (down == 0) first = touch.position.ReadValue();
                    else if (down == 1) second = touch.position.ReadValue();
                    down++;
                }
            if (down >= 2)
            {
                var spread = Vector2.Distance(first, second);
                if (_pinch > 1f && spread > 1f) _zoom = Mathf.Clamp(_zoom * _pinch / spread, MinDistance, MaxDistance);
                _pinch = spread;
                _dragging = false;
                return;
            }
            _pinch = 0f;
            var pointer = Pointer.current;
            if (pointer == null) return;
            if (pointer.press.wasPressedThisFrame) _dragging = _mapFree.Contains(OnPage(pointer.position.ReadValue()));
            if (!pointer.press.isPressed) _dragging = false;
            if (_dragging) _yaw += pointer.delta.ReadValue().x / _scale * 0.45f;
            var wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.01f) _zoom = Mathf.Clamp(_zoom * Mathf.Exp(-Mathf.Sign(wheel) * 0.08f), MinDistance, MaxDistance);
        }

        // ---------------- Drawing ----------------

        void MapTab(Rect page)
        {
            var profile = GameSession.Profile;
            var now = DateTime.UtcNow;
            var fix = _location.Fix;

            // Where the phone is.
            var line = new Rect(page.x, page.y, page.width, 44f);
            GameUi.Strip(line, 0.82f);
            string where;
            var good = fix != null;
            if (_worldProblem != null) { where = "The map could not be drawn: " + _worldProblem; good = false; }
            else if (!(fix is LocationFix f)) where = _location.Status ?? "No position yet.";
            else if (_onCampus) where = $"University Campus  ·  good to {f.Accuracy:0} m";
            else where = $"{Distance(LocationRules.Nearest(f.Latitude, f.Longitude).Metres)} from the nearest landmark";
            GameUi.Fill(new Rect(line.x + 14f, line.y + 16f, 12f, 12f), good ? GameUi.Good : GameUi.Bad, 6f);
            GUI.Label(new Rect(line.x + 36f, line.y, line.width - 44f, line.height), where, _status2);

            // The landmark she is nearest (or the first, with no position), with its check-in.
            var place = fix is LocationFix p ? LocationRules.Nearest(p.Latitude, p.Longitude).Place : LocationRules.Places[0];
            var card = new Rect(page.x, page.yMax - 136f, page.width, 136f);
            var free = new Rect(0f, line.yMax + 4f, Width, card.y - line.yMax - 8f);
            if (Debug.isDebugBuild)
            {
                TestPositionButton(new Rect(page.x, card.y - 46f, page.width, 38f));
                free.height -= 46f;
            }
            _mapFree = free;
            Names(free, profile, now);
            Landmark(card, place, profile, fix, now);
            if (_notice != null)
            {
                var note = new Rect(page.x, free.yMax - 52f, page.width, 48f);
                GameUi.Strip(note, 0.85f);
                GUI.Label(note, _notice, GameUi.With(_centre, anchor: TextAnchor.MiddleCenter, color: _noticeColor));
            }
        }

        /// <summary>Each landmark's name over its statue, in its dungeon's colour.</summary>
        void Names(Rect within, PlayerProfile profile, DateTime now)
        {
            if (_hub == null || _camera == null) return;
            foreach (var g in PrototypeContent.Guardians)
            {
                if (!(_hub.LandmarkPosition(g.Id) is Vector3 foot)) continue;
                var screen = _camera.WorldToScreenPoint(foot + Vector3.up * 6.5f);
                if (screen.z <= 0f) continue;
                var at = OnPage(screen);
                var text = g.Boss ? g.Name : g.Landmark;
                var w = _label.CalcSize(new GUIContent(text)).x + 18f;
                if (at.y - 12f < within.y || at.y + 12f > within.yMax || at.x < 0f || at.x > Width) continue;
                var r = new Rect(Mathf.Clamp(at.x - w * 0.5f, 4f, Width - w - 4f), at.y - 12f, w, 24f);
                GameUi.Strip(r, 0.72f);
                GUI.Label(r, text, GameUi.With(_label, color: g.Boss ? GameUi.Dim : StateColor(Progress.State(profile, g.Id, now))));
            }
        }
    }
}
