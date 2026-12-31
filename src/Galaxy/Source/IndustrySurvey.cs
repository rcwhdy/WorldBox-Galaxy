using System;
using System.Collections.Generic;

namespace Galaxy
{
    // Temporary shift assignments are separate from the game's citizen jobs.
    internal sealed class IndustrySurvey
    {
        private readonly Dictionary<City, int> sites = new Dictionary<City, int>();

        public void Record(Building b)
        {
            int bit;
            switch (b.asset.id)
            {
                case SpaceTechBuildings.PowerId: bit = 1; break;
                case SpaceTechBuildings.MillId: bit = 2; break;
                case SpaceTechBuildings.FactoryId: bit = 4; break;
                default: return;
            }
            if (b.isUnderConstruction() || b.current_tile == null || b.current_tile.zone == null) return;
            City city = b.city;
            if (city == null || city.kingdom != b.kingdom) return;
            int mask;
            sites.TryGetValue(city, out mask);
            sites[city] = mask | bit;
        }

        public void Assign(SpaceProgram p, Kingdom kingdom)
        {
            IndustryState grid = p.industry;
            grid.ResetGrid();
            int stage = SpaceTech.Stage(p);
            if (stage < 2) return;
            for (int i = 0; i < kingdom.cities.Count; i++)
            {
                City city = kingdom.cities[i];
                int mask;
                if (city == null || !sites.TryGetValue(city, out mask)) continue;
                if ((mask & 1) != 0) grid.plants++;
                if ((mask & 2) != 0) grid.mills++;
                if ((mask & 4) != 0) grid.factories++;
                if (city.units == null) continue;
                for (int j = 0; j < city.units.Count && mask != 0; j++)
                {
                    Actor a = city.units[j];
                    if (a == null || !a.isAlive() || !a.hasCity() || a.city != city || !a.isAdult() ||
                        a.isBaby() || a.isWarrior() || a.isKing() || a.isCityLeader()) continue;
                    if ((mask & 1) != 0) { grid.operators.Add(a.id); mask &= ~1; }
                    else if ((mask & 2) != 0) { grid.metallurgists.Add(a.id); mask &= ~2; }
                    else { grid.engineers.Add(a.id); mask &= ~4; }
                }
            }
            grid.Connect(stage, p.labs);
        }

        public static void Produce(SpaceProgram p, double dt)
        {
            int stage = SpaceTech.Stage(p);
            bool industry = stage >= 2 && p.industry.capacity > 0 && p.industry.demand > 0;
            bool assembly = stage >= 3 && p.baseStatus == SpaceBaseStatus.Operational;
            if (industry && p.industry.seconds + dt < IndustryState.Interval)
            {
                p.industry.seconds += dt;
                industry = false;
            }
            if (assembly && p.depot.seconds + dt < LaunchDepot.Cycle)
            {
                p.depot.seconds += dt;
                assembly = false;
            }
            if (!industry && !assembly) return;
            Kingdom k = MapBox.instance.kingdoms.get(p.kingdomId);
            if (k == null || !k.isAlive() || k.cities == null) return;
            Func<string, int, int> take = (resource, requested) =>
            {
                int unitCost = resource == "ore_stone" ? 3 : 1;
                if (unitCost == 3) resource = "stone";
                int taken = 0;
                for (int i = 0; i < k.cities.Count && taken < requested; i++)
                {
                    City city = k.cities[i];
                    if (city == null || city.kingdom != k) continue;
                    int count = Math.Min(requested - taken, IndustryState.Surplus(resource, city.getResourcesAmount(resource)) / unitCost);
                    if (count <= 0) continue;
                    city.takeResource(resource, count * unitCost);
                    taken += count;
                }
                return taken;
            };
            if (industry) p.industry.Advance(dt, take);
            if (assembly) p.depot.Advance(p.industry, dt, take);
        }
    }
}
