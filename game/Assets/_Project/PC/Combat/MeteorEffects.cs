using System.Collections.Generic;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Meteor (the magic ultimate, 2026-12-06): the marked spot shows as a circle of fire that a ring closes on while
    /// the meteor is on its way, the meteor comes down out of the sky over the last of that time, bursts, and leaves
    /// the ground burning. Built here from the same additive pieces as the fireball; nothing here changes the fight.
    /// </summary>
    public sealed partial class SpellEffects
    {
        const float MeteorFallSeconds = 0.9f;
        static readonly Vector3 MeteorFrom = new Vector3(-14f, 34f, 9f);

        sealed class MeteorView
        {
            public Vector3 Spot;
            public float Radius, HitTime;
            public LineRenderer Mark;
            public GameObject Rock;
        }

        sealed class BurnView
        {
            public Vector3 Spot;
            public float Radius, Until, NextFlame;
            public LineRenderer Edge;
        }

        readonly Dictionary<int, MeteorView> _meteorViews = new Dictionary<int, MeteorView>();
        readonly Dictionary<int, BurnView> _burnViews = new Dictionary<int, BurnView>();
        LineRenderer _meteorAim;

        void UpdateMeteors(CombatSim sim, Ability aiming, Vector2? aimPoint)
        {
            // The aim: the blast's circle under the cursor, held at the spell's range.
            _meteorAim ??= Line("Meteor Aim", 64, 0.2f, true);
            _meteorAim.enabled = aiming == Ability.Meteor;
            if (aiming == Ability.Meteor)
            {
                var player = TelegraphMeshes.ToWorld(sim.PlayerPosition, 0f);
                var spot = aimPoint.HasValue ? new Vector3(aimPoint.Value.x, 0f, aimPoint.Value.y) : TelegraphMeshes.ToWorld(sim.GuardianPosition, 0f);
                var reach = spot - player;
                reach.y = 0f;
                if (reach.magnitude > PlayerRules.MeteorRange) spot = player + reach.normalized * PlayerRules.MeteorRange;
                Circle(_meteorAim, spot, PlayerRules.MeteorRadius, 0.1f);
                _meteorAim.startColor = _meteorAim.endColor = new Color(FireEdge.r, FireEdge.g, FireEdge.b, 0.85f);
            }

            var falling = new HashSet<int>();
            foreach (var m in sim.Meteors)
            {
                falling.Add(m.Id);
                if (!_meteorViews.TryGetValue(m.Id, out var view))
                {
                    var spot = TelegraphMeshes.ToWorld(m.Position, 0f);
                    view = new MeteorView { Spot = spot, Radius = m.Radius, HitTime = m.HitTime, Mark = Line("Meteor Mark", 64, 0.28f, true) };
                    view.Mark.enabled = true;
                    Circle(view.Mark, spot, m.Radius, 0.1f);
                    view.Mark.startColor = view.Mark.endColor = new Color(1f, 0.3f, 0.05f, 0.9f);
                    Ring(new Vector3(spot.x, 0.12f, spot.z), m.Radius, 0.4f, Mathf.Max(0.05f, m.HitTime - sim.Time), FireEdge);
                    // The bought effect: its rune burns on the spot until the meteor lands, and its pillar of fire rises then.
                    if (Bought("meteor", out var fx))
                        Quiet(Spawn(fx, spot, Quaternion.identity, Vector3.one * (m.Radius / Mathf.Max(0.1f, fx.Size)), fx.Lead / Mathf.Max(0.2f, m.HitTime - sim.Time)), 0f);
                    Burst(spot + Vector3.up * 0.3f, 0.6f, 2.4f, 0.35f, FireCore, 6f);
                    _meteorViews[m.Id] = view;
                }
                var left = m.HitTime - sim.Time;
                if (left <= MeteorFallSeconds)
                {
                    if (view.Rock == null) view.Rock = BoltInFlight(view.Spot + MeteorFrom, FireCore, FireEdge, 6f);
                    var t = 1f - Mathf.Clamp01(left / MeteorFallSeconds);
                    view.Rock.transform.position = Vector3.Lerp(view.Spot + MeteorFrom, view.Spot + Vector3.up * 0.8f, t * t);
                    // It trails fire and smoke-dark embers all the way down.
                    for (var k = 0; k < 3; k++)
                        Spark(view.Rock.transform.position + Random.insideUnitSphere * 1.2f, Random.onUnitSphere * 3f + Vector3.up * 2f, Random.Range(0.4f, 0.9f), k == 0 ? FireCore : FireEdge, Random.Range(0.5f, 1.1f));
                    Burst(view.Rock.transform.position, 2.5f, 0.6f, 0.3f, FireEdge, 0f);
                }
                // The mark beats faster as the meteor nears.
                var beat = 0.6f + 0.4f * Mathf.Sin(Time.time * Mathf.Lerp(8f, 30f, 1f - Mathf.Clamp01(left / PlayerRules.MeteorDelay)));
                view.Mark.startColor = view.Mark.endColor = new Color(1f, 0.3f, 0.05f, beat);
            }
            foreach (var id in new List<int>(_meteorViews.Keys))
            {
                if (falling.Contains(id)) continue;
                var view = _meteorViews[id];
                _meteorViews.Remove(id);
                if (view.Mark != null) Object.Destroy(view.Mark.gameObject);
                if (view.Rock != null) Object.Destroy(view.Rock);
                MeteorBlast(view.Spot, view.Radius);
            }

            var burning = new HashSet<int>();
            foreach (var b in sim.Burning)
            {
                burning.Add(b.Id);
                if (!_burnViews.TryGetValue(b.Id, out var view))
                {
                    var spot = TelegraphMeshes.ToWorld(b.Position, 0f);
                    view = new BurnView { Spot = spot, Radius = b.Radius, Until = b.Until, Edge = Line("Burning Ground", 64, 0.16f, true) };
                    view.Edge.enabled = true;
                    Circle(view.Edge, spot, b.Radius, 0.08f);
                    _burnViews[b.Id] = view;
                }
                var fade = Mathf.Clamp01((b.Until - sim.Time) / 0.8f);
                view.Edge.startColor = view.Edge.endColor = new Color(1f, 0.35f, 0.05f, 0.7f * fade);
                if (Time.time < view.NextFlame) continue;
                view.NextFlame = Time.time + 0.05f;
                // Flames licking up all over the struck ground.
                var p = Random.insideUnitCircle * view.Radius;
                var at = view.Spot + new Vector3(p.x, 0.3f, p.y);
                Burst(at, 0.5f, Random.Range(1.2f, 2.2f), Random.Range(0.35f, 0.6f), Random.value < 0.4f ? FireCore : FireEdge, 0f);
                Spark(at, Vector3.up * Random.Range(2f, 5f) + Random.insideUnitSphere, Random.Range(0.4f, 0.8f), FireEdge, 0.25f);
            }
            foreach (var id in new List<int>(_burnViews.Keys))
            {
                if (burning.Contains(id)) continue;
                if (_burnViews[id].Edge != null) Object.Destroy(_burnViews[id].Edge.gameObject);
                _burnViews.Remove(id);
            }
        }

        /// <summary>The meteor strikes: a white flash, a fireball over the whole circle, a column of fire, shockwaves and a shower of embers.</summary>
        void MeteorBlast(Vector3 at, float radius)
        {
            var size = radius / 2.2f;
            Explode(at + Vector3.up * 0.5f, size);
            Burst(at + Vector3.up, radius * 0.5f, radius * 2.6f, 0.25f, Color.white, 30f);
            Burst(at + Vector3.up, radius * 0.6f, radius * 2.2f, 0.9f, FireEdge, 26f);
            for (var k = 1; k <= 6; k++)
                Burst(at + Vector3.up * (1.6f * k), radius * 0.7f, 0.3f, 0.4f + 0.06f * k, k % 2 == 0 ? FireCore : FireEdge, 0f);
            Ring(new Vector3(at.x, 0.12f, at.z), 0.5f, radius * 2.4f, 0.6f, FireEdge);
            Ring(new Vector3(at.x, 0.12f, at.z), 0.5f, radius * 1.4f, 0.45f, Color.white);
            Ring(new Vector3(at.x, 0.14f, at.z), radius * 0.3f, radius * 3.4f, 0.9f, FireCore);
            Later(0.12f, () => Ring(new Vector3(at.x, 0.14f, at.z), 0.5f, radius * 2.8f, 0.7f, FireEdge));
            Burst(at + Vector3.up * 2f, radius, radius * 4f, 0.5f, FireCore, 40f);
            for (var i = 0; i < 140; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.3f;
                Spark(at, dir.normalized * Random.Range(6f, 26f), Random.Range(0.6f, 1.6f), i % 3 == 0 ? FireCore : FireEdge, Random.Range(0.35f, 0.8f));
            }
        }

        void ResetMeteors()
        {
            foreach (var v in _meteorViews.Values)
            {
                if (v.Mark != null) Object.Destroy(v.Mark.gameObject);
                if (v.Rock != null) Object.Destroy(v.Rock);
            }
            _meteorViews.Clear();
            foreach (var v in _burnViews.Values) if (v.Edge != null) Object.Destroy(v.Edge.gameObject);
            _burnViews.Clear();
            if (_meteorAim != null) _meteorAim.enabled = false;
        }
    }
}
