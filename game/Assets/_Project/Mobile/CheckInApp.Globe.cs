using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    /// The globe page [DECIDED 2026-12-03 by the student]: the Earth in the game's slate tones (StreamingAssets/
    /// globe.png, made by tools/assets/make_globe.py from Natural Earth's public-domain outlines) with a gold pin
    /// wherever the account has checked in, and the check-ins listed under it, the latest first. Landmarks of one
    /// place (<see cref="LandmarkPlace.Region"/>) share a pin. A drag turns the globe, a pinch zooms.
    /// </summary>
    public sealed partial class CheckInApp
    {
        /// <summary>Far from the campus, so neither shows in the other's view.</summary>
        static readonly Vector3 GlobeCentre = new Vector3(0f, -4000f, 0f);
        const float GlobeNear = 2.4f, GlobeFar = 7.2f, ListHeight = 232f;

        sealed class Pin
        {
            public string Region;
            public Vector3 Normal;
            public int Places, Visited;
        }

        Transform _globeRoot, _globe;
        readonly List<Pin> _pins = new List<Pin>();
        int _pinnedVisits = -1;
        /// <summary>The point of the Earth turned toward the viewer, and how far off the viewer is (the globe's radius is 1).</summary>
        float _globeLatitude = 30f, _globeLongitude = -74f, _globeDistance = GlobeFar, _globePinch;
        bool _globeDragging, _globeAimed;
        Rect _globeFree;

        /// <summary>The point of a unit sphere at a latitude and longitude: +Y is north, longitude 0 is +X, east turns toward +Z.</summary>
        static Vector3 OnGlobe(double latitude, double longitude)
        {
            double lat = latitude * Math.PI / 180.0, lon = longitude * Math.PI / 180.0;
            return new Vector3((float)(Math.Cos(lat) * Math.Cos(lon)), (float)Math.Sin(lat), (float)(Math.Cos(lat) * Math.Sin(lon)));
        }

        void BuildGlobe()
        {
            if (_globeRoot != null) return;
            _globeRoot = new GameObject("Globe").transform;
            _globeRoot.SetParent(transform, false);
            _globeRoot.position = GlobeCentre;
            _globe = new GameObject("Earth").transform;
            _globe.SetParent(_globeRoot, false);
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetFloat("_Smoothness", 0.12f);
            var texture = LoadGlobe();
            if (texture != null) material.SetTexture("_BaseMap", texture);
            else material.SetColor("_BaseColor", new Color(0.2f, 0.26f, 0.36f));
            // Lit a little from within, so the side turned from the sun still reads.
            material.EnableKeyword("_EMISSION");
            if (texture != null) material.SetTexture("_EmissionMap", texture);
            material.SetColor("_EmissionColor", Color.white * 0.35f);
            _globe.gameObject.AddComponent<MeshFilter>().sharedMesh = GlobeMesh(96, 48);
            _globe.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Texture2D LoadGlobe()
        {
            var path = Path.Combine(Application.streamingAssetsPath, "globe.png");
            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, true);
                if (!texture.LoadImage(File.ReadAllBytes(path))) return null;
                texture.wrapModeU = TextureWrapMode.Repeat;
                texture.wrapModeV = TextureWrapMode.Clamp;
                texture.anisoLevel = 4;
                return texture;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"globe_picture_missing path={path}: {e.Message}");
                return null;
            }
        }

        /// <summary>A sphere of radius 1 whose picture runs with longitude across and latitude up.</summary>
        static Mesh GlobeMesh(int across, int up)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (var j = 0; j <= up; j++)
                for (var i = 0; i <= across; i++)
                {
                    float u = (float)i / across, v = (float)j / up;
                    vertices.Add(OnGlobe(v * 180.0 - 90.0, u * 360.0 - 180.0));
                    uvs.Add(new Vector2(u, v));
                }
            for (var j = 0; j < up; j++)
                for (var i = 0; i < across; i++)
                {
                    int a = j * (across + 1) + i, b = a + 1, c = a + across + 1, d = c + 1;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            var mesh = new Mesh { name = "Globe" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>
        /// The visits made by going there (the phone's check-ins), in the order made. The PC's own openings of a
        /// dungeon without a visit (while it does not ask for one) are recorded as visits too, and are not places been.
        /// </summary>
        static List<VisitRecord> CheckIns(PlayerProfile profile) => profile.Visits.Where(v => v.Source == "gps").ToList();

        /// <summary>A pin for each place with a check-in, rebuilt when the visits change.</summary>
        void Pins(PlayerProfile profile)
        {
            if (_pinnedVisits == profile.Visits.Count) return;
            _pinnedVisits = profile.Visits.Count;
            foreach (Transform old in _globe) Destroy(old.gameObject);
            _pins.Clear();
            var visited = new HashSet<string>(CheckIns(profile).Select(v => v.GuardianId));
            var gold = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            gold.SetColor("_BaseColor", new Color(1f, 0.8f, 0.4f) * 1.6f);
            var glow = PlayerEffects.Additive(PlayerEffects.SoftDot(64));
            glow.SetColor("_BaseColor", new Color(1f, 0.8f, 0.4f) * 0.8f);
            foreach (var region in LocationRules.Places.GroupBy(p => p.Region))
            {
                var seen = region.Count(p => visited.Contains(p.GuardianId));
                if (seen == 0) continue;
                var normal = Vector3.zero;
                foreach (var p in region) normal += OnGlobe(p.Latitude, p.Longitude);
                normal.Normalize();
                _pins.Add(new Pin { Region = region.Key, Normal = normal, Places = region.Count(), Visited = seen });
                var turn = Quaternion.FromToRotation(Vector3.up, normal);
                Part(PrimitiveType.Cylinder, "Pin stem", normal * 1.035f, turn, new Vector3(0.008f, 0.035f, 0.008f), gold);
                Part(PrimitiveType.Sphere, "Pin head", normal * 1.08f, turn, Vector3.one * 0.04f, gold);
                Part(PrimitiveType.Quad, "Pin light", normal * 1.004f, Quaternion.LookRotation(-normal), Vector3.one * 0.22f, glow);
            }
        }

        void Part(PrimitiveType type, string name, Vector3 at, Quaternion turn, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(_globe, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        void GlobeUpdate(float dt)
        {
            BuildGlobe();
            ShowWorld(map: false);
            Pins(GameSession.Profile);
            // The first time, turned to where the check-ins are.
            if (!_globeAimed && _pins.Count > 0)
            {
                _globeAimed = true;
                var n = _pins[0].Normal;
                _globeLatitude = Mathf.Asin(n.y) * Mathf.Rad2Deg;
                _globeLongitude = Mathf.Atan2(n.z, n.x) * Mathf.Rad2Deg;
            }
            GlobeTurnAndZoom();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = GameUi.Ink;
            _camera.fieldOfView = 40f;
            RenderSettings.fog = false;
            // Longitude to the front (the viewer is on -Z), then latitude up or down to the middle.
            _globe.localRotation = Quaternion.Euler(-_globeLatitude, 0f, 0f) * Quaternion.Euler(0f, _globeLongitude + 90f, 0f);
            // The globe sits in the upper part of the page, over the list.
            _camera.transform.SetPositionAndRotation(GlobeCentre + new Vector3(0f, -_globeDistance * 0.085f, -_globeDistance), Quaternion.identity);
        }

        void GlobeTurnAndZoom()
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
                if (_globePinch > 1f && spread > 1f) _globeDistance = Mathf.Clamp(_globeDistance * _globePinch / spread, GlobeNear, GlobeFar);
                _globePinch = spread;
                _globeDragging = false;
                return;
            }
            _globePinch = 0f;
            var pointer = Pointer.current;
            if (pointer == null) return;
            if (pointer.press.wasPressedThisFrame) _globeDragging = _globeFree.Contains(OnPage(pointer.position.ReadValue()));
            if (!pointer.press.isPressed) _globeDragging = false;
            if (_globeDragging)
            {
                // The surface follows the finger: slower the closer the view.
                var drag = pointer.delta.ReadValue() / _scale * (0.06f * (_globeDistance - 1f));
                _globeLongitude = Mathf.Repeat(_globeLongitude - drag.x + 180f, 360f) - 180f;
                _globeLatitude = Mathf.Clamp(_globeLatitude - drag.y, -80f, 80f);
            }
            var wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(wheel) > 0.01f) _globeDistance = Mathf.Clamp(_globeDistance * Mathf.Exp(-Mathf.Sign(wheel) * 0.08f), GlobeNear, GlobeFar);
        }

        void GlobeTab(Rect page)
        {
            var visits = CheckIns(GameSession.Profile);
            var places = visits.Select(v => v.GuardianId).Distinct().Count();
            GUI.Label(new Rect(page.x, page.y, page.width, 36f), "Check-ins", GameUi.With(GameUi.Title, size: 24));
            GUI.Label(new Rect(page.x, page.y + 36f, page.width, 20f),
                visits.Count == 0 ? "No check-ins yet" : $"{visits.Count} check-in(s) at {places} landmark(s)", _state);
            var list = new Rect(page.x, page.yMax - ListHeight, page.width, ListHeight);
            _globeFree = new Rect(0f, page.y + 60f, Width, list.y - page.y - 64f);

            // Each pin's place, beside it, while it is on the side turned to the viewer.
            if (_globe != null && _camera != null)
                foreach (var pin in _pins)
                {
                    var world = _globe.TransformPoint(pin.Normal * 1.08f);
                    if (Vector3.Dot(_globe.TransformDirection(pin.Normal), _camera.transform.position - world) <= 0.05f) continue;
                    var at = OnPage(_camera.WorldToScreenPoint(world));
                    var text = $"{pin.Region}  ·  {pin.Visited} of {pin.Places}";
                    var w = _label.CalcSize(new GUIContent(text)).x + 18f;
                    var r = new Rect(Mathf.Clamp(at.x - w * 0.5f, 4f, Width - w - 4f), at.y - 36f, w, 24f);
                    if (r.y < _globeFree.y || r.yMax > _globeFree.yMax || at.x < 0f || at.x > Width) continue;
                    GameUi.Strip(r, 0.8f);
                    GUI.Label(r, text, GameUi.With(_label, color: GameUi.Gold));
                }

            GameUi.Panel(list, 0.95f);
            if (visits.Count == 0)
            {
                GUI.Label(new Rect(list.x + 16f, list.y, list.width - 32f, list.height), "Check in at a landmark and it is pinned on the globe.",
                    GameUi.With(_centre, anchor: TextAnchor.MiddleCenter, color: GameUi.Dim));
                return;
            }
            const float row = 46f;
            var view = new Rect(list.x + 4f, list.y + 6f, list.width - 8f, list.height - 12f);
            Scroll(view, visits.Count * row);
            GUI.BeginGroup(view);
            for (var i = 0; i < visits.Count; i++)
            {
                var visit = visits[visits.Count - 1 - i];
                var r = new Rect(0f, i * row - _scroll, view.width, row);
                if (r.yMax < 0f || r.y > view.height) continue;
                var g = PrototypeContent.GuardianById(visit.GuardianId);
                GameUi.Fill(new Rect(r.x + 14f, r.y + 17f, 10f, 10f), GameUi.Gold, 5f);
                GUI.Label(new Rect(r.x + 36f, r.y + 4f, r.width - 150f, 22f), g != null ? g.Landmark : visit.GuardianId, GameUi.With(_name, size: 15));
                GUI.Label(new Rect(r.x + 36f, r.y + 24f, r.width - 150f, 18f), LocationRules.PlaceOf(visit.GuardianId)?.Region ?? "", GameUi.With(_state, size: 12, color: GameUi.Dim));
                GUI.Label(new Rect(r.xMax - 122f, r.y, 110f, row), When(visit.AtUtc), GameUi.With(_state, size: 13, color: GameUi.Dim, anchor: TextAnchor.MiddleRight));
                if (i > 0) GameUi.Fill(new Rect(r.x + 12f, r.y, r.width - 24f, 1f), new Color(1f, 1f, 1f, 0.06f));
            }
            GUI.EndGroup();
        }

        /// <summary>A visit's day, in the phone's own time.</summary>
        static string When(string utc) =>
            DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                ? at.ToLocalTime().ToString("MMM d, yyyy", CultureInfo.InvariantCulture) : "";
    }
}
