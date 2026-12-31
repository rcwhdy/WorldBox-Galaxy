using System;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class Expedition
    {
        const string Token="galaxy_landing_order";
        internal static string Validate(SpaceSave s,SpaceProgram from,SpaceProgram enemy,PlanetData home,PlanetData planet,int limit)
        {
            if(from==null || enemy==null || !from.active || !enemy.active || home==null || planet==null ||
               home.id==planet.id || !SpaceRules.IsLandable(planet))return "destination";
            if(!FrontierRelations.Enemies(s,from,enemy))return "war";
            if(!SpaceRules.CanReach(from,home,planet))return "drive";
            if(SpaceTech.Stage(from)<4 || !from.stationBuilt)return "station";
            if(from.baseStatus!=SpaceBaseStatus.Operational)return "base";
            if(FleetRules.Blockaded(s,from))return "blockade";
            if(!FleetRules.HoldsOrbit(s,from.key,enemy.planetId))return "siege";
            if(s.landings.Exists(r=>r.from==from.key && r.to==enemy.key && (r.stage==LandingOrder.Enroute ||
                r.stage==LandingOrder.Holding || r.stage==LandingOrder.Ready)))return "duplicate";
            if(SpaceRules.ActiveCraftCount(s)>=limit)return "limit";
            return null;
        }

        internal static string Launch(SpaceProgram from,SpaceProgram enemy,double now,out Spacecraft ship)
        {
            ship=null;
            var s=SpaceRuntime.Data;
            if(from==null || from.planetId!=GalaxyRuntime.LoadedPlanetId)return "load";
            var home=GalaxyRuntime.LoadedPlanet;
            var planet=enemy==null?null:GalaxyRuntime.GetPlanet(enemy.planetId);
            string error=Validate(s,from,enemy,home,planet,SpaceRuntime.Tuning().ObjectLimit);
            if(error!=null)return error;
            var k=FrontierPorts.Local(from);
            if(k==null)return "owner";
            var candidates=new List<Actor>();
            foreach(var city in k.cities)
            {
                if(city==null || city.kingdom!=k || city.isGettingCaptured() || city.isInDanger())continue;
                var available=SpaceCrew.Eligible(city,from);
                available.RemoveAll(a=>!a.isSapient() || VehicleUnits.Identify(a)!=null);
                available.Sort((a,b)=>b.isWarrior().CompareTo(a.isWarrior()));
                int count=Math.Min(available.Count,Math.Max(0,city.getPopulationPeople()-3));
                for(int j=0;j<count && candidates.Count<8;j++)candidates.Add(available[j]);
                if(candidates.Count==8)break;
            }
            if(candidates.Count<3)return "troops";
            var c=StarFreight.CreateShip(s,from,SpacecraftKind.Lander,planet.id,now);
            foreach(var a in candidates){
                var m=SpaceCrew.Capture(a);
                if(m==null)return "troops";
                c.crew.Add(m);
            }
            int gas=StarFreight.Gas(home,planet);
            c.launchFuel=4+StarFreight.Fuel(home,planet);
            var bill=FleetRules.Cost(c.kind);
            c.crewed=true;c.recipient=enemy.key;
            c.arriveClock=c.orbitInsertionClock+Math.Max(6,SpaceRules.TransferYears(home,planet,from.propulsionLevel,true)*60);
            c.clearanceClock=c.arriveClock+12;
            var order=new LandingOrder{id="ld"+s.nextObjectId++,from=from.key,to=enemy.key,
                destination=enemy.planetId,ship=c.id,clock=now,landAfter=c.clearanceClock};
            if(!FleetRules.Pay(from,bill,c.launchFuel,gas))return "dock";
            s.craft.Add(c);s.landings.Add(order);
            SpaceRuntime.MarkDirty();
            // Stage the manifest before any removals, just like a crewed launch.
            bool ok=SpaceRuntime.SaveIfDirty(true);
            if(ok)foreach(var a in candidates)if(!SpaceCrew.Detach(a)){ok=false;break;}
            if(!ok){
                foreach(var m in c.crew)if(!SpaceCrew.IsOnMap(m.actorId)){
                    string detail;SpaceCrew.Restore(m,from,out detail);
                }
                s.landings.Remove(order);s.craft.Remove(c);FleetRules.Refund(from,bill,c.launchFuel,gas);
                SpaceRuntime.MarkDirty();SpaceRuntime.SaveIfDirty(true);
                return "save";
            }
            ship=c;return null;
        }

        static WorldTile LandingTile(Spacecraft c,Kingdom enemy,int attempt)
        {
            var capital=enemy.capital??enemy.cities[0];
            var center=capital.getTile();
            if(center==null)return null;
            var rng=new Random(unchecked(c.seed+attempt*1093));
            WorldTile best=null;
            double score=double.MaxValue;
            // Use the same island whenever possible so the native army can march.
            for(int j=0;j<1100;j++){
                int x=rng.Next(3,MapBox.width-3),y=rng.Next(3,MapBox.height-3);
                var t=World.world.GetTile(x,y);
                if(t==null || !t.isSameIsland(center) || t.zone==null || t.zone.hasCity() || t.building!=null ||
                   t.main_type==null || !t.main_type.soil || t.Type.liquid || t.isOnFire() || t.isTemporaryFrozen())continue;
                double d=(x-center.x)*(x-center.x)+(y-center.y)*(y-center.y);
                if(d<score){score=d;best=t;}
            }
            return best;
        }

        static bool Place(Spacecraft c,LandingOrder order,Kingdom enemy)
        {
            string key=c.ownerKey+"/"+order.id;
            foreach(var k in World.world.kingdoms){
                if(k==null || k.wild || k.data==null)continue;
                string marker;k.data.get(Token,out marker,null);
                if(marker==key){order.beachhead=k.id;return true;}
            }
            if(c.crew==null || c.crew.Count==0)return false;
            var source=SpaceRuntime.FindProgram(c.ownerKey);
            if(source==null || !source.active)return false;
            // Reinforcements join a friendly colony rather than cloning a beachhead.
            City town=null;
            foreach(var p in SpaceRuntime.Data.programs){
                if(p.planetId!=order.destination || !p.active || p.key==order.to ||
                   !FrontierRelations.Family(source,p))continue;
                var ally=FrontierPorts.Local(p);
                if(ally==null || ally.capital==null || ally.isInWarOnSameSide(enemy) ||
                   ally.capital.getTile()==null || (enemy.capital!=null && !ally.capital.getTile().isSameIsland(enemy.capital.getTile())))continue;
                town=ally.capital;break;
            }
            var tile=town==null?LandingTile(c,enemy,order.attempts):town.getTile();
            if(tile==null)return false;
            foreach(var m in c.crew)
                if(m==null || string.IsNullOrEmpty(m.assetId) || !AssetManager.actor_library.has(m.assetId))return false;
            var landed=new List<Actor>();
            bool accepted=false;
            try{
                foreach(var m in c.crew){
                    var unit=World.world.units.spawnNewUnit(m.assetId,tile,false,false,0f,null,false,true);
                    if(unit==null)return false;
                    landed.Add(unit);
                    if(!unit.isSapient() || VehicleUnits.Identify(unit)!=null)return false;
                    if(!string.IsNullOrEmpty(m.name))unit.setName(m.name,false);
                }
                var founder=landed[0];
                bool newCity=town==null;
                var ally=newCity?World.world.kingdoms.makeNewCivKingdom(founder):town.kingdom;
                if(ally==null || ally==enemy)return false;
                if(newCity){
                    town=World.world.cities.buildNewCity(founder,tile.zone);
                    if(town==null)return false;
                    town.setName(GalaxyCfg.English?"Landing zone":"登陆前哨",false);
                    ally.setName(c.ownerName+(GalaxyCfg.English?" Expedition":"远征军"),false);
                }
                foreach(var unit in landed)unit.joinCity(town);
                if(newCity){
                    town.setUnitMetas(founder);
                    World.world.kingdoms.updateDirtyCities();
                    var colony=SpaceRuntime.EnsureProgramForKingdom(ally);
                    colony.motherProgram=c.ownerKey;colony.foundingShip=c.id;
                    colony.founders=colony.population=landed.Count;
                    colony.supplyFood=landed.Count*12;colony.supplyWood=20;
                    SpaceTech.SetStage(colony,4);
                    colony.tier=SpaceTech.MinTierForStage(4);
                    colony.propulsionLevel=c.propulsionLevel;
                    Colonization.Stockpile(town,tile);
                }
                ally.data.set(Token,key);
                order.beachhead=ally.id;order.deployed=landed.Count;accepted=true;
                if(World.world.wars.getWar(ally,enemy,false)==null)
                    World.world.wars.newWar(ally,enemy,WarTypeLibrary.whisper_of_war);
                foreach(var a in landed){
                    if(a.isCityLeader() || a.isKing())continue;
                    a.setProfession(UnitProfession.Warrior);
                    if(town.army==null)World.world.armies.newArmy(a,town);
                    if(a.army==null && town.army!=null)a.setArmy(town.army);
                }
                return true;
            }catch(Exception e){
                GalaxyLog.Warn("Expedition "+order.id+" "+e.Message);
                return accepted;
            }finally{
                if(!accepted)foreach(var unit in landed)SpaceCrew.Detach(unit);
            }
        }

        internal static void Resolve(SpaceSave save,string loaded,double now,List<SpaceEvent> events)
        {
            foreach(var order in save.landings){
                if(order.stage!=LandingOrder.Ready || order.destination!=loaded || now<order.deadline)continue;
                var c=save.craft.Find(x=>x.id==order.ship);
                if(c==null){order.stage=LandingOrder.Failed;continue;}
                var q=FrontierRelations.Find(save,order.to);
                var p=FrontierRelations.Find(save,order.from);
                var target=FrontierPorts.Local(q);
                if(target==null || !FrontierRelations.Enemies(save,p,q) ||
                    !FleetRules.HoldsOrbit(save,c.ownerKey,c.targetPlanetId) || order.attempts>=5){
                    order.Withdraw(c,now);
                    events.Add(SpaceRules.MakeEvent(now,"Withdrawal",p,c,loaded));
                    continue;
                }
                order.deadline=now+12;
                order.attempts++;
                SpaceRuntime.MarkDirty();
                if(!Place(c,order,target))continue;
                order.stage=LandingOrder.Landed;
                c.crew.Clear();c.crewRestored=true;
                save.craft.Remove(c);
                var msg=SpaceRules.MakeEvent(now,"Beachhead",p,c,loaded);
                msg.detail=order.deployed.ToString();events.Add(msg);
            }
        }
    }
}
