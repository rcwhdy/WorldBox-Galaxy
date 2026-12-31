using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Galaxy
{
    public partial class GalaxyView
    {
        private const int TransmittanceLutWidth = 256;
        private const int TransmittanceLutHeight = 64;
        private const int MultiScatterLutSize = 32;

        private void AddAtmosphere(PlanetView pv, Mesh globe)
        {
            if (!GalaxyCfg.AtmosphereEnabled) return;
            AtmosphereProfile profile = AtmosphereTable.Find(pv.data.id);
            if (profile == null || profile.RadiusKm <= 0f || pv.data.visualRadius <= 0f) return;
            Shader shader = AtmosphereShader.Load();
            Shader lutShader = AtmosphereShader.LoadLut();
            if (shader == null || lutShader == null) return;

            RenderTexture transmittance;
            RenderTexture multipleScatter;
            if (!TryBakeLuts(profile, lutShader, out transmittance, out multipleScatter))
            {
                return;
            }
            Own(transmittance);
            Own(multipleScatter);
            pv.transmittanceLut = transmittance;

            float radius = pv.data.visualRadius;
            float kmPerUnit = profile.RadiusKm / radius;
            float topRadius = radius + profile.TopAltitudeKm / kmPerUnit;
            GameObject go = null;
            try
            {
                go = new GameObject("Atmosphere_" + pv.data.id);
                go.transform.SetParent(pv.go.transform, false);
                go.transform.localRotation = Quaternion.identity;
                // The parent planet is scaled to the globe diameter; a unit
                // sphere child at 1.0 would have the same radius as the planet.
                go.transform.localScale = Vector3.one * (topRadius / radius);
                MeshFilter filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = globe;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();

                Material material = Own(new Material(shader));
                ApplyAtmosphereProfile(material, profile, kmPerUnit);
                material.SetTexture("_TransmittanceLut", transmittance);
                material.SetTexture("_MultiScatLut", multipleScatter);

                // The ratio between planets follows real inverse-square
                // irradiance. Exposure is adapted like a camera exposure, since
                // the map-side planet shaders are not dimmed by distance either.
                Color star = ParseColor(_save.star == null ? "#FFF2C4" : _save.star.colorHex,
                    new Color(1f, 0.95f, 0.7f));
                float flux = profile.SolarFlux;
                material.SetVector("_SunColor",
                    new Vector4(star.r * flux, star.g * flux, star.b * flux, 1f));
                material.SetFloat("_Exposure", profile.Exposure / flux);
                // Screen the airlight over bright clouds on the LDR camera.
                // The other atmosphere profiles retain their additive calibration.
                if (pv.data.id == "earth" && material.HasProperty("_SkyDstBlend"))
                    material.SetFloat("_SkyDstBlend", (float)BlendMode.OneMinusSrcColor);
                material.renderQueue = 3010;

                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                SetLayer(go);
                pv.atmosphere = go;
                pv.atmosphereMaterial = material;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("Atmosphere setup failed for " + pv.data.id + ": " + e.Message);
                if (go != null) Destroy(go);
            }
        }

        private void ApplyAtmosphereProfile(Material material, AtmosphereProfile profile, float kmPerUnit)
        {
            material.SetVector("_RayleighScatter", ToVector(profile.RayleighScatter));
            material.SetVector("_MieScatter", ToVector(profile.MieScatter));
            material.SetVector("_MieAbsorb", ToVector(profile.MieAbsorb));
            material.SetVector("_AbsorptionExtinction", ToVector(profile.AbsorptionExtinction));
            material.SetFloat("_AbsorptionCenterKm", profile.AbsorptionCenterKm);
            material.SetFloat("_AbsorptionHalfWidthKm", profile.AbsorptionHalfWidthKm);
            material.SetFloat("_GroundAlbedo", profile.GroundAlbedo);
            material.SetFloat("_MieG", profile.MieG);
            material.SetFloat("_ScaleHeightR", profile.RayleighScaleHeightKm);
            material.SetFloat("_ScaleHeightM", profile.MieScaleHeightKm);
            material.SetFloat("_PlanetRadiusKm", profile.RadiusKm);
            material.SetFloat("_AtmosphereRadiusKm", profile.RadiusKm + profile.TopAltitudeKm);
            material.SetFloat("_KmPerUnit", kmPerUnit);
            material.SetFloat("_MultiScatteringFactor", 1f);
        }

        // Bakes Hillaire 2020's two LUTs with GPU full-screen passes. The
        // LUTs are static for a planet, so they are created when the space
        // view is built and reused for the lifetime of that view.
        private bool TryBakeLuts(AtmosphereProfile profile, Shader lutShader,
            out RenderTexture transmittance, out RenderTexture multipleScatter)
        {
            transmittance = null;
            multipleScatter = null;
            RenderTexture previous = RenderTexture.active;
            Material material = null;
            bool success = false;
            try
            {
                RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(
                    RenderTextureFormat.ARGBHalf) ? RenderTextureFormat.ARGBHalf :
                    RenderTextureFormat.ARGB32;
                transmittance = CreateLutTexture("GalaxyTransmittance_" + profile.Id,
                    TransmittanceLutWidth, TransmittanceLutHeight, format);
                multipleScatter = CreateLutTexture("GalaxyMultiScatter_" + profile.Id,
                    MultiScatterLutSize, MultiScatterLutSize, format);
                material = new Material(lutShader);
                ApplyAtmosphereProfile(material, profile, profile.RadiusKm / 0.5f);

                Graphics.Blit(null, transmittance, material, 0);
                material.SetTexture("_TransmittanceLut", transmittance);
                Graphics.Blit(null, multipleScatter, material, 1);
                success = true;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("Atmosphere LUT bake failed for " + profile.Id + ": " + e.Message);
            }
            finally
            {
                RenderTexture.active = previous;
                if (material != null) Destroy(material);
                if (!success)
                {
                    if (transmittance != null) Destroy(transmittance);
                    if (multipleScatter != null) Destroy(multipleScatter);
                    transmittance = null;
                    multipleScatter = null;
                }
            }
            return success;
        }

        private static RenderTexture CreateLutTexture(string name, int width, int height,
            RenderTextureFormat format)
        {
            RenderTexture texture = new RenderTexture(width, height, 0, format,
                RenderTextureReadWrite.Linear);
            texture.name = name;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.useMipMap = false;
            texture.autoGenerateMips = false;
            texture.Create();
            return texture;
        }

        private static Vector4 ToVector(float[] rgb)
        {
            return new Vector4(rgb[0], rgb[1], rgb[2], 0f);
        }

        private void SetSunShaderGlobal()
        {
            if (_root == null) return;
            Shader.SetGlobalVector("_GalaxySunPosition",
                _root.transform.TransformPoint(Vector3.zero));
            Color star = _save != null && _save.star != null
                ? ParseColor(_save.star.colorHex, new Color(1f, 0.95f, 0.7f))
                : new Color(1f, 0.95f, 0.7f);
            Shader.SetGlobalColor("_GalaxyStarColor", star);
            Shader.SetGlobalFloat("_GalaxyTime", Time.time);
        }
    }
}
