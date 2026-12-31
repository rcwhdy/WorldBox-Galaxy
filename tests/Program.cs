using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using Galaxy;
using UnityEngine;

namespace UnityEngine {
 public static class Application { public static string persistentDataPath = Directory.CreateTempSubdirectory("GalaxyTests").FullName; }
 public static class Time { public static float realtimeSinceStartup; }
 public class WaitForEndOfFrame {}
}
class GalaxyLog {
 public static void Info(string s) {}
 public static void Warn(string s) {}
 public static void Error(string s) { Console.WriteLine("Diagnostic: " + s.Split('\n')[0]); }
}
class GalaxyCfg { public const bool Enabled=true; public const int MaxCatchupGameYears=20,MaxCatchupRealSeconds=20; }
class SpaceRuntime {
 public static SpaceSave restored;
 public static void RestoreSnapshot(SpaceSave s,string home){restored=s;}
 public static void Clear(){}
 public static void Load(GalaxySave s,string h){}
 public static void AttachHome(string h){}
 public static void SaveIfDirty(bool force){}
 public static void OnPlanetWillUnload(){}
 public static void OnPlanetLoaded(string id){}
}
class GalaxyCompat { public static bool WorldfallActive()=>false; }
class GalaxyView { public static bool InFlight=>false; public void ReturnToMap()=>Hide(); public static GalaxyView Instance=new(); public static bool Active=true; public void Hide()=>Active=false; }
class TransitionFx {
 public static bool Busy=>false;
 public static TransitionFx Ensure()=>new();
 public void SetBlack(){}
 public void FadeOut(float f,Action a)=>a();
 public void FadeIn(float f){}
}
class PlanetAtmosphere { public static void EnsureTile(){} }
class PlanetSnapshot { public static void Clear(){} public static void Capture(PlanetData p){} }
class WorldTimeScaleAsset {public string id,locale_key,path_icon;public float multiplier;public int ticks,conway_ticks;public bool render_skip,sonic;}
class Config {
 public static string current_map_template="test",customMapSize="standard";
 public static bool paused=true,autosaves=true;
 public static WorldTimeScaleAsset time_scale_asset=new();
 public static int ZONE_AMOUNT_X=4,ZONE_AMOUNT_Y=4;
}
class SmoothLoader {public static void prepare(){} public static bool isLoading()=>false;}
class SaveCustomData {
 public Dictionary<string,string> data=new();
 public void get(string k,out string value){data.TryGetValue(k,out value);}
 public void set(string k,string value){data[k]=value;}
}
class Stats {public SaveCustomData custom_data;public double world_time,world_age_started_at,same_world_age_started_at,current_age_progress; public string marker;}
class SavedMap {public Stats mapStats;public int width,height;public void check(){}}
class MapBox {
 public static MapBox instance=new();
 public static int width=256,current_world_seed_id=42;
 public Stats map_stats=new();
 public void generateNewMap(){Config.ZONE_AMOUNT_X=SolarSystemPreset.IdToZones(Config.customMapSize);Config.ZONE_AMOUNT_Y=PlanetSwitcher.NewPlanet.mapHeightZones;map_stats=new();}
}
class World {public static World world=new();public SaveManager save_manager=new();}
class SaveManager {
 public static string currentSavePath="";
 public static bool slotExists(int slot)=>true;
 public static void setCurrentSlot(int slot)=>throw new Exception();
 public static void setCurrentPath(string s)=>currentSavePath=s;
 public static SavedMap getMapFromPath(string path)=>Newtonsoft.Json.JsonConvert.DeserializeObject<SavedMap>(File.ReadAllText(Path.Combine(path,"map.wbox")));
 public void loadData(SavedMap m,string path){Config.ZONE_AMOUNT_X=m.width; Config.ZONE_AMOUNT_Y=m.height; MapBox.instance.map_stats=m.mapStats;}
 public void saveToCurrentPath(){
  var file=Path.Combine(currentSavePath,"map.wbox");
  var stamp=File.GetLastWriteTimeUtc(file);
  File.WriteAllText(file,Newtonsoft.Json.JsonConvert.SerializeObject(new SavedMap{mapStats=MapBox.instance.map_stats,width=Config.ZONE_AMOUNT_X,height=Config.ZONE_AMOUNT_Y}));
  if(stamp==File.GetLastWriteTimeUtc(file))File.SetLastWriteTimeUtc(file,stamp.AddSeconds(1));
 }
}
class GalaxyMod {
 public static GalaxyMod Instance=new();
 public static void Tip(string s){}
 public void StartCoroutine(IEnumerator e){
  while(e.MoveNext()){
   if(e.Current is IEnumerator inner) StartCoroutine(inner);
   else { Time.realtimeSinceStartup+=0.1f; if(!Config.paused) MapBox.instance.map_stats.world_time+=10; }
  }
 }
}
class Tests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void TestOrbitSteering(){
    foreach(int fps in new[]{20,30,60,144}){
      var craft=new Spacecraft{orbitPeriod=9,inclination=31,orbitPhase=1.4};
      var orbit=FighterOrbit.Start(craft,0);
      var goal=orbit.forward;
      var last=orbit.forward;
      var lastDelta=orbit.forward;
      float peak=0;
      for(int i=1;i<=fps*20;i++){
        if(i==fps*3 || i==fps*8)goal=-orbit.forward;
        if(i==fps*13)goal=System.Numerics.Vector3.UnitY;
        var start=orbit.radial;
        float speed=orbit.speed,turn=orbit.turn;
        orbit.Advance((double)i/fps,goal,i<fps*17,1);
        var delta=System.Numerics.Vector3.Normalize(orbit.radial-start);
        Check(Math.Abs(orbit.radial.Length()-1)<.00001 && Math.Abs(System.Numerics.Vector3.Dot(orbit.radial,orbit.forward))<.00001,"bounded orbit");
        Check(Math.Abs(orbit.speed-speed)<=.441/fps && Math.Abs(orbit.turn-turn)<=2.401/fps,"bounded acceleration");
        Check(System.Numerics.Vector3.Dot(last,orbit.forward)>Math.Cos(1.8/fps) && System.Numerics.Vector3.Dot(lastDelta,delta)>Math.Cos(1.9/fps),"no sharp turn");
        peak=Math.Max(peak,Math.Abs(orbit.turn));
        last=orbit.forward;lastDelta=delta;
      }
      Check(peak>1 && Math.Abs(orbit.turn)<.001,"engage and recover");
      var held=orbit.radial;
      orbit.Advance(orbit.clock,-goal,true,-1);
      Check(held==orbit.radial,"orbit pause");
      craft.fighterOrbit=orbit;
      var json=Newtonsoft.Json.JsonConvert.SerializeObject(craft,SpaceJson.Settings);
      var read=Newtonsoft.Json.JsonConvert.DeserializeObject<Spacecraft>(json,SpaceJson.Settings);
      Check(read.fighterOrbit.radial==orbit.radial && read.fighterOrbit.forward==orbit.forward,"orbit persistence");
    }
    Console.WriteLine("PASS orbital steering at 20/30/60/144 fps, reversal, acceleration, pause and reload");
 }
 static void TestFighters(){
    TestOrbitSteering();
    Spacecraft Ship(string key,string kind,string planet="earth") => new Spacecraft{
        ownerKey=key,kind=kind,phase=SpacecraftPhase.InOrbit,homePlanetId=planet,targetPlanetId=planet};
    var a=Ship("A",SpacecraftKind.Fighter);
    var b=Ship("B",SpacecraftKind.Fighter);
    var station=Ship("B",SpacecraftKind.Station);
    var gun=Ship("B",SpacecraftKind.Cannon);
    var moon=Ship("B",SpacecraftKind.Fighter,"moon");
    var ally=Ship("A",SpacecraftKind.Station);
    var sat=Ship("B",SpacecraftKind.Satellite);
    var fleet=new List<Spacecraft>{station,gun,moon,ally,sat,a,b};
    int kills=0;
    void Run(double dt,bool war=true)=>OrbitalCombat.Advance(fleet,"earth",dt,(x,y)=>war,c=>false,(x,y)=>kills++);
    Run(0); Run(5,false);
    Check(a.hullDamage==0 && b.hullDamage==0,"pause and peace");
    Run(2);
    Check(a.hullDamage==1 && b.hullDamage==1 && station.hullDamage==0,"fighter priority");
    Run(8);
    Check(kills==2 && !fleet.Contains(a) && !fleet.Contains(b),"simultaneous kills");
    var fighter=Ship("A",SpacecraftKind.Fighter);
    fleet.Add(fighter);
    Run(1);
    Check(gun.hullDamage==1 && station.hullDamage==0,"weapons first");
    Run(42);
    Check(kills==4 && !fleet.Contains(gun) && !fleet.Contains(station),"orbital kills");
    Check(moon.hullDamage+sat.hullDamage+ally.hullDamage==0,"protected craft");
    Check(CraftLife.Lifetime(fighter.kind)>0,"fighter service");
    Console.WriteLine("PASS orbital fighters, ceasefire, mutual kills, target priority and isolation");
 }
 static void CheckTrim(string[] rows,string kind){
   int colored=0,solid=0;
   foreach(var row in rows)foreach(var c in row){
     if(c!='.')solid++;
     if(c>='0' && c<='4')colored++;
   }
   Check(colored>=4 && colored*2<solid,"kingdom color coverage "+kind+" "+colored+"/"+solid);
 }
 static void TestBiomeSelection(){
   var source=new List<string>{"grass","swamp","grass","crystal","jungle","jungle","grass","modded"};
   var blocked=new HashSet<string>();
   List<string> Filter()=>BiomeSelection.Filter(source,blocked,id=>id);
   Check(object.ReferenceEquals(source,Filter()),"empty selection preserves generator");
   blocked.Add("swamp");blocked.Add("jungle");
   var captured=Filter();
   Check(string.Join(",",captured)=="grass,grass,crystal,grass,modded","keep original biome weights and order");
   blocked.UnionWith(source);
   Check(Filter().Count==0,"all blocked");
   blocked.Remove("grass");
   Check(Filter().Count==3 && Filter().TrueForAll(name=>name=="grass"),"one permitted biome");
   blocked.Clear();
   Check(Filter().Count==8 && captured.Count==5,"restore without mutating active generation");
   var dir=Directory.CreateTempSubdirectory("GalaxyBiomes").FullName;
   try{
     var path=Path.Combine(dir,"Galaxy","blocked-biomes.json");
     Check(BiomeSelection.Load(path).Count==0,"first run");
     blocked.UnionWith(new[]{"biome_grass","biome_swamp","custom_冰"});
     BiomeSelection.Save(path,blocked);
     var draft=BiomeSelection.Load(path);
     Check(draft.SetEquals(blocked),"restart preserves choices");
     draft.Clear();
     Check(BiomeSelection.Load(path).SetEquals(blocked),"cancel keeps saved settings");
     BiomeSelection.Save(path,draft);
     Check(BiomeSelection.Load(path).Count==0 && !File.Exists(path+".tmp"),"persist allow all");
   } finally {Directory.Delete(dir,true);}
   Console.WriteLine("PASS biome preferences first run, restart, cancel and clear");
   Console.WriteLine("PASS biome weight, multiple exclusions, one or zero allowed, reset and isolation");
 }
 static void Main(){FrontierTests.Run();TestBiomeSelection();TestFighters();PlanetSimulationTests.Run();
   foreach(string body in new[]{"moon","mercury","venus","mars"}){
    var variants=new HashSet<string>();
    for(int era=1;era<=5;era++)for(int v=0;v<64;v++){
     var art=HabitatArt.Generate(body,era,v); CheckTrim(art,body);
     Check(art.Length<=56 && art.Length>10 && Array.TrueForAll(art,row=>row.Length==40),"habitat bounds");
     foreach(var facility in new[]{"type_stockpile","type_bonfire"}){
      var render=HabitatArt.Generate(body,era,v,facility); CheckTrim(render,facility);
      Check(render.Length>=20 && Array.TrueForAll(render,row=>row.Length==40),"colony facility bounds");
     }
     variants.Add(string.Join("",art));
    }
    Check(variants.Count>18,"habitat variety "+body);
   }
   Console.WriteLine("PASS 1280 environmental habitats and 2560 colony structures");
   {
    var outlines=new HashSet<string>();
    for(int seed=0;seed<128;seed++){
     int small=0,large=0;
     var outline=new System.Text.StringBuilder();
     for(int x=-12;x<=12;x++)for(int y=-12;y<=12;y++){
      int a=StrikePath.Scorch(x,y,seed*853,false),b=StrikePath.Scorch(x,y,seed*853,true);
      if(a==15)small++;
      if(b==15)large++;
      outline.Append(a==15?'#':'.');
      Check((a==0 || b!=0) && (x*x+y*y<=81 || b==0),"bounded crater");
     }
     Check(small>17 && large>small && large<85,"crater size");
     outlines.Add(outline.ToString());
    }
    Check(outlines.Count>100,"varied crater shapes");
    Console.WriteLine("PASS 128 irregular crater seeds");
    foreach(int w in new[]{32,128,512,1024})foreach(int h in new[]{32,128,384,1024})
    foreach(double xx in new[]{.5,w*.5,w-.5})foreach(double yy in new[]{.5,h*.5,h-.5})foreach(bool guided in new[]{true,false}){
      var entry=new StrikePath(xx,yy,guided,w,h);
      Check(entry.y==h && entry.x>=0 && entry.x<w,"map north edge");
      for(int j=0;j<120 && !entry.hit;j++)entry.Step(1.0/60,xx,yy);
      Check(entry.hit && Math.Abs(entry.x-xx)<.01 && Math.Abs(entry.y-yy)<.01,"map-scale strike");
    }
    Console.WriteLine("PASS map-edge entry and impact for 288 paths");
    var shell=new StrikePath(0,0,false);
    shell.Step(1.5,15,0);
    Check(shell.hit && shell.x==0 && shell.y==0,"fixed shell");
    Check(StrikePath.Radius(false)==10 && StrikePath.Radius(true)==12,"blast radius");
    var capture=StrikePath.Classify(true,true);
    var combat=StrikePath.Classify(false,true);
    var army=StrikePath.Classify(false,false);
    Check(capture==StrikePath.Tier.Capturing && combat==StrikePath.Tier.Engaged && army==StrikePath.Tier.Army,"classify");
    Check(StrikePath.Priority(1,false,capture)>StrikePath.Priority(int.MaxValue,true,combat) &&
          StrikePath.Priority(1,false,combat)>StrikePath.Priority(int.MaxValue,true,army) &&
          StrikePath.Priority(1,false,army)>StrikePath.Priority(int.MaxValue,true,StrikePath.Tier.City),"strict tactical order");
    foreach(var tier in new[]{capture,combat,army}){
      Check(StrikePath.Priority(200,true,tier)>StrikePath.Priority(200,false,tier) &&
            StrikePath.Priority(400,false,tier)>StrikePath.Priority(100,true,tier),"health and armor");
    }
    Console.WriteLine("PASS capture, combat, army, city and within-tier HP/armor");
    foreach(int speed in new[]{-9,-5,0,6,10}){
     var m=new StrikePath(0,0,true);
     double tx=0;
     for(int j=1;j<=300 && !m.hit;j++){
      tx=speed*j/60.0;
      double prev=m.heading;
      m.Step(1.0/60,tx,0);
      Check(Math.Abs(m.heading-prev)<.071,"turn limit");
     }
     Check(m.hit && Math.Abs(m.x-tx)<.01,"guided pursuit");
    }
    Console.WriteLine("PASS strike priority, blast radius, fixed aim and bounded missile turns");
   }
   {
     var animation=new List<string>();
     for(int era=-1;era<=5;era++)for(int v=-2;v<=2;v++){
       var variants=new HashSet<string>();
       int baseline=-1;
       for(int t=0;t<8;t++){
         var art=DriveArt.Draw(era,v,t);
         float center; int bottom,width;
         MilitaryPixels.Contact(art,out center,out bottom,out width);
         if(t==0) baseline=bottom;
         Check(bottom==baseline && width>0,"stationary axle");
         var data=string.Join("/",art);
         variants.Add(data);
         animation.Add(era+" "+v+" "+t+" "+data);
       }
       Check(variants.Count>=4,"motion variants "+era+" "+v+" "+variants.Count);
     }
     var dump=Environment.GetEnvironmentVariable("GALAXY_MOTION");
     if(dump!=null) File.WriteAllLines(dump,animation);
     foreach(int count in new[]{16,32})for(int n=0;n<count;n++){
       double rad=n*2*Math.PI/count;
       var heading=new Course();
       heading.Advance((float)Math.Cos(rad),(float)Math.Sin(rad),.1f,3,count==32);
       Check(heading.heading==n,"baked heading");
     }
     var route=new Course();
     for(int n=0;n<8;n++){
        double rad=n*Math.PI/4;
        route.Advance((float)Math.Cos(rad),(float)Math.Sin(rad),.1f,3,false);
        Check(route.view==new[]{0,1,2,1,0,-1,-2,-1}[n] && route.mirror==(n>=3&&n<=5),"eight headings");
        int last=route.frame;
        route.Advance(0,0,.1f,3,false);
        Check(route.frame==last,"stationary");
     }
     for(int era=-1;era<=5;era++)Check(Patrol.GroundMultiplier(era)==.8f,"ground speed ratio");
     foreach(int id in new[]{2,3,5,8})foreach(int fps in new[]{20,60,120}){
       var flight=new Patrol();
       float x=id==2?0:id==3?63:32,y=id==2?63:id==3?0:32;
       for(int step=0;step<fps*25;step++){
         float oldX=x,oldY=y;
         bool follow=step>=fps*8 && step<fps*18;
         flight.Step(id,x,y,22+step/(float)fps,32,follow,16,1f/fps,64,64,out x,out y);
         double delta=Math.Sqrt((x-oldX)*(x-oldX)+(y-oldY)*(y-oldY));
         Check(x>=0 && x<=63 && y>=0 && y<=63 && delta>.00001 && delta<=16.1/fps,"continuous patrol");
         if(step==fps*7 || step==fps*24){
           double r=Math.Sqrt((x-flight.cx)*(x-flight.cx)+(y-flight.cy)*(y-flight.cy));
           Check(Math.Abs(r-(7+id%5))<.01,"stable patrol radius");
         }
       }
       flight.Step(id,x,y,0,0,false,16,0,64,64,out float px,out float py);
       Check(px==x && py==y,"paused patrol");
     }
     Console.WriteLine("PASS vehicle speed and continuous aircraft patrol, corners, moving focus, pause");
     var jet=new Course();
     jet.Advance(-1,.1f,.1f,3,true); jet.Advance(-.1f,-.01f,.1f,3,true);
     Check(jet.angle>174 && jet.angle<180 && jet.bank>0,"short turn across west");
     Console.WriteLine("PASS 280 ground frames, eight headings, stopping and aircraft bank");
     var gearIds=new HashSet<string>();
     var gearArt=new HashSet<string>();
     var sheet=new List<string>();
     for(int era=-1;era<=5;era++) for(int kind=0;kind<=3;kind++){
       for(int unlocked=-1;unlocked<=5;unlocked++)
          Check(Arsenal.Allowed(era,kind,unlocked)==(unlocked>=era && (kind<3 || era>=2)),"military tier");
       Check(Arsenal.Limit(era,kind,50,0)==0,"no plant");
       if(!Arsenal.Allowed(era,kind,era)) continue;
       Check(gearIds.Add(Arsenal.Id(era,kind)),"unique model");
       string model=string.Join("/",MilitaryPixels.Draw(era,kind));
       if(kind==Arsenal.Weapon){
          var icon=MilitaryPixels.Draw(era,kind);
          var hand=MilitaryPixels.Hand(era);
          for(int y=0;y<icon.Length;y++) for(int x=0;x<icon[y].Length;x++)
             Check(icon[y][x]==hand[y][hand[y].Length-1-x],"weapon handedness");
       }
       if(kind==Arsenal.Land){
          var rows=MilitaryPixels.Draw(era,kind);
          float x; int y,width;
          MilitaryPixels.Contact(rows,out x,out y,out width);
          Check(y==(era==5?3:1) && width>0,"ground line");
          for(int flip=0;flip<2;flip++){
             int low=rows[0].Length,high=-1;
             for(int col=0;col<rows[0].Length;col++) if(rows[rows.Length-1-y][col]!='.'){
                int px=flip==0?col:rows[0].Length-1-col;
                low=Math.Min(low,px);high=Math.Max(high,px);
             }
             Check((low+high+1)*.5f==(flip==0?x:rows[0].Length-x) && high-low+1==width,"shadow alignment");
          }
       }
       if(kind>=2) Check(gearArt.Add(model),"vehicle silhouette");
       sheet.Add(era+" "+kind+" "+model);
     }
     Check(gearIds.Count==25 && gearArt.Count==11,"seven eras and four aircraft");
     Check(Arsenal.Limit(2,3,1,1)==0 && Arsenal.Limit(3,3,2,1)==1 && Arsenal.Parts(3,3)==3,"aircraft production");
     Console.WriteLine("PASS seven military tiers, factory gate, 25 loadouts, 11 vehicle sprites");
     string path=Environment.GetEnvironmentVariable("GALAXY_ART_DUMP");
     var launchPuffs=new List<LaunchArt.Puff>();
     for(int v=0;v<64;v++){
       var ready=LaunchArt.Draw(v,LaunchArt.Ready);
       var rack=LaunchArt.Draw(v,LaunchArt.Rack(0));
       var open=LaunchArt.Draw(v,LaunchArt.Open);
       var empty=LaunchArt.Draw(v,LaunchArt.Empty);
       var body=LaunchArt.Draw(v,LaunchArt.Body);
       for(int y=0;y<44;y++)for(int x=0;x<40;x++)
       {
         Check(open[y][x]==(body[y][x]=='.'?empty[y][x]:body[y][x]),"pad handoff");
         Check(ready[y][x]==(body[y][x]=='.'?rack[y][x]:body[y][x]),"independent rocket alignment");
       }
     }
     foreach(float zoom in new[]{20f,120f,350f,680f,1000f})
     foreach(float height in new[]{720f,1080f,2160f}){
       float mag=LaunchArt.FlightScale(zoom,height,.25f);
       Check(mag>=1 && mag*7.5f*height/(2*zoom)>=17.99f,"rocket overview visibility");
       Check(Math.Abs(LaunchArt.BodyOffset(3,mag)+8*mag-8-LaunchArt.Rise(3))<.0001f,"fixed engine position");
     }
     for(int i=0;i<5;i++){
       Check(OrbitalWreck.Spread(i,0)==0 && OrbitalWreck.Lag(i,0)==0,"fragment starts at wreck");
       Check(Math.Abs(OrbitalWreck.Spread(i,1))>.5f && OrbitalWreck.Lag(i,1)>0,"fragment separates");
       if(i>0)Check(OrbitalWreck.Spread(i,1)*OrbitalWreck.Spread(i-1,1)<0,"debris fan");
     }
     Check(new OrbitalWreck{kind=SpacecraftKind.Station}.FragmentCount==5 &&
       new OrbitalWreck{kind=SpacecraftKind.Fighter}.FragmentCount==3 &&
       new OrbitalWreck{kind=SpacecraftKind.Cannon}.FragmentCount==4,"fragment count");
     Console.WriteLine("PASS independent rocket layer, zoom and nozzle anchor, debris count and spread");
     Check(LaunchArt.Rise(LaunchArt.Liftoff)==0 && LaunchArt.Rise(4)>80,"launch ascent");
     Check(LaunchArt.Reload(5)==0 && LaunchArt.Reload(LaunchArt.Duration)==1,"pad reload");
     foreach(float heightAbovePad in new[]{18f,120f,600f,1700f}){
       float exit=float.PositiveInfinity;
       for(int j=0;j<1800;j++){
         float time=j/60f;
         float y=(8+LaunchArt.Rise(time))*.25f/heightAbovePad;
         if(LaunchArt.ClearedTop(time,y)){exit=time;break;}
         Check(y<=1,"early rocket clipping");
       }
       Check(!float.IsInfinity(exit) && (heightAbovePad<600 || exit>LaunchArt.Duration),"flight until viewport exit");
       LaunchArt.Exhaust(exit-.1f,37,launchPuffs);
       Check(launchPuffs.Exists(p=>p.tile==2 && p.color=='P'),"live engine up to top");
       LaunchArt.Exhaust(exit+2.1f,37,launchPuffs,exit);
       Check(!launchPuffs.Exists(p=>p.tile==2),"engine cleanup");
     }
     Check(!LaunchArt.ClearedTop(9,.99f) && LaunchArt.ClearedTop(9,1.01f),"updated framing");
     Console.WriteLine("PASS viewport exit, extended engine burn and cleanup");
     var launchDump=new List<string>();
     for(int j=0;j<=127;j++){
       float t=j/20f;
       LaunchArt.Exhaust(t,37,launchPuffs);
       Check(launchPuffs.Count<320 && launchPuffs.TrueForAll(p=>p.alpha>=0 && p.alpha<=1 && p.w>0 && p.h>0),"exhaust geometry");
       if(path!=null)launchDump.Add(Newtonsoft.Json.JsonConvert.SerializeObject(new {t,rise=LaunchArt.Rise(t),reload=LaunchArt.Reload(t),
         pad=LaunchArt.Draw(23,LaunchArt.Rack(t)),body=LaunchArt.Draw(23,LaunchArt.Body),puffs=launchPuffs,
         visible=true,alpha=1}));
     }
     if(path!=null)File.WriteAllLines(path+".launch",launchDump);
     Console.WriteLine("PASS launch alignment over 64 pads and 128 exhaust frames");
     if(path!=null) File.WriteAllLines(path+".army",sheet);
     if(path!=null) File.WriteAllText(path,"");
     for(int stage=-1;stage<=4;stage++){
       Check(!BuildingArt.IsFusion("type_house",stage),"ordinary neighbour");
       Check(BuildingArt.RenderWidth("type_house",stage,false)==32f && BuildingArt.RenderWidth("type_hall",stage,true)==40f,"ordinary scale");
     }
     Check(BuildingArt.RenderWidth("type_house",5,false)==66.6f && BuildingArt.RenderWidth("type_hall",5,true)==88.2f,"fusion scale");
     var solidRows=new string[11]; System.Array.Fill(solidRows,new string('#',40));
     var squareLot=new FusionSpacing.Outline(solidRows,40);
     Check(squareLot.Blocks(squareLot,0,0) && squareLot.Blocks(squareLot,9,0),"dense fusion neighbours");
     Check(!squareLot.Blocks(squareLot,10,0) && !squareLot.Blocks(squareLot,0,3),"edge and depth separation");
     for(int v=0;v<64;v++){
       var homeShape=new FusionSpacing.Outline(BuildingArt.Generate("type_house",5,v),66.6f);
       var hallShape=new FusionSpacing.Outline(BuildingArt.Generate("type_hall",5,v),88.2f);
       Check(homeShape.Blocks(hallShape,1,1),"dense upgrade collision");
       Check(!homeShape.Blocks(hallShape,23,0) && !homeShape.Blocks(hallShape,0,-32),"distant plots");
       for(int dx=-19;dx<=19;dx+=3)for(int dy=-21;dy<=21;dy+=4)
         Check(homeShape.Blocks(hallShape,dx,dy)==hallShape.Blocks(homeShape,-dx,-dy),"symmetric silhouettes");
     }
     Check(BuildingArt.IsFusion("galaxy_food_synthesizer",2) && BuildingArt.IsFusion("galaxy_fusion_lab",2),"fusion facilities");
     for(int i=0;i<4;i++){
       bool a=(i&1)!=0,b=(i&2)!=0;
       int extra=(a?1:0)+(b?1:0);
       Check(FusionSpacing.Clearance(25+extra*4,31+extra*2,a,b)<100,"close lot");
       Check(FusionSpacing.Clearance(26+extra*4,0,a,b)>=100,"horizontal spacing");
       Check(FusionSpacing.Clearance(0,32+extra*2,a,b)>=100,"vertical spacing");
     }
     for(int m=1;m<256;m++){
       int edge=FusionPaving.Margin(m,3,4);
       Check(edge>=FusionPaving.Border && edge<FusionPaving.Count,"edge index");
       if((m&1)!=0) Check(FusionPaving.Pixel(edge,0,8)==9,"open west");
       if((m&2)!=0) Check(FusionPaving.Pixel(edge,15,8)==9,"open east");
       if((m&4)!=0) Check(FusionPaving.Pixel(edge,8,0)==9,"open south");
       if((m&8)!=0) Check(FusionPaving.Pixel(edge,8,15)==9,"open north");
     }
     Check(FusionSpacing.Contains(24,7,false) && !FusionSpacing.Contains(24,8,false),"25 tile radius");
     Check(FusionSpacing.Contains(18,24,true) && !FusionSpacing.Contains(19,24,true),"30 tile radius");
     Console.WriteLine("PASS building clearance, district extents and 255 boundary masks");
     Check(FoodPlan.Cycles(-1,20)==2 && FoodPlan.Cycles(20,24)==0 && FoodPlan.Cycles(20,25)==1,"food cadence");
     Check(FoodPlan.Batch(25,0,2)==14 && FoodPlan.Batch(25,49,2)==1 && FoodPlan.Batch(25,50,2)==0,"food reserves");
     Console.WriteLine("PASS food synthesis and reserve cap");
     var sheets=new List<string>();
     for(int x=0;x<1296;x++) for(int y=0;y<1296;y++){
       foreach(bool plaza in new[]{true,false}){
         int key=FusionPaving.Panel(x/16,y/16,plaza);
         Check(FusionPaving.Pixel(key,x%16,y%16)==FusionPaving.Surface(x/5,y/5,plaza),"district continuity");
       }
     }
     for(int k=0;k<FusionPaving.Count;k++){
       var pixels=new System.Text.StringBuilder();
       for(int y=15;y>=0;y--)
         for(int x=0;x<16;x++){
           int c=FusionPaving.Pixel(k,x,y);
           Check(c>=0 && c<12,"paving palette");
           pixels.Append("0123456789AB"[c]);
         }
       sheets.Add(pixels.ToString());
       if(k<FusionPaving.Road || k>=FusionPaving.Edge) continue;
       for(int q=0;q<4;q++){
         int cx=(q&1)==0?0:15, cy=q<2?0:15;
         Check((FusionPaving.Pixel(k,cx,cy)==5)==(((k-FusionPaving.Road)&(16<<q))!=0),"diagonal "+k);
       }
       for(int d=0;d<4;d++){
         int x=d==0?0:d==1?15:7, y=d==2?0:d==3?15:7;
         Check((FusionPaving.Pixel(k,x,y)==5)==((k&(1<<d))!=0),"road exit "+k+" "+d);
       }
     }
     for(int a=FusionPaving.Road;a<FusionPaving.Road+16;a++) for(int b=FusionPaving.Road;b<FusionPaving.Road+16;b++) for(int i=0;i<16;i++){
       if((a&2)!=0 && (b&1)!=0) Check(FusionPaving.Pixel(a,15,i)==FusionPaving.Pixel(b,0,i),"EW seam");
       if((a&8)!=0 && (b&4)!=0) Check(FusionPaving.Pixel(a,i,15)==FusionPaving.Pixel(b,i,0),"NS seam");
     }
     for(int q=0;q<4;q++) for(int step=0;step<16;step++){
       int x=(q&1)==0?step:15-step, y=q<2?step:15-step;
       int diag=FusionPaving.Road+(16<<q)+(16<<(q^3));
       Check(FusionPaving.Pixel(diag,x,y)==5,"continuous diagonal");
       int edge=FusionPaving.Edge+(1<<q);
       Check((FusionPaving.Pixel(edge,x,y)!=9)==(step<4),"road shoulder");
     }
     foreach(bool large in new[]{true,false}) foreach(bool compact in new[]{true,false})
     for(int i=-1;i<=1;i++) for(int j=-1;j<=1;j++){
       int foundation=FusionPaving.Foundation(i,j,large,compact);
       Check(FusionPaving.Distance(foundation)==i*i+j*j,"foundation overlap priority");
       if(compact && j==-1)
          for(int y=0;y<16;y++) for(int x=0;x<16;x++)
            Check(FusionPaving.Pixel(foundation,x,y)==9,"street clearance");
     }
     if(path!=null) File.WriteAllLines(path+".tiles",sheets);
     Console.WriteLine("PASS fusion paving palette, 256 road masks and connecting edges");
     foreach(string kind in new[]{"type_house","type_hall","type_temple","type_market","type_watch_tower","type_library","type_barracks","galaxy_observatory","galaxy_research_institute","galaxy_fusion_lab","galaxy_power_plant","galaxy_steel_mill","galaxy_machine_works","galaxy_food_synthesizer","galaxy_vehicle_works","galaxy_space_base"}){
       for(int age=1;age<=5;age++){
         if(kind=="galaxy_vehicle_works"?age>2:kind.StartsWith("galaxy_") && age!=(kind=="galaxy_observatory"?1:2)) continue;
         var samples=new HashSet<string>();
         for(int v=0;v<64;v++){
           var art=BuildingArt.Generate(kind,age,v); CheckTrim(art,kind);
           int density=BuildingArt.IsFusion(kind,age)?2:1;
           Check(art[0].Length==40*density && art.Length%density==0 && BuildingArt.PlanDensity(art[0].Length)==density,"density and pivot");
           string pixels=string.Join("/",art);
           Check(pixels==string.Join("/",BuildingArt.Generate(kind,age,v)),"repeatable architecture");
           if(density==1) Check(!pixels.Contains("k"),"outline "+kind);
           samples.Add(pixels);
           if(path!=null && v<8) File.AppendAllText(path,kind+" "+age+" "+pixels+"\n");
         }
         Check(samples.Count>=(kind=="galaxy_vehicle_works"?4:50),kind+" "+age+" low variety "+samples.Count);
       }
     }
     Console.WriteLine("PASS 2880 procedural buildings");
     if(path!=null) return;
   }
  string root=Application.persistentDataPath;
  try {
   {
    var source=SolarSystemPreset.Create(12345,4);
    var slothome=Directory.CreateTempSubdirectory("GalaxySlots").FullName;
    try {
      var a=Path.Combine(slothome,"a"); var b=Path.Combine(slothome,"b");
      Directory.CreateDirectory(a);
      var snapshot=SlotSnapshot.Prepare(source,null,a,"earth");
      var state=new SpaceSave{galaxyId=snapshot.galaxyId,seed=snapshot.seed};
      var program=new SpaceProgram{key="earth:1",planetId="earth",kingdomId=1,launchAttempts=234};
      SpaceTech.SetStage(program,5);
      state.programs.Add(program);
      MapBox.instance.map_stats.custom_data=new SaveCustomData();
      SlotSnapshot.Embed(MapBox.instance.map_stats.custom_data,snapshot,state);
      program.launchAttempts=345;
      Check(SlotSnapshot.Restore(a) && SpaceRuntime.restored.programs[0].launchAttempts==234 &&
        SpaceTech.Stage(SpaceRuntime.restored.programs[0])==5,"standalone embedded map");
      File.WriteAllText(Path.Combine(a,"map.wbox"),"earth");
      var red=SlotSnapshot.Prepare(snapshot,a,b,"mars");
      var slotearth=red.planets.Find(p=>p.id=="earth");
      var slotmars=red.planets.Find(p=>p.id=="mars");
      Check(GalaxyRuntime.PlanetFolder(b,red,slotmars)==b &&
        File.ReadAllText(Path.Combine(GalaxyRuntime.PlanetFolder(b,red,slotearth),"map.wbox"))=="earth","save as on Mars");
      File.WriteAllText(Path.Combine(b,"map.wbox"),"mars");
      var back=SlotSnapshot.Prepare(red,b,b,"earth");
      Check(File.ReadAllText(Path.Combine(GalaxyRuntime.PlanetFolder(b,back,slotmars),"map.wbox"))=="mars","switch root in place");
      Check(GalaxyRuntime.PlanetFolder(a,snapshot,slotearth)==a,"source slot isolated");
      state.seed++;
      SlotSnapshot.Embed(MapBox.instance.map_stats.custom_data,snapshot,state);
      Check(!SlotSnapshot.Restore(a),"mismatched snapshot");
      Console.WriteLine("PASS embedded recovery, isolated slots, planet root rotation, ID guard");
    } finally {
      MapBox.instance.map_stats.custom_data=null;
      GalaxyRuntime.Save=null; GalaxyRuntime.HomePath=GalaxyRuntime.LoadedPlanetId=null;
      Directory.Delete(slothome,true);
    }
   }
   foreach(int fps in new[]{24,30,60,120,144}) foreach(int zones in new[]{2,3,4,5,6,7,8,9}){
    float t=0, height=zones*64, tan=(float)Math.Tan(25*Math.PI/180), previous=0;
    float radius=SolarSystemPreset.Create(42,4).planets[zones-2].visualRadius;
    foreach(float ratio in new[]{.902f,1f,1.1f}){
     float entry=FlightCurve.EntryDistance(height*ratio,height,radius,tan,2.5f*radius);
     double diameter=radius/(tan*Math.Sqrt(entry*entry-radius*radius));
     Check(Math.Abs(diameter-.5/ratio)<.0001,"wheel handoff size");
    }
    Check(FlightCurve.EntryDistance(height*.1f,height,radius,tan,2.5f*radius)==2.5f*radius,"wheel near limit");
    foreach(bool outward in new[]{true,false}){
     bool blended=false;
     for(int frame=0;frame<fps*2;frame++){
      previous=t;
      t=FlightCurve.Step(t,outward,1f/fps,true);
      float alpha=FlightCurve.Opacity(t);
      Check(alpha>=0 && alpha<=1 && Math.Abs(t-previous)<=1f/fps/FlightCurve.Duration+.00001f,"fade continuity");
      if(alpha>0 && alpha<1)blended=true;
      Check(Math.Abs(alpha+FlightCurve.Opacity(1-t)-1)<.00001f,"complementary layers");
      Check(outward?alpha>=FlightCurve.Opacity(previous):alpha<=FlightCurve.Opacity(previous),"fade direction");
      if(t==(outward?1:0))break;
     }
     Check(blended && t==(outward?1:0) && FlightCurve.Opacity(t)==t,"fade endpoint");
    }
    Check(FlightCurve.Step(.5f,true,1f/fps,false)==.5f,"wait for live texture");
    Check(FlightCurve.Step(.5f,false,1f/fps,false)<.5f,"cancel pending capture");
    Check(FlightCurve.Step(.51f,false,.05f,true)<.5f,"reverse across midpoint");
    Check(FlightCurve.Opacity(.5f)==.5f && FlightCurve.Step(0,true,.05f,false)==0,"no blackout");
   }
   Console.WriteLine("PASS camera fade: 40 size/fps combinations, entry distance, reversal and endpoints");
   var sol=SolarSystemPreset.Create(82491,4);
   var moon=sol.planets.Find(p=>p.id=="moon");
   Check(sol.planets.Count==15 && moon.Width==256 && moon.Height==128 && moon.saveFolder=="moon","lunar map");
   var eight=SolarSystemPreset.Create(82491,4);
   eight.planets.RemoveRange(8,eight.planets.Count-8);
   var oldFile=Path.Combine(root,"eight.json");
   GalaxyJson.Save(oldFile,eight);
   var upgraded=GalaxyJson.Load(oldFile);
   Check(upgraded.planets.Count==15 && upgraded.planets[8].id=="moon" &&
     upgraded.planets[2].orbitPhase==sol.planets[2].orbitPhase && upgraded.galaxyId==eight.galaxyId,"add lunar orbit to old save");
   GalaxyJson.Save(oldFile,upgraded);
   Check(GalaxyJson.Load(oldFile).planets.Count==15,"no duplicate moon");
   File.Delete(oldFile); File.Delete(oldFile+".bak");
   var survey=SolarSystemPreset.Create(120,4);
   var surveyFile=Path.Combine(root,"survey.json");
   GalaxyJson.Save(surveyFile,survey);
   Check(GalaxyJson.Load(surveyFile).planets[2].kingdoms==null,"legacy unknown survey");
   survey.planets[2].kingdoms=new(){
     new KingdomSummary {name="北海",population=1250,color="#CC7733"},
     new KingdomSummary {name="北海",population=22,color="#AABBCC"},null,
     new KingdomSummary {name=" "}};
   survey.planets[3].kingdoms=new();
   GalaxyJson.Save(surveyFile,survey);
   var restored=GalaxyJson.Load(surveyFile);
   Check(restored.planets[2].kingdoms.Count==2 && restored.planets[2].kingdoms[1].population==22 &&
     restored.planets[2].kingdoms[0].color=="#CC7733" && restored.planets[3].kingdoms.Count==0 &&
     restored.planets[4].kingdoms==null,"kingdom snapshot isolation and duplicate names");
   survey.planets[2].kingdoms.Clear();
   GalaxyJson.Save(surveyFile,survey);
   Check(GalaxyJson.Load(surveyFile).planets[2].kingdoms.Count==0,"extinct kingdoms removed");
   File.Delete(surveyFile);
   File.Delete(surveyFile+".bak");
   Console.WriteLine("PASS kingdom metadata: legacy, empty, duplicate names, isolation, invalid rows, extinction");
   var legacySystem=SolarSystemPreset.Create(4321,5);
   foreach(var p in legacySystem.planets){
    p.mapHeightZones=0;
    if(p.id=="mars"){p.visited=true;p.mapSizeZones=3;}
    if(p.id=="mercury")p.mapSizeZones=2;
   }
   GalaxyJson.Normalize(legacySystem);
   var oldMars=legacySystem.planets.Find(p=>p.id=="mars");
   Check(oldMars.Width==192 && oldMars.Height==192,"square legacy save");
   Check(legacySystem.planets[0].Width==256 && legacySystem.planets[0].Height==128,"new destination in legacy save");
   var rectangle=SolarSystemPreset.Create(97531,6,3);
   Check(rectangle.planets[2].Width==384 && rectangle.planets[2].Height==192,"home dimensions");
   var horizontal=SolarSystemPreset.Create(24680,8);
   var horizontalEarth=horizontal.planets.Find(p=>p.id=="earth");
   Check(horizontalEarth.Width==512 && horizontalEarth.Height==256,"default Earth 2:1 world map");
   var varied=rectangle.planets[0];
   for(int w=2;w<=9;w++)for(int h=2;h<=9;h++){
    varied.mapSizeZones=w;varied.mapHeightZones=h;
    Check(PlanetRelief.Generate(rectangle.seed,varied).Length==w*h*4096,"grid size");
   }
   Console.WriteLine("PASS 64 rectangular dimensions, old square and new home maps");
   foreach(var p in sol.planets){
    if(p.id=="earth"){
     try{PlanetRelief.Generate(sol.seed,p);throw new Exception("Earth overwrite");}
     catch(ArgumentException){}
     continue;
    }
    var cells=PlanetRelief.Generate(sol.seed,p);
    int size=p.mapSizeZones*64;
    Check(cells.Length==size*p.Height && size>p.Height,"dimensions");
    Check(System.Linq.Enumerable.SequenceEqual(cells,PlanetRelief.Generate(sol.seed,p)),"repeatability");
    Check(!System.Linq.Enumerable.SequenceEqual(cells,PlanetRelief.Generate(1234567,p)),"seed variation");
    int[] counts=new int[Enum.GetValues<Ground>().Length];
    foreach(var cell in cells) counts[(int)cell]++;
    int seas=counts[(int)Ground.Sea]+counts[(int)Ground.Shelf]+counts[(int)Ground.Lagoon];
    int walkable=cells.Length-seas-counts[(int)Ground.Lava]-counts[(int)Ground.Summit]-counts[(int)Ground.Peak];
    if(!PlanetRelief.CloudWorld(p))Check(walkable>cells.Length/10,"land "+p.id);
    if(!PlanetRelief.CloudWorld(p) && StarAtlas.SystemOf(p.id)==0)Check(seas==0,"rocky planet seas");
    if(p.id=="aurora_tide" || p.id=="ember_dusk")Check(seas>0 && counts[(int)Ground.Meadow]>0,"habitable shore");
    if(p.id=="ember_veil")Check(counts[(int)Ground.Crystal]>0 && counts[(int)Ground.Frost]>0,"ice fjords");
    if(p.id=="aurora_salt")Check(counts[(int)Ground.Sand]>0 && counts[(int)Ground.Dust]>0,"salt flats");
    Check((counts[(int)Ground.Lava]>0)==(p.id=="venus" || p.id=="ember_forge"),"lava");
    if(p.id=="mars") Check(counts[(int)Ground.Snow]>0 && counts[(int)Ground.Summit]>0 && counts[(int)Ground.Sand]>0,"mars relief");
    if(p.id=="mercury" || p.id=="moon") Check(counts[(int)Ground.Peak]>0 && counts[(int)Ground.Basalt]>0,"craters");
    if(p.id=="jupiter") Check(counts[(int)Ground.Cinder]>0,"storm");
    if(p.id=="saturn") Check(counts[(int)Ground.Basalt]>0,"hexagon");
    Check(!string.IsNullOrEmpty(PlanetRelief.Description(p,false)),"description");
   }
   Console.WriteLine("PASS fourteen terrain profiles, native dimensions, stable seeds, variation, landmarks, Earth guard");
   Check(AtmosphereTable.Find("mercury")==null,"mercury has no ray-scattering atmosphere");
   string[] airIds={"venus","earth","mars","jupiter","saturn","uranus","neptune"};
   foreach(string id in airIds){
    var air=AtmosphereTable.Find(id);
    Check(air!=null,"atmosphere "+id);
     Check(air.RadiusKm>0 && air.RayleighScaleHeightKm>0 && air.MieScaleHeightKm>0 && air.MieG>-1 && air.MieG<1 && air.GroundAlbedo>=0 && air.GroundAlbedo<=1 && air.AbsorptionExtinction[0]>=0,"atmosphere parameters "+id);
    Check(air.TopAltitudeKm>4*Math.Max(air.RayleighScaleHeightKm,air.MieScaleHeightKm),"atmosphere extent "+id);
    Check(air.RayleighScatter[2]>air.RayleighScatter[0],"Rayleigh blue "+id);
   }
   Check(Math.Abs(AtmosphereTable.Find("earth").RayleighScaleHeightKm-8.43)<0.1,"earth scale height");
   Check(Math.Abs(AtmosphereTable.Find("venus").RayleighScaleHeightKm-15.9)<0.2,"venus scale height");
   Check(Math.Abs(AtmosphereTable.Find("mars").RayleighScaleHeightKm-10.9)<0.2,"mars scale height");
   Check(Math.Abs(AtmosphereTable.Find("jupiter").RayleighScaleHeightKm-25)<0.3,"jupiter scale height");
   Check(Math.Abs(AtmosphereTable.Find("saturn").RayleighScaleHeightKm-51.5)<0.5,"saturn scale height");
   Check(Math.Abs(AtmosphereTable.Find("uranus").RayleighScaleHeightKm-27.5)<0.5,"uranus scale height");
   Check(Math.Abs(AtmosphereTable.Find("neptune").RayleighScaleHeightKm-20.3)<0.5,"neptune scale height");
   Check(AtmosphereTable.Find("venus").MieScatter[0]>AtmosphereTable.Find("venus").MieScatter[2],"venus yellow haze");
   Check(AtmosphereTable.Find("mars").MieScatter[0]>AtmosphereTable.Find("mars").MieScatter[2],"mars dust");
   Check(AtmosphereTable.Find("uranus").MieAbsorb[0]>AtmosphereTable.Find("uranus").MieAbsorb[2],"uranus methane");
   Check(Math.Abs(AtmosphereTable.Find("earth").SolarFlux-1)<0.0001 && AtmosphereTable.Find("jupiter").SolarFlux<0.04,"solar irradiance");
   var hillaireEarth=AtmosphereTable.Find("earth");
   Check(Math.Abs(hillaireEarth.RayleighScatter[0]-0.005802)<1e-6 && Math.Abs(hillaireEarth.RayleighScatter[1]-0.013558)<1e-6 && Math.Abs(hillaireEarth.RayleighScatter[2]-0.0331)<1e-6,"earth Rayleigh table");
   Check(Math.Abs(hillaireEarth.MieScatter[0]-0.003996)<1e-6 && Math.Abs(hillaireEarth.MieAbsorb[0]-0.0044)<1e-6,"earth Mie table");
   Check(Math.Abs(hillaireEarth.AbsorptionExtinction[0]-0.000650)<1e-6 && Math.Abs(hillaireEarth.AbsorptionExtinction[1]-0.001881)<1e-6 && Math.Abs(hillaireEarth.AbsorptionExtinction[2]-0.000085)<1e-6,"earth ozone table");
   Check(Math.Abs(hillaireEarth.AbsorptionCenterKm-25)<0.01 && Math.Abs(hillaireEarth.AbsorptionHalfWidthKm-15)<0.01,"earth ozone layer");
   Check(Math.Abs(hillaireEarth.GroundAlbedo-0.3)<0.001 && Math.Abs(hillaireEarth.MieG-0.8)<0.001,"earth LUT parameters");
   Console.WriteLine("PASS atmosphere profiles: Mercury exosphere, seven scattering atmospheres, scale heights, colours, irradiance, Hillaire Earth table");
   for(int z=2;z<=9;z++)Check(SolarSystemPreset.IdToZones(SolarSystemPreset.ZonesToId(z))==z,"size");
   GalaxyRuntime.OnWorldReady();
   Check(GalaxyRuntime.Save==null && SaveManager.currentSavePath=="","menu");
   GalaxyRuntime.OnWorldReady(true,true);
   Check(GalaxyRuntime.Save!=null && SaveManager.currentSavePath=="" && Directory.GetFileSystemEntries(root).Length==0,"wheel preview wrote a map");
   GalaxyRuntime.CommitPreview();
   string home=GalaxyRuntime.HomePath;
   string meta=Path.Combine(home,"galaxy.json");
   var giant=GalaxyRuntime.GetPlanet("jupiter");
   giant.visited=true;
   giant.terrainVersion=1;
   string legacy=Path.Combine(home,"galaxy","planets","jupiter");
   Directory.CreateDirectory(legacy);
   File.WriteAllText(Path.Combine(legacy,"map.wbox"),"legacy terrain");
   Check(GalaxyRuntime.GetPlanetFolder(giant)==Path.Combine(legacy,"clouds-v2"),"separate atmosphere");
   Check(!PlanetRelief.CloudWorld(GalaxyRuntime.HomePlanet),"no cold on Earth");
   MapBox.instance.map_stats.marker="earth";
   for(int i=0;i<20;i++){
    var id=new[]{"mars","moon","earth","jupiter"}[i%4];
    var planet=GalaxyRuntime.GetPlanet(id);
    MapBox.instance.map_stats.world_time+=10;
    PlanetSwitcher.Enter(planet);
    Check(PlanetSwitcher.Switching,"enter "+id);
    PlanetSwitcher.OnWorldReady();
    Check(!PlanetSwitcher.Switching && Config.paused && Config.autosaves && Config.current_map_template=="test","cleanup");
    Check(GalaxyRuntime.LoadedPlanetId==id && Config.ZONE_AMOUNT_X==planet.mapSizeZones && Config.ZONE_AMOUNT_Y==planet.mapHeightZones,"target");
    var stats=MapBox.instance.map_stats;
    Check(stats.world_time==(i+1)*10 && (stats.marker==null || stats.marker==id),"clock or isolation");
    stats.marker=id;
   }
   Check(giant.terrainVersion==2 && File.ReadAllText(Path.Combine(legacy,"map.wbox"))=="legacy terrain","giant migration");
   Console.WriteLine("PASS isolated cloud saves and legacy preservation");
   GalaxyRuntime.Save.galaxyClock=5000;
   GalaxyRuntime.SaveGalaxyRaw();
   Check(GalaxyRuntime.TryResumeLastGalaxy(),"resume");
   PlanetSwitcher.OnWorldReady();
   Check(GalaxyRuntime.PreviousPlanet=="jupiter" && MapBox.instance.map_stats.world_time==5000 && MapBox.instance.map_stats.marker=="earth","restart clock sync");
   var mars=GalaxyRuntime.GetPlanet("mars");
   string file=Path.Combine(GalaxyRuntime.GetPlanetFolder(mars),"map.wbox");
   File.WriteAllText(file,"broken");
   PlanetSwitcher.Enter(mars);
   Check(!PlanetSwitcher.Switching && SaveManager.currentSavePath==home && File.ReadAllText(file)=="broken","bad map");
   File.Delete(file);
   PlanetSwitcher.Enter(mars);
   Check(!PlanetSwitcher.Switching && !File.Exists(file),"missing map");
   File.WriteAllText(meta,"{}");
   Check(GalaxyJson.Load(meta)!=null,"backup");
   GalaxyRuntime.SaveGalaxyRaw();
   Check(GalaxyJson.Load(meta+".bak")!=null,"backup preserved");
   File.WriteAllText(meta+".bak","{}");
   File.WriteAllText(meta,"{}");
   GalaxyRuntime.OnWorldReady(true);
   Check(GalaxyRuntime.Save==null && File.ReadAllText(meta)=="{}","bad metadata");
   Console.WriteLine("PASS sizes, menu, 20 simulated switches, isolation, resume, cap, damaged/missing map, backup");
   var space = new SpaceSave();
   space.galaxyId="test-galaxy"; space.seed=77; space.nextObjectId=3;
   var prog = new SpaceProgram {
    key="earth:1", planetId="earth", kingdomId=1, name="北海", colorHex="#CC7733",
    tier=2, population=1000, cities=5, soundingDone=true
   };
   space.programs.Add(prog);
   var sat = new Spacecraft {
    id="sc1", ownerKey=prog.key, ownerName=prog.name, ownerColorHex=prog.colorHex,
    kind=SpacecraftKind.Satellite, name="北海-1", mission=SpaceMission.Satellite,
    homePlanetId="earth", targetPlanetId="earth", phase=SpacecraftPhase.InOrbit,
    propulsionLevel=1, orbitPhase=0.2, orbitPeriod=12, orbitRadius=1.45
   };
   space.craft.Add(sat);
   var crew = new Spacecraft {
    id="sc2", ownerKey=prog.key, kind=SpacecraftKind.Crewed, name="北海远征-1",
    mission=SpaceMission.Crewed, crewed=true, homePlanetId="earth", targetPlanetId="mars",
    phase=SpacecraftPhase.Transfer, crew=new List<CrewMember>{new CrewMember{actorId=9,name="张三",assetId="human",profession="Unit",age=30,snapshot="{}"}}
   };
   space.craft.Add(crew);
   prog.depot.rockets=2; prog.depot.propellant=14; prog.depot.assembly=1;
   sat.serviceUntil=660; sat.serviced=true;
   prog.industry.parts=11;
   prog.industry.seconds=3.5;
   prog.industry.operators.Add(77);
   {
    var platforms=new SpaceSave();
    platforms.programs.Add(prog);
    foreach(var kind in new[]{SpacecraftKind.Cannon,SpacecraftKind.Missile}){
     var unit=new Spacecraft{id=kind,ownerKey=prog.key,kind=kind,phase=SpacecraftPhase.InOrbit,homePlanetId=prog.planetId,nextTube=3,weaponDelay=7};
     Check(CraftLife.Update(unit,prog,100)=="Commissioned","platform life");
     platforms.craft.Add(unit);
    }
    string issue;
    var weaponFile=Path.Combine(root,"weapons.json");
    var wreck=new OrbitalWreck{kind=SpacecraftKind.Station,planet="earth",longitude=.42,latitude=-.25,altitude=1.9};
    Check(!wreck.Advance(0) && !wreck.Advance(3.5),"wreck paused or in flight");
    platforms.wrecks.Add(wreck);
    SpaceJson.Save(weaponFile,platforms);
    var weaponSave=SpaceJson.Load(weaponFile,out issue);
    var debris=weaponSave.wrecks[0];
    Check(debris.age==3.5 && debris.longitude==.42 && debris.planet=="earth","reentry round trip");
    Check(debris.Advance(20) && !debris.Advance(20),"one impact across fast-forward");
    Check(debris.Damage(0)>debris.Damage(6) && debris.Damage(6)>0 && debris.Damage(12)==0 && debris.Damage(30)==0,"blast falloff");
    Check(new OrbitalWreck{kind=SpacecraftKind.Fighter}.Radius<new OrbitalWreck{kind=SpacecraftKind.Cannon}.Radius && debris.Radius==12,"wreck mass");
    SpaceJson.Save(weaponFile,weaponSave);
    Check(SpaceJson.Load(weaponFile,out issue).wrecks.Count==0,"no repeated impact on reload");
    Console.WriteLine("PASS reentry save, fast-forward, damage falloff, single impact and reload");
    Check(weaponSave.craft.Count==2 && weaponSave.craft[0].kind==SpacecraftKind.Cannon &&
          weaponSave.craft[1].kind==SpacecraftKind.Missile && weaponSave.craft[1].weaponDelay==7 &&
          weaponSave.craft[1].nextTube==3,"orbital weapon save");
    Console.WriteLine("PASS weapon platforms, lifetime, cooldown and tube index");
   }
   var spaceFile=Path.Combine(root,"space.json");
   SpaceJson.Save(spaceFile,space);
   string spaceError;
   var readSpace=SpaceJson.Load(spaceFile,out spaceError);
   Check(readSpace!=null && readSpace.programs.Count==1 && readSpace.craft.Count==2 && readSpace.craft[1].crew[0].name=="张三","space roundtrip");
   SpaceJson.Save(spaceFile,space);
   File.WriteAllText(spaceFile,"{broken");
   var backupSpace=SpaceJson.Load(spaceFile,out spaceError);
   Check(backupSpace!=null && backupSpace.craft.Count==2,"space backup");
   File.Delete(spaceFile); File.Delete(spaceFile+".bak"); File.Delete(spaceFile+".tmp");
   var tuning = new SpaceTuning{CrewCount=3};
   var earth=sol.planets.Find(x=>x.id=="earth");
   var marsPlanet=sol.planets.Find(x=>x.id=="mars");
   var jupiter=sol.planets.Find(x=>x.id=="jupiter");
   var saturn=sol.planets.Find(x=>x.id=="saturn");
   Check(Math.Abs(SpaceRules.ResearchRate(prog,space,tuning)-1.3*1.05)<0.0001,"satellite research bonus");
   prog.soundingDone=true; prog.research=479.99; prog.population=1000; prog.cities=5;
   SpaceTech.SetStage(prog,4);
   var events=new List<SpaceEvent>();
   SpaceRules.AdvanceResearch(space,prog,earth,1.0,100,tuning,events);
   Check(prog.tier==3,"tier advance with satellites");
   Check(prog.propulsionLevel==0 && prog.propulsionResearch>0,"propulsion research accrues");
   var p2=new SpaceProgram{key="earth:2",planetId="earth",kingdomId=2,tier=2,population=1000,cities=5,soundingDone=true,propulsionResearch=59.99};
   SpaceTech.SetStage(p2,3);
   var s2=new SpaceSave(); s2.programs.Add(p2);
   s2.craft.Add(new Spacecraft{id="s",ownerKey=p2.key,kind=SpacecraftKind.Satellite,phase=SpacecraftPhase.InOrbit});
   SpaceRules.AdvanceResearch(s2,p2,earth,1.0,100,tuning,new List<SpaceEvent>());
   Check(p2.propulsionLevel==1,"ion unlock");
   SpaceTech.SetStage(p2,5);
   p2.tier=3; p2.stationBuilt=true; p2.propulsionResearch=239.99;
   SpaceRules.AdvanceResearch(s2,p2,earth,1.0,200,tuning,new List<SpaceEvent>());
   Check(p2.propulsionLevel==2,"fission unlock");
   p2.tier=4; p2.probeCompleted=true; p2.gasStockpile=100; p2.probed.Add("jupiter"); p2.propulsionResearch=599.99;
   SpaceRules.AdvanceResearch(s2,p2,earth,1.0,300,tuning,new List<SpaceEvent>());
   Check(p2.propulsionLevel==3 && Math.Abs(p2.gasStockpile-40)<0.001,"fusion unlock and gas cost");
   var collector=new Spacecraft{id="c",ownerKey=p2.key,kind=SpacecraftKind.Collector,phase=SpacecraftPhase.Collecting,targetPlanetId="jupiter",propulsionLevel=1};
   var gasSave=new SpaceSave(); gasSave.programs.Add(p2); gasSave.craft.Add(collector);
   p2.gasStockpile=0;
   SpaceRules.AdvanceGas(gasSave,p2,sol.planets,60,400,tuning);
   Check(Math.Abs(p2.gasStockpile-11)<0.001,"collector gas yield and ion multiplier");
   Check(readSpace.programs[0].depot.rockets==2 && readSpace.programs[0].depot.propellant==14 &&
     readSpace.programs[0].depot.assembly==1 && readSpace.craft[0].serviced && readSpace.craft[0].serviceUntil==660,"launch stock and service persistence");
   var probeProgram=new SpaceProgram{key="earth:3",propulsionLevel=0,probed=new List<string>{"mercury","venus","mars"}};
   Check(SpaceRules.PickProbeTarget(space,probeProgram,sol.planets,earth)==moon,"chemical lunar probe");
   probeProgram.probed.Add("moon");
   Check(SpaceRules.PickProbeTarget(space,probeProgram,sol.planets,earth)==null,"chemical cannot reach jupiter");
   probeProgram.propulsionLevel=1;
   Check(SpaceRules.PickProbeTarget(space,probeProgram,sol.planets,earth)?.id=="jupiter","ion reaches outer planet");
   probeProgram.probed.Add("jupiter"); probeProgram.probed.Add("saturn");
   Check(SpaceRules.PickCollectorTarget(space,probeProgram,sol.planets,earth)?.id=="jupiter","collector target");
   {
    var flights=new SpaceSave();
    var agency=new SpaceProgram{key="earth:91",planetId="earth",population=60,tier=3,stationBuilt=true};
    flights.programs.Add(agency);
    SpaceTech.SetStage(agency,4);
    Check(SpaceRules.ColonyTarget(flights,agency,sol.planets,earth)==null,"survey before settlement");
    agency.landed.Add("moon");
    agency.landed.Add("mars");
    Check(SpaceRules.ColonyTarget(flights,agency,sol.planets,earth)==moon,"first lunar colony");
    var migration=new Spacecraft{id="settlers",ownerKey=agency.key,kind=SpacecraftKind.Colony,crewed=true,
      homePlanetId="earth",targetPlanetId="moon",phase=SpacecraftPhase.InOrbit,colonyStage=4,
      crew=new List<CrewMember>{new CrewMember{actorId=31,name="A"},new CrewMember{actorId=32,name="B"}}};
    flights.craft.Add(migration);
    Check(SpaceRules.HasColony(flights,agency.key,"moon") && !SpaceRules.HasColony(flights,"earth:92","moon"),"national colony lock");
    Check(SpaceRules.ColonyTarget(flights,agency,sol.planets,earth)==null,"no parallel migrations");
    var colonyPath=Path.Combine(root,"colonies.json");
    SpaceJson.Save(colonyPath,flights);
    string why;
    var round=SpaceJson.Load(colonyPath,out why);
    Check(round.craft[0].crew.Count==2 && round.craft[0].colonyStage==4,"colonist manifest");
    flights.craft.Clear();
    flights.programs.Add(new SpaceProgram{key="moon:91",planetId="moon",motherProgram=agency.key,foundingShip="settlers",founders=2,supplyFood=48});
    Check(SpaceRules.ColonyTarget(flights,agency,sol.planets,earth)==null,"tier gate");
    agency.tier=4;
    Check(SpaceRules.ColonyTarget(flights,agency,sol.planets,earth)?.id=="mars","interplanetary expansion");
    SpaceJson.Save(colonyPath,flights);
    round=SpaceJson.Load(colonyPath,out why);
    Check(round.programs[1].supplyFood==48 && SpaceRules.HasColony(round,agency.key,"moon"),"colony links");
    Console.WriteLine("PASS colonial survey, route, duplicates, crew and saved links");
   }
   var crewProgram=new SpaceProgram{key="earth:4",probed=new List<string>{"mars"}};
   Check(SpaceRules.PickCrewedTarget(space,crewProgram,sol.planets,earth)?.id=="mars","crewed target");
   crewProgram.probed.Add("moon");
   Check(SpaceRules.PickCrewedTarget(space,crewProgram,sol.planets,earth)==moon,"moon prioritized");
   Check(SpaceRules.CanReachAtLevel(0,moon,earth) && !SpaceRules.CanReachAtLevel(0,moon,jupiter) &&
     SpaceRules.TransferYears(earth,moon,0,true)<SpaceRules.TransferYears(earth,marsPlanet,0,true),"lunar routing");
   Check(!SpaceRules.IsGasOrIce(earth) && SpaceRules.IsGasOrIce(jupiter) && SpaceRules.IsGasOrIce(saturn),"giant types");
   Check(Math.Abs(SpaceRules.TransferYears(earth,marsPlanet,0,false)-0.45)<0.0001,"transfer time");
   double r1=SpaceRules.Random01(77,"earth:1",1,"Probe",1), r2=SpaceRules.Random01(77,"earth:1",1,"Probe",1);
   Check(r1==r2 && r1>=0 && r1<1,"deterministic rng");
   var techP=new SpaceProgram{key="earth:5",planetId="earth",kingdomId=5,population=100,cities=1,tier=0};
   var techSave=new SpaceSave(); techSave.programs.Add(techP);
   Check(SpaceTech.Stage(techP)==SpaceTech.Ancient && SpaceTech.Next(techP)==SpaceTech.MedievalMilestone,"ancient start");
   var ages=new List<SpaceEvent>();
   SpaceRules.AdvanceTech(techSave,techP,3000,1,tuning,ages);
   Check(SpaceTech.Stage(techP)==SpaceTech.Medieval && !SpaceTech.Has(techP,SpaceTech.Astronomy),"no early astronomy");
   var checklist=new CivicChecklist();
   checklist.Include("type_house");
   checklist.Include("type_house");
   checklist.Include("type_bonfire");
   checklist.Include("type_stockpile");
   checklist.Include("type_library");
   checklist.Apply(techP,false);
   Check(techP.medievalTotal==4 && techP.medievalComplete==3 && techP.missingBuilding=="议事厅","duplicates and unrelated buildings ignored");
   SpaceRules.AdvanceTech(techSave,techP,3000,2,tuning,ages);
   Check(SpaceTech.Stage(techP)==0 && techP.techProgress==40 && SpaceTech.Next(techP)==SpaceTech.RenaissanceMilestone,"incomplete town blocks renaissance");
   checklist.Include("type_hall");
   checklist.Apply(techP,false);
   SpaceRules.AdvanceTech(techSave,techP,1,3,tuning,ages);
   Check(SpaceTech.Stage(techP)==1 && SpaceTech.Next(techP)==SpaceTech.Astronomy && !SpaceTech.Has(techP,SpaceTech.Astronomy),"renaissance starts astronomy");
   Check(ages.Count==2 && ages[0].type=="StageUp" && ages[1].type=="StageUp","era notifications");
   Check(SpaceTech.NextBuildingStage(0,0)==0 && SpaceTech.NextBuildingStage(0,5)==1 &&
     SpaceTech.NextBuildingStage(1,1)==1 && SpaceTech.NextBuildingStage(1,2)==2,"building advances once per completed job");
   Console.WriteLine("PASS ancient, medieval, native building checklist, Renaissance, staged renovations");
   techP.researchTech=SpaceTech.Astronomy; techP.techProgress=SpaceTech.Goal(SpaceTech.Astronomy)-0.01;
   var techEvents=new List<SpaceEvent>();
   SpaceRules.AdvanceTech(techSave,techP,1.0,10,tuning,techEvents);
   Check(techP.techs.Contains(SpaceTech.Astronomy) && SpaceTech.Stage(techP)==1,"tech chain starts with astronomy");
   Check(SpaceTech.Next(techP)==SpaceTech.Heliocentrism,"tech chain advances to heliocentrism");
   SpaceTech.SetStage(techP,5);
   Check(SpaceTech.Stage(techP)==5 && SpaceTech.Has(techP,SpaceTech.ControlledFusion),"tech stage reaches controlled fusion");
   foreach (var scenario in new[]{(30,1,1),(80,1,0),(60,1,3),(300,3,4),(1500,10,24)}) {
     var civ=new SpaceProgram {key="earth:11",planetId="earth",population=scenario.Item1,cities=scenario.Item2,labs=scenario.Item3};
     civ.medievalTotal=civ.medievalComplete=4;
     var sim=new SpaceSave(); sim.programs.Add(civ);
     var milestones=new List<int>();
     for(int sec=1;sec<=180*60 && SpaceTech.Stage(civ)<5;sec++){
       int prior=SpaceTech.Stage(civ);
       if(prior>=2 && civ.labs>0) civ.industry.parts=4;
       if(prior>=3 && civ.labs==0) {
         civ.industry.plants=1; civ.industry.mills=1; civ.soundingDone=true;
       }
       SpaceRules.AdvanceTech(sim,civ,1,sec,new SpaceTuning(),new List<SpaceEvent>());
       if(SpaceTech.Stage(civ)>prior) milestones.Add(sec);
     }
     Check(milestones.Count==6 && milestones[5]>=48*60,"era pacing bounds");
     Console.WriteLine($"Population {civ.population}, labs {civ.labs}, era years: "+string.Join(", ",milestones.ConvertAll(t=>Math.Round(t/60.0,1))));
   }
   var small=new SpaceProgram{population=29,cities=1};
   SpaceTech.SetStage(small,2); small.techProgress=22; small.researchTech=SpaceTech.SpaceEngineering;
   SpaceRules.AdvanceTech(techSave,small,30,30,tuning,techEvents);
   Check(small.techProgress==22,"population decline preserves progress");
   small.population=30; small.labs=1;
   double basic=SpaceRules.TechnologyRate(techSave,small,small.researchTech,tuning);
   small.industry.steel=1;
   double ready=SpaceRules.TechnologyRate(techSave,small,small.researchTech,tuning);
   Check(basic>0 && ready>basic,"labs allow small country and steel speeds modernization");
   Check(SpaceRules.TechnologyRate(techSave,small,small.researchTech,new SpaceTuning{ResearchMultiplier=0})==0,"pause science");
   Check(Math.Abs(SpaceRules.TechnologyRate(techSave,small,small.researchTech,new SpaceTuning{ResearchMultiplier=2})-2*ready)<1e-8,"research multiplier");
   var stalled=new SpaceProgram{population=150,cities=1,baseStatus=SpaceBaseStatus.Operational};
   SpaceTech.SetStage(stalled,3);
   stalled.researchTech=SpaceTech.OrbitalEngineering; stalled.techProgress=140;
   SpaceRules.AdvanceTech(techSave,stalled,60,60,tuning,techEvents);
   Check(SpaceTech.Stage(stalled)==3 && stalled.techProgress==140,"no orbit with base alone");
   var starter=stalled.industry;
   starter.operators.Add(1); starter.metallurgists.Add(2); starter.engineers.Add(3);
   starter.Connect(3,0);
   int stones=9;
   starter.Advance(24,(r,n)=>{
     if(r=="wood") return 1;
     if(r=="ore_stone" && IndustryState.Surplus("stone",stones)>=3){stones-=3; return 1;}
     return 0;
   });
   Check(starter.madeParts && starter.parts==1 && stones==6,"metal-poor city can start industry");
   starter.parts=0;
   SpaceRules.AdvanceTech(techSave,stalled,1,61,tuning,techEvents);
   Check(SpaceTech.Stage(stalled)==4,"part consumed by rocket still counts");
   Console.WriteLine("PASS industrial bootstrap, stone fallback, orbital prerequisites, retained progress");
   var savedGrid=readSpace.programs[0].industry;
   Check(savedGrid.parts==11 && savedGrid.seconds==3.5 && savedGrid.operators.Count==0,"industry persisted, jobs re-surveyed");
   var grid=new IndustryState();
   grid.operators.Add(1); grid.metallurgists.Add(2); grid.engineers.Add(3);
   grid.Connect(2,1);
   int wood=9, metal=3;
   int Supply(string res,int count) {
     if(res=="ore_stone") return 0;
     int taken=Math.Min(count,IndustryState.Surplus(res,res=="wood"?wood:metal));
     if(res=="wood") wood-=taken; else metal-=taken;
     return taken;
   }
   grid.Advance(11,Supply);
   Check(wood==9 && grid.steel==0,"wait for full cycle");
   grid.Advance(1,Supply);
   Check(grid.steel==2 && grid.parts==0 && grid.power==4 && grid.demand==6,"first heat");
   grid.Advance(12,Supply);
   Check(grid.parts==1 && grid.steel==1 && grid.ResearchBonus()==0,"machine works under brownout");
   grid.Connect(3,1);
   Check(grid.ResearchBonus()==0.05,"modern grid powers labs");
   grid.Advance(60,Supply);
   Check(grid.parts==2 && grid.steel==0 && wood==8 && metal==2 && grid.power==0,"reserves and blackout");
   grid.ResetGrid(); grid.Advance(120,Supply);
   Check(grid.parts==2 && grid.operators.Count==0,"demolition keeps stock only");
   grid.steel=999; grid.parts=-1; grid.seconds=double.NaN; grid.Normalize();
   Check(grid.steel==240 && grid.parts==0 && grid.seconds==0,"inventory bounds");
   var legacyIndustry=new SpaceSave();
   legacyIndustry.programs.Add(new SpaceProgram{planetId="earth", key="earth:8", industry=null});
   SpaceJson.Normalize(legacyIndustry);
   Check(legacyIndustry.programs[0].industry!=null,"legacyIndustry economy initialization");
   var depot=new LaunchDepot();
   var stock=new IndustryState{steel=2,parts=1};
   depot.Advance(stock,14,(r,n)=>n);
   Check(depot.rockets==0 && stock.parts==1,"assembly clock");
   depot.Advance(stock,1,(r,n)=>n);
   Check(depot.rockets==1 && stock.parts==0 && stock.steel==0 && depot.propellant==4,"industrial assembly");
   int lunarCost=LaunchDepot.Cost(SpaceMission.Crewed,earth,moon);
   Check(lunarCost==6 && !depot.Spend(lunarCost) && depot.rockets==1 && depot.propellant==4,"reserve return fuel");
   depot.Advance(stock,15,(r,n)=>n);
   Check(depot.Spend(lunarCost) && depot.rockets==0 && depot.propellant==2,"launch inventory debit");
   depot.Refund(lunarCost);
   Check(depot.rockets==1 && depot.propellant==8 && depot.assembly==1,"rollback");
   depot.Advance(stock,3600,(r,n)=>n);
   Check(depot.rockets==3 && depot.propellant==36 && depot.assembly==0,"capped raw assembly");
   depot=new LaunchDepot();
   depot.Advance(stock,300,(r,n)=>0);
   Check(depot.shortMetal && depot.shortWood && depot.rockets==0 && depot.propellant==0,"shortages");
   var fleet=new SpaceProgram{baseStatus=SpaceBaseStatus.Operational};
   foreach(string kind in new[]{SpacecraftKind.Satellite,SpacecraftKind.Collector,SpacecraftKind.Station,SpacecraftKind.Probe}){
     var unit=new Spacecraft{kind=kind,phase=kind==SpacecraftKind.Collector?SpacecraftPhase.Collecting:SpacecraftPhase.InOrbit};
     fleet.industry.parts=5;
     Check(CraftLife.Update(unit,fleet,3000)=="Commissioned" && unit.serviceUntil>3000,"legacy full service life");
     double due=unit.serviceUntil;
     Check(CraftLife.Update(unit,fleet,due-1)==null && CraftLife.Update(unit,fleet,due)=="Serviced" &&
       unit.serviceUntil>due && fleet.industry.parts==3,"paid maintenance");
     Check(CraftLife.Update(unit,fleet,unit.serviceUntil)=="Retired" && fleet.industry.parts==3,"single extension");
     unit.serviced=false; fleet.industry.parts=0;
     Check(CraftLife.Update(unit,fleet,unit.serviceUntil)=="Retired","unfunded retirement");
     unit.crew.Add(new CrewMember{actorId=42});
     Check(CraftLife.Update(unit,fleet,unit.serviceUntil)==null,"protect crew");
   }
   Check(CraftLife.Update(crew,fleet,999999)==null,"no crew expiry");
   var crowded=new SpaceSave();
   crowded.craft.Add(crew);
   for(int j=0;j<512;j++) crowded.craft.Add(new Spacecraft{id="old"+j,ownerKey=prog.key,phase=SpacecraftPhase.Derelict});
   SpaceJson.Normalize(crowded);
   Check(crowded.craft.Count==512 && crowded.craft[0]==crew && crew.crew.Count==1,"trim derelicts before crew");
   var gasUnit=gasSave.craft.Find(c=>c.kind==SpacecraftKind.Collector);
   gasUnit.serviceUntil=430;
   double beforeExpiry=p2.gasStockpile;
   SpaceRules.AdvanceGas(gasSave,p2,sol.planets,60,460,tuning);
   Check(Math.Abs(p2.gasStockpile-beforeExpiry-5.5)<0.001,"collector stops at expiry");
   Console.WriteLine("PASS moon migration, map swaps, depot, round-trip propellant, maintenance and retirement");
   Console.WriteLine("PASS industry, power, labor reset, city reserves, inventory, migration");
   var oldTech=new SpaceProgram{tier=4,propulsionLevel=3};
   SpaceTech.Migrate(oldTech);
   Check(SpaceTech.Stage(oldTech)==5,"old saves migrate to fusion stage");
   Console.WriteLine("PASS space data roundtrip/backup, research, propulsion, gas, targets, transfer, deterministic rng");
  } finally {Directory.Delete(root,true);}
 }
}





