Shader "Galaxy/DeepSky"
{
    Properties { _Tex ("Nebula", Cube) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            samplerCUBE _Tex;
            struct Out { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            Out vert(float4 vertex:POSITION)
            {
                Out o;
                o.pos=UnityObjectToClipPos(vertex);
                o.ray=vertex.xyz;
                return o;
            }
            float3 hash(float3 p)
            {
                p=frac(p*float3(.1031,.1030,.0973));
                p+=dot(p,p.yxz+33.33);
                return frac((p.xxy+p.yxx)*p.zyx);
            }
            // Star centres lie inside 3D cells. Fade before the cell wall
            // so neither cube edges nor the poles introduce discontinuities.
            float3 stars(float3 ray,float scale,float threshold,float radius)
            {
                float3 p=ray*scale;
                float3 h=hash(floor(p));
                float3 q=frac(p)-.25-.5*h;
                float seed=frac(dot(h,float3(19.7,47.3,83.1)));
                float b=saturate((seed-threshold)/(1-threshold));
                float dist=dot(q,q);
                float core=exp2(-dist/(radius*radius));
                float glow=exp2(-dist*115)*saturate(1-16*dist);
                float3 tint=lerp(float3(.53,.73,1),float3(1,.74,.48),h.z);
                tint=lerp(tint,1,.35);
                return tint*b*b*(core*1.85+glow*.17);
            }
            half4 frag(Out i):SV_Target
            {
                float3 d=normalize(i.ray);
                float3 sky=texCUBE(_Tex,d).rgb;
                sky+=max(0,sky-float3(.006,.012,.032))*.85;
                float3 light=stars(d,94,.60,.048)+stars(d,235,.52,.084)*.56;
                float3 nearRay=normalize(d-(_WorldSpaceCameraPos.xyz-float3(0,0,4096))*.000045);
                light+=stars(nearRay,38,.81,.037)*1.42;
                #ifndef UNITY_COLORSPACE_GAMMA
                light=GammaToLinearSpace(light);
                #endif
                return half4(sky+light*1.28,1);
            }
            ENDCG
        }
    }
}

