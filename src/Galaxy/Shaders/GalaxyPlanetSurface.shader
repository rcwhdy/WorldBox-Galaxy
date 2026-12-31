// Space-view planet surface: height-derived normal map, sun shading, ocean
// specular/Fresnel and a small procedural detail layer. The map-view shaders
// are untouched; this material is only built inside GalaxyView.
Shader "Galaxy/PlanetSurface"
{
    Properties
    {
        _WeatherShadow ("Weather shadow", 2D) = "black" {}
        _MainTex ("Surface colour", 2D) = "white" {}
        _NormalMap ("Normal (RGB) water mask (A)", 2D) = "bump" {}
        _NormalStrength ("Normal strength", Float) = 2
        _SunIntensity ("Sun intensity", Float) = 1.5
        _Ambient ("Ambient", Float) = 0.1
        _AmbientColor ("Ambient tint", Color) = (0.35, 0.45, 0.65, 1)
        _WaterSpecular ("Water specular", Float) = 0.9
        _LandSpecular ("Land specular", Float) = 0.03
        _SpecPower ("Specular power", Float) = 90
        _WaterTint ("Water tint", Color) = (0.15, 0.35, 0.65, 1)
        _DetailScale ("Detail noise scale", Float) = 180
        _DetailStrength ("Detail noise strength", Float) = 0.12
        _DetailSeed ("Detail noise seed", Float) = 0
        _WaveStrength ("Ocean wave normal strength", Float) = 0
        _WaveScale ("Ocean wave scale", Float) = 55
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull Back
        ZWrite On
        ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _WeatherShadow;
            sampler2D _NormalMap;
            float4 _MainTex_ST;
            float _NormalStrength;
            float _SunIntensity;
            float _Ambient;
            float4 _AmbientColor;
            float _WaterSpecular;
            float _LandSpecular;
            float _SpecPower;
            float4 _WaterTint;
            float _DetailScale;
            float _DetailStrength;
            float _DetailSeed;
            float _WaveStrength;
            float _WaveScale;
            float4 _GalaxySunPosition;
            float4 _GalaxyStarColor;
            float _GalaxyTime;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };

            float Hash21 (float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise (float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = float4(
                    normalize(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz)),
                    v.tangent.w);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 nGeom = normalize(i.normal);
                float3 tWorld = normalize(i.tangent.xyz -
                    nGeom * dot(nGeom, i.tangent.xyz));
                float3 bWorld = normalize(cross(nGeom, tWorld) * i.tangent.w);

                float4 normalData = tex2D(_NormalMap, i.uv);
                float3 nTS = normalData.xyz * 2.0 - 1.0;
                float water = normalData.a;
                nTS.xy *= _NormalStrength;
                if (water > 0.0 && _WaveStrength > 0.0)
                {
                    float2 waveUV = i.uv * _WaveScale;
                    float wt = _GalaxyTime * 0.7;
                    float2 wave = float2(
                        sin(waveUV.y * 3.1 + waveUV.x * 1.7 + wt) +
                            0.5 * sin(waveUV.y * 7.3 - waveUV.x * 2.1 - wt * 1.3),
                        cos(waveUV.x * 2.7 - waveUV.y * 1.3 + wt * 0.8) +
                            0.5 * cos(waveUV.x * 6.1 + waveUV.y * 1.9 - wt * 1.1));
                    nTS.xy += wave * (water * _WaveStrength);
                }
                nTS.z = max(nTS.z, 0.12);
                float3 n = normalize(tWorld * nTS.x + bWorld * nTS.y + nGeom * nTS.z);

                float3 albedo = tex2D(_MainTex, i.uv).rgb;
                float detailA = ValueNoise(i.uv * _DetailScale + _DetailSeed);
                float detailB = ValueNoise(i.uv * _DetailScale * 2.7 + _DetailSeed * 1.7);
                float detail = (detailA * 0.65 + detailB * 0.35) - 0.5;
                albedo *= 1.0 + detail * _DetailStrength * (1.0 - water * 0.65);

                float3 sunDir = normalize(_GalaxySunPosition.xyz - i.worldPos);
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float nDotL = saturate(dot(n, sunDir));
                float nDotLGeom = saturate(dot(nGeom, sunDir));

                // Intersect a representative cloud height along the sun ray.
                // Tangent-space offset grows at grazing incidence.
                float2 slope = float2(dot(sunDir,tWorld),dot(sunDir,bWorld));
                float2 delta = slope * (.00115/max(.09,nDotLGeom)) /
                    float2(6.283185*max(.1,sin(i.uv.y*3.141593)),3.141593);
                float weather = tex2D(_WeatherShadow,i.uv+delta).r;
                float3 sunColor = _GalaxyStarColor.rgb * (1-.47*smoothstep(.15,.84,weather));
                float3 diffuse = albedo * (sunColor * (_SunIntensity * nDotL) +
                    _Ambient * _AmbientColor.rgb);

                // Ocean glints use the normal-mapped normal and only appear
                // where the water mask is set; land gets a faint sheen.
                float3 halfDir = normalize(sunDir + viewDir);
                float spec = pow(saturate(dot(n, halfDir)), _SpecPower);
                spec *= water * _WaterSpecular + (1.0 - water) * _LandSpecular;
                spec *= saturate(nDotLGeom * 4.0);
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), 4.0) *
                    water * 0.18;

                float3 color = diffuse + sunColor * spec +
                    _WaterTint.rgb * sunColor * fresnel * nDotLGeom;
                return fixed4(saturate(color), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
