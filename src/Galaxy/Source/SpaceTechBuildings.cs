using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Research buildings that make the technology chain visible in cities:
    /// an observatory, a research institute and a fusion laboratory. They are
    /// real city buildings with injected build orders, gated by the owning
    /// civilization's technology stage.
    /// </summary>
    public static class SpaceTechBuildings
    {
        public const string ObservatoryId = "galaxy_observatory";
        public const string ResearchInstituteId = "galaxy_research_institute";
        public const string FusionLabId = "galaxy_fusion_lab";

        public const string ObservatoryOrder = "order_galaxy_observatory";
        public const string ResearchInstituteOrder = "order_galaxy_research_institute";
        public const string FusionLabOrder = "order_galaxy_fusion_lab";

        public const string PowerId = "galaxy_power_plant";
        public const string PowerOrder = "order_" + PowerId;
        public const string MillId = "galaxy_steel_mill";
        public const string MillOrder = "order_" + MillId;
        public const string FactoryId = "galaxy_machine_works";
        public const string VehicleOrder="order_"+Arsenal.Factory;
        public const string FactoryOrder = "order_" + FactoryId;
        private static bool _registered;
        private static bool _ordersReady;

        public static bool IsRegistered { get { return _registered; } }
        public static bool OrdersReady { get { return _ordersReady; } }

        public static bool HandlesOrder(string orderId)
        {
            return AssetIdForOrder(orderId) != null;
        }

        public static string AssetIdForOrder(string orderId)
        {
            switch (orderId)
            {
                case PowerOrder: return PowerId;
                case MillOrder: return MillId;
                case VehicleOrder: return Arsenal.Factory;
                case FactoryOrder: return FactoryId;
                case ObservatoryOrder: return ObservatoryId;
                case ResearchInstituteOrder: return ResearchInstituteId;
                case FusionLabOrder: return FusionLabId;
                default: return null;
            }
        }

        public static int LabWeight(string assetId)
        {
            switch (assetId)
            {
                case ObservatoryId: return 1;
                case ResearchInstituteId: return 2;
                case FusionLabId: return 4;
                default: return 0;
            }
        }

        public static bool IsTechBuilding(BuildingAsset asset)
        {
            return asset != null && (asset.id==Arsenal.Factory || asset.id == FusionFood.Id || asset.id == PowerId || asset.id == MillId || asset.id == FactoryId || LabWeight(asset.id) > 0);
        }

        public static bool EnsureRegistered()
        {
            if (AssetManager.buildings == null) return false;
            if (AssetManager.buildings.has(PowerId) && AssetManager.buildings.has(MillId) &&
                AssetManager.buildings.has(Arsenal.Factory) && AssetManager.buildings.has(FactoryId) && AssetManager.buildings.has(ObservatoryId) &&
                AssetManager.buildings.has(ResearchInstituteId) &&
                AssetManager.buildings.has(FusionLabId) && AssetManager.buildings.has(FusionFood.Id))
            {
                _registered = true;
                if (!_ordersReady) EnsureOrders();
                return true;
            }
            try
            {
                BuildingAsset template = AssetManager.buildings.get("library_human");
                if (template == null) template = AssetManager.buildings.get("temple_human");
                if (template == null)
                {
                    GalaxyLog.Warn("tech building template not found");
                    return false;
                }
                RegisterOne(template,Arsenal.Factory,new BuildingFundament(1,1,1,0),
                    new ConstructionCost(4,2,0,0),1600f,200,33);
                if(!LocalizedTextManager.stringExists(Arsenal.Factory))
                    LocalizedTextManager.add(Arsenal.Factory,GalaxyCfg.English?"Vehicle works":"载具工厂");
                RegisterOne(template,FusionFood.Id,new BuildingFundament(1,1,2,0),
                    new ConstructionCost(),1800f,80,23);
                if(!LocalizedTextManager.stringExists(FusionFood.Id))
                    LocalizedTextManager.add(FusionFood.Id,GalaxyCfg.English?"Food synthesizer":"食品合成厂");
                RegisterOne(template, PowerId, new BuildingFundament(1, 1, 1, 0),
                    new ConstructionCost(6, 3, 0, 0), 1800f, 300, 30);
                RegisterOne(template, MillId, new BuildingFundament(1, 1, 1, 0),
                    new ConstructionCost(5, 5, 0, 0), 1800f, 300, 31);
                RegisterOne(template, FactoryId, new BuildingFundament(1, 1, 1, 0),
                    new ConstructionCost(6, 4, 0, 2), 1800f, 300, 32);
                RegisterOne(template, ObservatoryId, new BuildingFundament(1, 1, 1, 0),
                    new ConstructionCost(4, 3, 0, 0), 1200f, 200, 27);
                RegisterOne(template, ResearchInstituteId, new BuildingFundament(2, 2, 2, 0),
                    new ConstructionCost(8, 6, 1, 5), 2200f, 400, 28);
                RegisterOne(template, FusionLabId, new BuildingFundament(2, 2, 2, 0),
                    new ConstructionCost(10, 10, 3, 10), 3200f, 600, 29);
                _registered = true;
                EnsureOrders();
                return true;
            }
            catch (Exception e)
            {
                GalaxyLog.Error("register tech buildings failed: " + e);
                return false;
            }
        }

        private static void RegisterOne(BuildingAsset template, string id, BuildingFundament fundament,
            ConstructionCost cost, float health, int construction, int priority)
        {
            if (AssetManager.buildings.has(id)) return;
            BuildingAsset asset = AssetManager.buildings.clone(id, template.id);
            asset.id = id;
            asset.type = id==FusionFood.Id?FusionFood.Id:template.type;
            if(id==FusionFood.Id)
            {
                asset.storage=true;
                asset.storage_only_food=true;
            }
            asset.group = "civ_building";
            asset.civ_kingdom = string.Empty;
            asset.kingdom = string.Empty;
            asset.mini_civ_auto_load = false;
            asset.city_building = true;
            asset.has_kingdom_color = true;
            asset.has_sprite_construction = true;
            asset.has_sprites_main = true;
            asset.has_sprites_ruin = false;
            asset.has_ruin_state = false;
            asset.has_ruins_graphics = false;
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
            // The vanilla single-site filter also demands eight empty adjacent zones.
            // Per-city limits are enforced in CanBuild. Keep normal tile/foundation checks.
            asset.build_place_single = false;
            asset.build_place_center = id!=FusionFood.Id && id!=Arsenal.Factory;
            asset.build_place_borders = false;
            asset.check_for_adaptation_tags = false;
            asset.needs_farms_ground = false;
            asset.build_prefer_replace_house = false;
            asset.only_build_tiles = false;
            asset.max_houses = 1;
            asset.can_be_living_house = false;
            asset.priority = priority;
            asset.fundament = fundament;
            asset.cost = cost;
            asset.construction_progress_needed = construction;
            asset.base_stats = template.base_stats != null ? (BaseStats)template.base_stats.Clone() : new BaseStats();
            asset.base_stats["health"] = health;
            asset.main_path = template.main_path;
            asset.sprite_path = string.IsNullOrEmpty(template.sprite_path)
                ? template.main_path + template.id
                : template.sprite_path;
            asset.sound_built = template.sound_built;
            asset.sound_destroyed = template.sound_destroyed;
            asset.atlas_asset = template.atlas_asset;
            asset.checkSpritesAreLoaded();
            ApplyCustomSprites(asset);
        }

        internal static void ApplyCustomSprites(BuildingAsset asset)
        {
            try
            {
                if (asset == null || asset.building_sprites == null) return;
                BuildingSprites sprites = asset.building_sprites;
                if (sprites.animation_data == null || sprites.animation_data.Count == 0) return;
                BuildingAnimationData animation = sprites.animation_data[0];
                if (animation == null) return;
                Sprite reference = null;
                if (animation.main != null && animation.main.Length > 0) reference = animation.main[0];
                if (reference == null) reference = sprites.construction;
                if (reference == null) return;
                Sprite main;
                Sprite mini;
                switch (asset.id)
                {
                    case PowerId:
                        main = SpaceIcons.Power(reference);
                        mini = SpaceIcons.PowerMini();
                        break;
                    case MillId:
                        main = SpaceIcons.Mill(reference);
                        mini = SpaceIcons.MillMini();
                        break;
                    case Arsenal.Factory:
                    case FusionFood.Id:
                    case FactoryId:
                        main = SpaceIcons.Factory(reference);
                        mini = SpaceIcons.FactoryMini();
                        break;
                    case ObservatoryId:
                        main = SpaceIcons.CreateObservatorySprite(reference);
                        mini = SpaceIcons.CreateObservatoryMiniSprite();
                        break;
                    case ResearchInstituteId:
                        main = SpaceIcons.CreateResearchInstituteSprite(reference);
                        mini = SpaceIcons.CreateResearchInstituteMiniSprite();
                        break;
                    case FusionLabId:
                        main = SpaceIcons.CreateFusionLabSprite(reference);
                        mini = SpaceIcons.CreateFusionLabMiniSprite();
                        break;
                    default:
                        return;
                }
                if (main == null) return;
                animation.main = new[] { main };
                animation.main_disabled = new[] { main };
                animation.animated = false;
                animation.spawn = null;
                sprites.construction = main;
                sprites.map_icon = new BuildingMapIcon(mini);
                SpaceBuildingVisuals.RegisterSpecial(asset);
                asset.has_sprites_main = true;
                asset.has_sprites_main_disabled = true;
                asset.has_sprite_construction = true;
                asset.has_sprites_spawn = false;
                asset.has_special_animation_state = false;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("tech building sprites failed: " + e.Message);
            }
        }

        private static void EnsureOrders()
        {
            if (_ordersReady) return;
            if (AssetManager.architecture_library == null || AssetManager.city_build_orders == null) return;
            try
            {
                string[] orders = { ObservatoryOrder, ResearchInstituteOrder, PowerOrder, MillOrder, FactoryOrder, FusionLabOrder, VehicleOrder };
                string[] assets = { ObservatoryId, ResearchInstituteId, PowerId, MillId, FactoryId, FusionLabId, Arsenal.Factory };
                List<ArchitectureAsset> architectures = AssetManager.architecture_library.list;
                if (architectures != null)
                {
                    for (int i = 0; i < architectures.Count; i++)
                    {
                        ArchitectureAsset arch = architectures[i];
                        if (arch == null || arch.building_ids_for_construction == null) continue;
                        for (int j = 0; j < orders.Length; j++)
                        {
                            if (arch.building_ids_for_construction.ContainsKey(orders[j])) continue;
                            arch.addBuildingOrderKey(orders[j], assets[j]);
                        }
                    }
                }
                List<CityBuildOrderAsset> allOrders = AssetManager.city_build_orders.list;
                if (allOrders != null)
                {
                    for (int i = 0; i < allOrders.Count; i++)
                    {
                        CityBuildOrderAsset order = allOrders[i];
                        if (order == null) continue;
                        for (int j = 0; j < orders.Length; j++)
                        {
                            bool exists = false;
                            for (int k = 0; k < order.list.Count; k++)
                                if (order.list[k] != null && order.list[k].id == orders[j]) { exists = true; break; }
                            if (exists) continue;
                            BuildOrder buildOrder = new BuildOrder();
                            buildOrder.id = orders[j];
                            buildOrder.required_pop = 0;
                            buildOrder.required_buildings = 0;
                            buildOrder.limit_type = 0;
                            buildOrder.min_zones = 0;
                            order.list.Add(buildOrder);
                        }
                    }
                }
                _ordersReady = true;
                GalaxyLog.Info("registered research and industrial orders: " + string.Join(", ", assets));
            }
            catch (Exception e)
            {
                GalaxyLog.Error("inject tech building orders failed: " + e);
            }
        }

        internal static string MissingIndustry(SpaceProgram p)
        {
            if (SpaceTech.Stage(p) < 2) return null;
            if (p.industry.plants == 0) return PowerOrder;
            if (p.industry.mills == 0) return MillOrder;
            return p.industry.factories == 0 ? FactoryOrder : null;
        }

        public static bool CanBuild(string orderId, City city)
        {
            if (city == null || city.kingdom == null || city.kingdom.wild) return false;
            if (!SpaceRuntime.Enabled || SpaceRuntime.Data == null || GalaxyRuntime.LoadedPlanetId == null) return false;
            string key = GalaxyRuntime.LoadedPlanetId + ":" + city.kingdom.id;
            SpaceProgram p = SpaceRuntime.FindProgram(key);
            if (p == null || !p.active) return false;
            string assetId = AssetIdForOrder(orderId);
            string missing = MissingIndustry(p);
            if (missing != null && orderId != missing && (orderId == PowerOrder ||
                orderId == MillOrder || orderId == FactoryOrder)) return false;
            if (string.IsNullOrEmpty(assetId)) return false;
            try
            {
                if (city.countBuildingsOfID(assetId) > 0) return false;
            }
            catch (Exception) { return false; }
            switch (orderId)
            {
                case VehicleOrder:
                    return city.getPopulationPeople()>=12 && (SpaceTech.Stage(p)<2 || p.industry.factories>0);
                case PowerOrder:
                    return SpaceTech.Stage(p) >= 2 && p.population >= 15;
                case MillOrder:
                    return SpaceTech.Stage(p) >= 2 && p.industry.plants > 0;
                case FactoryOrder:
                    return SpaceTech.Stage(p) >= 2 && p.industry.mills > 0;
                case ObservatoryOrder:
                    return SpaceTech.Stage(p) >= SpaceTech.Renaissance && p.population >= 30;
                case ResearchInstituteOrder:
                    return p.population >= 60 && SpaceTech.Has(p, SpaceTech.Heliocentrism) &&
                        city.countBuildingsOfID(ObservatoryId) > 0;
                case FusionLabOrder:
                    return p.population >= 120 && SpaceTech.Has(p, SpaceTech.NuclearFission) &&
                        city.countBuildingsOfID(ResearchInstituteId) > 0;
                default:
                    return false;
            }
        }
    }

}
