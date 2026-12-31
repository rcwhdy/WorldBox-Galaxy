using UnityEngine;
using System.Collections.Generic;

namespace Galaxy
{
    // All sparks, dust and the pressure front for a strike share a single dynamic mesh.
    internal sealed class StrikeParticles
    {
        static Material paint;
        readonly Mesh mesh;
        readonly Transform node;
        readonly List<Vector3> vertices=new List<Vector3>(1024);
        readonly List<Vector2> uv=new List<Vector2>(1024);
        readonly List<Color32> colors=new List<Color32>(1024);
        readonly List<int> indices=new List<int>(1536);
        readonly bool guided;
        readonly float[] noise=new float[1024];
        readonly List<Vector2> path=new List<Vector2>(40);
        readonly Color gold=new Color(1,.64f,.16f), ice=new Color(.39f,.86f,1);
        static Material Paint()
        {
            var tex=new Texture2D(64,16,TextureFormat.RGBA32,false);
            tex.filterMode=FilterMode.Point;
            tex.wrapMode=TextureWrapMode.Clamp;
            for(int x=0;x<64;x++)for(int y=0;y<16;y++){
                float a=(x%16-7.5f)/8,b=(y-7.5f)/8,r=Mathf.Sqrt(a*a+b*b);
                float opacity=1,light=1;
                if(x<16)opacity=Mathf.Pow(Mathf.Max(0,1-r),2);
                else if(x<32){
                    float edge=r+.075f*Mathf.Sin(5*Mathf.Atan2(b,a)+1)+.055f*Mathf.Cos(8*Mathf.Atan2(b,a));
                    opacity=edge<.88f?1:0;
                    light=edge>.73f?.66f:b-a*.3f<-.08f?.82f:1;
                }else if(x<48)opacity=r<.94f?1:0;
                tex.SetPixel(x,y,new Color(light,light,light,opacity));
            }
            tex.Apply(false,true);
            return new Material(Shader.Find("Sprites/Default")){mainTexture=tex};
        }
        internal StrikeParticles(SpriteRenderer fx,bool missile,int seed)
        {
            guided=missile;
            var rng=new System.Random(seed);
            for(int i=0;i<noise.Length;i++)noise[i]=(float)rng.NextDouble();
            if(paint==null)paint=Paint();
            var go=new GameObject("OrbitalParticles");
            node=go.transform;node.SetParent(fx.transform,false);
            mesh=new Mesh(){name="OrbitalParticles"};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            renderer.sortingLayerName=fx.sortingLayerName;
            renderer.sortingOrder=fx.sortingOrder-2;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }
        internal void Dispose(){if(mesh!=null)Object.Destroy(mesh);}
        static Vector2 Dir(float angle){return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));}
        void Quad(int tile,Vector2 p,float w,float h,float angle,Color color,float alpha)
        {
            if(alpha<=0 || w<=0 || h<=0)return;
            if(tile==3){w*=Mathf.Sqrt(zoom);h*=Mathf.Sqrt(zoom);}
            Vector2 u=Dir(angle)*(w*.5f),v=new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle))*(h*.5f);
            int i=vertices.Count;
            vertices.Add(p-u-v);vertices.Add(p-u+v);vertices.Add(p+u+v);vertices.Add(p+u-v);
            float l=tile*.25f+.001f,r=l+.248f;
            uv.Add(new Vector2(l,0));uv.Add(new Vector2(l,1));uv.Add(new Vector2(r,1));uv.Add(new Vector2(r,0));
            color.a=Mathf.Clamp01(alpha);
            for(int j=0;j<4;j++)colors.Add(color);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        float zoom=1;
        internal void Scale(float size)
        {
            zoom=size;
            node.localScale=Vector3.one/size;
        }
        internal void DrawLaunch(List<LaunchArt.Puff> puffs,float mag)
        {
            vertices.Clear();uv.Clear();colors.Clear();indices.Clear();
            foreach(var p in puffs)
                Quad(p.tile,new Vector2(p.x*mag,p.y),p.w*mag,p.h*Mathf.Sqrt(mag),p.angle,SpaceIcons.Palette[p.color],p.alpha);
            mesh.Clear();
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
        }
        internal void ResetTrail(){path.Clear();}
        internal void Sample(Vector2 p)
        {
            if(path.Count>0 && (path[path.Count-1]-p).sqrMagnitude<.16f)return;
            if(path.Count>=36)path.RemoveAt(0);
            path.Add(p);
        }
        internal void Draw(float age,float flight,float wreckRadius=0,int fragments=0,float side=1)
        {
            node.rotation=Quaternion.identity;
            vertices.Clear();uv.Clear();colors.Clear();indices.Clear();
            Vector2 center=node.position;
            float driftTime=Mathf.Max(0,age);
            float fade=Mathf.Clamp01(1-driftTime*2);
            Color tint=guided?ice:gold;
            if(fade>0){
                for(int j=0;j<path.Count;j++){
                    int i=path.Count-1-j;
                    float f=j/36f;
                    Vector2 p=path[i]-center;
                    float drift=(noise[(int)(Mathf.Abs(path[i].x*17+path[i].y*43))%1024]-.5f)*(f*2+driftTime);
                    p+=new Vector2(drift,f*.55f+driftTime);
                    float size=(.34f+f*1.1f+driftTime)*Mathf.Sqrt(zoom);
                    Quad(1,p,size,size*.82f,noise[i]*6,guided?new Color(.72f,.83f,.91f):new Color(.42f,.31f,.24f),.32f*(1-f)*fade);
                    if(j%2==0)Quad(0,p,size*2,size*2,0,tint,.42f*(1-f)*fade);
                }
                for(int i=0;i<24 && path.Count>2;i++){
                    float k=Mathf.Repeat(noise[i]+flight*(1.2f+noise[i+50]),1);
                    int j=path.Count-2-(int)(k*(path.Count-2));
                    Vector2 p=path[j]-center+new Vector2((noise[i+25]-.5f)*3*k,k*.6f);
                    Quad(3,p,.14f+.36f*(1-k),.095f,Mathf.Atan2(path[j+1].y-path[j].y,path[j+1].x-path[j].x)+noise[i]*.6f-.3f,tint,(1-k)*fade);
                }
                Quad(0,Vector2.zero,4*zoom,4*zoom,0,tint,fade);
            }
            if(wreckRadius>0)
            {
                float r=wreckRadius;
                if(age<0)
                {
                    // Plating and engine fragments run behind the main fireball.
                    Vector2 along=new Vector2(.6f*side,.8f),across=new Vector2(-.8f,.6f*side);
                    float progress=Mathf.Clamp01(flight/(float)OrbitalWreck.Duration);
                    for(int i=0;i<fragments;i++){
                        float spread=OrbitalWreck.Spread(i,progress);
                        float lag=OrbitalWreck.Lag(i,progress);
                        float spin=flight*(4+i)+noise[i]*6;
                        float size=r*(.11f+.025f*(i%3));
                        Vector2 shard=across*(r*spread)+along*(r*lag*10);
                        for(int j=10;j>=1;j--){
                            float k=j*.1f;
                            Vector2 tail=shard+along*(r*k*(.72f+.07f*i))-across*(spread*k*.8f);
                            Quad(1,tail,size*(1+k),size,spin+k,new Color(.25f,.19f,.16f),.48f*(1-k));
                            Quad(0,tail,size*2.6f,size*2.6f,0,gold,1-k);
                        }
                        Quad(0,shard,size*5,size*5,0,new Color(1,.28f,.03f),1);
                        Quad(3,shard,size*1.45f,size*.84f,spin,new Color(.31f,.16f,.09f),1);
                        Quad(3,shard-along*size*.32f,size*1.25f,size*.42f,spin,gold,1);
                    }
                    float pulse=1+.09f*Mathf.Sin(flight*37);
                    Quad(0,Vector2.zero,r*2*pulse,r*2*pulse,0,new Color(1,.29f,.04f),1);
                    Quad(1,Vector2.zero,r*.42f,r*.33f,flight*7,gold,1);
                    Quad(2,Vector2.zero,r*.26f,r*.2f,-flight*9,Color.white,1);
                    for(int i=0;i<path.Count;i++){
                        float u=(path.Count-i)/(float)path.Count;
                        Vector2 pos=path[i]-center;
                        float s=r*(.17f+u*.36f);
                        Quad(1,pos,s,s*.78f,noise[i]*6,new Color(.16f,.12f,.11f),.63f*(1-u));
                        Quad(0,pos,s*1.6f,s*1.6f,0,new Color(1,.23f,.02f),1-u*1.6f);
                        Quad(2,pos,s*.48f,s*.43f,0,gold,1-u*2.5f);
                    }
                }
                else
                {
                    Burst(age*.75f,r);
                    for(int i=0;i<3;i++){
                        float t=age-.13f*(i+1);
                        if(t>0 && t<.86f) Burst(t,r*(.32f+i*.12f));
                    }
                    for(int i=0;i<52;i++){
                        float u=age/(1.1f+noise[230+i]*1.3f);
                        if(u>=1)continue;
                        Vector2 pos=Dir(i*2.4f)*r*u*(.5f+noise[90+i]);
                        pos.y+=r*3*u*(1-u);
                        Quad(0,pos,1.8f,1.8f,0,gold,1-u);
                        Quad(3,pos,.55f,.29f,i+u*12,new Color(.28f,.14f,.07f),1-u);
                    }
                }
            }
            else if(age>=0)Burst(age,StrikePath.Radius(guided));
            mesh.Clear();
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
        }
        void Burst(float t,float radius)
        {
            float f=Mathf.Clamp01(t/.54f),front=radius*(1-(1-f)*(1-f));
            Vector2 origin=Vector2.zero;
            Quad(0,origin,3*radius,3*radius,0,gold,1-t*1.65f);
            for(int i=0;i<88 && f<1;i++){
                float a=i*.0714f;
                Vector2 d=Dir(a);
                Quad(3,d*(front+noise[i]*.18f),front*.081f,.14f+.33f*(1-f),a+1.571f,
                    new Color(1,.91f,.68f),(1-f)*(.5f+noise[i]));
            }
            for(int i=0;i<40;i++){
                float a=i*2.4f;
                float u=Mathf.Clamp01(t/(.81f+noise[i]*.76f));
                Vector2 p=Dir(a)*(radius*(.29f+.52f*noise[i+50])*(1-(1-u)*(1-u)));
                p.y+=u*u*(1+noise[i+80]*3);
                float size=(1+noise[i+120]*2.8f)*(.45f+u);
                Quad(1,p,size,size*.84f,a+u,new Color(.44f,.33f,.25f),.88f*(1-u));
            }
            for(int i=0;i<32;i++){
                float a=i*2.4f;
                float u=Mathf.Clamp01(t/(.84f+noise[i+190]*.8f));
                Vector2 p=Dir(a)*(radius*(.09f+.36f*noise[i+230])*Mathf.Sqrt(u));
                p.y+=u*(2+noise[i+330]*5);
                float size=radius*(.15f+.27f*noise[i+270])*(.35f+Mathf.Sqrt(u));
                Quad(1,p,size,size,a+u,new Color(.27f,.25f,.25f),Mathf.Min(1,2*(1-u)));
            }
            for(int i=0;i<26;i++){
                float a=i*2.4f,u=t/(.32f+noise[i+400]*.54f);
                if(u>=1)continue;
                Vector2 p=Dir(a)*(radius*(.08f+.33f*noise[i+440])*Mathf.Sqrt(u));
                p.y+=u*(1+noise[i+470]*3);
                float size=radius*(.18f+noise[i+500]*.25f)*(.6f+Mathf.Sin(u*3.14f)*.52f);
                Color fire=Color.Lerp(new Color(1,.86f,.27f),new Color(.84f,.16f,.035f),u);
                Quad(1,p,size,size,a+u,fire,(1-u)*2);
                Quad(2,p,size*.61f,size*.61f,0,new Color(1,.96f,.63f),1-u*1.5f);
            }
            for(int i=0;i<74;i++){
                float a=i*2.4f,u=t/(.46f+noise[i+540]*.68f);
                if(u>=1)continue;
                Vector2 p=Dir(a)*radius*(.42f+.67f*noise[i+640])*(1-(1-u)*(1-u));
                p.y+=4*u*(1-u)*(1+noise[i+740]*4);
                bool rock=i%4==0;
                Quad(3,p,rock?.38f:1.9f*(1-u),rock?.31f:.13f,rock?a+u*6:a,
                    rock?new Color(.2f,.14f,.12f):Color.Lerp(Color.white,gold,u*2),Mathf.Min(1,2*(1-u)));
            }
            Quad(0,origin,radius*2,radius*2,0,Color.white,1-t*3.4f);
            Quad(3,origin,radius*2,.34f,0,Color.white,1-t*6);
        }
    }
}
