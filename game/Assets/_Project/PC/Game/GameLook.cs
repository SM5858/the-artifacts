using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// The picture's finish [DECIDED 2026-12-03 by the student: post-processing and lighting before any bought scenery]:
    /// a late-afternoon sun and sky, a little haze for depth, and URP's post-processing (bloom so that effects and
    /// tells glow, filmic tone mapping, a small lift in contrast and colour, a faint vignette). Made in code when
    /// the scene starts, so a fresh clone looks the same without any asset to set up; the interface is drawn after
    /// it and is not affected.
    /// </summary>
    public static class GameLook
    {
        static readonly Color SunColor = new Color(1f, 0.93f, 0.8f);
        /// <summary>The campus's haze: far buildings fade a little toward the sky. A fight has its own fog (CampusHub.Battle).</summary>
        static readonly Color Haze = new Color(0.69f, 0.77f, 0.86f);

        public static void Apply(Camera camera)
        {
            Finish(camera);
            Light sun = null;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) sun = light;
            if (sun != null)
            {
                // Lower and warmer than noon: longer shadows give the buildings and statues their shape.
                sun.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
                sun.color = SunColor;
                sun.intensity = 1.35f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.85f;
                RenderSettings.sun = sun;
            }
            Sky();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 700f;
        }

        /// <summary>Unity's procedural sky, tuned: a deeper blue overhead, a pale horizon, a visible sun; it also lights the shade.</summary>
        static void Sky()
        {
            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return;
            var sky = new Material(shader) { name = "Campus Sky", hideFlags = HideFlags.HideAndDontSave };
            sky.SetFloat("_SunSize", 0.045f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 0.95f);
            sky.SetColor("_SkyTint", new Color(0.42f, 0.52f, 0.7f));
            sky.SetColor("_GroundColor", new Color(0.56f, 0.55f, 0.52f));
            sky.SetFloat("_Exposure", 1.2f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.15f;
            RenderSettings.reflectionIntensity = 0.9f;
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>Post-processing on the camera, and the one global volume that sets it.</summary>
        static void Finish(Camera camera)
        {
            if (camera == null) return;
            camera.allowHDR = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            var go = new GameObject("Game Look");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            volume.profile = profile;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1f, 0.96f, 0.9f));
            bloom.highQualityFiltering.Override(true);

            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.Override(0.12f);
            colour.contrast.Override(12f);
            colour.saturation.Override(10f);

            var balance = profile.Add<WhiteBalance>(true);
            balance.temperature.Override(6f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);
        }
    }
}
