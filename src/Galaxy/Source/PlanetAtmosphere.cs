using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Galaxy
{
    internal static class PlanetAtmosphere
    {
        private static TileType cloud;
        private static MapStats weatherClock;
        private static double nextCold;
        private static readonly List<Actor> exposed = new List<Actor>();
        private static CloudDeck deck;
        private static PlanetData displayed;
        private static MapStats displayMap;

        internal static TileType EnsureTile()
        {
            if (cloud != null) return cloud;
            if (TileTypeBase.last_index_id >= TileLibrary.array_tiles.Length)
                throw new InvalidOperationException("No free tile IDs for cloud layer");
            // Reuse only the engine's invisible rendering slot. No ocean,
            // drowning, islands, farmland, natural erosion or ice conversion.
            var empty = TileLibrary.deep_ocean;
            var tile = new TileType
            {
                id = "galaxy_cloud", draw_layer_name = empty.draw_layer_name,
                render_z = empty.render_z, sprites = empty.sprites,
                material = empty.material, layer_type = TileLayerType.Null,
                ground = false, ocean = false, liquid = false,
                considered_empty_tile = true, check_edge = false,
                can_be_frozen = false, can_errode_to_sand = false,
                can_be_set_on_fire_by_burning_feet = false,
                allowed_to_be_finger_copied = false, can_be_autotested = false,
                color_hex = "#00000000", color = Color.clear, drawPixel = false
            };
            cloud = AssetManager.tiles.add(tile);
            cloud.increase_to = cloud.decrease_to = cloud;
            return cloud;
        }

        public static Color Horizon(string id)
        {
            switch (id)
            {
                case "moon":
                case "mercury": return new Color32(49, 47, 54, 255);
                case "venus": return new Color32(159, 83, 31, 255);
                case "mars": return new Color32(138, 59, 39, 255);
                case "jupiter": return new Color32(160, 95, 70, 255);
                case "saturn": return new Color32(184, 147, 85, 255);
                case "uranus": return new Color32(59, 144, 154, 255);
                case "neptune": return new Color32(29, 45, 108, 255);
                default: return Toolbox.color_ocean;
            }
        }

        internal static void Update()
        {
            PlanetData planet = GalaxyRuntime.Disabled || SmoothLoader.isLoading() ? null : PlanetSwitcher.EnvironmentPlanet;
            MapStats map = MapBox.instance == null ? null : MapBox.instance.map_stats;
            if (planet != displayed || map != displayMap)
            {
                Clear();
                displayed = planet;
                displayMap = map;
                if (map != null && PlanetRelief.CloudWorld(planet))
                {
                    try { deck = new CloudDeck(planet, GalaxyRuntime.Save.seed); }
                    catch (Exception e) { GalaxyLog.Error("Cloud rendering: " + e); }
                }
            }
            if (deck != null && !Config.paused && !World.world.isPaused())
            {
                try { Freeze(map); }
                catch (Exception e) { GalaxyLog.Warn("Cloud exposure: " + e.Message); }
            }
            if (deck != null && !GalaxyView.Active)
                deck.Animate(map.world_time, World.world.era_manager.getNightMod());
        }

        internal static Color32[] Overview {get{return deck==null?null:deck.Pixels;}}
        internal static Color32[] Snapshot(PlanetData planet)
        {
            if (deck != null && planet == displayed) return deck.Pixels;
            return PlanetRelief.CloudWorld(planet) ? CloudDeck.Paint(planet, GalaxyRuntime.Save.seed) : null;
        }

        internal static void Clear()
        {
            if (deck != null) deck.Dispose();
            deck = null;
            displayed = null;
            displayMap = null;
        }

        internal static void Freeze(MapStats clock)
        {
            if (GalaxyRuntime.Disabled || !PlanetRelief.CloudWorld(PlanetSwitcher.EnvironmentPlanet)
                || SmoothLoader.isLoading() || clock != MapBox.instance.map_stats) return;
            if (weatherClock != clock)
            {
                weatherClock = clock;
                nextCold = clock.world_time;
            }
            if (clock.world_time < nextCold) return;
            nextCold = clock.world_time + 0.5;
            // Damage callbacks can spawn or remove actors. Iterate a stable copy.
            exposed.Clear();
            exposed.AddRange(World.world.units.getSimpleList());
            if (GalaxyCfg.DebugLog) GalaxyLog.Info("cold pulse: " + clock.world_time + " units=" + exposed.Count);
            foreach (Actor actor in exposed)
            {
                if (actor == null || !actor.isAlive() || !actor.hasHealth()) continue;
                if (!actor.hasStatus("frozen")) actor.addStatusEffect("frozen");
                actor.getHit(Math.Max(1, (int)Math.Ceiling(actor.getMaxHealth() / 8.0)),
                    false, AttackType.Other, null, false, false, false);
            }
            exposed.Clear();
        }
    }

    [HarmonyPatch(typeof(LibraryMaterials), "updateNight")]
    internal static class PatchPlanetHorizon
    {
        private static void Postfix()
        {
            try
            {
                if (GalaxyRuntime.Disabled || SmoothLoader.isLoading()) return;
                PlanetData p = PlanetSwitcher.EnvironmentPlanet;
                if (p == null || p.id == "earth") return;
                Color day = PlanetAtmosphere.Horizon(p.id);
                Color night = new Color(day.r * 0.21f, day.g * 0.19f, day.b * 0.30f);
                World.world.camera.backgroundColor = Color.Lerp(day, night, World.world.era_manager.getNightMod());
            }
            catch (Exception e) { GalaxyLog.Warn("Planet horizon: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MapBox), "updateSimulation")]
    internal static class PatchCloudCold
    {
        private static void Postfix(MapBox __instance)
        {
            try { if (!__instance.isPaused()) PlanetAtmosphere.Freeze(__instance.map_stats); }
            catch (Exception e) { GalaxyLog.Warn("Cloud exposure: " + e.Message); }
        }
    }
}
