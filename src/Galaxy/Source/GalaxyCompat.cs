using System;
using System.Reflection;
using NeoModLoader;
using NeoModLoader.api;
using NeoModLoader.services;

namespace Galaxy
{
    public static class GalaxyCompat
    {
        public static bool BigWorldsPresent;
        public static bool WorldfallPresent;

        public static void Detect()
        {
            BigWorldsPresent = false;
            WorldfallPresent = false;

            try
            {
                for (int i = 0; i < WorldBoxMod.LoadedMods.Count; i++)
                {
                    IMod mod = WorldBoxMod.LoadedMods[i];
                    if (mod == null) continue;
                    ModDeclare decl = mod.GetDeclaration();
                    if (decl == null) continue;
                    string text = ((decl.Name ?? string.Empty) + " " + (decl.UID ?? string.Empty)).ToLowerInvariant();
                    if (text.Contains("bigworld") || text.Contains("big worlds")) BigWorldsPresent = true;
                    if (text.Contains("worldfall")) WorldfallPresent = true;
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("mod scan failed: " + e.Message);
            }

            try
            {
                if (ModCompileLoadService.IsModLoaded("local.bigworlds")) BigWorldsPresent = true;
            }
            catch (Exception)
            {
            }

            GalaxyLog.Info("compat: BigWorlds=" + BigWorldsPresent + " Worldfall=" + WorldfallPresent);
        }

        private static Type _worldfallType;
        public static bool WorldfallActive()
        {
            if (!WorldfallPresent) return false;
            try
            {
                Type type = _worldfallType ?? (_worldfallType = FindType("FirstPerson.WorldBoxMod"));
                if (type == null) return false;
                PropertyInfo instanceProp = type.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                if (instanceProp == null) return false;
                object instance = instanceProp.GetValue(null);
                if (instance == null) return false;

                PropertyInfo firstPerson = type.GetProperty("IsFirstPerson", BindingFlags.Public | BindingFlags.Instance);
                if (firstPerson != null && firstPerson.PropertyType == typeof(bool))
                {
                    if ((bool)firstPerson.GetValue(instance)) return true;
                }

                PropertyInfo godShown = type.GetProperty("GodShown",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (godShown != null && godShown.PropertyType == typeof(bool))
                {
                    if ((bool)godShown.GetValue(instance)) return true;
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("Worldfall state check failed: " + e.Message);
            }
            return false;
        }

        private static Type FindType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type type = assemblies[i].GetType(fullName, false);
                    if (type != null) return type;
                }
                catch (Exception)
                {
                }
            }
            return null;
        }
    }
}
