using System;
using System.Collections.Generic;

namespace Galaxy
{
    public static class SolarSystemPreset
    {
        public static GalaxySave Create(long seed, int homeZones, int homeHeight = 0)
        {
            Random random = new Random(unchecked((int)seed));
            GalaxySave save = new GalaxySave();
            save.galaxyId = Guid.NewGuid().ToString();
            save.preset = "sol";
            save.seed = seed;
            save.name = "太阳系";
            save.createdAt = DateTime.UtcNow.ToString("o");
            save.lastPlayedAt = save.createdAt;
            save.star = new StarData
            {
                id = "sun",
                name = "太阳",
                spectralClass = "G2V",
                visualRadius = 3.0f,
                temperature = 5778f,
                colorHex = "#FFF2C4"
            };

            Add(save, "mercury", "水星", "Mercury", PlanetType.Rocky, 0.35f, 10f, 40f, 2,
                "#9C8E7E", false, 0, 0f, 0.2f);
            Add(save, "venus", "金星", "Venus", PlanetType.Rocky, 0.55f, 14f, 60f, 3,
                "#D9B36C", false, 0, 2f, 0.5f);
            Add(save, "earth", "地球", "Earth", PlanetType.Ocean, 0.60f, 19f, 90f, homeZones,
                "#3E7CC4", false, 1, 0f, 23.4f);
            Add(save, "mars", "火星", "Mars", PlanetType.Desert, 0.45f, 24f, 120f, 3,
                "#B55239", false, 0, 1.8f, 25.2f);
            Add(save, "jupiter", "木星", "Jupiter", PlanetType.GasGiant, 1.30f, 36f, 240f, 9,
                "#D8B48C", false, 4, 1.3f, 3.1f);
            Add(save, "saturn", "土星", "Saturn", PlanetType.GasGiant, 1.10f, 48f, 300f, 8,
                "#D9C08A", true, 0, 2.5f, 26.7f);
            Add(save, "uranus", "天王星", "Uranus", PlanetType.IceGiant, 0.85f, 60f, 360f, 7,
                "#8FD3D6", false, 0, 0.8f, 97.8f);
            Add(save, "neptune", "海王星", "Neptune", PlanetType.IceGiant, 0.85f, 72f, 420f, 7,
                "#3F63C9", false, 0, 1.8f, 28.3f);

            for (int i = 0; i < save.planets.Count; i++)
            {
                PlanetData p = save.planets[i];
                p.orbitPhase = (float)random.NextDouble();
                p.eccentricity = 0.005f + (float)random.NextDouble() * 0.03f;
            }

            AddMoon(save);
            StarAtlas.Expand(save);
            save.homePlanetId = "earth";
            save.currentPlanetId = "earth";
            ApplyHomeMapSize(save, homeZones, homeHeight);
            return save;
        }

        internal static void AddMoon(GalaxySave save)
        {
            Add(save, "moon", "月球", "Moon", PlanetType.Rocky, 0.22f, 2.15f, 26f, 4,
                "#B6B4AD", false, 0, 5.1f, 1.5f);
            PlanetData moon = save.planets[save.planets.Count - 1];
            moon.rotationPeriod = moon.orbitPeriod;
            moon.orbitPhase = 0.17f;
        }

        private static void Add(GalaxySave save, string id, string name, string nameEn, PlanetType type,
            float radius, float orbit, float period, int zones, string color, bool ring, int moons,
            float inclination, float axialTilt)
        {
            PlanetData p = new PlanetData();
            p.id = id;
            p.name = name;
            p.nameEn = nameEn;
            p.type = type;
            p.visualRadius = radius;
            p.orbitRadius = orbit;
            p.orbitPeriod = period;
            p.mapSizeZones = zones;
            SetDimensions(p);
            p.saveFolder = id == "earth" ? string.Empty : id;
            p.visited = id == "earth";
            p.hasRing = ring;
            p.ringColorHex = ring ? "#CDBB96" : null;
            p.moonCount = moons;
            p.inclination = inclination;
            p.axialTilt = axialTilt;
            p.rotationPeriod = 10f + (float)Math.Abs(radius) * 20f;
            p.colorHex = color;
            p.notes = string.Empty;
            save.planets.Add(p);
        }

        public static void SetDimensions(PlanetData p)
        {
            switch (p.id)
            {
                case "mercury": p.mapSizeZones = 4; break;
                case "venus": p.mapSizeZones = 5; break;
                case "mars": p.mapSizeZones = 6; break;
            }
            p.mapHeightZones = Math.Max(2, (p.mapSizeZones + 1) / 2);
        }

        public static void ApplyHomeMapSize(GalaxySave save, int zones, int height = 0)
        {
            if (save == null) return;
            // Height 0 means the default world-map aspect (2:1). The width is
            // still the caller's chosen width, so the equator stays horizontal
            // and the equirectangular texture tiles cleanly in longitude.
            int targetHeight = height == 0 ? Math.Max(2, (Math.Max(2, Math.Min(9, zones)) + 1) / 2)
                : Math.Max(2, Math.Min(9, height));
            for (int i = 0; i < save.planets.Count; i++)
            {
                if (save.planets[i].id == "earth")
                {
                    save.planets[i].mapSizeZones = Math.Max(2, Math.Min(9, zones));
                    save.planets[i].mapHeightZones = targetHeight;
                    return;
                }
            }
        }

        public static string ZonesToId(int zones)
        {
            if (zones <= 2) return "tiny";
            if (zones == 3) return "small";
            if (zones == 4) return "standard";
            if (zones == 5) return "large";
            if (zones == 6) return "huge";
            if (zones == 7) return "gigantic";
            if (zones == 8) return "titanic";
            return "iceberg";
        }

        public static int IdToZones(string id)
        {
            if (id == "tiny") return 2;
            if (id == "small") return 3;
            if (id == "standard") return 4;
            if (id == "large") return 5;
            if (id == "huge") return 6;
            if (id == "gigantic") return 7;
            if (id == "titanic") return 8;
            if (id == "iceberg") return 9;
            return 4;
        }
    }
}
