using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Galaxy
{
    internal static class GalaxyOverview
    {
        sealed class Stamp
        {
            internal int width,height;
            internal Color32[] dots;
        }
        static readonly Dictionary<string,Stamp> icons=new Dictionary<string,Stamp>();
        static Dictionary<int,Color32> pixels=new Dictionary<int,Color32>(),scratch=new Dictionary<int,Color32>();
        static readonly Dictionary<long,SpaceProgram> owners=new Dictionary<long,SpaceProgram>();
        static readonly HashSet<int> covered=new HashSet<int>();
        static MapStats map;
        static string planet;
        static float next;
        static bool low,reported;
        static Color32[] cloud;

        static Stamp Downsample(SpaceBuildingVisuals.PendingSprite info)
        {
            Stamp stamp;
            if(icons.TryGetValue(info.key,out stamp))return stamp;
            var rows=SpaceBuildingVisuals.Artwork(info);
            int w=info.stage==5 || info.kind==SpaceTechBuildings.FusionLabId || info.kind==FusionFood.Id?12:
                info.kind=="type_bonfire"?4:info.kind=="type_stockpile"?6:info.kind=="type_house"?6:8;
            int h=Mathf.Clamp(Mathf.RoundToInt(rows.Length*w/(float)rows[0].Length),4,16);
            stamp=new Stamp{width=w,height=h,dots=new Color32[w*h]};
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                int r=0,g=0,b=0,n=0,total=0,light=0;
                for(int j=y*rows.Length/h;j<(y+1)*rows.Length/h;j++){
                    var row=rows[rows.Length-1-j];
                    for(int i=x*row.Length/w;i<(x+1)*row.Length/w;i++){
                        total++;
                        Color32 c;
                        if(row[i]=='.' || !SpaceIcons.Palette.TryGetValue(row[i],out c))continue;
                        r+=c.r;g+=c.g;b+=c.b;n++;
                        if(row[i]=='Y' || row[i]=='L')light++;
                    }
                }
                if(n==0 || n*4<total)continue;
                float shade=y==0?.66f:x==w-1?.79f:1;
                var dot=new Color32((byte)(r*shade/n),(byte)(g*shade/n),(byte)(b*shade/n),255);
                if(light*6>=n && light>0)dot=SpaceIcons.Palette[info.kind=="type_bonfire"?'Y':'L'];
                stamp.dots[x+y*w]=dot;
            }
            return icons[info.key]=stamp;
        }

        static void Build(string id)
        {
            owners.Clear();scratch.Clear();covered.Clear();
            var data=SpaceRuntime.Data;
            if(data==null || !SpaceRuntime.Enabled || GalaxyRuntime.Disabled || GalaxyRuntime.Save==null)return;
            foreach(var p in data.programs)
                if(p!=null && p.active && p.planetId==id)owners[p.kingdomId]=p;
            if(owners.Count==0)return;
            FusionDistrict.Overview(scratch,owners);
            foreach(var b in World.world.buildings.getSimpleList()){
                if(b==null || b.asset==null || !b.asset.city_building || b.kingdom==null || !b.isAlive() || b.isOnRemove())continue;
                SpaceProgram p;
                SpaceBuildingVisuals.PendingSprite info;
                if(!owners.TryGetValue(b.kingdom.id,out p) ||
                    !SpaceBuildingVisuals.Describe(b,SpaceTech.Stage(p),id,p.motherProgram!=null && id!="earth",GalaxyRuntime.Save.seed,out info))continue;
                foreach(var t in b.tiles){
                    if(t==null)continue;
                    int index=t.data.tile_id;
                    covered.Add(index);
                    if(!scratch.ContainsKey(index))scratch[index]=t.getColor();
                }
                var art=Downsample(info);
                for(int j=0;j<art.height;j++)for(int i=0;i<art.width;i++){
                    var color=art.dots[i+j*art.width];
                    if(color.a==0)continue;
                    var t=World.world.GetTile(b.data.mainX+i-art.width/2,b.data.mainY+j);
                    if(t==null)continue;
                    int index=t.data.tile_id;
                    scratch[index]=color;
                    covered.Add(index);
                }
            }
            // Keep native map symbols for untouched buildings on developed land.
            foreach(var t in World.world.buildings.getSimpleList()){
                if(t==null || t.asset==null || !t.asset.city_building || t.tiles==null)continue;
                foreach(var tile in t.tiles)
                    if(tile!=null && !covered.Contains(tile.data.tile_id))scratch.Remove(tile.data.tile_id);
            }
        }
        static void Refresh(bool force)
        {
            var world=MapBox.instance;
            if(world==null || world.tiles_list==null || world.map_stats==null || world.tiles_dirty==null)return;
            var id=GalaxyRuntime.LoadedPlanetId;
            bool changed=map!=world.map_stats || planet!=id;
            if(changed){pixels.Clear();cloud=null;map=world.map_stats;planet=id;}
            if(!force && !changed && Time.unscaledTime<next)return;
            next=Time.unscaledTime+.8f;
            try{
                Build(id);
                var sky=PlanetAtmosphere.Overview;
                if(sky!=cloud && sky!=null && sky.Length==world.tiles_list.Length){
                    foreach(var t in world.tiles_list)if(t!=null)world.tiles_dirty.Add(t);
                }
                cloud=sky;
                foreach(var pair in pixels)
                    if(!scratch.ContainsKey(pair.Key))world.tiles_dirty.Add(world.tiles_list[pair.Key]);
                foreach(var pair in scratch){
                    Color32 old;
                    if(!pixels.TryGetValue(pair.Key,out old) || !old.Equals(pair.Value))
                        world.tiles_dirty.Add(world.tiles_list[pair.Key]);
                }
                var swap=pixels;pixels=scratch;scratch=swap;
            }catch(System.Exception e){if(!reported)GalaxyLog.Warn("overview: "+e);reported=true;}
        }
        internal static void Pump()
        {
            if(!Config.game_loaded || SmoothLoader.isLoading() || PlanetSwitcher.Switching || GalaxyView.Active ||
                MapBox.instance==null || !MapBox.isRenderMiniMap()){low=false;return;}
            Refresh(!low);low=true;
        }
        internal static void Snapshot(string id,Color32[] output)
        {
            if(id!=GalaxyRuntime.LoadedPlanetId)return;
            try{
                Build(id);
                foreach(var pair in scratch){
                    var tile=World.world.tiles_list[pair.Key];
                    output[tile.y*MapBox.width+tile.x]=pair.Value;
                }
            }catch(System.Exception e){GalaxyLog.Warn("overview snapshot: "+e.Message);}
        }
        [HarmonyPatch(typeof(MapBox),"redrawMiniMap")]
        static class Preview
        {
            static void Prefix(bool pForce){if(pForce && !SmoothLoader.isLoading())Refresh(true);}
        }
        [HarmonyPatch(typeof(MapBox),"updateDirtyTile")]
        static class Raster
        {
            static bool Prefix(MapBox __instance,WorldTile pTile)
            {
                if(map!=__instance.map_stats || planet!=GalaxyRuntime.LoadedPlanetId || Config.EVERYTHING_MAGIC_COLOR)return true;
                int i=pTile.data.tile_id;
                Color32 c;
                if(pixels.TryGetValue(i,out c))__instance.world_layer.pixels[i]=c;
                else if(cloud!=null && i<cloud.Length && !pTile.hasBuilding() && pTile.main_type==PlanetAtmosphere.EnsureTile())
                    __instance.world_layer.pixels[i]=cloud[i];
                else return true;
                return false;
            }
        }
    }
}
