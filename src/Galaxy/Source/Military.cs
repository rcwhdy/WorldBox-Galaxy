using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ai.behaviours;

namespace Galaxy
{
    internal static class Military
    {
        sealed class Model
        {
            internal int era,kind;
            internal Sprite hand;
        }
        static readonly Dictionary<EquipmentAsset,Model> Models=new Dictionary<EquipmentAsset,Model>();
        static bool ready;
        internal static void Register()
        {
            var lib=AssetManager.items;
            if(ready || lib==null || !lib.has("shotgun") || !lib.has("armor_steel")) return;
            for(int era=-1;era<=5;era++)
            for(int k=0;k<4;k++)
            {
                if(!Arsenal.Allowed(era,k,era)) continue;
                bool armor=k==1,vehicle=k>=2;
                string id=Arsenal.Id(era,k);
                string source=armor?(era<0?"armor_bronze":era==0?"armor_iron":"armor_steel"):
                    era<1?(vehicle?"bow_wood":era<0?"spear_bronze":"sword_iron"):era==5?"alien_blaster":"shotgun";
                var template=lib.get(source);
                if(template==null) throw new InvalidOperationException("Missing equipment "+source);
                var item=lib.has(id)?lib.get(id):lib.clone(id,source);
                item.base_stats=(BaseStats)template.base_stats.Clone();
                item.is_pool_weapon=false;
                item.pool_rate=0;
                item.show_in_meta_editor=!vehicle;
                item.show_for_unlockables_ui=!vehicle;
                item.can_be_given=item.can_be_removed=!vehicle;
                if(!vehicle){
                    item.unlocked_with_achievement=false;
                    item.achievement_id=null;
                    item.needs_to_be_explored=false;
                    item.material="basic";
                }
                item.show_in_knowledge_window=!vehicle;
                item.translation_key="item_"+id;
                item.equipment_value=120+40*(era+1)+(vehicle?160:0);
                var art=MilitaryArt.Get(era,k);
                item.gameplay_sprites=template.gameplay_sprites;
                // Keep the original hand atlas for the worker-thread prepass.
                // The final main-thread pass supplies the model's own artwork.
                item.cached_sprite=art;
                if(armor) item.base_stats["armor"]=4+3*(era+1);
                else {
                    item.base_stats["damage"]=7+4*(era+1)+(vehicle?9:0);
                    if(era>=1 || vehicle){
                        item.base_stats["range"]=7+2*(era+1)+(vehicle?4:0);
                        item.base_stats["projectiles"]=1;
                        item.base_stats["damage_range"]=0.25f;
                        if(era>=1 && era<5) item.projectile=k==2 && era<4?"cannonball":"shotgun_bullet";
                    }
                    if(era>=3 && !vehicle) item.base_stats["attack_speed"]=0.35f;
                    if(vehicle){
                        item.base_stats["speed"]=k==3?48:era<=0?14:8;
                        item.base_stats["armor"]=k==3?7:10+era*2;
                        item.base_stats["health"]=k==3?35:60+era*12;
                    }
                }
                Models[item]=new Model{era=era,kind=k,
                    hand=k==Arsenal.Weapon?SpaceIcons.Military(id+"_hand",MilitaryPixels.Hand(era)):null};
                if(!vehicle && !LocalizedTextManager.stringExists(id+"_description"))
                    LocalizedTextManager.add(id+"_description", SpaceTech.StageName(era,GalaxyCfg.English)+
                        (GalaxyCfg.English?(armor?" · Body armour":" · Infantry weapon"):(armor?" · 单兵防具":" · 步兵武器")));
                if(!LocalizedTextManager.stringExists(item.translation_key))
                    LocalizedTextManager.add(item.translation_key,Arsenal.Name(era,k,GalaxyCfg.English));
            }
            VehicleUnits.Register();
            ready=true;
            GalaxyLog.Info("Military equipment registered: "+Models.Count);
        }

        [HarmonyPatch(typeof(ItemLibrary),"loadSprites")]
        static class RefreshSprites
        {
            static void Postfix()
            {
                foreach(var pair in Models)
                    if(pair.Value.kind!=1)
                        pair.Key.gameplay_sprites=SpriteTextureLoader.getSpriteList(pair.Key.path_gameplay_sprite);
            }
        }

        static Model Get(Item item)
        {
            Model m;
            return item!=null && item.asset!=null && Models.TryGetValue(item.asset,out m)?m:null;
        }
        const string Recipient="galaxy_gift_recipient";

        // Both the equipment editor and loot rain generate player items.
        // Bind the exception to this recipient, never to a future looter.
        [HarmonyPatch(typeof(ItemManager),"generateItem")]
        static class PlayerGift
        {
            static void Postfix(Item __result,bool pByPlayer,Actor pActor)
            {
                if(!pByPlayer || pActor==null || !ready) return;
                var model=Get(__result);
                if(model==null || model.kind>=Arsenal.Land) return;
                __result.data.set(Recipient,pActor.id);
                __result.data.name=Arsenal.Name(model.era,model.kind,GalaxyCfg.English);
            }
        }

        static bool Replaceable(ActorEquipmentSlot slot)
        {
            var old=slot.getItem();
            return old==null || (old.isDestroyable() && !old.data.created_by_player && slot.canChangeSlot());
        }
        static void Retire(ActorEquipmentSlot slot,City city)
        {
            var old=slot.getItem();
            if(old==null) return;
            slot.takeAwayItem();
            if(Get(old)==null || !old.isDestroyable() || old.data.created_by_player) city.tryToPutItem(old);
            // WorldBox reclaims unowned, non-favourite items on its next sweep.
        }
        static bool Issue(Actor a,City city,int era,int kind)
        {
            var slot=kind==1?a.equipment.armor:a.equipment.weapon;
            if(!Replaceable(slot)) return false;
            var asset=AssetManager.items.get(Arsenal.Id(era,kind));
            if(kind!=1 && (asset.gameplay_sprites==null || asset.gameplay_sprites.Length==0))
                asset.gameplay_sprites=SpriteTextureLoader.getSpriteList(asset.path_gameplay_sprite);
            if(kind!=1 && (asset.gameplay_sprites==null || asset.gameplay_sprites.Length==0)) return false;
            var item=World.world.items.generateItem(asset,city.kingdom,city.name,0,a);
            item.data.name=Arsenal.Name(era,kind,GalaxyCfg.English);
            Retire(slot,city);
            a.equipment.setItem(item,a);

            return true;
        }

        static void Validate(Actor a,ActorEquipmentSlot slot,City city,int era)
        {
            var m=Get(slot.getItem());
            if(m==null) return;
            if(m.kind>=2){
                VehicleUnits.Store(city,m.era,m.kind,slot.getItem().isFavorite());
                var old=slot.getItem();
                slot.takeAwayItem();
                old.setFavorite(false);
                a.setStatsDirty();
                return;
            }
            if(slot.getItem().data.created_by_player){
                long recipient;
                slot.getItem().data.get(Recipient,out recipient,-1L);
                if(recipient==a.id) return;
            }
            if(!Arsenal.Allowed(m.era,m.kind,era)){
                Retire(slot,city);
                a.setStatsDirty();
            }
        }

        internal static void Survey(SpaceProgram p,Kingdom kingdom,double now)
        {
            Register();
            if(!ready) return;
            int era=SpaceTech.Stage(p);
            p.vehiclePlants=p.landUnits=p.airUnits=0;
            int troops=0;
            var crew=new List<Actor>();
            City site=null;
            bool pending=false;
            foreach(var city in kingdom.cities)
            {
                if(city==null || city.kingdom!=kingdom) continue;
                Building plant=null;
                foreach(var b in city.buildings)
                {
                    if(b==null || b.asset==null || b.asset.id!=Arsenal.Factory || !b.isAlive() || b.isOnRemove()) continue;
                    pending=true;
                    if(b.isUsable() && !b.isUnderConstruction() && !b.isAbandoned()){p.vehiclePlants++;plant=b;}
                }
                if(site==null && city.under_construction_building==null && !city.isGettingCaptured() &&
                   !city.isInDanger() && SpaceTechBuildings.CanBuild(SpaceTechBuildings.VehicleOrder,city)) site=city;
                foreach(var a in city.units)
                {
                    if(a==null || a.kingdom!=kingdom || !a.isAlive() || VehicleUnits.Identify(a)!=null || a.equipment==null) continue;
                    Validate(a,a.equipment.weapon,city,era);
                    Validate(a,a.equipment.armor,city,era);
                    if(!a.isWarrior() || !a.canUseItems() || a.city!=city) continue;
                    troops++;
                    crew.Add(a);
                }
                VehicleUnits.Survey(city,p,plant,era,now);
            }
            if(!pending && site!=null && troops>0 && now>=p.nextVehicleBuild){
                p.nextVehicleBuild=now+12;
                CityBehBuild.tryToBuild(site,AssetManager.buildings.get(Arsenal.Factory));
            }
            if(troops==0 || now<p.nextEquipment) return;
            p.nextEquipment=now+4;
            int kits=3+p.vehiclePlants;
            foreach(var a in crew)
            {
                if(kits<=0) break;
                var m=Get(a.equipment.weapon.getItem());
                var armor=Get(a.equipment.armor.getItem());
                bool issued=false;
                if(m==null || (m.kind==0 && m.era!=era)) issued=Issue(a,a.city,era,0);
                if(armor==null || armor.era!=era) issued|=Issue(a,a.city,era,1);
                if(issued) kits--;
            }
        }

        // Equipment can arrive through a battlefield transfer or a captured store.
        // Do not interrupt deserialization before a kingdom has been restored.
        [HarmonyPatch(typeof(ActorEquipmentSlot),"setItem")]
        static class CheckTransfer
        {
            static void Postfix(ActorEquipmentSlot __instance,Actor pActor)
            {
                if(!ready || pActor==null || pActor.city==null || pActor.kingdom==null ||
                   !SpaceRuntime.Enabled || PlanetSwitcher.Switching || Get(__instance.getItem())==null ||
                   !Config.game_loaded || SmoothLoader.isLoading()) return;
                var p=SpaceRuntime.FindProgram(GalaxyRuntime.LoadedPlanetId+":"+pActor.kingdom.id);
                if(p!=null && p.active) Validate(pActor,__instance,pActor.city,SpaceTech.Stage(p));
            }
        }

        [HarmonyPatch(typeof(ActorEquipmentSlot),"takeAwayItem")]
        static class Disembark
        {
            static void Prefix(ActorEquipmentSlot __instance)
            {
                if(!ready || __instance.type!=EquipmentType.Weapon) return;
                var item=__instance.getItem();
                var m=Get(item);
                if(m==null || m.kind!=3) return;
                var a=item.getActor();
                if(a!=null && a.asset!=null){
                    a.setFlying(a.asset.flying);
                    if(!a.asset.flying) a.hitbox_bonus_height=a.asset.default_height;
                }
            }
        }
        [HarmonyPatch(typeof(ActorManager),"precalculateRenderDataNormal")]
        static class Vehicles
        {
            static void Postfix(ActorManager __instance)
            {
                if(!ready || GalaxyRuntime.Disabled || !SpaceRuntime.Enabled) return;
                var d=__instance.render_data;
                var visible=__instance.visible_units;
                for(int i=0;i<visible.count;i++){
                    var a=visible.array[i];
                    if(!d.has_normal_render[i] || a==null || !a.isAlive()) continue;
                    var vehicle=VehicleUnits.Identify(a);
                    if(vehicle!=null){
                        d.main_sprite_colored[i]=vehicle.sprite;
                        d.has_item[i]=false;
                        d.rotations[i]=Vector3.zero;
                        VehicleMotion.Render(a,vehicle,d,i);
                        continue;
                    }
                    if(a.equipment==null) continue;
                    var m=Get(a.equipment.weapon.getItem());
                    if(m==null) continue;
                    if(m.kind==Arsenal.Weapon && d.has_item[i] &&
                       ReferenceEquals(a.getCachedHandRendererAsset(),a.equipment.weapon.getItem().asset))
                        d.item_sprites[i]=m.hand;
                }
            }
        }
    }
}
