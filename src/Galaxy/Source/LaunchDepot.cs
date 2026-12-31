using System;

namespace Galaxy
{
    // National launch inventory. Fuel here is propellant, separate from power plant fuel.
    public sealed class LaunchDepot
    {
        public const int MaxRockets = 3, MaxFuel = 36;
        public const double Cycle = 15;
        public int rockets, propellant, assembly;
        public double seconds;
        public bool shortMetal, shortWood;
        [Newtonsoft.Json.JsonIgnore] public int waitingFuel;

        internal LaunchDepot Copy(){return (LaunchDepot)MemberwiseClone();}

        public void Normalize()
        {
            rockets = Math.Max(0, Math.Min(MaxRockets, rockets));
            propellant = Math.Max(0, Math.Min(MaxFuel, propellant));
            assembly = Math.Max(0, Math.Min(2, assembly));
            if (!(seconds >= 0 && seconds < Cycle)) seconds = 0;
        }

        public void Advance(IndustryState industry, double dt, Func<string, int, int> take)
        {
            if (!(dt > 0)) return;
            seconds += Math.Min(dt, 3600);
            int cycles = (int)(seconds / Cycle);
            seconds -= cycles * Cycle;
            for (int i = 0; i < cycles; i++)
            {
                shortWood = shortMetal = false;
                if (propellant < MaxFuel)
                {
                    if (take("wood", 1) == 1) propellant = Math.Min(MaxFuel, propellant + 4);
                    else shortWood = true;
                }
                if (rockets < MaxRockets)
                {
                    // The base can fabricate missing components more slowly from raw metal.
                    if (industry.steel >= 2 && industry.parts >= 1 && assembly == 0)
                    {
                        industry.steel -= 2;
                        industry.parts--;
                        assembly = 3;
                    }
                    else if (industry.steel > 0) { industry.steel--; assembly++; }
                    else if (industry.parts > 0) { industry.parts--; assembly++; }
                    else if (take("common_metals", 1) == 1) assembly++;
                    else shortMetal = true;
                    if (assembly >= 3) { rockets++; assembly = 0; }
                }
                if ((rockets == MaxRockets || shortMetal) && (propellant == MaxFuel || shortWood)) break;
            }
        }

        public static int Cost(string mission, PlanetData home, PlanetData target)
        {
            switch (mission)
            {
                case SpaceMission.Sounding: return 1;
                case SpaceMission.Satellite: return 2;
                case SpacecraftKind.Fighter: return 3;
                case SpaceMission.Station: return 4;
            }
            int transit = SpaceRules.LunarRoute(home, target) ? 1 :
                Math.Min(8, 2 + (int)(SpaceRules.Distance(home, target) / 10));
            if(mission==SpacecraftKind.Colony)return 5+transit; // one-way flight plus the landing cargo
            // Reserve return propellant before detaching any crew.
            return mission == SpaceMission.Crewed ? 4 + 2 * transit : 2 + transit;
        }

        public bool Spend(int cost)
        {
            if (rockets < 1 || cost <= 0 || propellant < cost) return false;
            rockets--;
            propellant -= cost;
            return true;
        }

        public void Refund(int cost)
        {
            rockets++;
            propellant += cost;
        }
    }

    public static class CraftLife
    {
        public static double Lifetime(string kind)
        {
            switch (kind)
            {
                case SpacecraftKind.Fighter:
                case SpacecraftKind.Cannon: case SpacecraftKind.Missile:
                case SpacecraftKind.Satellite: return 12 * SpaceRules.SecondsPerYear;
                case SpacecraftKind.Station: return 30 * SpaceRules.SecondsPerYear;
                case SpacecraftKind.Collector: return 16 * SpaceRules.SecondsPerYear;
                case SpacecraftKind.Probe: return 8 * SpaceRules.SecondsPerYear;
                default: return 0;
            }
        }

        // Newly imported craft start a full service interval on their first survey.
        public static string Update(Spacecraft c, SpaceProgram p, double now)
        {
            if (c.crewed || (c.crew != null && c.crew.Count > 0) ||
                (c.phase != SpacecraftPhase.InOrbit && c.phase != SpacecraftPhase.Collecting)) return null;
            double life = Lifetime(c.kind);
            if (life == 0) return null;
            if (!(c.serviceUntil > 0) || double.IsInfinity(c.serviceUntil))
            {
                c.serviceUntil = now + life;
                return "Commissioned";
            }
            if (now < c.serviceUntil) return null;
            if (!c.serviced && p.baseStatus == SpaceBaseStatus.Operational &&
                p.industry.parts >= 2 && now < c.serviceUntil + life / 2)
            {
                p.industry.parts -= 2;
                c.serviced = true;
                c.serviceUntil += life / 2;
                return "Serviced";
            }
            return "Retired";
        }
    }
}
