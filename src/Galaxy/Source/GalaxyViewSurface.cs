using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Galaxy
{
    public partial class GalaxyView
    {
        private Texture3D _cloudNoiseTexture;
        private Texture2D _moonTexture;
        private Texture2D _moonNormalMap;
        private Material _moonMaterial;

        private Material CreatePlanetSurfaceMaterial(PlanetData planet, Texture2D surface)
        {
            if (planet == null || surface == null) return null;
            Shader shader = AtmosphereShader.LoadSurface();
            if (shader == null) return null;

            try
            {
                Material material = Own(new Material(shader));
                material.SetTexture("_MainTex", surface);
                if (_flatNormal == null) _flatNormal = Own(CreateFlatNormalMap(2, 2));
                material.SetTexture("_NormalMap", _flatNormal);
                if(planet.id!=_preparedPlanet)QueueSurface(planet, surface, material);
                PlanetSurfaceStyle.Style style = PlanetSurfaceStyle.For(planet.id);
                material.SetFloat("_NormalStrength", style.NormalStrength);
                material.SetFloat("_SunIntensity", style.SunIntensity);
                material.SetFloat("_Ambient", style.Ambient);
                material.SetColor("_AmbientColor", new Color(0.35f, 0.45f, 0.65f, 1f));
                material.SetFloat("_WaterSpecular", style.WaterSpecular);
                material.SetFloat("_LandSpecular", style.LandSpecular);
                material.SetFloat("_SpecPower", style.SpecPower);
                material.SetColor("_WaterTint", new Color(0.15f, 0.35f, 0.65f, 1f));
                material.SetFloat("_DetailScale", style.DetailScale);
                material.SetFloat("_DetailStrength", style.DetailStrength);
                material.SetFloat("_DetailSeed", SeedHash(planet.id) % 1000);
                material.SetFloat("_WaveStrength", planet.id == "earth" ? 0.012f : 0f);
                material.SetFloat("_WaveScale", 55f);
                material.renderQueue = 2000;
                if (GalaxyCfg.DebugLog)
                    GalaxyLog.Info("surface relief " + planet.id + " " + surface.width + "x" +
                        surface.height);
                return material;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("surface material " + planet.id + ": " + e.Message);

                return null;
            }
        }

        private static int SeedHash(string text)
        {
            unchecked
            {
                int hash = 17;
                if (text != null) foreach (char c in text) hash = hash * 31 + c;
                return hash & 0x7fffffff;
            }
        }

        private Material GetMoonMaterial()
        {
            if (_moonMaterial != null) return _moonMaterial;
            Shader shader = AtmosphereShader.LoadSurface();
            if (shader == null)
            {
                Material fallback = Own(new Material(Shader.Find("Sprites/Default")));
                fallback.color = new Color(0.62f, 0.62f, 0.65f, 1f);
                return _moonMaterial = fallback;
            }
            _moonNormalMap = Own(CreateFlatNormalMap(128, 64));
            Material material = Own(new Material(shader));
            if(_moonTexture!=null)material.SetTexture("_MainTex",_moonTexture);
            else{
                material.SetTexture("_MainTex",Texture2D.grayTexture);
                _pending.AddFirst(()=>{
                    var pixels=MoonPixels(256,128);
                    return ()=>{
                        _moonTexture=new Texture2D(256,128,TextureFormat.RGBA32,true);
                        GlobeMesh.Wrap(_moonTexture);
                        _moonTexture.filterMode=FilterMode.Trilinear;
                        _moonTexture.SetPixels32(pixels);
                        _moonTexture.Apply(true,true);
                        material.SetTexture("_MainTex",_moonTexture);
                    };
                });
            }
            material.SetTexture("_NormalMap", _moonNormalMap);
            material.SetFloat("_NormalStrength", 0.6f);
            material.SetFloat("_SunIntensity", 1.25f);
            material.SetFloat("_Ambient", 0.16f);
            material.SetColor("_AmbientColor", new Color(0.35f, 0.45f, 0.65f, 1f));
            material.SetFloat("_WaterSpecular", 0f);
            material.SetFloat("_LandSpecular", 0.02f);
            material.SetFloat("_SpecPower", 30f);
            material.SetFloat("_DetailScale", 90f);
            material.SetFloat("_DetailStrength", 0.08f);
            material.SetFloat("_DetailSeed", 17f);
            material.renderQueue = 2000;
            return _moonMaterial = material;
        }

        private static Color32[] MoonPixels(int width, int height)
        {
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                float lat = (v - 0.5f) * Mathf.PI;
                float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float lon = (u - 0.5f) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(cl * Mathf.Sin(lon), sl, -cl * Mathf.Cos(lon));
                    float broad = PlanetClouds.Fbm3(dir * 3.6f, 4211, 5);
                    float craters = PlanetClouds.Fbm3(dir * 17f + new Vector3(4f, 2f, 9f), 977, 3);
                    float maria = Mathf.SmoothStep(0.42f, 0.62f, broad);
                    float gray = 0.46f + (broad - 0.5f) * 0.30f + (craters - 0.5f) * 0.20f;
                    gray = Mathf.Lerp(gray, gray * 0.68f, maria);
                    byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(gray * 255f), 0, 255);
                    pixels[y * width + x] = new Color32(c, c, (byte)Mathf.Min(255, c + 4), 255);
                }
            }
            return pixels;
        }

        private static Texture2D CreateFlatNormalMap(int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            GlobeMesh.Wrap(texture);
            texture.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(128, 128, 255, 0);
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }

        private void AddClouds(PlanetView pv, Mesh globe)
        {
            if (!GalaxyCfg.AtmosphereEnabled || !GalaxyCfg.VolumetricClouds) return;
            PlanetData planet = pv.data;
            AtmosphereProfile profile = AtmosphereTable.Find(planet.id);
            if (profile == null || profile.RadiusKm <= 0f || planet.visualRadius <= 0f) return;
            PlanetCloudStyle style = PlanetClouds.StyleFor(planet.id);
            if (!style.Enabled) return;
            Shader shader = AtmosphereShader.LoadClouds();
            if (shader == null || pv.transmittanceLut == null) return;

            try
            {
                Material material = Own(new Material(shader));
                ApplyAtmosphereProfile(material, profile, profile.RadiusKm / planet.visualRadius);
                material.SetTexture("_TransmittanceLut", pv.transmittanceLut);

                material.SetFloat("_CloudBaseKm", style.BaseKm);
                material.SetFloat("_CloudTopKm", style.TopKm);
                material.SetFloat("_CloudDensity", style.Density);
                material.SetFloat("_CloudNoiseScale", style.NoiseScale);
                material.SetFloat("_CloudAmbient", style.Ambient);
                material.SetFloat("_CloudSunGain", style.SunGain);
                material.SetFloat("_CloudPhaseG", style.PhaseG);
                material.SetColor("_CloudColor", style.Tint);
                material.SetColor("_CloudAmbientTint", style.AmbientTint);
                material.renderQueue = 3000;

                GameObject go = new GameObject("Clouds_" + planet.id);
                go.transform.SetParent(pv.go.transform, false);
                go.transform.localRotation = Quaternion.identity;
                // Parent scale is the planet diameter; the child is a unit
                // sphere scaled to the cloud-top radius ratio.
                go.transform.localScale = Vector3.one *
                    ((profile.RadiusKm + style.TopKm) / profile.RadiusKm);
                MeshFilter filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = globe;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                SetLayer(go);
                renderer.enabled = false;
                material.SetFloat("_EarthWeather", planet.id == "earth" ? 1 : 0);
                QueueClouds(planet, style, material, renderer, pv.surfaceMaterial);
                pv.clouds = go;
                pv.cloudMaterial = material;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("cloud setup " + planet.id + ": " + e.Message);
            }
        }
    }
}
