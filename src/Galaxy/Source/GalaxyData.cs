using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Galaxy
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum PlanetType
    {
        Rocky,
        Ocean,
        Desert,
        GasGiant,
        IceGiant
    }

    [Serializable]
    public sealed class GalaxySave
    {
        public int schemaVersion = 1;
        public string galaxyId;
        public string preset = "sol";
        public long seed;
        public string name = "太阳系";
        public StarData star;
        public List<PlanetData> planets = new List<PlanetData>();
        public string homePlanetId = "earth";
        public string currentPlanetId = "earth";
        public string slotPlanetId = "earth";
        public string slotRevision;
        public string planetStorage;
        public double galaxyClock;
        public double orbitClock;
        public string createdAt;
        public string lastPlayedAt;
    }

    [Serializable]
    public sealed class StarData
    {
        public string id = "sun";
        public string name = "太阳";
        public string spectralClass = "G2V";
        public float visualRadius = 3.0f;
        public float temperature = 5778f;
        public string colorHex = "#FFF2C4";
    }

    [Serializable]
    public sealed class KingdomSummary
    {
        public string name;
        public int population;
        public string color;
    }

    [Serializable]
    public sealed class PlanetData
    {
        internal PlanetData RenderCopy() { return (PlanetData)MemberwiseClone(); }
        public string id;
        public string name;
        public string nameEn;
        public PlanetType type;
        public float visualRadius = 0.6f;
        public float orbitRadius = 19f;
        public float orbitPeriod = 90f;
        public float orbitPhase;
        public float inclination;
        public float eccentricity;
        public float axialTilt;
        public float rotationPeriod = 30f;
        public string colorHex;
        // mapSizeZones was the only dimension in saves through 1.3.
        public int mapSizeZones = 4;
        public int mapHeightZones;
        [JsonIgnore] public int Width { get { return mapSizeZones * 64; } }
        [JsonIgnore] public int Height { get { return (mapHeightZones == 0 ? mapSizeZones : mapHeightZones) * 64; } }
        public string saveFolder;
        public double lastWorldTime;
        public bool visited;
        public int terrainVersion;
        public bool hasRing;
        public string ringColorHex;
        public int moonCount;
        public string surfaceCache;
        // Null means the world has never been surveyed. Empty means no living kingdoms.
        public List<KingdomSummary> kingdoms;
        public string notes;
    }

    public static class GalaxyJson
    {
        public static readonly JsonSerializerSettings Settings = BuildSettings();

        private static JsonSerializerSettings BuildSettings()
        {
            JsonSerializerSettings settings = new JsonSerializerSettings();
            settings.Formatting = Formatting.Indented;
            settings.NullValueHandling = NullValueHandling.Ignore;
            settings.Converters.Add(new StringEnumConverter());
            return settings;
        }

        public static GalaxySave Load(string path)
        {
            GalaxySave save = TryLoad(path);
            if (save == null && File.Exists(path + ".bak"))
            {
                GalaxyLog.Warn("galaxy.json unreadable, trying .bak");
                save = TryLoad(path + ".bak");
            }
            if (save == null) return null;
            Normalize(save);
            return save;
        }

        private static GalaxySave TryLoad(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrEmpty(text)) return null;
                return Parse(text);
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("failed to read " + path + ": " + e.Message);
                return null;
            }
        }

        internal static GalaxySave Parse(string text)
        {
            GalaxySave data = JsonConvert.DeserializeObject<GalaxySave>(text, Settings);
            if (data == null || data.schemaVersion != 1 || data.planets == null ||
                (data.planets.Count != 8 && data.planets.Count != 9 && data.planets.Count != StarAtlas.PlanetCount) || data.homePlanetId != "earth" ||
                double.IsNaN(data.galaxyClock) || double.IsInfinity(data.galaxyClock) || data.galaxyClock < 0) return null;
            var ids = new HashSet<string> { "mercury","venus","earth","mars","jupiter","saturn","uranus","neptune" };
            if (data.planets.Count >= 9) ids.Add("moon");
            if(data.planets.Count==StarAtlas.PlanetCount)ids.UnionWith(StarAtlas.Extras);
            foreach (PlanetData p in data.planets)
                if (p == null || !ids.Remove(p.id) || p.mapSizeZones < 2 || p.mapSizeZones > 9 ||
                    (p.mapHeightZones != 0 && (p.mapHeightZones < 2 || p.mapHeightZones > 9))) return null;
            if (data.planets.Count == 8) SolarSystemPreset.AddMoon(data);
            StarAtlas.Expand(data);
            Guid storage;
            if(!string.IsNullOrEmpty(data.planetStorage) && !Guid.TryParseExact(data.planetStorage,"N",out storage)) return null;
            if(string.IsNullOrEmpty(data.slotPlanetId)) data.slotPlanetId="earth";
            if(!data.planets.Exists(p=>p.id==data.slotPlanetId)) return null;
            return data;
        }

        public static void Save(string path, GalaxySave save)
        {
            if (save == null) return;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string text = JsonConvert.SerializeObject(save, Settings);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Replace(tmp, path, TryLoad(path) == null ? null : path + ".bak");
                }
                else File.Move(tmp, path);
            }
            catch (Exception e)
            {
                GalaxyLog.Error("failed to write " + path + ": " + e);
                throw;
            }
        }

        public static void Normalize(GalaxySave save)
        {
            if (save == null) return;
            if (save.schemaVersion <= 0) save.schemaVersion = 1;
            if (string.IsNullOrEmpty(save.galaxyId)) save.galaxyId = Guid.NewGuid().ToString();
            if (save.planets == null) save.planets = new List<PlanetData>();
            if (save.star == null) save.star = new StarData();
            if (string.IsNullOrEmpty(save.homePlanetId))
                save.homePlanetId = save.planets.Count > 0 ? save.planets[0].id : "earth";
            bool homeExists = false;
            for (int i = 0; i < save.planets.Count; i++)
            {
                PlanetData p = save.planets[i];
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                if (p.kingdoms != null)
                    p.kingdoms.RemoveAll(k => k == null || string.IsNullOrWhiteSpace(k.name));
                if (p.id == save.homePlanetId) homeExists = true;
                if (p.mapSizeZones < 2) p.mapSizeZones = 2;
                if (p.mapSizeZones > 9) p.mapSizeZones = 9;
                if (p.mapHeightZones == 0)
                {
                    if (p.visited) p.mapHeightZones = p.mapSizeZones;
                    else SolarSystemPreset.SetDimensions(p);
                }
                if (string.IsNullOrEmpty(p.saveFolder) && p.id != save.homePlanetId)
                    p.saveFolder = p.id;
            }
            if (!homeExists && save.planets.Count > 0)
                save.homePlanetId = save.planets[0].id;
            if (string.IsNullOrEmpty(save.currentPlanetId))
                save.currentPlanetId = save.homePlanetId;
        }
    }
}
