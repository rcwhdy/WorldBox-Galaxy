using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Galaxy
{
    /// <summary>
    /// V2-01 space layer data. This file intentionally has no UnityEngine or
    /// WorldBox references so it can be exercised by the isolated tests.
    /// </summary>
    [Serializable]
    public sealed class SpaceSave
    {
        public int schemaVersion = 1;
        public string galaxyId;
        public long seed;
        public string savedAt;
        public int nextObjectId = 1;
        public List<SpaceProgram> programs = new List<SpaceProgram>();
        public List<Spacecraft> craft = new List<Spacecraft>();
        public List<OrbitalWreck> wrecks = new List<OrbitalWreck>();
        public List<LandingBeacon> beacons = new List<LandingBeacon>();
        public List<SpaceEvent> events = new List<SpaceEvent>();
        public List<Shipment> freight=new List<Shipment>();
        public List<StarContact> contacts=new List<StarContact>();
        public List<NavalGroup> groups=new List<NavalGroup>();
        public List<LandingOrder> landings=new List<LandingOrder>();
        public double frontierClock=-1;
        public double nextFrontierSurvey;
    }

    [Serializable]
    public sealed class OrbitalWreck
    {
        public string planet,kind;
        public int seed;
        public double age,longitude,latitude,startLon,startLat,altitude;
        public bool impacted;
        public const double Duration=5;
        [JsonIgnore] public int Radius { get { return kind==SpacecraftKind.Battleship?16:kind==SpacecraftKind.Station || kind==SpacecraftKind.Cruiser?12:kind==SpacecraftKind.Fighter?6:9; } }
        [JsonIgnore] public int FragmentCount { get { return Radius/3+1; } }
        // A signed fan across the flight path with staggered separation.
        public static float Spread(int i,float u)
        {
            float t=Math.Max(0,Math.Min(1,(u-.045f*i-.035f)*2.2f));
            return (i%2==0?1:-1)*(.55f+.34f*(i/2))*t*(2-t);
        }
        public static float Lag(int i,float u)
        {
            return (.035f+.019f*i)*Math.Abs(Spread(i,u));
        }
        public float Damage(float distance)
        {
            float f=Math.Max(0,1-distance/Radius);
            return Radius*19f*f*f;
        }
        public bool Advance(double dt)
        {
            if(dt<=0) return false;
            age+=dt;
            if(impacted || age<Duration) return false;
            impacted=true;
            return true;
        }
    }

    [Serializable]
    public sealed class SpaceProgram
    {
        public string key;                 // planetId:kingdomId
        public string planetId;
        public long kingdomId;
        public string name;
        public string colorHex;
        public int tier;                   // 0..4
        public double research;
        public List<string> techs = new List<string>();
        public string researchTech;
        public double techProgress;
        [JsonIgnore] public int medievalTotal, medievalComplete, upgradedBuildings, civicBuildings;
        [JsonIgnore] public string missingBuilding;
        [JsonIgnore] public double nextRenovation;
        [JsonIgnore] public int renovationCursor;
        public string motherProgram, foundingShip;
        public int founders, supplyFood, supplyWood;
        [JsonIgnore] public double nextSupply;
        public double fireDelay;
        public double nextEquipment;
        [JsonIgnore] public double nextVehicleBuild;
        [JsonIgnore] public int vehiclePlants,landUnits,airUnits;
        [JsonIgnore] public int foodPlants;
        [JsonIgnore] public double nextFoodBuild;
        public LaunchDepot depot = new LaunchDepot();
        public IndustryState industry = new IndustryState();
        public int labs;                   // weighted research buildings on the loaded planet
        public double lastScienceClock;
        public double simulationClock = -1;
        public RemoteIndustry remote;
        public FrontierState frontier=new FrontierState();
        internal SpaceProgram ScienceCopy(bool background=false){
            var p=(SpaceProgram)MemberwiseClone();
            if(background)p.frontier=frontier.Copy();
            if(background && remote!=null){
                p.remote=remote.Copy();
                p.depot=depot.Copy();
                p.industry=new IndustryState{steel=industry.steel,parts=industry.parts,fuel=industry.fuel,
                    seconds=industry.seconds,madeParts=industry.madeParts};
                p.remote.Restore(p.industry,SpaceTech.Stage(p));
            }
            p.techs=techs==null?new List<string>():new List<string>(techs);
            return p;
        }
        internal void CommitScience(SpaceProgram p){
            tier=p.tier;research=p.research;propulsionLevel=p.propulsionLevel;
            propulsionResearch=p.propulsionResearch;researchTech=p.researchTech;
            techProgress=p.techProgress;techs=p.techs;gasStockpile=p.gasStockpile;
            gasProducedTotal=p.gasProducedTotal;lastScienceClock=p.lastScienceClock;
            simulationClock=p.simulationClock;
            frontier=p.frontier;
            if(p.remote!=null && !ReferenceEquals(remote,p.remote)){
                remote=p.remote;industry=p.industry;depot=p.depot;
            }
        }
        public int propulsionLevel;        // 0 chemical, 1 ion, 2 fission, 3 fusion
        public double propulsionResearch;
        public double gasStockpile;
        public double gasProducedTotal;
        public int population;
        public int cities;
        public bool soundingDone;
        public bool stationBuilt;
        public bool probeCompleted;
        public List<string> probed = new List<string>();
        public List<string> landed = new List<string>();
        public int launchAttempts;
        public int launchSuccesses;
        public string pendingMission;      // Sounding/Satellite/Station/Probe/Collector/Crewed
        public double nextLaunchClock = -1;
        public double nextSatelliteClock;
        public double nextProbeClock;
        public double nextCollectorClock;
        public double nextCrewedClock;
        public double nextSpecialBuildClock;
        public string launchSite;
        // Base reference. The real map building is authoritative; this is only
        // a last-known snapshot for HUD and for checking consistency on load.
        public long baseBuildingId = -1;
        public string baseTile;
        public long baseCityId = -1;
        public string baseCityName;
        public string baseStatus = SpaceBaseStatus.None;
        public int baseProgress;
        public bool active = true;
        public string archiveReason;
    }

    [Serializable]
    public sealed class CrewMember
    {
        public long actorId;
        public string name;
        public string assetId;
        public string subspeciesId;
        public string profession;
        public int age;
        public string snapshot;
    }

    [Serializable]
    public sealed class Spacecraft
    {
        public string id;
        public string ownerKey;
        public string ownerName;
        public string ownerColorHex;
        public string kind;                // Satellite/Station/Probe/Collector/Crewed
        public string name;
        public string mission;
        public bool crewed;
        public List<CrewMember> crew = new List<CrewMember>();
        public string homePlanetId;
        public string targetPlanetId;
        public string phase;               // Launching/Transfer/InOrbit/Collecting/Returning/Returned/Derelict
        public double launchClock;
        public int colonyStage;
        public string groupId,recipient,originPort,order;
        public double clearanceClock;
        public bool frontierShip;
        public int formationSlot;
        [JsonIgnore] public double nextLanding;
        public int nextTube;
        public double weaponDelay;
        public int hullDamage;
        public FighterOrbit fighterOrbit;
        [JsonIgnore] public Spacecraft pursuit;
        [JsonIgnore] public Spacecraft beamTarget;
        [JsonIgnore] public double beamLife;
        public double serviceUntil;
        public bool serviced;
        public int launchFuel;
        public double orbitInsertionClock;
        public double arriveClock;
        public double returnClock;
        public bool launchSucceeded = true;
        public bool crewRestored;           // crew are back on the map; sidecar keeps snapshots until the map save confirms it
        public int propulsionLevel;
        public long launchBaseBuildingId = -1;
        public string launchCityName;
        public string launchSite;
        public double orbitRadius = 1.45;
        public double orbitPeriod = 12;
        public double orbitPhase;
        public double inclination;
        public int seed;
    }

    [Serializable]
    public sealed class LandingBeacon
    {
        public string id;
        public string ownerKey;
        public string ownerName;
        public string ownerColorHex;
        public string planetId;
        public string missionName;
        public double clock;
        public int siteSeed;
        public string site;
    }

    [Serializable]
    public sealed class SpaceEvent
    {
        public double clock;
        public string type;
        public string planetId;
        public string ownerKey;
        public string ownerName;
        public string ownerColorHex;
        public string targetPlanetId;
        public string craftId;
        public string mission;
        public string detail;
    }

    public static class SpaceBaseStatus
    {
        public const string None = "None";
        public const string UnderConstruction = "UnderConstruction";
        public const string Operational = "Operational";
        public const string Lost = "Lost";
        public const string Captured = "Captured";
    }

    public static class SpacecraftKind
    {
        public const string Colony="Colony";
        public const string Freighter="Freighter",Frigate="Frigate",Cruiser="Cruiser",
            Battleship="Battleship",Lander="LandingShip";
        public static bool Warship(string k){return k==Frigate || k==Cruiser || k==Battleship;}
        public static bool Combatant(string k){return k==Fighter || Warship(k);}
        public static bool Transport(string k){return k==Freighter || k==Lander;}
        public const string Fighter="OrbitalFighter";
        public static bool Local(string kind) { return kind==Fighter || Weapon(kind) || kind==Station || kind==Satellite; }
        public const string Cannon="OrbitalCannon", Missile="OrbitalMissile";
        public static bool Weapon(string kind){return kind==Cannon || kind==Missile;}
        public const string Satellite = "Satellite";
        public const string Station = "Station";
        public const string Probe = "Probe";
        public const string Collector = "Collector";
        public const string Crewed = "Crewed";
        public const string Sounding = "Sounding";
    }

    public static class SpacecraftPhase
    {
        public const string Launching = "Launching";
        public const string Transfer = "Transfer";
        public const string InOrbit = "InOrbit";
        public const string Collecting = "Collecting";
        public const string Returning = "Returning";
        public const string Returned = "Returned";
        public const string Derelict = "Derelict";
    }

    public static class SpaceMission
    {
        public const string Sounding = "Sounding";
        public const string Satellite = "Satellite";
        public const string Station = "Station";
        public const string Probe = "Probe";
        public const string Collector = "Collector";
        public const string Crewed = "Crewed";
    }

    public static class SpaceJson
    {
        private const int MaxPrograms = 256;
        private const int MaxCraft = 512;
        private const int MaxBeacons = 256;
        private const int MaxEvents = 1000;

        public static readonly JsonSerializerSettings Settings = BuildSettings();

        private static JsonSerializerSettings BuildSettings()
        {
            JsonSerializerSettings settings = new JsonSerializerSettings();
            settings.Formatting = Formatting.Indented;
            settings.NullValueHandling = NullValueHandling.Ignore;
            return settings;
        }

        /// <summary>Loads the sidecar. Returns null if both the file and backup are unusable.</summary>
        public static SpaceSave Load(string path, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(path)) { error = "empty path"; return null; }
            SpaceSave save = TryLoad(path, out error);
            if (save != null) return save;
            string backup = path + ".bak";
            if (File.Exists(backup))
            {
                string backupError;
                SpaceSave fromBackup = TryLoad(backup, out backupError);
                if (fromBackup != null)
                {
                    GalaxyLog.Warn("galaxy.space.json unreadable, trying .bak");
                    return fromBackup;
                }
            }
            return null;
        }

        private static SpaceSave TryLoad(string path, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(path)) { error = "missing"; return null; }
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(text)) { error = "empty"; return null; }
                SpaceSave save = JsonConvert.DeserializeObject<SpaceSave>(text, Settings);
                if (save == null || save.schemaVersion != 1)
                {
                    error = "unsupported schema";
                    return null;
                }
                Normalize(save);
                return save;
            }
            catch (Exception e)
            {
                error = e.Message;
                GalaxyLog.Warn("failed to read space data " + path + ": " + e.Message);
                return null;
            }
        }

        public static void Save(string path, SpaceSave save)
        {
            if (save == null || string.IsNullOrEmpty(path)) return;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string text = JsonConvert.SerializeObject(save, Settings);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Replace(tmp, path, path + ".bak");
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public static void Normalize(SpaceSave save)
        {
            if (save == null) return;
            if (save.schemaVersion <= 0) save.schemaVersion = 1;
            if (save.nextObjectId < 1) save.nextObjectId = 1;
            if (save.programs == null) save.programs = new List<SpaceProgram>();
            if (save.craft == null) save.craft = new List<Spacecraft>();
            if(save.wrecks==null) save.wrecks=new List<OrbitalWreck>();
            save.wrecks.RemoveAll(w=>w==null || string.IsNullOrEmpty(w.planet) || w.impacted || !(w.age>=0 && w.age<OrbitalWreck.Duration));
            if (save.beacons == null) save.beacons = new List<LandingBeacon>();
            if (save.events == null) save.events = new List<SpaceEvent>();

            // Trim only abandoned hardware and unreferenced extinct programs.
            for (int i = 0; save.craft.Count > MaxCraft && i < save.craft.Count; i++)
            {
                Spacecraft old = save.craft[i];
                if (old == null || (old.phase == SpacecraftPhase.Derelict &&
                    (old.crew == null || old.crew.Count == 0))) save.craft.RemoveAt(i--);
            }
            for (int i = 0; save.programs.Count > MaxPrograms && i < save.programs.Count; i++)
            {
                SpaceProgram old = save.programs[i];
                if (old == null || (!old.active && !save.craft.Exists(c => c != null && c.ownerKey == old.key)))
                    save.programs.RemoveAt(i--);
            }
            Trim(save.beacons, MaxBeacons);
            Trim(save.events, MaxEvents);

            for (int i = save.programs.Count - 1; i >= 0; i--)
            {
                SpaceProgram p = save.programs[i];
                if (p == null || string.IsNullOrEmpty(p.key) || string.IsNullOrEmpty(p.planetId))
                {
                    save.programs.RemoveAt(i);
                    continue;
                }
                if (p.industry == null) p.industry = new IndustryState();
                p.industry.Normalize();
                if (p.depot == null) p.depot = new LaunchDepot();
                p.depot.Normalize();
                if (p.probed == null) p.probed = new List<string>();
                if (p.landed == null) p.landed = new List<string>();
                p.tier = ClampInt(p.tier, 0, 4);
                p.propulsionLevel = ClampInt(p.propulsionLevel, 0, 3);
                p.population = Math.Max(0, p.population);
                p.cities = Math.Max(0, p.cities);
                p.research = ClampDouble(p.research, 0, 1000000);
                p.propulsionResearch = ClampDouble(p.propulsionResearch, 0, 1000000);
                p.gasStockpile = ClampDouble(p.gasStockpile, 0, 999);
                p.gasProducedTotal = ClampDouble(p.gasProducedTotal, 0, 1000000000);
                if (string.IsNullOrEmpty(p.baseStatus)) p.baseStatus = SpaceBaseStatus.None;
            }
            for (int i = save.craft.Count - 1; i >= 0; i--)
            {
                Spacecraft c = save.craft[i];
                if (c == null || string.IsNullOrEmpty(c.id) || string.IsNullOrEmpty(c.ownerKey))
                {
                    save.craft.RemoveAt(i);
                    continue;
                }
                if (c.crew == null) c.crew = new List<CrewMember>();
                for (int j = c.crew.Count - 1; j >= 0; j--)
                {
                    CrewMember m = c.crew[j];
                    if (m == null || m.actorId <= 0)
                    {
                        c.crew.RemoveAt(j);
                        continue;
                    }
                    if (m.snapshot != null && m.snapshot.Length > 200000)
                        m.snapshot = null;
                }
                c.propulsionLevel = ClampInt(c.propulsionLevel, 0, 3);
                c.hullDamage=ClampInt(c.hullDamage,0,OrbitalCombat.Hull(c)-1);
                if(FleetRules.Armed(c.kind))
                    c.weaponDelay=double.IsNaN(c.weaponDelay)?0:ClampDouble(c.weaponDelay,0,FleetRules.Reload(c.kind));
                if (c.orbitPeriod <= 0) c.orbitPeriod = 12;
                if (c.orbitRadius <= 0) c.orbitRadius = 1.45;
                if (string.IsNullOrEmpty(c.phase)) c.phase = SpacecraftPhase.InOrbit;
            }
            FrontierData.Normalize(save);
            for (int i = save.events.Count - 1; i >= 0; i--)
            {
                if (save.events[i] == null) save.events.RemoveAt(i);
            }
        }

        private static void Trim<T>(List<T> list, int max)
        {
            if (list.Count > max) list.RemoveRange(0, list.Count - max);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static double ClampDouble(double value, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
