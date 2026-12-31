using System;
using System.Collections.Generic;
using HarmonyLib;
using ai.behaviours;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Registers the real "space base" city building. The building is built by
    /// the normal CityBehBuild/BuildOrder/BehBuildTarget pipeline; this class
    /// only adds the asset and a conditional build order.
    /// </summary>
    public static class SpaceBaseBuilding
    {
        public const string AssetId = "galaxy_space_base";
        public const string OrderId = "order_galaxy_space_base";
        public const string TypeId = "type_galaxy_space_base";
        private static bool _registered;
        private static bool _ordersReady;

        public static bool IsRegistered { get { return _registered; } }
        public static bool OrdersReady { get { return _ordersReady; } }

        public static BuildingAsset Asset
        {
            get
            {
                try { return AssetManager.buildings == null ? null : AssetManager.buildings.get(AssetId); }
                catch (Exception) { return null; }
            }
        }

        public static bool EnsureRegistered()
        {
            if (AssetManager.buildings == null) return false;
            if (AssetManager.buildings.has(AssetId))
            {
                _registered = true;
                if (!_ordersReady) EnsureOrders();
                return true;
            }
            try
            {
                BuildingAsset template = FindTemplate();
                if (template == null)
                {
                    GalaxyLog.Warn("space base template not found");
                    return false;
                }
                BuildingAsset asset = AssetManager.buildings.clone(AssetId, template.id);
                Configure(asset, template);
                asset.atlas_asset = template.atlas_asset;
                asset.checkSpritesAreLoaded();
                ApplyCustomSprites(asset);
                _registered = true;
                EnsureOrders();
                GalaxyLog.Info("registered space base building: " + AssetId + " template=" + template.id);
                return true;
            }
            catch (Exception e)
            {
                GalaxyLog.Error("register space base failed: " + e);
                return false;
            }
        }

        private static BuildingAsset FindTemplate()
        {
            string[] candidates = { "library_human", "temple_human", "library_elf", "temple_elf", "well" };
            for (int i = 0; i < candidates.Length; i++)
            {
                BuildingAsset asset = AssetManager.buildings.get(candidates[i]);
                if (asset != null) return asset;
            }
            return null;
        }

        private static void Configure(BuildingAsset asset, BuildingAsset template)
        {
            asset.id = AssetId;
            asset.type = TypeId;
            asset.group = "civ_building";
            asset.civ_kingdom = string.Empty;
            asset.kingdom = string.Empty;
            asset.mini_civ_auto_load = false;
            asset.city_building = true;
            asset.has_kingdom_color = true;
            asset.has_sprite_construction = true;
            asset.has_sprites_main = true;
            asset.has_sprites_ruin = true;
            asset.has_ruin_state = true;
            asset.can_be_abandoned = true;
            asset.can_be_upgraded = false;
            asset.upgrade_to = string.Empty;
            asset.upgraded_from = string.Empty;
            asset.burnable = false;
            asset.docks = false;
            asset.destroy_on_liquid = false;
            asset.can_be_placed_on_liquid = false;
            asset.check_for_close_building = true;
            asset.build_place_batch = false;
            asset.build_place_single = true;
            asset.build_place_center = true;
            asset.build_place_borders = false;
            asset.check_for_adaptation_tags = false;
            asset.needs_farms_ground = false;
            asset.build_prefer_replace_house = false;
            asset.only_build_tiles = false;
            asset.max_houses = 1;
            asset.can_be_living_house = false;
            asset.priority = 26;
            asset.fundament = new BuildingFundament(2, 2, 2, 0);
            asset.cost = new ConstructionCost(80, 60, 30, 0);
            asset.construction_progress_needed = 400;
            asset.base_stats = template.base_stats != null
                ? (BaseStats)template.base_stats.Clone()
                : new BaseStats();
            asset.base_stats["health"] = 2500f;
            // Reuse the template's sprites (a normal city building with main,
            // construction and ruin sprites). A dedicated sheet can replace
            // this later without changing the stable asset id.
            asset.main_path = template.main_path;
            asset.sprite_path = string.IsNullOrEmpty(template.sprite_path)
                ? template.main_path + template.id
                : template.sprite_path;
            asset.sound_built = template.sound_built;
            asset.sound_destroyed = template.sound_destroyed;
        }

        private static void EnsureOrders()
        {
            if (_ordersReady) return;
            if (AssetManager.architecture_library == null || AssetManager.city_build_orders == null) return;
            try
            {
                List<ArchitectureAsset> architectures = AssetManager.architecture_library.list;
                if (architectures != null)
                {
                    for (int i = 0; i < architectures.Count; i++)
                    {
                        ArchitectureAsset arch = architectures[i];
                        if (arch == null) continue;
                        if (arch.building_ids_for_construction != null &&
                            arch.building_ids_for_construction.ContainsKey(OrderId)) continue;
                        arch.addBuildingOrderKey(OrderId, AssetId);
                    }
                }
                List<CityBuildOrderAsset> orders = AssetManager.city_build_orders.list;
                if (orders != null)
                {
                    for (int i = 0; i < orders.Count; i++)
                    {
                        CityBuildOrderAsset order = orders[i];
                        if (order == null) continue;
                        bool exists = false;
                        for (int j = 0; j < order.list.Count; j++)
                        {
                            if (order.list[j] != null && order.list[j].id == OrderId) { exists = true; break; }
                        }
                        if (exists) continue;
                        BuildOrder buildOrder = new BuildOrder();
                        buildOrder.id = OrderId;
                        buildOrder.required_pop = 0;
                        buildOrder.required_buildings = 0;
                        buildOrder.limit_type = 0;
                        buildOrder.min_zones = 0;
                        order.list.Add(buildOrder);
                    }
                }
                _ordersReady = true;
                GalaxyLog.Info("space base build order injected");
            }
            catch (Exception e)
            {
                GalaxyLog.Error("inject space base orders failed: " + e);
            }
        }

        internal static void ApplyCustomSprites(BuildingAsset asset)
        {
            try
            {
                BuildingSprites sprites = asset.building_sprites;
                if (sprites == null) return;
                Sprite mainRef = null, constructionRef = sprites.construction, ruinRef = null;
                BuildingAnimationData animation = null;
                if (sprites.animation_data != null && sprites.animation_data.Count > 0)
                {
                    animation = sprites.animation_data[0];
                    if (animation == null)
                    {
                        animation = new BuildingAnimationData();
                        sprites.animation_data[0] = animation;
                    }
                    if (animation.main != null && animation.main.Length > 0) mainRef = animation.main[0];
                    if (animation.ruins != null && animation.ruins.Length > 0) ruinRef = animation.ruins[0];
                }
                if (mainRef == null) mainRef = constructionRef != null ? constructionRef : ruinRef;
                Sprite main = mainRef == null ? null : SpaceIcons.CreateBaseBuildingSprite(mainRef);
                Sprite construction = constructionRef == null ? null : SpaceIcons.CreateBaseConstructionSprite(constructionRef);
                Sprite ruin = ruinRef == null ? null : SpaceIcons.CreateBaseRuinSprite(ruinRef);
                if (animation != null && main != null)
                {
                    animation.main = new[] { main };
                    animation.main_disabled = new[] { main };
                    animation.animated = false;
                    animation.spawn = null;
                    if (ruin != null) animation.ruins = new[] { ruin };
                }
                if (construction != null) sprites.construction = construction;
                sprites.map_icon = new BuildingMapIcon(SpaceIcons.CreateBaseMiniSprite());
                SpaceBuildingVisuals.RegisterSpecial(asset);
                asset.has_sprites_main = true;
                asset.has_sprites_main_disabled = true;
                asset.has_sprites_ruin = true;
                asset.has_sprite_construction = true;
                asset.has_sprites_spawn = false;
                asset.has_special_animation_state = false;
                string applied = "none";
                if (sprites.animation_data != null && sprites.animation_data.Count > 0 &&
                    sprites.animation_data[0] != null && sprites.animation_data[0].main != null &&
                    sprites.animation_data[0].main.Length > 0)
                    applied = sprites.animation_data[0].main[0].name;
                GalaxyLog.Info("space base sprites replaced with pixel-art art: count=" + sprites.animation_data.Count +
                    " applied=" + applied + " main=" + (main == null ? "null" : main.name));
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("space base custom sprites failed: " + e.Message);
            }
        }

        public static bool IsSpaceBase(Building building)
        {
            return building != null && building.asset != null && building.asset.id == AssetId;
        }
    }

    [HarmonyPatch(typeof(BuildingAsset), "loadBuildingSprites")]
    internal static class PatchSpaceBaseLoadSprites
    {
        private static void Postfix(BuildingAsset __instance)
        {
            if (__instance != null && __instance.id == SpaceBaseBuilding.AssetId)
                SpaceBaseBuilding.ApplyCustomSprites(__instance);
            else if (__instance != null && SpaceTechBuildings.IsTechBuilding(__instance))
                SpaceTechBuildings.ApplyCustomSprites(__instance);
            else if (__instance != null && !__instance.has_sprite_construction &&
                SpaceBuildingVisuals.IsCivicType(__instance.type))
                CivicDevelopment.EnsureScaffold(__instance);
        }
    }

    [HarmonyPatch(typeof(CityBehBuild), "canUseBuildAsset")]
    internal static class PatchCanUseSpaceBase
    {
        private static bool Prefix(BuildOrder pBuildAsset, City pCity, ref bool __result)
        {
            try
            {
                if (pBuildAsset == null) return true;
                if (pBuildAsset.id == SpaceBaseBuilding.OrderId)
                {
                    __result = SpaceRuntime.CanBuildBase(pCity);
                    return false;
                }
                if (SpaceTechBuildings.HandlesOrder(pBuildAsset.id))
                {
                    __result = SpaceTechBuildings.CanBuild(pBuildAsset.id, pCity);
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("space base build check failed: " + e.Message);
                __result = false;
                return false;
            }
        }
    }
}
