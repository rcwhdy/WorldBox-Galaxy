using System;
using System.IO;
using HarmonyLib;

namespace Galaxy
{
    [HarmonyPatch(typeof(SaveManager),"saveMapData")]
    internal static class SlotSaveHook
    {
        internal sealed class Pending
        {
            internal string folder,map;
            internal bool manual;
            internal DateTime before;
            internal GalaxySave snapshot;
        }

        static void Prefix(string pFolder,bool pCompress,out Pending __state)
        {
            __state=null;
            if(GalaxyRuntime.Disabled || GalaxyRuntime.LoadedPlanet==null || SpaceRuntime.Data==null ||
               SpaceRuntime.UnsupportedSchema || string.IsNullOrEmpty(pFolder)) return;
            try
            {
                var planet=GalaxyRuntime.LoadedPlanet;
                string folder=SaveManager.folderPath(pFolder);
                var stats=MapBox.instance.map_stats;
                if(stats.custom_data==null) stats.custom_data=new SaveCustomData();
                if(PlanetSwitcher.Switching)
                {
                    // Internal maps are loaded by PlanetSwitcher with a shared
                    // runtime, not as a new user slot.
                    var internalMap=GalaxyRuntime.Save;
                    if(planet.id==internalMap.slotPlanetId)
                        SlotSnapshot.Embed(stats.custom_data,internalMap,SpaceRuntime.Data);
                    else
                    {
                        var copy=GalaxyJson.Parse(Newtonsoft.Json.JsonConvert.SerializeObject(internalMap,GalaxyJson.Settings));
                        copy.slotPlanetId=copy.currentPlanetId=planet.id;
                        SlotSnapshot.Embed(stats.custom_data,copy,SpaceRuntime.Data);
                    }
                    return;
                }
                bool manual=pCompress && SlotSnapshot.Same(folder,SaveManager.currentSavePath);
                if(!manual && pCompress) return;
                GalaxyRuntime.SyncClock();
                SpaceRuntime.FlushPlanets();
                KingdomSurvey.Capture(planet);
                var snapshot=SlotSnapshot.Prepare(GalaxyRuntime.Save,GalaxyRuntime.HomePath,folder,planet.id);
                SlotSnapshot.Embed(stats.custom_data,snapshot,SpaceRuntime.Data);
                string file=Path.Combine(folder,pCompress?"map.wbox":"map.wbax");
                __state=new Pending{folder=folder,map=file,manual=manual,before=File.GetLastWriteTimeUtc(file),snapshot=snapshot};
            }
            catch(Exception e){ GalaxyLog.Error("Preparing galaxy save failed: "+e); }
        }

        static void Postfix(Pending __state)
        {
            try
            {
                if(__state==null)
                {
                    if(PlanetSwitcher.Switching && GalaxyRuntime.LoadedPlanet!=null)
                        SpaceRuntime.OnPlanetSaved(GalaxyRuntime.LoadedPlanetId);
                    return;
                }
                var s=__state;
                if(!File.Exists(s.map) || new FileInfo(s.map).Length==0 || File.GetLastWriteTimeUtc(s.map)==s.before)
                    return;
                if(s.manual)
                {
                    var live=GalaxyRuntime.Save;
                    live.slotPlanetId=s.snapshot.slotPlanetId;
                    live.currentPlanetId=s.snapshot.currentPlanetId;
                    live.slotRevision=s.snapshot.slotRevision;
                    live.planetStorage=s.snapshot.planetStorage;
                    GalaxyRuntime.HomePath=s.folder;
                    SpaceRuntime.HomePath=s.folder;
                    GalaxyRuntime.RememberHome();
                    SpaceRuntime.OnPlanetSaved(live.currentPlanetId);
                }
                else SpaceJson.Save(Path.Combine(s.folder,"galaxy.space.json"),SpaceRuntime.Data);
                GalaxyJson.Save(Path.Combine(s.folder,"galaxy.json"),s.snapshot);
                GalaxyLog.Info("Saved galaxy with map "+s.map);
            }
            catch(Exception e){GalaxyLog.Error("Galaxy companion save failed: "+e);}
        }
    }
}
