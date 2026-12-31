using System;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class OrbitalCombat
    {
        internal static int Hull(Spacecraft c)
        {
            return c.kind == SpacecraftKind.Station ? 6 : c.kind == SpacecraftKind.Fighter ? 3 : 4;
        }

        internal static bool OnOrbit(Spacecraft c, string planet)
        {
            return c != null && c.launchSucceeded && c.phase == SpacecraftPhase.InOrbit &&
                c.homePlanetId == planet && (string.IsNullOrEmpty(c.targetPlanetId) || c.targetPlanetId == planet) &&
                !c.crewed && (c.crew == null || c.crew.Count == 0);
        }

        // Each volley resolves simultaneously, including mutual kills.
        internal static bool Advance(List<Spacecraft> fleet, string planet, double dt,
            Func<Spacecraft,Spacecraft,bool> hostile, Func<Spacecraft,bool> armedSatellite,
            Action<Spacecraft,Spacecraft> destroyed)
        {
            if(dt<=0) return false;
            bool changed=false;
            Dictionary<Spacecraft,Spacecraft> hits=null;
            var idle=new HashSet<Spacecraft>();
            while(dt>0)
            {
                double step=dt;
                bool firing=false;
                foreach(var f in fleet)
                {
                    if(!OnOrbit(f,planet) || f.kind!=SpacecraftKind.Fighter) continue;
                    if(idle.Contains(f)) continue;
                    if(f.weaponDelay<=0) step=0;
                    if(f.weaponDelay>0) step=Math.Min(step,f.weaponDelay);
                    firing=true;
                }
                if(!firing) break;
                foreach(var f in fleet)
                {
                    if(!OnOrbit(f,planet) || f.kind!=SpacecraftKind.Fighter) continue;
                    f.beamLife=Math.Max(0,f.beamLife-step);
                    if(f.beamLife==0) f.beamTarget=null;
                    f.weaponDelay=Math.Max(0,f.weaponDelay-step);
                    if(f.weaponDelay>0 || idle.Contains(f)) continue;
                    Spacecraft target=null;
                    int best=4;
                    foreach(var c in fleet)
                    {
                        if(!OnOrbit(c,planet) || c.ownerKey==f.ownerKey) continue;
                        int rank=c.kind==SpacecraftKind.Fighter?0:SpacecraftKind.Weapon(c.kind)?1:
                            c.kind==SpacecraftKind.Station?2:c.kind==SpacecraftKind.Satellite && armedSatellite(c)?1:4;
                        if(rank>=best || !hostile(f,c)) continue;
                        target=c; best=rank;
                        if(best==0) break;
                    }
                    f.pursuit=target;
                    if(target==null) { f.weaponDelay=2; idle.Add(f); continue; }
                    f.weaponDelay=4;
                    f.beamTarget=target;
                    f.beamLife=.65;
                    target.hullDamage++;
                    if(target.hullDamage==Hull(target))
                    {
                        if(hits==null) hits=new Dictionary<Spacecraft,Spacecraft>();
                        hits[target]=f;
                    }
                    changed=true;
                }
                dt-=step;
                if(hits==null || hits.Count==0) continue;
                foreach(var victim in hits.Keys) fleet.Remove(victim);
                foreach(var pair in hits) destroyed(pair.Value,pair.Key);
                hits.Clear();
            }
            return changed;
        }
    }
}
