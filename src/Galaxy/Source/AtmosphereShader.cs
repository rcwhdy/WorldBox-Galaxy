using System;
using System.IO;
using NeoModLoader.api;
using NeoModLoader.utils;
using UnityEngine;

namespace Galaxy
{
    // Loads the compiled shaders from the mod's AssetBundles folder. The bundle
    // is built by tools/build_shader.ps1 with the Unity editor; the running
    // game never compiles ShaderLab source.
    //
    // GalaxyAtmosphere: screen-space single scattering + LUT-sampled multiple
    //                    scattering (Hillaire 2020, Equations 1-11).
    // GalaxyAtmosphereLut: bakes transmittance and multiple-scattering LUTs.
    internal static class AtmosphereShader
    {
        private static Shader _shader;
        private static Shader _lutShader;
        private static Shader _surfaceShader;
        private static Shader _cloudShader;
        private static Shader _sunShader;
        internal static Shader LoadSun()
        {
            EnsureLoaded();
            return _sunShader;
        }

        private static Shader _skyShader;
        private static Cubemap _nebula;
        internal static bool Sky(out Shader shader, out Cubemap cube)
        {
            EnsureLoaded();
            shader = _skyShader;
            cube = _nebula;
            return shader != null && cube != null;
        }

        private static bool _attempted;
        internal static bool Available { get { return _shader != null; } }
        internal static bool LutAvailable { get { return _lutShader != null; } }
        internal static bool SurfaceAvailable { get { return _surfaceShader != null; } }
        internal static bool CloudsAvailable { get { return _cloudShader != null; } }

        internal static Shader Load()
        {
            EnsureLoaded();
            return _shader;
        }

        internal static Shader LoadLut()
        {
            EnsureLoaded();
            return _lutShader;
        }

        internal static Shader LoadSurface()
        {
            EnsureLoaded();
            return _surfaceShader;
        }

        internal static Shader LoadClouds()
        {
            EnsureLoaded();
            return _cloudShader;
        }

        private static void EnsureLoaded()
        {
            if (_attempted) return;
            _attempted = true;
            try
            {
                GalaxyMod mod = GalaxyMod.Instance;
                ModDeclare declaration = mod == null ? null : mod.GetDeclaration();
                if (declaration == null || string.IsNullOrEmpty(declaration.FolderPath))
                {
                    GalaxyLog.Warn("Atmosphere shader: mod folder unavailable");
                    return;
                }
                string path = Path.Combine(declaration.FolderPath,
                    "AssetBundles", "galaxy_atmosphere.bundle");
                if (!File.Exists(path))
                {
                    GalaxyLog.Warn("Atmosphere shader bundle missing: " + path);
                    return;
                }
                WrappedAssetBundle bundle = AssetBundleUtils.LoadFromFile(path);
                if (bundle == null)
                {
                    GalaxyLog.Warn("Atmosphere shader bundle failed to load: " + path);
                    return;
                }
                _shader = LoadSupported(bundle, "GalaxyAtmosphere");
                _lutShader = LoadSupported(bundle, "GalaxyAtmosphereLut");
                _surfaceShader = LoadSupported(bundle, "GalaxyPlanetSurface");
                _cloudShader = LoadSupported(bundle, "GalaxyClouds");
                _sunShader = LoadSupported(bundle, "GalaxySun");
                try
                {
                    _skyShader = LoadSupported(bundle, "GalaxySkybox");
                    _nebula = bundle.GetObject<Cubemap>("GalaxyNebula");
                }
                catch (Exception ex) { GalaxyLog.Warn("Skybox unavailable: " + ex.Message); }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("Atmosphere shader unavailable: " + e.Message);
                _shader = null;
                _lutShader = null;
                _surfaceShader = null;
                _cloudShader = null;
            }
        }

        private static Shader LoadSupported(WrappedAssetBundle bundle, string assetName)
        {
            Shader shader = bundle.GetObject<Shader>(assetName);
            if (shader == null)
            {
                GalaxyLog.Warn("Atmosphere shader asset not found in bundle: " + assetName);
                return null;
            }
            if (!shader.isSupported)
            {
                GalaxyLog.Warn("Atmosphere shader is not supported by this GPU: " + assetName);
                return null;
            }
            GalaxyLog.Info("Atmosphere shader loaded: " + shader.name);
            return shader;
        }
    }
}
