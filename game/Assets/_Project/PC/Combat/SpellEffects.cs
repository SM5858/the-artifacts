using System.Collections.Generic;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// What the player's spells and the Guardian's crowd control look like in the sandbox (2026-11-28): a blazing fireball
    /// that flies along its line and bursts where it lands, a lightning strike from the sky that lights up its whole circle,
    /// the aim preview while F or T is held (the fireball's line, the lightning's circle), and a ring under the player while
    /// she is slowed or rooted. Everything is built in code from additive, unlit materials; nothing here changes the fight.
    /// </summary>
    public sealed class SpellEffects
    {
        const float BallHeight = 1.3f;
        static readonly Color FireCore = new Color(1f, 0.85f, 0.45f);
        static readonly Color FireEdge = new Color(1f, 0.35f, 0.05f);
        static readonly Color Bolt = new Color(0.75f, 0.9f, 1f);
        static readonly Color SlowRing = new Color(0.45f, 0.75f, 1f);
        static readonly Color RootRing = new Color(0.75f, 0.4f, 1f);

        readonly Transform _parent;
        readonly Camera _camera;
        readonly List<Transform> _billboards = new List<Transform>();
        readonly Material _glow, _flat;
        readonly Dictionary<int, (GameObject Go, Vector3 Last)> _balls = new Dictionary<int, (GameObject, Vector3)>();
        readonly List<(GameObject Go, Material M, Light L, float Born, float Life, float From, float To, Color C)> _bursts =
            new List<(GameObject, Material, Light, float, float, float, float, Color)>();
        readonly List<(LineRenderer[] Bolts, GameObject Disc, Material DiscM, Light L, Vector3 Centre, float Born)> _strikes =
            new List<(LineRenderer[], GameObject, Material, Light, Vector3, float)>();
        readonly LineRenderer _aimLine, _aimCircle, _statusRing;
        float _seenLightning = float.NegativeInfinity;

        public SpellEffects(Transform parent, Camera camera)
        {
            _parent = parent;
            _camera = camera;
            _glow = PlayerEffects.Additive(PlayerEffects.SoftDot(64));
            _flat = PlayerEffects.Additive(null);
            _aimLine = Line("Fire Aim", 2, 2f * PlayerRules.FireBoltRadius, false);
            _aimCircle = Line("Lightning Aim", 64, 0.18f, true);
            _statusRing = Line("Crowd Control Ring", 48, 0.14f, true);
        }

        /// <param name="aiming">The spell whose aim is being held (F or T), or None.</param>
        /// <param name="aimPoint">The floor point under the mouse, or null.</param>
        public void Update(CombatSim sim, Ability aiming, Vector2? aimPoint)
        {
            if (sim == null) return;
            var player = TelegraphMeshes.ToWorld(sim.PlayerPosition, 0f);

            // Fireballs in flight, and a burst where each one ends (on the Guardian, a shelf, or at full range).
            var alive = new HashSet<int>();
            foreach (var p in sim.Projectiles)
            {
                alive.Add(p.Id);
                var at = TelegraphMeshes.ToWorld(p.Position, BallHeight);
                if (!_balls.TryGetValue(p.Id, out var ball)) ball = (Fireball(at), at);
                ball.Go.transform.position = at;
                ball.Go.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 40f + p.Id));
                _balls[p.Id] = (ball.Go, at);
            }
            foreach (var id in new List<int>(_balls.Keys))
            {
                if (alive.Contains(id)) continue;
                var (go, last) = _balls[id];
                Burst(last, 0.6f, 3.2f, 0.4f, FireEdge, 10f);
                Burst(last, 0.3f, 1.8f, 0.25f, FireCore, 0f);
                Object.Destroy(go);
                _balls.Remove(id);
            }

            // A new lightning strike.
            if (sim.LastLightningTime > _seenLightning)
            {
                _seenLightning = sim.LastLightningTime;
                Strike(TelegraphMeshes.ToWorld(sim.LastLightningPoint, 0f));
            }

            UpdateBursts();
            UpdateStrikes();
            _billboards.RemoveAll(t => t == null);
            if (_camera != null) foreach (var t in _billboards) t.rotation = _camera.transform.rotation;
            UpdateAim(sim, player, aiming, aimPoint);
            UpdateStatusRing(sim, player);
        }

        public void Reset()
        {
            foreach (var b in _balls.Values) Object.Destroy(b.Go);
            _balls.Clear();
            foreach (var b in _bursts) Object.Destroy(b.Go);
            _bursts.Clear();
            foreach (var s in _strikes)
            {
                foreach (var l in s.Bolts) Object.Destroy(l.gameObject);
                Object.Destroy(s.Disc);
                if (s.L != null) Object.Destroy(s.L.gameObject);
            }
            _strikes.Clear();
            _seenLightning = float.NegativeInfinity;
            _aimLine.enabled = _aimCircle.enabled = _statusRing.enabled = false;
        }

        // ---------------- Fire ----------------

        GameObject Fireball(Vector3 at)
        {
            var go = new GameObject("Fireball");
            go.transform.SetParent(_parent, false);
            go.transform.position = at;
            // A white-hot core inside a larger orange glow, both camera-facing soft dots.
            Sprite(go.transform, 0.8f, FireCore);
            Sprite(go.transform, 1.9f, FireEdge * 0.9f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _glow;
            trail.time = 0.35f;
            trail.widthMultiplier = 1.1f;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            trail.colorGradient = Gradient(FireCore, FireEdge, 1f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.minVertexDistance = 0.1f;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FireEdge;
            light.range = 9f;
            light.intensity = 6f;
            light.shadows = LightShadows.None;
            return go;
        }

        /// <summary>A soft glow quad as a child, turned to face the camera each frame.</summary>
        void Sprite(Transform parent, float size, Color color)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(quad.GetComponent<Collider>());
            quad.name = "Glow";
            quad.transform.SetParent(parent, false);
            quad.transform.localScale = Vector3.one * size;
            var m = new Material(_glow);
            Tint(m, color, 1f);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _billboards.Add(quad.transform);
        }

        /// <summary>An expanding, fading glow (a fireball's impact).</summary>
        void Burst(Vector3 at, float from, float to, float life, Color color, float lightIntensity)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(quad.GetComponent<Collider>());
            quad.name = "Burst";
            quad.transform.SetParent(_parent, false);
            quad.transform.position = at;
            _billboards.Add(quad.transform);
            var m = new Material(_glow);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Light light = null;
            if (lightIntensity > 0f)
            {
                light = quad.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = color;
                light.range = 12f;
                light.intensity = lightIntensity;
                light.shadows = LightShadows.None;
            }
            _bursts.Add((quad, m, light, Time.time, life, from, to, color));
        }

        void UpdateBursts()
        {
            for (var i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                var u = (Time.time - b.Born) / b.Life;
                if (u >= 1f || b.Go == null)
                {
                    if (b.Go != null) Object.Destroy(b.Go);
                    _bursts.RemoveAt(i);
                    continue;
                }
                b.Go.transform.localScale = Vector3.one * Mathf.Lerp(b.From, b.To, 1f - (1f - u) * (1f - u));
                Tint(b.M, b.C, 1f - u);
                if (b.L != null) b.L.intensity = Mathf.Lerp(b.L.intensity, 0f, u);
            }
        }

        // ---------------- Lightning ----------------

        void Strike(Vector3 centre)
        {
            const float life = 0.45f;
            var bolts = new LineRenderer[3];
            for (var i = 0; i < bolts.Length; i++)
            {
                bolts[i] = Line("Lightning Bolt", 14, i == 0 ? 0.45f : 0.22f, false);
                bolts[i].enabled = true;
                bolts[i].startColor = bolts[i].endColor = Bolt;
            }

            // The whole struck circle flashes, so the player sees what it covered.
            var disc = new GameObject("Lightning Circle");
            disc.transform.SetParent(_parent, false);
            disc.AddComponent<MeshFilter>().sharedMesh =
                TelegraphMeshes.Build(new CircleArea(new Vec2(centre.x, centre.z), PlayerRules.LightningBoltRadius), 0.06f);
            var discM = new Material(_flat);
            var dr = disc.AddComponent<MeshRenderer>();
            dr.sharedMaterials = new[] { discM, discM };
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var lightGo = new GameObject("Lightning Flash");
            lightGo.transform.SetParent(_parent, false);
            lightGo.transform.position = centre + Vector3.up * 3f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Bolt;
            light.range = 22f;
            light.intensity = 14f;
            light.shadows = LightShadows.None;

            _strikes.Add((bolts, disc, discM, light, centre, Time.time));
            Jag(bolts, centre);
            Burst(centre + Vector3.up * 0.3f, 1f, 2f * PlayerRules.LightningBoltRadius, life, Bolt, 0f);
        }

        /// <summary>Redraws the bolts with fresh zigzags: the main one to the centre, two forks to points in the circle.</summary>
        static void Jag(LineRenderer[] bolts, Vector3 centre)
        {
            for (var b = 0; b < bolts.Length; b++)
            {
                var line = bolts[b];
                var end = b == 0 ? centre
                    : centre + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, PlayerRules.LightningBoltRadius);
                var top = centre + new Vector3(Random.Range(-1.5f, 1.5f), 16f, Random.Range(-1.5f, 1.5f));
                var n = line.positionCount;
                for (var i = 0; i < n; i++)
                {
                    var u = i / (n - 1f);
                    var p = Vector3.Lerp(top, end, u);
                    if (i > 0 && i < n - 1) p += new Vector3(Random.Range(-0.7f, 0.7f), 0f, Random.Range(-0.7f, 0.7f)) * (1f - u * 0.5f);
                    line.SetPosition(i, p);
                }
            }
        }

        void UpdateStrikes()
        {
            const float life = 0.45f;
            for (var i = _strikes.Count - 1; i >= 0; i--)
            {
                var s = _strikes[i];
                var u = (Time.time - s.Born) / life;
                if (u >= 1f)
                {
                    foreach (var l in s.Bolts) Object.Destroy(l.gameObject);
                    Object.Destroy(s.Disc);
                    if (s.L != null) Object.Destroy(s.L.gameObject);
                    _strikes.RemoveAt(i);
                    continue;
                }
                // Flicker: re-jag every few frames, and the bolts fade out faster than the circle.
                if (Time.frameCount % 3 == 0) Jag(s.Bolts, s.Centre);
                var boltAlpha = u < 0.6f ? (Time.frameCount % 2 == 0 ? 1f : 0.6f) : 1f - (u - 0.6f) / 0.4f;
                foreach (var l in s.Bolts) l.startColor = l.endColor = new Color(Bolt.r, Bolt.g, Bolt.b, boltAlpha);
                Tint(s.DiscM, Bolt, 0.55f * (1f - u));
                if (s.L != null) s.L.intensity = 14f * (1f - u);
            }
        }

        // ---------------- Aim and crowd control ----------------

        void UpdateAim(CombatSim sim, Vector3 player, Ability aiming, Vector2? aimPoint)
        {
            _aimLine.enabled = aiming == Ability.FireBolt;
            _aimCircle.enabled = aiming == Ability.LightningBolt;
            if (aiming == Ability.None) return;

            var target = aimPoint.HasValue ? new Vector3(aimPoint.Value.x, 0f, aimPoint.Value.y) : TelegraphMeshes.ToWorld(sim.GuardianPosition, 0f);
            var toward = target - player;
            toward.y = 0f;
            if (aiming == Ability.FireBolt)
            {
                var dir = toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.forward;
                _aimLine.SetPosition(0, player + Vector3.up * 0.08f);
                _aimLine.SetPosition(1, player + dir * PlayerRules.FireBoltRange + Vector3.up * 0.08f);
                var c = new Color(FireEdge.r, FireEdge.g, FireEdge.b, 0.55f);
                _aimLine.startColor = c;
                _aimLine.endColor = new Color(c.r, c.g, c.b, 0.1f);
            }
            else
            {
                if (toward.magnitude > PlayerRules.LightningBoltRange) target = player + toward.normalized * PlayerRules.LightningBoltRange;
                Circle(_aimCircle, target, PlayerRules.LightningBoltRadius, 0.08f);
                _aimCircle.startColor = _aimCircle.endColor = new Color(Bolt.r, Bolt.g, Bolt.b, 0.8f);
            }
        }

        void UpdateStatusRing(CombatSim sim, Vector3 player)
        {
            var rooted = sim.IsRooted;
            _statusRing.enabled = rooted || sim.SlowRemaining > 0f;
            if (!_statusRing.enabled) return;
            var pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (rooted ? 14f : 6f));
            Circle(_statusRing, player, rooted ? 0.9f * pulse : 1.1f, 0.07f);
            _statusRing.widthMultiplier = rooted ? 0.28f : 0.14f;
            var c = rooted ? RootRing : SlowRing;
            _statusRing.startColor = _statusRing.endColor = new Color(c.r, c.g, c.b, 0.9f * pulse);
        }

        static void Circle(LineRenderer line, Vector3 centre, float radius, float y)
        {
            var n = line.positionCount;
            for (var i = 0; i < n; i++)
            {
                var a = i / (float)n * Mathf.PI * 2f;
                line.SetPosition(i, centre + new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
            }
        }

        LineRenderer Line(string name, int points, float width, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_parent, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _flat;
            line.positionCount = points;
            line.loop = loop;
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        static Gradient Gradient(Color head, Color tail, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 0.4f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static void Tint(Material m, Color color, float alpha)
        {
            var c = new Color(color.r, color.g, color.b, alpha);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
        }
    }
}
