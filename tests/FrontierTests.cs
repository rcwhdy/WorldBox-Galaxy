using Galaxy;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

static class FrontierTests
{
    static void Check(bool v,string note){if(!v)throw new Exception("3.0 "+note);}
    static SpaceProgram Nation(string planet,long id,string parent=null)
    {
        var p=new SpaceProgram{key=planet+":"+id,kingdomId=id,planetId=planet,motherProgram=parent,
            name=planet+id,population=55,cities=1,propulsionLevel=3,tier=4,stationBuilt=true,
            baseStatus=SpaceBaseStatus.Operational,gasStockpile=15,remote=new RemoteIndustry{wood=70}};
        SpaceTech.SetStage(p,5);
        p.frontier.food=185;p.frontier.exportFood=125;p.frontier.foodReserve=60;
        p.frontier.wood=70;p.frontier.housing=72;p.frontier.surveyed=true;
        p.industry.steel=125;p.industry.parts=86;p.depot.rockets=3;p.depot.propellant=36;
        return p;
    }
    static SpaceSave Reload(SpaceSave s){
        string raw=JsonConvert.SerializeObject(s);
        var copy=JsonConvert.DeserializeObject<SpaceSave>(raw);
        SpaceJson.Normalize(copy);return copy;
    }
    static FrontierClock Clock(SpaceSave s,List<SpaceEvent> events,List<string> fallen)
    {
        return new FrontierClock(s,(a,b)=>FrontierRelations.Enemies(s,FrontierRelations.Find(s,a.ownerKey),
            FrontierRelations.Find(s,b.ownerKey)),x=>false,x=>fallen.Add(x.id),events);
    }
    static void VerifyStock()
    {
        var g=SolarSystemPreset.Create(999,5);
        var s=new SpaceSave{seed=999};
        var a=Nation("earth",7);var b=Nation("moon",7,a.key);
        var home=g.planets.Find(x=>x.id=="earth");var moon=g.planets.Find(x=>x.id=="moon");
        s.programs.Add(a);s.programs.Add(b);b.frontier.food=b.frontier.wood=b.remote.wood=0;
        b.frontier.exportFood=0;b.industry.parts=b.industry.steel=0;
        Check(FrontierRelations.Discover(s,a,b,0),"family contact");
        Check(StarFreight.AutoPlan(s,a,b,0)==StarFreight.Supply,"colony request");
        var before=JsonConvert.SerializeObject(a);
        string error=StarFreight.Dispatch(s,a,b,home,moon,StarFreight.Supply,true,0,1,(p,r)=>default,out var ship);
        Check(error=="empty" && ship==null && before==JsonConvert.SerializeObject(a) && s.freight.Count==0,"empty refund");
        error=StarFreight.Dispatch(s,a,b,home,moon,StarFreight.Supply,true,0,5,StarFreight.WithdrawFrozen,out ship);
        Check(error==null && ship!=null && s.freight.Count==1 && a.depot.rockets==2,"dispatch");
        string id=ship.id;
        var r=StarFreight.Find(s,id);
        Check(r.Conserved && r.loaded.Equals(new Freight(60,20,0,0)),"manifest");
        Check(a.remote.wood==50 && a.remote.usedWood==20 && a.frontier.food==125 && a.remote.usedFood==60,"debit exactly");
        Check(StarFreight.HasTrip(s,a.key,b.key) && StarFreight.AutoPlan(s,a,b,150)==null,"duplicate dispatch");
        var events=new List<SpaceEvent>();var fallen=new List<string>();
        var clock=Clock(s,events,fallen);
        clock.Advance(4,4);
        Check(ship.phase==SpacecraftPhase.Transfer,"launch transition");
        clock.Advance(44,0);Check(s.frontierClock==4,"pause");
        double when=ship.clearanceClock;
        s=Reload(s);a=s.programs[0];b=s.programs[1];r=s.freight[0];
        clock=Clock(s,events,fallen);clock.Advance(when,when-4);
        Check(r.state==Shipment.Waiting && s.craft.Count==0 && r.Conserved,"accelerated arrival");
        Check(StarFreight.HasTrip(s,a.key,b.key),"warehouse queue");
        clock.Advance(when,when-4);
        Check(events.Count(x=>x.type=="Docked")==1,"idempotent docking");
        Check(StarFreight.Unload(s,r,b,when,x=>new Freight(7,8,0,0)) && r.Conserved && r.state==Shipment.Waiting,"partial");
        s=Reload(s);a=s.programs[0];b=s.programs[1];r=s.freight[0];
        Check(StarFreight.Unload(s,r,b,when,x=>StarFreight.StoreFrozen(b,x)),"unload frozen");
        Check(r.state==Shipment.Complete && r.Conserved && b.remote.wood==12 && b.frontier.food==53 &&
            b.remote.receivedFood==53 && b.remote.receivedWood==12 && b.frontier.received==80,"frozen receipts");
        Check(!StarFreight.Unload(s,r,b,when,x=>x) && b.frontier.received==80,"no duplicate credits");
        FrontierRelations.RemoteLife(b,30);
        Check(b.frontier.food==45 && b.remote.usedFood==8,"off-map consumption");
        Check(s.contacts[0].deliveries==1 && b.frontier.lastAid==when,"aid received");
        Console.WriteLine("PASS 3.0 manifests, split storage, cold reload, remote food, duplicate clicks and pause");
    }
    static void VerifySociety()
    {
        var s=new SpaceSave();var a=Nation("earth",1);var b=Nation("moon",1,a.key);
        var enemy=Nation("earth",2);var foreign=Nation("ember_dusk",1);
        s.programs.AddRange(new[]{a,b,enemy,foreign});
        a.frontier.enemies=new[]{enemy.key};
        Check(!FrontierRelations.Enemies(s,a,foreign) && FrontierRelations.Enemies(s,b,enemy),"war inheritance");
        Check(!FrontierRelations.Discover(s,foreign,a,0),"unvisited");
        a.probed.Add(foreign.planetId);
        Check(FrontierRelations.Discover(s,a,foreign,1) && !FrontierRelations.Discover(s,foreign,a,2),"single contact");
        FrontierRelations.Set(s,foreign.key,a.key,StarContact.Trade,10);
        Check(FrontierRelations.Trade(s,a,foreign),"trade");
        FrontierRelations.Set(s,a.key,foreign.key,StarContact.War,11);
        Check(!FrontierRelations.Trade(s,a,foreign) && FrontierRelations.Enemies(s,b,foreign),"war ends trade");
        b.frontier.food=0;b.frontier.policy="tribute";
        FrontierRelations.Govern(s,b,0);
        Check(FrontierRelations.Govern(s,b,240)=="Revolt" && b.frontier.independent && b.motherProgram==a.key &&
            FrontierRelations.Enemies(s,a,b) && !FrontierRelations.Trade(s,a,b),"secession");
        var c=Nation("aurora_tide",3,a.key);s.programs.Add(c);
        c.frontier.policy="charter";c.frontier.localFarms=2;
        FrontierRelations.Govern(s,c,10);
        Check(FrontierRelations.Govern(s,c,310)=="Autonomy" && FrontierRelations.Dependent(c),"autonomy");
        Check(FrontierRelations.Govern(s,c,670)=="Independent" && !FrontierRelations.Dependent(c) &&
            FrontierRelations.Trade(s,a,c) && !FrontierRelations.Family(a,c),"peaceful independence");
        var d=Nation("mars",2,a.key);s.programs.Add(d);a.active=false;
        Check(FrontierRelations.Govern(s,d,100)=="Succession" && d.frontier.independent,"extinct patron");
        d.frontier.needsFood=false;d.frontier.housing=d.population+100;
        FrontierRelations.RemoteLife(d,3600);
        Check(d.frontier.birthsPending==24,"bounded demographics");
        s=Reload(s);
        Check(s.programs[1].frontier.independent && s.programs[1].frontier.formerParent==a.key &&
             s.programs.Last().frontier.birthsPending==24,"government reload");
        Console.WriteLine("PASS 3.0 contact, diplomacy, autonomy, succession, rebellion, population bounds");
    }
    static void VerifyFleet()
    {
        var s=new SpaceSave{seed=18};var g=SolarSystemPreset.Create(18,6);
        var a=Nation("earth",1);var b=Nation("ember_dusk",1);s.programs.AddRange(new[]{a,b});
        var home=g.planets.Find(x=>x.id=="earth");var away=g.planets.Find(x=>x.id==b.planetId);
        FrontierRelations.Set(s,a.key,b.key,StarContact.Trade,0);
        a.propulsionLevel=2;
        Check(StarFreight.RouteError(s,a,b,home,away,6)=="drive" && !SpaceRules.CanReachAtLevel(2,away,home),"fusion barrier");
        a.propulsionLevel=3;a.gasStockpile=0;
        Check(StarFreight.RouteError(s,a,b,home,away,6)=="gas","gas gate");
        a.gasStockpile=12;
        Check(StarFreight.RouteError(s,a,b,home,away,6)==null && StarFreight.Gas(home,away)==3,"interstellar departure");
        Check(FleetRules.Commission(s,a,SpacecraftKind.Frigate,null,12,0,out var frigate)==null,"frigate");
        var group=s.groups[0];
        Check(FleetRules.Commission(s,a,SpacecraftKind.Cruiser,group.id,12,0,out var cruiser)==null,"cruiser");
        Check(FleetRules.Commission(s,a,SpacecraftKind.Battleship,group.id,12,0,out var battleship)==null,"battleship");
        Check(a.depot.rockets==0 && a.depot.propellant==17 && a.industry.parts==57 &&
            a.industry.steel==71 && battleship.formationSlot==2 && cruiser.formationSlot==1,"construction costs");
        Check(FleetRules.Command(s,g,a,group,b,NavalGroup.Escort,0)=="moving","launch lock");
        var events=new List<SpaceEvent>();var fallen=new List<string>();
        var clock=Clock(s,events,fallen);
        clock.Advance(4,4);
        Check(FleetRules.Command(s,g,a,group,b,NavalGroup.Blockade,4)=="war","neutral blockade denied");
        Check(FleetRules.Command(s,g,a,group,b,NavalGroup.Escort,4)==null && a.gasStockpile==9,"allied escort");
        Check(!OrbitalCombat.OnOrbit(frigate,b.planetId) && !OrbitalCombat.OnOrbit(frigate,a.planetId),"transfer immune");
        Check(FleetRules.Command(s,g,a,group,null,NavalGroup.Recall,4)=="moving","cannot teleport");
        double end=group.arrival;
        s=Reload(s);a=s.programs[0];b=s.programs[1];group=s.groups[0];
        clock=Clock(s,events,fallen);clock.Advance(end,end-4);
        Check(group.planet==b.planetId && group.target==null && s.craft.All(x=>OrbitalCombat.OnOrbit(x,b.planetId)),"formation arrived");
        FrontierRelations.Set(s,a.key,b.key,StarContact.War,end);
        Check(FleetRules.Command(s,g,a,group,b,NavalGroup.Blockade,end)==null && FleetRules.Blockaded(s,b),"effective blockade");
        Check(FleetRules.Commission(s,b,SpacecraftKind.Cruiser,null,12,end,out _ )=="blockade","blockade stops dock");
        Check(FleetRules.Commission(s,b,SpacecraftKind.Frigate,null,12,end,out var breakout)==null,"blockade breakout");
        clock.Advance(end+17,17);
        Check(fallen.Contains(breakout.id) && fallen.Distinct().Count()==fallen.Count,"interception single wreck");
        Check(FleetRules.Battery(b)==null && FleetRules.Battery(b)==null && FleetRules.Battery(b)==null &&
            FleetRules.Battery(b)=="max","battery upgrades");
        clock.Advance(end+190,173);
        Check(!FleetRules.Blockaded(s,b) && s.craft.Count==0 && s.groups.Count==0,"ground defence breaks blockade");
        Check(events.Exists(e=>e.type=="DefenceKill"),"defence report");
        Console.WriteLine("PASS 3.0 propulsion, fleet construction, interstellar escort, blockade, breakout and planetary batteries");
    }
    static string Battle(bool fine,bool escort)
    {
        var g=SolarSystemPreset.Create(123,6);var s=new SpaceSave{seed=123};
        var a=Nation("earth",2);var q=Nation("moon",9,a.key);var rival=Nation("moon",2);
        q.frontier.food=q.frontier.wood=q.remote.wood=0;
        q.frontier.enemies=new[]{rival.key};s.programs.AddRange(new[]{a,q,rival});
        FrontierRelations.Set(s,a.key,rival.key,StarContact.War,0);
        var earth=g.planets.Find(p=>p.id=="earth");var moon=g.planets.Find(p=>p.id=="moon");
        var error=StarFreight.Dispatch(s,a,q,earth,moon,StarFreight.Supply,false,0,20,StarFreight.WithdrawFrozen,out var cargo);
        Check(error==null,"battle freight");
        var defender=StarFreight.CreateShip(s,rival,SpacecraftKind.Fighter,"moon",0);
        defender.phase=SpacecraftPhase.InOrbit;defender.frontierShip=false;s.craft.Add(defender);
        if(escort){
            var screen=StarFreight.CreateShip(s,a,SpacecraftKind.Battleship,"moon",0);
            screen.order=NavalGroup.Escort;screen.phase=SpacecraftPhase.InOrbit;s.craft.Add(screen);
        }
        var events=new List<SpaceEvent>();var fallen=new List<string>();
        var clock=Clock(s,events,fallen);
        double now=0;
        while(now<80){
            double delta=Math.Min(80-now,fine?.125:80);now+=delta;
            clock.Advance(now,delta);
        }
        var r=s.freight.Single();
        Check(r.Conserved && fallen.Count==1 && (escort?r.state==Shipment.Waiting:r.state==Shipment.Lost),"single battle outcome");
        Check(events.Count(e=>e.type=="Docked")== (escort?1:0) && events.Count(e=>e.type=="OrbitalKill")==1,"exclusive arrival");
        return r.state+" "+fallen[0]+" "+r.lost.Units;
    }
    static void VerifyLanding()
    {
        var s=new SpaceSave();var a=Nation("earth",1);var b=Nation("mars",1);
        s.programs.AddRange(new[]{a,b});FrontierRelations.Set(s,a.key,b.key,StarContact.War,0);
        var g=StarFreight.CreateShip(s,a,SpacecraftKind.Frigate,b.planetId,0);
        g.phase=SpacecraftPhase.InOrbit;g.order=NavalGroup.Blockade;s.craft.Add(g);
        var c=StarFreight.CreateShip(s,a,SpacecraftKind.Lander,b.planetId,0);
        c.crewed=true;c.crew.Add(new CrewMember{actorId=5,assetId="human",name="Li"});s.craft.Add(c);
        c.arriveClock=10;c.clearanceClock=22;c.recipient=b.key;
        var r=new LandingOrder{id="ld0",ship=c.id,from=a.key,to=b.key,destination=b.planetId,landAfter=22};
        s.landings.Add(r);
        var events=new List<SpaceEvent>();var fallen=new List<string>();
        Clock(s,events,fallen).Advance(22,22);
        Check(r.stage==LandingOrder.Ready && c.crew.Count==1,"ready pending map");
        var restored=Reload(s);restored.craft.RemoveAll(x=>x.kind==SpacecraftKind.Frigate);
        Clock(restored,events,fallen).Advance(25,3);
        Check(restored.landings.Single().stage==LandingOrder.Withdrawn && restored.craft[0].phase==SpacecraftPhase.Returning,
            "no siege no landing");
        FrontierRelations.Set(s,a.key,b.key,StarContact.Peace,23);
        Clock(s,events,fallen).Advance(25,3);
        Check(r.stage==LandingOrder.Withdrawn && c.phase==SpacecraftPhase.Returning && c.crew.Single().name=="Li","truce evacuates");
        Check(!FleetRules.Blockaded(s,b),"peace ends blockade");
        Console.WriteLine("PASS 3.0 troops held for map, recall on loss of escort, truce preserves manifest");
    }
    static void VerifyLegacy()
    {
        var old=SolarSystemPreset.Create(918273,6);
        old.planets.RemoveAll(x=>StarAtlas.SystemOf(x.id)>0);
        var moon=old.planets.Find(x=>x.id=="moon");moon.visited=true;moon.lastWorldTime=1723;
        old.galaxyClock=3479;old.currentPlanetId="moon";old.slotPlanetId="moon";old.slotRevision="rev-test";
        string json=JsonConvert.SerializeObject(old,GalaxyJson.Settings);
        var expanded=GalaxyJson.Parse(json);
        Check(expanded.planets.Count==15 && expanded.galaxyClock==3479 && expanded.slotPlanetId=="moon" &&
            expanded.slotRevision=="rev-test" && expanded.planets.Find(x=>x.id=="moon").lastWorldTime==1723,"2.8.4 slot");
        Check(expanded.planets.Select(x=>x.id).Distinct().Count()==15 &&
            expanded.planets.Where(x=>StarAtlas.SystemOf(x.id)>0).All(x=>!x.visited && x.saveFolder==x.id),
            "migration folders");
        var again=GalaxyJson.Parse(JsonConvert.SerializeObject(expanded,GalaxyJson.Settings));
        Check(again.planets.Count==15 && again.planets.Select(x=>x.orbitPhase).SequenceEqual(expanded.planets.Select(x=>x.orbitPhase)),
            "migration repeat stability");
        var invalid=JsonConvert.DeserializeObject<GalaxySave>(json);
        invalid.planets[0].id="unknown";
        Check(GalaxyJson.Parse(JsonConvert.SerializeObject(invalid))==null,"unknown folder rejected");
        var legacy=JsonConvert.DeserializeObject<SpaceSave>(
            "{'seed':918273,'programs':[{'key':'earth:2','planetId':'earth','kingdomId':2,'population':72,'frontier':null,"+
            "'industry':{'parts':16,'steel':20},'depot':{'rockets':2,'propellant':19}}],"+
            "'craft':[{'id':'sc71','kind':'Station','ownerKey':'earth:2','homePlanetId':'earth','phase':'InOrbit'}]}");
        SpaceJson.Normalize(legacy);
        Check(legacy.programs.Single().frontier!=null && legacy.programs[0].industry.steel==20 &&
            legacy.programs[0].depot.propellant==19 && legacy.freight.Count==0 && legacy.groups.Count==0 &&
            !legacy.craft[0].frontierShip && OrbitalCombat.OnOrbit(legacy.craft[0],"earth"),"2.8.4 space sidecar");
        var r=new Shipment{id="sc99",from="earth:2",to="moon:7",state=Shipment.Waiting,
            loaded=new Freight(19,0,0,0),remaining=new Freight(19,0,0,0)};
        legacy.freight.Add(r);legacy.freight.Add(r);
        for(int i=0;i<132;i++)legacy.freight.Add(new Shipment{id="old"+i,state=Shipment.Complete});
        SpaceJson.Normalize(legacy);
        Check(legacy.freight.Count==100 && legacy.freight.Count(x=>x.id==r.id)==1 && legacy.freight[0].Open,
            "never trim or duplicate live cargo");
        Console.WriteLine("PASS 3.0 legacy nine-body sidecar, repeat upgrade, unknown IDs, cargo history pruning");
    }
    static void VerifyBlockadeRace()
    {
        var g=SolarSystemPreset.Create(7648,6);
        var s=new SpaceSave();var a=Nation("earth",9);var b=Nation("mars",3,a.key);var c=Nation("moon",9);
        s.programs.AddRange(new[]{a,b,c});
        FrontierRelations.Set(s,b.key,c.key,StarContact.War,0);
        FrontierRelations.Set(s,a.key,c.key,StarContact.Peace,0);
        string error=StarFreight.Dispatch(s,a,b,g.planets.Find(x=>x.id==a.planetId),g.planets.Find(x=>x.id==b.planetId),
            StarFreight.Supply,false,0,8,StarFreight.WithdrawFrozen,out var ship);
        Check(error==null,"race setup");
        var enemy=StarFreight.CreateShip(s,c,SpacecraftKind.Cruiser,b.planetId,0);
        enemy.order=NavalGroup.Blockade;enemy.phase=SpacecraftPhase.InOrbit;s.craft.Add(enemy);
        var events=new List<SpaceEvent>();var lost=new List<string>();var clock=Clock(s,events,lost);
        double at=ship.clearanceClock;
        clock.Advance(at,at);
        Check(s.freight[0].state==Shipment.Approach && ship.clearanceClock==at+6 && s.freight[0].Conserved,"blockade hold");
        FrontierRelations.Set(s,b.key,c.key,StarContact.Peace,at+1);clock.Advance(at+6,6);
        Check(s.freight[0].state==Shipment.Waiting && s.craft.Count==1 && events.Count(x=>x.type=="Docked")==1,"release on peace");
        var foreign=Nation("ember_dusk",1);s.programs.Add(foreign);FrontierRelations.Set(s,a.key,foreign.key,StarContact.Trade,100);
        error=StarFreight.Dispatch(s,a,foreign,g.planets.Find(x=>x.id=="earth"),g.planets.Find(x=>x.id=="ember_dusk"),
            StarFreight.Relief,false,at+10,8,StarFreight.WithdrawFrozen,out var cargo);
        Check(error==null,"deep route");
        foreign.active=false;
        var imposter=Nation("ember_dusk",2);imposter.name=foreign.name;s.programs.Add(imposter);
        clock.Advance(cargo.clearanceClock,cargo.clearanceClock-at-6);
        var r=StarFreight.Find(s,cargo.id);
        Check(r.state==Shipment.Lost && r.lost.Equals(r.loaded) && r.Conserved && imposter.frontier.received==0,
            "destroyed receiving port cannot redirect by name");
        Console.WriteLine("PASS 3.0 blockade hold and truce, extinct port never reassigns cargo by name");
    }
    internal static void Run()
    {
        VerifyLegacy();VerifyStock();VerifySociety();VerifyFleet();VerifyLanding();VerifyBlockadeRace();
        Check(Battle(true,false)==Battle(false,false) && Battle(true,true)==Battle(false,true),"frame partition");
        Console.WriteLine("PASS 3.0 640 fine ticks vs one jump, cargo with and without escort");
    }
}

