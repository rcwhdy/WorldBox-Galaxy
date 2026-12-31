using System;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class OrbitalCombat
    {
        internal static int Hull(Spacecraft c)
        {
            return FleetRules.Plating(c.kind);
        }

        internal static bool OnOrbit(Spacecraft c, string planet)
        {
            return c != null && c.launchSucceeded && c.phase == SpacecraftPhase.InOrbit &&
                FleetRules.Orbit(c)==planet && (string.IsNullOrEmpty(c.targetPlanetId) || c.targetPlanetId == planet) &&
                ((c.frontierShip && c.kind==SpacecraftKind.Lander) ||
                 (!c.crewed && (c.crew == null || c.crew.Count == 0)));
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
                    if(!OnOrbit(f,planet) || !FleetRules.Armed(f.kind)) continue;
                    if(idle.Contains(f)) continue;
                    if(f.weaponDelay<=0) step=0;
                    if(f.weaponDelay>0) step=Math.Min(step,f.weaponDelay);
                    firing=true;
                }
                if(!firing) break;
                foreach(var f in fleet)
                {
                    if(!OnOrbit(f,planet) || !FleetRules.Armed(f.kind)) continue;
                    if(idle.Contains(f))continue;
                    f.beamLife=Math.Max(0,f.beamLife-step);
                    if(f.beamLife==0) f.beamTarget=null;
                    f.weaponDelay=Math.Max(0,f.weaponDelay-step);
                    if(f.weaponDelay>0 || idle.Contains(f)) continue;
                    Spacecraft target=null;
                    int best=99;
                    foreach(var c in fleet)
                    {
                        if(!OnOrbit(c,planet) || c.ownerKey==f.ownerKey) continue;
                        int rank=FleetRules.Rank(f,c,c.kind==SpacecraftKind.Satellite && armedSatellite(c));
                        if(rank>=best || !hostile(f,c)) continue;
                        target=c; best=rank;
                        if(best==0) break;
                    }
                    f.pursuit=target;
                    if(target==null) {
                        // No arrivals within this slice. Settle idle polling once, including
                        // any number of complete cooldowns skipped by fast-forward.
                        double rest=Math.Max(0,dt-step);
                        f.weaponDelay=2-(rest%2);
                        f.beamLife=Math.Max(0,f.beamLife-rest);
                        if(f.beamLife==0)f.beamTarget=null;
                        idle.Add(f);continue;
                    }
                    f.weaponDelay=FleetRules.Reload(f.kind);
                    f.beamTarget=target;
                    f.beamLife=.65;
                    target.hullDamage+=FleetRules.Attack(f.kind);
                    if(target.hullDamage>=Hull(target))
                    {
                        if(hits==null) hits=new Dictionary<Spacecraft,Spacecraft>();
                        if(!hits.ContainsKey(target))hits[target]=f;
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
