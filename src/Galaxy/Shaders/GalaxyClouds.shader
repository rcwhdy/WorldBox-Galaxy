// Ray-marched volumetric cloud layer for the space view. Density combines a
// 2D weather/coverage map with a tileable 3D shape texture and a vertical
// profile, then integrates scattering and self-shadowing along the view ray.
// The technique follows the layered noise + ray-march approach described by
// Andrew Schneider for Horizon Zero Dawn (ARTR 2015).
Shader "Galaxy/Clouds"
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
        _MieG ("Mie anisotropy", Float) = 0.8
        _Exposure ("Display exposure", Float) = 1
        _GroundAlbedo ("Ground albedo", Float) = 0.3
        _MultiScatteringFactor ("Multiple scattering factor", Float) = 1
        _SunColor ("Sun colour times irradiance", Vector) = (1, 1, 1, 1)
        _TransmittanceLut ("Transmittance LUT", 2D) = "white" {}
        _MultiScatLut ("Multiple scattering LUT", 2D) = "white" {}
        _EarthWeather ("Earth weather", Float) = 0
        _CloudMap ("Cloud coverage map", 2D) = "black" {}
        _CloudNoise ("Cloud shape noise (3D)", 3D) = "black" {}
        _CloudBaseKm ("Cloud base altitude (km)", Float) = 1.5
        _CloudTopKm ("Cloud top altitude (km)", Float) = 16
        _CloudDensity ("Cloud extinction scale (1/km)", Float) = 5
        _CloudNoiseScale ("Cloud noise scale (1/km)", Float) = 0.00143
        _CloudAmbient ("Cloud ambient", Float) = 0.18
        _CloudSunGain ("Cloud sun gain", Float) = 1.15
        _CloudPhaseG ("Cloud phase g", Float) = 0.45
        _CloudColor ("Cloud colour", Color) = (0.96, 0.98, 1, 1)
        _CloudAmbientTint ("Cloud ambient tint", Color) = (0.45, 0.6, 0.85, 1)
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "DisableBatching" = "True"
            "ForceNoShadowCasting" = "True"
        }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "AtmosphereCommon.cginc"

            #define CLOUD_STEPS 20
            #define CLOUD_SHADOW_STEPS 4

            sampler2D _CloudMap;
            sampler3D _CloudNoise;
            float _CloudBaseKm;
            float _CloudTopKm;
            float _CloudDensity;
            float _CloudNoiseScale;
            float _CloudAmbient;
            float _CloudSunGain;
            float _CloudPhaseG;
            float4 _CloudColor;
            float4 _CloudAmbientTint;
            float4 _GalaxyStarColor;
            float _EarthWeather;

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

            float CloudExtinction (float3 p, float altitude,
                out float coverageOut)
            {
                coverageOut = 0.0;
                if (altitude <= _CloudBaseKm || altitude >= _CloudTopKm) return 0.0;
                float h = (altitude - _CloudBaseKm) /
                    max(_CloudTopKm - _CloudBaseKm, 1e-4);
                float profile = smoothstep(0.0, 0.12, h) *
                    (1.0 - smoothstep(0.72, 1.0, h));
                float radius = max(length(p), 1.0);
                float3 dir = p / radius;
                float u = atan2(dir.x, -dir.z) / (2.0 * GALAXY_PI) + 0.5;
                float v = asin(clamp(dir.y, -1.0, 1.0)) / GALAXY_PI + 0.5;
                float4 weather = tex2Dlod(_CloudMap, float4(u, v, 0.0, 0.0));
                float coverage = weather.r;
                coverageOut = coverage;
                if (coverage < .002 && weather.b < .01) return 0;
                float3 noisep = p * _CloudNoiseScale;
                float2 n = tex3Dlod(_CloudNoise, float4(noisep,0)).rg;
                float2 fine = tex3Dlod(_CloudNoise,
                    float4(noisep*2.37+float3(.13,.27,.41),0)).rg;
                if (_EarthWeather < .5)
                    return coverage * profile * saturate((n.r*.34+n.g*.16+
                        weather.g*.18+fine.g*.32-.26)*2) * _CloudDensity;

                // Broken marine decks, tall convective cells and thin ice streaks.
                float cell = dot(n,float2(.66,.34));
                float body = coverage + (cell-.5)*1.18 + (weather.g-.5)*.49;
                float crown = .24+.59*smoothstep(.22,.92,body)+.13*fine.r;
                float vertical = smoothstep(.01,.12,h)*(1-smoothstep(crown-.21,crown,h));
                float erosion = (.59-fine.g)*(.31+.42*h);
                float cumulus = smoothstep(.12,.82,body-erosion)*vertical;
                float ice = weather.b * smoothstep(.67,.84,h)*(1-smoothstep(.86,1,h));
                return (cumulus + ice*.16)*_CloudDensity;
            }

            // Height proxy for the wider formations. A short shadow march
            // through a 15 km shell misses much of the relief at orbital scale.
            float CloudCrown(float3 p)
            {
                float3 d = normalize(p);
                float2 uv = float2(atan2(d.x,-d.z)*.5,asin(clamp(d.y,-1,1)))/GALAXY_PI+.5;
                float2 weather = tex2Dlod(_CloudMap,float4(uv,0,0)).rg;
                float2 cell = tex3Dlod(_CloudNoise,float4(d*_PlanetRadiusKm*_CloudNoiseScale,0)).rg;
                return saturate(weather.r*.72 + weather.g*.28 + dot(cell-.5,float2(.64,.32)));
            }

            float3 SunFacingRelief(float3 p, float3 sun)
            {
                float3 up = normalize(p);
                float3 side = sun - up*dot(up,sun);
                float nearSun = CloudCrown(p+side*23);
                float nearAway = CloudCrown(p-side*23);
                float farSun = CloudCrown(p+side*106);
                float farAway = CloudCrown(p-side*106);
                float center = CloudCrown(p);
                float slope = (nearAway-nearSun)*1.45 + (farAway-farSun)*.58;
                float shelter = saturate((max(nearSun,farSun*.88)-center)*2.4);
                float rise = center - .25*(nearSun+nearAway+farSun+farAway);
                return float3(clamp(slope,-1,1),shelter,clamp(rise*2,-.45,.45));
            }

            float CloudShadow (float3 p, float3 ld)
            {
                float top = _PlanetRadiusKm + _CloudTopKm;
                float2 hit = RaySphere(p, ld, top);
                float lengthToTop = max(hit.y, 0.0);
                float ds = lengthToTop / CLOUD_SHADOW_STEPS;
                float od = 0.0;
                for (int k = 0; k < CLOUD_SHADOW_STEPS; k++)
                {
                    float3 q = p + ld * ((k + 0.5) * ds);
                    float alt = length(q) - _PlanetRadiusKm;
                    float cov;
                    od += CloudExtinction(q, alt, cov) * ds;
                }
                return exp(-od);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 center = i.center;
                float3 ro = (_WorldSpaceCameraPos - center) * _KmPerUnit;
                float3 wp = (i.worldPos - center) * _KmPerUnit;
                // Rotate all rays into the same frame as the globe UVs. Remove
                // uniform scale so distances and optical depth stay in kilometres.
                float3x3 inv = (float3x3)unity_WorldToObject;
                float3x3 local = inv * rsqrt(dot(inv[0],inv[0]));
                float3 rd = mul(local,normalize(wp - ro));
                ro = mul(local,ro);

                float topRadius = _PlanetRadiusKm + _CloudTopKm;
                float baseRadius = _PlanetRadiusKm + _CloudBaseKm;
                float2 top = RaySphere(ro, rd, topRadius);
                float tStart = max(top.x, 0.0);
                float tEnd = top.y;
                if (tEnd <= tStart) return fixed4(0, 0, 0, 0);

                float2 planet = RaySphere(ro, rd, _PlanetRadiusKm);
                float2 inner = RaySphere(ro, rd, baseRadius);
                if (planet.x > 0.0) tEnd = min(tEnd, planet.x);
                float seg0a = tStart;
                float seg0b = tEnd;
                if (inner.x > 0.0 && inner.x < seg0b) seg0b = inner.x;

                float seg1a = 0.0, seg1b = 0.0;
                bool second = false;
                if (planet.x <= 0.0 && inner.x > 0.0 && inner.y > seg0b)
                {
                    seg1a = max(inner.y, tStart);
                    seg1b = min(top.y, tEnd);
                    second = seg1b > seg1a;
                }
                float len0 = max(seg0b - seg0a, 0.0);
                float len1 = second ? max(seg1b - seg1a, 0.0) : 0.0;
                float total = len0 + len1;
                if (total <= 0.0) return fixed4(0, 0, 0, 0);

                float3 sunRel = mul(local,(_GalaxySunPosition.xyz - center) * _KmPerUnit);
                float3 relief = 0;
                if (_EarthWeather > .5)
                {
                    float3 mid = ro+rd*(seg0a+.42*len0);
                    relief = SunFacingRelief(mid,normalize(sunRel-mid));
                }
                float g = clamp(_CloudPhaseG, 0.0, 0.95);
                float phaseSide = max(CornetteShanksPhase(g, 0.0), 1e-5);
                float jitter = .25 + .5*frac(52.982*frac(dot(i.pos.xy,float2(.06711,.00584))));
                float stepLen = total / CLOUD_STEPS;
                float3 accum = 0.0;
                float transmittance = 1.0;

                for (int s = 0; s < CLOUD_STEPS; s++)
                {
                    float along = (s + jitter) * stepLen;
                    float3 p = float3(0.0, 0.0, 0.0);
                    if (along < len0) p = ro + rd * (seg0a + along);
                    else if (second) p = ro + rd * (seg1a + (along - len0));
                    else break;
                    float alt = length(p) - _PlanetRadiusKm;
                    float cov;
                    float ext = CloudExtinction(p, alt, cov);
                    if (ext > 1e-6)
                    {
                        float stepT = exp(-ext * stepLen);
                        float3 ld = normalize(sunRel - p);
                        float shadow = PlanetShadow(p, ld);
                        float3 sunTrans = SampleTransmittanceLut(p, ld);
                        float cloudSunT = shadow > 0 ? CloudShadow(p, ld) : 0;
                        float mu = dot(rd, ld);
                        float phaseRatio = CornetteShanksPhase(g, mu) / phaseSide;
                        float phase = min(lerp(1.0, phaseRatio, 0.55), 3.5);
                        float elevation = dot(normalize(p),ld);
                        float height = saturate((alt-_CloudBaseKm)/(_CloudTopKm-_CloudBaseKm));
                        float day = smoothstep(-.12,.38,elevation);
                        float3 direct = _GalaxyStarColor.rgb * sunTrans * shadow * _CloudSunGain;
                        float3 light = _CloudColor.rgb * (direct * cloudSunT * phase +
                            _CloudAmbient * _CloudAmbientTint.rgb);
                        if (_EarthWeather > .5)
                        {
                            float crown = smoothstep(.13,.81,height);
                            float facing = saturate(.16+.82*elevation+.91*relief.x);
                            float shade = 1-relief.y*(.80-.46*saturate(elevation));
                            float shine = pow(saturate(mu),5)*(.97-.71*cov);
                            float scatter = .66*cloudSunT+.34*sqrt(cloudSunT);
                            float silver = shine*sqrt(cloudSunT)*(1.12+.72*crown);
                            float3 warm = lerp(float3(1,.56,.31),float3(1,.98,.96),
                                smoothstep(-.024,.27,elevation));
                            float3 ambient = _CloudAmbient * lerp(float3(.26,.43,.72),
                                float3(.62,.80,1),crown)*(.21+day*(.68+.44*crown));
                            float wrap = .16+.84*facing;
                            float reliefGain = .8+.27*crown+.54*relief.z;
                            float3 beam = direct*warm*(shade*wrap*reliefGain*
                                (scatter*(1.03+.28*phase)+day*(.1+.32*crown))+silver);
                            float3 bounce = float3(.26,.42,.67)*day*(1-cloudSunT)*(.23+.12*crown);
                            light = _CloudColor.rgb*(beam+ambient+bounce);
                            // Compress only the brightest highlights, preserving
                            // colour and contrast through the middle of the deck.
                            light = min(light,.63) + .35*(1-exp(-max(0,light-.63)*2.857));
                        }
                        accum += transmittance * (1.0 - stepT) * light;
                        transmittance *= stepT;
                        if (transmittance < 0.01) break;
                    }
                }
                return fixed4(saturate(accum), saturate(1.0 - transmittance));
            }
            ENDCG
        }
    }
    Fallback Off
}
