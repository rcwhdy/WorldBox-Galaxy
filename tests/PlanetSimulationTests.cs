using System;
using System.Collections.Generic;
using Galaxy;

static class PlanetSimulationTests {
 static void Assert(bool pass){if(!pass)throw new Exception("planet sync invariant failed");}
 internal static void Run(){
  var g=SolarSystemPreset.Create(987,4,4);
  var save=new SpaceSave{seed=987,galaxyId=g.galaxyId};
  var events=new List<SpaceEvent>();
  var tuning=new SpaceTuning();
  foreach(var id in new[]{"earth","moon","mars","venus"})
   save.programs.Add(new SpaceProgram{planetId=id,key=id+":1",population=300,cities=2,active=id!="venus"});
  var earth=save.programs[0];var moon=save.programs[1];var mars=save.programs[2];
  save.craft.Add(new Spacecraft{id="gas",kind=SpacecraftKind.Collector,phase=SpacecraftPhase.Collecting,
   targetPlanetId="jupiter",ownerKey=mars.key,serviceUntil=102});
  for(int i=1;i<=9;i++)PlanetSimulation.Advance(save,g,"earth",100+i*.25,.25,tuning,events);
  Assert(PlanetSimulation.LastCount==3 && moon.simulationClock==102 && mars.simulationClock==102);
  Assert(mars.gasStockpile>0 && moon.gasStockpile==0 && save.programs[3].research==0);
  double gas=mars.gasStockpile;
  Assert(PlanetSimulation.Advance(save,g,"earth",102.25,0,tuning,events,true));
  Assert(!PlanetSimulation.Advance(save,g,"earth",102.25,0,tuning,events,true));
  Assert(Math.Abs(earth.research-mars.research)<1e-7 && mars.gasStockpile==gas);
  SpaceTech.SetStage(moon,5);
  moon.remote=new RemoteIndustry{generators=2,smelters=1,engineers=1,wood=15,metal=12,assembly=true};
  var frozen=moon.remote;
  string json=Newtonsoft.Json.JsonConvert.SerializeObject(save);
  var copy=Newtonsoft.Json.JsonConvert.DeserializeObject<SpaceSave>(json);
  Assert(copy.programs[2].simulationClock==102.25);
  Assert(Newtonsoft.Json.JsonConvert.DeserializeObject<SpaceProgram>("{}").simulationClock==-1);
  PlanetSimulation.Advance(save,g,"moon",103.25,1,tuning,events);
  Assert(earth.simulationClock==103.25 && moon.simulationClock==103.25 && mars.simulationClock==103.25);
  Assert(mars.gasStockpile==gas && Math.Abs(earth.research-moon.research)<1e-7);
  var remote=copy.programs[1];
  PlanetSimulation.Advance(copy,g,"earth",162.25,60,tuning,events);
  Assert(remote.industry.steel>0 && remote.depot.propellant==16 && remote.depot.rockets>0);
  Assert(remote.remote.wood+remote.remote.usedWood==15 && remote.remote.metal+remote.remote.usedMetal==12);
  Assert(frozen.wood==15 && moon.depot.propellant==0);
  var used=remote.remote.usedWood;
  PlanetSimulation.Advance(copy,g,"earth",162.25,0,tuning,events,true);
  Assert(remote.remote.usedWood==used);
  Console.WriteLine("Planet simulation PASS");
 }
}
