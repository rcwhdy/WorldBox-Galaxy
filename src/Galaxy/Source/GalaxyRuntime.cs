using System;
using System.IO;
using UnityEngine;

namespace Galaxy
{
    public enum GalaxyMode
    {
        Map,
        CatchingUp,
        Space
    }

    public static class GalaxyRuntime
    {
        public static GalaxySave Save;
        public static string HomePath;
        public static string LoadedPlanetId;
        public static GalaxyMode Mode = GalaxyMode.Map;
        public static bool Disabled;
        public static bool NeedsRetry;

        private static float _nextClockSync;
        public static string PreviousPlanet;

        public static void OnWorldReady(bool create = false, bool preview = false)
        {
            try
            {
                if (PlanetSwitcher.Switching)
                {
                    return;
                }
                if (Disabled || !GalaxyCfg.Enabled)
                {
                    GalaxyLog.Info("world ready ignored (disabled or disabled by config)");
                    return;
                }
                if (MapBox.instance == null || MapBox.width <= 0)
                {
                    GalaxyLog.Warn("world ready before MapBox is valid; ignored");
                    return;
                }
                if (SmoothLoader.isLoading())
                {
                    NeedsRetry = true;
                    return;
                }

                Save = null;
                HomePath = LoadedPlanetId = PreviousPlanet = null;
                SpaceRuntime.Clear();
                PlanetSnapshot.Clear();
                string path = SaveManager.currentSavePath;
                if (SlotSnapshot.Restore(path)) return;
                if (!create && (string.IsNullOrEmpty(path) ||
                    (!File.Exists(Path.Combine(path, "galaxy.json")) && !File.Exists(Path.Combine(path, "galaxy.json.bak"))))) return;
                if (Config.ZONE_AMOUNT_X < 2 || Config.ZONE_AMOUNT_X > 9 || Config.ZONE_AMOUNT_Y < 2 || Config.ZONE_AMOUNT_Y > 9) return;
                if (string.IsNullOrEmpty(path) && preview)
                {
                    // No synchronous WorldBox save in the first wheel frame.
                    Save = SolarSystemPreset.Create(MapBox.current_world_seed_id, Config.ZONE_AMOUNT_X, Config.ZONE_AMOUNT_Y);
                    LoadedPlanetId = Save.homePlanetId;
                    SyncClock();
                    SpaceRuntime.Load(Save, null);
                    return;
                }
                if (string.IsNullOrEmpty(path))
                {
                    GalaxyLog.Info("world ready without a save path; allocating an empty slot");
                    if (!EnsureSavePath())
                    {
                        GalaxyLog.Warn("no free save slot; galaxy persistence is skipped for this world");
                        return;
                    }
                    path = SaveManager.currentSavePath;
                }

                HomePath = path;
                LoadOrCreate();
            }
            catch (Exception e)
            {
                Save = null;
                GalaxyLog.Error("OnWorldReady failed: " + e);
            }
        }

        private static void LoadOrCreate()
        {
            string jsonPath = Path.Combine(HomePath, "galaxy.json");
            GalaxySave loaded = GalaxyJson.Load(jsonPath);
            if (loaded != null)
            {
                Save = loaded;
                if(Save.slotPlanetId==Save.homePlanetId)
                    SolarSystemPreset.ApplyHomeMapSize(Save, Config.ZONE_AMOUNT_X, Config.ZONE_AMOUNT_Y);
                GalaxyLog.Info("loaded galaxy.json: " + jsonPath);
            }
            else
            {
                if (File.Exists(jsonPath) || File.Exists(jsonPath + ".bak") || Directory.Exists(Path.Combine(HomePath,"galaxy","planets")))
                    throw new InvalidDataException("Galaxy metadata damaged. Existing files preserved.");
                long seed = MapBox.current_world_seed_id;
                if (seed == 0) seed = DateTime.UtcNow.Ticks & 0x7fffffff;
                Save = SolarSystemPreset.Create(seed, Config.ZONE_AMOUNT_X, Config.ZONE_AMOUNT_Y);
                SyncClock();
                Save.galaxyClock = MapBox.instance.map_stats.world_time;
                SaveGalaxy();
                GalaxyLog.Info("created new solar system: seed=" + seed + " homeZones=" + Config.ZONE_AMOUNT_X);
            }

            LoadedPlanetId = Save.slotPlanetId;
            PreviousPlanet = Save.currentPlanetId;
            RememberHome();
            SpaceRuntime.Load(Save, HomePath);
            if (loaded != null && Save.galaxyClock > MapBox.instance.map_stats.world_time + 0.5)
                PlanetSwitcher.ResumeHome();
            LogSummary();
        }

        public static void CommitPreview()
        {
            if (Save == null || !string.IsNullOrEmpty(HomePath)) return;
            if (!string.IsNullOrEmpty(SaveManager.currentSavePath))
            {
                string path = SaveManager.currentSavePath;
                if (File.Exists(Path.Combine(path, "galaxy.json")) || File.Exists(Path.Combine(path, "galaxy.json.bak"))
                    || Directory.Exists(Path.Combine(path, "galaxy", "planets")))
                    throw new IOException("This slot already belongs to a galaxy.");
            }
            else if (!EnsureSavePath(false)) throw new IOException("No available planet folder.");
            HomePath = SaveManager.currentSavePath;
            SpaceRuntime.AttachHome(HomePath);
        }

        public static void RememberHome()
        {
            if (string.IsNullOrEmpty(HomePath)) return;
            try
            {
                string root = Path.Combine(Application.persistentDataPath, "galaxy_saves");
                Directory.CreateDirectory(root);
                File.WriteAllText(Path.Combine(root, "last_galaxy.txt"), HomePath);
            }
            catch (IOException e) { GalaxyLog.Warn(e.Message); }
        }

        private static bool EnsureSavePath(bool writeMap = true)
        {
            try
            {
                for (int slot = 1; slot <= 30; slot++)
                {
                    if (SaveManager.slotExists(slot)) continue;
                    SaveManager.setCurrentSlot(slot);
                    if (writeMap) PlanetSwitcher.SaveChecked(SaveManager.currentSavePath);
                    GalaxyLog.Info("allocated save slot " + slot + " -> " + SaveManager.currentSavePath);
                    return true;
                }

                string root = Path.Combine(Application.persistentDataPath, "galaxy_saves");
                string dir = Path.Combine(root, "world_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fffffff"));
                Directory.CreateDirectory(dir);
                SaveManager.setCurrentPath(dir);
                if (writeMap) PlanetSwitcher.SaveChecked(SaveManager.currentSavePath);
                GalaxyLog.Warn("all vanilla save slots are full; using dedicated galaxy save " + dir);
                return true;
            }
            catch (Exception e)
            {
                SaveManager.currentSavePath = string.Empty;
                GalaxyLog.Error("EnsureSavePath failed: " + e);
            }
            return false;
        }

        public static bool TryResumeLastGalaxy()
        {
            string before = SaveManager.currentSavePath;
            try
            {
                string root = Path.Combine(Application.persistentDataPath, "galaxy_saves");
                string pointer = Path.Combine(root, "last_galaxy.txt");
                if (!File.Exists(pointer)) return false;
                string path = File.ReadAllText(pointer).Trim();
                if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return false;
                if (!File.Exists(Path.Combine(path, "map.wbox")) && !File.Exists(Path.Combine(path,"map.wbax"))) return false;
                if (GalaxyJson.Load(Path.Combine(path, "galaxy.json")) == null) return false;
                GalaxyLog.Info("resuming last galaxy: " + path);
                PlanetSwitcher.LoadChecked(path);
                return true;
            }
            catch (Exception e)
            {
                SaveManager.currentSavePath = before;
                GalaxyLog.Warn("resume last galaxy failed: " + e.Message);
                return false;
            }
        }

        public static void Update()
        {
            if (Disabled || Save == null || SmoothLoader.isLoading()) return;
            if (PlanetSwitcher.Switching) return;
            if (Time.realtimeSinceStartup < _nextClockSync) return;
            _nextClockSync = Time.realtimeSinceStartup + 1f;
            SyncClock();
        }

        public static void SyncClock()
        {
            if (Save == null || MapBox.instance == null || MapBox.instance.map_stats == null) return;
            double worldTime = MapBox.instance.map_stats.world_time;
            Save.galaxyClock = Math.Max(Save.galaxyClock, worldTime);
            PlanetData loaded = GetPlanet(LoadedPlanetId);
            if (loaded != null) loaded.lastWorldTime = worldTime;
        }

        public static void SaveGalaxy()
        {
            if (Save == null || string.IsNullOrEmpty(HomePath)) return;
            if (!PlanetSwitcher.Switching) SyncClock();
            GalaxyJson.Save(Path.Combine(HomePath, "galaxy.json"), Save);
            SpaceRuntime.SaveIfDirty(true);
        }

        public static void SaveGalaxyRaw()
        {
            if (Save == null || string.IsNullOrEmpty(HomePath)) return;
            GalaxyJson.Save(Path.Combine(HomePath, "galaxy.json"), Save);
            SpaceRuntime.SaveIfDirty(true);
        }

        public static PlanetData GetPlanet(string id)
        {
            if (Save == null || Save.planets == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Save.planets.Count; i++)
            {
                PlanetData p = Save.planets[i];
                if (p != null && p.id == id) return p;
            }
            return null;
        }

        public static PlanetData HomePlanet
        {
            get { return Save == null ? null : GetPlanet(Save.homePlanetId); }
        }

        public static PlanetData LoadedPlanet
        {
            get { return GetPlanet(LoadedPlanetId); }
        }

        public static string GetPlanetFolder(PlanetData planet)
        {
            if (planet == null || string.IsNullOrEmpty(HomePath)) return null;
            return PlanetFolder(HomePath,Save,planet);
        }

        internal static string PlanetFolder(string root,GalaxySave save,PlanetData planet)
        {
            if (planet.id == save.slotPlanetId) return root;
            string parent=Path.Combine(root,"galaxy","planets");
            if(!string.IsNullOrEmpty(save.planetStorage)) parent=Path.Combine(parent,save.planetStorage);
            string folder = Path.Combine(parent,planet.id);
            // Keep pre-atmosphere terrain maps intact, including units and buildings.
            return PlanetRelief.CloudWorld(planet) ? Path.Combine(folder, "clouds-v2") : folder;
        }

        public static void LogSummary()
        {
            if (Save == null) return;
            GalaxyLog.Info("galaxy summary: name=" + Save.name
                    + " planets=" + (Save.planets == null ? 0 : Save.planets.Count)
                    + " home=" + Save.homePlanetId
                    + " clock=" + Save.galaxyClock
                    + " homePath=" + HomePath);
            for (int i = 0; i < Save.planets.Count; i++)
            {
                PlanetData p = Save.planets[i];
                GalaxyLog.Info("  planet " + p.id + " " + p.name + " type=" + p.type
                        + " zones=" + p.mapSizeZones + " orbit=" + p.orbitRadius
                        + " visited=" + p.visited);
            }
        }

    }
}
