using System;
using System.Collections.Generic;

namespace Galaxy
{
    // The schedule splits an accelerated frame at each launch, arrival and
    // clearance boundary. Damage up to a boundary is resolved before unloading.
    internal sealed class FrontierClock
    {
        readonly SpaceSave data;
        readonly Func<Spacecraft,Spacecraft,bool> enemies;
        readonly Func<Spacecraft,bool> armedSatellite;
        readonly Action<Spacecraft> wreck;
        readonly List<SpaceEvent> report;
        readonly List<string> battlefields=new List<string>();
        internal FrontierClock(SpaceSave save,Func<Spacecraft,Spacecraft,bool> war,
            Func<Spacecraft,bool> arm,Action<Spacecraft> crash,List<SpaceEvent> events)
        {data=save;enemies=war;armedSatellite=arm;wreck=crash;report=events;}

        void Log(double now,string type,Spacecraft c,string detail)
        {
            var p=FrontierRelations.Find(data,c.ownerKey);
            var e=SpaceRules.MakeEvent(now,type,p,c,c.targetPlanetId);
            e.detail=detail;
            report.Add(e);
        }

        void Destroyed(Spacecraft attacker,Spacecraft victim,double now,string battery=null)
        {
            if(victim.kind==SpacecraftKind.Freighter){
                var r=StarFreight.Find(data,victim.id);
                if(r!=null)r.Lose(now);
            }
            if(victim.kind==SpacecraftKind.Lander){
                var r=data.landings.Find(x=>x.ship==victim.id);
                if(r!=null)r.stage=LandingOrder.Failed;
            }
            if(victim.kind==SpacecraftKind.Station){
                var owner=FrontierRelations.Find(data,victim.ownerKey);
                if(owner!=null)owner.stationBuilt=SpaceRules.CountActive(data,owner.key,SpacecraftKind.Station)>0;
            }
            if(wreck!=null)wreck(victim);
            if(attacker!=null){
                var e=SpaceRules.MakeEvent(now,"OrbitalKill",FrontierRelations.Find(data,attacker.ownerKey),
                    attacker,FleetRules.Orbit(victim));e.detail=victim.name;report.Add(e);
            }
            else Log(now,"DefenceKill",victim,battery);
        }

        void Combat(double start,double end)
        {
            if(end<=start)return;
            battlefields.Clear();
            foreach(var c in data.craft){
                if(c==null || !FleetRules.Armed(c.kind) || c.phase!=SpacecraftPhase.InOrbit)continue;
                string planet=FleetRules.Orbit(c);
                if(planet!=null && !battlefields.Contains(planet))battlefields.Add(planet);
            }
            foreach(string planet in battlefields)
                OrbitalCombat.Advance(data.craft,planet,end-start,enemies,armedSatellite,
                    (attacker,victim)=>Destroyed(attacker,victim,end));
        }

        void Batteries(double now)
        {
            foreach(var p in data.programs){
                if(p==null || !p.active || p.frontier.defence<=0 || p.frontier.nextDefence>now)continue;
                var f=p.frontier;
                f.nextDefence=now+6;
                Spacecraft threat=null;
                foreach(var c in data.craft){
                    if(!c.frontierShip || !OrbitalCombat.OnOrbit(c,p.planetId) || c.ownerKey==p.key ||
                       (!SpacecraftKind.Warship(c.kind) && c.kind!=SpacecraftKind.Lander))continue;
                    if(!FrontierRelations.Enemies(data,p,FrontierRelations.Find(data,c.ownerKey)))continue;
                    if(threat==null || c.kind==SpacecraftKind.Lander)threat=c;
                    if(threat.kind==SpacecraftKind.Lander)break;
                }
                if(threat==null)continue;
                threat.hullDamage+=f.defence;
                if(threat.hullDamage>=OrbitalCombat.Hull(threat)){
                    data.craft.Remove(threat);
                    Destroyed(null,threat,now,p.name);
                }
            }
        }

        void Arrivals(double now)
        {
            foreach(var c in data.craft){
                if(c==null || !c.frontierShip)continue;
                if(c.phase==SpacecraftPhase.Launching && c.orbitInsertionClock<=now){
                    c.phase=c.homePlanetId==c.targetPlanetId?SpacecraftPhase.InOrbit:SpacecraftPhase.Transfer;
                    Log(now,"Departure",c,c.name);
                }
                if(c.phase!=SpacecraftPhase.Transfer || c.arriveClock>now)continue;
                c.phase=SpacecraftPhase.InOrbit;
                if(c.kind==SpacecraftKind.Freighter){
                    var r=StarFreight.Find(data,c.id);
                    if(r!=null && r.state==Shipment.Transit)r.state=Shipment.Approach;
                }
                if(c.kind==SpacecraftKind.Lander){
                    var r=data.landings.Find(x=>x.ship==c.id);
                    if(r!=null && r.stage==LandingOrder.Enroute)r.stage=LandingOrder.Holding;
                }
                Log(now,"FrontierArrival",c,c.name);
            }
            foreach(var g in data.groups)
                if(g.target!=null && g.arrival<=now){
                    g.planet=g.target;g.target=null;
                    FleetRules.Form(data,g);
                }
        }

        void ClearPorts(double now)
        {
            for(int i=data.craft.Count-1;i>=0;i--){
                var c=data.craft[i];
                if(c==null || !c.frontierShip || c.phase!=SpacecraftPhase.InOrbit ||
                   !SpacecraftKind.Transport(c.kind) || now<c.clearanceClock)continue;
                var q=FrontierRelations.Find(data,c.recipient);
                var owner=FrontierRelations.Find(data,c.ownerKey);
                bool invalid=q==null || !q.active || q.planetId!=c.targetPlanetId;
                if(c.kind==SpacecraftKind.Freighter){
                    var record=StarFreight.Find(data,c.id);
                    if(record==null || !record.Open){data.craft.RemoveAt(i);continue;}
                    if(invalid || FrontierRelations.Enemies(data,owner,q)){
                        record.Lose(now);Log(now,"PortLost",c,c.name);
                    }else if(FleetRules.Blockaded(data,q)){
                        c.clearanceClock=now+6;
                        continue;
                    }else{
                        record.state=Shipment.Waiting;
                        Log(now,"Docked",c,q.name);
                    }
                    data.craft.RemoveAt(i);
                }else{
                    var landing=data.landings.Find(x=>x.ship==c.id);
                    if(landing==null){data.craft.RemoveAt(i);continue;}
                    if(invalid || !FrontierRelations.Enemies(data,owner,q) ||
                       !FleetRules.HoldsOrbit(data,c.ownerKey,c.targetPlanetId)){
                        // A truce or loss of cover recalls the original people.
                        landing.Withdraw(c,now);
                        Log(now,"Withdrawal",c,c.name);
                        continue;
                    }
                    if(landing.stage==LandingOrder.Holding){
                        landing.stage=LandingOrder.Ready;
                        Log(now,"LandingReady",c,q.name);
                    }
                }
            }
        }

        void Boundary(double now)
        {
            Arrivals(now);
            Batteries(now);
            ClearPorts(now);
        }

        internal void Advance(double now,double dt)
        {
            if(!(dt>0) || double.IsInfinity(dt) || double.IsNaN(now) || double.IsInfinity(now))return;
            double cursor=Math.Max(0,now-Math.Min(dt,3600));
            if(data.frontierClock>=0 && data.frontierClock<=now)cursor=Math.Max(cursor,data.frontierClock);
            if(cursor>=now)return;
            Boundary(cursor);
            while(cursor<now){
                double end=now;
                foreach(var c in data.craft){
                    if(c==null || !c.frontierShip)continue;
                    double t=c.phase==SpacecraftPhase.Launching?c.orbitInsertionClock:
                        c.phase==SpacecraftPhase.Transfer?c.arriveClock:c.phase==SpacecraftPhase.InOrbit?c.clearanceClock:0;
                    if(t>cursor && t<end)end=t;
                }
                foreach(var p in data.programs)
                    if(p!=null && p.active && p.frontier.defence>0 && p.frontier.nextDefence>cursor)
                        end=Math.Min(end,p.frontier.nextDefence);
                Combat(cursor,end);
                cursor=end;
                Boundary(cursor);
            }
            data.frontierClock=now;
            for(int i=data.groups.Count-1;i>=0;i--){
                var g=data.groups[i];
                if(!data.craft.Exists(c=>c.groupId==g.id && c.phase!=SpacecraftPhase.Derelict))
                    data.groups.RemoveAt(i);
            }
        }
    }
}
