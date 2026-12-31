using System;
using System.Collections.Generic;
using HarmonyLib;
using ai.behaviours;

namespace Galaxy
{
    // Production is tied to the loaded world's simulation clock. Existing
    // windmills already own food storage, so a retrofit keeps their inventory.
    internal static class FusionFood
    {
        internal const string Id="galaxy_food_synthesizer";
        const string Mill="type_windmill";
        const string Original="galaxy_previous_mill";
        const string LastBatch="galaxy_synthesis_time";

        internal static bool Active(City city)
        {
            if(city==null || city.kingdom==null || !SpaceRuntime.Enabled || SpaceRuntime.Data==null ||
               SpaceRuntime.UnsupportedSchema || string.IsNullOrEmpty(GalaxyRuntime.LoadedPlanetId)) return false;
            var p=SpaceRuntime.FindProgram(GalaxyRuntime.LoadedPlanetId+":"+city.kingdom.id);
            return p!=null && p.active && SpaceTech.Stage(p)==5;
        }

        static bool Working(Building b)
        {
            return b!=null && b.asset!=null && b.data!=null && b.isAlive() && !b.isOnRemove() &&
                   b.isUsable() && !b.isUnderConstruction() && !b.isAbandoned();
        }

        static void Retrofit(Building b,bool fusion)
        {
            string id=Id;
            if(!fusion)
            {
                b.data.get(Original,out id,"windmill_human_0");
                if(!AssetManager.buildings.has(id) || AssetManager.buildings.get(id).type!=Mill) id="windmill_human_0";
            }
            var asset=AssetManager.buildings.get(id);
            if(asset==null) return;
            if(fusion) b.data.set(Original,b.asset.id);

            b.makeZoneDirty();
            b.asset.buildings.Remove(b);
            b.setTemplate(asset);
            b.initAnimationData();
            b.updateStats();
            b.makeZoneDirty();
        }

        // Fields are top tiles. Remove only crops and the field, never the soil.
        static void RetireFarms(City city)
        {
            foreach(var zone in city.zones)
            {
                if(zone==null || zone.city!=city) continue;
                foreach(var t in zone.tiles)
                {
                    if(t==null || t.Type==null || !t.Type.farm_field) continue;
                    if(t.building!=null)
                    {
                        if(!t.building.asset.wheat && t.building.asset.type!="type_crops") continue;
                        t.building.startDestroyBuilding();
                    }
                    MapAction.decreaseTile(t,false);
                }
            }
            city.calculated_farm_fields.Clear();
            city.calculated_place_for_farms.Clear();
            city.calculated_crops.Clear();
            city.calculated_grown_wheat.Clear();
        }

        static readonly string[] Meals={"bread","meat","berries","fish","mushroom"};
        internal static string Meal(Subspecies species)
        {
            if(species==null || !species.needs_food) return null;
            var allowed=species.getAllowedFoodByDiet();
            foreach(var id in Meals)
                if(allowed.Contains(id) && AssetManager.resources.has(id) && AssetManager.resources.get(id).food) return id;
            foreach(var id in allowed)
                if(AssetManager.resources.has(id) && AssetManager.resources.get(id).food) return id;
            return null;
        }

        static void Deliver(City city,int population,string meal,int cycles)
        {
            if(meal==null || population<=0) return;
            ResourceAsset product=AssetManager.resources.get(meal);
            int amount=FoodPlan.Batch(population,city.getResourcesAmount(meal),cycles);
            foreach(var storage in city.storages)
            {
                if(amount<=0) break;
                if(!Working(storage) || storage.resources==null) continue;
                int free=Math.Min(product.storage_max,product.maximum)-storage.getResourcesAmount(meal);
                if(free<=0) continue;
                int add=Math.Min(free,amount);
                storage.addResources(meal,add);
                amount-=add;
                city._storage_version++;
            }
        }

        static void Supply(City city,Building anchor,double now)
        {
            if(anchor==null || anchor.data==null || !city.hasStorages()) return;
            float previous;
            anchor.data.get(LastBatch,out previous,-1f);
            int cycles=FoodPlan.Cycles(previous,now);
            if(cycles==0) return;
            var diets=new Dictionary<string,int>();
            var species=new Dictionary<Subspecies,string>();
            foreach(var unit in city.units)
            {
                if(unit==null || unit.subspecies==null) continue;
                string meal;
                if(!species.TryGetValue(unit.subspecies,out meal))
                    species[unit.subspecies]=meal=Meal(unit.subspecies);
                if(meal==null) continue;
                int count;
                diets.TryGetValue(meal,out count);
                diets[meal]=count+1;
            }
            foreach(var diet in diets) Deliver(city,diet.Value,diet.Key,cycles);
            anchor.data.set(LastBatch,(float)now);
        }

        internal static void Survey(SpaceProgram p,Kingdom kingdom,double now)
        {
            bool fusion=SpaceTech.Stage(p)==5;
            if(Config.paused || PlanetSwitcher.Switching || SmoothLoader.isLoading() ||
               !AssetManager.buildings.has(Id)) return;
            p.foodPlants=0;
            bool network=false;
            foreach(var city in kingdom.cities)
            {
                if(city==null || city.buildings==null) continue;
                foreach(var b in city.buildings)
                {
                    if(!Working(b) || b.kingdom!=kingdom) continue;
                    if((fusion && b.asset.type==Mill) || (!fusion && b.asset.id==Id)) Retrofit(b,fusion);
                    if(b.asset.id==Id) p.foodPlants++;
                    if(b.asset.id==Id || b.asset.id==SpaceTechBuildings.FactoryId) network=true;
                }
            }
            if(!fusion) return;
            foreach(var city in kingdom.cities)
            {
                if(city==null || city.buildings==null || city.kingdom!=kingdom) continue;
                RetireFarms(city);
                Building local=null;
                bool pending=false;
                foreach(var b in city.buildings)
                {
                    if(b==null || b.asset==null || b.asset.id!=Id || b.isOnRemove()) continue;
                    if(Working(b)) local=b;
                    if(b.isUnderConstruction()) pending=true;
                }
                if(local==null && !pending && city.under_construction_building==null &&
                   city.getPopulationPeople()>0 && !city.isGettingCaptured() && !city.isInDanger() &&
                   now>=p.nextFoodBuild)
                {
                    p.nextFoodBuild=now+5;
                    CityBehBuild.tryToBuild(city,AssetManager.buildings.get(Id));
                }
                if(!network) continue;
                if(local==null)
                    foreach(var store in city.storages) if(Working(store)){local=store;break;}
                Supply(city,local,now);
            }
        }

        [HarmonyPatch(typeof(BuildOrder),"getBuildingAsset")]
        static class ReplaceWindmill
        {
            static void Postfix(City pCity,ref BuildingAsset __result)
            {
                if(__result!=null && __result.type==Mill && Active(pCity) && AssetManager.buildings.has(Id))
                    __result=AssetManager.buildings.get(Id);
            }
        }

        [HarmonyPatch]
        static class StopFieldTasks
        {
            static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BehMakeFarm),"execute");
                yield return AccessTools.Method(typeof(BehPlantCrops),"execute");
            }
            static bool Prefix(Actor pActor,ref BehResult __result)
            {
                if(pActor==null || !Active(pActor.city)) return true;
                __result=BehResult.Stop;
                return false;
            }
        }
    }
}
