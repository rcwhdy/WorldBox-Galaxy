using System;
using System.Collections.Generic;

namespace Galaxy
{
    // This layer owns the manifest. The native inventory adapter owns actual
    // withdrawals. Both are committed on the main thread, after the parallel join.
    internal static class StarFreight
    {
        internal const double ApproachSeconds=12;
        internal const string Supply="supply",Industry="industry",Relief="relief";
        internal static Shipment Find(SpaceSave s,string id)
        {return s.freight.Find(x=>x.id==id);}
        internal static Freight Incoming(SpaceSave s,string key)
        {
            var all=default(Freight);
            foreach(var r in s.freight)if(r.Open && r.to==key)all+=r.remaining;
            return all;
        }
        internal static bool HasTrip(SpaceSave s,string from,string to)
        {
            foreach(var r in s.freight)
                if(r.from==from && r.to==to && r.Open)return true;
            return false;
        }
        internal static Freight Available(SpaceProgram p)
        {
            var f=p.frontier;
            return new Freight(f.exportFood,p.remote==null?f.wood:p.remote.wood,
                p.industry.steel-4,p.industry.parts-3).Positive();
        }
        internal static Freight Quote(SpaceSave s,SpaceProgram p,SpaceProgram q,string plan,bool automatic)
        {
            if(p==null || q==null)return default(Freight);
            var capacity=plan==Industry?new Freight(0,0,24,12):
                plan==Relief?new Freight(80,0,0,0):new Freight(60,20,0,0);
            if(!q.frontier.needsFood)capacity.food=0;
            var incoming=Incoming(s,q.key);
            var limit=new Freight(180,80,IndustryState.Limit-q.industry.steel,IndustryState.Limit-q.industry.parts);
            if(automatic){
                limit.food=FrontierRelations.FoodGoal(q)-q.frontier.food-q.supplyFood;
                limit.wood=28-q.frontier.wood-q.supplyWood;
                limit.parts=Math.Min(limit.parts,30-q.industry.parts);
                limit.steel=Math.Min(limit.steel,50-q.industry.steel);
            }
            return Freight.Min(Available(p),Freight.Min(capacity,(limit-incoming).Positive()));
        }

        internal static int Fuel(PlanetData a,PlanetData b)
        {return LaunchDepot.Cost(SpacecraftKind.Freighter,a,b);}
        internal static int Gas(PlanetData a,PlanetData b)
        {return StarAtlas.Crossing(a.id,b.id)?3:0;}
        internal static string RouteError(SpaceSave s,SpaceProgram p,SpaceProgram q,PlanetData a,PlanetData b,int limit)
        {
            if(p==null || q==null || a==null || b==null || p.planetId!=a.id || q.planetId!=b.id ||
               !p.active || !q.active || a.id==b.id || p==q)return "destination";
            if(!FrontierRelations.Trade(s,p,q))return "treaty";
            if(HasTrip(s,p.key,q.key))return "duplicate";
            if(FleetRules.Blockaded(s,p))return "blockade";
            if(SpaceTech.Stage(p)<4)return "orbital";
            if(p.baseStatus!=SpaceBaseStatus.Operational)return "base";
            if(!SpaceRules.CanReach(p,a,b))return "drive";
            if(p.gasStockpile<Gas(a,b))return "gas";
            if(p.depot.rockets<1 || p.depot.propellant<Fuel(a,b))return "fuel";
            if(SpaceRules.ActiveCraftCount(s)>=limit)return "limit";
            return null;
        }

        internal static Spacecraft CreateShip(SpaceSave s,SpaceProgram p,string kind,string dest,double now)
        {
            string id;
            do{id="sc"+s.nextObjectId++;}while(s.craft.Exists(x=>x.id==id) || s.freight.Exists(x=>x.id==id));
            int salt=s.nextObjectId;
            return new Spacecraft{id=id,name=p.name+" · "+id,kind=kind,mission=kind,
                ownerKey=p.key,ownerName=p.name,ownerColorHex=p.colorHex,homePlanetId=p.planetId,
                targetPlanetId=dest,originPort=p.planetId,frontierShip=true,phase=SpacecraftPhase.Launching,
                launchClock=now,orbitInsertionClock=now+SpaceRules.LaunchAnimationSeconds,
                launchBaseBuildingId=p.baseBuildingId,launchCityName=p.baseCityName,launchSite=p.baseTile,
                propulsionLevel=p.propulsionLevel,orbitRadius=1.66,orbitPeriod=18,
                seed=unchecked((int)(SpaceRules.Random01(s.seed,p.key,salt,kind,5)*1000000)),
                orbitPhase=SpaceRules.Random01(s.seed,p.key,salt,kind,6)*Math.PI*2,
                inclination=9+26*SpaceRules.Random01(s.seed,p.key,salt,kind,7)};
        }

        internal static string Dispatch(SpaceSave s,SpaceProgram p,SpaceProgram q,PlanetData a,PlanetData b,
            string plan,bool auto,double now,int limit,Func<SpaceProgram,Freight,Freight> withdraw,out Spacecraft ship)
        {
            ship=null;
            var reason=RouteError(s,p,q,a,b,limit);
            if(reason!=null)return reason;
            var requested=Quote(s,p,q,plan,auto);
            if(requested.Units==0 || (auto && requested.Units<4))return "empty";
            int fuel=Fuel(a,b),gas=Gas(a,b);
            var c=CreateShip(s,p,SpacecraftKind.Freighter,b.id,now);
            c.recipient=q.key;c.launchFuel=fuel;
            c.arriveClock=c.orbitInsertionClock+Math.Max(5,SpaceRules.TransferYears(a,b,p.propulsionLevel,false)*60);
            c.clearanceClock=c.arriveClock+ApproachSeconds;
            var record=new Shipment{id=c.id,from=p.key,to=q.key,source=a.id,destination=b.id,departed=now,
                automatic=auto,arrival=c.arriveClock,state=Shipment.Transit};
            // All route checks and allocations precede the only inventory mutation.
            // A partial native withdrawal is a smaller cargo, never a fictitious shipment.
            if(!p.depot.Spend(fuel))return "fuel";
            Freight cargo;
            try{cargo=withdraw(p,requested);}
            catch{p.depot.Refund(fuel);throw;}
            if(cargo.Units<=0){p.depot.Refund(fuel);return "empty";}
            p.gasStockpile-=gas;
            record.loaded=record.remaining=cargo;
            s.freight.Add(record);s.craft.Add(c);ship=c;
            p.frontier.sent+=cargo.Units;
            p.frontier.nextDispatch=now+45;
            return null;
        }
        internal static Freight WithdrawFrozen(SpaceProgram p,Freight request)
        {
            if(p.remote==null)return default(Freight);
            var load=Freight.Min(request.Positive(),Available(p));
            p.remote.wood-=load.wood;p.remote.usedWood+=load.wood;
            p.remote.usedFood+=load.food;
            Debit(p,load);
            return load;
        }
        internal static Freight StoreFrozen(SpaceProgram p,Freight request)
        {
            var f=p.frontier;
            var r=p.remote;
            if(r==null || !f.surveyed)return default(Freight);
            var room=new Freight(f.needsFood?Math.Max(180,FrontierRelations.FoodGoal(p))-f.food:0,
                100-r.wood,IndustryState.Limit-p.industry.steel,IndustryState.Limit-p.industry.parts);
            var received=Freight.Min(request.Positive(),room.Positive());
            f.food+=received.food;
            r.wood+=received.wood; f.wood=r.wood;
            r.receivedFood+=received.food; r.receivedWood+=received.wood;
            f.exportFood=Math.Max(0,f.food-f.foodReserve);
            if(!FrontierRelations.Hungry(p))f.shortage=0;
            p.industry.steel+=received.steel;p.industry.parts+=received.parts;
            if(received.parts>0)p.industry.madeParts=true;
            return received;
        }
        internal static void Debit(SpaceProgram p,Freight load)
        {
            p.frontier.food=Math.Max(0,p.frontier.food-load.food);
            p.frontier.exportFood=Math.Max(0,p.frontier.exportFood-load.food);
            p.frontier.wood=Math.Max(0,p.frontier.wood-load.wood);
            p.industry.steel-=load.steel;p.industry.parts-=load.parts;
        }
        internal static bool Unload(SpaceSave s,Shipment r,SpaceProgram q,double now,Func<Freight,Freight> deposit)
        {
            if(r.state!=Shipment.Waiting || q==null || !q.active || q.key!=r.to || q.planetId!=r.destination)return false;
            var arrived=deposit(r.remaining);
            if(arrived.Units==0)return false;
            if(!arrived.Valid || !(r.remaining-arrived).Valid)throw new InvalidOperationException("Invalid receipt "+r.id);
            r.Deliver(arrived,now);
            q.frontier.received+=arrived.Units;
            if(r.from==q.motherProgram){
                q.frontier.lastAid=now;
                q.frontier.loyalty=FrontierData.Percent(q.frontier.loyalty+arrived.Units*.08);
            }
            if(r.state==Shipment.Complete){
                var contact=FrontierRelations.Get(s,r.from,r.to);
                if(contact!=null)contact.deliveries++;
                q.frontier.commerce++;
            }
            return true;
        }
        internal static string AutoPlan(SpaceSave s,SpaceProgram from,SpaceProgram to,double now)
        {
            if(!from.frontier.automatic || !to.frontier.automatic || now<from.frontier.nextDispatch ||
                !FrontierRelations.Trade(s,from,to) || HasTrip(s,from.key,to.key))return null;
            if(!to.frontier.surveyed)return null;
            var pending=Incoming(s,to.key);
            if(to.frontier.needsFood && to.frontier.food+to.supplyFood+pending.food<FrontierRelations.FoodGoal(to)/2 ||
                to.frontier.wood+to.supplyWood+pending.wood<8)
            {
                if(Quote(s,from,to,Supply,true).Units>=4)return Supply;
            }
            if(((from.motherProgram==to.key && FrontierRelations.Dependent(from)) || FrontierRelations.Get(s,from.key,to.key)?.status==StarContact.Trade) &&
               !FrontierRelations.Hungry(from) &&
               (from.industry.steel>=(from.frontier.policy=="tribute"?14:24) ||
                from.industry.parts>=(from.frontier.policy=="tribute"?9:15)) &&
               Quote(s,from,to,Industry,true).Units>=8)return Industry;
            return null;
        }
    }
}
