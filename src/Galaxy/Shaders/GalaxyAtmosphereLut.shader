// Offline-style GPU bake pass for the two LUTs used by Galaxy/Atmosphere.
//
//   Pass 0: transmittance LUT, 256x64, from Bruneton 2017 / Hillaire 2020 5.2.
//   Pass 1: multiple-scattering LUT, 32x32, from Hillaire 2020 5.5.
//
// Pass 1 expects pass 0's RenderTexture in _TransmittanceLut. Both passes use
// unit sun illuminance so the multiple-scattering LUT is a transfer function
// that is later multiplied by the star colour in the screen shader.
Shader "Galaxy/AtmosphereLut"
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
        _GroundAlbedo ("Ground albedo", Range(0, 1)) = 0.3
        _MultiScatteringFactor ("Multiple scattering factor", Float) = 1
        _SunColor ("Sun colour times irradiance", Vector) = (1, 1, 1, 1)
        _TransmittanceLut ("Transmittance LUT", 2D) = "white" {}
        _MultiScatLut ("Multiple scattering LUT", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment fragTransmittance
            #include "UnityCG.cginc"
            #include "AtmosphereCommon.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            fixed4 fragTransmittance (v2f i) : SV_Target
            {
                float viewHeight;
                float viewZenithCos;
                UvToLutTransmittanceParams(i.uv, viewHeight, viewZenithCos);
                float sinZenith = sqrt(max(0.0, 1.0 - viewZenithCos * viewZenithCos));
                float3 origin = float3(0.0, 0.0, viewHeight);
                float3 dir = float3(0.0, sinZenith, viewZenithCos);

                float tBottom = RaySphereNearest(origin, dir, _PlanetRadiusKm);
                float tTop = RaySphereNearest(origin, dir, _AtmosphereRadiusKm);
                float tMax;
                if (tBottom < 0.0)
                {
                    if (tTop < 0.0) return fixed4(1.0, 1.0, 1.0, 1.0);
                    tMax = tTop;
                }
                else
                {
                    tMax = tTop > 0.0 ? min(tTop, tBottom) : tBottom;
                }

                float previous = 0.0;
                float3 opticalDepth = 0.0;
                for (int s = 0; s < 40; s++)
                {
                    float next = tMax * (s + 0.3) / 40.0;
                    float dt = next - previous;
                    previous = next;
                    float3 p = origin + dir * next;
                    AtmosphereMedium m = SampleAtmosphereMedium(
                        length(p) - _PlanetRadiusKm);
                    opticalDepth += m.extinction * max(dt, 0.0);
                }
                return fixed4(exp(-opticalDepth), 1.0);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment fragMultiScattering
            #include "UnityCG.cginc"
            #include "AtmosphereCommon.cginc"

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            struct LutRay
            {
                float3 luminance;
                float3 transfer;
            };

            v2f vert (appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            // Integrates one isotropic-single-scattering ray for the LUT bake.
            // Equation 5/6 in Hillaire 2020: unit sun illuminance, isotropic
            // phase, no visibility in the second-order input.
            LutRay IntegrateLutRay (float3 origin, float3 dir, float3 sunDir,
                bool hitGround, float tMax)
            {
                float previous = 0.0;
                float3 throughput = 1.0;
                float3 luminance = 0.0;
                float3 transfer = 0.0;
                for (int s = 0; s < 20; s++)
                {
                    float next = tMax * (s + 0.3) / 20.0;
                    float dt = next - previous;
                    previous = next;
                    float3 p = origin + dir * next;
                    AtmosphereMedium m = SampleAtmosphereMedium(
                        length(p) - _PlanetRadiusKm);
                    float3 sampleT = exp(-m.extinction * max(dt, 0.0));
                    float3 safeExtinction = max(m.extinction, float3(1e-6, 1e-6, 1e-6));

                    float3 sunT = SampleTransmittanceLut(p, sunDir);
                    float shadow = PlanetShadow(p, sunDir);
                    float3 source = shadow * sunT * m.scattering * UniformPhase();
                    float3 segment = (source - source * sampleT) / safeExtinction;
                    luminance += throughput * segment;

                    float3 transferSegment =
                        (m.scattering - m.scattering * sampleT) / safeExtinction;
                    transfer += throughput * transferSegment;
                    throughput *= sampleT;
                }

                if (hitGround && _GroundAlbedo > 0.0)
                {
                    float3 ground = origin + dir * tMax;
                    float3 up = normalize(ground);
                    float3 sunT = SampleTransmittanceLut(ground, sunDir);
                    float nDotL = saturate(dot(up, sunDir));
                    luminance += sunT * throughput * nDotL * _GroundAlbedo / GALAXY_PI;
                }
                LutRay result;
                result.luminance = luminance;
                result.transfer = transfer;
                return result;
            }

            fixed4 fragMultiScattering (v2f i) : SV_Target
            {
                float cosSunZenith = i.uv.x * 2.0 - 1.0;
                float sinSunZenith = sqrt(saturate(1.0 - cosSunZenith * cosSunZenith));
                float3 sunDir = float3(0.0, sinSunZenith, cosSunZenith);

                float range = max(_AtmosphereRadiusKm - _PlanetRadiusKm, 1e-3);
                // Keep the bake sample just above the ground, as in the paper's
                // implementation, so its own shadow volume does not erase it.
                float viewHeight = _PlanetRadiusKm +
                    saturate(i.uv.y + 0.01 / range) * (range - 0.01);
                float3 origin = float3(0.0, 0.0, viewHeight);

                float3 luminanceSum = 0.0;
                float3 transferSum = 0.0;
                // 8x8 uniform samples over the unit sphere (paper: 64 directions).
                for (int d = 0; d < 64; d++)
                {
                    float iCell = 0.5 + floor((float)d / 8.0);
                    float jCell = 0.5 + fmod((float)d, 8.0);
                    float randA = iCell / 8.0;
                    float randB = jCell / 8.0;
                    float theta = 2.0 * GALAXY_PI * randA;
                    float phi = acos(1.0 - 2.0 * randB);
                    float sinPhi = sin(phi);
                    float3 dir = float3(
                        cos(theta) * sinPhi,
                        sin(theta) * sinPhi,
                        cos(phi));

                    float tBottom = RaySphereNearest(origin, dir, _PlanetRadiusKm);
                    float tTop = RaySphereNearest(origin, dir, _AtmosphereRadiusKm);
                    bool hitGround = tBottom > 0.0 && (tTop <= 0.0 || tBottom <= tTop);
                    float tMax = 0.0;
                    if (hitGround) tMax = tBottom;
                    else if (tTop > 0.0) tMax = tTop;
                    if (tMax <= 0.0) continue;

                    LutRay ray = IntegrateLutRay(origin, dir, sunDir, hitGround, tMax);
                    luminanceSum += ray.luminance;
                    transferSum += ray.transfer;
                }

                float3 secondOrder = luminanceSum / 64.0;
                float3 transfer = min(transferSum / 64.0, float3(0.999, 0.999, 0.999));
                float3 multiple = secondOrder /
                    max(1.0 - transfer, float3(1e-4, 1e-4, 1e-4));
                return fixed4(multiple, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
