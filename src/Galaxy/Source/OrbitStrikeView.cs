using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView
    {
        internal sealed class StrikeView
        {
            internal GameObject root;
            internal LineRenderer trail,core,ring;
            internal SpriteRenderer muzzle,head,hot;
            internal Vector3 origin,axis,port;
            internal Transform projectile;
            internal Transform[] debris;
            internal LineRenderer[] streaks;
            internal SpriteRenderer[] embers;
            internal void Remove(){if(root!=null)Object.Destroy(root);}
        }

        Sprite strikeGlow;
        Material strikeLine;
        void StrikeAssets()
        {
            if(strikeGlow==null){
                var tex=Own(new Texture2D(49,49,TextureFormat.RGBA32,false));
                tex.wrapMode=TextureWrapMode.Clamp;
                for(int i=-24;i<=24;i++)for(int j=-24;j<=24;j++){
                    float r=Mathf.Sqrt(i*i+j*j)/24;
                    float f=Mathf.Max(0,1-r);
                    float rays=Mathf.Exp(-1.3f*Mathf.Min(Mathf.Abs(i),Mathf.Abs(j)));
                    tex.SetPixel(i+24,j+24,new Color(1,1,1,Mathf.Clamp01(f*f*f+.55f*rays*f)));
                }
                tex.Apply(false,true);
                strikeGlow=Own(Sprite.Create(tex,new Rect(0,0,49,49),new Vector2(.5f,.5f),49));
            }
            if(strikeLine==null)strikeLine=Own(new Material(Shader.Find("Sprites/Default")));
        }
        LineRenderer StrikeLine(GameObject parent,int count,int order)
        {
            var line=new GameObject("Arc").AddComponent<LineRenderer>();
            line.transform.SetParent(parent.transform,false);
            line.sharedMaterial=strikeLine;
            line.useWorldSpace=false;
            line.positionCount=count;
            line.sortingOrder=order;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;
            return line;
        }
        SpriteRenderer StrikeLight(GameObject parent)
        {
            var light=new GameObject("Flare").AddComponent<SpriteRenderer>();
            light.transform.SetParent(parent.transform,false);
            light.sprite=strikeGlow;
            light.sortingOrder=14;
            return light;
        }
        void Flare(SpriteRenderer light,Vector3 pos,Color color,float size,float alpha)
        {
            light.enabled=alpha>0;
            if(!light.enabled)return;
            light.transform.localPosition=pos;
            light.transform.rotation=_camera.transform.rotation;
            light.transform.localScale=Vector3.one*size;
            color.a=Mathf.Clamp01(alpha);
            light.color=color;
        }
        static Quaternion WeaponPose(Vector3 direction,bool missile)
        {
            var up=Mathf.Abs(direction.normalized.y)>.98f?Vector3.right:Vector3.up;
            return Quaternion.LookRotation(direction,up)*Quaternion.AngleAxis(missile?26:-28,Vector3.forward);
        }
        static Quaternion BorePose(Vector3 aim,bool missile,Vector3 socket)
        {
            // In barrel coordinates the target lies on (socket.x, socket.y, z).
            // Rotate that vector onto the target without changing the roll reference.
            float z=Mathf.Sqrt(Mathf.Max(0,aim.sqrMagnitude-socket.x*socket.x-socket.y*socket.y));
            return WeaponPose(aim,missile)*Quaternion.FromToRotation(
                new Vector3(socket.x,socket.y,z),Vector3.forward);
        }
        static Vector3 StrikeArc(StrikeView v,Vector3 end,float f,float r)
        {
            Vector3 start=v.origin,impact=end*(r*1.022f);
            // A visible target gets a direct shot. For a target beyond the
            // horizon blend into a descending great-circle track after exit.
            float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01((f-.05f)/.23f));
            Vector3 direct=Vector3.Lerp(start,impact,f);
            if(Vector3.Dot(start,end)<r*1.022f){
                var dir=Vector3.Slerp(start.normalized,end,f).normalized;
                var arc=dir*Mathf.Lerp(start.magnitude,r*1.022f,f);
                direct=Vector3.Lerp(direct,arc,Mathf.SmoothStep(0,1,f/.19f));
            }
            var exit=start+v.axis*(Vector3.Distance(start,impact)*f);
            var point=Vector3.Lerp(exit,direct,blend);
            return point.sqrMagnitude<r*r*1.044484f ? point.normalized*(r*1.022f) : point;
        }
        internal StrikeView DrawStrike(StrikeView v,Spacecraft craft,double launch,int tube,Vector2 target,
            bool missile,float progress,float age)
        {
            var home=FindPlanetView(craft.homePlanetId);
            if(home==null || _camera==null || _root==null)return v;
            Vector3 center=home.go.transform.localPosition;
            float r=home.data.visualRadius;
            Vector3 gun;
            if(!TryGetCraftPosition(craft,_save.orbitClock,_save.galaxyClock,out gun))return v;
            gun-=center;
            float lon=((target.x+.5f)/Mathf.Max(1,MapBox.width)-.5f)*Mathf.PI*2;
            float lat=((target.y+.5f)/Mathf.Max(1,MapBox.height)-.5f)*Mathf.PI;
            var end=home.go.transform.localRotation*new Vector3(Mathf.Cos(lat)*Mathf.Sin(lon),
                Mathf.Sin(lat),-Mathf.Cos(lat)*Mathf.Cos(lon));
            CraftView platform=null;
            foreach(var candidate in _craftViews)
                if(candidate.data==craft){platform=candidate;break;}
            if(platform==null || platform.go==null)return v;
            // Model sockets face +Z. Track the actual rotating surface point
            // throughout the shot, independently of the projectile's launch pose.
            var aim=end*(r*1.022f)-gun;
            Vector3 port=Vector3.zero;
            Hull hull;
            if(hulls.TryGetValue(platform.hull,out hull) && hull.ports!=null)
                port=hull.ports[tube%hull.ports.Length];
            var rotation=BorePose(aim,missile,port*platform.go.transform.localScale.x);
            if(progress<1){
                platform.lastAim=_save.orbitClock;
                var tr=platform.go.transform;
                tr.localRotation=progress<-.06f?Quaternion.RotateTowards(tr.localRotation,rotation,
                    Config.paused?0:Time.unscaledDeltaTime*270):rotation;
            }
            if(progress<0)return v;
            if(v==null || v.root==null){
                Vector3 origin;
                if(!TryGetCraftPosition(craft,launch,_save.galaxyClock,out origin))return v;
                StrikeAssets();
                v=new StrikeView{root=new GameObject("OrbitFire_"+craft.id),origin=origin-center};
                v.root.transform.SetParent(_root.transform,false);
                v.trail=StrikeLine(v.root,28,11);
                v.core=StrikeLine(v.root,28,12);
                v.ring=StrikeLine(v.root,48,13);
                v.ring.loop=true;
                v.muzzle=StrikeLight(v.root);v.head=StrikeLight(v.root);v.hot=StrikeLight(v.root);
                v.port=port;
                if(progress<.16f){
                    // Use the actual on-screen muzzle, including scale and tube offset.
                    v.origin=_root.transform.InverseTransformPoint(platform.go.transform.TransformPoint(v.port))-center;
                    v.axis=platform.go.transform.localRotation*Vector3.forward;
                }else{
                    var pose=BorePose(end*(r*1.022f)-v.origin,missile,v.port*platform.go.transform.localScale.x);
                    v.origin+=pose*v.port*platform.go.transform.localScale.x;
                    v.axis=pose*Vector3.forward;
                }
                var body=new GameObject("Payload");
                v.projectile=body.transform;
                v.projectile.SetParent(v.root.transform,false);
                FitHull(body,missile?"FlightMissile":"FlightShell",platform.body);
                SetLayer(v.root);
            }
            v.root.transform.localPosition=center;
            float size=Mathf.Clamp(Vector3.Distance(_camera.transform.position,v.root.transform.position)*.0028f,r*.018f,r*.12f);
            Color tint=missile?new Color(.2f,.82f,1):new Color(1,.52f,.105f);
            float fade=Mathf.Clamp01(1-age*4);
            Vector3 outlet=gun+platform.go.transform.localRotation*v.port*platform.go.transform.localScale.x;
            Flare(v.muzzle,outlet,tint,size*23,1-progress*4);
            Vector3 point=StrikeArc(v,end,progress,r);
            v.projectile.gameObject.SetActive(progress<1);
            var forward=(StrikeArc(v,end,Mathf.Min(1,progress+.004f),r)-point).normalized;
            if(forward.sqrMagnitude>.1f)v.projectile.localRotation=Quaternion.FromToRotation(Vector3.forward,forward);
            v.projectile.localScale=platform.go.transform.localScale;
            v.projectile.localPosition=point+forward*(missile?.085f:.042f)*platform.go.transform.localScale.x;
            v.trail.enabled=v.core.enabled=fade>0;
            if(fade>0){
                v.trail.startWidth=size*2.3f;v.trail.endWidth=size*.24f;
                v.core.startWidth=size*.76f;v.core.endWidth=size*.08f;
                v.trail.startColor=new Color(tint.r,tint.g,tint.b,.8f*fade);
                v.core.startColor=new Color(1,1,1,fade);
                v.trail.endColor=v.core.endColor=new Color(tint.r,tint.g,tint.b,0);
                for(int i=0;i<28;i++){
                    float f=progress-Mathf.Min(progress,.51f)*i/27;
                    var p=StrikeArc(v,end,f,r);
                    v.trail.SetPosition(i,p);v.core.SetPosition(i,p);
                }
            }
            bool impact=progress>=1;
            float flash=impact?1-age*1.6f:1;
            Flare(v.head,point,impact?new Color(1,.49f,.12f):tint,impact?r*.96f+size*9:size*13,flash);
            Flare(v.hot,point,Color.white,impact?r*.45f+size*5:size*5,flash);
            v.ring.enabled=impact && age<.8f;
            if(v.ring.enabled){
                float t=age/.8f;
                var rot=Quaternion.FromToRotation(Vector3.forward,end);
                float angle=.32f*Mathf.Sqrt(t);
                for(int i=0;i<48;i++){
                    float a=i*Mathf.PI/24;
                    v.ring.SetPosition(i,rot*new Vector3(Mathf.Cos(a)*Mathf.Sin(angle),
                        Mathf.Sin(a)*Mathf.Sin(angle),Mathf.Cos(angle))*r*1.032f);
                }
                v.ring.startColor=v.ring.endColor=new Color(1,.7f,.32f,1-t);
                v.ring.startWidth=v.ring.endWidth=size*(1-t*.8f);
            }
            return v;
        }
    }
}
