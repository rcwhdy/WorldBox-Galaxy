Shader "Galaxy/Photosphere"
{
    Properties
    {
        _MainTex ("Granulation", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Back ZWrite On ZTest LEqual Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            struct Varyings {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
            };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half mu = saturate(dot(normalize(i.normal), normalize(i.view)));
                half3 limb = lerp(half3(.94,.64,.40), half3(1,1,1), mu);
                return half4(tex2D(_MainTex,i.uv).rgb * _Color.rgb * limb, 1);
            }
            ENDCG
        }
    }
}
