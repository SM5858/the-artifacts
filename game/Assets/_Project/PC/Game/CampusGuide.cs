using System;
using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Game
{
    // Finding the way on the campus [DECIDED 2026-12-03 by the student]: a small see-through map in the top left of
    // the ground round her, which follows her, the whole map on M, and, for the Guardian she chose in the quest list, an arrow on the ground
    // before her that points the way (as the crow flies: it does not go round buildings).
    public sealed partial class CampusHub
    {
        /// <summary>The Guardian she is being guided to (chosen in the quest list), or null.</summary>
        public string Tracked { get; set; }
        /// <summary>The whole map is open (M).</summary>
        public bool FullMap { get; set; }

        /// <summary>The part of the map the maps show, in map units: the campus she can walk, with a margin.</summary>
        static readonly Rect MapView = Rect.MinMaxRect(352f, 262f, 673f, 828f);
        /// <summary>The small map shows this many map units across (60 m), round her; it follows her and stops at the campus's edge.</summary>
        const float MiniSpan = 120f;

        Texture2D _mapTexture, _mapMono;
        static Texture2D _pointer;
        Transform _arrow;
        Material _arrowMaterial;
        GUIStyle _mapName, _mapSmall;

        Vector2? TrackedSpot()
        {
            foreach (var (id, x, y, _) in Landmarks)
                if (id == Tracked) return new Vector2(x, y);
            return null;
        }

        /// <summary>Metres from her to the tracked landmark, or -1 when none is tracked.</summary>
        float TrackedDistance() => TrackedSpot() is Vector2 spot ? Vector2.Distance(ToMap(_player.position), spot) * MetresPerUnit : -1f;

        // ---------------- The arrow on the ground ----------------

        /// <summary>Each frame on the campus: the arrow lies a step before her, pointing at the tracked landmark.</summary>
        void UpdateArrow(bool hidden)
        {
            var distance = TrackedDistance();
            var show = !hidden && !_inBattle && distance > Reach;
            if (!show)
            {
                if (_arrow != null) _arrow.gameObject.SetActive(false);
                return;
            }
            if (_arrow == null) MakeArrow();
            _arrow.gameObject.SetActive(true);
            var spot = TrackedSpot().Value;
            var target = _root.TransformPoint(Local(spot.x, spot.y));
            var feet = _player.position + Vector3.down * 0.92f;
            var way = Flat(target) - Flat(feet);
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            // It slides a little toward the goal and back, so it reads as "this way".
            var slide = 1.7f + 0.35f * Mathf.Sin(Time.time * 4f);
            _arrow.position = feet + way * slide;
            _arrow.rotation = Quaternion.LookRotation(way);
            _arrowMaterial.SetColor("_BaseColor", new Color(1f, 0.82f, 0.3f, 0.75f + 0.25f * Mathf.Sin(Time.time * 4f)));
        }

        void MakeArrow()
        {
            // A flat chevron pointing along +Z, 1 m long.
            var mesh = new Mesh { name = "Guide Arrow" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0.6f), new Vector3(0.55f, 0f, -0.1f), new Vector3(0.3f, 0f, -0.4f),
                new Vector3(0f, 0f, 0f), new Vector3(-0.3f, 0f, -0.4f), new Vector3(-0.55f, 0f, -0.1f),
            };
            mesh.triangles = new[] { 0, 1, 3, 1, 2, 3, 0, 3, 5, 3, 4, 5 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Guide Arrow");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            _arrowMaterial = new Material(unlit) { name = "Guide Arrow" };
            // See-through, and drawn on both sides (the ground slopes on the steps).
            _arrowMaterial.SetFloat("_Surface", 1f);
            _arrowMaterial.SetFloat("_Blend", 0f);
            _arrowMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _arrowMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _arrowMaterial.SetFloat("_ZWrite", 0f);
            _arrowMaterial.SetFloat("_Cull", 0f);
            _arrowMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _arrowMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _arrowMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _arrow = go.transform;
        }

        // ---------------- The maps ----------------

        /// <summary>The small map (top left), and the whole map over the middle of the screen while it is open.</summary>
        void DrawMaps(float w, float h, PlayerProfile profile)
        {
            _mapName ??= GameUi.With(GameUi.Bold, size: 14, anchor: TextAnchor.MiddleLeft);
            _mapSmall ??= GameUi.With(GameUi.Small, size: 13);
            var mini = new Rect(16f, 88f, 200f, 200f);
            var her = ToMap(_player.position);
            var half = MiniSpan * 0.5f;
            var near = new Rect(0f, 0f, MiniSpan, MiniSpan)
            {
                center = new Vector2(Mathf.Clamp(her.x, MapView.xMin + half, MapView.xMax - half), Mathf.Clamp(her.y, MapView.yMin + half, MapView.yMax - half)),
            };
            DrawMap(mini, near, profile, 0.5f, names: false);
            var distance = TrackedDistance();
            if (distance >= 0f)
            {
                var name = PrototypeContent.GuardianById(Tracked).Name;
                var text = distance <= Reach ? $"{name}:  here" : $"{name}:  {distance:0} m";
                var strip = new Rect(mini.xMax + 8f, mini.y, GameUi.Bold.CalcSize(new GUIContent(text)).x + 44f, 28f);
                GameUi.Strip(strip);
                GameUi.Fill(new Rect(strip.x + 12f, strip.y + 9f, 10f, 10f), GameUi.Gold, 5f);
                GUI.Label(new Rect(strip.x + 30f, strip.y, strip.width - 34f, strip.height), text, _mapName);
            }
            if (!FullMap) return;

            var height = h - 110f;
            var full = new Rect(0f, 0f, height * MapView.width / MapView.height, height);
            full.center = new Vector2(w * 0.5f, h * 0.5f - 6f);
            var frame = new Rect(full.x - 16f, full.y - 44f, full.width + 32f, full.height + 60f);
            GameUi.Panel(frame, 0.9f);
            GUI.Label(new Rect(frame.x + 16f, frame.y + 6f, 240f, 32f), "Campus Map", GameUi.With(GameUi.Title, size: 20));
            GameUi.KeyHint(frame.xMax - 84f, frame.y + 11f, "M", "Close");
            DrawMap(full, MapView, profile, 0.95f, names: true);
        }

        /// <summary>The part <paramref name="view"/> of the map (map units) in the rectangle <paramref name="r"/>.</summary>
        void DrawMap(Rect r, Rect view, PlayerProfile profile, float alpha, bool names)
        {
            GameUi.Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(GameUi.Ink.r, GameUi.Ink.g, GameUi.Ink.b, alpha * 0.9f), 4f);
            // The small map is plain [2026-12-03, the student]: one tone in a few steps, and more see-through.
            var picture = names ? _mapTexture : MonoMap();
            if (picture != null)
            {
                Vector2 low = Uv(view.xMin, view.yMax), high = Uv(view.xMax, view.yMin);
                var old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTextureWithTexCoords(r, picture, Rect.MinMaxRect(low.x, low.y, high.x, high.y));
                GUI.color = old;
            }
            // Only the whole map is framed; the small one has no edge line.
            if (names) GameUi.Outline(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), GameUi.GoldDim, 1.5f, 4f);

            Vector2 At(Vector2 map) => new Vector2(
                r.x + (map.x - view.xMin) / view.width * r.width,
                r.y + (map.y - view.yMin) / view.height * r.height);
            var me = At(ToMap(_player.position));
            var inside = new Rect(r.x + 7f, r.y + 7f, r.width - 14f, r.height - 14f);
            var size = names ? 14f : 10f;
            foreach (var (id, x, y, _) in Landmarks)
            {
                var p = At(new Vector2(x, y));
                if (!inside.Contains(p))
                {
                    // Off this part of the map: only the one she is guided to shows, held at the edge on the line from her to it.
                    if (id != Tracked) continue;
                    var d = p - me;
                    var t = 1f;
                    if (d.x > 0f) t = Mathf.Min(t, (inside.xMax - me.x) / d.x); else if (d.x < 0f) t = Mathf.Min(t, (inside.xMin - me.x) / d.x);
                    if (d.y > 0f) t = Mathf.Min(t, (inside.yMax - me.y) / d.y); else if (d.y < 0f) t = Mathf.Min(t, (inside.yMin - me.y) / d.y);
                    p = me + d * Mathf.Max(0f, t);
                }
                var state = profile != null ? Progress.State(profile, id, DateTime.UtcNow) : DungeonState.Locked;
                if (id == Tracked)
                {
                    var pulse = size + 7f + 3f * Mathf.Sin(Time.time * 4f);
                    GameUi.Outline(new Rect(p.x - pulse * 0.5f, p.y - pulse * 0.5f, pulse, pulse), GameUi.Gold, 2f, pulse * 0.5f);
                }
                GameUi.Fill(new Rect(p.x - size * 0.5f - 1.5f, p.y - size * 0.5f - 1.5f, size + 3f, size + 3f), new Color(0f, 0f, 0f, 0.85f), size);
                GameUi.Fill(new Rect(p.x - size * 0.5f, p.y - size * 0.5f, size, size), StateColor(state), size);
                if (!names) continue;
                var g = PrototypeContent.GuardianById(id);
                // The boss is not opened by a visit: until every other Guardian is beaten, he sleeps.
                var stateText = g.Boss && state == DungeonState.Locked ? "asleep" : StateText(state);
                var label = new Rect(p.x + 14f, p.y - 20f, 220f, 40f);
                var width = Mathf.Max(GameUi.Bold.CalcSize(new GUIContent(g.Name)).x, _mapSmall.CalcSize(new GUIContent(stateText)).x) + 16f;
                GameUi.Strip(new Rect(label.x - 6f, label.y, width, label.height), 0.8f);
                GUI.Label(new Rect(label.x, label.y + 1f, 220f, 20f), g.Name, _mapName);
                GUI.Label(new Rect(label.x, label.y + 19f, 220f, 18f), stateText, _mapSmall);
            }

            // Her: a pointer turned the way she faces (north is up, as on the map).
            var facing = _root.InverseTransformDirection(_player.forward);
            var angle = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            var saved = GUI.matrix;
            GUI.matrix = saved * Matrix4x4.TRS(new Vector3(me.x, me.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one)
                               * Matrix4x4.Translate(new Vector3(-me.x, -me.y, 0f));
            var s = names ? 22f : 16f;
            GUI.DrawTexture(new Rect(me.x - s * 0.5f, me.y - s * 0.5f, s, s), Pointer());
            GUI.matrix = saved;
        }

        /// <summary>The map in one slate tone, its light and dark cut to four steps (made once, from the ground's map).</summary>
        Texture2D MonoMap()
        {
            if (_mapMono != null || _mapTexture == null) return _mapMono;
            // Through a render texture, so it works whether or not the map's pixels can be read; half size is plenty.
            int w = Mathf.Max(1, _mapTexture.width / 2), h = Mathf.Max(1, _mapTexture.height / 2);
            var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(_mapTexture, target);
            var active = RenderTexture.active;
            RenderTexture.active = target;
            _mapMono = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            _mapMono.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            var px = _mapMono.GetPixels32();
            Color dark = new Color(0.10f, 0.13f, 0.19f), light = new Color(0.72f, 0.78f, 0.86f);
            for (var i = 0; i < px.Length; i++)
            {
                var grey = (0.299f * px[i].r + 0.587f * px[i].g + 0.114f * px[i].b) / 255f;
                px[i] = Color.Lerp(dark, light, Mathf.Round(grey * 3f) / 3f);
            }
            _mapMono.SetPixels32(px);
            _mapMono.Apply();
            return _mapMono;
        }

        /// <summary>A small arrowhead pointing up: white with a dark edge, so it shows on lawn and paving alike.</summary>
        static Texture2D Pointer()
        {
            if (_pointer != null) return _pointer;
            const int n = 48;
            _pointer = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            // Inside the triangle (tip top-centre, a notch in its base) by how far from its edges.
            float Edge(Vector2 a, Vector2 b, Vector2 p) => ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x)) / (b - a).magnitude;
            Vector2 tip = new Vector2(0.5f, 0.96f), left = new Vector2(0.14f, 0.08f), right = new Vector2(0.86f, 0.08f), notch = new Vector2(0.5f, 0.3f);
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    // Two halves, each a triangle: tip, a base corner, the notch.
                    var a = Mathf.Min(Edge(tip, left, p), Edge(left, notch, p), Edge(notch, tip, p));
                    var b = Mathf.Min(Edge(tip, notch, p), Edge(notch, right, p), Edge(right, tip, p));
                    var d = Mathf.Max(a, b) * n;  // pixels inside the shape
                    var alpha = Mathf.Clamp01(d + 0.5f);
                    var white = Mathf.Clamp01((d - 3f) * 0.8f);
                    var c = Color.Lerp(new Color(0.05f, 0.07f, 0.12f), new Color(0.75f, 0.92f, 1f), white);
                    px[y * n + x] = new Color(c.r, c.g, c.b, alpha);
                }
            _pointer.SetPixels32(px);
            _pointer.Apply();
            return _pointer;
        }
    }
}
