using System;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class FrontierRelations
    {
        internal static SpaceProgram Find(SpaceSave save,string key)
        {
            if(save==null || string.IsNullOrEmpty(key))return null;
            foreach(var p in save.programs)if(p!=null && p.key==key)return p;
            return null;
        }
        internal static bool Dependent(SpaceProgram p)
        {
            return p!=null && !string.IsNullOrEmpty(p.motherProgram) && !p.frontier.independent;
        }
        internal static string Patron(SpaceProgram p){return Dependent(p)?p.motherProgram:p.key;}
        internal static bool Family(SpaceProgram a,SpaceProgram b)
        {
            if(a==null || b==null)return false;
            return a.key==b.key || Patron(a)==b.key || Patron(b)==a.key || Patron(a)==Patron(b);
        }
        internal static StarContact Get(SpaceSave save,string a,string b)
        {
            if(a==null || b==null || a==b)return null;
            foreach(var pair in save.contacts)
                if((pair.a==a && pair.b==b) || (pair.a==b && pair.b==a))return pair;
            return null;
        }
        internal static StarContact Set(SpaceSave save,string a,string b,string state,double now)
        {
            if(string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a==b)return null;
            var contact=Get(save,a,b);
            if(contact==null){
                contact=new StarContact{a=a,b=b};
                save.contacts.Add(contact);
            }
            if(contact.status!=state){contact.status=state;contact.since=now;}
            return contact;
        }
        internal static bool Enemies(SpaceSave save,SpaceProgram a,SpaceProgram b)
        {
            if(a==null || b==null || !a.active || !b.active || a.key==b.key)return false;
            // Native wars on the same map always take precedence. Never look up
            // a foreign kingdom by its numeric ID on the current WorldBox map.
            if(a.planetId==b.planetId)
                return Array.IndexOf(a.frontier.enemies,b.key)>=0 || Array.IndexOf(b.frontier.enemies,a.key)>=0;
            var treaty=Get(save,a.key,b.key);
            if(treaty!=null && treaty.status!=StarContact.Open)return treaty.status==StarContact.War;
            if(Family(a,b))return false;
            var pa=Dependent(a)?Find(save,a.motherProgram):a;
            var pb=Dependent(b)?Find(save,b.motherProgram):b;
            if(pa==null || pb==null || pa==pb || !pa.active || !pb.active)return false;
            if(Get(save,pa.key,pb.key)?.status==StarContact.War)return true;
            return Array.IndexOf(pa.frontier.enemies,pb.key)>=0 || Array.IndexOf(pb.frontier.enemies,pa.key)>=0;
        }
        internal static bool Trade(SpaceSave s,SpaceProgram a,SpaceProgram b)
        {
            return a!=null && b!=null && a.active && b.active && a.planetId!=b.planetId &&
                !Enemies(s,a,b) && (Family(a,b) || Get(s,a.key,b.key)?.status==StarContact.Trade);
        }
        internal static bool Discover(SpaceSave s,SpaceProgram a,SpaceProgram b,double now)
        {
            if(a==null || b==null || a==b || !a.active || !b.active || a.planetId==b.planetId ||
               Get(s,a.key,b.key)!=null)return false;
            if(!Family(a,b) && !a.probed.Contains(b.planetId) && !b.probed.Contains(a.planetId) &&
               !a.landed.Contains(b.planetId) && !b.landed.Contains(a.planetId))return false;
            Set(s,a.key,b.key,StarContact.Open,now);
            return true;
        }

        // A colony is already a distinct native kingdom. Independence ends its
        // obligations and automatic supply contract while preserving its origin.
        internal static void Emancipate(SpaceSave s,SpaceProgram p,bool rebel,double now)
        {
            if(!Dependent(p))return;
            var f=p.frontier;
            f.formerParent=p.motherProgram;
            f.independent=true;f.mode="free";f.autonomy=100;
            Set(s,p.key,p.motherProgram,rebel?StarContact.War:StarContact.Trade,now);
        }

        internal static int FoodGoal(SpaceProgram p)
        {return p.frontier.needsFood?Math.Max(24,Math.Min(180,p.population*3+12)):0;}
        internal static bool Hungry(SpaceProgram p)
        {return p.frontier.needsFood && p.frontier.food+p.supplyFood<FoodGoal(p)/3;}

        // Background shifts only spend the frozen food snapshot. Births remain
        // a finite queue until a safe local settlement can accept a new resident.
        internal static void RemoteLife(SpaceProgram p,double dt)
        {
            var f=p.frontier;
            if(!f.surveyed || dt<=0 || p.remote==null || p.population<=0 || p.cities<=0)return;
            f.foodClock+=dt;
            int seasons=(int)(f.foodClock/15);
            f.foodClock-=seasons*15;
            for(int i=0;i<seasons;i++)
            {
                if(f.needsFood){
                    int need=Math.Max(1,(p.population+f.birthsPending+15)/16);
                    int used=Math.Min(f.food,need);
                    f.food-=used;p.remote.usedFood+=used;
                    f.provisionsUsed+=used;
                    f.exportFood=Math.Max(0,f.food-f.foodReserve);
                    f.shortage=used<need?Math.Min(1000,f.shortage+1):Math.Max(0,f.shortage-1);
                }
                if(!Hungry(p) && f.shortage==0 && p.population+f.birthsPending<f.housing &&
                   f.birthsPending<24 && p.population>=2)
                {
                    f.demographicClock+=15;
                    if(f.demographicClock>=60){
                        f.demographicClock-=60;
                        f.birthsPending+=Math.Min(24-f.birthsPending,Math.Min(f.housing-p.population-f.birthsPending,
                            Math.Max(1,p.population/80)));
                    }
                }
            }
        }

        internal static string Govern(SpaceSave save,SpaceProgram p,double now)
        {
            if(!Dependent(p) || !p.active)return null;
            var f=p.frontier;
            if(f.founded<0)f.founded=now;
            var mother=Find(save,p.motherProgram);
            if(mother==null || !mother.active){
                Emancipate(save,p,false,now);return "Succession";
            }
            if(f.nextDecision<=0)f.nextDecision=now+60;
            if(!f.surveyed || p.cities<=0){f.nextDecision=now+60;return null;}
            if(f.nextDecision>now)return null;
            int years=Math.Min(100,(int)((now-f.nextDecision)/60)+1);
            f.nextDecision+=years*60;
            string result=null;
            for(int i=0;i<years;i++){
                bool shortage=Hungry(p) || f.shortage>=2;
                bool relief=now-f.lastAid<120 && f.lastAid>=0;
                bool selfSufficient=!shortage && (f.food>=FoodGoal(p) || !f.needsFood) &&
                    (p.industry.madeParts || p.foodPlants>0 || f.localFarms>0);
                f.shortYears=shortage?Math.Min(200,f.shortYears+1):0;
                f.loyalty=FrontierData.Percent(f.loyalty+(shortage?-10:1)+(relief?5:0)+
                    (f.policy=="tribute"?-6:f.policy=="charter"?3:0));
                f.autonomy=FrontierData.Percent(f.autonomy+1+(selfSufficient?4:0)+
                    (p.population>=30?2:0)+(f.policy=="charter"?4:0)+(shortage?2:0));
                if(f.loyalty<=15 && now-f.founded>=240 && p.population>=3){
                    Emancipate(save,p,true,now);return "Revolt";
                }
                if(f.autonomy>=100 && f.loyalty>=55 && selfSufficient && p.population>=12){
                    Emancipate(save,p,false,now);return "Independent";
                }
                if(f.autonomy>=50 && f.mode=="dependent"){f.mode="autonomous";result="Autonomy";}
            }
            return result;
        }
    }
}
