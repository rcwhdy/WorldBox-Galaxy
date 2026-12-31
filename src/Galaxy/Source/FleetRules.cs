using System;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class FleetRules
    {
        internal const int MaxGroupSize=6,MaxGroups=3;
        internal static bool Armed(string kind){return SpacecraftKind.Combatant(kind);}
        internal static int Attack(string kind)
        {return kind==SpacecraftKind.Battleship?4:kind==SpacecraftKind.Cruiser?2:1;}
        internal static double Reload(string kind)
        {return kind==SpacecraftKind.Frigate?2.4:kind==SpacecraftKind.Cruiser?3.5:kind==SpacecraftKind.Battleship?5:4;}
        internal static int Plating(string kind)
        {
            switch(kind){
                case SpacecraftKind.Frigate:return 7;
                case SpacecraftKind.Cruiser:return 13;
                case SpacecraftKind.Battleship:return 22;
                case SpacecraftKind.Freighter:return 3;
                case SpacecraftKind.Lander:return 7;
                case SpacecraftKind.Fighter:return 3;
                case SpacecraftKind.Station:return 6;
                default:return 4;
            }
        }
        internal static Freight Cost(string kind)
        {
            switch(kind){
                case SpacecraftKind.Frigate:return new Freight(0,0,8,4);
                case SpacecraftKind.Cruiser:return new Freight(0,0,16,9);
                case SpacecraftKind.Battleship:return new Freight(0,0,30,16);
                case SpacecraftKind.Lander:return new Freight(0,0,10,6);
                default:return new Freight(0,0,0,0);
            }
        }
        internal static int Fuel(string kind)
        {return kind==SpacecraftKind.Frigate?4:kind==SpacecraftKind.Cruiser?6:9;}
        internal static string Orbit(Spacecraft c)
        {
            if(c==null)return null;
            return c.frontierShip && !string.IsNullOrEmpty(c.targetPlanetId)?c.targetPlanetId:c.homePlanetId;
        }
        internal static int Rank(Spacecraft attacker,Spacecraft target,bool armedSatellite)
        {
            // Screens must be cleared before the convoy is exposed.
            if(target.kind==SpacecraftKind.Fighter)return 0;
            if(SpacecraftKind.Warship(target.kind))return attacker.kind==SpacecraftKind.Battleship?0:1;
            if(target.kind==SpacecraftKind.Lander)return 2;
            if(target.kind==SpacecraftKind.Freighter)return attacker.order==NavalGroup.Blockade?2:3;
            if(SpacecraftKind.Weapon(target.kind) || armedSatellite)return 4;
            return target.kind==SpacecraftKind.Station?5:99;
        }
        internal static NavalGroup Group(SpaceSave s,string id)
        {return string.IsNullOrEmpty(id)?null:s.groups.Find(g=>g.id==id);}
        internal static int Count(SpaceSave s,NavalGroup group)
        {return group==null?0:s.craft.FindAll(c=>c.groupId==group.id && c.phase!=SpacecraftPhase.Derelict).Count;}
        internal static bool HoldsOrbit(SpaceSave s,string owner,string planet)
        {
            foreach(var c in s.craft)
                if(c.ownerKey==owner && c.order==NavalGroup.Blockade && SpacecraftKind.Warship(c.kind) &&
                   OrbitalCombat.OnOrbit(c,planet))return true;
            return false;
        }
        internal static bool Blockaded(SpaceSave s,SpaceProgram destination)
        {
            if(destination==null)return false;
            foreach(var c in s.craft)
                if(c.order==NavalGroup.Blockade && SpacecraftKind.Warship(c.kind) &&
                    OrbitalCombat.OnOrbit(c,destination.planetId) &&
                    FrontierRelations.Enemies(s,FrontierRelations.Find(s,c.ownerKey),destination))return true;
            return false;
        }
        internal static bool Pay(SpaceProgram p,Freight cost,int fuel,int gas)
        {
            if(p.industry.steel<cost.steel || p.industry.parts<cost.parts || p.gasStockpile<gas ||
                !p.depot.Spend(fuel))return false;
            p.industry.steel-=cost.steel;p.industry.parts-=cost.parts;p.gasStockpile-=gas;
            return true;
        }
        internal static void Refund(SpaceProgram p,Freight cost,int fuel,int gas)
        {
            p.industry.steel+=cost.steel;p.industry.parts+=cost.parts;p.gasStockpile+=gas;
            p.depot.Refund(fuel);
        }
        internal static string Commission(SpaceSave s,SpaceProgram p,string kind,string id,int limit,double now,out Spacecraft hull)
        {
            hull=null;
            if(p==null || !p.active || !SpacecraftKind.Warship(kind))return "owner";
            if(p.baseStatus!=SpaceBaseStatus.Operational)return "base";
            if(SpaceTech.Stage(p)<4)return "orbital";
            if(kind!=SpacecraftKind.Frigate && !p.stationBuilt)return "station";
            if(kind==SpacecraftKind.Battleship && (SpaceTech.Stage(p)<5 || p.propulsionLevel<3))return "fusion";
            if(SpaceRules.ActiveCraftCount(s)>=limit)return "limit";
            if(Blockaded(s,p) && kind!=SpacecraftKind.Frigate)return "blockade";
            var g=Group(s,id);
            if(g==null && !string.IsNullOrEmpty(id))return "group";
            if(g!=null && (g.owner!=p.key || g.planet!=p.planetId || g.target!=null || Count(s,g)>=MaxGroupSize))return "group";
            if(g==null && s.groups.FindAll(x=>x.owner==p.key).Count>=MaxGroups)return "group";
            var bill=Cost(kind);
            if(!Pay(p,bill,Fuel(kind),0))return "dock";
            if(g==null){
                string code;
                do{code="fg"+s.nextObjectId++;}while(Group(s,code)!=null);
                g=new NavalGroup{id=code,owner=p.key,planet=p.planetId,name=p.name+" · "+code.ToUpperInvariant()};
                s.groups.Add(g);
            }
            var c=StarFreight.CreateShip(s,p,kind,p.planetId,now);
            c.groupId=g.id;c.order=g.order;c.arriveClock=c.orbitInsertionClock;
            c.launchFuel=Fuel(kind);
            c.orbitRadius=1.72;c.orbitPeriod=24;
            // Preserve an ordered formation across additions, losses and reloads.
            s.craft.Add(c);
            Form(s,g);
            p.frontier.nextNaval=now+90;
            hull=c;
            return null;
        }
        internal static void Form(SpaceSave s,NavalGroup g)
        {
            int i=0;
            double phase=SpaceRules.Random01(s.seed,g.id,1,"formation",1)*Math.PI*2;
            double inclination=SpaceRules.Random01(s.seed,g.id,1,"formation",2)*28+6;
            foreach(var c in s.craft){
                if(c.groupId!=g.id)continue;
                c.formationSlot=i;
                c.orbitPhase=phase-i*.22;
                c.inclination=inclination+(i==0?0:(i%2==0?7:-7));
                c.orbitRadius=1.72+.08*(i%2);
                c.orbitPeriod=24;c.order=g.order;
                i++;
            }
        }
        internal static string Command(SpaceSave s,GalaxySave galaxy,SpaceProgram p,NavalGroup g,
            SpaceProgram target,string order,double now)
        {
            if(g==null || p==null || !p.active || !s.groups.Contains(g) || g.owner!=p.key || Count(s,g)==0)return "group";
            if(g.target!=null || s.craft.Exists(c=>c.groupId==g.id && c.phase!=SpacecraftPhase.InOrbit))return "moving";
            bool home=order==NavalGroup.Patrol || order==NavalGroup.Recall;
            if(!home && order!=NavalGroup.Blockade && order!=NavalGroup.Escort)return "order";
            if(!home){
                if(target==null || !target.active || target.key==p.key)return "destination";
                if(order==NavalGroup.Blockade && !FrontierRelations.Enemies(s,p,target))return "war";
                if(order==NavalGroup.Escort && !FrontierRelations.Trade(s,p,target))return "treaty";
            }
            var a=SpaceRules.FindPlanet(galaxy.planets,g.planet);
            var b=SpaceRules.FindPlanet(galaxy.planets,home?p.planetId:target.planetId);
            if(a==null || b==null)return "destination";
            if(!SpaceRules.CanReach(p,a,b))return "drive";
            bool local=a.id==b.id;
            int cost=local?0:Math.Max(2,StarFreight.Fuel(a,b)/2+Count(s,g));
            int gas=local?0:StarFreight.Gas(a,b);
            if(p.depot.propellant<cost)return "fuel";
            if(p.gasStockpile<gas)return "gas";
            p.depot.propellant-=cost;p.gasStockpile-=gas;
            g.order=home?NavalGroup.Patrol:order;
            g.enemy=home?null:target.key;
            if(!local){
                g.target=b.id;g.departed=now;
                g.arrival=now+Math.Max(4,SpaceRules.TransferYears(a,b,p.propulsionLevel,false)*51);
            }
            foreach(var c in s.craft){
                if(c.groupId!=g.id)continue;
                c.order=g.order;c.recipient=g.enemy;
                if(local)continue;
                c.homePlanetId=a.id;c.targetPlanetId=b.id;
                c.orbitInsertionClock=now;c.arriveClock=g.arrival;c.phase=SpacecraftPhase.Transfer;
                c.pursuit=c.beamTarget=null;c.beamLife=0;
            }
            return null;
        }
        internal static string Battery(SpaceProgram p)
        {
            if(p==null || !p.active || SpaceTech.Stage(p)<4)return "orbital";
            int step=p.frontier.defence+1;
            if(step>3)return "max";
            if(p.industry.parts<step*3 || p.industry.steel<step*6)return "metal";
            p.industry.steel-=step*6;p.industry.parts-=step*3;p.frontier.defence=step;
            return null;
        }
    }
}
