using System.Collections.Generic;
using System.Linq;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>Builds flat floor meshes matching Core telegraph areas (graybox visuals).</summary>
    public static class TelegraphMeshes
    {
        const int SegmentsPerCircle = 64;

        public static Vector3 ToWorld(Vec2 p, float y = 0f) => new Vector3(p.X, y, p.Y);

        /// <summary>A mesh in world space for the area, or null if the area has no shape.</summary>
        public static Mesh Build(Area area, float y)
        {
            switch (area)
            {
                case CircleArea c:
                    return AnnularSector(c.Center, 0f, c.Radius, 0f, 360f, Vector2.up, y);
                case RingArea r:
                    return AnnularSector(r.Center, r.InnerRadius, r.OuterRadius, 0f, 360f, Vector2.up, y);
                case ConeArea cone:
                {
                    var facing = new Vector2(cone.Facing.X, cone.Facing.Y);
                    return AnnularSector(cone.Origin, 0f, cone.Range, -cone.AngleDegrees * 0.5f, cone.AngleDegrees * 0.5f, facing, y);
                }
                case LineArea line:
                    return Quad(line, y);
                default:
                    return null;
            }
        }

        static Mesh AnnularSector(Vec2 center, float inner, float outer, float fromDeg, float toDeg, Vector2 facing, float y)
        {
            var span = toDeg - fromDeg;
            var segments = Mathf.Max(4, Mathf.CeilToInt(SegmentsPerCircle * span / 360f));
            var baseAngle = Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg;
            var c = ToWorld(center, y);

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();
            for (var i = 0; i <= segments; i++)
            {
                var a = (baseAngle + fromDeg + span * i / segments) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(c + dir * inner);
                verts.Add(c + dir * outer);
                // The magic circle spans the whole circle of the area's outer radius: a cone shows its slice, a ring its band.
                uvs.Add(new Vector2(0.5f + dir.x * inner / (2f * outer), 0.5f + dir.z * inner / (2f * outer)));
                uvs.Add(new Vector2(0.5f + dir.x * 0.5f, 0.5f + dir.z * 0.5f));
                if (i == 0) continue;
                var k = i * 2;
                // Two triangles per segment, wound to face up (+Y).
                tris.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 });
            }

            return Finish(verts, tris, uvs);
        }

        static Mesh Quad(LineArea line, float y)
        {
            var dir = new Vector3(line.Direction.X, 0f, line.Direction.Y);
            var side = new Vector3(-dir.z, 0f, dir.x) * (line.Width * 0.5f);
            var start = ToWorld(line.Origin, y);
            var end = start + dir * line.Length;
            var verts = new List<Vector3> { start - side, start + side, end - side, end + side };
            var tris = new List<int> { 0, 1, 2, 2, 1, 3 };
            // A chain of circles along the line, one per width of length.
            var along = line.Length / Mathf.Max(0.1f, line.Width);
            var uvs = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, along), new Vector2(1f, along) };
            return Finish(verts, tris, uvs);
        }

        static Mesh Finish(List<Vector3> verts, List<int> tris, List<Vector2> uvs)
        {
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            // The particle shader multiplies by vertex colour: white keeps the material's tint.
            mesh.SetColors(Enumerable.Repeat(Color.white, verts.Count).ToList());
            mesh.SetTriangles(tris, 0);
            // Make both windings visible regardless of the math above.
            var back = new List<int>(tris.Count);
            for (var i = 0; i < tris.Count; i += 3) back.AddRange(new[] { tris[i], tris[i + 2], tris[i + 1] });
            mesh.subMeshCount = 2;
            mesh.SetTriangles(back, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D _magicCircle;

        /// <summary>
        /// The shader smoothstep: 0 below e0, 1 above e1, smooth between. (Unity's Mathf.SmoothStep(from, to, t) is not this:
        /// it interpolates from..to by t, which left the circle all but transparent until 2026-11-28.)
        /// </summary>
        static float Edge(float e0, float e1, float x)
        {
            var t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// A magic circle for Guardian skill areas [DECIDED 2026-11-28]: a faint fill, double outer rings, a band of runes,
        /// a hexagram, and an inner ring with spokes, white on transparent (tinted by the telegraph's colour).
        /// </summary>
        public static Texture2D MagicCircle()
        {
            if (_magicCircle != null) return _magicCircle;
            const int n = 512;
            var px = new Color32[n * n];
            var rng = new System.Random(11);
            var runes = new bool[72];
            for (var i = 0; i < runes.Length; i++) runes[i] = rng.NextDouble() < 0.7;
            // Hexagram: two triangles inscribed at radius 0.86.
            var corners = new Vector2[6];
            for (var i = 0; i < 6; i++)
            {
                var a = Mathf.PI / 2f + i * Mathf.PI / 3f;
                corners[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.86f;
            }
            float Line(float r, float at, float width) => 1f - Edge(width * 0.6f, width, Mathf.Abs(r - at));
            float Segment(Vector2 p, Vector2 a, Vector2 b, float width)
            {
                var ab = b - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                return 1f - Edge(width * 0.6f, width, (p - (a + ab * t)).magnitude);
            }
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                var r = p.magnitude;
                var alpha = 0f;
                if (r <= 1f)
                {
                    alpha = 0.22f + 0.1f * r;  // the fill, a little stronger toward the edge
                    var lines = Mathf.Max(Line(r, 0.975f, 0.018f), Line(r, 0.885f, 0.01f));
                    lines = Mathf.Max(lines, Mathf.Max(Line(r, 0.5f, 0.012f), Line(r, 0.32f, 0.01f)));
                    // Runes between the outer rings: blocks with gaps, some with a notch.
                    if (r > 0.9f && r < 0.96f)
                    {
                        var ang = (Mathf.Atan2(p.y, p.x) / (2f * Mathf.PI) + 1f) % 1f;
                        var cell = ang * runes.Length;
                        var i = (int)cell;
                        var f = cell - i;
                        if (runes[i] && f > 0.18f && f < 0.82f && !(f > 0.42f && f < 0.58f && r > 0.925f)) lines = Mathf.Max(lines, 0.85f);
                    }
                    for (var k = 0; k < 6; k++)
                        lines = Mathf.Max(lines, Segment(p, corners[k], corners[(k + 2) % 6], 0.012f));
                    // Spokes inside the inner ring.
                    if (r < 0.5f && r > 0.32f)
                    {
                        var ang = Mathf.Atan2(p.y, p.x) * 8f / (2f * Mathf.PI);
                        var d = Mathf.Abs(ang - Mathf.Round(ang)) * 2f * Mathf.PI / 8f * r;
                        lines = Mathf.Max(lines, 1f - Edge(0.006f, 0.01f, d));
                    }
                    alpha = Mathf.Max(alpha, lines);
                    alpha *= 1f - Edge(0.985f, 1f, r);
                }
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
            }
            _magicCircle = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            _magicCircle.SetPixels32(px);
            _magicCircle.Apply();
            return _magicCircle;
        }
    }
}
