using System;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class Colonization
    {
        const string ShipTag="galaxy_colony_ship";
        static bool Ground(WorldTile t)
        {
            return t!=null && t.zone!=null && !t.zone.hasCity() && t.main_type!=null &&
                t.main_type.soil && !t.Type.liquid && !t.isOnFire() && !t.isTemporaryFrozen() &&
                t.burned_stages==0 && (t.top_type==null || (!t.top_type.road && !t.top_type.farm_field));
        }
        static WorldTile Site(int seed)
        {
            var rng=new Random(seed);
            WorldTile best=null;
            int score=0;
            if(MapBox.width<11 || MapBox.height<11)return null;
            for(int i=0;i<512;i++){
                int x=rng.Next(5,MapBox.width-5),y=rng.Next(5,MapBox.height-5);
                var t=World.world.GetTile(x,y);
                if(!Ground(t) || t.building!=null)continue;
                int free=0;
                for(int dx=-4;dx<=4;dx+=2)
                for(int dy=-4;dy<=4;dy+=2)
                    if(Ground(World.world.GetTile(x+dx,y+dy)))free++;
                if(free>=14 && free>score){best=t;score=free;}
                if(score==25)break;
            }
            return best;
        }

        // IDs for actors, families and subspecies are local to a planet.
        // Only portable identity fields cross the map boundary.
        internal static bool Land(Spacecraft ship,PlanetData planet)
        {
            if(planet.id!=GalaxyRuntime.LoadedPlanetId || planet.id!=ship.targetPlanetId ||
               !SpaceRules.IsLandable(planet) || ship.homePlanetId==planet.id)return false;
            string token=ship.ownerKey+"/"+ship.id;
            foreach(Kingdom k in World.world.kingdoms){
                if(k==null || k.wild || k.data==null)continue;
                string previous;
                k.data.get(ShipTag,out previous,null);
                if(previous==token)return true;
            }
            if(ship.crew==null || ship.crew.Count<SpaceRules.MinCrew)return false;
            foreach(var m in ship.crew)
                if(m==null || string.IsNullOrEmpty(m.assetId) || !AssetManager.actor_library.has(m.assetId))return false;
            var tile=Site(ship.seed+(int)(World.world.map_stats.world_time/10));
            if(tile==null)return false;
            var people=new List<Actor>();
            Kingdom colony=null;
            City city=null;
            try{
                foreach(var m in ship.crew){
                    var a=World.world.units.spawnNewUnit(m.assetId,tile,false,false,0f,null,false,true);
                    if(a==null)return false;
                    people.Add(a);
                    if(!a.isSapient() || VehicleUnits.Identify(a)!=null)return false;
                    if(!string.IsNullOrEmpty(m.name))a.setName(m.name,false);
                }
                var founder=people[0];
                colony=World.world.kingdoms.makeNewCivKingdom(founder);
                if(colony==null)return false;
                city=World.world.cities.buildNewCity(founder,tile.zone);
                if(city==null)return false;
                colony.data.set(ShipTag,token);
                foreach(var a in people)a.joinCity(city);
                city.setUnitMetas(founder);
                World.world.kingdoms.updateDirtyCities();
                string world=GalaxyCfg.English?planet.nameEn:planet.name;
                colony.setName(ship.ownerName+" · "+world,false);
                city.setName(world+(GalaxyCfg.English?" Landing":"登陆港"),false);
                var local=SpaceRuntime.EnsureProgramForKingdom(colony);
                local.motherProgram=ship.ownerKey;
                local.foundingShip=ship.id;
                local.founders=local.population=people.Count;
                local.supplyFood=people.Count*24;
                local.supplyWood=32;
                int era=Math.Min(5,Math.Max(4,ship.colonyStage));
                SpaceTech.SetStage(local,era);
                local.tier=SpaceTech.MinTierForStage(era);
                local.propulsionLevel=ship.propulsionLevel;
                try{Stockpile(city,tile);}
                catch(Exception e){GalaxyLog.Warn("landing supplies held for local storage: "+e.Message);}
                GalaxyLog.Info("colony founded "+token+" on "+planet.id+" city="+city.id+" settlers="+people.Count+" at "+tile.x+","+tile.y);
                return true;
            }catch(Exception e){
                GalaxyLog.Warn("colony landing "+ship.id+": "+e);
                return false;
            }finally{
                if(city==null)
                    foreach(var a in people)SpaceCrew.Detach(a);
            }
        }

        internal static void Stockpile(City city,WorldTile center)
        {
            if(city.storages.Count>0 || !AssetManager.buildings.has("stockpile"))return;
            var asset=AssetManager.buildings.get("stockpile");
            for(int r=4;r<=13;r++)
            for(int dx=-r;dx<=r;dx++)
            for(int dy=-r;dy<=r;dy++){
                if(Math.Max(Math.Abs(dx),Math.Abs(dy))!=r)continue;
                var t=World.world.GetTile(center.x+dx,center.y+dy);
                if(t==null || t.zone_city!=city || t.building!=null || !t.main_type.soil ||
                   !World.world.buildings.canBuildFrom(t,asset,city))continue;
                var b=World.world.buildings.addBuilding(asset,t);
                if(b==null)continue;
                b.setKingdom(city.kingdom);
                return;
            }
        }

        internal static void Supply(SpaceProgram p,Kingdom k,double now)
        {
            if(now<p.nextSupply || (p.supplyFood<=0 && p.supplyWood<=0))return;
            p.nextSupply=now+5;
            var city=k.capital??(k.cities.Count>0?k.cities[0]:null);
            if(city==null || city.storages.Count==0 || city.units.Count==0)return;
            string meal=FusionFood.Meal(city.units[0].subspecies);
            if(meal!=null && p.supplyFood>0)p.supplyFood-=Deposit(city,meal,p.supplyFood);
            if(p.supplyWood>0)p.supplyWood-=Deposit(city,"wood",p.supplyWood);
        }
        internal static int Deposit(City city,string id,int stock)
        {
            if(!AssetManager.resources.has(id))return 0;
            var item=AssetManager.resources.get(id);
            foreach(var b in city.storages){
                if(b==null || b.resources==null || !b.isUsable() || !b.hasSpaceForResource(item))continue;
                int old=b.getResourcesAmount(id);
                int amount=Math.Min(Math.Min(8,stock),Math.Min(item.storage_max,item.maximum)-old);
                if(amount<=0)continue;
                b.addResources(id,amount);
                city._storage_version++;
                return Math.Max(0,b.getResourcesAmount(id)-old);
            }
            return 0;
        }
    }
}
