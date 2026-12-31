using System;
using System.Collections.Generic;

namespace Galaxy
{
    // Physical description of the part of a planet atmosphere that scatters
    // visible light. Lengths are in km, scattering coefficients in 1/km.
    // Scale height uses the ideal-gas relation H = R_specific * T / g.
    internal sealed class AtmosphereProfile
    {
        public string Id;
        public float RadiusKm;
        public float TemperatureK;
        public float MolarMassGPerMol;
        public float Gravity;
        public float RayleighScaleHeightKm;
        public float MieScaleHeightKm;
        public readonly float[] RayleighScatter = new float[3];
        public readonly float[] MieScatter = new float[3];
        public readonly float[] MieAbsorb = new float[3];
        public float MieG;
        // Optional pure-absorption layer (Earth ozone, Hillaire 2020 Table 1).
        public readonly float[] AbsorptionExtinction = new float[3];
        public float AbsorptionCenterKm;
        public float AbsorptionHalfWidthKm;
        // Diffuse albedo of the lower boundary used only by the multiple
        // scattering LUT bake. Gas giants use their visible cloud deck.
        public float GroundAlbedo;
        public float TopAltitudeKm;
        public float Exposure;
        public float SemiMajorAxisAu;

        public float SolarFlux
        {
            get { return 1f / (SemiMajorAxisAu * SemiMajorAxisAu); }
        }
    }

    internal static class AtmosphereTable
    {
        // Reference conditions for dry air near sea level.
        private const float EarthPressureBar = 1.01325f;
        private const float EarthTemperatureK = 288.15f;
        private const float GasConstant = 8314.462618f; // J/(kmol K)
        private const float EarthRayleighR = 0.005802f;
        private const float EarthRayleighG = 0.013558f;
        private const float EarthRayleighB = 0.0331f;
        private static readonly float[] NoAbsorption = new float[3];

        private static readonly Dictionary<string, AtmosphereProfile> Profiles = Build();

        public static AtmosphereProfile Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            AtmosphereProfile profile;
            return Profiles.TryGetValue(StarAtlas.Climate(id), out profile) ? profile : null;
        }

        public static IEnumerable<AtmosphereProfile> All
        {
            get { return Profiles.Values; }
        }

        public static float ScaleHeightKm(float temperatureK, float molarMassGPerMol, float gravity)
        {
            if (temperatureK <= 0f || molarMassGPerMol <= 0f || gravity <= 0f) return 0f;
            // Molar mass in g/mol numerically equals kg/kmol.
            return GasConstant * temperatureK / (molarMassGPerMol * gravity) * 0.001f;
        }

        // Earth air Rayleigh coefficients are per km at 288.15 K and 1.01325 bar.
        // Pressure and temperature scale the number density, and the cross
        // section factor scales the Rayleigh cross section of the gas mixture.
        private static float[] Rayleigh(float pressureBar, float temperatureK, float crossSectionFactor)
        {
            float density = (pressureBar / EarthPressureBar) * (EarthTemperatureK / temperatureK);
            return new[]
            {
                EarthRayleighR * density * crossSectionFactor,
                EarthRayleighG * density * crossSectionFactor,
                EarthRayleighB * density * crossSectionFactor
            };
        }

        private static AtmosphereProfile Make(string id, float radiusKm, float temperatureK,
            float molarMassGPerMol, float gravity, float[] rayleigh,
            float mieScaleHeightKm, float[] mieScatter, float[] mieAbsorb, float mieG,
            float groundAlbedo, float[] absorptionExtinction,
            float absorptionCenterKm, float absorptionHalfWidthKm,
            float topAltitudeKm, float exposure, float semiMajorAxisAu)
        {
            AtmosphereProfile p = new AtmosphereProfile();
            p.Id = id;
            p.RadiusKm = radiusKm;
            p.TemperatureK = temperatureK;
            p.MolarMassGPerMol = molarMassGPerMol;
            p.Gravity = gravity;
            p.RayleighScaleHeightKm = ScaleHeightKm(temperatureK, molarMassGPerMol, gravity);
            p.MieScaleHeightKm = mieScaleHeightKm;
            Array.Copy(rayleigh, p.RayleighScatter, 3);
            Array.Copy(mieScatter, p.MieScatter, 3);
            Array.Copy(mieAbsorb, p.MieAbsorb, 3);
            p.MieG = mieG;
            Array.Copy(absorptionExtinction, p.AbsorptionExtinction, 3);
            p.AbsorptionCenterKm = absorptionCenterKm;
            p.AbsorptionHalfWidthKm = absorptionHalfWidthKm;
            p.GroundAlbedo = groundAlbedo;
            p.TopAltitudeKm = topAltitudeKm;
            p.Exposure = exposure;
            p.SemiMajorAxisAu = semiMajorAxisAu;
            return p;
        }

        private static Dictionary<string, AtmosphereProfile> Build()
        {
            Dictionary<string, AtmosphereProfile> profiles =
                new Dictionary<string, AtmosphereProfile>(StringComparer.Ordinal);

            // Mercury has only a surface-bounded exosphere (about 1e-15 bar at
            // the surface), so it gets no ray-scattering atmosphere shell.
            // Deliberately absent.

            // Venus: 92 bar CO2 below an opaque sulfuric-acid cloud deck.
            // The visible cloud/haze top hides the lower Rayleigh column; the
            // rendered shell is the reflective upper haze that gives the
            // planet its pale yellow limb. The bulk scale height is still from
            // the 737 K, 43.45 g/mol, 8.87 m/s^2 atmosphere (~15.9 km). The
            // multiple-scattering LUT supplies the higher scattering orders of
            // the optically thick cloud layer.
            profiles.Add("venus", Make("venus",
                6051.8f, 737f, 43.45f, 8.87f,
                new[] { 0.0001f, 0.0003f, 0.0007f },
                12f, new[] { 0.50f, 0.24f, 0.035f }, new[] { 0.020f, 0.010f, 0.002f },
                0.75f, 0.5f, NoAbsorption, 0f, 0f, 300f, 3.0f, 0.7233f));

            // Earth: 78% N2 / 21% O2 at 288.15 K. Scattering/absorption values
            // and the ozone tent layer (25 +/- 15 km) are Table 1 of Hillaire
            // 2020, itself following Bruneton 2017.
            profiles.Add("earth", Make("earth",
                6371f, 288.15f, 28.965f, 9.80665f,
                new[] { 0.005802f, 0.013558f, 0.0331f },
                1.2f, new[] { 0.003996f, 0.003996f, 0.003996f },
                new[] { 0.0044f, 0.0044f, 0.0044f },
                0.8f, 0.3f, new[] { 0.000650f, 0.001881f, 0.000085f }, 25f, 15f,
                100f, 7.0f, 1.0f));

            // Mars: 6.36 mbar CO2 at 210 K. Rayleigh is negligible; the
            // butterscotch limb comes from suspended dust mixed with scale
            // height near the gas scale height.
            profiles.Add("mars", Make("mars",
                3389.5f, 210f, 43.34f, 3.72076f,
                Rayleigh(0.00636f, 210f, 2.93f),
                10f, new[] { 0.075f, 0.030f, 0.008f }, new[] { 0.003f, 0.0010f, 0.0004f },
                0.7f, 0.25f, NoAbsorption, 0f, 0f, 200f, 4.0f, 1.5237f));

            // Jupiter: H2/He at 165 K (1 bar level). Rayleigh scattering of
            // molecular hydrogen (~0.20 of air per molecule) produces a blue
            // limb; photochemical stratospheric haze uses a larger scale
            // height in the warm upper atmosphere.
            profiles.Add("jupiter", Make("jupiter",
                69911f, 165f, 2.22f, 24.79f,
                Rayleigh(1.0f, 165f, 0.203f),
                200f, new[] { 0.0006f, 0.0008f, 0.0011f }, new[] { 0.00005f, 0.00008f, 0.00012f },
                0.7f, 0.5f, NoAbsorption, 0f, 0f, 1500f, 4.0f, 5.2028f));

            // Saturn: H2/He at 134 K. The bigger scale height makes Rayleigh
            // scattering relatively stronger than on Jupiter.
            profiles.Add("saturn", Make("saturn",
                58232f, 134f, 2.07f, 10.44f,
                Rayleigh(1.0f, 134f, 0.203f),
                200f, new[] { 0.00055f, 0.00075f, 0.0010f }, new[] { 0.00005f, 0.00008f, 0.00012f },
                0.7f, 0.5f, NoAbsorption, 0f, 0f, 1800f, 4.0f, 9.5826f));

            // Uranus: H2/He with methane. The upper haze scale height is set
            // by the hot thermosphere; methane absorbs red light, leaving a
            // pale cyan limb.
            profiles.Add("uranus", Make("uranus",
                25362f, 76f, 2.64f, 8.69f,
                Rayleigh(1.0f, 76f, 0.234f),
                250f, new[] { 0.0007f, 0.0012f, 0.0014f }, new[] { 0.0025f, 0.0008f, 0.00015f },
                0.65f, 0.4f, NoAbsorption, 0f, 0f, 2000f, 4.5f, 19.191f));

            // Neptune: like Uranus but slightly denser, with deeper methane
            // absorption and a deeper blue Rayleigh column.
            profiles.Add("neptune", Make("neptune",
                24764f, 72f, 2.64f, 11.15f,
                Rayleigh(1.0f, 72f, 0.234f),
                250f, new[] { 0.0005f, 0.0010f, 0.0015f }, new[] { 0.0040f, 0.0018f, 0.0003f },
                0.65f, 0.4f, NoAbsorption, 0f, 0f, 2000f, 4.5f, 30.070f));

            return profiles;
        }
    }
}
