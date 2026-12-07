using System.Collections.Generic;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Frost Field (2026-12-06): the marked ground shows as a pale blue sheet with a bright rim for as long as it is
    /// frozen, with shards of ice rising off it, and a ring that races out as it freezes. Built here from the same
    /// additive pieces as the other spells; nothing here changes the fight.
    /// </summary>
    public sealed partial class SpellEffects
    {
        static readonly Color IceCore = new Color(0.85f, 0.97f, 1f);
        static readonly Color IceEdge = new Color(0.35f, 0.75f, 1f);

        sealed class FrostView
        {
            public Vector3 Spot;
            public float Radius, NextShard;
            public LineRenderer Edge;
            public GameObject Sheet, Ice;
            public Material SheetMaterial;
        }

        readonly Dictionary<int, FrostView> _frostViews = new Dictionary<int, FrostView>();
        LineRenderer _frostAim;

        void UpdateFrost(CombatSim sim, Ability aiming, Vector2? aimPoint)
        {
            // The aim: the field's circle under the cursor, held at the spell's range.
            _frostAim ??= Line("Frost Aim", 64, 0.2f, true);
            _frostAim.enabled = aiming == Ability.FrostField;
            if (aiming == Ability.FrostField)
            {
                var player = TelegraphMeshes.ToWorld(sim.PlayerPosition, 0f);
                var spot = aimPoint.HasValue ? new Vector3(aimPoint.Value.x, 0f, aimPoint.Value.y) : TelegraphMeshes.ToWorld(sim.GuardianPosition, 0f);
                var reach = spot - player;
                reach.y = 0f;
                if (reach.magnitude > PlayerRules.FrostFieldRange) spot = player + reach.normalized * PlayerRules.FrostFieldRange;
                Circle(_frostAim, spot, PlayerRules.FrostFieldRadius, 0.1f);
                _frostAim.startColor = _frostAim.endColor = new Color(IceEdge.r, IceEdge.g, IceEdge.b, 0.85f);
            }

            var frozen = new HashSet<int>();
            foreach (var f in sim.Frost)
            {
                frozen.Add(f.Id);
                if (!_frostViews.TryGetValue(f.Id, out var view))
                {
                    var spot = TelegraphMeshes.ToWorld(f.Position, 0f);
                    view = new FrostView { Spot = spot, Radius = f.Radius, Edge = Line("Frost Field", 64, 0.22f, true) };
                    view.Edge.enabled = true;
                    Circle(view.Edge, spot, f.Radius, 0.08f);
                    // The bought effects, where the project has them: a burst of ice, and frozen ground that stays
                    // until the field thaws (it stops growing a little before, and fades). The rim stays, thin, to
                    // show exactly how far the field reaches.
                    if (Bought("frost_field", out var ground))
                    {
                        view.Ice = Spawn(ground, spot, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Vector3.one * (f.Radius / Mathf.Max(0.1f, ground.Size)), 1f);
                        Quiet(view.Ice, Mathf.Max(0.1f, f.Until - sim.Time - 0.6f));
                        if (Bought("frost_field_cast", out var nova))
                            Quiet(Spawn(nova, spot, Quaternion.identity, Vector3.one * (f.Radius / Mathf.Max(0.1f, nova.Size)), 1f), 0f);
                        view.Edge.widthMultiplier = 0.1f;
                        _frostViews[f.Id] = view;
                        continue;
                    }
                    // Made in code otherwise. The sheet: a soft disc lying on the floor.
                    view.Sheet = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(view.Sheet.GetComponent<Collider>());
                    view.Sheet.name = "Frost Sheet";
                    view.Sheet.transform.SetParent(_parent, false);
                    view.Sheet.transform.position = new Vector3(spot.x, 0.06f, spot.z);
                    view.Sheet.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    view.Sheet.transform.localScale = Vector3.one * f.Radius * 2.6f;
                    view.SheetMaterial = new Material(_glow);
                    view.Sheet.GetComponent<MeshRenderer>().sharedMaterial = view.SheetMaterial;
                    view.Sheet.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    Ring(new Vector3(spot.x, 0.12f, spot.z), 0.5f, f.Radius, 0.3f, IceCore);
                    Burst(spot + Vector3.up * 0.4f, 1f, f.Radius * 1.6f, 0.35f, IceCore, 8f);
                    for (var i = 0; i < 24; i++)
                    {
                        var p = Random.insideUnitCircle * f.Radius;
                        Spark(spot + new Vector3(p.x, 0.2f, p.y), Vector3.up * Random.Range(2f, 6f), Random.Range(0.4f, 0.8f), i % 2 == 0 ? IceCore : IceEdge, 0.3f);
                    }
                    _frostViews[f.Id] = view;
                }
                var fade = Mathf.Clamp01((f.Until - sim.Time) / 0.8f);
                var shimmer = 0.85f + 0.15f * Mathf.Sin(Time.time * 5f);
                view.Edge.startColor = view.Edge.endColor = new Color(IceCore.r, IceCore.g, IceCore.b, (view.Ice != null ? 0.55f : 0.9f) * fade);
                if (view.Sheet == null) continue;
                view.SheetMaterial.color = new Color(IceEdge.r, IceEdge.g, IceEdge.b, 0.32f * fade * shimmer);
                if (Time.time < view.NextShard) continue;
                view.NextShard = Time.time + 0.09f;
                var q = Random.insideUnitCircle * view.Radius;
                Spark(view.Spot + new Vector3(q.x, 0.15f, q.y), Vector3.up * Random.Range(0.6f, 1.8f), Random.Range(0.5f, 1f), Random.value < 0.5f ? IceCore : IceEdge, 0.22f);
            }
            foreach (var id in new List<int>(_frostViews.Keys))
            {
                if (frozen.Contains(id)) continue;
                DestroyFrost(_frostViews[id]);
                _frostViews.Remove(id);
            }
        }

        static void DestroyFrost(FrostView view)
        {
            if (view.Edge != null) Object.Destroy(view.Edge.gameObject);
            if (view.Sheet != null) Object.Destroy(view.Sheet);
            if (view.Ice != null) Object.Destroy(view.Ice, 1.5f);
            if (view.SheetMaterial != null) Object.Destroy(view.SheetMaterial);
        }

        /// <summary>Repel: a pale burst from her, rings racing out along the floor and sparks thrown the way the Guardian goes.</summary>
        public void Repel(Vector3 from, Vector3 guardian)
        {
            var colour = new Color(0.75f, 0.6f, 1f);
            var dir = guardian - from;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.forward;
            Burst(from + Vector3.up, 0.5f, PlayerRules.RepelRadius * 1.4f, 0.25f, Color.white, 12f);
            Ring(new Vector3(from.x, 0.12f, from.z), 0.5f, PlayerRules.RepelRadius, 0.3f, colour);
            Later(0.08f, () => Ring(new Vector3(from.x, 0.14f, from.z), 0.5f, PlayerRules.RepelRadius * 1.3f, 0.35f, Color.white));
            Burst(guardian + Vector3.up * 1.2f, 0.8f, 3.5f, 0.3f, colour, 8f);
            for (var i = 0; i < 40; i++)
                Spark(guardian + Vector3.up * Random.Range(0.3f, 2f) + Random.insideUnitSphere, (dir + Random.insideUnitSphere * 0.5f) * Random.Range(8f, 20f), Random.Range(0.3f, 0.7f), i % 3 == 0 ? Color.white : colour, Random.Range(0.25f, 0.5f));
        }

        void ResetFrost()
        {
            foreach (var v in _frostViews.Values) DestroyFrost(v);
            _frostViews.Clear();
            if (_frostAim != null) _frostAim.enabled = false;
        }
    }
}
