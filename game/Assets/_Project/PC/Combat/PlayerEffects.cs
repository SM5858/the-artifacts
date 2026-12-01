using UnityEngine;

namespace TheArtifacts.PC.Combat
{
    /// <summary>
    /// The player's attack effects, timed by <see cref="PlayerMotion"/>'s clips: a trail from the blade's tip while it
    /// cuts (a thin, quick one for the slashes and Lunge; a wide, bright one that lingers for Overpower's diagonal cut),
    /// and Overpower's aura, sparks rising around her with a soft glow and a light that swell while she gathers herself
    /// and fade after the blow.
    /// </summary>
    public sealed class PlayerEffects
    {
        static readonly Color Core = new Color(1f, 0.97f, 0.9f);
        static readonly Color Blue = new Color(0.55f, 0.78f, 1f);
        static readonly Color Gold = new Color(1f, 0.85f, 0.45f);

        readonly Transform _tip;
        readonly TrailRenderer _trail;
        readonly ParticleSystem _sparks, _glow;
        readonly Light _light;
        readonly Material _markMaterial;
        readonly Mesh _crescent = Crescent(40);
        readonly System.Collections.Generic.List<(Transform t, Material m, float born, float life, float scale, Color color)> _marks =
            new System.Collections.Generic.List<(Transform, Material, float, float, float, Color)>();
        bool _cutting;

        /// <param name="feet">Where the aura rises from: the model's root, at her feet.</param>
        public PlayerEffects(Transform feet)
        {
            var dot = SoftDot(64);
            var additive = Additive(dot);

            _tip = new GameObject("Blade Tip").transform;
            _tip.SetParent(feet, false);
            _trail = _tip.gameObject.AddComponent<TrailRenderer>();
            _trail.emitting = false;
            _trail.minVertexDistance = 0.015f;
            _trail.alignment = LineAlignment.View;
            _trail.numCapVertices = 2;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.material = Additive(null);
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));

            _sparks = Particles("Aura Sparks", feet, additive, local: false);
            {
                var main = _sparks.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
                main.startColor = new ParticleSystem.MinMaxGradient(Blue, Gold);
                main.maxParticles = 500;
                var shape = _sparks.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 0.5f;
                shape.radiusThickness = 0.3f;
                shape.rotation = new Vector3(90f, 0f, 0f);
                var velocity = _sparks.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                velocity.y = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
                velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                var fade = _sparks.colorOverLifetime;
                fade.enabled = true;
                fade.color = Fade(1f);
                var size = _sparks.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            }

            _glow = Particles("Aura Glow", feet, additive, local: true);
            {
                var main = _glow.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(Blue.r, Blue.g, Blue.b, 0.22f), new Color(Core.r, Core.g, Core.b, 0.16f));
                main.maxParticles = 80;
                var shape = _glow.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(0.35f, 1.3f, 0.35f);
                shape.position = new Vector3(0f, 0.9f, 0f);
                var fade = _glow.colorOverLifetime;
                fade.enabled = true;
                fade.color = Fade(1f);
            }

            _light = new GameObject("Aura Light").AddComponent<Light>();
            _light.transform.SetParent(feet, false);
            _light.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            _light.type = LightType.Point;
            _light.color = Blue;
            _light.range = 4f;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;

            _markMaterial = Additive(null);
        }

        /// <summary>
        /// A large crescent slash mark across the Guardian's body, facing the player: it flashes on as the blow lands, grows a
        /// little, and fades (Double Strike's two cuts, tilted opposite ways).
        /// </summary>
        /// <param name="centre">World point on the Guardian's front where the cut lands.</param>
        /// <param name="towardViewer">Direction from the Guardian toward the player (the mark faces it).</param>
        /// <param name="tiltDegrees">Roll of the cut in the view plane: positive runs from high right to low left.</param>
        /// <param name="radius">Half the mark's length, metres.</param>
        public void SlashMark(Vector3 centre, Vector3 towardViewer, float tiltDegrees, float radius, Color color, float life = 0.45f)
        {
            var go = new GameObject("Slash Mark");
            go.AddComponent<MeshFilter>().sharedMesh = _crescent;
            var renderer = go.AddComponent<MeshRenderer>();
            var m = new Material(_markMaterial);
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var t = go.transform;
            towardViewer.y = 0f;
            if (towardViewer.sqrMagnitude < 1e-6f) towardViewer = Vector3.forward;
            t.SetPositionAndRotation(centre + towardViewer.normalized * 0.05f,
                Quaternion.LookRotation(-towardViewer.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, tiltDegrees));
            t.localScale = Vector3.one * radius;
            _marks.Add((t, m, Time.time, life, radius, color));
            Tint(m, color, 1f);
        }

        /// <summary>Moves the trail's anchor to a point (world space) on <paramref name="parent"/>: the blade's tip.</summary>
        public void AttachBladeTip(Transform parent, Vector3 worldTip)
        {
            _tip.SetParent(parent, true);
            _tip.position = worldTip;
            _trail.Clear();
        }

        public void Reset()
        {
            foreach (var mark in _marks) if (mark.t != null) Object.Destroy(mark.t.gameObject);
            _marks.Clear();
            _cutting = false;
            _trail.emitting = false;
            _trail.Clear();
            _sparks.Clear();
            _glow.Clear();
            _light.intensity = 0f;
        }

        /// <summary>Set while Ultimate Slash runs: a wide gold trail streams behind the blade through every blink.</summary>
        public bool Ultimate;

        public void Update(PlayerMotion motion)
        {
            var overpower = motion.Current == PlayerMotion.Action.Overpower || Ultimate;
            var cutting = motion.Trail > 0.05f || Ultimate;
            if (cutting && !_cutting)
            {
                // Overpower's cut leaves a wide, bright mark that lingers; the others a quick, thin streak.
                var dbl = motion.Current == PlayerMotion.Action.Double;
                _trail.time = overpower ? 0.65f : dbl ? 0.32f : 0.2f;
                _trail.widthMultiplier = overpower ? 0.32f : dbl ? 0.2f : 0.1f;
                _trail.colorGradient = Streak(overpower ? Gold : Blue, overpower ? 1f : 0.8f);
                if (overpower) _sparks.Emit(80);
            }
            _cutting = cutting;
            _trail.emitting = cutting;

            for (var i = _marks.Count - 1; i >= 0; i--)
            {
                var mark = _marks[i];
                var age = (Time.time - mark.born) / mark.life;
                if (age >= 1f || mark.t == null)
                {
                    if (mark.t != null) Object.Destroy(mark.t.gameObject);
                    _marks.RemoveAt(i);
                    continue;
                }
                mark.t.localScale = Vector3.one * mark.scale * (1f + 0.15f * age);
                Tint(mark.m, mark.color, (1f - age) * (1f - age));
            }

            var aura = motion.Aura;
            var sparks = _sparks.emission;
            sparks.rateOverTime = 260f * aura;
            var glow = _glow.emission;
            glow.rateOverTime = 40f * aura;
            _light.intensity = 4f * aura;
        }

        static void Tint(Material m, Color color, float alpha)
        {
            var c = new Color(color.r, color.g, color.b, alpha);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
        }

        /// <summary>
        /// A unit crescent in the XY plane (facing -Z): an arc from upper right to lower left through the centre's left,
        /// thick in the middle and pointed at both ends, with a white-hot inner edge fading outward (vertex colors).
        /// </summary>
        static Mesh Crescent(int segments)
        {
            var verts = new Vector3[(segments + 1) * 2];
            var colors = new Color[verts.Length];
            var tris = new int[segments * 6];
            const float sweep = 150f * Mathf.Deg2Rad, start = 15f * Mathf.Deg2Rad;
            for (var i = 0; i <= segments; i++)
            {
                var u = (float)i / segments;
                var a = start + u * sweep;
                var thick = 0.22f * Mathf.Sin(u * Mathf.PI);
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                // The arc is centred to the right of the origin so the cut passes through the middle of the body.
                var centre = new Vector3(0.35f, 0f, 0f);
                verts[i * 2] = centre + dir * (1f - thick);
                verts[i * 2 + 1] = centre + dir * 1f;
                var edge = Mathf.Sin(u * Mathf.PI);
                colors[i * 2] = new Color(1f, 1f, 1f, 0.15f * edge);
                colors[i * 2 + 1] = new Color(1f, 1f, 1f, edge);
                if (i == segments) break;
                var k = i * 6;
                tris[k] = i * 2; tris[k + 1] = i * 2 + 1; tris[k + 2] = i * 2 + 2;
                tris[k + 3] = i * 2 + 1; tris[k + 4] = i * 2 + 3; tris[k + 5] = i * 2 + 2;
            }
            var mesh = new Mesh { name = "Slash Crescent", vertices = verts, colors = colors, triangles = tris };
            // Two-sided: duplicate the triangles reversed so it shows from either side.
            var both = new int[tris.Length * 2];
            tris.CopyTo(both, 0);
            for (var i = 0; i < tris.Length; i += 3)
            {
                both[tris.Length + i] = tris[i];
                both[tris.Length + i + 1] = tris[i + 2];
                both[tris.Length + i + 2] = tris[i + 1];
            }
            mesh.triangles = both;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A steady magical glow fixed to a held weapon (the crystal in the head of the Staff of Alma Mater): a soft
        /// pulsing core, motes that drift up out of it, and a light of the same colour. It is a child of the weapon, so it
        /// goes when the weapon is taken off.
        /// </summary>
        public static GameObject WeaponGlow(Transform weapon, Vector3 worldPosition, Color color)
        {
            var root = new GameObject("Weapon Glow");
            root.transform.SetParent(weapon, false);
            root.transform.position = worldPosition;
            var additive = Additive(SoftDot(64));

            var core = Particles("Glow Core", root.transform, additive, local: true);
            {
                var main = core.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.5f);
                main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
                main.maxParticles = 40;
                var emission = core.emission;
                emission.rateOverTime = 9f;
                var fade = core.colorOverLifetime;
                fade.enabled = true;
                fade.color = Fade(0.55f);
            }
            var motes = Particles("Glow Motes", root.transform, additive, local: false);
            {
                var main = motes.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.startColor = new ParticleSystem.MinMaxGradient(color, Color.white);
                main.maxParticles = 80;
                var emission = motes.emission;
                emission.rateOverTime = 16f;
                var shape = motes.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.12f;
                var velocity = motes.velocityOverLifetime;
                velocity.enabled = true;
                velocity.space = ParticleSystemSimulationSpace.World;
                velocity.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                velocity.y = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                velocity.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                var fade = motes.colorOverLifetime;
                fade.enabled = true;
                fade.color = Fade(1f);
            }
            var light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 5f;
            light.intensity = 2.5f;
            light.shadows = LightShadows.None;
            return root;
        }

        static ParticleSystem Particles(string name, Transform parent, Material material, bool local)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static ParticleSystem.MinMaxGradient Fade(float peak)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.2f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        /// <summary>White at the blade, fading through the tint to nothing at the trail's end.</summary>
        static Gradient Streak(Color tint, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Core, 0f), new GradientColorKey(tint, 0.35f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        /// <summary>An unlit additive material that takes vertex colors (particles, trails).</summary>
        internal static Material Additive(Texture texture)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var m = new Material(shader);
            if (shader.name.Contains("Particles"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);  // additive
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetColor("_BaseColor", Color.white);
                if (texture != null) m.SetTexture("_BaseMap", texture);
            }
            else if (texture != null) m.mainTexture = texture;
            return m;
        }

        /// <summary>A round, soft-edged white dot for the particles.</summary>
        internal static Texture2D SoftDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255f * a * a));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
