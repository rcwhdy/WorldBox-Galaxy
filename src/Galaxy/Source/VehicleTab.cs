using System;
using System.Collections.Generic;
using NeoModLoader.General;
using NeoModLoader.General.UI.Tab;
using UnityEngine;

namespace Galaxy
{
    internal static class VehicleTab
    {
        const string Id="galaxy_vehicles";
        static PowersTab page;
        static bool attempted;
        static void Label(string key,string cn,string en)
        {
            if(!LocalizedTextManager.stringExists(key)) LocalizedTextManager.add(key,GalaxyCfg.English?en:cn);
        }
        internal static void Ensure()
        {
            if(attempted || page!=null || !Config.game_loaded || SmoothLoader.isLoading() ||
               CanvasMain.instance==null || AssetManager.powers==null ||
               !AssetManager.powers.has("$template_spawn_actor$")) return;
            attempted=true;
            try{
                VehicleUnits.Register();
                Label(Id,"星系","Galaxy");
                Label(Id+"_info","放置战车和飞机","Deploy vehicles and aircraft");
                page=NeoModLoader.General.UI.Tab.TabManager.CreateTab(Id,Id,Id+"_info",SpaceIcons.GetBase(),"");
                page.SetLayout(new List<string>{"land","air"});
                foreach(var m in VehicleUnits.All){
                    var model=m;
                    string key=model.asset.id;
                    var power=AssetManager.powers.clone(key,"$template_spawn_actor$");
                    power.name=key;
                    power.actor_asset_id=key;
                    power.sprite_icon=model.sprite;
                    model.asset.power_id=key;
                    model.asset.needs_to_be_explored=false;
                    model.asset.unlocked_with_achievement=false;
                    Label(power.getLocaleID(),Arsenal.Name(model.era,model.kind,false),Arsenal.Name(model.era,model.kind,true));
                    Label(power.getDescriptionID(),SpaceTech.StageName(model.era,false)+" · 在城市内放置可加入当地军队",
                        SpaceTech.StageName(model.era,true)+" · Place in a city to join its army");
                    power.click_action=(tile,id)=>VehicleUnits.Place(model,tile);
                    var button=PowerButtonCreator.CreateGodPowerButton(key,model.sprite);
                    page.AddPowerButton(model.kind==Arsenal.Air?"air":"land",button);
                }
                page.UpdateLayout();
                GalaxyLog.Info("Vehicle tab ready: "+VehicleUnits.All.Count);
            }catch(Exception ex){GalaxyLog.Error("Vehicle tab failed: "+ex);}
        }
    }
}
