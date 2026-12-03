using System.Collections.Generic;
using TheArtifacts.Core.Combat;
using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// Bought effects in place of the ones made in code, where the set has one (<see cref="SkillVfxSet"/>): fitted to
    /// the skill's area, and started early enough that its own blow falls when the skill lands.
    /// </summary>
    public sealed partial class SpellEffects
    {
        /// <summary>The bought effects, or null: then everything is drawn by code.</summary>
        public SkillVfxSet Vfx;

        /// <summary>Warnings on the floor whose bought effect has started, with it (to remove it if the skill is broken off).</summary>
        readonly Dictionary<Telegraph, GameObject> _started = new Dictionary<Telegraph, GameObject>();

        bool Bought(string key, out SkillVfxSet.Entry entry)
        {
            entry = default;
            return Vfx != null && Vfx.TryGet(key, out entry);
        }

        /// <summary>
        /// Each frame for a warning on the floor: starts its bought effect when its blow would land with the skill.
        /// </summary>
        public void TelegraphShown(Telegraph t, float now)
        {
            if (_started.ContainsKey(t) || !Bought(t.Skill.Id, out var e) || e.Lead <= 0.05f) return;
            var lead = Mathf.Min(e.Lead, t.Tell);
            if (now < t.HitTime - lead) return;
            _started[t] = Place(e, t.Area, e.Lead / Mathf.Max(0.05f, lead));
        }

        /// <summary>
        /// A warning on the floor is gone: its skill landed (hit or dodged), or it was broken off. Draws the skill
        /// landing, by its bought effect or by code.
        /// </summary>
        public void TelegraphGone(Telegraph t, bool landed, SkillTheme theme, bool moves)
        {
            var started = _started.TryGetValue(t, out var go);
            _started.Remove(t);
            if (!landed)
            {
                if (go != null) Object.Destroy(go);
                return;
            }
            if (started) return;
            if (Bought(t.Skill.Id, out var e)) Place(e, t.Area, 1f);
            else SkillLanded(t.Skill, t.Area, theme, moves);
        }

        /// <summary>A bought effect fitted to an area: at its place, turned its way, scaled to its size.</summary>
        GameObject Place(SkillVfxSet.Entry e, Area area, float speed)
        {
            var size = Mathf.Max(0.1f, e.Size);
            switch (area)
            {
                case CircleArea c:
                    return Spawn(e, TelegraphMeshes.ToWorld(c.Center, 0f), Quaternion.Euler(0f, e.Yaw, 0f), Vector3.one * (c.Radius / size), speed);
                case RingArea r:
                    return Spawn(e, TelegraphMeshes.ToWorld(r.Center, 0f), Quaternion.Euler(0f, e.Yaw, 0f), Vector3.one * (r.OuterRadius / size), speed);
                case ConeArea cone:
                {
                    var facing = new Vector3(cone.Facing.X, 0f, cone.Facing.Y);
                    return Spawn(e, TelegraphMeshes.ToWorld(cone.Origin, 0f), Quaternion.LookRotation(facing) * Quaternion.Euler(0f, e.Yaw, 0f),
                        Vector3.one * (cone.Range / size), speed);
                }
                case LineArea line:
                {
                    var dir = new Vector3(line.Direction.X, 0f, line.Direction.Y);
                    var at = TelegraphMeshes.ToWorld(line.Origin, 0f) + (e.Centered ? dir * (line.Length * 0.5f) : Vector3.zero);
                    var along = line.Length / size;
                    var across = e.Wide > 0f ? line.Width / e.Wide : along;
                    var up = Mathf.Sqrt(along * across);
                    // Turned a quarter, its own X runs down the lane.
                    var quarter = Mathf.Abs(Mathf.Abs(e.Yaw) - 90f) < 1f;
                    return Spawn(e, at, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, e.Yaw, 0f),
                        quarter ? new Vector3(along, up, across) : new Vector3(across, up, along), speed);
                }
            }
            return null;
        }

        /// <summary>A bought effect about a body (a buff): scaled so that it stands a little outside it.</summary>
        bool PlaceAbout(string key, Vector3 floor, float radius)
        {
            if (!Bought(key, out var e)) return false;
            Spawn(e, floor, Quaternion.identity, Vector3.one * ((radius + 1f) / Mathf.Max(0.1f, e.Size)), 1f);
            return true;
        }

        /// <summary>
        /// A bought effect that brings more than its particles: its own sound is silenced (the game plays the skill's)
        /// and its own scripts are switched off (one pack's shake the camera and bend the lens, which the game's
        /// camera does for itself). With <paramref name="stopAfter"/> above 0, an effect made to loop stops giving
        /// off particles after that long and fades out instead of vanishing when it is removed.
        /// </summary>
        void Quiet(GameObject go, float stopAfter)
        {
            foreach (var a in go.GetComponentsInChildren<AudioSource>(true)) a.enabled = false;
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (m != null && m.GetType().Namespace == "Hovl") m.enabled = false;
            if (stopAfter <= 0f) return;
            Later(stopAfter, () =>
            {
                if (go == null) return;
                foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true)) p.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            });
        }

        GameObject Spawn(SkillVfxSet.Entry e, Vector3 at, Quaternion rotation, Vector3 scale, float speed)
        {
            var go = Object.Instantiate(e.Prefab, at, rotation, _parent);
            go.transform.localScale = Vector3.Scale(go.transform.localScale, scale);
            foreach (var p in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = p.main;
                // So the whole effect takes the size given, whatever each system was set to follow.
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpeed *= speed;
            }
            _placed.Add(go);
            Object.Destroy(go, (e.Life > 0f ? e.Life : 4f) / Mathf.Max(0.2f, speed) + 0.2f);
            if (_placed.Count > 64) _placed.RemoveAll(g => g == null);
            return go;
        }
    }
}
