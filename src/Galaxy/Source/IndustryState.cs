using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Galaxy
{
    // Stock belongs to a planet/kingdom. Jobs and grid capacity are rebuilt from the map.
    public sealed class IndustryState
    {
        public int steel, parts, fuel;
        public bool madeParts;
        [JsonIgnore] public string buildHint;
        [JsonIgnore] public bool shortOre;
        [JsonIgnore] public int capacity, labLoad;
        public double seconds;
        [JsonIgnore] public int plants, mills, factories, power, demand;
        [JsonIgnore] public readonly List<long> operators = new List<long>();
        [JsonIgnore] public readonly List<long> metallurgists = new List<long>();
        [JsonIgnore] public readonly List<long> engineers = new List<long>();
        public const int Limit = 240;
        public const int Interval = 12;

        public void Normalize()
        {
            if (parts > 0) madeParts = true;
            fuel = Math.Max(0, Math.Min(5, fuel));
            steel = Math.Max(0, Math.Min(Limit, steel));
            parts = Math.Max(0, Math.Min(Limit, parts));
            if (!(seconds >= 0 && seconds < Interval)) seconds = 0;
        }

        public void ResetGrid()
        {
            capacity = labLoad = plants = mills = factories = power = demand = 0;
            operators.Clear();
            metallurgists.Clear();
            engineers.Clear();
        }

        public void Connect(int stage, int labs)
        {
            capacity = operators.Count * (stage >= 5 ? 8 : stage >= 3 ? 6 : 4);
            power = fuel > 0 ? capacity : 0;
            labLoad = Math.Min(4, labs);
            demand = metallurgists.Count * 2 + engineers.Count * 3 + labLoad;
        }

        public double ResearchBonus()
        {
            int spare = power - metallurgists.Count * 2 - engineers.Count * 3;
            return Math.Min(Math.Max(0, spare), labLoad) * 0.05;
        }

        public static int Surplus(string resource, int stock)
        {
            return Math.Max(0, stock - (resource == "wood" ? 8 : resource == "stone" ? 6 : 2));
        }

        // Machine works use existing steel first. Smelters get the remaining power.
        public void Advance(double dt, Func<string,int,int> withdraw)
        {
            if (!(dt > 0) || capacity <= 0 || demand == 0) return;
            seconds += Math.Min(3600, dt);
            int cycles = (int)(seconds / Interval);
            seconds -= cycles * Interval;
            for (int i = 0; i < cycles; i++)
            {
                if (labLoad == 0 && (metallurgists.Count == 0 || steel >= Limit - 1) &&
                    (engineers.Count == 0 || parts == Limit || steel == 0)) break;
                if (fuel == 0 && withdraw("wood", 1) == 1) fuel = 5;
                power = fuel > 0 ? capacity : 0;
                if (power == 0) break;
                fuel--;
                int available = power;
                int lines = Math.Min(engineers.Count, Math.Min(Limit - parts, steel));
                int made = Math.Min(lines, available / 3);
                parts += made;
                if (made > 0) madeParts = true;
                steel -= made;
                available -= made * 3;
                int heats = Math.Min(metallurgists.Count, Math.Min((Limit - steel) / 2, available / 2));
                if (heats > 0)
                {
                    int metal = withdraw("common_metals", heats);
                    // One low-grade batch per shift on maps without metal deposits.
                    if (metal < heats && withdraw("ore_stone", 1) == 1) metal++;
                    shortOre = metal == 0;
                    steel += 2 * metal;
                }
                else shortOre = false;
                if (fuel == 0) power = 0;
            }
        }
    }
}
