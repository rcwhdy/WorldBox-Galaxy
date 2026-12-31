using System.Collections.Generic;
using ai.behaviours;
using HarmonyLib;

namespace Galaxy
{
    // Choose a site before resources are spent. Never relocate loaded buildings,
    // intervene in a player's placement, or change native upgrade targets.
    internal static class FusionLots
    {
        static bool Relevant(BuildingAsset asset)
        {
            return asset!=null && asset.id!=null && (asset.id==FusionFood.Id || asset.id==SpaceTechBuildings.FusionLabId ||
                (!asset.id.StartsWith("galaxy_") && SpaceBuildingVisuals.IsCivicType(asset.type)));
        }

        static bool Eligible(City city,BuildingAsset asset)
        {
            if(city==null || city.kingdom==null || !Relevant(asset) || asset.docks ||
               asset.needs_farms_ground || GalaxyRuntime.Disabled || !SpaceRuntime.Enabled ||
               PlanetSwitcher.Switching || SpaceRuntime.Data==null) return false;
            foreach(var p in SpaceRuntime.Data.programs)
                if(p!=null && p.active && p.planetId==GalaxyRuntime.LoadedPlanetId &&
                   p.kingdomId==city.kingdom.id) return SpaceTech.Stage(p)==5;
            return false;
        }

        static bool Large(BuildingAsset asset)
        {
            return asset.type=="type_market" || asset.type=="type_hall" ||
                   asset.id==SpaceTechBuildings.FusionLabId;
        }

        // Only actual fusion neighbours reserve giant lots, including across borders.
        // A city's unlocked era can be ahead of its individual buildings.
        static bool FusionNeighbour(Building b)
        {
            if(b==null || b.current_tile==null || b.data==null || !Relevant(b.asset) || !b.isAlive()) return false;
            return BuildingArt.IsFusion(b.asset.id,CivicDevelopment.Level(b));
        }

        static void Neighbours(TileZone zone,List<Building> list)
        {
            list.Clear();
            for(int x=zone.x-5;x<=zone.x+5;x++)
            for(int y=zone.y-5;y<=zone.y+5;y++)
            {
                var z=World.world.zone_calculator.getZone(x,y);
                if(z==null) continue;
                foreach(var b in z.buildings_all)
                    if(FusionNeighbour(b))
                        list.Add(b);
            }

        }

        static int Score(WorldTile t,BuildingAsset asset,List<Building> nearby)
        {
            int best=100;
            foreach(var b in nearby)
            {
                if(b==t.building) continue;
                int dx=System.Math.Abs(t.pos.x-b.current_tile.pos.x);
                int dy=System.Math.Abs(t.pos.y-b.current_tile.pos.y);
                int distance=FusionSpacing.Clearance(dx,dy,Large(asset),Large(b.asset));
                if(distance<best) best=distance;
            }
            return best;
        }

        static int ZoneDistance(TileZone a,TileZone origin)
        {
            int dx=a.x-origin.x,dy=a.y-origin.y;
            return dx*dx+dy*dy;
        }

        internal static WorldTile Choose(WorldTile original,List<TileZone> zones,BuildingAsset asset,City city,bool centers)
        {
            if(original==null || original.zone==null || original.region==null || zones==null || !Eligible(city,asset)) return original;
            var best=original;
            var nearby=new List<Building>();
            Neighbours(original.zone,nearby);
            int score=Score(original,asset,nearby);
            if(score>=100) return best;
            var center=city.getTile();
            bool plans=city.hasSpecialTownPlans();
            // Prefer the closest suitable block, not the first map corner.
            var ordered=new List<TileZone>(zones.Count);
            foreach(var candidate in zones)
                if(candidate!=null && candidate.city==city && candidate.tiles!=null) ordered.Add(candidate);
            var origin=original.zone;
            ordered.Sort((a,b)=>ZoneDistance(a,origin).CompareTo(ZoneDistance(b,origin)));
            foreach(var zone in ordered)
            {
                if(zone==null || zone.city!=city || (plans && center!=null &&
                   !city.planAllowsToPlaceBuildingInZone(zone,center.zone))) continue;
                Neighbours(zone,nearby);
                int count=centers?1:zone.tiles.Length;
                for(int i=0;i<count;i++)
                {
                    var t=centers?zone.centerTile:zone.tiles[i];
                    if(t==null || t.zone_city!=city || t.building!=null || t.Type==null || t.Type.road ||
                       t.Type.farm_field || t.region==null || t.isOnFire() || !t.isSameIsland(original)) continue;
                    int quality=Score(t,asset,nearby);
                    if(quality<=score || !CityBehBuild.isGoodTileForBuilding(t,asset,city)) continue;
                    best=t;
                    score=quality;
                    if(score>=100) return best;
                }
            }
            // Islands and crowded towns retain their best legal vanilla site.
            if(centers) return Choose(best,zones,asset,city,false);
            return best;
        }

        [HarmonyPatch(typeof(CityBehBuild),"tryToBuildInZones")]
        static class ZoneChoice
        {
            static void Postfix(List<TileZone> pList,BuildingAsset pBuildingAsset,City pCity,bool pForceCenterZone,ref WorldTile __result)
            {
                __result=Choose(__result,pList,pBuildingAsset,pCity,pForceCenterZone);
            }
        }
    }
}
