using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// Walls in the way [DECIDED 2026-12-07 by the student]: in a fight a building's piece, the rest of a building or a
    /// prop that stands between the camera and her, or between the camera and the Guardian, turns see-through, and
    /// solid again when it no longer does. Only how it is drawn changes: it still blocks the way.
    /// </summary>
    public sealed partial class CampusHub
    {
        const float SeeThroughAlpha = 0.22f;
        const float SeeThroughSpeed = 5f;  // alpha a second

        sealed class Wall
        {
            public Renderer Renderer;
            public Material[] Solid, Clear;
            public float Alpha = 1f;
            /// <summary>What is left of a cut building, outside the arena: its bounds reach round the arena, so only the sight line outside the arena is tested against it.</summary>
            public bool Rest;
        }

        readonly List<Wall> _walls = new List<Wall>();
        readonly List<GameObject> _rest = new List<GameObject>();
        readonly Dictionary<Material, Material> _clearMaterials = new Dictionary<Material, Material>();
        MaterialPropertyBlock _wallBlock;

        void GatherWalls()
        {
            _walls.Clear();
            foreach (var go in _pieceViews.SelectMany(v => v).Concat(_rest))
            {
                if (go == null) continue;
                var rest = _rest.Contains(go);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    _walls.Add(new Wall { Renderer = r, Solid = r.sharedMaterials, Rest = rest });
            }
        }

        void ReleaseWalls()
        {
            foreach (var w in _walls)
            {
                if (w.Renderer == null) continue;
                w.Renderer.sharedMaterials = w.Solid;
                for (var i = 0; i < w.Solid.Length; i++) w.Renderer.SetPropertyBlock(null, i);
            }
            _walls.Clear();
            _rest.Clear();
        }

        Material ClearOf(Material solid)
        {
            if (solid == null) return null;
            if (_clearMaterials.TryGetValue(solid, out var m) && m != null) return m;
            m = new Material(solid) { name = solid.name + " (see-through)" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return _clearMaterials[solid] = m;
        }

        /// <summary>Each frame of the fight, once the camera is placed: what hides one of <paramref name="targets"/> from it fades, and the rest comes back.</summary>
        public void SeeThroughWalls(Camera camera, float arenaRadius, params Vector3[] targets)
        {
            if (!_inBattle || camera == null || _walls.Count == 0) return;
            _wallBlock ??= new MaterialPropertyBlock();
            var eye = camera.transform.position;
            var centre = _root.parent != null ? _root.parent.position : Vector3.zero;
            foreach (var w in _walls)
            {
                if (w.Renderer == null) continue;
                var hides = false;
                if (w.Renderer.enabled && w.Renderer.gameObject.activeInHierarchy)
                {
                    var bounds = w.Renderer.bounds;
                    bounds.Expand(0.8f);  // she and the Guardian are wider than a line
                    foreach (var target in targets)
                    {
                        var to = target - eye;
                        var length = to.magnitude;
                        if (length < 0.01f) continue;
                        if (w.Rest)
                        {
                            // Only as far as the arena's edge: inside it the building is in pieces of its own.
                            var entry = EntryIntoArena(eye - centre, to / length, arenaRadius);
                            if (entry <= 0f) continue;
                            length = Mathf.Min(length, entry);
                        }
                        if (!bounds.IntersectRay(new Ray(eye, to / length), out var d) || d > length - 0.3f) continue;
                        hides = true;
                        break;
                    }
                }
                var alpha = Mathf.MoveTowards(w.Alpha, hides ? SeeThroughAlpha : 1f, SeeThroughSpeed * Time.deltaTime);
                if (Mathf.Approximately(alpha, w.Alpha) && (alpha >= 1f || alpha <= SeeThroughAlpha)) continue;
                w.Alpha = alpha;
                if (alpha >= 1f)
                {
                    w.Renderer.sharedMaterials = w.Solid;
                    for (var i = 0; i < w.Solid.Length; i++) w.Renderer.SetPropertyBlock(null, i);
                    continue;
                }
                w.Clear ??= w.Solid.Select(ClearOf).ToArray();
                w.Renderer.sharedMaterials = w.Clear;
                for (var i = 0; i < w.Solid.Length; i++)
                {
                    if (w.Solid[i] == null || !w.Solid[i].HasProperty("_BaseColor")) continue;
                    var c = w.Solid[i].GetColor("_BaseColor");
                    c.a *= alpha;
                    _wallBlock.Clear();
                    _wallBlock.SetColor("_BaseColor", c);
                    w.Renderer.SetPropertyBlock(_wallBlock, i);
                }
            }
        }

        /// <summary>How far along a ray (from a point given from the arena's centre) the arena's circle is entered; 0 from inside it, and endless when the ray misses it.</summary>
        static float EntryIntoArena(Vector3 from, Vector3 dir, float radius)
        {
            var p = new Vector2(from.x, from.z);
            var v = new Vector2(dir.x, dir.z);
            if (p.sqrMagnitude <= radius * radius) return 0f;
            var a = v.sqrMagnitude;
            if (a < 1e-8f) return float.PositiveInfinity;
            var b = Vector2.Dot(p, v);
            var disc = b * b - a * (p.sqrMagnitude - radius * radius);
            if (disc < 0f) return float.PositiveInfinity;
            var t = (-b - Mathf.Sqrt(disc)) / a;
            return t < 0f ? float.PositiveInfinity : t;
        }
    }
}
