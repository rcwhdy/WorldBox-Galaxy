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
            var take=Withdraw(p);
            if(take==null)return;
            if (industry) p.industry.Advance(dt, take);
            if (assembly) p.depot.Advance(p.industry, dt, take);
        }

        // The unloaded map is immutable. Reserve only the surplus above each
        // city's safety stock and charge the consumed part on activation.
        internal static void Freeze(SpaceProgram p)
        {
            var k=MapBox.instance.kingdoms.get(p.kingdomId);
            if(k==null || !k.isAlive() || k.cities==null)return;
            FrontierPorts.Survey(p,k);
            var r=new RemoteIndustry();
            foreach(City city in k.cities){
                if(city==null || city.kingdom!=k)continue;
                r.wood+=IndustryState.Surplus("wood",city.getResourcesAmount("wood"));
                r.metal+=IndustryState.Surplus("common_metals",city.getResourcesAmount("common_metals"));
                r.ore+=IndustryState.Surplus("stone",city.getResourcesAmount("stone"))/3;
            }
            var f=p.frontier;
            r.receivedFood=f.storedFood;r.receivedWood=f.storedWood;
            r.wood+=f.storedWood; f.wood=r.wood;f.food+=f.storedFood;
            f.exportFood=Math.Max(0,f.food-f.foodReserve);
            f.storedFood=f.storedWood=0;
            r.Capture(p.industry);
            r.assembly=p.baseStatus==SpaceBaseStatus.Operational;
            p.remote=r;
        }

        internal static void Settle(SpaceProgram p)
        {
            var r=p.remote;
            var take=Withdraw(p);
            if(take==null)return;
            // Goods consumed while unloaded cancel receipts before touching native stores.
            var foodOffset=Math.Min(r.receivedFood,r.usedFood);
            var woodOffset=Math.Min(r.receivedWood,r.usedWood);
            p.frontier.storedFood+=r.receivedFood-foodOffset;
            p.frontier.storedWood+=r.receivedWood-woodOffset;
            r.usedFood-=foodOffset;r.usedWood-=woodOffset;
            r.receivedFood=r.receivedWood=0;
            int edible=FrontierPorts.TakeFood(FrontierPorts.Local(p),r.usedFood,false);
            if(edible!=r.usedFood)GalaxyLog.Warn("Remote provisions mismatch for "+p.key);
            int wood=take("wood",r.usedWood);
            int metal=take("common_metals",r.usedMetal);
            int ore=take("ore_stone",r.usedOre);
            if(wood!=r.usedWood || metal!=r.usedMetal || ore!=r.usedOre)
                GalaxyLog.Warn("Remote stock mismatch for "+p.key);
            p.remote=null;
        }

        static Func<string,int,int> Withdraw(SpaceProgram p)
        {
            Kingdom k = MapBox.instance.kingdoms.get(p.kingdomId);
            if (k == null || !k.isAlive() || k.cities == null) return null;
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
            return take;
        }
    }
}
