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
    /// Morningside campus built at run time on a drawing of its ground (StreamingAssets/campus_map.png: the campus
    /// between 120th and 114th Streets, its paving, lawns and the streets round it, drawn by tools/campus_map/draw_ground.py;
    /// our own drawing since 2026-12-04, the university.s map until then; tools/campus_map.md). It lies on the ground; each building is a stone box
    /// on its footprint, without a name. Each Guardian stands as
    /// a statue at its landmark, with a ring and a beam of light showing whether its dungeon is locked, open, or resting.
    /// The quest list stays as the fallback (Tab).
    /// </summary>
    public sealed partial class CampusHub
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
            ("origin_sage", 396f, 629.5f, -90f),  // the boss: before the main gate, at the west end of College Walk, facing in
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

        // ---------------- Relief: the campus climbs from south to north, by the stairs the map draws ----------------

        /// <summary>
        /// Ground heights in metres [DECIDED 2026-11-30 by the student: the campus is not flat; the stairs drawn on the
        /// map are stairs, and it rises from south to north]. College Walk is 0. South Field lies below it; Low Plaza, the
        /// upper campus around Low Library, Low's own podium and the north campus behind Uris each stand higher.
        /// </summary>
        const float SouthField = -1.2f, LowPlaza = 1.2f, UpperCampus = 3.2f, LowPodium = 5.2f, NorthCampus = 5.6f;
        /// <summary>
        /// Low Plaza's sunken floor, and the middle of the south campus that South Field's stairs lead down to (map units,
        /// west and east edges). The plaza stops short of Dodge and Kent: between each and the plaza's side stair runs a
        /// walk at the upper campus's level [2026-11-30, the student: those stairs do not lead into the buildings].
        /// </summary>
        const float PlazaWest = 460f, PlazaEast = 565f, FieldWest = 456f, FieldEast = 570f;
        /// <summary>The height of one step, about; each stair is cut into the whole number of steps nearest to it.</summary>
        const float Riser = 0.16f;

        /// <summary>
        /// The stairs, traced from the map (map units: left, top, right, bottom): each climbs from <c>low</c> at one edge
        /// to <c>high</c> at the opposite one; <c>rises</c> names the edge where it is high (N, W or E). The ground under
        /// a stair is a slope; with <c>steps</c> it is covered by stone steps, without it stays a slope (a lawn bank).
        /// </summary>
        static readonly (float x0, float y0, float x1, float y1, float low, float high, char rises, bool steps)[] Stairs =
        {
            (FieldWest, 647.6f, FieldEast, 651.8f, SouthField, 0f, 'N', true),            // College Walk down to South Field
            (405.7f, 676.4f, 425f, 681.5f, SouthField, 0f, 'N', true),                    // into the quad before Furnald
            (600f, 674f, 619f, 680.5f, SouthField, 0f, 'N', true),                        // into the quad before Hartley
            (PlazaWest, 604.5f, PlazaEast, 611f, 0f, LowPlaza, 'N', true),                // College Walk up to Low Plaza
            (488.9f, 566f, 535.7f, 579f, LowPlaza, UpperCampus, 'N', true),               // the Alma Mater's steps
            (PlazaWest, 566f, 488.9f, 579f, LowPlaza, UpperCampus, 'N', false),           // the lawn bank west of them
            (535.7f, 566f, PlazaEast, 579f, LowPlaza, UpperCampus, 'N', false),           // the lawn bank east of them
            (PlazaWest, 588f, 466.5f, 593.6f, LowPlaza, UpperCampus, 'W', true),          // Low Plaza's west side stair, up to the walk by Dodge
            (558.5f, 588f, PlazaEast, 593.6f, LowPlaza, UpperCampus, 'E', true),          // Low Plaza's east side stair, up to the walk by Kent
            (497f, 546.4f, 527f, 558.7f, UpperCampus, LowPodium, 'N', true),              // Low Library's steps
            (465f, 387f, 472f, 399f, UpperCampus, NorthCampus, 'N', true),                // between Havemeyer and Uris
            (550f, 390f, 573f, 402f, UpperCampus, NorthCampus, 'N', true),                // between Uris and Schermerhorn
        };

        static int StepCount(float low, float high) => Mathf.Max(2, Mathf.RoundToInt((high - low) / Riser));

        /// <summary>
        /// How far above the slope she stands on a stair: half a step, so her feet neither sink into the steps (which lie
        /// on the slope, each top level with the slope at its upper edge) nor hop from one to the next.
        /// </summary>
        static float StepLift(float x, float y)
        {
            foreach (var s in Stairs)
                if (s.steps && x >= s.x0 && x <= s.x1 && y >= s.y0 && y <= s.y1)
                    return 0.5f * (s.high - s.low) / StepCount(s.low, s.high);
            return 0f;
        }

        /// <summary>The stone steps of every stair; shown only while the relief is on.</summary>
        readonly List<GameObject> _steps = new List<GameObject>();

        /// <summary>Lays each stair's steps on its slope: equal treads across the stair, the first riser at its low edge.</summary>
        void BuildSteps(Material stone)
        {
            foreach (var s in Stairs)
            {
                if (!s.steps) continue;
                var n = StepCount(s.low, s.high);
                var along = s.rises == 'N' ? s.y1 - s.y0 : s.x1 - s.x0;  // map units from the low edge to the high edge
                for (var i = 0; i < n; i++)
                {
                    float a = along * i / n, b = along * (i + 1) / n;    // this tread, measured from the low edge
                    float x0 = s.x0, x1 = s.x1, y0 = s.y0, y1 = s.y1;
                    if (s.rises == 'N') { y1 = s.y1 - a; y0 = s.y1 - b; }
                    else if (s.rises == 'W') { x1 = s.x1 - a; x0 = s.x1 - b; }
                    else { x0 = s.x0 + a; x1 = s.x0 + b; }
                    float top = s.low + (s.high - s.low) * (i + 1) / n, bottom = s.low - 0.3f;
                    var centre = Local((x0 + x1) * 0.5f, (y0 + y1) * 0.5f) + Vector3.up * (top + bottom) * 0.5f;
                    var step = Box("Step", centre, new Vector3((x1 - x0) * MetresPerUnit, top - bottom, (y1 - y0) * MetresPerUnit), stone);
                    step.gameObject.SetActive(_relief);
                    _steps.Add(step.gameObject);
                }
            }
        }

        /// <summary>Height of the campus ground at a map point, in metres above College Walk.</summary>
        public static float HeightAt(float x, float y)
        {
            if (x > CampusEast) return 0f;  // the avenue east of the campus lies level, below the upper campus
            foreach (var s in Stairs)
            {
                if (x < s.x0 || x > s.x1 || y < s.y0 || y > s.y1) continue;
                var t = s.rises == 'N' ? (s.y1 - y) / (s.y1 - s.y0) : s.rises == 'W' ? (s.x1 - x) / (s.x1 - s.x0) : (x - s.x0) / (s.x1 - s.x0);
                return Mathf.Lerp(s.low, s.high, Mathf.Clamp01(t));
            }
            if (y < 395f) return NorthCampus;
            if (y < 546.4f && y > 470f && x > 476f && x < 549f) return LowPodium;
            if (y < 566f) return UpperCampus;
            if (y < 611f) return x > PlazaWest && x < PlazaEast ? LowPlaza : UpperCampus;
            if (y < 647.6f) return 0f;
            // South of College Walk: the middle drops at once; the sides stay level as far as their quads' stairs.
            if (x > FieldWest && x < FieldEast) return SouthField;
            return y < 679f ? 0f : SouthField;
        }

        /// <summary>The lowest ground just outside a footprint: where a building stands, so its doors meet the low side.</summary>
        static float BaseHeight(float x0, float y0, float x1, float y1)
        {
            var lowest = float.MaxValue;
            for (var i = 0; i <= 8; i++)
            {
                float x = Mathf.Lerp(x0, x1, i / 8f), y = Mathf.Lerp(y0, y1, i / 8f);
                lowest = Mathf.Min(lowest, Mathf.Min(Mathf.Min(HeightAt(x, y0 - 1f), HeightAt(x, y1 + 1f)), Mathf.Min(HeightAt(x0 - 1f, y), HeightAt(x1 + 1f, y))));
            }
            return lowest;
        }

        /// <summary>Everything standing on the ground, with the height it is raised by while the relief is on.</summary>
        readonly List<(Transform t, float height)> _raised = new List<(Transform, float)>();
        Mesh _groundMesh;
        Vector3[] _groundFlat, _groundRelief;
        bool _relief;

        void Raise(Transform t, float height)
        {
            if (t == null || Mathf.Abs(height) < 1e-4f) return;
            _raised.Add((t, height));
            if (_relief) t.localPosition += Vector3.up * height;
        }

        /// <summary>
        /// Turns the relief on (the campus hub) or off (a battle: the fight's rules are flat, so the other dimension it is
        /// fought in is the campus pressed level). The ground and everything raised on it move together.
        /// </summary>
        void SetRelief(bool on)
        {
            if (on == _relief) return;
            _relief = on;
            foreach (var (t, height) in _raised)
                if (t != null) t.localPosition += Vector3.up * (on ? height : -height);
            foreach (var step in _steps) step.SetActive(on);
            if (_groundMesh != null)
            {
                _groundMesh.vertices = on ? _groundRelief : _groundFlat;
                _groundMesh.RecalculateNormals();
                _groundMesh.RecalculateTangents();  // the detail normal map is laid in tangent space
                _groundMesh.RecalculateBounds();
            }
        }

        /// <summary>What a cell of the ground is surfaced with, read from the map's colour there: 0 grass, 1 paving, 2 Low Plaza's brick.</summary>
        static int Surface(Color32 c) =>
            c.g > c.r + 25 && c.g > c.b + 25 ? 0 : c.r > 120 && c.r > c.g + 50 && c.r > c.b + 50 ? 2 : 1;

        /// <summary>
        /// The map as a grid that follows the relief (a vertex every map unit, half a metre, so a ledge is that narrow), in
        /// three submeshes by surface (<see cref="Surface"/>) so each can carry its own detail texture.
        /// </summary>
        Mesh MapGrid(Texture2D map)
        {
            Color32[] pixels = null;
            try { if (map != null && map.isReadable) pixels = map.GetPixels32(); }
            catch (Exception e) { Debug.LogWarning($"campus_map_unreadable: {e.Message}"); }
            const float step = 1f;
            int nx = Mathf.CeilToInt((CropRight - CropLeft) / step) + 1, ny = Mathf.CeilToInt((CropBottom - CropTop) / step) + 1;
            _groundFlat = new Vector3[nx * ny];
            _groundRelief = new Vector3[nx * ny];
            var uv = new Vector2[nx * ny];
            for (var j = 0; j < ny; j++)
            for (var i = 0; i < nx; i++)
            {
                float x = Mathf.Min(CropLeft + i * step, CropRight), y = Mathf.Min(CropTop + j * step, CropBottom);
                var k = j * nx + i;
                _groundFlat[k] = Local(x, y);
                _groundRelief[k] = Local(x, y) + Vector3.up * HeightAt(x, y);
                uv[k] = Uv(x, y);
            }
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (var j = 0; j < ny - 1; j++)
            for (var i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;  // rows run south as j grows, so (a, b, c) faces up
                var surface = 1;
                if (pixels != null)
                {
                    // The map's colour at the middle of the cell (the image's rows run up from its bottom).
                    var at = Uv(CropLeft + (i + 0.5f) * step, CropTop + (j + 0.5f) * step);
                    int px = Mathf.Clamp((int)(at.x * map.width), 0, map.width - 1), py = Mathf.Clamp((int)(at.y * map.height), 0, map.height - 1);
                    surface = Surface(pixels[py * map.width + px]);
                }
                triangles[surface].AddRange(new[] { a, b, c, b, d, c });
            }
            _groundMesh = new Mesh { name = "Map", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _groundMesh.vertices = _groundFlat;
            _groundMesh.uv = uv;
            _groundMesh.subMeshCount = 3;
            for (var s = 0; s < 3; s++) _groundMesh.SetTriangles(triangles[s], s);
            _groundMesh.RecalculateNormals();
            _groundMesh.RecalculateTangents();
            _groundMesh.RecalculateBounds();
            return _groundMesh;
        }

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

        readonly List<Landmark> _landmarks = new List<Landmark>();
        Vector3 _cameraVelocity;
        bool _cameraPlaced;
        /// <summary>The campus camera: right-drag turns it around her (yaw) and tilts it (pitch), the wheel zooms (distance).</summary>
        float _yaw, _pitch = DefaultPitch, _distance = DefaultDistance;
        // Behind her and a little above (30° down from about 5.5 m up and 9.5 m back), close enough to see her; it was a
        // steep, far look down (55.6° from 23 m) that made her tiny. The player can still tilt and zoom out to that.
        const float DefaultPitch = 30f, DefaultDistance = 11f, MinDistance = 6f, MaxDistance = 70f;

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
            _mapTexture = texture;
            if (texture != null) map.SetTexture("_BaseMap", texture);
            else map.SetColor("_BaseColor", new Color(0.55f, 0.7f, 0.55f));
            // The ground close up [2026-12-01, the student: the map alone was too plain underfoot]: the map still gives
            // every place its colour, and a tiling detail texture over it gives the surface (blades of grass, the walks'
            // hexagonal pavers, Low Plaza's brick), lit and shadowed like everything else. Without the textures the map
            // is drawn as before.
            var grounds = new[]
            {
                GroundMaterial(lit, texture, "grass", 3f) ?? map,
                GroundMaterial(lit, texture, "paving", 2.4f) ?? map,
                GroundMaterial(lit, texture, "plaza", 2f) ?? map,
            };
            var stone = new Material(lit);
            stone.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.74f));
            stone.SetFloat("_Smoothness", 0.1f);

            // The streets around the crop, then the map itself.
            var street = new Material(lit);
            street.SetColor("_BaseColor", new Color(0.78f, 0.78f, 0.76f));
            // Under the lowest ground (South Field): at College Walk's level this slab covered the sunken lawns.
            Box("Streets", new Vector3(0f, SouthField - 0.06f, 0f), new Vector3(800f, 0.1f, 800f), street);
            var ground = new GameObject("Campus Map");
            ground.transform.SetParent(_root, false);
            ground.AddComponent<MeshFilter>().sharedMesh = MapGrid(texture);
            ground.AddComponent<MeshRenderer>().sharedMaterials = grounds;

            // The modelled buildings, when they are in the build; otherwise (and for the rest) a plain box (no names: the buildings are scenery [DECIDED 2026-12-04 by the student]).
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
                // Roofs in the wall stone [DECIDED 2026-11-28: the map's blue is only map colouring].
                var wall = BuildingMaterial("LimestoneLight", lit);
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { wall, wall };
                _blocked.Add(Rect.MinMaxRect(b.x0, b.y0, b.x1, b.y1));
                _buildings.Add(Rect.MinMaxRect(b.x0, b.y0, b.x1, b.y1));
                _structures.Add(new Structure { Root = go, Map = Rect.MinMaxRect(b.x0, b.y0, b.x1, b.y1) });
                var ground0 = BaseHeight(b.x0, b.y0, b.x1, b.y1);
                Raise(go.transform, ground0);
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
            Raise(dome.transform, LowPodium);

            BuildSteps(stone);
            Tree(lit);
            MainGate(stone, lit);
            foreach (var f in Fountains) Fountain(Local(f.x, f.y), stone, lit);

            foreach (var (id, x, y, yaw) in Landmarks)
            {
                var at = Local(x, y);
                var markHeight = HeightAt(x, y);
                var mark = new Landmark { GuardianId = id, Position = _root.TransformPoint(at) + Vector3.up * markHeight };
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
                foreach (var t in new[] { ring, mark.BeamTransform, mark.VeilTransform, mark.SplashTransform, pedestal })
                {
                    _landmarkProps.Add(t.gameObject);
                    Raise(t, markHeight);
                }
                _blocked.Add(new Rect(x - 1.1f / MetresPerUnit, y - 1.1f / MetresPerUnit, 2.2f / MetresPerUnit, 2.2f / MetresPerUnit));
                var model = statue?.Invoke(id);
                if (model != null)
                {
                    model.transform.SetParent(_root, false);
                    model.transform.localPosition = at + Vector3.up * 0.8f;
                    model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);  // models face -Z (south) at yaw 0
                    FitHeight(model, 3.6f);
                    _landmarkProps.Add(model);
                    Raise(model.transform, markHeight);
                }
                _landmarks.Add(mark);
            }
            BuildField(statue, stone);
            Enter(null);
        }

        /// <summary>Puts the player back on campus: by the landmark she came from, or on College Walk.</summary>
        public void Enter(string fromGuardian)
        {
            var spot = Spawn;
            foreach (var (id, x, y, _) in Landmarks)
                if (id == fromGuardian)
                {
                    var away = (Spawn - new Vector2(x, y)).normalized;
                    spot = new Vector2(x, y) + away * (Reach * 0.7f / MetresPerUnit);
                }
            EnterAt(spot);
        }

        /// <summary>Puts the player back on campus at a map point (where a hunt began).</summary>
        public void EnterAt(Vector2 spot)
        {
            EndBattle();
            _player.position = _root.TransformPoint(Local(spot.x, spot.y)) + Vector3.up * (1f + HeightAt(spot.x, spot.y) + StepLift(spot.x, spot.y));
            _player.rotation = Quaternion.LookRotation(Vector3.forward);
            _motion?.Reset();
            _cameraPlaced = false;
        }

        // ---------------- Battle: the fight happens where it started, in another dimension ----------------

        /// <summary>Something on campus a battle's arena can take in: a building (cut into pieces) or a prop (whole).</summary>
        sealed class Structure
        {
            public GameObject Root;
            public Rect Map;
            public bool Prop;
        }

        readonly List<Structure> _structures = new List<Structure>();
        bool _inBattle;
        GameObject _rift;
        Transform _riftWall, _riftVeil, _riftBand;
        Material _riftMaterial;
        (bool on, Color color, FogMode mode, float start, float end) _fog;
        /// <summary>The battle's pieces of buildings and props: what each structure index shows, and what was made for it.</summary>
        readonly List<List<GameObject>> _pieceViews = new List<List<GameObject>>();
        readonly List<(Vector2 min, Vector2 max)> _obstacles = new List<(Vector2, Vector2)>();
        readonly List<GameObject> _made = new List<GameObject>();
        readonly List<Renderer> _hidden = new List<Renderer>();
        readonly List<GameObject> _hiddenObjects = new List<GameObject>();
        readonly List<(Transform t, Vector3 v, Vector3 spin, float until)> _debris = new List<(Transform, Vector3, Vector3, float)>();
        Material _debrisMaterial;
        /// <summary>Pieces of buildings inside the arena are cut on this grid (metres).</summary>
        const float PieceSize = 4f;

        public bool InBattle => _inBattle;
        /// <summary>The structures inside the arena, in arena coordinates (x, z), in the order the fight numbers them.</summary>
        public IReadOnlyList<(Vector2 min, Vector2 max)> BattleObstacles => _obstacles;

        /// <summary>
        /// Brings the campus around the arena for a fight with this Guardian [DECIDED 2026-11-28 by the student: the fight
        /// is fought where it began, as if in another dimension]. The arena (radius <paramref name="arenaRadius"/>, at the
        /// parent's origin) is centred on the Guardian's own landmark; the campus's ground is its floor. The buildings and
        /// props inside it are cut into pieces the fight can break (Combat Spec 4.12). Statues and light are hidden; a violet
        /// haze, a dense band of violet fog and a wall of rising light mark the edge of the other dimension.
        /// </summary>
        public void Battle(string guardianId, float arenaRadius)
        {
            var landmark = Spawn;
            foreach (var (id, x, y, _) in Landmarks)
                if (id == guardianId) landmark = new Vector2(x, y);
            BattleAt(landmark, arenaRadius);
        }

        /// <summary>The same for a fight anywhere on the map (a field monster's): the arena is centred on the map point.</summary>
        public void BattleAt(Vector2 landmark, float arenaRadius)
        {
            EndBattle();
            SetRelief(false);  // the fight is on level ground
            _root.localScale = Vector3.one;
            _root.localPosition = -Local(landmark.x, landmark.y) + Vector3.down * 0.03f;  // just under the arena's effects
            foreach (var go in _landmarkProps) go.SetActive(false);
            if (_arrow != null) _arrow.gameObject.SetActive(false);
            FullMap = false;
            CutStructures(arenaRadius);
            GatherWalls();

            _fog = (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            _inBattle = true;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.42f, 0.34f, 0.58f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 220f;
            Rift().SetActive(true);
            BattleTick(arenaRadius);
        }

        /// <summary>Each frame of the fight: the rift follows the arena's edge as it closes; debris falls.</summary>
        public void BattleTick(float arenaRadius)
        {
            if (!_inBattle) return;
            if (_riftMaterial != null) _riftMaterial.SetTextureOffset("_BaseMap", new Vector2(0f, Time.time * 0.6f));
            foreach (var t in new[] { _riftWall, _riftVeil, _riftBand })
                if (t != null) t.localScale = new Vector3(arenaRadius, 1f, arenaRadius);
            var dt = Time.deltaTime;
            for (var i = _debris.Count - 1; i >= 0; i--)
            {
                var (t, v, spin, until) = _debris[i];
                if (t == null || Time.time > until)
                {
                    if (t != null) UnityEngine.Object.Destroy(t.gameObject);
                    _debris.RemoveAt(i);
                    continue;
                }
                v += Vector3.down * 18f * dt;
                t.position += v * dt;
                t.Rotate(spin * dt);
                if (t.position.y < 0.1f) { t.position = new Vector3(t.position.x, 0.1f, t.position.z); v = new Vector3(v.x * 0.5f, -v.y * 0.25f, v.z * 0.5f); }
                _debris[i] = (t, v, spin, until);
            }
        }

        /// <summary>A structure broke in the fight: its piece disappears in a burst of rubble.</summary>
        public void BreakStructure(int index)
        {
            if (index < 0 || index >= _pieceViews.Count) return;
            var (min, max) = _obstacles[index];
            var centre = new Vector3((min.x + max.x) * 0.5f, 0f, (min.y + max.y) * 0.5f);
            var height = 4f;
            foreach (var go in _pieceViews[index])
            {
                if (go == null) continue;
                var r = go.GetComponentInChildren<Renderer>();
                if (r != null) height = Mathf.Clamp(r.bounds.max.y, 1f, 12f);
                go.SetActive(false);
            }
            _debrisMaterial ??= BuildingMaterial("Limestone", Shader.Find("Universal Render Pipeline/Lit"));
            for (var k = 0; k < 10; k++)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(cube.GetComponent<Collider>());
                cube.transform.SetParent(_root.parent, false);
                cube.transform.localPosition = centre + new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), UnityEngine.Random.Range(0.5f, height), UnityEngine.Random.Range(-1.5f, 1.5f));
                cube.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.3f, 0.9f);
                cube.GetComponent<Renderer>().sharedMaterial = _debrisMaterial;
                _debris.Add((cube.transform, new Vector3(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(2f, 7f), UnityEngine.Random.Range(-4f, 4f)),
                    UnityEngine.Random.insideUnitSphere * 360f, Time.time + 2.5f));
            }
        }

        /// <summary>A new attempt: every piece stands again.</summary>
        public void ResetStructures()
        {
            foreach (var views in _pieceViews)
                foreach (var go in views) if (go != null) go.SetActive(true);
            foreach (var (t, _, _, _) in _debris) if (t != null) UnityEngine.Object.Destroy(t.gameObject);
            _debris.Clear();
        }

        void EndBattle()
        {
            ReleaseWalls();
            _root.localScale = Vector3.one;
            _root.position = Origin;
            foreach (var go in _landmarkProps) go.SetActive(true);
            foreach (var go in _made) if (go != null) UnityEngine.Object.Destroy(go);
            _made.Clear();
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
            foreach (var go in _hiddenObjects) if (go != null) go.SetActive(true);
            _hiddenObjects.Clear();
            ResetStructures();
            _pieceViews.Clear();
            _obstacles.Clear();
            if (_rift != null) _rift.SetActive(false);
            SetRelief(true);
            if (!_inBattle) return;
            _inBattle = false;
            (RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogMode, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = _fog;
        }

        /// <summary>Arena coordinates (the parent's space, the arena at its origin) of a map point.</summary>
        Vector3 ArenaPoint(float x, float y) => _root.parent.InverseTransformPoint(_root.TransformPoint(Local(x, y)));

        /// <summary>
        /// Every structure reaching into the arena becomes pieces the fight can break: a prop whole; a building cut on a
        /// <see cref="PieceSize"/> grid, its meshes clipped along the grid so each piece inside the arena is its own object
        /// (the rest of the building stays as one), each with its footprint as an obstacle.
        /// </summary>
        void CutStructures(float radius)
        {
            foreach (var st in _structures)
            {
                var a = ArenaPoint(st.Map.xMin, st.Map.yMin);
                var b = ArenaPoint(st.Map.xMax, st.Map.yMax);
                var min = new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z));
                var max = new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
                if (!RectTouchesCircle(min, max, radius)) continue;
                if (st.Prop)
                {
                    _obstacles.Add((min, max));
                    _pieceViews.Add(new List<GameObject> { st.Root });
                    _hiddenObjects.Add(st.Root);  // shown again when the battle ends
                    continue;
                }
                try { CutBuilding(st, min, max, radius); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        static bool RectTouchesCircle(Vector2 min, Vector2 max, float r)
        {
            var cx = Mathf.Clamp(0f, min.x, max.x);
            var cz = Mathf.Clamp(0f, min.y, max.y);
            return cx * cx + cz * cz < r * r;
        }

        struct V { public Vector3 p, n; public Vector2 uv; }

        static V Lerp(V a, V b, float t) => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t), uv = Vector2.Lerp(a.uv, b.uv, t) };

        sealed class Builder
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly Dictionary<Material, List<int>> Sub = new Dictionary<Material, List<int>>();

            public void Polygon(List<V> poly, Material m)
            {
                if (poly.Count < 3) return;
                if (!Sub.TryGetValue(m, out var tris)) Sub[m] = tris = new List<int>();
                var start = P.Count;
                foreach (var v in poly) { P.Add(v.p); N.Add(v.n); UV.Add(v.uv); }
                for (var k = 1; k + 1 < poly.Count; k++) { tris.Add(start); tris.Add(start + k); tris.Add(start + k + 1); }
            }

            public GameObject Make(string name, Transform parent)
            {
                if (P.Count == 0) return null;
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(P);
                mesh.SetNormals(N);
                mesh.SetUVs(0, UV);
                var mats = Sub.Keys.ToArray();
                mesh.subMeshCount = mats.Length;
                for (var k = 0; k < mats.Length; k++) mesh.SetTriangles(Sub[mats[k]], k);
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                return go;
            }
        }

        /// <summary>Clips a polygon to x or z (axis 0 or 2) on one side of a value (keep below when <paramref name="below"/>).</summary>
        static List<V> Clip(List<V> poly, int axis, float value, bool below)
        {
            var result = new List<V>(poly.Count + 2);
            for (var k = 0; k < poly.Count; k++)
            {
                var a = poly[k];
                var b = poly[(k + 1) % poly.Count];
                float da = (below ? value - a.p[axis] : a.p[axis] - value), db = (below ? value - b.p[axis] : b.p[axis] - value);
                if (da >= 0f) result.Add(a);
                if ((da >= 0f) != (db >= 0f)) result.Add(Lerp(a, b, da / (da - db)));
            }
            return result;
        }

        void CutBuilding(Structure st, Vector2 min, Vector2 max, float radius)
        {
            var parent = _root.parent;
            // The grid cells that hold a piece: inside the building's footprint and reaching into the arena.
            int gx0 = Mathf.FloorToInt(min.x / PieceSize), gx1 = Mathf.FloorToInt(max.x / PieceSize);
            int gz0 = Mathf.FloorToInt(min.y / PieceSize), gz1 = Mathf.FloorToInt(max.y / PieceSize);
            var cells = new Dictionary<(int, int), Builder>();
            for (var gx = gx0; gx <= gx1; gx++)
                for (var gz = gz0; gz <= gz1; gz++)
                {
                    var cmin = new Vector2(Mathf.Max(gx * PieceSize, min.x), Mathf.Max(gz * PieceSize, min.y));
                    var cmax = new Vector2(Mathf.Min((gx + 1) * PieceSize, max.x), Mathf.Min((gz + 1) * PieceSize, max.y));
                    if (cmax.x - cmin.x < 0.2f || cmax.y - cmin.y < 0.2f || !RectTouchesCircle(cmin, cmax, radius)) continue;
                    cells[(gx, gz)] = new Builder();
                }
            if (cells.Count == 0) return;
            float ax0 = cells.Keys.Min(c => c.Item1) * PieceSize, ax1 = (cells.Keys.Max(c => c.Item1) + 1) * PieceSize;
            float az0 = cells.Keys.Min(c => c.Item2) * PieceSize, az1 = (cells.Keys.Max(c => c.Item2) + 1) * PieceSize;
            var rest = new Builder();

            foreach (var filter in st.Root.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var mesh = filter.sharedMesh;
                if (renderer == null || !renderer.enabled || mesh == null || !mesh.isReadable) continue;
                var toArena = parent.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var verts = mesh.vertices;
                var normals = mesh.normals;
                var uvs = mesh.uv;
                var vs = new V[verts.Length];
                for (var k = 0; k < verts.Length; k++)
                    vs[k] = new V
                    {
                        p = toArena.MultiplyPoint3x4(verts[k]),
                        n = normals.Length == verts.Length ? toArena.MultiplyVector(normals[k]).normalized : Vector3.up,
                        uv = uvs.Length == verts.Length ? uvs[k] : Vector2.zero,
                    };
                var mats = renderer.sharedMaterials;
                for (var sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var m = mats.Length > 0 ? mats[Mathf.Min(sub, mats.Length - 1)] : null;
                    if (m == null) continue;
                    var tris = mesh.GetTriangles(sub);
                    for (var t = 0; t + 2 < tris.Length; t += 3)
                    {
                        var tri = new List<V> { vs[tris[t]], vs[tris[t + 1]], vs[tris[t + 2]] };
                        float tx0 = Mathf.Min(tri[0].p.x, Mathf.Min(tri[1].p.x, tri[2].p.x)), tx1 = Mathf.Max(tri[0].p.x, Mathf.Max(tri[1].p.x, tri[2].p.x));
                        float tz0 = Mathf.Min(tri[0].p.z, Mathf.Min(tri[1].p.z, tri[2].p.z)), tz1 = Mathf.Max(tri[0].p.z, Mathf.Max(tri[1].p.z, tri[2].p.z));
                        if (tx1 <= ax0 || tx0 >= ax1 || tz1 <= az0 || tz0 >= az1)
                        {
                            rest.Polygon(tri, m);
                            continue;
                        }
                        // Cut along the grid lines it crosses; each part goes to its cell's piece, or to the rest.
                        int cx0 = Mathf.FloorToInt(tx0 / PieceSize), cx1 = Mathf.FloorToInt(tx1 / PieceSize);
                        int cz0 = Mathf.FloorToInt(tz0 / PieceSize), cz1 = Mathf.FloorToInt(tz1 / PieceSize);
                        for (var gx = cx0; gx <= cx1; gx++)
                        {
                            var column = tri;
                            if (cx0 != cx1)
                            {
                                if (gx > cx0) column = Clip(column, 0, gx * PieceSize, false);
                                if (gx < cx1) column = Clip(column, 0, (gx + 1) * PieceSize, true);
                            }
                            if (column.Count < 3) continue;
                            for (var gz = cz0; gz <= cz1; gz++)
                            {
                                var part = column;
                                if (cz0 != cz1)
                                {
                                    if (gz > cz0) part = Clip(part, 2, gz * PieceSize, false);
                                    if (gz < cz1) part = Clip(part, 2, (gz + 1) * PieceSize, true);
                                }
                                if (part.Count < 3) continue;
                                (cells.TryGetValue((gx, gz), out var cell) ? cell : rest).Polygon(part, m);
                            }
                        }
                    }
                }
                renderer.enabled = false;
                _hidden.Add(renderer);
            }

            var restGo = rest.Make(st.Root.name + " (outside the arena)", parent);
            if (restGo != null) { _made.Add(restGo); _rest.Add(restGo); }
            foreach (var pair in cells)
            {
                var (gx, gz) = pair.Key;
                var go = pair.Value.Make($"{st.Root.name} piece {gx},{gz}", parent);
                if (go == null) continue;
                _made.Add(go);
                var cmin = new Vector2(Mathf.Max(gx * PieceSize, min.x), Mathf.Max(gz * PieceSize, min.y));
                var cmax = new Vector2(Mathf.Min((gx + 1) * PieceSize, max.x), Mathf.Min((gz + 1) * PieceSize, max.y));
                _obstacles.Add((cmin, cmax));
                _pieceViews.Add(new List<GameObject> { go });
            }
        }

        /// <summary>
        /// The edge of the other dimension: a wall of rising violet light, a dense curtain of violet fog just outside it,
        /// and a dark violet band on the ground; all of unit radius, scaled to the arena's radius as it closes.
        /// </summary>
        GameObject Rift()
        {
            if (_rift != null) return _rift;
            _rift = new GameObject("Dimension Rift");
            _rift.transform.SetParent(_root.parent, false);

            _riftMaterial = PlayerEffects.Additive(Streaks());
            _riftMaterial.SetFloat("_Cull", 0f);  // seen from inside and out
            _riftMaterial.SetColor("_BaseColor", new Color(0.8f, 0.45f, 1f) * 1.3f);
            _riftWall = RiftPart("Rift wall", Tube(1f, 1f, 8f, 12f), _riftMaterial);

            var fog = PlayerEffects.Additive(null);
            fog.SetFloat("_Blend", 0f);
            fog.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            fog.SetFloat("_Cull", 0f);
            fog.SetColor("_BaseColor", new Color(0.36f, 0.22f, 0.55f, 1f));
            _riftVeil = RiftPart("Rift fog", Tube(1.04f, 1.04f, 14f, 1f, 0.85f), fog);
            _riftBand = RiftPart("Rift band", Band(1f, 1.45f), fog);
            return _rift;
        }

        Transform RiftPart(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_rift.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go.transform;
        }

        /// <summary>An open tube of unit-ish radius, opaque at the floor (alpha <paramref name="baseAlpha"/>) fading to nothing above.</summary>
        static Mesh Tube(float radiusBottom, float radiusTop, float height, float uRepeat, float baseAlpha = 1f)
        {
            const int n = 128;
            var verts = new Vector3[(n + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];
            var tris = new List<int>();
            for (var i = 0; i <= n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                verts[i * 2] = d * radiusBottom;
                verts[i * 2 + 1] = d * radiusTop + Vector3.up * height;
                uvs[i * 2] = new Vector2(i * uRepeat / n, 1f);       // streak heads at the floor, trails rising
                uvs[i * 2 + 1] = new Vector2(i * uRepeat / n, 0f);
                colors[i * 2] = new Color(1f, 1f, 1f, baseAlpha);
                colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
                if (i == n) break;
                tris.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2 });
            }
            var mesh = new Mesh { name = "Rift tube", vertices = verts, uv = uvs, colors = colors };
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.up * height * 0.5f, new Vector3(80f, height, 80f));  // scaled with the arena
            return mesh;
        }

        /// <summary>A flat ring on the ground from radius <paramref name="inner"/> (opaque) to <paramref name="outer"/> (clear).</summary>
        static Mesh Band(float inner, float outer)
        {
            const int n = 128;
            var verts = new Vector3[(n + 1) * 2];
            var colors = new Color[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new List<int>();
            for (var i = 0; i <= n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                verts[i * 2] = d * inner + Vector3.up * 0.04f;
                verts[i * 2 + 1] = d * outer + Vector3.up * 0.04f;
                colors[i * 2] = new Color(1f, 1f, 1f, 0.8f);
                colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
                if (i == n) break;
                tris.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            }
            var mesh = new Mesh { name = "Rift band", vertices = verts, colors = colors, uv = uvs };
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(80f, 1f, 80f));
            return mesh;
        }

        /// <summary>Walks the player with the arrow keys (up is away from the camera) and finds the landmark she is at.</summary>
        float _stepDistance;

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
            var walking = Quaternion.Euler(0f, _yaw, 0f) * new Vector3(input.x, 0f, input.y) * WalkSpeed;
            // On the field the rules may move her instead (a dash), or hold her (down).
            var velocity = FieldVelocity(walking);

            // Move in map units, then push out of buildings and keep to the campus.
            var start = ToMap(_player.position);
            var r = BodyRadius / MetresPerUnit;
            Vector2 Settle(Vector2 q)
            {
                foreach (var block in _blocked) q = PushOut(q, block, r);
                return new Vector2(Mathf.Clamp(q.x, 370f, HuntEast), Mathf.Clamp(q.y, 276f, 814f));
            }
            // A change of level is crossed only by stairs: a step that would climb or drop faster than a stair does is
            // a wall or a ledge, and she slides along it instead (east–west first, then north–south).
            bool Walkable(Vector2 q)
            {
                var run = Vector2.Distance(q, start) * MetresPerUnit;
                return Mathf.Abs(HeightAt(q.x, q.y) - HeightAt(start.x, start.y)) <= 0.9f * run + 0.05f;
            }
            var step = new Vector2(velocity.x, -velocity.z) * (dt / MetresPerUnit);
            var p = Settle(start + step);
            if (!Walkable(p)) p = Settle(start + new Vector2(step.x, 0f));
            if (!Walkable(p)) p = Settle(start + new Vector2(0f, step.y));
            if (!Walkable(p)) p = start;
            var before = _player.position;
            _player.position = _root.TransformPoint(Local(p.x, p.y)) + Vector3.up * (1f + HeightAt(p.x, p.y) + StepLift(p.x, p.y));
            var moved = (_player.position - before) / Mathf.Max(dt, 1e-4f);
            // A footstep each stride on campus.
            _stepDistance += Vector3.Distance(Flat(before), Flat(_player.position));
            if (_stepDistance > 1.3f)
            {
                _stepDistance = 0f;
                GameAudio.Play(GameAudio.Sound.StepStone, 0.4f);
            }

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
            FieldUpdate(kb, dt, walking);
        }

        /// <summary>Right mouse button (or Option and the left button) held and dragged: turn the camera around her and tilt it; the wheel zooms in and out.</summary>
        void OrbitCamera(Mouse mouse)
        {
            if (mouse == null) return;
            // Right-drag, or Option (Alt) with a left-drag: on a trackpad a held right click is awkward.
            var kb = Keyboard.current;
            var option = kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed);
            if (mouse.rightButton.isPressed || (option && mouse.leftButton.isPressed))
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
            UpdateArrow(hidden: showcase || profile == null);
            ShowStates(profile);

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

        /// <summary>Each landmark's ring and light show its dungeon's state (locked, open, resting) for this profile.</summary>
        public void ShowStates(PlayerProfile profile)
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
        }

        // ---------------- For the mobile map, which shows this campus under a position from the phone ----------------

        /// <summary>
        /// Where she stands at a map point: on the ground there, at the height her transform is kept at. A point inside
        /// a building or a pedestal is moved out to its nearest edge.
        /// </summary>
        public Vector3 Stand(float x, float y)
        {
            var p = new Vector2(x, y);
            foreach (var block in _blocked) p = PushOut(p, block, BodyRadius / MetresPerUnit);
            return _root.TransformPoint(Local(p.x, p.y)) + Vector3.up * (1f + HeightAt(p.x, p.y) + StepLift(p.x, p.y));
        }

        /// <summary>The foot of a Guardian's statue in the world, or null when it has none here.</summary>
        public Vector3? LandmarkPosition(string guardianId)
        {
            foreach (var mark in _landmarks) if (mark.GuardianId == guardianId) return mark.Position;
            return null;
        }

        /// <summary>The landmark to show as the one she is at (its ring burns steadily), or null.</summary>
        public void Mark(string guardianId) => Nearby = guardianId;

        /// <summary>Does a building stand in the way of a look from one point of the world to another (a camera above, her below)?</summary>
        public bool Hidden(Vector3 from, Vector3 to)
        {
            const int steps = 24;
            for (var i = 1; i < steps; i++)
            {
                var p = Vector3.Lerp(from, to, (float)i / steps);
                var m = ToMap(p);
                var height = _root.InverseTransformPoint(p).y;
                foreach (var b in Buildings)
                    // A few metres over the traced height, for the roofs of the modelled ones.
                    if (m.x > b.x0 && m.x < b.x1 && m.y > b.y0 && m.y < b.y1 && height < BaseHeight(b.x0, b.y0, b.x1, b.y1) + b.height + 5f) return true;
            }
            return false;
        }

        /// <summary>The middle of the campus, on the ground: Low Library's steps.</summary>
        public Vector3 Middle => _root.TransformPoint(Local(512f, 545f));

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
        public void DrawGui(Camera camera, float scale, float w, float h, PlayerProfile profile)
        {
            _plateName ??= GameUi.With(GameUi.Plate, size: 16);
            _plateState ??= GameUi.With(GameUi.SmallCenter, size: 13);
            foreach (var mark in _landmarks)
            {
                var g = PrototypeContent.GuardianById(mark.GuardianId);
                var screen = camera.WorldToScreenPoint(mark.Position + Vector3.up * 6f);
                if (screen.z <= 0f) continue;
                var at = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
                var state = profile != null ? Progress.State(profile, mark.GuardianId, DateTime.UtcNow) : DungeonState.Locked;
                var box = new Rect(at.x - 120f, at.y - 46f, 240f, 46f);
                GameUi.Strip(box);
                GUI.Label(new Rect(box.x, box.y + 3f, box.width, 22f), g.Name, _plateName);
                _plateState.normal.textColor = state == DungeonState.Open ? GameUi.Gold : GameUi.Dim;
                GUI.Label(new Rect(box.x, box.y + 24f, box.width, 18f), $"{g.Landmark}  ·  {StateText(state)}", _plateState);
            }

            if (profile != null)
            {
                var build = Progress.Build(profile);
                var top = new Rect(16f, 16f, 380f, 84f);
                GameUi.Panel(top, 0.8f);
                GUI.Label(new Rect(30f, 20f, 350f, 28f), InField ? "East of the Campus" : "University Campus", GameUi.With(GameUi.Title, size: 20));
                GUI.Label(new Rect(30f, 48f, 350f, 22f),
                    $"{GameSession.Account?.Username}   ·   level {Progress.Level(profile)}   ·   gear score {build.GearScore}   ·   {profile.Artifacts.Count(a => !PrototypeContent.Artifact(a.Id).IsGeneral)} artifacts", GameUi.Small);
                // Experience toward the next level (full and gold at the top level).
                var (have, need) = Leveling.Within(profile.Xp);
                GameUi.Bar(new Rect(30f, 74f, 352f, 14f), need > 0 ? have / (float)need : 1f, GameUi.Gold,
                    need > 0 ? $"{have} / {need} XP" : "top level", GameUi.With(GameUi.SmallCenter, size: 11));
            }

            if (_notice != null && Time.time < _noticeUntil)
            {
                var fade = Mathf.Clamp01((_noticeUntil - Time.time) / 1f);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, fade);
                var width = Mathf.Min(w - 80f, GameUi.Center.CalcSize(new GUIContent(_notice)).x + 60f);
                GameUi.Banner(new Rect(w * 0.5f - width * 0.5f, 92f, width, 46f), _notice, GameUi.Gold);
                GUI.color = old;
            }
            else if (profile != null && Progress.NextFirstStep(profile) is FirstStep step)
            {
                // A player who has not won yet is told what to do next [DECIDED 2026-12-03 by the student].
                var text = step == FirstStep.PutOnGear
                    ? "Next:  press  I  and drag your Hunter's gear onto its slots"
                    : "Next:  walk into a pillar of light and press  Enter  to challenge its Guardian";
                var width = GameUi.Center.CalcSize(new GUIContent(text)).x + 60f;
                GameUi.Banner(new Rect(w * 0.5f - width * 0.5f, 20f, width, 38f), text, GameUi.Blue);
            }

            DrawMaps(w, h, profile);

            // The keys, along the bottom.
            var hints = new[] { ("Arrows", "Walk"), ("I", "Equipment"), ("K", "Skills"), ("S", "Stats"), ("Tab", "Quests"), ("M", "Map"), ("H", "Help") };
            var total = hints.Sum(k => GameUi.KeyHintWidth(k.Item1, k.Item2)) - 18f;
            var help = new Rect(w * 0.5f - total * 0.5f - 18f, h - 42f, total + 36f, 34f);
            GameUi.Strip(help);
            var x = help.x + 18f;
            foreach (var (key, what) in hints) x += GameUi.KeyHint(x, help.y + 6f, key, what);

            DrawField(camera, scale, w, h, profile);
            if (Nearby == null || profile == null) return;
            var guardian = PrototypeContent.GuardianById(Nearby);
            var now = Progress.State(profile, Nearby, DateTime.UtcNow);
            var (promptKey, prompt) = now switch
            {
                DungeonState.Open => ("Enter", $"Challenge {guardian.Name}"),
                DungeonState.Resting => (null, RestingText(profile, Nearby)),
                DungeonState.Revisit => ("E", $"Visit the {guardian.Landmark} again (simulated check-in)"),
                _ when guardian.Boss => ((string)null, $"{guardian.Name} sleeps. Beat every Guardian to wake him."),
                _ => ("E", $"Visit the {guardian.Landmark} (simulated check-in) to open its dungeon"),
            };
            var textWidth = GameUi.Center.CalcSize(new GUIContent(prompt)).x;
            var keyWidth = promptKey == null ? 0f : promptKey.Length * 9f + 26f;
            var panel = new Rect(w * 0.5f - (textWidth + keyWidth + 56f) * 0.5f, h - 112f, textWidth + keyWidth + 56f, 50f);
            GameUi.Banner(panel, "", now == DungeonState.Open ? GameUi.Gold : GameUi.Blue);
            if (promptKey != null) GameUi.Key(new Rect(panel.x + 22f, panel.y + 13f, keyWidth - 10f, 24f), promptKey);
            GUI.Label(new Rect(panel.x + 28f + keyWidth, panel.y, textWidth + 8f, panel.height), prompt, GameUi.Center);
        }

        GUIStyle _plateName, _plateState;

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

        readonly Dictionary<string, Texture2D> _campusTextures = new Dictionary<string, Texture2D>();

        /// <summary>
        /// A surface texture from StreamingAssets/campus (CC0, ambientCG; GDD Section 12), or null when it is missing.
        /// Loaded from the file like the map, so nothing depends on Unity's import settings: a normal map is read as
        /// plain linear colour, which the shader unpacks correctly on desktop (x from red, y from green, alpha 1).
        /// </summary>
        Texture2D CampusTexture(string file, bool linear)
        {
            if (_campusTextures.TryGetValue(file, out var cached)) return cached;
            Texture2D texture = null;
            try
            {
                var path = Path.Combine(Application.streamingAssetsPath, "campus", file);
                if (File.Exists(path))
                {
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
                    if (texture.LoadImage(File.ReadAllBytes(path)))
                    {
                        texture.wrapMode = TextureWrapMode.Repeat;
                        texture.anisoLevel = 8;
                    }
                    else texture = null;
                }
            }
            catch (Exception e) { Debug.LogWarning($"campus_texture_missing file={file}: {e.Message}"); }
            return _campusTextures[file] = texture;
        }

        /// <summary>
        /// The ground's material for one surface: the map as its colour, with <c>name</c>_detail.jpg laid over it as URP
        /// Lit's detail map (centred on mid-grey, so it changes the texture and not the colour) and <c>name</c>_normal.jpg,
        /// each repeating every <paramref name="tile"/> metres. Null when the map or the detail texture is missing.
        /// </summary>
        Material GroundMaterial(Shader lit, Texture2D map, string name, float tile)
        {
            var detail = CampusTexture(name + "_detail.jpg", false);
            if (lit == null || map == null || detail == null) return null;
            var m = new Material(lit);
            m.SetTexture("_BaseMap", map);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Metallic", 0f);
            // The detail maps repeat over the map's own UVs: so many times across its width and its height.
            var repeat = new Vector2((CropRight - CropLeft) * MetresPerUnit / tile, (CropBottom - CropTop) * MetresPerUnit / tile);
            m.SetTexture("_DetailAlbedoMap", detail);
            m.SetTextureScale("_DetailAlbedoMap", repeat);
            m.SetFloat("_DetailAlbedoMapScale", 1f);
            var normal = CampusTexture(name + "_normal.jpg", true);
            if (normal != null)
            {
                m.SetTexture("_DetailNormalMap", normal);
                m.SetTextureScale("_DetailNormalMap", repeat);
                m.SetFloat("_DetailNormalMapScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.EnableKeyword("_DETAIL_MULX2");
            return m;
        }

        /// <summary>
        /// Gives a building's meshes UVs in metres, laid flat against whichever way each face looks (walls by their
        /// length and height, roofs by the ground), so a wall texture repeats at its true size on every building
        /// whatever UVs the model came with. Meshes that cannot be read are left as they are.
        /// </summary>
        static void WallUvs(GameObject building)
        {
            foreach (var filter in building.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                var mesh = filter.mesh;  // this building's own copy
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                if (normals.Length != vertices.Length) continue;
                var uv = new Vector2[vertices.Length];
                for (var i = 0; i < vertices.Length; i++)
                {
                    var p = filter.transform.TransformPoint(vertices[i]);
                    var n = filter.transform.TransformDirection(normals[i]);
                    float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                    uv[i] = ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                }
                mesh.uv = uv;
                mesh.RecalculateTangents();  // for the wall's normal map, from the new UVs
            }
        }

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

        /// <summary>A box on a footprint: stone walls (submesh 0) and its roof (submesh 1).</summary>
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
                // In metres along the wall and up it, so the wall texture keeps its true size (see WallUvs).
                var length = Vector3.Distance(a, b);
                uvs.AddRange(new[] { Vector2.zero, new Vector2(0f, height), new Vector2(length, height), new Vector2(length, 0f) });
                walls.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Wall(sw, se); Wall(se, ne); Wall(ne, nw); Wall(nw, sw);
            var r = vertices.Count;
            vertices.AddRange(new[] { sw + up, nw + up, ne + up, se + up });
            uvs.AddRange(new[] { new Vector2(sw.x, sw.z), new Vector2(nw.x, nw.z), new Vector2(ne.x, ne.z), new Vector2(se.x, se.z) });
            var mesh = new Mesh { name = "Building" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(walls, 0);
            mesh.SetTriangles(new[] { r, r + 1, r + 2, r, r + 2, r + 3 }, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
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
            _structures.Add(new Structure { Root = model, Map = Rect.MinMaxRect(sw.x, ne.y, ne.x, sw.y) });
            WallUvs(model);
            // Low Library stands on its podium, its steps running down from it; the rest stand on the low side of their plot.
            Raise(model.transform, lowLibrary ? LowPodium : BaseHeight(x0, y0, x1, y1));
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
            // Masonry gets a wall texture [2026-12-01]: a grey one, so the colour above still decides the stone or brick,
            // with its normal map; it repeats every `tile` metres over the building's UVs, which are in metres (WallUvs).
            var (file, normalFile, tile, mean) = key switch
            {
                "Brick" or "BrickRed" => ("brick.jpg", "brick_normal.jpg", 1.6f, 0.78f),
                "Concrete" or "Dome" => ("concrete.jpg", "stone_normal.jpg", 3f, 0.85f),
                "Window" or "Glass" or "Door" or "Verdigris" or "Bronze" or "Bark" or "Leaves" => (null, null, 1f, 1f),
                _ => ("limestone.jpg", "stone_normal.jpg", 2.4f, 0.85f),  // limestone, in courses of blocks
            };
            var wall = file != null ? CampusTexture(file, false) : null;
            if (wall != null)
            {
                m.SetTexture("_BaseMap", wall);
                m.SetTextureScale("_BaseMap", Vector2.one / tile);
                // The texture is that light on average: the colour is raised to keep the building as bright as it was.
                m.SetColor("_BaseColor", new Color(Mathf.Min(1f, color.r / mean), Mathf.Min(1f, color.g / mean), Mathf.Min(1f, color.b / mean)));
                var normal = CampusTexture(normalFile, true);
                if (normal != null)
                {
                    m.SetTexture("_BumpMap", normal);
                    m.SetFloat("_BumpScale", 1f);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            return _buildingMaterials[key] = m;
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
        /// <summary>Map x of the main gate (the west end of College Walk) and the walk's north and south edges there (Dodge, Pulitzer).</summary>
        const float GateX = 379f, GateNorth = 612.5f, GateSouth = 646.5f;

        /// <summary>
        /// The main gate at Broadway [DECIDED 2026-12-01 by the student, from a photograph of it]: black wrought iron
        /// between stone piers, shut. The double gate in the middle rises in a sweep to its centre, every bar ending in
        /// a spear point, with a panel of scrollwork where the leaves meet and a gilded palmette above it; lower railings
        /// run from its piers to the buildings on either side. Built from boxes and lines, in the gate's own frame
        /// (x along it, south positive; y up), and hidden during a fight like the statues.
        /// </summary>
        void MainGate(Material stone, Shader lit)
        {
            var iron = new Material(lit);
            iron.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.04f));
            iron.SetFloat("_Metallic", 0.7f);
            iron.SetFloat("_Smoothness", 0.45f);
            var gilt = new Material(lit);
            gilt.SetColor("_BaseColor", new Color(0.78f, 0.6f, 0.3f));
            gilt.SetFloat("_Metallic", 0.9f);
            gilt.SetFloat("_Smoothness", 0.6f);

            var mid = (GateNorth + GateSouth) * 0.5f;
            var half = (GateSouth - GateNorth) * 0.5f * MetresPerUnit;  // metres from the middle to a building
            var gate = new GameObject("Main Gate").transform;
            gate.SetParent(_root, false);
            gate.localPosition = Local(GateX, mid);
            gate.localRotation = Quaternion.Euler(0f, 90f, 0f);  // its x runs south along the map's y
            Raise(gate, HeightAt(GateX + 2f, mid));
            _landmarkProps.Add(gate.gameObject);
            _blocked.Add(Rect.MinMaxRect(GateX - 1.5f, GateNorth - 1f, GateX + 1.5f, GateSouth + 1f));

            Transform Part(PrimitiveType type, string name, Vector3 at, Vector3 size, Material m, float roll = 0f)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                UnityEngine.Object.Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(gate, false);
                go.transform.localPosition = at;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
                go.transform.localScale = size;
                go.GetComponent<Renderer>().sharedMaterial = m;
                return go.transform;
            }
            // A bar from the ground to a height, with a collar and a spear point.
            void Bar(float x, float top, float thick = 0.055f)
            {
                Part(PrimitiveType.Cube, "Bar", new Vector3(x, top * 0.5f, 0f), new Vector3(thick, top, thick), iron);
                Part(PrimitiveType.Sphere, "Collar", new Vector3(x, top, 0f), new Vector3(0.13f, 0.1f, 0.13f), iron);
                Part(PrimitiveType.Cube, "Spear", new Vector3(x, top + 0.22f, 0f), new Vector3(0.13f, 0.13f, 0.03f), iron, 45f);
                Part(PrimitiveType.Cube, "Spear tip", new Vector3(x, top + 0.42f, 0f), new Vector3(0.035f, 0.34f, 0.03f), iron);
            }
            // A rail from one point to another (in the gate's plane).
            void Rail(Vector2 a, Vector2 b, float thick = 0.07f)
            {
                var d = b - a;
                Part(PrimitiveType.Cube, "Rail", new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f),
                    new Vector3(d.magnitude + 0.02f, thick, thick), iron, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            void Pier(float x, float height)
            {
                Part(PrimitiveType.Cube, "Pier", new Vector3(x, height * 0.5f, 0f), new Vector3(1f, height, 1f), stone);
                Part(PrimitiveType.Cube, "Pier cap", new Vector3(x, height + 0.12f, 0f), new Vector3(1.3f, 0.24f, 1.3f), stone);
                Part(PrimitiveType.Sphere, "Pier ball", new Vector3(x, height + 0.6f, 0f), new Vector3(0.7f, 0.7f, 0.7f), stone);
            }

            // The double gate: 8 m between its piers, 3.5 m at the hinges sweeping up to 5.4 m where the leaves meet.
            const float open = 4f, low = 3.5f, high = 5.4f, gap = 0.36f;
            float Top(float x) => low + (high - low) * Mathf.Pow(1f - Mathf.Clamp01(Mathf.Abs(x) / open), 1.6f);
            Pier(-open - 0.5f, 4.6f);
            Pier(open + 0.5f, 4.6f);
            var bars = Mathf.RoundToInt(open / gap);
            for (var i = -bars; i <= bars; i++)
            {
                var x = i * gap;
                if (Mathf.Abs(i) == 1) continue;        // the scrollwork panel stands either side of the middle
                Bar(x, Top(x), i == 0 ? 0.08f : 0.055f);
                if (i == bars) continue;
                // Two rails follow the sweep under the spear points; a third runs level near the ground.
                var next = (i + 1) * gap;
                Rail(new Vector2(x, Top(x) - 0.45f), new Vector2(next, Top(next) - 0.45f));
                Rail(new Vector2(x, Top(x) - 0.95f), new Vector2(next, Top(next) - 0.95f), 0.05f);
            }
            Rail(new Vector2(-open, 0.3f), new Vector2(open, 0.3f), 0.09f);
            Rail(new Vector2(-open, 0.75f), new Vector2(open, 0.75f), 0.05f);

            // Scrollwork where the leaves meet: a column of S-scrolls on each side of the middle bar.
            LineRenderer Wire(string name, Vector3[] points, float width, Material m)
            {
                var go = new GameObject(name);
                go.transform.SetParent(gate, false);
                var line = go.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.positionCount = points.Length;
                line.SetPositions(points);
                line.widthMultiplier = width;
                line.numCornerVertices = 2;
                line.sharedMaterial = m;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return line;
            }
            for (var side = -1; side <= 1; side += 2)
                for (var y = 0.95f; y < high - 1.2f; y += 0.62f)
                {
                    // One S: two spirals of opposite hand, one above the other.
                    var points = new List<Vector3>();
                    for (var k = 0; k <= 20; k++)
                    {
                        var a = k / 20f * Mathf.PI * 1.75f;
                        var r = 0.15f * (1f - 0.75f * k / 20f);
                        points.Add(new Vector3(side * (gap * 0.5f + 0.02f) + side * r * Mathf.Cos(a) * 0.9f - side * 0.02f, y + 0.15f - r * Mathf.Sin(a), 0f));
                    }
                    points.Reverse();
                    for (var k = 0; k <= 20; k++)
                    {
                        var a = k / 20f * Mathf.PI * 1.75f;
                        var r = 0.15f * (1f - 0.75f * k / 20f);
                        points.Add(new Vector3(side * (gap * 0.5f + 0.02f) - side * r * Mathf.Cos(a) * 0.9f + side * 0.02f, y + 0.46f + r * Mathf.Sin(a), 0f));
                    }
                    Wire("Scroll", points.ToArray(), 0.035f, iron);
                }

            // The gilded palmette over the middle: seven leaves fanning from one root, the outer ones curling out.
            for (var leaf = -3; leaf <= 3; leaf++)
            {
                var lean = leaf * 17f * Mathf.Deg2Rad;
                var length = 0.95f - 0.09f * Mathf.Abs(leaf);
                var points = new Vector3[10];
                for (var k = 0; k < points.Length; k++)
                {
                    var t = k / (points.Length - 1f);
                    var curl = lean + Mathf.Sign(leaf) * 0.9f * t * t * (Mathf.Abs(leaf) / 3f);
                    points[k] = new Vector3(Mathf.Sin(curl) * length * t, high + 0.1f + Mathf.Cos(curl) * length * t, 0f);
                }
                var line = Wire("Palmette leaf", points, 0.13f, gilt);
                line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0.25f));
                line.numCapVertices = 3;
            }

            // Railings from the gate's piers to the buildings: level, lower, each with an end pier by the wall.
            for (var side = -1; side <= 1; side += 2)
            {
                var from = open + 1f;
                var to = half - 0.5f;
                if (to - from < 0.5f) continue;
                Pier(side * to, 3.6f);
                var count = Mathf.Max(1, Mathf.RoundToInt((to - 0.5f - from) / gap));
                for (var i = 0; i <= count; i++) Bar(side * Mathf.Lerp(from, to - 0.5f, i / (float)count), 3f);
                Rail(new Vector2(side * from, 2.6f), new Vector2(side * (to - 0.5f), 2.6f));
                Rail(new Vector2(side * from, 0.3f), new Vector2(side * (to - 0.5f), 0.3f), 0.09f);
            }
        }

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
            Raise(tree.transform, HeightAt(BigTree.x, BigTree.y));
            var r0 = 0.6f / MetresPerUnit;
            _structures.Add(new Structure { Root = tree, Prop = true, Map = new Rect(BigTree.x - r0 * 2f, BigTree.y - r0 * 2f, r0 * 4f, r0 * 4f) });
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
            Raise(fountain, HeightAt(map.x, map.y));
            var r = 2.5f / MetresPerUnit;
            _structures.Add(new Structure { Root = fountain.gameObject, Prop = true, Map = new Rect(map.x - r, map.y - r, r * 2f, r * 2f) });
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

    }
}
