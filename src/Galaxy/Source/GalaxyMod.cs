using System;
using HarmonyLib;
using NeoModLoader.api;
using UnityEngine;

namespace Galaxy
{
    public class GalaxyMod : BasicMod<GalaxyMod>
    {
        private Harmony _harmony;
        private bool _compatChecked;
        private GalaxyView _view;
        private float _confirmResume;
        private float _outwardUntil;
        private float _nextSpaceInit;
        private const float EntryHeight = 0.82f;

        protected override void OnModLoad()
        {
            GalaxyLog.Info("=== Galaxy 3.0.0 mod loading ===");
            try
            {
                GalaxyCompat.Detect();
                ApplyCompatGuard();

                BiomeGeneration.LoadPreferences();
                _harmony = new Harmony("local.galaxy");
                _harmony.PatchAll(typeof(GalaxyMod).Assembly);
                GalaxyLog.Info("Harmony patches applied.");
                if (!GalaxyRuntime.Disabled) SpaceBaseBuilding.EnsureRegistered();
                if (!GalaxyRuntime.Disabled)
                {
                    try { Military.Register(); } catch(Exception ex) { GalaxyLog.Warn("Military assets: "+ex); }
                    SpaceTechBuildings.EnsureRegistered();
                    SpaceBuildingVisuals.Ensure();
                    SpacePlot.Ensure();
                }
                GalaxyWorldHUD.Ensure();
                SpaceMapFx.Ensure();
            }
            catch (Exception e)
            {
                GalaxyRuntime.Disabled = true;
                _compatChecked = true;
                GalaxyLog.Error("OnModLoad failed: " + e);
            }
        }

        private void ApplyCompatGuard()
        {
            if (GalaxyCompat.BigWorldsPresent)
            {
                GalaxyRuntime.Disabled = true;
                GalaxyLog.Warn("BigWorlds is enabled; Galaxy logic is disabled. Disable BigWorlds and restart.");
                return;
            }
            if (!GalaxyCfg.Enabled)
            {
                GalaxyRuntime.Disabled = true;
                GalaxyLog.Warn("Galaxy disabled by config.");
                return;
            }
            GalaxyRuntime.Disabled = false;
        }

        private void OnDestroy()
        {
            try { SpaceRuntime.SaveIfDirty(true); } catch (Exception) { }
            if(parallel!=null)parallel(false,false);
            FusionDistrict.Shutdown();
            PlanetAtmosphere.Clear();
        }

        private void Update()
        {
            if (!_compatChecked && Time.realtimeSinceStartup > 8f)
            {
                _compatChecked = true;
                GalaxyCompat.Detect();
                ConnectParallel();
                ApplyCompatGuard();
                if (GalaxyCompat.WorldfallPresent)
                {
                    GalaxyLog.Info("Worldfall detected; wheel entry enabled outside its camera modes.");
                }
            }

            PlanetSwitcher.CheckTimeout();
            GalaxyRuntime.Update();
            if (!GalaxyRuntime.Disabled && (!SpaceBaseBuilding.IsRegistered || !SpaceBaseBuilding.OrdersReady))
                SpaceBaseBuilding.EnsureRegistered();
            if (!GalaxyRuntime.Disabled && (!SpaceTechBuildings.IsRegistered || !SpaceTechBuildings.OrdersReady))
                SpaceTechBuildings.EnsureRegistered();
            if (!GalaxyRuntime.Disabled && Config.game_loaded) SpaceBuildingVisuals.Ensure();
            if (!GalaxyRuntime.Disabled && Config.game_loaded) SpaceBuildingVisuals.Pump();
            if (!GalaxyRuntime.Disabled) VehicleTab.Ensure();
            FusionDistrict.Pump();
            if (!GalaxyRuntime.Disabled && GalaxyCfg.Enabled && Config.game_loaded && !SmoothLoader.isLoading()
                && !PlanetSwitcher.Switching && !TransitionFx.Busy && !GalaxyView.InFlight
                && GalaxyRuntime.Save == null && Time.unscaledTime >= _nextSpaceInit)
            {
                _nextSpaceInit = Time.unscaledTime + 1f;
                GalaxyRuntime.OnWorldReady(true, true);
            }
            SpaceRuntime.Tick();
            PlanetAtmosphere.Update();
            GalaxyOverview.Pump();
            if (!GalaxyRuntime.Disabled && GalaxyCfg.Enabled && Config.game_loaded && !SmoothLoader.isLoading()
                && !GalaxyView.Active && !PlanetSwitcher.Switching && !TransitionFx.Busy)
            {
                var view=GalaxyView.Ensure();
                if(!GalaxyView.TexturesReady)view.WarmTextures();
                else view.WarmScene();
            }

            if (GalaxyRuntime.NeedsRetry && !PlanetSwitcher.Switching && !SmoothLoader.isLoading())
            {
                GalaxyRuntime.NeedsRetry = false;
                GalaxyRuntime.OnWorldReady();
            }

            if (PlanetSwitcher.Switching || TransitionFx.Busy) return;
            if (GalaxyRuntime.Disabled || !GalaxyCfg.Enabled)
            {
                if (Input.GetKeyDown(KeyCode.F9)) Tip(GalaxyCompat.BigWorldsPresent
                    ? "请禁用 BigWorlds 并重启游戏 / Disable BigWorlds and restart" : "Galaxy disabled");
                return;
            }
            if (!Config.game_loaded || SmoothLoader.isLoading()) return;
            if (GalaxyView.Active && GalaxyCompat.WorldfallActive()) { GalaxyView.Instance.Hide(); return; }
            if (!GalaxyView.Active && Input.GetKeyDown(KeyCode.F9) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
            {
                if (GalaxyCompat.WorldfallActive()) { Tip("请先退出 Worldfall / Exit Worldfall first"); return; }
                if (Time.unscaledTime > _confirmResume)
                {
                    _confirmResume = Time.unscaledTime + 5f;
                    Tip("将放弃未保存进度，再按 Shift+F9 继续上次星系 / Press again to discard unsaved changes");
                }
                else
                {
                    _confirmResume = 0;
                    if (!GalaxyRuntime.TryResumeLastGalaxy()) Tip("无法读取上次星系 / No readable galaxy");
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.F9))
            {
                if (GalaxyView.Active)
                {
                    HideGalaxy();
                }
                else if (GalaxyCompat.WorldfallActive())
                {
                    Tip("请先退出 Worldfall / Exit Worldfall first");
                }
                else if (!ScrollWindow.isWindowActive()) ShowGalaxy();
                else Tip("请先关闭窗口 / Close the open window first");
                return;
            }
        }

        // WorldBox already checks the pointer, UI, modifiers and hotkey context.
        internal void WheelZoom(bool outward)
        {
            _outwardUntil = outward && !GalaxyView.Active && !PlanetSwitcher.Switching && CanAutoEnter()
                ? Time.unscaledTime + 0.85f : 0;
        }

        // WorldBox eases toward its wheel target over multiple frames.
        private Action<bool,bool> parallel;
        private void ConnectParallel(){
            foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()){
                var type=asm.GetType("WorldBoxParallel.GalaxyBridge");
                if(type==null)continue;
                try{
                    parallel=(Action<bool,bool>)Delegate.CreateDelegate(typeof(Action<bool,bool>),type.GetMethod("Sync"));
                    GalaxyLog.Info("WorldBox Parallel bridge connected");
                }catch(Exception e){GalaxyLog.Warn(e.Message);}
                break;
            }
        }
        private void LateUpdate()
        {
            if(parallel!=null){
                try{parallel(!GalaxyRuntime.Disabled && (GalaxyView.Active || GalaxyView.InFlight || TransitionFx.Busy),
                    PlanetSwitcher.Switching || SmoothLoader.isLoading());}
                catch(Exception e){parallel=null;GalaxyLog.Warn("Parallel bridge: "+e.Message);}
            }
            if (_outwardUntil <= Time.unscaledTime) return;
            if (GalaxyView.Active || PlanetSwitcher.Switching || TransitionFx.Busy || !CanAutoEnter())
            {
                _outwardUntil = 0;
                return;
            }
            MoveCamera cam = MoveCamera.instance;
            float limit = cam.orthographic_size_max;
            if (limit <= 1 || cam.main_camera.orthographicSize < limit * EntryHeight) return;
            _outwardUntil = 0;
            ShowGalaxy(true);
        }

        public static void Tip(string message)
        {
            GalaxyLog.Info(message);
            WorldTip.showNow(message, false, "top");
        }

        private bool CanAutoEnter()
        {
            if (World.world == null || MoveCamera.instance == null || MoveCamera.instance.main_camera == null) return false;
            if (GalaxyCfg.DebugLog) GalaxyLog.Info("Scroll: UI=" + World.world.isOverUI() +
                " window=" + ScrollWindow.isWindowActive() + " zoom=" + MoveCamera.instance.main_camera.orthographicSize +
                " max=" + MoveCamera.instance.orthographic_size_max);
            if (GalaxyRuntime.Disabled || !GalaxyCfg.Enabled || !GalaxyCfg.AutoEnterSystem) return false;
            if (!Config.game_loaded || SmoothLoader.isLoading()) return false;
            if (ScrollWindow.isWindowActive()) return false;
            if (GalaxyCompat.WorldfallActive()) return false;
            return true;
        }

        private void ShowGalaxy(bool closeEntry = false)
        {
            _outwardUntil = 0;
            if (GalaxyRuntime.Save == null) GalaxyRuntime.OnWorldReady(true, true);
            if (GalaxyRuntime.Save == null) { Tip("星系存档不可用 / Galaxy unavailable"); return; }
            if (PlanetSwitcher.Switching) return;
            _view = GalaxyView.Ensure();
            try { _view.Show(GalaxyRuntime.Save, closeEntry); }
            catch (Exception e)
            {
                GalaxyLog.Error("Galaxy flight failed: " + e);
                _view.Hide();
            }
        }

        private void HideGalaxy()
        {
            if (GalaxyView.Instance != null) GalaxyView.Instance.ReturnToMap();
        }
    }

    // MapBox explicitly calls update even when the nameplate object is inactive.
    // Otherwise it can reactivate itself and show map tooltips over the space HUD.
    [HarmonyPatch(typeof(NameplateManager), "update")]
    internal static class PatchMapNameplates
    {
        private static bool Prefix() { return !GalaxyView.Active; }
    }

    [HarmonyPatch(typeof(MoveCamera), "zoomOutWheel")]
    internal static class PatchWheelOut
    {
        private static void Postfix()
        {
            try { if (GalaxyMod.Instance != null) GalaxyMod.Instance.WheelZoom(true); }
            catch (Exception e) { GalaxyLog.Warn("Wheel zoom: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MoveCamera), "zoomInWheel")]
    internal static class PatchWheelIn
    {
        private static void Postfix()
        {
            try { if (GalaxyMod.Instance != null) GalaxyMod.Instance.WheelZoom(false); }
            catch (Exception e) { GalaxyLog.Warn("Wheel cancel: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MapBox), "finishingUpLoading")]
    internal static class PatchMapBoxFinishingUpLoading
    {
        private static void Postfix()
        {
            try
            {
                PlanetSwitcher.OnWorldReady();
            }
            catch (Exception e)
            {
                GalaxyLog.Error("finishingUpLoading hook failed: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerControl), "isOverUI")]
    internal static class PatchIsOverUI
    {
        private static void Postfix(ref bool __result)
        {
                if (GalaxyView.Active || PlanetSwitcher.Switching || GalaxyWorldHUD.PlacementMode || GalaxyWorldHUD.BlocksPointer(Input.mousePosition)) __result = true;
        }
    }

    [HarmonyPatch(typeof(HotkeyLibrary), "checkHotKeyActions")]
    internal static class PatchHotkeyActions
    {
        private static bool Prefix()
        {
            return !GalaxyView.Active && !PlanetSwitcher.Switching;
        }
    }

    [HarmonyPatch(typeof(MoveCamera), "update")]
    internal static class PatchMoveCameraUpdate
    {
        private static bool Prefix()
        {
            return !GalaxyView.Active && !PlanetSwitcher.Switching;
        }
    }
}
