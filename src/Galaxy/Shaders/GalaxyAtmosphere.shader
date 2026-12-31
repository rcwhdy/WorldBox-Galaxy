// Space-view atmosphere renderer for the Galaxy mod.
//
// Adapted from the LUT + ray-marching method in:
//   S. Hillaire, "A Scalable and Production Ready Sky and Atmosphere
//   Rendering Technique", EGSR 2020 (CGF 39(4)).
// The transmittance and multiple-scattering LUTs are baked once per planet by
// GalaxyAtmosphereLut.shader. This pass only does a short view ray march that
// samples those LUTs, instead of marching toward the sun for every sample.
Shader "Galaxy/Atmosphere"
{
    Properties
    {
        _RayleighScatter ("Rayleigh scattering (1/km)", Vector) = (0.005802, 0.013558, 0.0331, 0)
        _MieScatter ("Mie scattering (1/km)", Vector) = (0.003996, 0.003996, 0.003996, 0)
        _MieAbsorb ("Mie absorption (1/km)", Vector) = (0.0044, 0.0044, 0.0044, 0)
        _AbsorptionExtinction ("Extra absorption (1/km)", Vector) = (0, 0, 0, 0)
        _AbsorptionCenterKm ("Absorption layer centre (km)", Float) = 25
        _AbsorptionHalfWidthKm ("Absorption layer half width (km)", Float) = 15
        _ScaleHeightR ("Rayleigh scale height (km)", Float) = 8.43
        _ScaleHeightM ("Mie scale height (km)", Float) = 1.2
        _PlanetRadiusKm ("Planet radius (km)", Float) = 6371
        _AtmosphereRadiusKm ("Atmosphere top radius (km)", Float) = 6471
        _KmPerUnit ("Kilometres per scene unit", Float) = 10618.33
        _MieG ("Mie anisotropy", Range(-0.99, 0.99)) = 0.8
        _Exposure ("Display exposure", Float) = 1
        _SkyDstBlend ("Sky destination blend", Float) = 1
        _GroundAlbedo ("Ground albedo (LUT bake)", Range(0, 1)) = 0.3
        _MultiScatteringFactor ("Multiple scattering factor", Float) = 1
        _SunColor ("Sun colour times irradiance", Vector) = (1, 1, 1, 1)
        _TransmittanceLut ("Transmittance LUT", 2D) = "white" {}
        _MultiScatLut ("Multiple scattering LUT", 2D) = "white" {}
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
            "ForceNoShadowCasting" = "True"
        }
        Blend One [_SkyDstBlend]
        ZWrite Off
        ZTest LEqual
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "AtmosphereCommon.cginc"

            #define VIEW_STEPS 32

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 center : TEXCOORD1;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.center = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 center = i.center;
                // Work in physical kilometres. Planet-relative vectors keep the
                // subtraction accurate even though the space view is offset
                // far from the map plane.
                float3 ro = (_WorldSpaceCameraPos - center) * _KmPerUnit;
                float3 wp = (i.worldPos - center) * _KmPerUnit;
                float3 rd = normalize(wp - ro);

                float2 atm = RaySphere(ro, rd, _AtmosphereRadiusKm);
                float2 planet = RaySphere(ro, rd, _PlanetRadiusKm);
                float t0 = max(atm.x, 0.0);
                float t1 = atm.y;
                if (planet.x > 0.0) t1 = min(t1, planet.x);
                if (t1 <= t0) return fixed4(0, 0, 0, 0);

                float3 sunRel = (_GalaxySunPosition.xyz - center) * _KmPerUnit;
                float g = clamp(_MieG, -0.99, 0.99);
                float t = t0;
                float3 throughput = 1.0;
                float3 sum = 0.0;

                // Hillaire 2020, Equations 1-4 and 11. Samples are placed at
                // 30% of each segment and integrated analytically inside it.
                for (int s = 0; s < VIEW_STEPS; s++)
                {
                    float newT = t0 + (t1 - t0) * (s + 0.3) / VIEW_STEPS;
                    float dt = newT - t;
                    t = newT;
                    float3 p = ro + rd * newT;
                    float altitude = max(length(p) - _PlanetRadiusKm, 0.0);
                    AtmosphereMedium medium = SampleAtmosphereMedium(altitude);
                    float3 sampleT = exp(-medium.extinction * dt);

                    float3 ld = normalize(sunRel - p);
                    float3 sunT = SampleTransmittanceLut(p, ld);
                    float shadow = PlanetShadow(p, ld);
                    float3 multi = SampleMultiScatteringLut(p, ld) * _MultiScatteringFactor;

                    float mu = dot(rd, ld);
                    float phaseR = RayleighPhase(mu);
                    float phaseM = CornetteShanksPhase(g, mu);
                    float3 source = (shadow * sunT *
                        (medium.scatteringRay * phaseR + medium.scatteringMie * phaseM) +
                        multi * medium.scattering) * _SunColor.rgb;

                    float3 segment = (source - source * sampleT) /
                        max(medium.extinction, float3(1e-6, 1e-6, 1e-6));
                    sum += throughput * segment;
                    throughput *= sampleT;
                }

                sum *= _Exposure;
                // The game renders to an LDR target; this is the exponential
                // exposure curve recommended by O'Neil and used before LUTs.
                float3 col = 1.0 - exp(-sum);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
