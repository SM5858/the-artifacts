using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.PC.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// The campus hub [DECIDED 2026-11-28 by the student, for the core-loop recording]: a small walkable Columbia
    /// Morningside campus built at run time from the university's campus map (StreamingAssets/campus_map.png, cropped
    /// to the main campus between 120th and 114th Streets, with the map's blue building plans painted over as paving and
    /// its green lawns painted as grass; tools/campus_map.md). The map lies on the ground; each building is a stone box
    /// on its footprint with its name on the roof. Each Guardian stands as
    /// a statue at its landmark, with a ring and a beam of light showing whether its dungeon is locked, open, or resting.
    /// The quest list stays as the fallback (Tab).
    /// </summary>
    public sealed class CampusHub
    {
        /// <summary>World metres per map unit (the map PDF's points): about half of real size (a quarter until 2026-11-28, too cramped for her).</summary>
        const float MetresPerUnit = 0.5f;
        /// <summary>The map crop: map units of the image's left, top, right, bottom edges.</summary>
        const float CropLeft = 300f, CropTop = 200f, CropRight = 720f, CropBottom = 860f;
        /// <summary>College Walk by the sundial: the hub's centre and where a session starts.</summary>
        static readonly Vector2 Spawn = new Vector2(512f, 640f);
        /// <summary>Far from the arena at the origin, so neither shows in the other's camera.</summary>
        public static readonly Vector3 Origin = new Vector3(3000f, 0f, 0f);
        const float WalkSpeed = 10f, Reach = 5.5f, BodyRadius = 0.6f;

        /// <summary>Footprints in map units (left, top, right, bottom) and heights in metres, traced from the map.</summary>
        static readonly (string name, float x0, float y0, float x1, float y1, float height)[] Buildings =
        {
            ("Low Library", 478, 472, 548, 545, 12), ("Butler Library", 465, 750, 559, 808, 12),
            ("Uris", 472, 372, 550, 435, 8), ("University Hall", 478, 330, 550, 372, 6),
            ("Pupin", 397, 282, 472, 305, 12), ("Schapiro", 482, 282, 545, 322, 12), ("Mudd", 555, 280, 645, 310, 12),
            ("Fairchild", 568, 310, 598, 374, 8), ("Northwest Corner", 378, 282, 395, 330, 12), ("Chandler", 382, 330, 400, 392, 8),
            ("Havemeyer", 380, 395, 465, 425, 8), ("Schermerhorn", 573, 395, 645, 425, 8), ("Mathematics", 378, 435, 400, 495, 8),
            ("Earl", 397, 490, 440, 520, 8), ("Lewisohn", 378, 525, 400, 585, 8), ("Dodge", 378, 588, 455, 612, 8),
            ("Avery", 568, 440, 597, 480, 8), ("Fayerweather", 622, 435, 642, 490, 8), ("St. Paul's", 580, 493, 630, 519, 10),
            ("Buell", 565, 530, 590, 555, 6), ("Philosophy", 621, 528, 642, 597, 8), ("Kent", 573, 590, 645, 612, 8),
            ("Pulitzer", 380, 647, 455, 666, 8), ("Furnald", 380, 674, 401, 738, 8), ("Lerner Hall", 378, 738, 455, 791, 8),
            ("Carman", 378, 791, 455, 808, 12), ("Hamilton", 573, 646, 645, 666, 8), ("Hartley", 621, 672, 642, 736, 8),
            ("Wallach", 621, 736, 642, 775, 8), ("John Jay", 572, 775, 640, 808, 12),
            // The east range joining Mudd to Schermerhorn.
            ("Computer Science", 623, 310, 645, 350, 18), ("Schermerhorn Extension", 622, 350, 645, 395, 18),
        };

        /// <summary>Where each Guardian's statue stands, in map units (GDD 6.7 landmarks).</summary>
        /// <remarks>Yaw turns the statue from facing south (0); -90 faces east.</remarks>
        static readonly (string guardianId, float x, float y, float yaw)[] Landmarks =
        {
            ("alma_mater", 513f, 566f, 0f),       // where the map draws the Alma Mater, on Low Library's lower steps
            ("columbia_lion", 456f, 440f, -90f),  // the empty notch at the top-right of the lawn below Havemeyer, facing east
            ("book_keeper", 465f, 722f, 0f),      // by Lerner Hall, home of the Columbia bookstore, at the foot of South Field
        };

        /// <summary>
        /// Buildings modelled in Blender (tools/low_library, tools/campus_buildings), in Resources, and the way each main
        /// front faces, as a yaw from south: 0 south, -90 east [DECIDED 2026-11-28 by the student, from their photos;
        /// Butler Library turned to face south so the camera sees its columns].
        /// </summary>
        static readonly Dictionary<string, (string resource, float yaw)> Modelled = new Dictionary<string, (string, float)>
        {
            ["Low Library"] = ("low_library", 0f), ["Havemeyer"] = ("havemeyer", 0f), ["Uris"] = ("uris_hall", 0f),
            ["Butler Library"] = ("butler_library", 0f), ["Lewisohn"] = ("lewisohn", -90f), ["Mathematics"] = ("mathematics", -90f),
            ["Earl"] = ("earl", -90f), ["Hamilton"] = ("hamilton", 0f), ["Dodge"] = ("dodge", 0f), ["Pulitzer"] = ("pulitzer", 0f),
            ["Furnald"] = ("furnald", -90f),
        };

        /// <summary>The big tree before Mathematics Hall, where the narrow paths cross (map units).</summary>
        static readonly Vector2 BigTree = new Vector2(414f, 462f);
        /// <summary>The two fountains of Low Plaza (map units).</summary>
        static readonly Vector2[] Fountains = { new Vector2(486.2f, 590.5f), new Vector2(537.8f, 590.5f) };

        sealed class Landmark
        {
            public string GuardianId;
            public Vector3 Position;
            public Material Ring, Beam, Veil, Splash;
            public Transform BeamTransform, VeilTransform, SplashTransform;
        }

        readonly Transform _root, _player;
        readonly PlayerMotion _motion;
        readonly List<Rect> _blocked = new List<Rect>();
        /// <summary>Building footprints only (map units): where a battle's arena must not reach.</summary>
        readonly List<Rect> _buildings = new List<Rect>();
        /// <summary>Statues, pedestals, rings and light: hidden while a battle is fought here.</summary>
        readonly List<GameObject> _landmarkProps = new List<GameObject>();
        /// <summary>Fountains and the tree, with their map spots: hidden while an arena covers them.</summary>
        readonly List<(GameObject go, Vector2 at)> _props = new List<(GameObject, Vector2)>();
        readonly List<Landmark> _landmarks = new List<Landmark>();
        Vector3 _cameraVelocity;
        bool _cameraPlaced;
        /// <summary>The campus camera: right-drag turns it around her (yaw) and tilts it (pitch), the wheel zooms (distance).</summary>
        float _yaw, _pitch = DefaultPitch, _distance = DefaultDistance;
        const float DefaultPitch = 55.6f, DefaultDistance = 23f, MinDistance = 6f, MaxDistance = 70f;

        /// <summary>The Guardian whose landmark the player stands at, or null.</summary>
        public string Nearby { get; private set; }

        /// <param name="statue">Builds a Guardian's model as a statue (no colliders), or returns null for none.</param>
        public CampusHub(Transform parent, Transform player, PlayerMotion motion, Func<string, GameObject> statue)
        {
            _player = player;
            _motion = motion;
            _root = new GameObject("Campus Hub").transform;
            _root.SetParent(parent, false);
            _root.position = Origin;

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
            var map = new Material(unlit);
            var texture = LoadMap();
            if (texture != null) map.SetTexture("_BaseMap", texture);
            else map.SetColor("_BaseColor", new Color(0.55f, 0.7f, 0.55f));
            var stone = new Material(lit);
            stone.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.74f));
            stone.SetFloat("_Smoothness", 0.1f);

            // The streets around the crop, then the map itself.
            var street = new Material(lit);
            street.SetColor("_BaseColor", new Color(0.78f, 0.78f, 0.76f));
            Box("Streets", new Vector3(0f, -0.06f, 0f), new Vector3(800f, 0.1f, 800f), street);
            var ground = new GameObject("Campus Map");
            ground.transform.SetParent(_root, false);
            ground.AddComponent<MeshFilter>().sharedMesh = MapQuad(CropLeft, CropTop, CropRight, CropBottom, 0f);
            ground.AddComponent<MeshRenderer>().sharedMaterial = map;

            // The modelled buildings, when they are in the build; otherwise (and for the rest) a box with its name on the roof.
            var lowLibrary = false;
            foreach (var b in Buildings)
            {
                if (Modelled.TryGetValue(b.name, out var made) && Model(made.resource, b.name, lit, b.x0, b.y0, b.x1, b.y1, made.yaw))
                {
                    lowLibrary |= b.name == "Low Library";
                    continue;
                }
                var go = new GameObject(b.name);
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = BuildingMesh(b.x0, b.y0, b.x1, b.y1, b.height);
                // Roofs in the wall stone [DECIDED 2026-11-28: the map's blue is only map colouring]; the name lies on top.
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { stone, stone };
                _blocked.Add(Rect.MinMaxRect(b.x0, b.y0, b.x1, b.y1));
                _buildings.Add(Rect.MinMaxRect(b.x0, b.y0, b.x1, b.y1));
                RoofLabel(b.name, b.x0, b.y0, b.x1, b.y1, b.height);
            }
            // Low Library's dome (the box version).
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.SetActive(!lowLibrary);
            UnityEngine.Object.Destroy(dome.GetComponent<Collider>());
            dome.name = "Low Library Dome";
            dome.transform.SetParent(_root, false);
            dome.transform.localPosition = Local(513f, 508.5f) + Vector3.up * 12f;
            dome.transform.localScale = new Vector3(18f, 12f, 18f);
            dome.GetComponent<Renderer>().sharedMaterial = stone;

            Tree(lit);
            foreach (var f in Fountains) Fountain(Local(f.x, f.y), stone, lit);

            foreach (var (id, x, y, yaw) in Landmarks)
            {
                var at = Local(x, y);
                var mark = new Landmark { GuardianId = id, Position = _root.TransformPoint(at) };
                mark.Ring = new Material(unlit);
                // A column of light pouring down onto the open dungeon [DECIDED 2026-11-28]: streaks fall through a bright
                // core and a wide, faint veil, and splash where they land.
                mark.Beam = PlayerEffects.Additive(Streaks());
                mark.Veil = PlayerEffects.Additive(Streaks());
                mark.Splash = PlayerEffects.Additive(PlayerEffects.SoftDot(64));
                var ring = Cylinder("Ring " + id, at + Vector3.up * 0.03f, new Vector3(6f, 0.02f, 6f), mark.Ring);
                mark.BeamTransform = Cylinder("Beam " + id, at + Vector3.up * 20f, new Vector3(1.4f, 20f, 1.4f), mark.Beam);
                mark.VeilTransform = Cylinder("Light veil " + id, at + Vector3.up * 20f, new Vector3(3.6f, 20f, 3.6f), mark.Veil);
                mark.SplashTransform = Primitive(PrimitiveType.Quad, "Light splash " + id, at + Vector3.up * 0.08f, new Vector3(9f, 9f, 1f), mark.Splash);
                mark.SplashTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                foreach (var t in new[] { mark.BeamTransform, mark.VeilTransform, mark.SplashTransform }) WhiteVertexColors(t);
                var pedestal = Box("Pedestal " + id, at + Vector3.up * 0.4f, new Vector3(2.2f, 0.8f, 2.2f), stone);
                foreach (var t in new[] { ring, mark.BeamTransform, mark.VeilTransform, mark.SplashTransform, pedestal }) _landmarkProps.Add(t.gameObject);
                _blocked.Add(new Rect(x - 1.1f / MetresPerUnit, y - 1.1f / MetresPerUnit, 2.2f / MetresPerUnit, 2.2f / MetresPerUnit));
                var model = statue?.Invoke(id);
                if (model != null)
                {
                    model.transform.SetParent(_root, false);
                    model.transform.localPosition = at + Vector3.up * 0.8f;
                    model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);  // models face -Z (south) at yaw 0
                    FitHeight(model, 3.6f);
                    _landmarkProps.Add(model);
                }
                _landmarks.Add(mark);
            }
            Enter(null);
        }

        /// <summary>Puts the player back on campus: by the landmark she came from, or on College Walk.</summary>
        public void Enter(string fromGuardian)
        {
            EndBattle();
            var spot = Spawn;
            foreach (var (id, x, y, _) in Landmarks)
                if (id == fromGuardian)
                {
                    var away = (Spawn - new Vector2(x, y)).normalized;
                    spot = new Vector2(x, y) + away * (Reach * 0.7f / MetresPerUnit);
                }
            _player.position = _root.TransformPoint(Local(spot.x, spot.y)) + Vector3.up;
            _player.rotation = Quaternion.LookRotation(Vector3.forward);
            _motion?.Reset();
            _cameraPlaced = false;
        }

        // ---------------- Battle: the fight happens where it started, in another dimension ----------------

        bool _inBattle;
        GameObject _rift;
        Material _riftMaterial;
        (bool on, Color color, FogMode mode, float start, float end) _fog;
        const float ArenaMargin = 2f;
        /// <summary>The farthest (map units) an arena moves from its landmark to find open ground.</summary>
        const float BattleSearch = 40f;

        /// <summary>
        /// Brings the campus around the arena for a fight with this Guardian [DECIDED 2026-11-28 by the student: the fight
        /// is fought where it began, as if in another dimension]. The arena (at the world origin) is set on the open ground
        /// nearest the landmark; where the campus is too tight for it, the campus grows around it until it fits. Statues,
        /// light and what the arena covers are hidden; a violet haze and a wall of rising light mark the other dimension.
        /// </summary>
        public void Battle(string guardianId, float arenaRadius)
        {
            var landmark = Spawn;
            foreach (var (id, x, y, _) in Landmarks)
                if (id == guardianId) landmark = new Vector2(x, y);
            var need = (arenaRadius + ArenaMargin) / MetresPerUnit;
            var best = landmark;
            var bestScore = float.MinValue;
            var bestClear = 0f;
            for (var dx = -BattleSearch; dx <= BattleSearch; dx += 2f)
                for (var dy = -BattleSearch; dy <= BattleSearch; dy += 2f)
                {
                    var off = new Vector2(dx, dy);
                    if (off.magnitude > BattleSearch) continue;
                    var p = landmark + off;
                    var clear = Clearance(p);
                    // Room enough matters most; then staying near the landmark.
                    var score = Mathf.Min(clear, need) - 0.25f * off.magnitude;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = p;
                        bestClear = clear;
                    }
                }
            var grow = Mathf.Max(1f, need / Mathf.Max(bestClear, 1f));
            _root.localScale = Vector3.one * grow;
            _root.localPosition = -(Local(best.x, best.y) * grow) + Vector3.down * 0.03f;  // just under the arena floor

            var covered = arenaRadius / (MetresPerUnit * grow);
            foreach (var go in _landmarkProps) go.SetActive(false);
            foreach (var (go, at) in _props) go.SetActive(Vector2.Distance(at, best) > covered + 6f);

            if (!_inBattle)
            {
                _fog = (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
                _inBattle = true;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.42f, 0.34f, 0.58f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 260f;
            Rift(arenaRadius).SetActive(true);
        }

        /// <summary>The rift's light rises; call each frame of the fight.</summary>
        public void BattleTick()
        {
            if (_inBattle && _riftMaterial != null) _riftMaterial.SetTextureOffset("_BaseMap", new Vector2(0f, Time.time * 0.6f));
        }

        void EndBattle()
        {
            _root.localScale = Vector3.one;
            _root.position = Origin;
            foreach (var go in _landmarkProps) go.SetActive(true);
            foreach (var (go, _) in _props) go.SetActive(true);
            if (_rift != null) _rift.SetActive(false);
            if (!_inBattle) return;
            _inBattle = false;
            (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = _fog;
        }

        /// <summary>Distance (map units) from a point to the nearest building, 0 inside one.</summary>
        float Clearance(Vector2 p)
        {
            var least = float.MaxValue;
            foreach (var b in _buildings)
            {
                var dx = Mathf.Max(b.xMin - p.x, 0f, p.x - b.xMax);
                var dy = Mathf.Max(b.yMin - p.y, 0f, p.y - b.yMax);
                least = Mathf.Min(least, Mathf.Sqrt(dx * dx + dy * dy));
            }
            return least;
        }

        /// <summary>An open tube of violet light at the arena's edge, bright at the floor and fading upward.</summary>
        GameObject Rift(float radius)
        {
            if (_rift != null) return _rift;
            const int n = 96;
            const float height = 7f;
            var verts = new Vector3[(n + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new int[n * 6];
            for (var i = 0; i <= n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                var p = new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius);
                verts[i * 2] = p;
                verts[i * 2 + 1] = p + Vector3.up * height;
                uvs[i * 2] = new Vector2(i * 12f / n, 1f);       // streak heads at the floor, trails rising
                uvs[i * 2 + 1] = new Vector2(i * 12f / n, 0f);
                colors[i * 2] = Color.white;
                colors[i * 2 + 1] = new Color(0f, 0f, 0f, 0f);
                if (i == n) break;
                var t = i * 6;
                tris[t] = i * 2; tris[t + 1] = i * 2 + 1; tris[t + 2] = i * 2 + 2;
                tris[t + 3] = i * 2 + 1; tris[t + 4] = i * 2 + 3; tris[t + 5] = i * 2 + 2;
            }
            var mesh = new Mesh { name = "Rift", vertices = verts, uv = uvs, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            _rift = new GameObject("Dimension Rift");
            _rift.transform.SetParent(_root.parent, false);
            _rift.AddComponent<MeshFilter>().sharedMesh = mesh;
            _riftMaterial = PlayerEffects.Additive(Streaks());
            _riftMaterial.SetFloat("_Cull", 0f);  // seen from inside and out
            _riftMaterial.SetColor("_BaseColor", new Color(0.65f, 0.4f, 1f) * 0.8f);
            _rift.AddComponent<MeshRenderer>().sharedMaterial = _riftMaterial;
            return _rift;
        }

        /// <summary>Walks the player with the arrow keys (up is away from the camera) and finds the landmark she is at.</summary>
        public void Update(Keyboard kb, float dt)
        {
            var input = Vector2.zero;
            if (kb != null)
            {
                input.x = (kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (kb.upArrowKey.isPressed ? 1f : 0f) - (kb.downArrowKey.isPressed ? 1f : 0f);
            }
            if (input.sqrMagnitude > 1f) input.Normalize();
            OrbitCamera(Mouse.current);
            // Up walks away from the camera, whichever way it has been turned.
            var velocity = Quaternion.Euler(0f, _yaw, 0f) * new Vector3(input.x, 0f, input.y) * WalkSpeed;

            // Move in map units, then push out of buildings and keep to the campus.
            var p = ToMap(_player.position) + new Vector2(velocity.x, -velocity.z) * (dt / MetresPerUnit);
            var r = BodyRadius / MetresPerUnit;
            foreach (var block in _blocked) p = PushOut(p, block, r);
            p.x = Mathf.Clamp(p.x, 370f, 655f);
            p.y = Mathf.Clamp(p.y, 276f, 814f);
            var before = _player.position;
            _player.position = _root.TransformPoint(Local(p.x, p.y)) + Vector3.up;
            var moved = (_player.position - before) / Mathf.Max(dt, 1e-4f);

            if (_motion != null) _motion.Walk(new Vector2(moved.x, moved.z), dt);
            else if (moved.sqrMagnitude > 0.25f)
                _player.rotation = Quaternion.Slerp(_player.rotation, Quaternion.LookRotation(new Vector3(moved.x, 0f, moved.z)), 1f - Mathf.Exp(-14f * dt));

            Nearby = null;
            var best = Reach;
            foreach (var mark in _landmarks)
            {
                var d = Vector3.Distance(Flat(mark.Position), Flat(_player.position));
                if (d < best)
                {
                    best = d;
                    Nearby = mark.GuardianId;
                }
            }
        }

        /// <summary>Right mouse button held and dragged: turn the camera around her and tilt it; the wheel zooms in and out.</summary>
        void OrbitCamera(Mouse mouse)
        {
            if (mouse == null) return;
            if (mouse.rightButton.isPressed)
            {
                var drag = mouse.delta.ReadValue();
                _yaw += drag.x * 0.25f;
                _pitch = Mathf.Clamp(_pitch - drag.y * 0.2f, 12f, 85f);
            }
            var scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                _distance = Mathf.Clamp(_distance * Mathf.Exp(-Mathf.Sign(scroll) * Mathf.Min(Mathf.Abs(scroll), 120f) * 0.0015f), MinDistance, MaxDistance);
        }

        /// <summary>The equipment page is open: she stands facing the camera, breathing, wearing what is equipped.</summary>
        public void Showcase(float dt)
        {
            _player.rotation = Quaternion.Slerp(_player.rotation, Quaternion.LookRotation(Vector3.back), 1f - Mathf.Exp(-10f * dt));
            _motion?.Walk(Vector2.zero, dt);
        }

        /// <param name="showcase">The equipment page is open: frame her full length on the left of the screen (the page takes the right).</param>
        public void LateUpdate(Camera camera, PlayerProfile profile, float dt, bool showcase = false)
        {
            var pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f);
            foreach (var mark in _landmarks)
            {
                var state = profile != null ? Progress.State(profile, mark.GuardianId, DateTime.UtcNow) : DungeonState.Locked;
                var color = StateColor(state);
                mark.Ring.SetColor("_BaseColor", color * (mark.GuardianId == Nearby ? 1.2f : pulse));
                var open = state == DungeonState.Open;
                var light = open ? new Color(1f, 0.85f, 0.45f) : color * 0.5f;
                mark.Beam.SetColor("_BaseColor", light * (open ? 0.9f : 0.4f));
                mark.Veil.SetColor("_BaseColor", light * (open ? 0.35f : 0.12f));
                mark.Splash.SetColor("_BaseColor", light * (open ? 0.8f + 0.2f * Mathf.Sin(Time.time * 5f) : 0.2f));
                // The streaks pour downward; the veil a little slower, so the two layers shimmer against each other.
                mark.Beam.SetTextureOffset("_BaseMap", new Vector2(0f, Time.time * 1.6f));
                mark.Veil.SetTextureOffset("_BaseMap", new Vector2(0.37f, Time.time * 0.9f));
                var swell = open ? 1f + 0.06f * Mathf.Sin(Time.time * 3f) : 0.5f;
                mark.BeamTransform.localScale = new Vector3(1.4f * swell, 20f, 1.4f * swell);
                mark.SplashTransform.localScale = new Vector3(9f * swell, 9f * swell, 1f);
            }

            // Follow her from behind and above, turned and zoomed by the player (OrbitCamera); straight on for the equipment page.
            var turn = Quaternion.Euler(0f, _yaw, 0f);
            var lookAt = showcase ? _player.position + new Vector3(0.6f, -0.05f, 0f) : _player.position + turn * Vector3.forward * 2f;
            var target = showcase ? lookAt + new Vector3(0f, 0.3f, -4f)
                : _player.position + Quaternion.Euler(_pitch, _yaw, 0f) * new Vector3(0f, 0f, -_distance);
            if (!_cameraPlaced)
            {
                camera.transform.position = target;
                _cameraPlaced = true;
            }
            camera.transform.position = Vector3.SmoothDamp(camera.transform.position, target, ref _cameraVelocity, 0.15f, Mathf.Infinity, dt);
            camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation,
                Quaternion.LookRotation(lookAt - camera.transform.position), 1f - Mathf.Exp(-20f * dt));
        }

        string _notice;
        float _noticeUntil;

        /// <summary>A banner across the top of the campus for a while (the artifact just earned).</summary>
        public void Notify(string text)
        {
            _notice = text;
            _noticeUntil = Time.time + 8f;
        }

        public void ClearNotice() => _notice = null;

        static Texture2D _streaks;

        /// <summary>Vertical streaks of light, each brightest at its leading (lower) end and fading behind: falling light.</summary>
        static Texture2D Streaks()
        {
            if (_streaks != null) return _streaks;
            const int w = 64, h = 256;
            var px = new Color32[w * h];
            var rng = new System.Random(5);
            for (var x = 0; x < w; x++)
            {
                var strength = 0.25f + 0.75f * (float)rng.NextDouble();
                var length = 40 + rng.Next(120);
                var start = rng.Next(h);
                for (var y = 0; y < h; y++)
                {
                    var along = ((y - start) % h + h) % h;  // 0 at the head, growing upward behind it
                    var trail = along < length ? Mathf.Pow(1f - along / (float)length, 1.5f) : 0f;
                    var v = Mathf.Clamp01(0.18f + strength * trail);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(v * 255f));
                }
            }
            _streaks = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            _streaks.SetPixels32(px);
            _streaks.Apply();
            return _streaks;
        }

        /// <summary>Names over the landmarks and the hub's own HUD, in GUI coordinates at the given scale.</summary>
        public void DrawGui(Camera camera, float scale, float w, float h, GUIStyle label, GUIStyle center, PlayerProfile profile)
        {
            foreach (var mark in _landmarks)
            {
                var g = PrototypeContent.GuardianById(mark.GuardianId);
                var screen = camera.WorldToScreenPoint(mark.Position + Vector3.up * 6f);
                if (screen.z <= 0f) continue;
                var at = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
                var state = profile != null ? Progress.State(profile, mark.GuardianId, DateTime.UtcNow) : DungeonState.Locked;
                var box = new Rect(at.x - 130f, at.y - 44f, 260f, 44f);
                Fill(box, new Color(0f, 0f, 0f, 0.6f));
                GUI.Label(new Rect(box.x, box.y + 2f, box.width, 22f), $"{g.Landmark}", center);
                GUI.Label(new Rect(box.x, box.y + 21f, box.width, 20f), $"{g.Name}: {StateText(state)}", center);
            }

            if (profile != null)
            {
                var build = Progress.Build(profile);
                var top = new Rect(16f, 16f, 470f, 54f);
                Fill(top, new Color(0f, 0f, 0f, 0.6f));
                GUI.Label(new Rect(28f, 18f, 450f, 24f), "Columbia University, Morningside campus", label);
                GUI.Label(new Rect(28f, 42f, 450f, 24f),
                    $"{GameSession.Account?.Username}   gear score {build.GearScore}   {profile.Artifacts.Count} artifacts", label);
            }

            if (_notice != null && Time.time < _noticeUntil)
            {
                var fade = Mathf.Clamp01((_noticeUntil - Time.time) / 1f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, fade);
                var banner = new Rect(w * 0.5f - 330f, 86f, 660f, 54f);
                Fill(banner, new Color(0.45f, 0.32f, 0.05f, 0.92f));
                Fill(new Rect(banner.x, banner.yMax - 3f, banner.width, 3f), new Color(1f, 0.8f, 0.3f));
                GUI.Label(banner, _notice, center);
                GUI.color = old;
            }

            var help = new Rect(w * 0.5f - 400f, h - 34f, 800f, 26f);
            Fill(help, new Color(0f, 0f, 0f, 0.55f));
            GUI.Label(help, "Arrow keys: walk     Right-drag: turn camera     Wheel: zoom     I: equipment     Tab: quest list", center);
            GUI.Label(new Rect(w - 420f, h - 24f, 410f, 20f), "Map: Columbia University Morningside campus map (2015)", label);

            if (Nearby == null || profile == null) return;
            var guardian = PrototypeContent.GuardianById(Nearby);
            var now = Progress.State(profile, Nearby, DateTime.UtcNow);
            var prompt = now switch
            {
                DungeonState.Open => $"Enter: challenge {guardian.Name}",
                DungeonState.Resting => RestingText(profile, Nearby),
                DungeonState.Revisit => $"E: visit the {guardian.Landmark} again (simulated check-in)",
                _ => $"E: visit the {guardian.Landmark} (simulated check-in) to open its dungeon",
            };
            var panel = new Rect(w * 0.5f - 300f, h - 120f, 600f, 52f);
            Fill(panel, now == DungeonState.Open ? new Color(0.45f, 0.3f, 0.02f, 0.85f) : new Color(0.1f, 0.12f, 0.2f, 0.85f));
            GUI.Label(panel, prompt, center);
        }

        static string RestingText(PlayerProfile profile, string guardianId)
        {
            var wait = Progress.ReopensAt(profile, guardianId).Value - DateTime.UtcNow;
            return $"Beaten. The Guardian rests: back in {wait.Days} d {wait.Hours} h";
        }

        static string StateText(DungeonState state) => state switch
        {
            DungeonState.Open => "dungeon open",
            DungeonState.Resting => "resting",
            DungeonState.Revisit => "returned: visit again",
            _ => "locked: visit to open",
        };

        static Color StateColor(DungeonState state) => state switch
        {
            DungeonState.Open => new Color(1f, 0.75f, 0.2f),
            DungeonState.Resting => new Color(0.35f, 0.35f, 0.4f),
            _ => new Color(0.35f, 0.6f, 1f),
        };

        // ---------------- Building the campus ----------------

        static Texture2D LoadMap()
        {
            var path = Path.Combine(Application.streamingAssetsPath, "campus_map.png");
            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!texture.LoadImage(File.ReadAllBytes(path))) return null;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 8;
                return texture;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"campus_map_missing path={path}: {e.Message}");
                return null;
            }
        }

        /// <summary>Hub-local position of a map point (x east, z north).</summary>
        static Vector3 Local(float x, float y) => new Vector3((x - Spawn.x) * MetresPerUnit, 0f, (Spawn.y - y) * MetresPerUnit);

        Vector2 ToMap(Vector3 world)
        {
            var local = _root.InverseTransformPoint(world);
            return new Vector2(Spawn.x + local.x / MetresPerUnit, Spawn.y - local.z / MetresPerUnit);
        }

        static Vector2 Uv(float x, float y) =>
            new Vector2((x - CropLeft) / (CropRight - CropLeft), 1f - (y - CropTop) / (CropBottom - CropTop));

        static Mesh MapQuad(float x0, float y0, float x1, float y1, float height)
        {
            var mesh = new Mesh { name = "Map" };
            mesh.vertices = new[]
            {
                Local(x0, y1) + Vector3.up * height, Local(x0, y0) + Vector3.up * height,
                Local(x1, y0) + Vector3.up * height, Local(x1, y1) + Vector3.up * height,
            };
            mesh.uv = new[] { Uv(x0, y1), Uv(x0, y0), Uv(x1, y0), Uv(x1, y1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A box on a footprint: stone walls (submesh 0) and the map on its roof (submesh 1), so its name shows from above.</summary>
        static Mesh BuildingMesh(float x0, float y0, float x1, float y1, float height)
        {
            var up = Vector3.up * height;
            Vector3 sw = Local(x0, y1), nw = Local(x0, y0), ne = Local(x1, y0), se = Local(x1, y1);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var walls = new List<int>();
            void Wall(Vector3 a, Vector3 b)
            {
                var i = vertices.Count;
                vertices.AddRange(new[] { a, a + up, b + up, b });
                uvs.AddRange(new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
                walls.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Wall(sw, se); Wall(se, ne); Wall(ne, nw); Wall(nw, sw);
            var r = vertices.Count;
            vertices.AddRange(new[] { sw + up, nw + up, ne + up, se + up });
            uvs.AddRange(new[] { Uv(x0, y1), Uv(x0, y0), Uv(x1, y0), Uv(x1, y1) });
            var mesh = new Mesh { name = "Building" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(walls, 0);
            mesh.SetTriangles(new[] { r, r + 1, r + 2, r, r + 2, r + 3 }, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        Transform Box(string name, Vector3 local, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cube, name, local, size, material);

        Transform Cylinder(string name, Vector3 local, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cylinder, name, local, size, material);

        Transform Primitive(PrimitiveType type, string name, Vector3 local, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_root, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        /// <summary>
        /// A building modelled in Blender, from Resources, fitted to its map footprint: turned to face its way (yaw from
        /// south), scaled to the footprint's length along its front and centred on it. Low Library (tools/low_library)
        /// instead keeps its back on the footprint's north edge, with its steps running south toward the Alma Mater.
        /// False when it is missing.
        /// </summary>
        bool Model(string resource, string name, Shader lit, float x0, float y0, float x1, float y1, float yaw)
        {
            var prefab = Resources.Load<GameObject>(resource);
            if (prefab == null) return false;
            var model = UnityEngine.Object.Instantiate(prefab, _root, false);
            model.name = name;
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation;
            var sideways = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f;  // facing east or west: the front runs north–south
            var renderers = model.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
                r.sharedMaterials = r.sharedMaterials.Select(m => BuildingMaterial(m != null ? m.name : "", lit)).ToArray();
            foreach (var c in model.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            if (renderers.Length == 0) return true;

            Bounds Measure()
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                return b;
            }
            var bounds = Measure();
            if (bounds.size.x < 1e-3f || bounds.size.z < 1e-3f) return true;
            model.transform.localScale *= sideways ? (y1 - y0) * MetresPerUnit / bounds.size.z : (x1 - x0) * MetresPerUnit / bounds.size.x;
            bounds = Measure();
            var lowLibrary = name == "Low Library";
            var anchor = _root.TransformPoint(Local((x0 + x1) * 0.5f, lowLibrary ? y0 : (y0 + y1) * 0.5f));
            model.transform.position += new Vector3(anchor.x - bounds.center.x, _root.position.y - bounds.min.y,
                anchor.z - (lowLibrary ? bounds.max.z : bounds.center.z));
            bounds = Measure();
            var sw = ToMap(new Vector3(bounds.min.x, 0f, bounds.min.z));
            var ne = ToMap(new Vector3(bounds.max.x, 0f, bounds.max.z));
            _blocked.Add(Rect.MinMaxRect(sw.x, ne.y, ne.x, sw.y));
            _buildings.Add(Rect.MinMaxRect(sw.x, ne.y, ne.x, sw.y));
            return true;
        }

        readonly Dictionary<string, Material> _buildingMaterials = new Dictionary<string, Material>();

        /// <summary>The URP material for a Blender material name (the build scripts' names), shared by every building.</summary>
        Material BuildingMaterial(string name, Shader lit)
        {
            var key = name.Split(' ', '.')[0];
            if (_buildingMaterials.TryGetValue(key, out var m)) return m;
            var (color, smooth, metal) = key switch
            {
                "LimestoneLight" => (new Color(0.86f, 0.8f, 0.68f), 0.15f, 0f),
                "Concrete" => (new Color(0.8f, 0.77f, 0.7f), 0.1f, 0f),
                "Brick" => (new Color(0.36f, 0.14f, 0.1f), 0.1f, 0f),
                "BrickRed" => (new Color(0.6f, 0.17f, 0.12f), 0.1f, 0f),
                "Window" => (new Color(0.05f, 0.06f, 0.08f), 0.8f, 0f),
                "Glass" => (new Color(0.35f, 0.47f, 0.6f), 0.85f, 0.3f),
                "Door" => (new Color(0.16f, 0.18f, 0.18f), 0.5f, 0.4f),
                "Dome" => (new Color(0.6f, 0.6f, 0.58f), 0.2f, 0f),
                "Verdigris" => (new Color(0.28f, 0.48f, 0.42f), 0.35f, 0.3f),
                "Bronze" => (new Color(0.12f, 0.16f, 0.13f), 0.5f, 0.8f),
                "Inscription" => (new Color(0.4f, 0.36f, 0.3f), 0.1f, 0f),
                "Bark" => (new Color(0.24f, 0.2f, 0.16f), 0.05f, 0f),
                "Leaves" => (new Color(0.2f, 0.4f, 0.13f), 0.1f, 0f),
                _ => (new Color(0.8f, 0.74f, 0.62f), 0.1f, 0f),  // limestone
            };
            m = new Material(lit);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return _buildingMaterials[key] = m;
        }

        static Font _font;

        /// <summary>The building's name lying flat on its roof, reading from the south (the camera); along a long, narrow building.</summary>
        void RoofLabel(string name, float x0, float y0, float x1, float y1, float height)
        {
            _font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) return;
            float width = (x1 - x0) * MetresPerUnit, depth = (y1 - y0) * MetresPerUnit;
            var centre = Local((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            // Low Library's dome fills the middle of its roof: put the name by its south edge.
            if (name == "Low Library") centre.z -= depth * 0.5f - 3f;
            var go = new GameObject(name + " Label");
            go.transform.SetParent(_root, false);
            var text = go.AddComponent<TextMesh>();
            text.text = name;
            text.font = _font;
            text.fontSize = 64;
            text.characterSize = 0.3f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = new Color(0.18f, 0.16f, 0.14f);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _font.material;
            var along = depth > width * 1.5f;
            go.transform.localPosition = centre + Vector3.up * (height + 0.02f);
            go.transform.localRotation = Quaternion.Euler(90f, along ? -90f : 0f, 0f);
            // Shrink to fit the roof (a margin either side); never grow past the base size.
            var size = renderer.bounds.size;
            var length = along ? size.z : size.x;
            var room = (along ? depth : width) * 0.85f;
            if (length > room && length > 1e-3f) go.transform.localScale = Vector3.one * (room / length);
        }

        /// <summary>The particle shader multiplies by vertex colour; built-in primitives have none, so give this one white.</summary>
        static void WhiteVertexColors(Transform t)
        {
            var filter = t.GetComponent<MeshFilter>();
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            var colors = new Color[mesh.vertexCount];
            for (var i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.colors = colors;
            filter.sharedMesh = mesh;
        }

        /// <summary>The big tree (tools/campus_buildings big_tree), about 9 m tall; its trunk blocks the way.</summary>
        void Tree(Shader lit)
        {
            var prefab = Resources.Load<GameObject>("big_tree");
            if (prefab == null) return;
            var tree = UnityEngine.Object.Instantiate(prefab, _root, false);
            tree.name = "Big Tree";
            tree.transform.localPosition = Local(BigTree.x, BigTree.y);
            foreach (var r in tree.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m => BuildingMaterial(m != null ? m.name : "", lit)).ToArray();
            foreach (var c in tree.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            FitHeight(tree, 9f);
            _props.Add((tree, BigTree));
            var r0 = 0.6f / MetresPerUnit;
            _blocked.Add(new Rect(BigTree.x - r0, BigTree.y - r0, r0 * 2f, r0 * 2f));
        }

        /// <summary>A Low Plaza fountain: a round stone basin of water with a bowl on a pedestal; it blocks the way.</summary>
        void Fountain(Vector3 at, Material stone, Shader lit)
        {
            var water = new Material(lit);
            water.SetColor("_BaseColor", new Color(0.2f, 0.4f, 0.5f));
            water.SetFloat("_Smoothness", 0.95f);
            var fountain = new GameObject("Fountain").transform;
            fountain.SetParent(_root, false);
            foreach (var part in new[]
            {
                Cylinder("Fountain basin", at + Vector3.up * 0.3f, new Vector3(5f, 0.3f, 5f), stone),
                Cylinder("Fountain water", at + Vector3.up * 0.55f, new Vector3(4.4f, 0.05f, 4.4f), water),
                Cylinder("Fountain pedestal", at + Vector3.up * 1.0f, new Vector3(0.5f, 0.7f, 0.5f), stone),
                Cylinder("Fountain bowl", at + Vector3.up * 1.75f, new Vector3(1.8f, 0.12f, 1.8f), stone),
                Cylinder("Fountain bowl water", at + Vector3.up * 1.85f, new Vector3(1.5f, 0.03f, 1.5f), water),
            }) part.SetParent(fountain, true);
            var map = ToMap(_root.TransformPoint(at));
            _props.Add((fountain.gameObject, map));
            var r = 2.5f / MetresPerUnit;
            _blocked.Add(new Rect(map.x - r, map.y - r, r * 2f, r * 2f));
        }

        static void FitHeight(GameObject model, float height)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            if (bounds.size.y > 1e-3f) model.transform.localScale *= height / bounds.size.y;
        }

        static Vector2 PushOut(Vector2 p, Rect block, float radius)
        {
            var grown = Rect.MinMaxRect(block.xMin - radius, block.yMin - radius, block.xMax + radius, block.yMax + radius);
            if (!grown.Contains(p)) return p;
            float left = p.x - grown.xMin, right = grown.xMax - p.x, top = p.y - grown.yMin, bottom = grown.yMax - p.y;
            var least = Mathf.Min(Mathf.Min(left, right), Mathf.Min(top, bottom));
            if (least == left) p.x = grown.xMin;
            else if (least == right) p.x = grown.xMax;
            else if (least == top) p.y = grown.yMin;
            else p.y = grown.yMax;
            return p;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void Fill(Rect r, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
