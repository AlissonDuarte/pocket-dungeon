using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PocketDungeon.Art
{
    /// <summary>
    /// Aplica um BookArtProfile na cena atual (Directional Light, Ambient Trilight, Fog, Camera e URP Volume).
    /// </summary>
    public static class BookArtApplier
    {
        public static void ApplySkybox(Color top, Color horizon, Color bottom, Camera mainCamera, float exponent = 1.6f)
        {
            var template = Resources.Load<Material>("Pocket/SkyboxGradient");
            Shader skyShader = template != null ? template.shader : Shader.Find("PocketDungeon/SkyboxGradient");
            if (skyShader != null)
            {
                var skyMat = template != null ? new Material(template) : new Material(skyShader);
                skyMat.SetColor("_TopColor", top);
                skyMat.SetColor("_HorizonColor", horizon);
                skyMat.SetColor("_BottomColor", bottom);
                skyMat.SetFloat("_Exponent", exponent);
                RenderSettings.skybox = skyMat;
                if (mainCamera != null) mainCamera.clearFlags = CameraClearFlags.Skybox;
            }
            else if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = bottom;
            }
        }

        public static void Apply(BookArtProfile profile, Light directionalLight = null, Camera mainCamera = null, Volume globalVolume = null)
        {
            if (profile == null) return;

            // 1. Ambient Trilight
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = profile.ambientSky;
            RenderSettings.ambientEquatorColor = profile.ambientEquator;
            RenderSettings.ambientGroundColor = profile.ambientGround;

            // 2. Fog
            RenderSettings.fog = profile.fogEnabled;
            RenderSettings.fogMode = profile.fogMode;
            RenderSettings.fogColor = profile.fogColor;
            RenderSettings.fogStartDistance = profile.fogStart;
            RenderSettings.fogEndDistance = profile.fogEnd;
            RenderSettings.fogDensity = profile.fogDensity;

            // 3. Directional Light
            if (directionalLight == null)
            {
                var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional) { directionalLight = l; break; }
                }
            }
            if (directionalLight != null)
            {
                directionalLight.color = profile.sunColor;
                directionalLight.intensity = profile.sunIntensity;
                directionalLight.transform.rotation = Quaternion.Euler(profile.sunEuler);
                directionalLight.shadows = LightShadows.Soft;
                directionalLight.shadowStrength = profile.shadowStrength;
            }

            // 4. Camera Background + Skybox Gradiente (elimina fundo sólido chapado)
            if (mainCamera == null) mainCamera = Camera.main;
            ApplySkybox(profile.ambientSky * 0.55f, profile.fogColor, profile.cameraBackground * 0.65f, mainCamera, 1.6f);

            // 5. Global URP Volume
            if (globalVolume == null)
            {
                globalVolume = Object.FindFirstObjectByType<Volume>();
            }
            if (globalVolume != null)
            {
                if (globalVolume.profile == null)
                    globalVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();

                var vp = globalVolume.profile;

                if (!vp.TryGet(out Tonemapping tone)) tone = vp.Add<Tonemapping>(true);
                tone.active = true;
                tone.mode.Override(TonemappingMode.Neutral);

                if (!vp.TryGet(out Bloom bloom)) bloom = vp.Add<Bloom>(true);
                bloom.active = true;
                // Matte look of the original: only lamps, lava and magic bloom.
                bloom.threshold.Override(Mathf.Max(1.1f, profile.bloomThreshold));
                bloom.intensity.Override(profile.bloomIntensity * .45f);
                bloom.scatter.Override(profile.bloomScatter);

                if (!vp.TryGet(out Vignette vig)) vig = vp.Add<Vignette>(true);
                vig.active = true;
                vig.color.Override(profile.vignetteColor);
                vig.intensity.Override(profile.vignetteIntensity * .6f);
                vig.smoothness.Override(profile.vignetteSmoothness);

                if (!vp.TryGet(out ColorAdjustments ca)) ca = vp.Add<ColorAdjustments>(true);
                ca.active = true;
                ca.postExposure.Override(profile.postExposure);
                ca.contrast.Override(profile.contrast * .35f);
                ca.saturation.Override(profile.saturation);

                if (!vp.TryGet(out SplitToning st)) st = vp.Add<SplitToning>(true);
                st.active = true;
                st.shadows.Override(Color.Lerp(profile.splitToningShadows, Color.gray, .8f));
                st.highlights.Override(Color.Lerp(profile.splitToningHighlights, Color.gray, .8f));
                st.balance.Override(profile.splitToningBalance);
            }
        }
    }
}
