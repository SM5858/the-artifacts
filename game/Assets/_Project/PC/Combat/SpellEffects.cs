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
    public sealed partial class SpellEffects
    {
        const float BallHeight = 1.3f;
        static readonly Color FireCore = new Color(1f, 0.85f, 0.45f);
        static readonly Color FireEdge = new Color(1f, 0.35f, 0.05f);
        /// <summary>Mana Bolt: plain mana, pale blue-violet, with no element's colour.</summary>
        static readonly Color ManaCore = new Color(0.85f, 0.9f, 1f);
        static readonly Color ManaEdge = new Color(0.45f, 0.5f, 1f);
        /// <summary>Which bolts in flight are Mana Bolts (the rest are fireballs).</summary>
        readonly HashSet<int> _manaBolts = new HashSet<int>();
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
        readonly List<(LineRenderer[] Bolts, Vector3[] Ends, GameObject Disc, Material DiscM, Light L, Vector3 Centre, float Born)> _strikes =
            new List<(LineRenderer[], Vector3[], GameObject, Material, Light, Vector3, float)>();
        readonly LineRenderer _aimLine, _aimCircle, _statusRing;
        readonly List<(Transform T, Material M, Vector3 V, float Born, float Life, Color C)> _sparks =
            new List<(Transform, Material, Vector3, float, float, Color)>();
        readonly List<(LineRenderer Ring, float Born, float Life, Vector3 Centre, float From, float To, Color C)> _rings =
            new List<(LineRenderer, float, float, Vector3, float, float, Color)>();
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
                if (!_balls.TryGetValue(p.Id, out var ball))
                {
                    var mana = p.Kind == Ability.ManaBolt;
                    var holy = p.Skill != null;
                    if (mana) _manaBolts.Add(p.Id);
                    if (holy)
                    {
                        // A held item's shot (Holy Arrow) is loosed: a flash at her hand, a ring on the floor.
                        _holyBolts.Add(p.Id);
                        Burst(at, 0.4f, 3.2f, 0.22f, Color.white, 10f);
                        Ring(new Vector3(at.x, 0.12f, at.z), 0.4f, 3.5f, 0.35f, HolyGold);
                    }
                    ball = (holy ? BoltInFlight(at, Color.white, HolyGold, 1.5f)
                        : mana ? BoltInFlight(at, ManaCore, ManaEdge, 0.55f)
                        : Bought("fire_bolt", out var orb) ? BoughtBolt(orb, at) : BoltInFlight(at, FireCore, FireEdge, 1f), at);
                    if (!holy && !mana && Bought("fire_bolt", out _)) _boughtBolts.Add(p.Id);
                }
                if (_holyBolts.Contains(p.Id))
                {
                    // It leaves a wake of light and sparks behind it.
                    Burst(at, 0.9f, 0.1f, 0.22f, HolyGold, 0f);
                    for (var k = 0; k < 2; k++)
                        Spark(at, Random.onUnitSphere * Random.Range(1.5f, 4f), Random.Range(0.25f, 0.5f), k == 0 ? Color.white : HolyGold, 0.2f);
                }
                // A bought bolt points the way it flies and keeps its size; one made here flickers.
                if (_boughtBolts.Contains(p.Id))
                {
                    if ((at - ball.Last).sqrMagnitude > 1e-6f) ball.Go.transform.rotation = Quaternion.LookRotation(at - ball.Last);
                }
                else ball.Go.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.time * 40f + p.Id));
                ball.Go.transform.position = at;
                _balls[p.Id] = (ball.Go, at);
            }
            foreach (var id in new List<int>(_balls.Keys))
            {
                if (alive.Contains(id)) continue;
                var (go, last) = _balls[id];
                var onGuardian = Vector3.Distance(new Vector3(last.x, 0f, last.z), TelegraphMeshes.ToWorld(sim.GuardianPosition, 0f))
                                 <= sim.Guardian.BodyRadius + PlayerRules.FireBoltRadius + 1f;
                if (_holyBolts.Remove(id)) HolyBlast(last, onGuardian ? 1f : 0.5f);
                else if (_manaBolts.Remove(id))
                {
                    // A Mana Bolt ends in a small pale flash, not a fireball's blast.
                    Burst(last, 0.3f, 1.6f, 0.15f, Color.white, 0f);
                    Burst(last, 0.5f, 2.8f, 0.3f, ManaEdge, 5f);
                }
                else if (_boughtBolts.Remove(id) | Bought("fire_bolt_hit", out var blast))
                {
                    if (blast.Prefab != null) Spawn(blast, last, Quaternion.identity, Vector3.one * ((onGuardian ? 2.6f : 1.4f) / Mathf.Max(0.1f, blast.Size)), 1f);
                    else Explode(last, onGuardian ? 1f : 0.45f);
                }
                else Explode(last, onGuardian ? 1f : 0.45f);
                Object.Destroy(go);
                _balls.Remove(id);
            }

            // A new lightning strike.
            if (sim.LastLightningTime > _seenLightning)
            {
                _seenLightning = sim.LastLightningTime;
                var centre = TelegraphMeshes.ToWorld(sim.LastLightningPoint, 0f);
                var guardian = TelegraphMeshes.ToWorld(sim.GuardianPosition, 0f);
                var reached = Vector3.Distance(centre, guardian) <= PlayerRules.LightningBoltRadius + sim.Guardian.BodyRadius;
                Strike(centre, reached ? guardian : (Vector3?)null);
            }

            UpdateBursts();
            UpdateStrikes();
            UpdateSparksAndRings();
            _billboards.RemoveAll(t => t == null);
            if (_camera != null) foreach (var t in _billboards) t.rotation = _camera.transform.rotation;
            UpdateVines(sim);
            UpdateAim(sim, player, aiming, aimPoint);
            UpdateMeteors(sim, aiming, aimPoint);
            UpdateFrost(sim, aiming, aimPoint);
            UpdateStatusRing(sim, player);
            // Her strikes on their way down (Judgement): a sword of light for each, falling onto its marked spot.
            foreach (var strike in sim.PlayerStrikes)
            {
                if (!_seenStrikes.Add(strike.Id)) continue;
                var spot = TelegraphMeshes.ToWorld(strike.Position, 0f);
                if (strike.SkillId != "judgement")
                {
                    // Another held item's strike (Steel Bind): its spot is marked; what it does shows when it lands.
                    Ring(new Vector3(spot.x, 0.12f, spot.z), strike.Radius, strike.Radius * 0.3f, Mathf.Max(0.05f, strike.HitTime - sim.Time), new Color(0.7f, 0.74f, 0.8f));
                    continue;
                }
                if (sim.PlayerStrikes.Count == 1 && sim.IsWielding)
                {
                    // The first of them: the sky opens over the Guardian.
                    Burst(spot + Vector3.up * SwordDrop, 2f, 14f, 0.6f, HolyGold, 20f);
                    Ring(new Vector3(spot.x, 0.12f, spot.z), 0.5f, strike.Radius * 2.5f, 0.6f, Color.white);
                }
                FallingSword(spot, 2.4f, strike.HitTime - sim.Time, strike.Radius);
            }
            UpdateSwords();
            UpdateSkillEffects();
        }

        readonly HashSet<int> _holyBolts = new HashSet<int>(), _seenStrikes = new HashSet<int>();
        readonly HashSet<int> _boughtBolts = new HashSet<int>();

        /// <summary>A bought bolt in flight (the fireball), with a light of its own so it lights the floor like the one made here.</summary>
        GameObject BoughtBolt(SkillVfxSet.Entry e, Vector3 at)
        {
            var go = Object.Instantiate(e.Prefab, at, Quaternion.identity, _parent);
            foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = p.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FireEdge;
            light.range = 12f;
            light.intensity = 8f;
            light.shadows = LightShadows.None;
            return go;
        }

        /// <summary>Where a Holy Arrow ends: a white-gold blast, a pillar of light, shockwaves and a shower of sparks.</summary>
        void HolyBlast(Vector3 at, float size)
        {
            Burst(at, 1f * size, 7f * size, 0.25f, Color.white, 0f);
            Burst(at, 2f * size, 11f * size, 0.7f, HolyGold, 22f * size);
            for (var k = 1; k <= 7; k++)
                Burst(at + Vector3.up * (1.5f * k * size), 1.6f * size, 0.2f, 0.35f + 0.05f * k, k % 2 == 0 ? Color.white : HolyGold, 0f);
            Ring(new Vector3(at.x, 0.12f, at.z), 1f, 10f * size, 0.6f, HolyGold);
            Ring(new Vector3(at.x, 0.12f, at.z), 0.5f, 6f * size, 0.45f, Color.white);
            for (var i = 0; i < (int)(40 * size); i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.2f;
                Spark(at, dir.normalized * Random.Range(6f, 15f), Random.Range(0.5f, 1f), i % 2 == 0 ? HolyGold : Color.white, 0.3f);
            }
        }

        // ---------------- Holy Arrow and Judgement (the Origin Sage's staff and sword; he uses them too) ----------------

        static readonly Color HolyGold = new Color(1f, 0.92f, 0.6f);
        readonly List<(Transform T, Material M, Vector3 From, Vector3 To, float Start, float Scale, bool Landed)> _swords =
            new List<(Transform, Material, Vector3, Vector3, float, float, bool)>();
        const float SwordFall = 0.22f, SwordStay = 0.35f, SwordDrop = 16f;

        /// <summary>Holy Arrow: a shaft of white-gold light from one point to another, at once, and a burst where it ends.</summary>
        public void HolyArrow(Vector3 from, Vector3 to, float width = 1f)
        {
            Burst(from, 0.3f * width, 1.8f * width, 0.2f, Color.white, 6f);
            var steps = Mathf.Clamp((int)(Vector3.Distance(from, to) / (0.9f * width)), 3, 40);
            for (var i = 1; i <= steps; i++)
            {
                var at = Vector3.Lerp(from, to, i / (float)steps);
                // The shaft fades from its tail to its head, so it reads as flying.
                Burst(at, 0.7f * width, 0.1f, 0.12f + 0.25f * i / steps, i % 2 == 0 ? Color.white : HolyGold, 0f);
            }
            Burst(to, 0.6f * width, 4f * width, 0.4f, HolyGold, 14f);
            Ring(new Vector3(to.x, 0.12f, to.z), 0.4f * width, 3.5f * width, 0.45f, HolyGold);
            for (var i = 0; i < 14; i++)
                Spark(to, Random.onUnitSphere * Random.Range(3f, 9f), Random.Range(0.3f, 0.6f), i % 2 == 0 ? HolyGold : Color.white, 0.22f * width);
        }

        /// <summary>
        /// Judgement: a sword of light drops from the sky, point first, onto a place on the floor, landing
        /// <paramref name="delay"/> seconds from now; it bursts where it lands, stands a moment and fades.
        /// </summary>
        /// <param name="mark">Metres: a ring this wide closes on the spot while the sword is on its way (0 for none).</param>
        public void FallingSword(Vector3 floor, float scale, float delay = 0f, float mark = 0f)
        {
            if (_flat == null) return;
            if (mark > 0f && delay > 0.05f) Ring(new Vector3(floor.x, 0.12f, floor.z), mark, mark * 0.3f, delay, HolyGold);
            if (Bought("judgement", out var bought))
            {
                // The bought sword strike, timed so that its blow falls when the sword would land.
                var at = new Vector3(floor.x, 0f, floor.z);
                var size = Vector3.one * (scale * 0.75f * 1.5f / Mathf.Max(0.1f, bought.Size));
                Later(Mathf.Max(0f, delay - bought.Lead), () => Spawn(bought, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), size, 1f));
                return;
            }
            var m = new Material(_flat);
            m.SetColor("_BaseColor", HolyGold * 1.6f);
            var sword = new GameObject("Sword of Light").transform;
            sword.SetParent(_parent, false);
            // Point down: the blade below the guard, the hilt above it (metres, before scale).
            foreach (var (name, at, size) in new[]
                     {
                         ("Blade", new Vector3(0f, 1.3f, 0f), new Vector3(0.16f, 2.6f, 0.04f)),
                         ("Guard", new Vector3(0f, 2.65f, 0f), new Vector3(0.9f, 0.12f, 0.1f)),
                         ("Hilt", new Vector3(0f, 3.0f, 0f), new Vector3(0.1f, 0.6f, 0.08f)),
                     })
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name;
                Object.Destroy(part.GetComponent<Collider>());
                part.transform.SetParent(sword, false);
                part.transform.localPosition = at;
                part.transform.localScale = size;
                var r = part.GetComponent<Renderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            sword.localScale = Vector3.one * scale;
            sword.rotation = Quaternion.Euler(0f, Random.Range(0f, 180f), 0f);
            var to = new Vector3(floor.x, 0.02f, floor.z);
            sword.position = to + Vector3.up * SwordDrop;
            sword.gameObject.SetActive(false);
            _swords.Add((sword, m, to + Vector3.up * SwordDrop, to, Time.time + Mathf.Max(0f, delay - SwordFall), scale, false));
        }

        void UpdateSwords()
        {
            for (var i = _swords.Count - 1; i >= 0; i--)
            {
                var s = _swords[i];
                var t = Time.time - s.Start;
                if (t < 0f) continue;
                s.T.gameObject.SetActive(true);
                if (t < SwordFall) { s.T.position = Vector3.Lerp(s.From, s.To, t / SwordFall); continue; }
                s.T.position = s.To;
                if (!s.Landed)
                {
                    Burst(s.To + Vector3.up * 0.3f, 0.5f * s.Scale, 3.2f * s.Scale, 0.3f, HolyGold, 12f);
                    Burst(s.To + Vector3.up * 0.3f, 0.3f * s.Scale, 1.6f * s.Scale, 0.15f, Color.white, 0f);
                    // A shaft of light stands over it for a moment.
                    for (var k = 1; k <= 5; k++)
                        Burst(s.To + Vector3.up * (1.3f * k * s.Scale), 0.7f * s.Scale, 0.1f, 0.25f + 0.04f * k, k % 2 == 0 ? Color.white : HolyGold, 0f);
                    Ring(new Vector3(s.To.x, 0.12f, s.To.z), 0.3f * s.Scale, 2.8f * s.Scale, 0.4f, HolyGold);
                    for (var k = 0; k < 12; k++)
                        Spark(s.To + Vector3.up * 0.2f, (Random.onUnitSphere + Vector3.up) * Random.Range(2f, 6f), Random.Range(0.25f, 0.5f), Color.white, 0.18f * s.Scale);
                    _swords[i] = (s.T, s.M, s.From, s.To, s.Start, s.Scale, true);
                }
                var fade = 1f - Mathf.Clamp01((t - SwordFall) / SwordStay);
                s.M.SetColor("_BaseColor", HolyGold * (1.6f * fade));
                s.T.localScale = new Vector3(fade, 1f, fade) * s.Scale;
                if (fade > 0f) continue;
                Object.Destroy(s.T.gameObject);
                Object.Destroy(s.M);
                _swords.RemoveAt(i);
            }
        }

        public void Reset()
        {
            foreach (var b in _balls.Values) Object.Destroy(b.Go);
            _balls.Clear();
            _manaBolts.Clear();
            _vinesFrom = _vinesUntil = -100f;
            foreach (var vine in _vines) vine.enabled = false;
            foreach (var s in _swords) { Object.Destroy(s.T.gameObject); Object.Destroy(s.M); }
            _swords.Clear();
            _holyBolts.Clear();
            _boughtBolts.Clear();
            _seenStrikes.Clear();
            foreach (var b in _bursts) Object.Destroy(b.Go);
            _bursts.Clear();
            foreach (var s in _strikes)
            {
                foreach (var l in s.Bolts) Object.Destroy(l.gameObject);
                Object.Destroy(s.Disc);
                if (s.L != null) Object.Destroy(s.L.gameObject);
            }
            _strikes.Clear();
            foreach (var sp in _sparks) if (sp.T != null) Object.Destroy(sp.T.gameObject);
            _sparks.Clear();
            foreach (var rg in _rings) if (rg.Ring != null) Object.Destroy(rg.Ring.gameObject);
            _rings.Clear();
            ResetMeteors();
            ResetFrost();
            ResetSkillEffects();
            _seenLightning = float.NegativeInfinity;
            _aimLine.enabled = _aimCircle.enabled = _statusRing.enabled = false;
        }

        // ---------------- Fire ----------------

        /// <summary>A bolt in flight: a fireball (orange, full size) or a Mana Bolt (pale blue, smaller).</summary>
        GameObject BoltInFlight(Vector3 at, Color core, Color edge, float size)
        {
            var go = new GameObject("Bolt");
            go.transform.SetParent(_parent, false);
            go.transform.position = at;
            // A bright core inside a larger glow, both camera-facing soft dots.
            Sprite(go.transform, 1.5f * size, core);
            Sprite(go.transform, 3.4f * size, edge * 0.9f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = _glow;
            trail.time = 0.4f;
            trail.widthMultiplier = 2.2f * size;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
            trail.colorGradient = Gradient(core, edge, 1f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.minVertexDistance = 0.1f;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = edge;
            light.range = 12f * size;
            light.intensity = 8f * size;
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

        /// <summary>Ultimate Slash: a gold-white flash where she blinks in, with a few sparks.</summary>
        public void Blink(Vector3 at)
        {
            Burst(at, 0.4f, 2.6f, 0.2f, new Color(1f, 0.85f, 0.4f), 0f);
            for (var i = 0; i < 6; i++)
                Spark(at, Random.onUnitSphere * Random.Range(3f, 7f), Random.Range(0.2f, 0.4f), new Color(1f, 0.9f, 0.55f), 0.2f);
        }

        /// <summary>Ultimate Slash's last blow: a great gold burst on the Guardian, a shockwave, and a shower of sparks.</summary>
        public void UltimateFinish(Vector3 at, Vector3 floor)
        {
            var gold = new Color(1f, 0.8f, 0.3f);
            Burst(at, 1f, 6f, 0.25f, Color.white, 0f);
            Burst(at, 2f, 10f, 0.7f, gold, 18f);
            Ring(new Vector3(floor.x, 0.12f, floor.z), 1f, 9f, 0.6f, gold);
            Ring(new Vector3(floor.x, 0.12f, floor.z), 0.5f, 6f, 0.45f, Color.white);
            for (var i = 0; i < 40; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.2f;
                Spark(at, dir.normalized * Random.Range(6f, 15f), Random.Range(0.5f, 1f), i % 2 == 0 ? gold : Color.white, 0.3f);
            }
        }

        /// <summary>
        /// A fireball's explosion: a white flash, a rolling orange fireball that swells and fades, a shockwave ring racing
        /// out over the floor, and embers flung outward that fall. <paramref name="size"/> 1 for a hit, smaller for a miss.
        /// </summary>
        void Explode(Vector3 at, float size)
        {
            Burst(at, 0.5f * size, 3f * size, 0.18f, Color.white, 0f);
            Burst(at, 1.2f * size, 6.5f * size, 0.55f, FireEdge, 14f * size);
            Burst(at + Vector3.up * 0.4f, 0.8f * size, 4.5f * size, 0.4f, FireCore, 0f);
            Ring(new Vector3(at.x, 0.1f, at.z), 0.5f, 5.5f * size, 0.45f, FireEdge);
            var count = Mathf.RoundToInt(22 * size);
            for (var i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
                Spark(at, dir.normalized * Random.Range(5f, 12f) * size, Random.Range(0.4f, 0.8f), i % 3 == 0 ? FireCore : FireEdge, 0.35f);
            }
        }

        void Spark(Vector3 at, Vector3 velocity, float life, Color color, float size)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(quad.GetComponent<Collider>());
            quad.name = "Spark";
            quad.transform.SetParent(_parent, false);
            quad.transform.position = at;
            quad.transform.localScale = Vector3.one * size;
            var m = new Material(_glow);
            Tint(m, color, 1f);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _billboards.Add(quad.transform);
            _sparks.Add((quad.transform, m, velocity, Time.time, life, color));
        }

        /// <summary>A flat ring on the floor that races outward and fades (a shockwave, the edge of an electric burst).</summary>
        void Ring(Vector3 centre, float from, float to, float life, Color color)
        {
            var ring = Line("Shockwave", 64, 0.35f, true);
            ring.enabled = true;
            _rings.Add((ring, Time.time, life, centre, from, to, color));
        }

        void UpdateSparksAndRings()
        {
            var dt = Time.deltaTime;
            for (var i = _sparks.Count - 1; i >= 0; i--)
            {
                var sp = _sparks[i];
                var u = (Time.time - sp.Born) / sp.Life;
                if (u >= 1f || sp.T == null)
                {
                    if (sp.T != null) Object.Destroy(sp.T.gameObject);
                    _sparks.RemoveAt(i);
                    continue;
                }
                var v = sp.V + Vector3.down * 18f * dt;
                sp.T.position += v * dt;
                if (sp.T.position.y < 0.05f) { v.y = -v.y * 0.3f; sp.T.position = new Vector3(sp.T.position.x, 0.05f, sp.T.position.z); }
                _sparks[i] = (sp.T, sp.M, v, sp.Born, sp.Life, sp.C);
                Tint(sp.M, sp.C, 1f - u);
            }
            for (var i = _rings.Count - 1; i >= 0; i--)
            {
                var rg = _rings[i];
                var u = (Time.time - rg.Born) / rg.Life;
                if (u >= 1f || rg.Ring == null)
                {
                    if (rg.Ring != null) Object.Destroy(rg.Ring.gameObject);
                    _rings.RemoveAt(i);
                    continue;
                }
                var eased = 1f - (1f - u) * (1f - u);
                Circle(rg.Ring, rg.Centre, Mathf.Lerp(rg.From, rg.To, eased), 0f);
                rg.Ring.widthMultiplier = Mathf.Lerp(0.6f, 0.1f, u);
                rg.Ring.startColor = rg.Ring.endColor = new Color(rg.C.r, rg.C.g, rg.C.b, 1f - u);
            }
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

        /// <summary>
        /// Lightning Bolt (the effect made in code, used without the bought one): electricity bursts out of her over the whole circle: arcs crawl outward along the floor to its
        /// edge, a crackling ring races out, the circle flashes, and an arc jumps to the Guardian if it is inside.
        /// </summary>
        void Strike(Vector3 centre, Vector3? guardian)
        {
            // The bought lightning, when it is in the project [2026-12-03, the student: it falls from above]: bolts
            // come down from the sky all round the circle, a larger one onto the Guardian when it is inside, and a
            // ring races out along the floor to show how far the spell reached.
            if (Bought("lightning_strike", out var bolt))
            {
                var size = Mathf.Max(0.1f, bolt.Size);
                if (guardian.HasValue) Quiet(Spawn(bolt, guardian.Value, Quaternion.identity, Vector3.one * size * 1.6f, 1f), 0f);
                const int around = 6;
                var turn = Random.Range(0f, Mathf.PI * 2f);
                for (var i = 0; i < around; i++)
                {
                    var a = turn + (i + Random.Range(-0.3f, 0.3f)) / around * Mathf.PI * 2f;
                    var at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PlayerRules.LightningBoltRadius * Random.Range(0.45f, 0.9f);
                    // Not on top of the Guardian's own bolt.
                    if (guardian.HasValue && (at - guardian.Value).sqrMagnitude < 4f) continue;
                    Quiet(Spawn(bolt, at, Quaternion.identity, Vector3.one * size, 1f), 0f);
                }
                Ring(new Vector3(centre.x, 0.12f, centre.z), 0.6f, PlayerRules.LightningBoltRadius, 0.3f, Bolt);
                return;
            }

            var arcs = 9 + (guardian.HasValue ? 1 : 0);
            var bolts = new LineRenderer[arcs];
            var ends = new Vector3[arcs];
            for (var i = 0; i < arcs; i++)
            {
                var toGuardian = guardian.HasValue && i == arcs - 1;
                bolts[i] = Line("Lightning Arc", 16, toGuardian ? 0.5f : 0.22f, false);
                bolts[i].enabled = true;
                bolts[i].startColor = bolts[i].endColor = Bolt;
                var a = (i + Random.Range(-0.3f, 0.3f)) / 9f * Mathf.PI * 2f;
                ends[i] = toGuardian ? guardian.Value + Vector3.up * 1.5f
                    : centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * PlayerRules.LightningBoltRadius * Random.Range(0.85f, 1f);
            }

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
            lightGo.transform.position = centre + Vector3.up * 2f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Bolt;
            light.range = 2.5f * PlayerRules.LightningBoltRadius;
            light.intensity = 14f;
            light.shadows = LightShadows.None;

            _strikes.Add((bolts, ends, disc, discM, light, centre, Time.time));
            Jag(bolts, ends, centre, 0f);
            Ring(new Vector3(centre.x, 0.12f, centre.z), 0.6f, PlayerRules.LightningBoltRadius, 0.3f, Bolt);
            Ring(new Vector3(centre.x, 0.12f, centre.z), 0.3f, PlayerRules.LightningBoltRadius * 0.92f, 0.42f, Color.white);
            Burst(centre + Vector3.up * 1f, 1f, 3.5f, 0.25f, Bolt, 0f);
            if (guardian.HasValue)
            {
                Burst(guardian.Value + Vector3.up * 1.5f, 1f, 4f, 0.3f, Bolt, 0f);
                for (var i = 0; i < 10; i++)
                    Spark(guardian.Value + Vector3.up * 1.5f, Random.onUnitSphere * Random.Range(4f, 9f), Random.Range(0.25f, 0.5f), Bolt, 0.25f);
            }
        }

        /// <summary>
        /// Redraws the arcs with fresh zigzags. Floor arcs grow outward from her with <paramref name="grow"/> (0 to 1 over the
        /// first part of the strike), hugging the ground; the arc to the Guardian rises to its body.
        /// </summary>
        static void Jag(LineRenderer[] bolts, Vector3[] ends, Vector3 centre, float grow)
        {
            var start = centre + Vector3.up * 1f;
            for (var b = 0; b < bolts.Length; b++)
            {
                var line = bolts[b];
                var end = Vector3.Lerp(start, ends[b], Mathf.Clamp01(0.25f + grow));
                var n = line.positionCount;
                for (var i = 0; i < n; i++)
                {
                    var u = i / (n - 1f);
                    var p = Vector3.Lerp(start, end, u);
                    if (ends[b].y < 0.5f) p.y = Mathf.Lerp(1f, 0.15f, Mathf.Sqrt(u)) + Random.Range(0f, 0.35f);
                    if (i > 0 && i < n - 1) p += new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.15f, 0.15f), Random.Range(-0.5f, 0.5f));
                    line.SetPosition(i, p);
                }
            }
        }

        void UpdateStrikes()
        {
            const float life = 0.5f;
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
                // The arcs crawl out over the first 0.15 s and crackle (re-jagged every other frame), then fade.
                if (Time.frameCount % 2 == 0) Jag(s.Bolts, s.Ends, s.Centre, u / 0.3f);
                var boltAlpha = u < 0.55f ? (Time.frameCount % 2 == 0 ? 1f : 0.55f) : 1f - (u - 0.55f) / 0.45f;
                foreach (var l in s.Bolts) l.startColor = l.endColor = new Color(Bolt.r, Bolt.g, Bolt.b, boltAlpha);
                Tint(s.DiscM, Bolt, 0.45f * (1f - u) * (u < 0.1f ? u / 0.1f : 1f));
                if (s.L != null) s.L.intensity = 14f * (1f - u) * (Time.frameCount % 3 == 0 ? 0.6f : 1f);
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
                Circle(_aimCircle, player, PlayerRules.LightningBoltRadius, 0.08f);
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

        // ---------------- Steel Bind (the Staff of Alma Mater): steel vines rise from the floor and coil round the Guardian ----------------

        const int VineCount = 7, VinePoints = 30;
        const float VineGrow = 0.4f, VineRetract = 0.35f;
        readonly List<LineRenderer> _vines = new List<LineRenderer>();
        Material _steel;
        float _vinesFrom = -100f, _vinesUntil = -100f, _vineRadius = 1f, _vineHeight = 3f;
        bool _vinesOnPlayer;

        /// <summary>
        /// Starts the bind: vines of steel break out of the floor in a ring around the Guardian, climb it in coils (half
        /// winding one way, half the other) and hold it for <paramref name="seconds"/>, then sink back.
        /// </summary>
        /// <param name="radius">The Guardian's body radius.</param>
        /// <param name="height">The Guardian's height: the vines climb to about three quarters of it.</param>
        /// <param name="onPlayer">The Guardian's own Steel Bind: the vines hold her instead (her radius and height given).</param>
        public void SteelBind(Vector3 guardian, float radius, float height, float seconds, bool onPlayer = false)
        {
            _vinesOnPlayer = onPlayer;
            if (_vines.Count == 0)
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit != null)
                {
                    _steel = new Material(lit);
                    _steel.SetColor("_BaseColor", new Color(0.58f, 0.6f, 0.64f));
                    _steel.SetFloat("_Metallic", 1f);
                    _steel.SetFloat("_Smoothness", 0.62f);
                }
                for (var i = 0; i < VineCount; i++)
                {
                    var vine = Line("Steel Vine", VinePoints, 0.2f, false);
                    if (_steel != null) vine.sharedMaterial = _steel;
                    // Thick where it leaves the floor, thin at its tip.
                    vine.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.7f), new Keyframe(1f, 0.15f));
                    vine.numCornerVertices = 3;
                    vine.numCapVertices = 3;
                    vine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    _vines.Add(vine);
                }
            }
            _vineRadius = Mathf.Max(0.4f, radius);
            _vineHeight = Mathf.Max(1f, height);
            _vinesFrom = Time.time;
            _vinesUntil = Time.time + seconds;
            // The floor breaks where they come up.
            Ring(new Vector3(guardian.x, 0.1f, guardian.z), _vineRadius * 0.8f, _vineRadius + 2.6f, 0.45f, new Color(0.7f, 0.72f, 0.78f));
        }

        void UpdateVines(CombatSim sim)
        {
            if (_vines.Count == 0) return;
            var now = Time.time;
            var showing = now < _vinesUntil + VineRetract;
            foreach (var vine in _vines) vine.enabled = showing;
            if (!showing) return;

            // How much of each vine is out of the floor: it climbs fast, holds, then sinks back.
            var grow = Mathf.Clamp01((now - _vinesFrom) / VineGrow);
            var reach = grow * grow * (3f - 2f * grow) * (1f - Mathf.Clamp01((now - _vinesUntil) / VineRetract));
            var centre = TelegraphMeshes.ToWorld(_vinesOnPlayer ? sim.PlayerPosition : sim.GuardianPosition, 0f);
            for (var v = 0; v < _vines.Count; v++)
            {
                var start = v * Mathf.PI * 2f / _vines.Count;
                var winding = (v & 1) == 0 ? 1f : -1f;
                var turns = 1.1f + 0.25f * (v % 3);          // some coil tighter than others
                var top = _vineHeight * (0.6f + 0.07f * (v % 4));
                for (var k = 0; k < VinePoints; k++)
                {
                    var t = k / (VinePoints - 1f) * reach;    // how far along the whole vine this point is
                    var angle = start + winding * turns * Mathf.PI * 2f * t;
                    // It leaves the floor a step outside the body and closes onto it within the first third.
                    var close = Mathf.Clamp01(t * 3f);
                    var r = Mathf.Lerp(_vineRadius + 1.1f, _vineRadius * 0.95f + 0.12f, close * close * (3f - 2f * close));
                    // A slow shiver while it holds, strongest at the tip.
                    r += 0.05f * t * Mathf.Sin(now * 9f + v * 1.7f + t * 6f);
                    _vines[v].SetPosition(k, centre + new Vector3(Mathf.Cos(angle) * r, top * t, Mathf.Sin(angle) * r));
                }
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
