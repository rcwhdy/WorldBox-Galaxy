using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Galaxy
{
    // Four conserved quantities. Prepared food is packed as portable rations,
    // unpacked as the receiving species' staple. No actor or city IDs travel with it.
    [Serializable]
    public struct Freight
    {
        public int food,wood,steel,parts;
        public Freight(int meals,int timber,int alloy,int spares)
        { food=meals; wood=timber; steel=alloy; parts=spares; }
        [JsonIgnore] public int Units { get {return food+wood+steel+parts;} }
        [JsonIgnore] public bool Valid { get {return food>=0 && wood>=0 && steel>=0 && parts>=0;} }
        public static Freight operator +(Freight a,Freight b)
        { return new Freight(a.food+b.food,a.wood+b.wood,a.steel+b.steel,a.parts+b.parts); }
        public static Freight operator -(Freight a,Freight b)
        { return new Freight(a.food-b.food,a.wood-b.wood,a.steel-b.steel,a.parts-b.parts); }
        public static Freight Min(Freight a,Freight b)
        { return new Freight(Math.Min(a.food,b.food),Math.Min(a.wood,b.wood),Math.Min(a.steel,b.steel),Math.Min(a.parts,b.parts)); }
        public Freight Positive(){return new Freight(Math.Max(0,food),Math.Max(0,wood),Math.Max(0,steel),Math.Max(0,parts));}
    }

    [Serializable]
    public sealed class Shipment
    {
        public string id,from,to,source,destination;
        public Freight loaded,remaining,delivered,lost,refunded;
        public double departed,arrival,resolved;
        public string state;
        public bool automatic;
        public const string Transit="transit", Approach="approach", Waiting="warehouse",
            Complete="complete", Lost="lost", Cancelled="cancelled";
        [JsonIgnore] public bool Open { get {return state==Transit || state==Approach || state==Waiting;} }
        [JsonIgnore] public bool Conserved
        {
            get { return remaining.Valid && delivered.Valid && lost.Valid && refunded.Valid &&
                       loaded.Equals(remaining+delivered+lost+refunded); }
        }
        internal void Deliver(Freight amount,double now)
        {
            if(state!=Waiting || !amount.Valid || !(remaining-amount).Valid)return;
            delivered+=amount;remaining-=amount;
            if(remaining.Units==0){state=Complete;resolved=now;}
        }
        internal void Lose(double now)
        {
            if(!Open)return;
            lost+=remaining; remaining=default(Freight); state=Lost; resolved=now;
        }
    }

    [Serializable]
    public sealed class FrontierState
    {
        // Last survey of transferable inventory. The remote industrial snapshot
        // is authoritative for timber, the national ledger for steel and parts.
        public int food,wood,exportFood,foodReserve,housing,localFarms;
        public int storedFood,storedWood;
        public double nextStrategy,nextLanding;
        public double foodClock,demographicClock;
        public int birthsPending,shortage,provisionsUsed;
        public bool surveyed,needsFood=true,automatic=true,patrol=true;
        public string staple,formerParent,policy="balanced";
        public double loyalty=75,autonomy,nextDispatch,nextNaval,nextDecision,lastAid=-1;
        public int received,sent,commerce,defence,shortYears;
        public double nextDefence;
        public string[] enemies=new string[0];
        public string mode="dependent";
        public double founded=-1;
        public bool independent;
        public FrontierState Copy(){return (FrontierState)MemberwiseClone();}
    }

    [Serializable]
    public sealed class StarContact
    {
        public string a,b;
        public string status;
        public double since;
        public int deliveries;
        public const string Open="contact",Trade="trade",War="war",Peace="peace";
    }

    [Serializable]
    public sealed class NavalGroup
    {
        public string id,owner,name,planet,target,enemy,order="patrol";
        public double departed,arrival;
        public bool manual;
        public const string Patrol="patrol",Escort="escort",Blockade="blockade",Recall="recall";
    }

    [Serializable]
    public sealed class LandingOrder
    {
        public string id,from,to,destination,ship,stage="enroute";
        public double clock,landAfter,deadline;
        public int deployed,attempts;
        internal void Withdraw(Spacecraft c,double now)
        {
            if(stage==Withdrawn || stage==Landed || stage==Failed)return;
            stage=Withdrawn;c.phase=SpacecraftPhase.Returning;
            c.arriveClock=now;
            c.returnClock=now+Math.Max(5,landAfter-c.orbitInsertionClock-12);
        }
        public long beachhead=-1;
        public const string Enroute="enroute",Holding="holding",Ready="ready",Landed="landed",
            Failed="failed",Withdrawn="withdrawn";
    }

    internal static class FrontierData
    {
        internal static void Normalize(SpaceSave s)
        {
            if(s.freight==null)s.freight=new List<Shipment>();
            if(s.contacts==null)s.contacts=new List<StarContact>();
            if(s.groups==null)s.groups=new List<NavalGroup>();
            if(s.landings==null)s.landings=new List<LandingOrder>();
            s.freight.RemoveAll(x=>x==null || string.IsNullOrEmpty(x.id) || !x.Conserved || !x.loaded.Valid);
            s.contacts.RemoveAll(x=>x==null || string.IsNullOrEmpty(x.a) || string.IsNullOrEmpty(x.b) || x.a==x.b);
            s.groups.RemoveAll(x=>x==null || string.IsNullOrEmpty(x.id) || string.IsNullOrEmpty(x.owner));
            s.landings.RemoveAll(x=>x==null || string.IsNullOrEmpty(x.id));
            // A repeated record in a recovered sidecar must never represent a second shipment.
            var ids=new HashSet<string>(StringComparer.Ordinal);
            s.freight.RemoveAll(r=>!ids.Add(r.id));
            ids.Clear();s.groups.RemoveAll(g=>!ids.Add(g.id));
            ids.Clear();s.landings.RemoveAll(r=>!ids.Add(r.id));
            if(!Finite(s.frontierClock))s.frontierClock=-1;
            if(!Finite(s.nextFrontierSurvey))s.nextFrontierSurvey=0;
            foreach(var p in s.programs)
            {
                if(p==null)continue;
                if(p.frontier==null)p.frontier=new FrontierState();
                var f=p.frontier;
                f.loyalty=Percent(f.loyalty); f.autonomy=Percent(f.autonomy);
                f.defence=Math.Min(3,Math.Max(0,f.defence));
                f.birthsPending=Math.Min(24,Math.Max(0,f.birthsPending));
                f.food=Math.Max(0,f.food); f.wood=Math.Max(0,f.wood);
                f.exportFood=Math.Max(0,Math.Min(f.food,f.exportFood));
                if(f.enemies==null)f.enemies=new string[0];
                if(f.policy!="charter" && f.policy!="tribute")f.policy="balanced";
                if(!Finite(f.nextDefence))f.nextDefence=0;
                if(!Finite(f.nextDecision))f.nextDecision=0;
                if(!Finite(f.nextDispatch))f.nextDispatch=0;
                if(!Finite(f.nextNaval))f.nextNaval=0;
                if(!Finite(f.nextStrategy))f.nextStrategy=0;
                if(!Finite(f.nextLanding))f.nextLanding=0;
                if(!Finite(f.foodClock) || f.foodClock<0 || f.foodClock>=15)f.foodClock=0;
                if(!Finite(f.demographicClock) || f.demographicClock<0 || f.demographicClock>=60)f.demographicClock=0;
                f.storedFood=Math.Max(0,f.storedFood);f.storedWood=Math.Max(0,f.storedWood);
                if(f.independent)f.mode="free";
            }
            Prune(s);
        }

        internal static void Prune(SpaceSave s)
        {
            // Never trim freight waiting for a storage slot, or a force in transit.
            for(int i=0;s.freight.Count>100 && i<s.freight.Count;i++)
                if(!s.freight[i].Open)s.freight.RemoveAt(i--);
            for(int i=0;s.landings.Count>50 && i<s.landings.Count;i++){
                string phase=s.landings[i].stage;
                if(phase==LandingOrder.Landed || phase==LandingOrder.Withdrawn || phase==LandingOrder.Failed)
                    s.landings.RemoveAt(i--);
            }
        }
        static bool Finite(double v){return !double.IsNaN(v) && !double.IsInfinity(v);}
        internal static double Percent(double v){return double.IsNaN(v)?0:Math.Max(0,Math.Min(100,v));}
    }
}
