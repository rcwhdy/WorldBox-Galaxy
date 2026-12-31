using UnityEngine;
using System.Collections.Generic;

namespace Galaxy
{
    internal static class Reentry
    {
        sealed class Fx
        {
            internal SpriteRenderer map;
            internal StrikeParticles particles;
            internal GalaxyView.StrikeView space;
            internal void Dispose()
            {
                space?.Remove();
                particles?.Dispose();
                if(map!=null) Object.Destroy(map.gameObject);
            }
        }
        static readonly Dictionary<OrbitalWreck,Fx> effects=new Dictionary<OrbitalWreck,Fx>();
        internal static void Clear()
        {
            foreach(var f in effects.Values) f.Dispose();
            effects.Clear();
        }
        static Fx Effect(OrbitalWreck w)
        {
            Fx f;
            if(!effects.TryGetValue(w,out f)) effects[w]=f=new Fx();
            return f;
        }
        internal static void Begin(SpaceSave data,Spacecraft c)
        {
            float angle=(float)(c.orbitPhase+GalaxyRuntime.Save.orbitClock*2*Mathf.PI/System.Math.Max(.01,c.orbitPeriod));
            var frame=Quaternion.Euler((float)c.inclination,0,0);
            if(GalaxyView.Active && GalaxyView.Instance!=null)
                frame=Quaternion.Inverse(GalaxyView.Instance.SurfaceRotation(c.homePlanetId))*frame;
            var a=frame*new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            angle+=.92f;
            var b=frame*new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            if(c.kind==SpacecraftKind.Fighter && c.fighterOrbit!=null){
                var orbit=c.fighterOrbit;
                var point=orbit.radial;
                var ahead=orbit.Predict(.92f/orbit.speed);
                var surface=GalaxyView.Active && GalaxyView.Instance!=null?
                    Quaternion.Inverse(GalaxyView.Instance.SurfaceRotation(c.homePlanetId)):Quaternion.identity;
                a=surface*new Vector3(point.X,point.Y,point.Z);
                b=surface*new Vector3(ahead.X,ahead.Y,ahead.Z);
            }
            data.wrecks.Add(new OrbitalWreck{
                planet=c.homePlanetId,kind=c.kind,seed=c.seed,altitude=c.orbitRadius,
                startLon=Mathf.Atan2(a.x,-a.z),startLat=Mathf.Asin(Mathf.Clamp(a.y,-1,1)),
                longitude=Mathf.Atan2(b.x,-b.z),latitude=Mathf.Asin(Mathf.Clamp(b.y,-1,1))
            });
        }
        internal static void DrawSpace(GalaxyView view)
        {
            var data=SpaceRuntime.Data;
            if(data==null) return;
            foreach(var w in data.wrecks){
                if(w.planet!=GalaxyRuntime.LoadedPlanetId)continue;
                var f=Effect(w);
                f.space=view.DrawWreck(w,f.space);
            }
        }
        static Vector2 Site(OrbitalWreck w)
        {
            return new Vector2(Mathf.Clamp((.5f+(float)w.longitude/(2*Mathf.PI))*MapBox.width,0,MapBox.width-1),
                Mathf.Clamp((.5f+(float)w.latitude/Mathf.PI)*MapBox.height,0,MapBox.height-1));
        }
        internal static void Tick(SpaceSave data,string planet,double dt)
        {
            if(dt<=0 || data.wrecks.Count==0)return;
            for(int i=data.wrecks.Count-1;i>=0;i--){
                var w=data.wrecks[i];
                if(w.planet!=planet)continue;
                // Keep the flash visible even when a fast-forward tick crosses impact.
                bool impact=w.Advance(w.impacted?System.Math.Min(dt,.08):dt);
                if(impact) w.age=OrbitalWreck.Duration;
                SpaceRuntime.MarkDirty();
                var site=Site(w);
                if(impact) Impact(site,w);
                if(w.age>=OrbitalWreck.Duration+2.5){
                    Fx old;
                    if(effects.TryGetValue(w,out old))old.Dispose();
                    effects.Remove(w);
                    data.wrecks.RemoveAt(i);
                    continue;
                }
                if(w.age<OrbitalWreck.Duration-2.2) continue;
                var f=Effect(w);
                if(f.map==null){
                    f.particles?.Dispose();
                    f.map=new GameObject("Galaxy reentry").AddComponent<SpriteRenderer>();
                    f.map.sortingLayerName="EffectsTop";
                    f.map.sortingOrder=10006;
                    f.particles=new StrikeParticles(f.map,false,w.seed);
                }
                float age=(float)(w.age-OrbitalWreck.Duration);
                float u=Mathf.Clamp01(1+age/2.2f);
                float dx=site.x<MapBox.width*.5f?1:-1;
                var offset=new Vector2(dx*36,48);
                // Reconstruct the hot trail even after loading mid-descent.
                Vector2 pos=site+offset*(1-u*u);
                f.map.transform.position=new Vector3(pos.x,pos.y,-.35f);
                if(age<=.05f){
                    f.particles.ResetTrail();
                    for(int j=35;j>=0;j--){
                        float t=Mathf.Max(0,u-j*.005f);
                        f.particles.Sample(site+offset*(1-t*t));
                    }
                }
                f.particles.Draw(age,(float)w.age,w.Radius,w.FragmentCount,dx);
            }
        }
        static void Impact(Vector2 site,OrbitalWreck w)
        {
            int r=w.Radius;
            var people=new List<Actor>();
            foreach(var a in World.world.units.getSimpleList())
                if(a!=null && a.isAlive() && a.hasHealth() && (a.current_position-site).sqrMagnitude<r*r)people.Add(a);
            var buildings=new Dictionary<Building,float>();
            int x=Mathf.RoundToInt(site.x),y=Mathf.RoundToInt(site.y);
            for(int i=Mathf.Max(0,x-r);i<=Mathf.Min(MapBox.width-1,x+r);i++)
            for(int j=Mathf.Max(0,y-r);j<=Mathf.Min(MapBox.height-1,y+r);j++){
                float distance=Vector2.Distance(site,new Vector2(i,j));
                if(distance>=r)continue;
                var tile=World.world.GetTile(i,j);
                if(tile==null)continue;
                var b=tile.building;
                float nearest;
                if(b!=null && (!buildings.TryGetValue(b,out nearest)||distance<nearest))buildings[b]=distance;
                if(tile.main_type==null || !tile.main_type.ground || tile.main_type.liquid ||
                    tile.isTemporaryFrozen() || !MapAction.checkTileDamageGaiaCovenant(tile,true))continue;
                int burn=Mathf.Clamp(Mathf.RoundToInt(20*(1-distance/r)),0,15);
                if(burn>tile.burned_stages){
                    tile.setBurnedStage(burn);
                    World.world.burned_layer.setTileDirty(tile);
                }
            }
            foreach(var pair in buildings)
                if(pair.Key!=null && pair.Key.isAlive() && !pair.Key.isRuin())
                    pair.Key.getHit(w.Damage(pair.Value),true,AttackType.Explosion,null,false);
            foreach(var a in people)
                if(a!=null && a.isAlive() && a.hasHealth())
                    a.getHit(w.Damage((a.current_position-site).magnitude),true,AttackType.Explosion,null,false);
            if(!GalaxyView.Active && World.world._shake_timer<=0 && World.world.move_camera!=null){
                var cam=World.world.move_camera.main_camera;
                if(cam==null)return;
                var p=cam.WorldToViewportPoint(site);
                if(p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1)
                    World.world.startShake(.33f,.004f*r,.27f,true,true);
            }
        }
    }
    public partial class GalaxyView
    {
        Material wreckHeat;
        internal Quaternion SurfaceRotation(string planet)
        {
            var home=FindPlanetView(planet);
            return home==null?Quaternion.identity:home.go.transform.localRotation;
        }
        static Vector3 WreckDirection(float lon,float lat)
        {
            return new Vector3(Mathf.Cos(lat)*Mathf.Sin(lon),Mathf.Sin(lat),-Mathf.Cos(lat)*Mathf.Cos(lon));
        }
        internal StrikeView DrawWreck(OrbitalWreck w,StrikeView v)
        {
            var home=FindPlanetView(w.planet);
            if(home==null || _root==null || _camera==null)return v;
            if(v==null || v.root==null){
                StrikeAssets();
                v=new StrikeView{root=new GameObject("Reentry "+w.kind)};
                v.root.transform.SetParent(_root.transform,false);
                v.trail=StrikeLine(v.root,40,10);
                v.core=StrikeLine(v.root,40,11);
                v.ring=StrikeLine(v.root,64,12);
                v.ring.loop=true;
                v.head=StrikeLight(v.root);
                v.hot=StrikeLight(v.root);
                v.muzzle=StrikeLight(v.root);
                v.projectile=new GameObject("Tumbling wreck").transform;
                v.projectile.SetParent(v.root.transform,false);
                if(wreckHeat==null) wreckHeat=CraftMaterial(new Color(1,.31f,.055f));
                var heat=wreckHeat;
                if(!FitHull(v.projectile.gameObject,w.kind,heat)){
                    Part(v.projectile.gameObject,PrimitiveType.Cube,Vector3.zero,new Vector3(.34f,.08f,.15f),heat);
                    Part(v.projectile.gameObject,PrimitiveType.Cube,Vector3.zero,new Vector3(.11f,.12f,.42f),heat);
                }
                v.debris=new Transform[w.FragmentCount];
                v.streaks=new LineRenderer[w.FragmentCount];
                v.embers=new SpriteRenderer[w.FragmentCount];
                for(int i=0;i<w.FragmentCount;i++){
                    v.debris[i]=Part(v.root,PrimitiveType.Cube,Vector3.zero,Vector3.one,heat).transform;
                    v.streaks[i]=StrikeLine(v.root,14,10);
                    v.embers[i]=StrikeLight(v.root);
                }
                SetLayer(v.root);
            }
            v.root.transform.localPosition=home.go.transform.localPosition;
            v.root.transform.localRotation=home.go.transform.localRotation;
            float r=home.data.visualRadius;
            var start=WreckDirection((float)w.startLon,(float)w.startLat);
            var end=WreckDirection((float)w.longitude,(float)w.latitude);
            float age=(float)(w.age-OrbitalWreck.Duration);
            float u=Mathf.Clamp01((float)(w.age/OrbitalWreck.Duration));
            float size=r*w.Radius*.007f;
            float fade=Mathf.Clamp01(1-age*1.6f);
            var fire=new Color(1,.30f,.035f);
            v.trail.enabled=v.core.enabled=fade>0;
            v.trail.startWidth=size*1.28f*fade;
            v.core.startWidth=size*.41f*fade;
            v.trail.endWidth=v.core.endWidth=0;
            v.trail.startColor=fire;
            v.core.startColor=Color.white;
            v.trail.endColor=v.core.endColor=new Color(.48f,.12f,.03f,0);
            Vector3 head=Vector3.zero;
            for(int j=0;j<40;j++){
                float t=Mathf.Max(0,u-j*.010f);
                Vector3 p=Vector3.Slerp(start,end,t)*r*Mathf.Lerp((float)w.altitude,1.014f,t*t);
                if(j==0)head=p;
                v.trail.SetPosition(j,p);
                v.core.SetPosition(j,p);
            }
            Vector3 normal=Vector3.Cross(start,end).normalized;
            for(int i=0;i<v.debris.Length;i++){
                float phase=(w.seed&255)*.17f+i*2.4f;
                float f=Mathf.Clamp01((u-.035f-.045f*i)*14)*Mathf.Clamp01(1-age*4);
                var shard=v.debris[i];
                var trail=v.streaks[i];
                shard.gameObject.SetActive(f>0);
                trail.enabled=f>0;
                if(f<=0){v.embers[i].enabled=false;continue;}
                float width=size*(.4f+.09f*(i%3));
                for(int j=0;j<14;j++){
                    float t=Mathf.Max(0,u-j*.011f);
                    float q=t-OrbitalWreck.Lag(i,t);
                    float spread=OrbitalWreck.Spread(i,t);
                    var dir=(Vector3.Slerp(start,end,q)+normal*(spread*.17f)).normalized;
                    var point=dir*r*Mathf.Lerp((float)w.altitude,1.016f,q*q);
                    if(j==0)shard.localPosition=point;
                    trail.SetPosition(j,point);
                }
                shard.localRotation=Quaternion.Euler(u*(650+87*i),u*740+phase*67,-u*520);
                shard.localScale=new Vector3(1.7f,.64f,.87f)*width*f;
                trail.startWidth=width*f;
                trail.endWidth=0;
                trail.startColor=new Color(1,.73f,.24f,f);
                trail.endColor=new Color(.95f,.16f,.03f,0);
                Flare(v.embers[i],shard.localPosition,fire,width*5,f*(.8f+.19f*Mathf.Sin(78*u+phase)));
            }
            v.projectile.gameObject.SetActive(age<0);
            v.projectile.localPosition=head;
            v.projectile.localScale=Vector3.one*Mathf.Min(.65f,size*3);
            v.projectile.localRotation=Quaternion.Euler(670*u,451*u,870*u);
            float flash=age<0?.68f+.23f*Mathf.Sin(96*u):Mathf.Clamp01(1-age*1.33f);
            Flare(v.head,head,fire,size*(age<0?6:18),flash);
            Flare(v.hot,head,Color.white,size*(age<0?2:9),flash);
            Flare(v.muzzle,start*r*(float)w.altitude,fire,size*11,1-u*9);
            v.ring.enabled=age>=0 && age<1.35f;
            if(v.ring.enabled){
                float k=age/1.35f;
                float a=.037f*w.Radius*Mathf.Sqrt(k);
                var rot=Quaternion.FromToRotation(Vector3.forward,end);
                for(int i=0;i<64;i++){
                    float theta=i*Mathf.PI/32;
                    v.ring.SetPosition(i,rot*new Vector3(Mathf.Cos(theta)*Mathf.Sin(a),
                        Mathf.Sin(theta)*Mathf.Sin(a),Mathf.Cos(a))*r*1.018f);
                }
                v.ring.startColor=v.ring.endColor=new Color(1,.78f,.32f,1-k);
                v.ring.startWidth=v.ring.endWidth=size*.54f*(1-k);
            }
            return v;
        }
    }
}
