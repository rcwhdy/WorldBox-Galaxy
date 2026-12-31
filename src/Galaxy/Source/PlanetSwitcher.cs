using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// M4: save the current planet, load/generate the target planet, and catch
    /// its world_time up to the galaxy clock.
    /// </summary>
    public static class PlanetSwitcher
    {
        public static bool Switching;
        private static PlanetData _target;
        private static bool _targetIsNew;
        internal static PlanetData NewPlanet
        {
            get
            {
                return Switching && _targetIsNew && !_startedCatchup && _target != null &&
                    (!_target.visited || IsLegacyGiant(_target)) && _target.id != "earth" ? _target : null;
            }
        }
        private static bool IsLegacyGiant(PlanetData p)
        {
            return PlanetRelief.CloudWorld(p) && p.terrainVersion < 2;
        }

        internal static PlanetData EnvironmentPlanet
        {
            get { return Switching ? (_startedCatchup ? _target : null) : GalaxyRuntime.LoadedPlanet; }
        }
        private static string _savedCustomMapSize;
        private static bool _startedCatchup;
        private static double _targetClock;

        private static string _template;
        private static float _deadline;
        private static double _lastCatchupSimulated;

        public static void LoadChecked(string folder, PlanetData target = null)
        {
            SavedMap map = SaveManager.getMapFromPath(folder);
            if (map == null || map.mapStats == null || map.width < 2 || map.height < 2 ||
                map.width > 9 || map.height > 9) throw new InvalidDataException("Unsupported or damaged map");
            map.check();
            if (target != null)
            {
                target.mapSizeZones = map.width;
                target.mapHeightZones = map.height;
            }
            SaveManager.setCurrentPath(folder);
            SmoothLoader.prepare();
            World.world.save_manager.loadData(map, SaveManager.currentSavePath);
        }

        public static void SaveChecked(string folder)
        {
            string path = Path.Combine(folder, "map.wbox");
            DateTime before = File.GetLastWriteTimeUtc(path);
            SaveManager.setCurrentPath(folder);
            World.world.save_manager.saveToCurrentPath();
            if (!File.Exists(path) || new FileInfo(path).Length == 0 || File.GetLastWriteTimeUtc(path) == before)
                throw new IOException("Map save not confirmed: " + path);
        }

        public static void ResumeHome()
        {
            _lastCatchupSimulated = 0;
            _target = GalaxyRuntime.LoadedPlanet ?? GalaxyRuntime.HomePlanet;
            _targetClock = GalaxyRuntime.Save.galaxyClock;
            _targetIsNew = false;
            _startedCatchup = Switching = true;
            GalaxyRuntime.Mode = GalaxyMode.CatchingUp;
            TransitionFx.Ensure().SetBlack();
            GalaxyMod.Instance.StartCoroutine(FinishSwitch());
        }

        public static void CheckTimeout()
        {
            if (!Switching || _startedCatchup || Time.realtimeSinceStartup < _deadline) return;
            GalaxyRuntime.Save = null;
            SaveManager.currentSavePath = string.Empty;
            FinishSwitchCleanup();
            GalaxyMod.Tip("切换超时，请重新读档 / Switch timed out. Reload your save.");
        }

        public static void Enter(PlanetData target)
        {
            if (GalaxyView.InFlight || TransitionFx.Busy || GalaxyRuntime.Disabled || GalaxyCompat.WorldfallActive()) return;
            if (target == null || GalaxyRuntime.Save == null)
            {
                GalaxyLog.Warn("EnterPlanet: no target/save");
                return;
            }
            if (Switching)
            {
                GalaxyLog.Warn("EnterPlanet: already switching");
                return;
            }
            if (SmoothLoader.isLoading())
            {
                GalaxyLog.Warn("EnterPlanet: SmoothLoader busy");
                return;
            }
            PlanetData current = GalaxyRuntime.LoadedPlanet;
            if (current != null && current.id == target.id)
            {
                GalaxyView.Instance.ReturnToMap();
                return;
            }

            if (current == null) return;
            TransitionFx.Ensure().FadeOut(0.18f, () => Begin(current, target));
        }

        private static void Begin(PlanetData current, PlanetData target)
        {
            string before = SaveManager.currentSavePath;
            try
            {
                _deadline = Time.realtimeSinceStartup + 90f;
                _template = Config.current_map_template;
                _savedCustomMapSize = Config.customMapSize;
                GalaxyRuntime.SyncClock();
                _targetClock = GalaxyRuntime.Save.galaxyClock;
                Switching = true;
                _target = target;
                _targetIsNew = false;
                _startedCatchup = false;
                _lastCatchupSimulated = 0;

                // Save the current planet before changing paths.
                SpaceRuntime.OnPlanetWillUnload();
                GalaxyRuntime.CommitPreview();
                SaveChecked(GalaxyRuntime.GetPlanetFolder(current));
                PlanetSnapshot.Capture(current);
                GalaxyRuntime.SaveGalaxyRaw();
                GalaxyRuntime.RememberHome();

                if (PlanetRelief.CloudWorld(target)) PlanetAtmosphere.EnsureTile();
                string targetFolder = GalaxyRuntime.GetPlanetFolder(target);
                if (string.IsNullOrEmpty(targetFolder))
                {
                    throw new Exception("target folder is empty");
                }
                Directory.CreateDirectory(targetFolder);


                string mapPath = Path.Combine(targetFolder, "map.wbox");
                if (File.Exists(mapPath) || File.Exists(Path.Combine(targetFolder,"map.wbax")))
                {
                    GalaxyLog.Info("loading planet " + target.id + " from " + targetFolder);
                    LoadChecked(targetFolder, target);
                }
                else
                {
                    if (target.visited && !IsLegacyGiant(target)) throw new InvalidDataException("Missing map for " + target.id);
                    SaveManager.setCurrentPath(targetFolder);
                    _targetIsNew = true;
                    if (target.visited && IsLegacyGiant(target)) SolarSystemPreset.SetDimensions(target);
                    Config.customMapSize = SolarSystemPreset.ZonesToId(target.mapSizeZones);
                    Config.current_map_template = "continent";
                    GalaxyLog.Info("generating planet " + target.id + " zones=" + target.mapSizeZones + "x" + target.mapHeightZones
                            + " id=" + Config.customMapSize);
                    MapBox.instance.generateNewMap();
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Error("EnterPlanet failed: " + e);
                SaveManager.currentSavePath = before;
                Switching = false;
                _target = null;
                RestoreMapSize();
                TransitionFx.Ensure().FadeIn(0.25f);
                GalaxyMod.Tip("切换失败，请检查存档 / Switch failed. Check save files.");
            }
        }

        /// <summary>Called from the MapBox.finishingUpLoading postfix.</summary>
        public static void OnWorldReady()
        {
            if (!Switching || _target == null)
            {
                GalaxyRuntime.OnWorldReady();
                return;
            }
            if (_startedCatchup)
            {
                return;
            }
            _startedCatchup = true;
            GalaxyLog.Info("planet world ready: " + _target.id + " new=" + _targetIsNew);
            if (GalaxyMod.Instance != null)
            {
                GalaxyMod.Instance.StartCoroutine(FinishSwitch());
            }
        }

        private static IEnumerator FinishSwitch()
        {
            yield return null;
            float deadline = Time.realtimeSinceStartup + 90;
            while (SmoothLoader.isLoading())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    _startedCatchup = false;
                    _deadline = 0;
                    CheckTimeout();
                    yield break;
                }
                yield return null;
            }

            PlanetData target = _target;
            if (target == null || MapBox.instance == null || MapBox.instance.map_stats == null)
            {
                GalaxyRuntime.Save = null;
                GalaxyLog.Error("FinishSwitch: target or map_stats missing");
                FinishSwitchCleanup();
                yield break;
            }
            try
            {
                if (_targetIsNew)
                {
                    // A newly generated planet starts at the current galaxy date.
                    MapBox.instance.map_stats.world_time = _targetClock;
                    MapBox.instance.map_stats.world_age_started_at = _targetClock;
                    MapBox.instance.map_stats.same_world_age_started_at = _targetClock;
                    MapBox.instance.map_stats.current_age_progress = 0f;
                }
                else if (_targetClock - MapBox.instance.map_stats.world_time > 0.5)
                {
                    GalaxyRuntime.Mode = GalaxyMode.CatchingUp;
                    IEnumerator steps = CatchUp(_targetClock, MapBox.instance.map_stats.world_time);
                    while (true)
                    {
                        bool more;
                        try { more = steps.MoveNext(); }
                        catch (Exception e)
                        {
                            GalaxyLog.Error("Catch-up aborted: " + e);
                            GalaxyMod.Tip("追算中止 / Catch-up interrupted");
                            break;
                        }
                        if (!more) break;
                        yield return steps.Current;
                    }
                }
                if (PlanetRelief.CloudWorld(target)) target.terrainVersion = 2;
                target.visited = true;
                GalaxyRuntime.LoadedPlanetId = target.id;
                GalaxyRuntime.Save.currentPlanetId = target.id;
                GalaxyRuntime.SyncClock();
                SpaceRuntime.OnPlanetLoaded(target.id, _lastCatchupSimulated);
                try
                {
                    SaveChecked(GalaxyRuntime.GetPlanetFolder(target));
                    GalaxyRuntime.SaveGalaxyRaw();
                }
                catch (Exception e)
                {
                    GalaxyLog.Error("Destination save failed: " + e);
                    GalaxyMod.Tip("保存失败，请手动保存 / Save failed. Save manually.");
                }
            }
            finally
            {
                FinishSwitchCleanup();
            }
        }

        private static void FinishSwitchCleanup()
        {
            RestoreMapSize();
            Switching = false;
            _target = null;
            if (GalaxyView.Instance != null && GalaxyView.Active)
            {
                GalaxyView.Instance.Hide();
            }
            GalaxyRuntime.Mode = GalaxyMode.Map;
            TransitionFx.Ensure().FadeIn(0.25f);
            GalaxyLog.Info("planet switch finished: " + GalaxyRuntime.LoadedPlanetId);
        }

        private static IEnumerator CatchUp(double targetClock, double current)
        {
            WorldTimeScaleAsset oldScale = Config.time_scale_asset;
            bool oldPaused = Config.paused;
            bool oldAutosaves = Config.autosaves;
            double maxGame = GalaxyCfg.MaxCatchupGameYears * 60.0;
            double maxReal = GalaxyCfg.MaxCatchupRealSeconds;
            double remaining = targetClock - current;
            double simulate = Math.Min(remaining, maxGame);
            double simulateTarget = current + simulate;
            float start = Time.realtimeSinceStartup;

            try
            {
                Config.paused = false;
                Config.autosaves = false;
                Config.time_scale_asset = new WorldTimeScaleAsset
                {
                    id = "galaxy_catchup",
                    locale_key = "speed_x40",
                    path_icon = "ui/Icons/iconClockXSonic",
                    multiplier = 20f,
                    ticks = 10,
                    conway_ticks = 10,
                    render_skip = true,
                    sonic = true
                };
                GalaxyLog.Info("catch-up start: current=" + current + " target=" + targetClock
                        + " simulate=" + simulate + " maxGame=" + maxGame + " maxReal=" + maxReal);

                while (MapBox.instance != null && MapBox.instance.map_stats != null
                       && MapBox.instance.map_stats.world_time < simulateTarget
                       && Time.realtimeSinceStartup - start < maxReal)
                {
                    yield return null;
                }

                double now = MapBox.instance == null || MapBox.instance.map_stats == null
                    ? current
                    : MapBox.instance.map_stats.world_time;
                _lastCatchupSimulated = Math.Max(0, Math.Min(now, targetClock) - current);
                if (now < targetClock)
                {
                    // Cap reached: skip the rest of the timeline rather than making the player wait.
                    double skipped = targetClock - now;
                    if (MapBox.instance != null && MapBox.instance.map_stats != null)
                    {
                        MapBox.instance.map_stats.world_time = targetClock;
                    }
                    GalaxyLog.Warn("catch-up cap reached; skipped " + skipped + " game seconds");
                }
                GalaxyLog.Info("catch-up done: t=" + targetClock + " real=" + (Time.realtimeSinceStartup - start) + "s");
            }
            finally
            {
                Config.time_scale_asset = oldScale;
                Config.paused = oldPaused;
                Config.autosaves = oldAutosaves;
            }
        }

        private static void RestoreMapSize()
        {
            if (_template == null) return;
            Config.customMapSize = _savedCustomMapSize;
            Config.current_map_template = _template;
            _template = null;
        }
    }
}
