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
            public GameObject Sheet;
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
                    // The sheet: a soft disc lying on the floor.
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
                view.Edge.startColor = view.Edge.endColor = new Color(IceCore.r, IceCore.g, IceCore.b, 0.9f * fade);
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
            if (view.SheetMaterial != null) Object.Destroy(view.SheetMaterial);
        }

        void ResetFrost()
        {
            foreach (var v in _frostViews.Values) DestroyFrost(v);
            _frostViews.Clear();
            if (_frostAim != null) _frostAim.enabled = false;
        }
    }
}
