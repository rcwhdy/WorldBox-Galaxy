using System;
using System.Collections.Generic;

namespace Galaxy
{
    public static partial class SpaceRuntime
    {
        static void Orphaned(Spacecraft c,double now)
        {
            if(c.kind==SpacecraftKind.Freighter)StarFreight.Find(Data,c.id)?.Lose(now);
            if(c.kind==SpacecraftKind.Lander){
                var landing=Data.landings.Find(x=>x.ship==c.id);
                if(landing!=null)landing.stage=LandingOrder.Failed;
            }
            c.groupId=null;
        }

        static void LaunchReport(SpaceProgram p,Spacecraft ship,double now,List<SpaceEvent> events)
        {
            events.Add(SpaceRules.MakeEvent(now,"LaunchStart",p,ship,ship.targetPlanetId));
            if(p.planetId==GalaxyRuntime.LoadedPlanetId)SpaceMapFx.PlayLaunch(ship);
            MarkDirty();
        }

        internal static string Issue(string action,SpaceProgram p,SpaceProgram q,NavalGroup group,string value=null)
        {
            if(!Enabled || Data==null || UnsupportedSchema || PlanetSwitcher.Switching || p==null ||
                !p.active || !Data.programs.Contains(p))return "owner";
            if(q!=null && (!q.active || !Data.programs.Contains(q)))return "destination";
            var now=GalaxyRuntime.Save.galaxyClock;
            var limit=Tuning().ObjectLimit;
            string error=null;
            Spacecraft ship=null;
            var events=new List<SpaceEvent>();
            var state=p.frontier;
            switch(action){
                case "automatic": state.automatic=!state.automatic;break;
                case "patrol": state.patrol=!state.patrol;break;
                case "policy":
                    if(!FrontierRelations.Dependent(p))return "colony";
                    state.policy=state.policy=="balanced"?"charter":state.policy=="charter"?"tribute":"balanced";
                    break;
                case "independent":
                    if(!FrontierRelations.Dependent(p))return "colony";
                    FrontierRelations.Emancipate(Data,p,false,now);
                    events.Add(SpaceRules.MakeEvent(now,"Independent",p,null,p.planetId));
                    break;
                case "contact":
                    if(q==null || p==q || p.planetId==q.planetId)return "destination";
                    if(!FrontierRelations.Discover(Data,p,q,now))return "probe";
                    events.Add(SpaceRules.MakeEvent(now,"FirstContact",p,null,q.planetId));
                    break;
                case "treaty":
                    if(q==null || p==q || p.planetId==q.planetId)return "destination";
                    if(FrontierRelations.Family(p,q))return "family";
                    if(FrontierRelations.Get(Data,p.key,q.key)==null &&
                       !FrontierRelations.Discover(Data,p,q,now))return "probe";
                    if(value!=StarContact.Peace && value!=StarContact.Trade && value!=StarContact.War)return "order";
                    if(value==StarContact.Trade && FrontierRelations.Enemies(Data,p,q))return "warFirst";
                    FrontierRelations.Set(Data,p.key,q.key,value,now);
                    var change=SpaceRules.MakeEvent(now,value==StarContact.War?"StarWar":value==StarContact.Trade?
                        "TradePact":"Truce",p,null,q.planetId);
                    change.detail=q.name;events.Add(change);
                    break;
                case "freight":
                    if(value!=StarFreight.Supply && value!=StarFreight.Industry && value!=StarFreight.Relief)return "order";
                    error=StarFreight.Dispatch(Data,p,q,GalaxyRuntime.GetPlanet(p.planetId),
                        q==null?null:GalaxyRuntime.GetPlanet(q.planetId),value,false,now,limit,FrontierPorts.Withdraw,out ship);
                    break;
                case "commission":
                    error=FleetRules.Commission(Data,p,value,group?.id,limit,now,out ship);
                    break;
                case "fleet":
                    error=FleetRules.Command(Data,GalaxyRuntime.Save,p,group,q,value,now);
                    if(error==null){
                        group.manual=value!=NavalGroup.Recall;
                        var move=SpaceRules.MakeEvent(now,"Maneuver",p,null,group.target??group.planet);
                        move.detail=group.name;events.Add(move);
                    }
                    break;
                case "battery": error=FleetRules.Battery(p);break;
                case "landing":
                    error=Expedition.Launch(p,q,now,out ship);
                    if(error==null)p.frontier.nextLanding=now+240;
                    break;
                default:return "order";
            }
            if(error!=null)return error;
            if(ship!=null)LaunchReport(p,ship,now,events);
            MarkDirty();Version++;
            PublishEvents(events,Tuning());
            SaveIfDirty(false);
            return null;
        }

        static void AdvanceFrontier(string loaded,double now,double dt)
        {
            var events=new List<SpaceEvent>();
            if(dt>0 && (Data.craft.Count>0 || Data.groups.Count>0))
                new FrontierClock(Data,AtWar,c=>OrbitalFire.Ready(c,FindProgram(c.ownerKey)),
                    c=>Reentry.Begin(Data,c),events).Advance(now,dt);
            if(Data.landings.Count>0)Expedition.Resolve(Data,loaded,now,events);
            if(dt>0 && (now>=Data.nextFrontierSurvey || now+6<Data.nextFrontierSurvey)){
                Data.nextFrontierSurvey=now+4;
                ReviewFrontier(now,events);
            }
            if(events.Count>0)PublishEvents(events,Tuning());
        }

        static void ReviewFrontier(double now,List<SpaceEvent> events)
        {
            foreach(var r in Data.freight){
                if(!r.Open)continue;
                var receiver=FindProgram(r.to);
                if(r.state==Shipment.Waiting){
                    if(receiver==null || !receiver.active || receiver.planetId!=r.destination)r.Lose(now);
                }else if(!Data.craft.Exists(c=>c.id==r.id && c.phase!=SpacecraftPhase.Derelict))r.Lose(now);
            }
            int limit=Tuning().ObjectLimit;
            var live=new List<SpaceProgram>();
            foreach(var p in Data.programs){
                if(p==null || !p.active)continue;
                if(p.remote!=null && p.planetId!=GalaxyRuntime.LoadedPlanetId)
                    FrontierPorts.Deliver(Data,p,null,now,events);
                var result=FrontierRelations.Govern(Data,p,now);
                if(result!=null)events.Add(SpaceRules.MakeEvent(now,result,p,null,p.planetId));
                live.Add(p);
            }
            // Only programs that have actually visited another planet can initiate contact.
            foreach(var p in live){
                if(p.probed.Count==0 && p.landed.Count==0 && !FrontierRelations.Dependent(p))continue;
                foreach(var q in live){
                    if(q==p || p.planetId==q.planetId)continue;
                    if(!p.probed.Contains(q.planetId) && !p.landed.Contains(q.planetId) && !FrontierRelations.Family(p,q))continue;
                    if(!FrontierRelations.Discover(Data,p,q,now))continue;
                    var contact=SpaceRules.MakeEvent(now,"FirstContact",p,null,q.planetId);
                    contact.detail=q.name;events.Add(contact);
                }
            }
            foreach(var pair in Data.contacts){
                if(pair.status!=StarContact.Open || now-pair.since<60)continue;
                var a=FindProgram(pair.a);var b=FindProgram(pair.b);
                if(a==null || b==null || !a.active || !b.active || FrontierRelations.Family(a,b) ||
                    !a.frontier.automatic || !b.frontier.automatic || FrontierRelations.Enemies(Data,a,b))continue;
                pair.status=StarContact.Trade;pair.since=now;
                var pact=SpaceRules.MakeEvent(now,"TradePact",a,null,b.planetId);
                pact.detail=b.name;events.Add(pact);
            }
            foreach(var p in live){
                if(SpaceTech.Stage(p)<4)continue;
                var f=p.frontier;
                if(f.automatic && now>=f.nextDispatch && p.depot.rockets>0 &&
                   (p.depot.rockets>1 || string.IsNullOrEmpty(p.pendingMission)))
                    SupplyPartner(p,live,now,limit,events);
                if(f.patrol && f.nextStrategy<=now){
                    f.nextStrategy=now+15;
                    ManageNavy(p,live,now,limit,events);
                }
            }
            FrontierData.Prune(Data);
            MarkDirty();
        }
        static void SupplyPartner(SpaceProgram p,List<SpaceProgram> live,double now,int limit,List<SpaceEvent> events)
        {
            var a=GalaxyRuntime.GetPlanet(p.planetId);
            SpaceProgram best=null;
            string plan=null;
            int score=-1;
            foreach(var q in live){
                if(q==p || p.planetId==q.planetId)continue;
                string job=StarFreight.AutoPlan(Data,p,q,now);
                if(job==null || StarFreight.RouteError(Data,p,q,a,GalaxyRuntime.GetPlanet(q.planetId),limit)!=null)continue;
                int rank=(FrontierRelations.Hungry(q)?100:0)+(q.motherProgram==p.key?20:0)+
                    (p.frontier.policy=="tribute" && p.motherProgram==q.key?35:0)+Math.Min(15,q.frontier.shortage);
                if(rank>score){best=q;plan=job;score=rank;}
            }
            if(best==null)return;
            Spacecraft ship;
            if(StarFreight.Dispatch(Data,p,best,a,GalaxyRuntime.GetPlanet(best.planetId),plan,true,now,limit,
                FrontierPorts.Withdraw,out ship)==null)LaunchReport(p,ship,now,events);
        }

        static void ManageNavy(SpaceProgram p,List<SpaceProgram> live,double now,int limit,List<SpaceEvent> events)
        {
            SpaceProgram rival=null,escort=null;
            bool war=p.frontier.enemies.Length>0;
            foreach(var other in live){
                if(p.planetId==other.planetId)continue;
                if(FrontierRelations.Enemies(Data,p,other)){
                    war=true;
                    if(rival==null || other.frontier.defence<rival.frontier.defence)rival=other;
                }else if(FrontierRelations.Trade(Data,p,other) && (other.motherProgram==p.key ||
                    StarFreight.HasTrip(Data,p.key,other.key)))escort=other;
            }
            var f=p.frontier;
            bool danger=FleetRules.Blockaded(Data,p);
            if((war || danger) && f.defence<(danger?3:1))FleetRules.Battery(p);
            var groups=Data.groups.FindAll(g=>g.owner==p.key);
            int total=0;
            NavalGroup yard=null;
            foreach(var g in groups){
                int n=FleetRules.Count(Data,g);
                total+=n;
                if(g.target!=null || n==0 || g.manual)continue;
                if(g.planet==p.planetId && n<FleetRules.MaxGroupSize)yard=g;
                var dest=FindProgram(g.enemy);
                if(g.planet!=p.planetId){
                    if(danger || dest==null || !dest.active ||
                       (g.order==NavalGroup.Blockade?!FrontierRelations.Enemies(Data,p,dest):!FrontierRelations.Trade(Data,p,dest)))
                        FleetRules.Command(Data,GalaxyRuntime.Save,p,g,null,NavalGroup.Recall,now);
                    else if(g.order==NavalGroup.Blockade && now>=f.nextLanding && p.population>=40 &&
                        p.planetId==GalaxyRuntime.LoadedPlanetId){
                        f.nextLanding=now+180;
                        Spacecraft lander;
                        if(Expedition.Launch(p,dest,now,out lander)==null)LaunchReport(p,lander,now,events);
                    }
                }else if(!danger && n>=2 && rival!=null)
                    FleetRules.Command(Data,GalaxyRuntime.Save,p,g,rival,NavalGroup.Blockade,now);
                else if(!war && escort!=null && n>=2)
                    FleetRules.Command(Data,GalaxyRuntime.Save,p,g,escort,NavalGroup.Escort,now);
            }
            int desired=war?5:escort!=null?2:p.stationBuilt?1:0;
            if(total>=desired || f.nextNaval>now || p.depot.rockets<1 || !string.IsNullOrEmpty(p.pendingMission) &&
               p.depot.rockets==1 || p.industry.parts<7 || p.industry.steel<12)return;
            f.nextNaval=now+30;
            string kind=SpacecraftKind.Frigate;
            if(total>=2 && SpaceTech.Stage(p)>=5 && p.stationBuilt && p.industry.parts>=20 &&
                p.industry.steel>=35)kind=SpacecraftKind.Battleship;
            else if(total>=1 && p.stationBuilt && p.industry.parts>=13 && p.industry.steel>=20)kind=SpacecraftKind.Cruiser;
            Spacecraft ship;
            if(FleetRules.Commission(Data,p,kind,yard?.id,limit,now,out ship)==null)LaunchReport(p,ship,now,events);
        }
    }
}

