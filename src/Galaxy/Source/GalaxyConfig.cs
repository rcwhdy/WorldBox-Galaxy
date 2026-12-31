using System;
using System.Collections.Generic;
using NeoModLoader.api;

namespace Galaxy
{
    public static class GalaxyCfg
    {
        public const string GroupGeneral = "galaxy_general";
        public const string GroupView = "galaxy_view";
        public const string GroupTime = "galaxy_time";
        public const string GroupCompat = "galaxy_compat";
        public const string GroupSpace = "galaxy_space";

        public static bool Enabled
        {
            get { return GetBool(GroupGeneral, "enabled", true); }
        }

        public static bool AutoEnterSystem
        {
            get { return GetBool(GroupGeneral, "auto_enter_system", true); }
        }

        public static int WorldHeight
        {
            get { return Clamp(GetInt(GroupGeneral, "new_world_height", 0), 0, 9); }
        }

        public static int EarthDefaultZones
        {
            get { return Clamp(GetInt(GroupGeneral, "earth_default_zones", 8), 0, 9); }
        }

        public static bool English
        {
            get { return GetBool(GroupGeneral, "english_ui", false); }
        }

        public static bool PauseInSpace
        {
            get { return GetBool(GroupGeneral, "pause_in_space", false); }
        }

        public static int SurfaceTextureSize
        {
            get { return Clamp(GetInt(GroupView, "surface_texture_size", 512), 256, 1024); }
        }

        public static bool ShowOrbitLines
        {
            get { return GetBool(GroupView, "show_orbit_lines", true); }
        }

        public static bool ShowLabels
        {
            get { return GetBool(GroupView, "show_labels", true); }
        }

        public static bool AtmosphereEnabled
        {
            get { return GetBool(GroupView, "atmosphere_enabled", true); }
        }

        public static bool VolumetricClouds
        {
            get { return GetBool(GroupView, "volumetric_clouds", true); }
        }

        public static int MaxCatchupGameYears
        {
            get { return Clamp(GetInt(GroupTime, "max_catchup_game_years", 20), 1, 100); }
        }

        public static int MaxCatchupRealSeconds
        {
            get { return Clamp(GetInt(GroupTime, "max_catchup_real_seconds", 20), 3, 60); }
        }

        public static bool DebugLog
        {
            get { return GetBool(GroupCompat, "debug_log", false); }
        }

        public static bool SpaceEnabled
        {
            get { return GetBool(GroupSpace, "space_enabled", true); }
        }

        public static double SpaceResearchMultiplier
        {
            get { return Clamp(GetInt(GroupSpace, "space_research_percent", 100), 0, 500) / 100.0; }
        }

        public static double SpaceFailureMultiplier
        {
            get { return Clamp(GetInt(GroupSpace, "space_launch_failure_percent", 100), 0, 300) / 100.0; }
        }

        public static double SpaceGasMultiplier
        {
            get { return Clamp(GetInt(GroupSpace, "space_gas_percent", 100), 0, 500) / 100.0; }
        }

        public static int SpaceCrewCount
        {
            get { return Clamp(GetInt(GroupSpace, "space_crew_count", 3), 2, 5); }
        }

        public static int SpaceObjectLimit
        {
            get { return Clamp(GetInt(GroupSpace, "space_object_limit", 96), 16, 256); }
        }

        public static int SpaceEventLogLimit
        {
            get { return Clamp(GetInt(GroupSpace, "space_event_log_limit", 100), 20, 500); }
        }

        public static bool SpaceNotifications
        {
            get { return GetBool(GroupSpace, "space_notifications", true); }
        }

        public static bool SpaceDebugLog
        {
            get { return GetBool(GroupSpace, "space_debug_log", false); }
        }

        private static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static ModConfig GetConfig()
        {
            GalaxyMod mod = GalaxyMod.Instance;
            if (mod == null) return null;
            return mod.GetConfig();
        }

        private static ModConfigItem Item(string group, string id)
        {
            ModConfig config = GetConfig();
            if (config == null) return null;
            try
            {
                Dictionary<string, ModConfigItem> items = config[group];
                if (items == null) return null;
                ModConfigItem item;
                if (items.TryGetValue(id, out item)) return item;
            }
            catch (Exception)
            {
            }
            return null;
        }

        private static bool GetBool(string group, string id, bool fallback)
        {
            ModConfigItem item = Item(group, id);
            return item == null ? fallback : item.BoolVal;
        }

        private static int GetInt(string group, string id, int fallback)
        {
            ModConfigItem item = Item(group, id);
            return item == null ? fallback : item.IntVal;
        }
    }
}
