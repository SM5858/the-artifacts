using System;
using System.Collections.Generic;
using TheArtifacts.Core.Combat;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// What a Guardian's basic skills look like when they land [DECIDED 2026-12-01 by the student]: the skill's shape
    /// gives the effect its form (a sweep for a cone, an eruption for a circle, a wave for a ring, a trail for a charge,
    /// a column running down a line, something bursting on each spot laid under the player, an aura for a buff) and its
    /// theme (<see cref="SkillTheme"/>: the creature type or nature whose pool it comes from) gives it colour and
    /// particles. Seven forms and seven themes cover every skill of every pool, and a new skill needs nothing drawn.
    /// The floor warning stays one look for all skills. Artifact skills (Holy Arrow, Judgement, Steel Bind, Beast Form)
    /// have their own effects, the same for the player and a Guardian. A bought effect can replace a theme's particles
    /// (<see cref="ImpactPrefab"/>). Nothing here changes the fight.
    /// </summary>
    public sealed partial class SpellEffects
    {
        /// <summary>A theme's colours and particles.</summary>
        struct Look
        {
            /// <summary>The glow's two colours.</summary>
            public Color Main, Accent;
            /// <summary>Solid pieces thrown up with the glow (stone, bone, steel); clear for a theme of light alone.</summary>
            public Color Chunk;
            public float ChunkSize;
            public bool Solid => ChunkSize > 0f;
        }

        static readonly Dictionary<SkillTheme, Look> Looks = new Dictionary<SkillTheme, Look>
        {
            // Beast: hot orange claw marks and kicked-up dust.
            [SkillTheme.Beast] = new Look { Main = new Color(1f, 0.45f, 0.12f), Accent = new Color(1f, 0.82f, 0.5f) },
            // Undead: pale green and violet, shards of bone.
            [SkillTheme.Undead] = new Look { Main = new Color(0.5f, 1f, 0.6f), Accent = new Color(0.7f, 0.45f, 1f), Chunk = new Color(0.85f, 0.82f, 0.7f), ChunkSize = 0.16f },
            // Construct: grey stone and dust.
            [SkillTheme.Construct] = new Look { Main = new Color(0.8f, 0.78f, 0.72f), Accent = new Color(1f, 0.72f, 0.38f), Chunk = new Color(0.5f, 0.5f, 0.52f), ChunkSize = 0.3f },
            // Elemental: white and sky-blue light.
            [SkillTheme.Elemental] = new Look { Main = new Color(0.7f, 0.93f, 1f), Accent = Color.white },
            // Metal: forge sparks and bits of steel.
            [SkillTheme.Metal] = new Look { Main = new Color(1f, 0.72f, 0.3f), Accent = new Color(0.8f, 0.86f, 0.96f), Chunk = new Color(0.6f, 0.62f, 0.68f), ChunkSize = 0.12f },
            // Mage: violet and blue.
            [SkillTheme.Mage] = new Look { Main = new Color(0.62f, 0.4f, 1f), Accent = new Color(0.4f, 0.72f, 1f) },
            // Earth: brown rock.
            [SkillTheme.Earth] = new Look { Main = new Color(0.85f, 0.6f, 0.3f), Accent = new Color(1f, 0.86f, 0.55f), Chunk = new Color(0.4f, 0.3f, 0.2f), ChunkSize = 0.34f },
            [SkillTheme.Artifact] = new Look { Main = HolyGold, Accent = Color.white },
        };

        /// <summary>
        /// A bought effect for a theme's impacts (SandboxArt.SkillEffects), or null: where one is given it is placed at
        /// each impact instead of the particles made here; the forms (rings, sweeps, columns) stay.
        /// </summary>
        public Func<SkillTheme, GameObject> ImpactPrefab;

        readonly List<(Transform T, Vector3 V, Vector3 Spin, float Born, float Life, float Size)> _chunks =
            new List<(Transform, Vector3, Vector3, float, float, float)>();
        readonly Dictionary<Color, Material> _chunkMaterials = new Dictionary<Color, Material>();
        readonly List<(LineRenderer Line, float Born, float Life, Color C, float Width)> _marks =
            new List<(LineRenderer, float, float, Color, float)>();
        readonly List<(float At, Action Do)> _later = new List<(float, Action)>();
        readonly List<GameObject> _placed = new List<GameObject>();

        /// <summary>A Guardian's skill lands on its area (hit or dodged).</summary>
        /// <param name="moves">A line the Guardian travels down (a charge), not one it sends out.</param>
        public void SkillLanded(GuardianSkillDef skill, Area area, SkillTheme theme, bool moves)
        {
            var look = Looks[theme];
            switch (area)
            {
                case ConeArea cone: Sweep(cone, theme, look); break;
                case RingArea ring: Wave(ring, theme, look); break;
                case CircleArea circle when skill.Shape == AreaShape.CirclesOnPlayer: Drop(circle, theme, look); break;
                case CircleArea circle: Erupt(circle, theme, look); break;
                case LineArea line when moves: Trail(line, theme, look); break;
                case LineArea line: Column(line, theme, look); break;
            }
        }

        /// <summary>A buff takes hold: its light closes in on the Guardian and climbs it.</summary>
        public void BuffAura(Vector3 floor, float radius, float height, SkillTheme theme)
        {
            var look = Looks[theme];
            var ground = new Vector3(floor.x, 0.12f, floor.z);
            Ring(ground, radius + 4f, radius * 0.8f, 0.5f, look.Main);
            Ring(ground, radius + 2.5f, radius * 0.6f, 0.65f, look.Accent);
            Burst(floor + Vector3.up * height * 0.5f, height * 0.6f, height * 1.8f, 0.6f, look.Main, 12f);
            for (var i = 0; i < 26; i++)
            {
                var a = Random.Range(0f, Mathf.PI * 2f);
                var at = floor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius + 0.3f) + Vector3.up * Random.Range(0.1f, height * 0.5f);
                // Light with gravity against it: thrown up hard enough to climb the body.
                Spark(at, Vector3.up * Random.Range(9f, 15f), Random.Range(0.5f, 0.9f), i % 2 == 0 ? look.Main : look.Accent, 0.28f);
            }
        }

        // ---------------- The forms ----------------

        /// <summary>Cone: three marks torn across it from the Guardian's right to its left, debris flung outward.</summary>
        void Sweep(ConeArea cone, SkillTheme theme, Look look)
        {
            var origin = TelegraphMeshes.ToWorld(cone.Origin, 0f);
            var facing = new Vector3(cone.Facing.X, 0f, cone.Facing.Y).normalized;
            var half = cone.AngleDegrees * 0.5f;
            Vector3 Dir(float u) => Quaternion.AngleAxis(Mathf.Lerp(half, -half, u), Vector3.up) * facing;

            const int Points = 14;
            for (var k = 0; k < 3; k++)
            {
                var r = cone.Range * (0.5f + 0.22f * k);
                var points = new Vector3[Points];
                for (var i = 0; i < Points; i++)
                {
                    var u = i / (Points - 1f);
                    // Each mark rises through its middle, like a slash seen from above.
                    points[i] = origin + Dir(u) * r + Vector3.up * (0.25f + 1.1f * Mathf.Sin(Mathf.PI * u));
                }
                Mark(points, 0.5f - 0.1f * k, 0.4f + 0.06f * k, k == 1 ? look.Accent : look.Main);
            }
            const int Steps = 6;
            for (var i = 0; i < Steps; i++)
            {
                var dir = Dir((i + 0.5f) / Steps);
                var at = origin + dir * cone.Range * 0.8f + Vector3.up * 0.5f;
                Later(0.02f * i, () => Impact(theme, look, at, 1f, dir * 5f, 6));
            }
            Burst(origin + facing * cone.Range * 0.6f + Vector3.up, cone.Range * 0.4f, cone.Range * 1.3f, 0.3f, look.Main, 9f);
        }

        /// <summary>Circle round the Guardian: the floor bursts upward over all of it.</summary>
        void Erupt(CircleArea circle, SkillTheme theme, Look look)
        {
            var centre = TelegraphMeshes.ToWorld(circle.Center, 0f);
            var ground = new Vector3(centre.x, 0.12f, centre.z);
            var r = circle.Radius;
            Burst(centre + Vector3.up * 0.6f, r * 0.6f, r * 2.4f, 0.45f, look.Main, 14f);
            Burst(centre + Vector3.up * 0.6f, r * 0.3f, r * 1.2f, 0.2f, Color.white, 0f);
            Ring(ground, r * 0.2f, r, 0.35f, look.Accent);
            Ring(ground, r * 0.1f, r * 1.1f, 0.5f, look.Main);
            var spots = Mathf.Clamp(Mathf.RoundToInt(r * 1.6f), 5, 12);
            for (var i = 0; i < spots; i++)
            {
                var a = i * Mathf.PI * 2f / spots + Random.Range(-0.2f, 0.2f);
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Impact(theme, look, centre + out_ * r * Random.Range(0.45f, 0.9f) + Vector3.up * 0.3f, 1f, out_ * 3f + Vector3.up * 4f, 5);
            }
        }

        /// <summary>Ring: waves race from its inner edge to its outer one.</summary>
        void Wave(RingArea ring, SkillTheme theme, Look look)
        {
            var centre = TelegraphMeshes.ToWorld(ring.Center, 0f);
            var ground = new Vector3(centre.x, 0.12f, centre.z);
            Ring(ground, ring.InnerRadius, ring.OuterRadius, 0.45f, look.Main);
            Ring(ground, ring.InnerRadius, ring.OuterRadius, 0.6f, look.Accent);
            Ring(ground, ring.InnerRadius * 0.8f, ring.OuterRadius * 1.05f, 0.8f, look.Main);
            var mid = (ring.InnerRadius + ring.OuterRadius) * 0.5f;
            var spots = Mathf.Clamp(Mathf.RoundToInt(mid * 1.3f), 8, 16);
            for (var i = 0; i < spots; i++)
            {
                var a = i * Mathf.PI * 2f / spots;
                var out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Impact(theme, look, centre + out_ * mid + Vector3.up * 0.3f, 0.8f, out_ * 6f + Vector3.up * 2f, 4);
            }
        }

        /// <summary>A charge: what its passing leaves along the lane, thrown out to both sides.</summary>
        void Trail(LineArea line, SkillTheme theme, Look look)
        {
            var from = TelegraphMeshes.ToWorld(line.Origin, 0f);
            var dir = new Vector3(line.Direction.X, 0f, line.Direction.Y).normalized;
            var side = new Vector3(dir.z, 0f, -dir.x);
            var half = line.Width * 0.5f;
            foreach (var s in new[] { -1f, 1f })
                Mark(new[] { from + side * (s * half) + Vector3.up * 0.15f, from + dir * line.Length + side * (s * half) + Vector3.up * 0.15f },
                    0.35f, 0.5f, look.Main);
            var steps = Mathf.Clamp(Mathf.RoundToInt(line.Length / 2f), 3, 12);
            for (var i = 0; i < steps; i++)
            {
                var at = from + dir * (line.Length * (i + 0.5f) / steps) + Vector3.up * 0.3f;
                var s = i % 2 == 0 ? 1f : -1f;
                Impact(theme, look, at + side * (s * half * 0.6f), 0.8f, side * (s * 6f) + Vector3.up * 3f, 4);
            }
            Burst(from + dir * line.Length + Vector3.up, line.Width * 0.6f, line.Width * 2.2f, 0.35f, look.Main, 10f);
        }

        /// <summary>A line sent out: it runs from the Guardian to the lane's end, bursting up as it goes.</summary>
        void Column(LineArea line, SkillTheme theme, Look look)
        {
            var from = TelegraphMeshes.ToWorld(line.Origin, 0f);
            var dir = new Vector3(line.Direction.X, 0f, line.Direction.Y).normalized;
            var size = Mathf.Max(1f, line.Width);
            Mark(new[] { from + Vector3.up * 0.15f, from + dir * line.Length + Vector3.up * 0.15f }, size * 0.6f, 0.45f, look.Accent);
            var steps = Mathf.Clamp(Mathf.RoundToInt(line.Length / (size * 1.1f)), 3, 14);
            for (var i = 0; i < steps; i++)
            {
                var at = from + dir * (line.Length * (i + 0.5f) / steps);
                var lit = i % 3 == 0 ? 8f : 0f;
                Later(0.25f * i / steps, () =>
                {
                    Burst(at + Vector3.up * 0.5f, size * 0.5f, size * 2.2f, 0.35f, look.Main, lit);
                    Burst(at + Vector3.up * (0.5f + size), size * 0.9f, 0.2f, 0.4f, look.Accent, 0f);
                    Impact(theme, look, at + Vector3.up * 0.3f, 0.9f, Vector3.up * 6f, 4);
                });
            }
        }

        /// <summary>One of the spots laid where the player stood: it bursts, with a column standing over it a moment.</summary>
        void Drop(CircleArea circle, SkillTheme theme, Look look)
        {
            var centre = TelegraphMeshes.ToWorld(circle.Center, 0f);
            var r = circle.Radius;
            Burst(centre + Vector3.up * 0.5f, r * 0.5f, r * 2.6f, 0.4f, look.Main, 10f);
            for (var k = 1; k <= 4; k++)
                Burst(centre + Vector3.up * (r * 0.8f * k), r * 1.1f, 0.2f, 0.25f + 0.05f * k, k % 2 == 0 ? look.Accent : look.Main, 0f);
            Ring(new Vector3(centre.x, 0.12f, centre.z), r * 0.2f, r * 1.1f, 0.4f, look.Accent);
            Impact(theme, look, centre + Vector3.up * 0.3f, 1.1f, Vector3.up * 5f, 10);
        }

        // ---------------- Their parts ----------------

        /// <summary>
        /// One impact in a theme's material: the bought effect when there is one, otherwise glowing sparks and, for
        /// the solid themes, tumbling pieces.
        /// </summary>
        /// <param name="push">Metres per second: which way most of it is thrown.</param>
        void Impact(SkillTheme theme, Look look, Vector3 at, float size, Vector3 push, int count)
        {
            var prefab = ImpactPrefab?.Invoke(theme);
            if (prefab != null)
            {
                var go = Object.Instantiate(prefab, at, Quaternion.LookRotation(push.sqrMagnitude > 0.01f ? push.normalized : Vector3.up), _parent);
                go.transform.localScale *= size;
                _placed.Add(go);
                Object.Destroy(go, 5f);
                return;
            }
            Burst(at, 0.4f * size, 2.2f * size, 0.3f, look.Main, 0f);
            for (var i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.3f;
                var v = dir.normalized * Random.Range(3f, 7f) + push * Random.Range(0.5f, 1.1f);
                if (look.Solid && i % 2 == 0) Chunk(at, v, look.Chunk, look.ChunkSize * size * Random.Range(0.6f, 1.3f));
                else Spark(at, v, Random.Range(0.35f, 0.7f), i % 3 == 0 ? look.Accent : look.Main, 0.26f * size);
            }
        }

        /// <summary>A solid piece (rock, bone, steel) that flies, tumbles, bounces once or twice and shrinks away.</summary>
        void Chunk(Vector3 at, Vector3 velocity, Color color, float size)
        {
            if (!_chunkMaterials.TryGetValue(color, out var m))
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                m = lit != null ? new Material(lit) : new Material(_flat);
                Tint(m, color, 1f);
                if (lit != null) m.SetFloat("_Smoothness", 0.15f);
                _chunkMaterials[color] = m;
            }
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(cube.GetComponent<Collider>());
            cube.name = "Chunk";
            cube.transform.SetParent(_parent, false);
            cube.transform.position = at;
            cube.transform.rotation = Random.rotation;
            cube.transform.localScale = new Vector3(size, size * Random.Range(0.5f, 1f), size * Random.Range(0.6f, 1.2f));
            cube.GetComponent<Renderer>().sharedMaterial = m;
            _chunks.Add((cube.transform, velocity, Random.onUnitSphere * Random.Range(200f, 600f), Time.time, Random.Range(0.7f, 1.2f), size));
        }

        /// <summary>A bright stroke through the given points that thins and fades (a claw mark, the edge of a lane).</summary>
        void Mark(Vector3[] points, float width, float life, Color color)
        {
            var line = Line("Mark", points.Length, width, false);
            line.SetPositions(points);
            // Thin at both ends, like a stroke.
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.1f));
            line.startColor = line.endColor = color;
            line.enabled = true;
            _marks.Add((line, Time.time, life, color, width));
        }

        void Later(float seconds, Action what) => _later.Add((Time.time + seconds, what));

        void UpdateSkillEffects()
        {
            for (var i = _later.Count - 1; i >= 0; i--)
            {
                if (_later[i].At > Time.time) continue;
                var what = _later[i].Do;
                _later.RemoveAt(i);
                what();
            }
            var dt = Time.deltaTime;
            for (var i = _chunks.Count - 1; i >= 0; i--)
            {
                var c = _chunks[i];
                var u = (Time.time - c.Born) / c.Life;
                if (u >= 1f || c.T == null)
                {
                    if (c.T != null) Object.Destroy(c.T.gameObject);
                    _chunks.RemoveAt(i);
                    continue;
                }
                var v = c.V + Vector3.down * 22f * dt;
                var p = c.T.position + v * dt;
                if (p.y < c.Size * 0.5f) { p.y = c.Size * 0.5f; v = new Vector3(v.x * 0.6f, -v.y * 0.35f, v.z * 0.6f); }
                c.T.position = p;
                c.T.Rotate(c.Spin * dt, Space.World);
                // It keeps its size for most of its life, then shrinks away.
                if (u > 0.7f) c.T.localScale *= Mathf.Pow(0.02f, dt / (0.3f * c.Life));
                _chunks[i] = (c.T, v, c.Spin, c.Born, c.Life, c.Size);
            }
            for (var i = _marks.Count - 1; i >= 0; i--)
            {
                var mk = _marks[i];
                var u = (Time.time - mk.Born) / mk.Life;
                if (u >= 1f || mk.Line == null)
                {
                    if (mk.Line != null) Object.Destroy(mk.Line.gameObject);
                    _marks.RemoveAt(i);
                    continue;
                }
                mk.Line.widthMultiplier = mk.Width * (1f - 0.6f * u);
                mk.Line.startColor = mk.Line.endColor = new Color(mk.C.r, mk.C.g, mk.C.b, 1f - u * u);
            }
        }

        void ResetSkillEffects()
        {
            _later.Clear();
            foreach (var c in _chunks) if (c.T != null) Object.Destroy(c.T.gameObject);
            _chunks.Clear();
            foreach (var mk in _marks) if (mk.Line != null) Object.Destroy(mk.Line.gameObject);
            _marks.Clear();
            foreach (var go in _placed) if (go != null) Object.Destroy(go);
            _placed.Clear();
        }
    }
}
