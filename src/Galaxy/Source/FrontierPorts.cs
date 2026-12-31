using System;
using System.Collections.Generic;

namespace Galaxy
{
    // No City, Actor or Kingdom ever crosses the worker or planet boundary.
    internal static class FrontierPorts
    {
        internal static Kingdom Local(SpaceProgram p)
        {
            if(p==null || !p.active || p.planetId!=GalaxyRuntime.LoadedPlanetId || MapBox.instance==null)return null;
            var k=MapBox.instance.kingdoms.get(p.kingdomId);
            return k!=null && !k.wild && k.isAlive() && k.cities!=null && k.cities.Count>0?k:null;
        }
        static readonly string[] foods={"bread","meat","fish","berries","mushroom","wheat","coconut","banana","apple"};
        static string Staple(City city)
        {
            if(city.units==null || city.units.Count==0 || city.units[0]==null)return null;
            return FusionFood.Meal(city.units[0].subspecies);
        }
        static int Edible(City city)
        {
            int n=0;
            foreach(string id in foods)
                if(AssetManager.resources.has(id) && AssetManager.resources.get(id).food)n+=city.getResourcesAmount(id);
            string meal=Staple(city);
            if(meal!=null && Array.IndexOf(foods,meal)<0)n+=city.getResourcesAmount(meal);
            return n;
        }
        static int FoodFloor(City c){return Math.Max(8,(c.getPopulationPeople()+1)/2);}
        internal static void Survey(SpaceProgram p,Kingdom k)
        {
            var f=p.frontier;
            int food=0,wood=0,spare=0,capacity=0,farms=0;
            bool dietary=false;
            string meal=null;
            foreach(var city in k.cities){
                if(city==null || city.kingdom!=k)continue;
                string dish=Staple(city);
                if(dish!=null){dietary=true;meal=meal??dish;}
                int stock=Edible(city);
                food+=stock;spare+=Math.Max(0,stock-FoodFloor(city));
                wood+=IndustryState.Surplus("wood",city.getResourcesAmount("wood"));
                capacity+=city.getPopulationMaximum();
                if(city.buildings!=null)foreach(var b in city.buildings)
                    if(b!=null && b.asset!=null && b.isAlive() && b.isUsable() &&
                       (b.asset.type=="type_windmill" || b.asset.id==FusionFood.Id))farms++;
            }
            f.surveyed=true;
            f.staple=meal;f.needsFood=dietary;f.food=food;f.wood=wood;f.exportFood=spare;
            f.foodReserve=food-spare;f.localFarms=farms;f.housing=capacity;
            if(food>FrontierRelations.FoodGoal(p)/2)f.shortage=0;
        }
        internal static void SurveyWars(SpaceSave s,string planet)
        {
            var local=new List<SpaceProgram>();
            foreach(var p in s.programs)if(p.active && p.planetId==planet)local.Add(p);
            foreach(var p in local){
                var k=Local(p);
                if(k==null || !k.hasEnemies()){
                    if(p.frontier.enemies.Length>0)p.frontier.enemies=new string[0];
                    continue;
                }
                var hostile=new List<string>();
                foreach(var q in local)
                    if(q!=p && OrbitalFire.Hostile(k,Local(q)))hostile.Add(q.key);
                p.frontier.enemies=hostile.ToArray();
            }
        }
        static int Take(City city,string id,int wanted,int floor=0)
        {
            if(wanted<=0 || !AssetManager.resources.has(id))return 0;
            int before=city.getResourcesAmount(id);
            int n=Math.Min(wanted,before-floor);
            if(n<=0)return 0;
            city.takeResource(id,n);
            return Math.Max(0,Math.Min(n,before-city.getResourcesAmount(id)));
        }
        internal static int TakeFood(Kingdom k,int wanted,bool exporting)
        {
            if(wanted<=0 || k==null)return 0;
            int done=0;
            foreach(var city in k.cities){
                if(city==null || city.kingdom!=k)continue;
                int take=Math.Min(wanted-done,Edible(city)-(exporting?FoodFloor(city):0));
                if(take<=0)continue;
                foreach(string id in foods){
                    if(take<=0)break;
                    if(!AssetManager.resources.has(id) || !AssetManager.resources.get(id).food)continue;
                    int n=Take(city,id,take);done+=n;take-=n;
                }
                string meal=Staple(city);
                if(take>0 && meal!=null && Array.IndexOf(foods,meal)<0)done+=Take(city,meal,take);
                if(done>=wanted)break;
            }
            return done;
        }
        internal static Freight Withdraw(SpaceProgram p,Freight request)
        {
            if(p.planetId!=GalaxyRuntime.LoadedPlanetId)return StarFreight.WithdrawFrozen(p,request);
            var k=Local(p);
            if(k==null)return default(Freight);
            var load=Freight.Min(request,StarFreight.Available(p));
            load.food=TakeFood(k,load.food,true);
            int wood=0;
            foreach(var city in k.cities){
                if(wood>=load.wood)break;
                if(city!=null && city.kingdom==k)wood+=Take(city,"wood",load.wood-wood,8);
            }
            load.wood=wood;
            StarFreight.Debit(p,load);
            return load;
        }
        static Freight Deposit(SpaceProgram p,Kingdom k,Freight asked)
        {
            var done=default(Freight);
            foreach(var city in k.cities){
                if(city==null || city.kingdom!=k || city.storages==null || city.storages.Count==0)continue;
                string meal=Staple(city);
                if(asked.food>done.food && meal!=null)done.food+=Colonization.Deposit(city,meal,asked.food-done.food);
                if(asked.wood>done.wood)done.wood+=Colonization.Deposit(city,"wood",asked.wood-done.wood);
                if(asked.food==done.food && asked.wood==done.wood)break;
            }
            done.steel=Math.Min(asked.steel,Math.Max(0,IndustryState.Limit-p.industry.steel));
            done.parts=Math.Min(asked.parts,Math.Max(0,IndustryState.Limit-p.industry.parts));
            p.industry.steel+=done.steel;p.industry.parts+=done.parts;
            if(done.parts>0)p.industry.madeParts=true;
            return done;
        }
        internal static void Deliver(SpaceSave s,SpaceProgram q,Kingdom k,double now,List<SpaceEvent> events)
        {
            var f=q.frontier;
            if(k!=null && (f.storedFood>0 || f.storedWood>0)){
                var delivered=Deposit(q,k,new Freight(f.storedFood,f.storedWood,0,0));
                f.storedFood-=delivered.food;f.storedWood-=delivered.wood;
            }
            foreach(var r in s.freight){
                if(r.state!=Shipment.Waiting || r.to!=q.key || q.planetId!=r.destination)continue;
                if(StarFreight.Unload(s,r,q,now,asked=>k==null?StarFreight.StoreFrozen(q,asked):Deposit(q,k,asked)) && r.state==Shipment.Complete){
                    var e=SpaceRules.MakeEvent(now,"Delivered",q,null,r.destination);
                    e.craftId=r.id;e.detail=r.loaded.Units.ToString();events.Add(e);
                }
            }
        }
        internal static void Grow(SpaceProgram p,Kingdom k)
        {
            var f=p.frontier;
            if(f.birthsPending<=0 || k==null)return;
            int left=Math.Min(3,f.birthsPending);
            foreach(var city in k.cities){
                if(city==null || city.kingdom!=k || city.units.Count<2 || city.isInDanger() ||
                   city.isGettingCaptured() || city.getPopulationPeople()>=city.getPopulationMaximum())continue;
                var parent=city.units[0];
                var tile=city.getTile();
                if(tile==null || parent==null || !parent.isAlive() || !parent.isSapient() ||
                   parent.data==null || VehicleUnits.Identify(parent)!=null)continue;
                int slots=Math.Min(left,city.getPopulationMaximum()-city.getPopulationPeople());
                for(int i=0;i<slots;i++){
                    var child=World.world.units.spawnNewUnit(parent.data.asset_id,tile,false,false,0f,parent.subspecies,false,false);
                    if(child==null)break;
                    child.joinCity(city);
                    f.birthsPending--;left--;
                }
                if(left<=0)break;
            }
        }
    }
}
