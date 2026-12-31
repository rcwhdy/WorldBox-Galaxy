using System;
using HarmonyLib;

namespace Galaxy
{
    // WorldBox schedules clearing and allocation in different loader actions.
    // Capture the chosen shape once, and consume it only on that generation.
    internal static class MapDimensions
    {
        private static bool loadingSave;
        private static int pendingWidth;
        private static int pendingHeight;

        // Save loading also calls addClearWorld. Mark it so a stored square map
        // keeps its actual dimensions instead of being overwritten by defaults.
        [HarmonyPatch(typeof(SaveManager), "loadData")]
        private static class SaveLoad
        {
            private static void Prefix() { loadingSave = true; }
            private static void Postfix() { loadingSave = false; }
            private static void Finalizer(Exception __exception) { loadingSave = false; }
        }

        [HarmonyPatch(typeof(MapBox), "addClearWorld")]
        private static class ClearWorld
        {
            private static void Prefix(ref int pNextWidth, ref int pNextHeight)
            {
                pendingWidth = 0;
                pendingHeight = 0;
                try
                {
                    if (GalaxyRuntime.Disabled || !GalaxyCfg.Enabled || loadingSave) return;
                    PlanetData target = PlanetSwitcher.NewPlanet;
                    if (target != null)
                    {
                        pNextWidth = target.mapSizeZones;
                        pNextHeight = target.Height / 64;
                    }
                    else if (!PlanetSwitcher.Switching && pNextWidth >= 2 && pNextWidth <= 9)
                    {
                        // New home world. Width defaults to 8 zones (or the
                        // mod setting), and default height is the 2:1 world-map
                        // aspect so the sphere's longitude wraps cleanly.
                        int choice = GalaxyCfg.WorldHeight;
                        int width = GalaxyCfg.EarthDefaultZones > 0
                            ? GalaxyCfg.EarthDefaultZones : pNextWidth;
                        int height = choice == 0 ? Math.Max(2, (width + 1) / 2) :
                            choice == 1 ? width : choice;
                        pNextWidth = width;
                        pNextHeight = Math.Max(2, Math.Min(9, height));
                    }
                    else return;
                    pendingWidth = pNextWidth;
                    pendingHeight = pNextHeight;
                }
                catch (Exception e) { GalaxyLog.Warn("Choosing world dimensions: " + e.Message); }
            }
        }

        [HarmonyPatch(typeof(MapBox), "setMapSize")]
        private static class AllocateWorld
        {
            private static void Prefix(MapBox __instance, ref int pWidth, ref int pHeight)
            {
                int width = pendingWidth;
                int height = pendingHeight;
                pendingWidth = 0;
                pendingHeight = 0;
                try
                {
                    if (GalaxyRuntime.Disabled || !GalaxyCfg.Enabled) return;
                    if (width != 0) pWidth = width;
                    if (height != 0) pHeight = height;
                    // Vanilla compares only the area. A 6x3 -> 9x2 change also
                    // needs a new spatial grid even though the tile count matches.
                    if (__instance.tiles_list != null && __instance.tiles_map != null &&
                        __instance.tiles_list.Length == pWidth * pHeight * 4096 &&
                        (MapBox.width != pWidth * 64 || MapBox.height != pHeight * 64))
                        __instance.clearTiles();
                }
                catch (Exception e) { GalaxyLog.Error("Allocating world dimensions: " + e); }
            }
        }
    }
}
