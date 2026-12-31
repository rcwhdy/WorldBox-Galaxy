using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Galaxy
{
    internal static class VehicleUnits
    {
        internal sealed class Type
        {
            internal int era,kind;
            internal ActorAsset asset;
            internal Sprite sprite;
        }
        static readonly Dictionary<ActorAsset,Type> Types=new Dictionary<ActorAsset,Type>();

        internal static ICollection<Type> All { get { return Types.Values; } }
        const string Manual="galaxy_placed_vehicle";
        static readonly Type[,] Catalog=new Type[7,4];

        internal static Type Identify(Actor a)
        {
            Type m;
            return a!=null && a.asset!=null && Types.TryGetValue(a.asset,out m)?m:null;
        }
        internal static void Register()
        {
            var lib=AssetManager.actor_library;
            if(lib==null || !lib.has("human")) throw new InvalidOperationException("Actor templates not loaded");
            var template=lib.get("human");
            for(int era=-1;era<=5;era++) for(int kind=2;kind<=3;kind++)
            {
                if(!Arsenal.Allowed(era,kind,era) || Catalog[era+1,kind]!=null) continue;
                string id="galaxy_unit_"+(era+1)+"_"+kind;
                // Keep the linked animation and citizen AI references. Mutable
                // actor lists and stat blocks belong only to this model.
                var asset=(ActorAsset)AccessTools.Method(typeof(object),"MemberwiseClone").Invoke(template,null);
                asset.id=id;
                asset.visible_on_minimap=false; // vanilla UnitLayer draws colored actors with this flag off
                asset.color=kind==3?new Color32(195,224,243,255):new Color32(75,88,95,255);
                asset.units=new HashSet<Actor>();
                asset.base_stats=(BaseStats)template.base_stats.Clone();
                asset.use_items=asset.take_items=asset.use_tool_items=asset.can_edit_equipment=false;
                asset.default_attack=Arsenal.Id(era,kind);
                asset.can_be_cloned=asset.can_turn_into_zombie=asset.can_evolve_into_new_species=false;
                asset.flying=asset.ignore_blocks=asset.ignore_tile_speed_multiplier=kind==3;
                asset.die_on_blocks=asset.die_in_lava=kind!=3;
                asset.disable_jump_animation=true;
                if(kind==3){
                    asset.update_z=false;
                    asset.very_high_flyer=true;
                    asset.default_height=1f;
                }

                asset.show_in_knowledge_window=false;
                asset.name_locale=id;
                var sprite=MilitaryArt.Get(era,kind);
                asset.cached_sprite=sprite;
                asset.need_colored_sprite=false;
                asset.has_override_sprite=true;
                asset.get_override_sprite=a=>sprite;
                if(!LocalizedTextManager.stringExists(id)) LocalizedTextManager.add(id,Arsenal.Name(era,kind,GalaxyCfg.English));
                lib.add(asset);
                var model=new Type{era=era,kind=kind,asset=asset,sprite=sprite};
                Types[asset]=Catalog[era+1,kind]=model;
            }
        }

        static void Enlist(Actor a,City city)
        {
            if(a.city!=city) a.joinCity(city);
            if(!a.isWarrior()) a.setProfession(UnitProfession.Warrior);
            if(a.army!=city.army){
                if(a.army!=null) a.removeFromArmy();
                a.setArmy(city.army);
            }
        }

        internal static bool Place(Type model,WorldTile tile)
        {
            if(tile==null || GalaxyRuntime.Disabled || GalaxyView.Active || PlanetSwitcher.Switching) return false;
            City city=tile.zone_city;
            if(city!=null && (city.isNeutral() || city.kingdom==null || !city.isAlive())) city=null;
            var sub=city==null?null:city.getMainSubspecies();
            var a=World.world.units.createNewUnit(model.asset.id,tile,true,0f,sub,null,false,true);
            if(a==null) return false;
            a.data.set(Manual,true);
            a.setName(Arsenal.Name(model.era,model.kind,GalaxyCfg.English)+" #"+a.id);
            if(city!=null){
                a.setMetasFromCity(city);
                Enlist(a,city);
            }
            if(model.kind==Arsenal.Air) a.setFlying(true);
            a.setStatsDirty();
            a.updateStats();
            a.restoreHealthPercent(1f);
            MusicBox.playSound("event:/SFX/UNIQUE/SpawnWhoosh",tile.pos.x,tile.pos.y);
            EffectsLibrary.spawn("fx_spawn",tile);
            return true;
        }

        static bool Placed(Actor a)
        {
            bool value;
            a.data.get(Manual,out value,false);
            return value;
        }

        static bool Spawn(City city,WorldTile origin,int era,int kind,bool favorite=false)
        {
            var m=Catalog[era+1,kind];
            if(m==null || origin==null || city.army==null || city.army.getCity()!=city) return false;
            WorldTile tile=null;
            for(int r=0;r<=6 && tile==null;r++)
            for(int x=-r;x<=r && tile==null;x++)
            for(int y=-r;y<=r;y++){
                if(Math.Max(Math.Abs(x),Math.Abs(y))!=r) continue;
                var t=World.world.GetTile(origin.pos.x+x,origin.pos.y+y);
                if(t!=null && t.zone_city==city && t.building==null && !t.Type.block && !t.is_liquid &&
                   !t.isOnFire() && (kind==3 || t.isSameIsland(origin))) {tile=t;break;}
            }
            if(tile==null) return false;
            var sub=city.getMainSubspecies();
            if(sub==null) return false;
            var a=World.world.units.createNewUnit(m.asset.id,tile,false,0f,sub,null,false,true);
            if(a==null) return false;
            try{
                a.setName(Arsenal.Name(era,kind,GalaxyCfg.English)+" #"+a.id);
                if(favorite && !a.isFavorite()) a.switchFavorite();
                a.setMetasFromCity(city);
                Enlist(a,city);
                if(kind==3) a.setFlying(true);
                a.setStatsDirty();
                a.updateStats();
                a.restoreHealthPercent(1f);
                return true;
            }catch{
                a.removeByMetamorphosis();
                throw;
            }
        }

        const string Next="galaxy_vehicle_due";
        internal static void Store(City city,int era,int kind,bool favorite)
        {
            string key=Arsenal.Id(era,kind);
            int n;
            city.data.get(key,out n,0);
            city.data.set(key,n+1);
            if(favorite){
                city.data.get(key+"_fav",out n,0);
                city.data.set(key+"_fav",n+1);
            }
        }

        internal static void Survey(City city,SpaceProgram p,Building plant,int era,double now)
        {
            var army=city.army;
            bool valid=army!=null && army.isAlive() && army.getCity()==city && army.getKingdom()==city.kingdom;
            int soldiers=0;
            if(valid) foreach(var a in army.units)
                if(a!=null && a.army==army && a.city==city && a.kingdom==city.kingdom &&
                   a.isAlive() && a.isWarrior() && Identify(a)==null) soldiers++;
            int land=0,air=0;
            var fleet=new List<Actor>();
            foreach(var a in city.units)
                if(a!=null && a.city==city && a.isAlive() && Identify(a)!=null) fleet.Add(a);
            foreach(var a in fleet){
                var m=Identify(a);
                if(m.era>era && !Placed(a)){
                    Store(city,m.era,m.kind,a.isFavorite());
                    a.removeByMetamorphosis();
                    continue;
                }
                if(valid && soldiers>0) Enlist(a,city);
                if(m.kind==2) land++; else air++;
            }
            p.landUnits+=land;
            p.airUnits+=air;
            if(!valid || soldiers==0) return;
            // Legacy vehicles and mothballed models belong to their home city.
            for(int k=2;k<=3;k++) for(int e=era;e>=-1;e--){
                if(!Arsenal.Allowed(e,k,era)) continue;
                string key=Arsenal.Id(e,k);
                int n;
                city.data.get(key,out n,0);
                if(n<=0) continue;
                int fav;
                city.data.get(key+"_fav",out fav,0);
                if(Spawn(city,plant==null?city.getTile():plant.current_tile,e,k,fav>0)){
                    if(fav>0) city.data.set(key+"_fav",fav-1);
                    city.data.set(key,n-1);
                    if(k==2) p.landUnits++; else p.airUnits++;
                }
                return;
            }
            if(plant==null) return;
            float due;
            city.data.get(Next,out due,0f);
            if(now<due) return;
            for(int k=2;k<=3;k++){
                int limit=Arsenal.Limit(era,k,soldiers,1);
                if(limit==0) continue;
                int cost=Arsenal.Parts(era,k);
                if(cost>0 && (p.industry==null || p.industry.parts<cost+2)) continue;
                Actor replace=null;
                if((k==2?land:air)>=limit){
                    foreach(var a in fleet){
                        var m=Identify(a);
                        if(a.isAlive() && m.kind==k && m.era<era && !Placed(a) && !a.isFavorite()){replace=a;break;}
                    }
                    if(replace==null) continue;
                }
                if(!Spawn(city,plant.current_tile,era,k)) continue;
                if(cost>0) p.industry.parts-=cost;
                city.data.set(Next,(float)(now+18));
                if(replace!=null) replace.removeByMetamorphosis();
                else if(k==2) p.landUnits++; else p.airUnits++;
                return;
            }
        }

        // Vehicles inherit citizen combat AI but have no founding rights.
        // Reject the decision before the game allocates a kingdom or city.
        [HarmonyPatch(typeof(Actor),"canBuildNewCity")]
        static class NoFounding
        {
            static bool Prefix(Actor __instance,ref bool __result){
                if(Identify(__instance)==null) return true;
                __result=false;
                return false;
            }
        }

        // BehJoinCity can also found a kingdom by reclaiming abandoned towns.
        [HarmonyPatch(typeof(City),"isPossibleToJoin")]
        static class NoNeutralTakeover
        {
            static bool Prefix(City __instance,Actor pActor,ref bool __result){
                if(Identify(pActor)==null || !__instance.isNeutral()) return true;
                __result=false;
                return false;
            }
        }

        [HarmonyPatch(typeof(Actor),"isUnitFitToRule")]
        static class NoDynasty
        {
            static bool Prefix(Actor __instance,ref bool __result){
                if(Identify(__instance)==null) return true;
                __result=false;
                return false;
            }
        }

        [HarmonyPatch(typeof(City),"setLeader")]
        static class NoCivilLeader
        {
            static bool Prefix(Actor pActor,bool pNew){return !pNew || Identify(pActor)==null;}
        }

        [HarmonyPatch(typeof(Actor),"canBreed")]
        static class NoBreeding
        {
            static bool Prefix(Actor __instance,ref bool __result){
                if(Identify(__instance)==null) return true;
                __result=false;return false;
            }
        }
        [HarmonyPatch(typeof(Actor),"needsFood")]
        static class Machine
        {
            static bool Prefix(Actor __instance,ref bool __result){
                if(Identify(__instance)==null) return true;
                __result=false;return false;
            }
        }
        // Native warrior totals include machine actors. Give them their own slots.
        [HarmonyPatch(typeof(City),"updateCityStatus")]
        static class VehicleSlots
        {
            static void Postfix(City __instance){
                foreach(var actor in __instance.units)
                    if(Identify(actor)!=null && actor.isAlive() && actor.isWarrior()) __instance.status.warrior_slots++;
            }
        }

        [HarmonyPatch(typeof(City),"checkIfWarriorStillOk")]
        static class Keep
        {
            static bool Prefix(Actor pActor,ref bool __result){
                if(Identify(pActor)==null) return true;
                __result=true;return false;
            }
        }
        // Citizen AI can still request crafting on machines with no equipment.
        // Returning false lets BehMakeItem finish and the AI advance normally.
        [HarmonyPatch(typeof(ItemCrafting), nameof(ItemCrafting.craftItem))]
        static class CraftGuard
        {
            static readonly HashSet<string> reported = new HashSet<string>();

            static bool Prefix(Actor pActor, ref bool __result)
            {
                if (pActor != null && pActor.equipment != null) return true;
                __result = false;
                string id = pActor?.asset?.id ?? "unknown";
                if (reported.Add(id))
                    GalaxyLog.Warn("Skipped crafting without equipment for actor type " + id);
                return false;
            }
        }

        [HarmonyPatch(typeof(City),"giveItem")]
        static class NoItems
        {
            static bool Prefix(Actor pActor){return Identify(pActor)==null;}
        }
    }
}
