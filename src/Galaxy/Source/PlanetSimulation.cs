using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Galaxy
{
    // Workers only read the frozen survey and craft lists. No MapBox, Unity, RNG or IO.
    internal static class PlanetSimulation
    {
        private sealed class PlanetJob
        {
            public PlanetData planet;
            public readonly List<SpaceProgram> originals = new List<SpaceProgram>();
            public readonly List<SpaceProgram> copies = new List<SpaceProgram>();
            public readonly List<SpaceEvent> events = new List<SpaceEvent>();
        }
        static readonly ParallelOptions options = new ParallelOptions {
            MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount-1))
        };
        internal static int LastCount;
        internal static long Batches;
        internal static double Remaining(SpaceProgram p,double end,double simulated)
        {
            return p.simulationClock < 0 ? simulated :
                Math.Max(0,Math.Min(simulated,end-p.simulationClock));
        }
        private static void Science(SpaceSave save,SpaceProgram p,PlanetData planet,
            IList<PlanetData> planets,double dt,double end,SpaceTuning tuning,List<SpaceEvent> events)
        {
            if(dt<=0)return;
            SpaceRules.AdvanceResearch(save,p,planet,dt,end,tuning,events);
            SpaceRules.AdvanceTech(save,p,dt,end,tuning,events);
            SpaceRules.AdvanceGas(save,p,planets,dt,end,tuning);
            p.simulationClock=end;
        }
        // Run at most once per game second for remote planets. A switch drains the fractional tail.
        internal static bool Advance(SpaceSave save,GalaxySave galaxy,string loaded,double now,double dt,
            SpaceTuning tuning,List<SpaceEvent> events,bool flush=false)
        {
            if(dt<=0 && !flush)return false;
            bool due=false;
            foreach(var p in save.programs){
                if(p==null || !p.active || p.planetId==loaded)continue;
                if(p.simulationClock<0)p.simulationClock=Math.Max(0,now-dt);
                if(now>p.simulationClock && (flush || now-p.simulationClock>=1))due=true;
            }
            if(!due){
                if(flush)return false;
                PlanetData planet=null;
                foreach(var item in galaxy.planets)if(item!=null && item.id==loaded){planet=item;break;}
                foreach(var p in save.programs)
                    if(p!=null && p.active && p.planetId==loaded)
                        Science(save,p,planet,galaxy.planets,dt,now,tuning,events);
                return false;
            }
            var jobs=new List<PlanetJob>();
            foreach(var planet in galaxy.planets){
                if(planet==null || (flush && planet.id==loaded))continue;
                PlanetJob job=null;
                foreach(var p in save.programs){
                    if(p==null || !p.active || p.planetId!=planet.id)continue;
                    if(planet.id!=loaded && p.simulationClock>=now)continue;
                    if(job==null){job=new PlanetJob{planet=planet};jobs.Add(job);}
                    job.originals.Add(p);job.copies.Add(p.ScienceCopy());
                }
            }
            Parallel.For(0,jobs.Count,options,i=>{
                var j=jobs[i];
                foreach(var p in j.copies){
                    double elapsed=j.planet.id==loaded?dt:Math.Min(3600,now-p.simulationClock);

                    while(elapsed>0){
                        double step=Math.Min(1,elapsed);
                        elapsed-=step;
                        Science(save,p,j.planet,galaxy.planets,step,now-elapsed,tuning,j.events);
                    }
                }
            });
            // The synchronous join guarantees no worker survives a save or planet switch.
            foreach(var job in jobs){
                for(int i=0;i<job.originals.Count;i++)job.originals[i].CommitScience(job.copies[i]);
                events.AddRange(job.events);
            }
            if(!flush){LastCount=jobs.Count;Batches++;}
            return jobs.Count>0;
        }
    }
}
