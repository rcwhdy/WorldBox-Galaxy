using System;
using System.Collections.Generic;

namespace Galaxy
{
    /// <summary>
    /// Pure civilization technology chain: astronomy and heliocentrism lead
    /// through rocketry and space engineering to orbital engineering, nuclear
    /// fission and finally controlled fusion. The runtime supplies progress
    /// from population and research buildings.
    /// </summary>
    public static class SpaceTech
    {
        public const string Astronomy = "astronomy";
        public const string Heliocentrism = "heliocentrism";
        public const string Rocketry = "rocketry";
        public const string SpaceEngineering = "space_engineering";
        public const string OrbitalEngineering = "orbital_engineering";
        public const string NuclearFission = "nuclear_fission";
        public const string ControlledFusion = "controlled_fusion";

        // Retain previous era IDs so older saves and propulsion gates stay valid.
        public const int Ancient = -1, Medieval = 0, Renaissance = 1, MaxStage = 5;
        public const string MedievalMilestone = "era_medieval";
        public const string RenaissanceMilestone = "era_renaissance";

        public static bool CityComplete(SpaceProgram p)
        {
            return p != null && p.medievalTotal > 0 && p.medievalComplete == p.medievalTotal;
        }

        public static int NextBuildingStage(int current, int unlocked)
        {
            return current < unlocked && unlocked >= Renaissance ? current + 1 : current;
        }

        public static readonly string[] Chain =
        {
            Astronomy, Heliocentrism, Rocketry, SpaceEngineering,
            OrbitalEngineering, NuclearFission, ControlledFusion
        };

        public static string Name(string id, bool english)
        {
            if (english)
            {
                switch (id)
                {
                    case MedievalMilestone: return "Medieval period";
                    case RenaissanceMilestone: return "Renaissance";
                    case Astronomy: return "Astronomy";
                    case Heliocentrism: return "Heliocentrism";
                    case Rocketry: return "Rocketry";
                    case SpaceEngineering: return "Space Engineering";
                    case OrbitalEngineering: return "Orbital Engineering";
                    case NuclearFission: return "Nuclear Fission";
                    case ControlledFusion: return "Controlled Fusion";
                    default: return id ?? "?";
                }
            }
            switch (id)
            {
                case MedievalMilestone: return "中世纪";
                case RenaissanceMilestone: return "文艺复兴";
                case Astronomy: return "天文学";
                case Heliocentrism: return "日心说";
                case Rocketry: return "火箭理论";
                case SpaceEngineering: return "航天工程";
                case OrbitalEngineering: return "轨道工程";
                case NuclearFission: return "核裂变";
                case ControlledFusion: return "可控核聚变";
                default: return id ?? "?";
            }
        }

        public static double Goal(string id)
        {
            switch (id)
            {
                case MedievalMilestone: return 25;
                case RenaissanceMilestone: return 40;
                case Astronomy: return 15;
                case Heliocentrism: return 30;
                case Rocketry: return 55;
                case SpaceEngineering: return 90;
                case OrbitalEngineering: return 140;
                case NuclearFission: return 200;
                case ControlledFusion: return 300;
                default: return 0;
            }
        }

        // Population and infrastructure are alternatives. One-city kingdoms can
        // substitute research facilities for population, even before spaceflight.
        public static int TargetPopulation(SpaceProgram p, string tech)
        {
            int target;
            switch (tech)
            {
                case MedievalMilestone: target = 15; break;
                case RenaissanceMilestone: target = 30; break;
                case Astronomy: target = 15; break;
                case Heliocentrism: target = 20; break;
                case Rocketry: target = 30; break;
                case SpaceEngineering: target = 40; break;
                case OrbitalEngineering: target = 50; break;
                case NuclearFission: target = 60; break;
                case ControlledFusion: target = 80; break;
                default: return 0;
            }
            return Math.Max(15, target - 10 * Math.Min(7, Math.Max(0, p.labs)));
        }

        public static int RequiredPopulation(SpaceProgram p, string tech)
        {
            return Math.Min(30, TargetPopulation(p, tech));
        }

        public static double AdoptionYears(string tech)
        {
            switch (tech)
            {
                case MedievalMilestone: return 5;
                case RenaissanceMilestone: return 6;
                case Astronomy: return 3;
                case Heliocentrism: return 2;
                case Rocketry: return 4;
                case SpaceEngineering: return 6;
                case OrbitalEngineering: return 8;
                case NuclearFission: return 5;
                case ControlledFusion: return 9;
                default: return 0;
            }
        }

        public static bool NeedsIndustrialProof(SpaceProgram p, string tech)
        {
            return tech == OrbitalEngineering && !p.industry.madeParts && p.industry.parts == 0 &&
                !(p.soundingDone && p.industry.plants > 0 && p.industry.mills > 0);
        }

        public static bool Prepared(SpaceProgram p, string tech)
        {
            switch (tech)
            {
                case Heliocentrism: return p.labs > 0 || p.population >= 60;
                case Rocketry: return p.labs > 0 || p.population >= 100;
                case SpaceEngineering: return p.industry.power > 0 || p.industry.steel > 0 || p.industry.parts > 0;
                case OrbitalEngineering: return p.soundingDone || p.industry.madeParts || p.industry.parts > 0;
                case NuclearFission: return p.labs >= 3 || p.stationBuilt;
                case ControlledFusion: return p.labs >= 5 || (p.stationBuilt && p.probeCompleted);
                default: return true;
            }
        }

        public static string StageName(int stage, bool english)
        {
            if (english)
            {
                switch (stage)
                {
                    case Ancient: return "Classical Antiquity";
                    case 1: return "Renaissance";
                    case 2: return "Industrial Age";
                    case 3: return "Modern Age";
                    case 4: return "Orbital Age";
                    case 5: return "Fusion Age";
                    default: return "Medieval";
                }
            }
            switch (stage)
            {
                case Ancient: return "古代";
                case 1: return "文艺复兴";
                case 2: return "工业时代";
                case 3: return "现代";
                case 4: return "轨道时代";
                case 5: return "核聚变时代";
                default: return "中世纪";
            }
        }

        public static bool Has(SpaceProgram p, string id)
        {
            if (p == null || string.IsNullOrEmpty(id)) return false;
            if (p.techs == null) return false;
            for (int i = 0; i < p.techs.Count; i++)
                if (p.techs[i] == id) return true;
            return false;
        }

        public static string Next(SpaceProgram p)
        {
            if (p == null) return null;
            if (p.techs == null) p.techs = new List<string>();
            int stage = Stage(p);
            if (stage == Ancient) return MedievalMilestone;
            if (stage == Medieval) return RenaissanceMilestone;
            for (int i = 0; i < Chain.Length; i++)
                if (!p.techs.Contains(Chain[i])) return Chain[i];
            return null;
        }

        public static int Stage(SpaceProgram p)
        {
            if (p == null) return 0;
            if (Has(p, ControlledFusion)) return 5;
            if (Has(p, OrbitalEngineering)) return 4;
            if (Has(p, SpaceEngineering)) return 3;
            if (Has(p, Rocketry)) return 2;
            if (Has(p, Astronomy) || Has(p, RenaissanceMilestone)) return Renaissance;
            return Has(p, MedievalMilestone) ? Medieval : Ancient;
        }

        public static void SetStage(SpaceProgram p, int stage)
        {
            if (p == null) return;
            stage = Math.Max(Ancient, Math.Min(MaxStage, stage));
            if (p.techs == null) p.techs = new List<string>();
            p.techs.Clear();
            int index = -1;
            if (stage >= Medieval) p.techs.Add(MedievalMilestone);
            if (stage >= Renaissance) p.techs.Add(RenaissanceMilestone);
            if (stage >= 2) index = 2; // rocketry
            if (stage >= 3) index = 3; // space engineering
            if (stage >= 4) index = 4; // orbital engineering
            if (stage >= 5) index = 6; // through controlled fusion
            for (int i = 0; i <= index; i++) p.techs.Add(Chain[i]);
            p.researchTech = null;
            p.techProgress = 0;
        }

        public static int StageForTier(int tier)
        {
            switch (tier)
            {
                case 1:
                case 2: return 3;
                case 3: return 4;
                case 4: return 5;
                default: return 0;
            }
        }

        public static int MinTierForStage(int stage)
        {
            switch (stage)
            {
                case 3: return 1;
                case 4: return 3;
                case 5: return 4;
                default: return 0;
            }
        }

        /// <summary>Adds missing technologies for old saves that predate this system.</summary>
        public static void Migrate(SpaceProgram p)
        {
            if (p == null) return;
            if (p.techs == null) p.techs = new List<string>();
            if (p.techs.Count > 0) return;
            if (p.researchTech == Astronomy && p.tier == 0 && p.propulsionLevel == 0)
            {
                // A 2.3.1 world researching its first technology was already medieval.
                SetStage(p, Medieval);
                return;
            }
            int stage = 0;
            if (p.tier > 0) stage = Math.Max(stage, StageForTier(p.tier));
            if (p.propulsionLevel >= 2) stage = Math.Max(stage, 4);
            if (p.propulsionLevel >= 3) stage = Math.Max(stage, 5);
            if (stage > 0) SetStage(p, stage);
        }
    }
}
