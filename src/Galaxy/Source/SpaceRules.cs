using System;
using System.Collections.Generic;

namespace Galaxy
{
    /// <summary>Runtime tuning passed into the pure rules. Defaults match the plan.</summary>
    public sealed class SpaceTuning
    {
        public double ResearchMultiplier = 1.0;
        public double FailureMultiplier = 1.0;
        public double GasMultiplier = 1.0;
        public int CrewCount = 3;
        public int ObjectLimit = 96;
        public int EventLogLimit = 100;
    }

    /// <summary>
    /// Deterministic space progression and mission rules. No UnityEngine or
    /// WorldBox types are referenced here; the runtime supplies snapshots.
    /// </summary>
    public static class SpaceRules
    {
        public const double SecondsPerYear = 60.0;
        public const double LaunchAnimationSeconds = 3.0;
        public const double GasCap = 999.0;
        public const int MaxSatellites = 3;
        public const int MaxCollectors = 4;
        public const int MaxCrew = 5;
        public const int MinCrew = 2;

        private static readonly string[] GiantIds = { "jupiter", "saturn", "uranus", "neptune" };

        public static double TierGoal(int tier)
        {
            switch (tier)
            {
                case 0: return 60;
                case 1: return 180;
                case 2: return 480;
                case 3: return 1200;
                default: return 0;
            }
        }

        public static double PropulsionGoal(int level)
        {
            switch (level)
            {
                case 0: return 60;   // ion
                case 1: return 240;  // fission
                case 2: return 600;  // fusion
                default: return 0;
            }
        }

        public static int CountActive(SpaceSave save, string ownerKey, string kind)
        {
            if (save == null || save.craft == null) return 0;
            int count = 0;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c == null || c.ownerKey != ownerKey || c.kind != kind) continue;
                if (c.phase == SpacecraftPhase.Derelict || c.phase == SpacecraftPhase.Returned) continue;
                count++;
            }
            return count;
        }

        public static int CountCollectors(SpaceSave save, string ownerKey, string targetId)
        {
            if (save == null || save.craft == null) return 0;
            int count = 0;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c == null || c.ownerKey != ownerKey || c.kind != SpacecraftKind.Collector) continue;
                if (c.phase == SpacecraftPhase.Derelict || c.phase == SpacecraftPhase.Returned) continue;
                if (c.targetPlanetId == targetId) count++;
            }
            return count;
        }

        public static int CountCollectors(SpaceSave save, string ownerKey)
        {
            if (save == null || save.craft == null) return 0;
            int count = 0;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c == null || c.ownerKey != ownerKey || c.kind != SpacecraftKind.Collector) continue;
                if (c.phase == SpacecraftPhase.Derelict || c.phase == SpacecraftPhase.Returned) continue;
                count++;
            }
            return count;
        }

        public static bool HasLaunching(SpaceSave save, string ownerKey)
        {
            if (save == null || save.craft == null) return false;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c != null && c.ownerKey == ownerKey && c.phase == SpacecraftPhase.Launching) return true;
            }
            return false;
        }

        public static bool HasActiveCrewed(SpaceSave save, string ownerKey)
        {
            if (save == null || save.craft == null) return false;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c == null || c.ownerKey != ownerKey || !c.crewed) continue;
                if (c.phase == SpacecraftPhase.Derelict) continue;
                if (c.phase == SpacecraftPhase.Returned && c.crewRestored) continue;
                return true;
            }
            return false;
        }

        public static int ActiveCraftCount(SpaceSave save)
        {
            if (save == null || save.craft == null) return 0;
            int n = 0;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c == null) continue;
                if (c.phase == SpacecraftPhase.Returned || c.phase == SpacecraftPhase.Derelict) continue;
                n++;
            }
            return n;
        }

        public static double ResearchRate(SpaceProgram p, SpaceSave save, SpaceTuning tuning)
        {
            if (p == null) return 0;
            tuning = tuning ?? new SpaceTuning();
            int pop = Math.Max(0, Math.Min(3000, p.population));
            int cities = Math.Max(0, Math.Min(15, p.cities));
            double baseRate = 0.10 + 0.0008 * pop + 0.08 * cities;
            int satellites = Math.Min(MaxSatellites, CountActive(save, p.key, SpacecraftKind.Satellite));
            double bonus = 1.0 + 0.05 * satellites + (p.stationBuilt ? 0.10 : 0.0);
            double rate = baseRate * tuning.ResearchMultiplier * bonus;
            int labs = Math.Max(0, Math.Min(24, p.labs));
            rate *= 1.0 + 0.15 * labs + p.industry.ResearchBonus();
            if (rate < 0 || double.IsNaN(rate) || double.IsInfinity(rate)) return 0;
            return rate;
        }

        public static double PropulsionRate(SpaceProgram p, SpaceSave save, SpaceTuning tuning)
        {
            return ResearchRate(p, save, tuning) * 0.5;
        }

        public static bool CanAdvanceTier(SpaceProgram p, SpaceSave save, int nextTier)
        {
            if (p == null) return false;
            int stage = SpaceTech.Stage(p);
            switch (nextTier)
            {
                case 1:
                    return stage >= 3 && p.population >= 80 && p.cities >= 1;
                case 2:
                    return stage >= 3 && p.population >= 200 && p.cities >= 2 && p.soundingDone;
                case 3:
                    return stage >= 4 && p.population >= 400 && p.cities >= 3 &&
                        CountActive(save, p.key, SpacecraftKind.Satellite) >= 1;
                case 4:
                    return stage >= 5 && p.population >= 700 && p.cities >= 4 &&
                        p.stationBuilt && p.probeCompleted;
                default:
                    return false;
            }
        }

        public static bool HasProbedGiant(SpaceProgram p)
        {
            if (p == null || p.probed == null) return false;
            for (int i = 0; i < p.probed.Count; i++)
            {
                for (int j = 0; j < GiantIds.Length; j++)
                    if (p.probed[i] == GiantIds[j]) return true;
            }
            return false;
        }

        public static bool CanUnlockPropulsion(SpaceProgram p, SpaceSave save, int nextLevel)
        {
            if (p == null) return false;
            int stage = SpaceTech.Stage(p);
            switch (nextLevel)
            {
                case 1:
                    return stage >= 3 && p.tier >= 2 &&
                        CountActive(save, p.key, SpacecraftKind.Satellite) >= 1;
                case 2:
                    return stage >= 4 && SpaceTech.Has(p, SpaceTech.NuclearFission) &&
                        p.tier >= 3 && p.stationBuilt;
                case 3:
                    return stage >= 5 && SpaceTech.Has(p, SpaceTech.ControlledFusion) &&
                        p.tier >= 4 && HasProbedGiant(p) && p.gasStockpile >= 60;
                default:
                    return false;
            }
        }

        /// <summary>Advances one loaded planet's program. Emits milestone events.</summary>
        public static void AdvanceResearch(SpaceSave save, SpaceProgram p, PlanetData planet,
            double dt, double now, SpaceTuning tuning, List<SpaceEvent> events)
        {
            if (save == null || p == null || !p.active || dt <= 0) return;
            tuning = tuning ?? new SpaceTuning();

            if (p.tier < 4)
            {
                p.research += dt * ResearchRate(p, save, tuning);
                double goal = TierGoal(p.tier);
                while (p.tier < 4 && p.research >= goal && CanAdvanceTier(p, save, p.tier + 1))
                {
                    p.tier++;
                    p.research = 0;
                    AddEvent(events, tuning.EventLogLimit, MakeEvent(now, "TierUp", p, null, null));
                    goal = TierGoal(p.tier);
                }
                if (p.tier < 4)
                {
                    goal = TierGoal(p.tier);
                    if (p.research > goal) p.research = goal;
                }
                else
                {
                    p.research = 0;
                }
            }
            else
            {
                p.research = 0;
            }

            if (p.propulsionLevel < 3)
            {
                p.propulsionResearch += dt * PropulsionRate(p, save, tuning);
                double goal = PropulsionGoal(p.propulsionLevel);
                while (p.propulsionLevel < 3 && p.propulsionResearch >= goal &&
                       CanUnlockPropulsion(p, save, p.propulsionLevel + 1))
                {
                    p.propulsionLevel++;
                    if (p.propulsionLevel == 3)
                    {
                        p.gasStockpile = Math.Max(0, p.gasStockpile - 60);
                    }
                    p.propulsionResearch = 0;
                    AddEvent(events, tuning.EventLogLimit, MakeEvent(now, "PropulsionUp", p, null, null));
                    goal = PropulsionGoal(p.propulsionLevel);
                }
                if (p.propulsionLevel < 3)
                {
                    goal = PropulsionGoal(p.propulsionLevel);
                    if (p.propulsionResearch > goal) p.propulsionResearch = goal;
                }
                else
                {
                    p.propulsionResearch = 0;
                }
            }
            else
            {
                p.propulsionResearch = 0;
            }
            p.lastScienceClock = now;
        }

        /// <summary>
        /// Advances the sequential technology chain. Population and research
        /// buildings feed the same research rate as the space program, so the
        /// observatory/institute/fusion lab visibly accelerate progress.
        /// </summary>
        // Add adoption time to the old research duration. Scale both with the
        // user's research setting, preserving the original progress units.
        public static double TechnologyRate(SpaceSave save, SpaceProgram p, string tech, SpaceTuning tuning)
        {
            double goal = SpaceTech.Goal(tech);
            if (goal <= 0 || p.population < SpaceTech.RequiredPopulation(p, tech)) return 0;
            double rate = ResearchRate(p, save, tuning);
            double speed = tuning == null ? 1.0 : tuning.ResearchMultiplier;
            if (rate <= 0 || speed <= 0) return 0;
            double years = SpaceTech.AdoptionYears(tech);
            if (!SpaceTech.Prepared(p, tech)) years *= 1.4;
            int target = SpaceTech.TargetPopulation(p, tech);
            double staffing = Math.Min(1.0, (double)p.population / target);
            return goal / (goal / rate + years * SecondsPerYear / speed) * (0.6 + 0.4 * staffing);
        }

        public static void AdvanceTech(SpaceSave save, SpaceProgram p, double dt, double now,
            SpaceTuning tuning, List<SpaceEvent> events)
        {
            if (save == null || p == null || !p.active || dt <= 0) return;
            tuning = tuning ?? new SpaceTuning();
            if (p.techs == null) p.techs = new List<string>();
            string next = SpaceTech.Next(p);
            if (string.IsNullOrEmpty(next))
            {
                p.researchTech = null;
                p.techProgress = 0;
                return;
            }
            if (p.researchTech != next)
            {
                p.researchTech = next;
                p.techProgress = 0;
            }
            double rate = TechnologyRate(save, p, next, tuning);
            if (rate <= 0) return;
            p.techProgress += dt * rate;
            double goal = SpaceTech.Goal(next);
            if (goal > 0 && p.techProgress >= goal)
            {
                if ((next == SpaceTech.RenaissanceMilestone && !SpaceTech.CityComplete(p)) ||
                    SpaceTech.NeedsIndustrialProof(p, next))
                {
                    p.techProgress = goal;
                    return;
                }
                int before = SpaceTech.Stage(p);
                p.techs.Add(next);
                p.techProgress = 0;
                if (next != SpaceTech.MedievalMilestone && next != SpaceTech.RenaissanceMilestone)
                {
                    SpaceEvent tech = MakeEvent(now, "TechUp", p, null, null);
                    tech.detail = next;
                    AddEvent(events, tuning.EventLogLimit, tech);
                }
                int after = SpaceTech.Stage(p);
                if (after > before)
                {
                    SpaceEvent stage = MakeEvent(now, "StageUp", p, null, null);
                    stage.detail = after.ToString();
                    AddEvent(events, tuning.EventLogLimit, stage);
                }
                p.researchTech = null;
            }
            p.lastScienceClock = now;
        }

        public static double CollectorBaseYield(PlanetData target)
        {
            if (target == null) return 0;
            if (target.type == PlanetType.GasGiant) return 10;
            if (target.type == PlanetType.IceGiant) return 6;
            return 0;
        }

        public static double CollectorYieldMultiplier(int propulsionLevel)
        {
            switch (propulsionLevel)
            {
                case 1: return 1.10;
                case 2: return 1.25;
                case 3: return 1.50;
                default: return 1.0;
            }
        }

        public static void AdvanceGas(SpaceSave save, SpaceProgram p, IList<PlanetData> planets,
            double dt, double now, SpaceTuning tuning)
        {
            if (save == null || p == null || !p.active || dt <= 0 || planets == null) return;
            tuning = tuning ?? new SpaceTuning();
            double produced = 0;
            for (int i = 0; i < save.craft.Count; i++)
            {
                Spacecraft c = save.craft[i];
                if (c == null || c.ownerKey != p.key || c.kind != SpacecraftKind.Collector ||
                    c.phase != SpacecraftPhase.Collecting) continue;
                PlanetData target = FindPlanet(planets, c.targetPlanetId);
                double baseYield = CollectorBaseYield(target);
                if (baseYield <= 0) continue;
                double work = c.serviceUntil > 0 ? Math.Min(dt, Math.Max(0, c.serviceUntil - (now - dt))) : dt;
                produced += baseYield * CollectorYieldMultiplier(c.propulsionLevel) *
                            tuning.GasMultiplier * (work / SecondsPerYear);
            }
            if (produced <= 0) return;
            double before = p.gasStockpile;
            p.gasStockpile = Math.Min(GasCap, p.gasStockpile + produced);
            p.gasProducedTotal += p.gasStockpile - before;
        }

        public static PlanetData FindPlanet(IList<PlanetData> planets, string id)
        {
            if (planets == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < planets.Count; i++)
            {
                PlanetData p = planets[i];
                if (p != null && p.id == id) return p;
            }
            return null;
        }

        public static bool IsGasOrIce(PlanetData p)
        {
            return p != null && (p.type == PlanetType.GasGiant || p.type == PlanetType.IceGiant);
        }

        public static bool IsLandable(PlanetData p)
        {
            return p != null && (p.type == PlanetType.Rocky || p.type == PlanetType.Ocean ||
                                 p.type == PlanetType.Desert);
        }

        public static bool LunarRoute(PlanetData home, PlanetData target)
        {
            return home != null && target != null && ((home.id == "earth" && target.id == "moon") ||
                (home.id == "moon" && target.id == "earth"));
        }

        public static double Distance(PlanetData home, PlanetData target)
        {
            if (LunarRoute(home, target)) return 0.5;
            int aSystem=StarAtlas.SystemOf(home.id),bSystem=StarAtlas.SystemOf(target.id);
            if(aSystem!=bSystem)return 90+StarAtlas.Separation(aSystem,bSystem)*12;
            // A lunar orbit is Earth-relative. Use Earth's solar radius for interplanetary routing.
            double a = home.id == "moon" ? 19 : home.orbitRadius;
            double b = target.id == "moon" ? 19 : target.orbitRadius;
            return Math.Abs(a - b);
        }

        public static bool CanReach(SpaceProgram p, PlanetData home, PlanetData target)
        {
            return p != null && CanReachAtLevel(p.propulsionLevel, home, target);
        }

        public static bool CanReachAtLevel(int propulsionLevel, PlanetData home, PlanetData target)
        {
            if (home == null || target == null) return false;
            if(StarAtlas.Crossing(home.id,target.id))return propulsionLevel>=3;
            if (propulsionLevel >= 1) return true;
            return Distance(home, target) <= 15.0f;
        }

        public static PlanetData PickProbeTarget(SpaceSave save, SpaceProgram p,
            IList<PlanetData> planets, PlanetData home)
        {
            if (p == null || planets == null || home == null) return null;
            PlanetData best = null;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < planets.Count; i++)
            {
                PlanetData target = planets[i];
                if (target == null || target.id == home.id) continue;
                if (p.probed != null && p.probed.Contains(target.id)) continue;
                if (!CanReach(p, home, target)) continue;
                double distance = Distance(home, target);
                if (distance < bestDistance - 0.0001)
                {
                    bestDistance = distance;
                    best = target;
                }
            }
            return best;
        }

        public static PlanetData PickCollectorTarget(SpaceSave save, SpaceProgram p,
            IList<PlanetData> planets, PlanetData home)
        {
            if (p == null || planets == null || home == null) return null;
            if (p.propulsionLevel < 1) return null;
            if (CountCollectors(save, p.key) >= MaxCollectors) return null;
            PlanetData best = null;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < planets.Count; i++)
            {
                PlanetData target = planets[i];
                if (target == null || !IsGasOrIce(target) || !CanReach(p,home,target)) continue;
                if (p.probed == null || !p.probed.Contains(target.id)) continue;
                if (CountCollectors(save, p.key, target.id) > 0) continue;
                double distance = Distance(home, target);
                if (distance < bestDistance - 0.0001)
                {
                    bestDistance = distance;
                    best = target;
                }
            }
            return best;
        }

        public static bool HasColony(SpaceSave save,string owner,string target)
        {
            foreach(var p in save.programs)
                if(p!=null && p.active && p.motherProgram==owner && p.planetId==target)return true;
            foreach(var c in save.craft)
                if(c!=null && c.ownerKey==owner && c.targetPlanetId==target && c.kind==SpacecraftKind.Colony &&
                    c.phase!=SpacecraftPhase.Derelict && c.phase!=SpacecraftPhase.Returned)return true;
            return false;
        }

        public static PlanetData ColonyTarget(SpaceSave save,SpaceProgram p,IList<PlanetData> planets,PlanetData home)
        {
            if(p==null || home==null || p.landed==null || p.population<30 || p.tier<3 || !p.stationBuilt ||
               SpaceTech.Stage(p)<4 || HasActiveCrewed(save,p.key))return null;
            PlanetData best=null;
            foreach(var target in planets){
                if(!IsLandable(target) || target.id==home.id || !CanReach(p,home,target) || !p.landed.Contains(target.id) ||
                   (p.tier<4 && !LunarRoute(home,target)) || HasColony(save,p.key,target.id))continue;
                if(best==null || Distance(home,target)<Distance(home,best))best=target;
            }
            return best;
        }

        public static PlanetData PickCrewedTarget(SpaceSave save, SpaceProgram p,
            IList<PlanetData> planets, PlanetData home)
        {
            if (p == null || planets == null || home == null) return null;
            PlanetData best = null;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < planets.Count; i++)
            {
                PlanetData target = planets[i];
                if (target == null || target.id == home.id || !IsLandable(target) || !CanReach(p,home,target)) continue;
                if (p.probed == null || !p.probed.Contains(target.id)) continue;
                if (p.landed != null && p.landed.Contains(target.id)) continue;
                double distance = Distance(home, target);
                if (distance < bestDistance - 0.0001)
                {
                    bestDistance = distance;
                    best = target;
                }
            }
            return best;
        }

        public static double TimeFactor(int propulsionLevel, bool crewed)
        {
            switch (propulsionLevel)
            {
                case 1: return crewed ? 1.0 : 0.70;
                case 2: return 0.65;
                case 3: return 0.45;
                default: return 1.0;
            }
        }

        public static double FailureMultiplier(int propulsionLevel)
        {
            switch (propulsionLevel)
            {
                case 1: return 0.85;
                case 2: return 0.70;
                case 3: return 0.50;
                default: return 1.0;
            }
        }

        public static double FailureRate(string mission, int propulsionLevel)
        {
            double baseRate;
            switch (mission)
            {
                case SpaceMission.Sounding: baseRate = 0.20; break;
                case SpaceMission.Satellite: baseRate = 0.12; break;
                case SpaceMission.Station: baseRate = 0.08; break;
                case SpaceMission.Probe: baseRate = 0.08; break;
                case SpaceMission.Collector: baseRate = 0.08; break;
                case SpaceMission.Crewed: baseRate = 0.05; break;
                default: baseRate = 0.10; break;
            }
            return Math.Min(0.95, baseRate * FailureMultiplier(propulsionLevel));
        }

        public static double TransferYears(PlanetData home, PlanetData target, int propulsionLevel, bool crewed)
        {
            if (home == null || target == null) return 0;
            double baseYears = LunarRoute(home, target) ? 0.12 : 0.25 + 0.04 * Distance(home, target);
            if (crewed) baseYears *= 1.5;
            return baseYears * TimeFactor(propulsionLevel, crewed);
        }

        public static bool WillFail(long seed, string key, int attempt, string mission,
            int propulsionLevel, double configFailureMultiplier)
        {
            double rate = FailureRate(mission, propulsionLevel) * configFailureMultiplier;
            if (rate <= 0) return false;
            if (rate >= 1) return true;
            return Random01(seed, key, attempt, mission, propulsionLevel) < rate;
        }

        public static double Random01(long seed, string key, int attempt, string mission, int propulsionLevel)
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                h ^= (ulong)seed;
                h *= 1099511628211UL;
                if (key != null)
                    for (int i = 0; i < key.Length; i++) { h ^= key[i]; h *= 1099511628211UL; }
                h ^= (ulong)attempt; h *= 1099511628211UL;
                if (mission != null)
                    for (int i = 0; i < mission.Length; i++) { h ^= mission[i]; h *= 1099511628211UL; }
                h ^= (ulong)propulsionLevel; h *= 1099511628211UL;
                // splitmix64 finalizer
                h ^= h >> 30; h *= 0xbf58476d1ce4e5b9UL;
                h ^= h >> 27; h *= 0x94d049bb133111ebUL;
                h ^= h >> 31;
                return (h >> 11) * (1.0 / 9007199254740992.0);
            }
        }

        public static SpaceEvent MakeEvent(double clock, string type, SpaceProgram p,
            Spacecraft craft, string targetPlanetId)
        {
            SpaceEvent e = new SpaceEvent();
            e.clock = clock;
            e.type = type;
            if (p != null)
            {
                e.planetId = p.planetId;
                e.ownerKey = p.key;
                e.ownerName = p.name;
                e.ownerColorHex = p.colorHex;
            }
            if (craft != null)
            {
                e.craftId = craft.id;
                e.mission = craft.mission;
            }
            if (!string.IsNullOrEmpty(targetPlanetId)) e.targetPlanetId = targetPlanetId;
            return e;
        }

        public static void AddEvent(List<SpaceEvent> events, int limit, SpaceEvent e)
        {
            if (events == null || e == null) return;
            events.Add(e);
            if (limit > 0 && events.Count > limit)
            {
                events.RemoveRange(0, events.Count - limit);
            }
        }
    }
}
