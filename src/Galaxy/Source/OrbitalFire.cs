using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    internal static class OrbitalFire
    {
        sealed class Shot
        {
            public Spacecraft platform;
            public Kingdom owner, enemy;
            public Actor target;
            public City city;
            public Building building;
            public long id;
            public bool missile;
            public double age;
            public StrikePath path;
            public GalaxyView.StrikeView space;
            public double launchClock,aimDelay;
            public int tube;
            public StrikeParticles particles;
            public LineRenderer wake;
            public List<Vector3> points;
            public Vector2 aim;
            public SpriteRenderer fx, trail;
        }
        static readonly List<Shot> shots=new List<Shot>();
        static Sprite shell,rocket,tracer;

        // A shared pixel plume stays deterministic under pause and fast-forward.
        static Sprite Tracer()
        {
            var tex=new Texture2D(21,120,TextureFormat.RGBA32,false);
            tex.filterMode=FilterMode.Point;
            tex.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<120;y++) for(int x=-10;x<=10;x++){
                int w=Mathf.Abs(x);
                float f=1-y/119f;
                float halo=Mathf.Clamp01(1-w/(3+7*f));
                Color c=new Color(1,.29f,.035f,.55f*f*halo*halo);
                if(w==0) c=new Color(1,.47f+.53f*f,.1f+.77f*f,Mathf.Min(1,2*f));
                else if(w==1 && y<80)c=new Color(1,.55f,.08f,1-y/80f);
                else if(w==2 && y<32)c=new Color(1,.32f,.04f,.85f-y/40f);
                else if(w>=3 && w<=7 && (y+13*x+210)%37<3)c=new Color(1,.76f,.32f,.9f*f);
                tex.SetPixel(x+10,y,c);
            }
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,21,120),new Vector2(.5f,0),8);
        }

        static Material exhaust;
        static void AddWake(Shot s)
        {
            if(exhaust==null)exhaust=new Material(Shader.Find("Sprites/Default"));
            var line=s.wake=new GameObject("MissileWake").AddComponent<LineRenderer>();
            line.transform.SetParent(s.fx.transform,false);
            line.sharedMaterial=exhaust;
            line.useWorldSpace=true;
            line.sortingLayerName=s.fx.sortingLayerName;
            line.sortingOrder=s.fx.sortingOrder-1;
            line.startWidth=.48f;line.endWidth=.04f;
            line.numCornerVertices=2;
            line.endColor=new Color(.16f,.54f,1,0);
            line.positionCount=0;
            s.points=new List<Vector3>(32);
        }
        static void Trail(Shot s,float length,float fade)
        {
            if(s.missile){
                var line=s.wake;
                line.startWidth=.48f*s.fx.transform.localScale.x;
                line.endWidth=.04f*s.fx.transform.localScale.x;
                line.startColor=new Color(.65f,.94f,1,Mathf.Clamp01(1-2*fade));
                if(fade>0)return;
                line.positionCount=s.points.Count+1;
                line.SetPosition(0,s.fx.transform.position);
                for(int i=0;i<s.points.Count;i++)
                    line.SetPosition(i+1,s.points[s.points.Count-1-i]);
                return;
            }
            if(s.trail==null)return;
            var tr=s.trail.transform;
            tr.rotation=Quaternion.Euler(0,0,90+(float)s.path.heading*Mathf.Rad2Deg);
            float scale=s.fx.transform.localScale.x;
            tr.localScale=new Vector3(scale,length*scale,1)/scale;
            tr.position=s.fx.transform.position+tr.up*((.65f+fade*4)*scale);
            s.trail.color=new Color(1,1,1,Mathf.Clamp01(1-2*fade));
        }
        static Sprite Art(bool missile)
        {
            var tex=new Texture2D(13,25,TextureFormat.RGBA32,false);
            tex.filterMode=FilterMode.Point;
            for(int y=0;y<25;y++) for(int x=-6;x<=6;x++){
                int w=Mathf.Abs(x),r=x*x+(y-12)*(y-12);
                Color c=Color.clear;
                if(!missile){
                    if(y<=9 && w<=(y<2?1:2))
                        c=w==0?Color.white:w==1?new Color(1,.84f,.3f):new Color(1,.36f,.06f);
                    else if(r<55 || y<10) c=new Color(1,.44f,.05f,.32f*Mathf.Clamp01(1-w/6f));
                }else if(y<9 && w<=1){
                    c=y<2?new Color(1,.38f,.15f):w==0?Color.white:Color.gray;
                }else if(missile && y>=6 && y<10 && w<=2) c=Color.cyan;
                else if(w==0 && y>=9) c=new Color(1,.68f,.31f,(25-y)/16f);
                tex.SetPixel(x+6,y,c);
            }
            tex.Apply(false,true);
            return Sprite.Create(tex,new Rect(0,0,13,25),new Vector2(.5f,0f),6);
        }
        internal static void Clear()
        {
            foreach(var s in shots){s.space?.Remove();s.particles.Dispose();if(s.fx!=null) Object.Destroy(s.fx.gameObject);}
            shots.Clear();
            Reentry.Clear();
        }
        internal static bool Guided(Spacecraft c,SpaceProgram p)
        {
            return c.kind==SpacecraftKind.Missile || (c.kind==SpacecraftKind.Satellite && SpaceTech.Stage(p)>=5);
        }
        internal static bool Ready(Spacecraft c,SpaceProgram p)
        {
            return p!=null && p.active && c.ownerKey==p.key && c.homePlanetId==p.planetId &&
                (SpacecraftKind.Weapon(c.kind) || (c.kind==SpacecraftKind.Satellite && SpaceTech.Stage(p)>=4)) && c.phase==SpacecraftPhase.InOrbit &&
                c.launchSucceeded;
        }
        internal static bool Hostile(Kingdom k,Kingdom e)
        {
            return k!=null && e!=null && k!=e && k.isAlive() && e.isAlive() &&
                World.world.wars.getWar(k,e,false)!=null && !k.isInWarOnSameSide(e);
        }
        static bool Soldier(Actor a,Kingdom e)
        {
            return a!=null && a.kingdom==e && a.isAlive() && a.isWarrior() && a.hasHealth() && !a.isFlying() && VehicleUnits.Identify(a)?.kind!=3;
        }
        static void ShellImpact(Shot s,int radius)
        {
            int x=Mathf.RoundToInt(s.aim.x), y=Mathf.RoundToInt(s.aim.y);
            var hits=new Dictionary<Building,float>();
            for(int dx=-radius;dx<=radius;dx++)
            for(int dy=-radius;dy<=radius;dy++){
                float distance=Vector2.Distance(s.aim,new Vector2(x+dx,y+dy));
                if(distance>radius)continue;
                var tile=World.world.GetTile(x+dx,y+dy);
                if(tile==null)continue;
                var b=tile.building;
                if(b!=null){
                    float nearest;
                    if(!hits.TryGetValue(b,out nearest) || distance<nearest)hits[b]=distance;
                }
                int burn=StrikePath.Scorch(dx,dy,(int)s.id ^ (x*7919+y*37),s.missile);
                if(burn==0 || tile.main_type==null || !tile.main_type.ground ||
                   tile.main_type.liquid || tile.isTemporaryFrozen() ||
                   !MapAction.checkTileDamageGaiaCovenant(tile,true))continue;
                // Changing the terrain under a building can bypass its hit points.
                if(burn==15 && b==null){
                    if(tile.main_type==TileLibrary.soil_high)MapAction.terraformMain(tile,TileLibrary.soil_low);
                    else if(tile.main_type==TileLibrary.soil_low)MapAction.terraformMain(tile,TileLibrary.sand);
                }
                if(tile.burned_stages<burn){
                    tile.setBurnedStage(burn);
                    World.world.burned_layer.setTileDirty(tile);
                }
            }
            foreach(var hit in hits){
                var b=hit.Key;
                if(b!=null && b.isAlive() && !b.isRuin() && Hostile(s.owner,b.kingdom))
                    b.getHit((s.missile?360f:260f)*(1-.7f*hit.Value/radius),true,AttackType.Explosion,null,false);
            }
        }

        static bool Advance(Shot s,double dt)
        {
            if(s.fx==null) return false;
            var camera=World.world.move_camera.main_camera;
            float magnify=MapBox.isRenderMiniMap() && camera!=null?Mathf.Clamp(camera.orthographicSize/43f,2,9):1;
            s.fx.transform.localScale=Vector3.one*magnify;
            s.particles.Scale(magnify);
            if(s.path.hit){
                s.age+=dt;
                if(s.age>=1.65)return false;
                Trail(s,1,Mathf.Min(1,(float)s.age/.6f));
                s.particles.Draw((float)s.age,(float)s.path.elapsed);
                return true;
            }
            var a=s.target;
            var p=SpaceRuntime.FindProgram(s.platform.ownerKey);
            if(!Ready(s.platform,p) || !SpaceRuntime.Data.craft.Contains(s.platform) ||
               p.kingdomId!=s.owner.id || !Hostile(s.owner,s.enemy)) return false;
            bool live=Soldier(a,s.enemy) && a.id==s.id;
            if(s.city!=null){
                if(!CityTarget(s.city,s.building,s.enemy) || s.building.id!=s.id)return false;
            }else if(s.missile && !live)return false;
            if(s.aimDelay>0){
                s.aimDelay-=dt;
                if(s.aimDelay>0)return true;
                dt=-s.aimDelay;
                s.aimDelay=0;
                s.launchClock=GalaxyRuntime.Save.orbitClock;
                s.fx.enabled=true;
                if(s.trail!=null)s.trail.enabled=true;
            }
            var path=s.path;
            var goal=s.missile && live?a.current_position:s.aim;
            while(dt>0 && !path.hit){
                if(path.elapsed>=5)return false;
                double step=System.Math.Min(dt,1.0/60);
                if(s.missile){
                    var point=new Vector3((float)path.x,(float)path.y,-.3f);
                    var pts=s.points;
                    if(pts.Count==0 || (point-pts[pts.Count-1]).sqrMagnitude>=.25f){
                        if(pts.Count>=22)pts.RemoveAt(0);
                        pts.Add(point);
                    }
                }
                s.particles.Sample(new Vector2((float)path.x,(float)path.y));
                path.Step(step,goal.x,goal.y);
                dt-=step;
            }
            s.fx.transform.position=new Vector3((float)path.x,(float)path.y,-.3f);
            if(!path.hit){
                s.fx.transform.rotation=Quaternion.Euler(0,0,90+(float)path.heading*Mathf.Rad2Deg);
                s.particles.Draw(-1,(float)path.elapsed);
                Trail(s,Mathf.Min(1,(float)(path.elapsed*path.Speed)/(15*magnify)),0);
                return true;
            }
            s.aim=new Vector2((float)path.x,(float)path.y);
            // Use the native camera rig without replacing a stronger ongoing shake.
            if(!GalaxyView.Active && World.world._shake_timer<=0f){
                var cam=World.world.move_camera.main_camera;
                if(cam!=null){
                    var hit=cam.WorldToViewportPoint(s.fx.transform.position);
                    if(hit.x>=0 && hit.x<=1 && hit.y>=0 && hit.y<=1)
                        World.world.startShake(.16f,.018f,.14f,true,true);
                }
            }
            s.fx.enabled=false;
            s.fx.transform.rotation=Quaternion.identity;
            s.age=0;
            int radius=StrikePath.Radius(s.missile);
            s.particles.Draw(0,(float)path.elapsed);
            Trail(s,1,0);
            ShellImpact(s,radius);
            var victims=new HashSet<Actor>();
            foreach(Kingdom enemy in World.world.kingdoms){
                if(!Hostile(s.owner,enemy)) continue;
                foreach(var unit in enemy.units)
                    if(Soldier(unit,enemy) && (unit.current_position-s.aim).sqrMagnitude<=radius*radius)
                        victims.Add(unit);
            }
            if(live)victims.Add(a);
            foreach(var unit in victims){
                float distance=(unit.current_position-s.aim).magnitude;
                if(distance<=radius && Soldier(unit,unit.kingdom) && Hostile(s.owner,unit.kingdom))
                    unit.getHit((s.missile?360:260)*(1-.7f*distance/radius),true,AttackType.Explosion,null,false);
            }
            return true;
        }
        internal static void DrawSpace(GalaxyView view)
        {
            foreach(var s in shots){
                Vector2 target=s.missile && !s.path.hit && s.target!=null?s.target.current_position:s.aim;
                float elapsed=(float)s.path.elapsed;
                float remaining=s.missile?Vector2.Distance(target,new Vector2((float)s.path.x,(float)s.path.y))/(float)s.path.Speed:1.5f-elapsed;
                float f=s.path.hit?1:Mathf.Clamp01(elapsed/Mathf.Max(.001f,elapsed+remaining));
                s.space=view.DrawStrike(s.space,s.platform,s.launchClock,s.tube,target,s.missile,s.aimDelay>0?-(float)s.aimDelay:f,(float)s.age);
            }
        }
        internal static void Tick(string planet,double dt)
        {
            if(dt<=0) return;
            for(int i=shots.Count-1;i>=0;i--){
                var s=shots[i];
                if(Advance(s,dt)) continue;
                if(s.fx!=null) Object.Destroy(s.fx.gameObject);
                s.space?.Remove();s.particles.Dispose();
                shots.RemoveAt(i);
            }
            foreach(var c in SpaceRuntime.Data.craft){
                if(c==null || c.homePlanetId!=planet || !SpacecraftKind.Weapon(c.kind))continue;
                c.weaponDelay-=dt;
                if(c.weaponDelay>0)continue;
                var owner=SpaceRuntime.FindProgram(c.ownerKey);
                c.weaponDelay=Ready(c,owner)?Fire(c,owner):2;
            }
            foreach(var p in SpaceRuntime.Data.programs){
                if(p==null || !p.active || p.planetId!=planet || SpaceTech.Stage(p)<4)continue;
                p.fireDelay-=dt;
                if(p.fireDelay>0)continue;
                p.fireDelay=2;
                foreach(var c in SpaceRuntime.Data.craft){
                    if(c==null || c.kind!=SpacecraftKind.Satellite || !Ready(c,p))continue;
                    p.fireDelay=Fire(c,p);
                    break;
                }
            }
        }
        static bool CapturingHomeCity(Actor unit,Kingdom defender,Kingdom enemy)
        {
            // Match SimObjectsZones.addUnit and require current capture points.
            var city=unit.current_tile?.zone_city;
            return city!=null && city.kingdom==defender && unit.profession_asset!=null &&
                unit.profession_asset.can_capture && !unit.isInsideSomething() &&
                unit.isKingdomCiv() && enemy.isEnemy(defender) && city.isGettingCapturedBy(enemy);
        }

        static bool CityTarget(City city,Building building,Kingdom enemy)
        {
            return city.isAlive() && city.kingdom==enemy && building!=null && building.isAlive() &&
                !building.isRuin() && building.kingdom==enemy && building.current_tile!=null &&
                building.current_tile.zone_city==city;
        }

        static bool Warrior(Actor a,Kingdom owner)
        {
            return a!=null && a.kingdom==owner && a.isAlive() && a.isWarrior() && a.hasHealth();
        }

        static double Fire(Spacecraft platform,SpaceProgram p)
        {
                var k=World.world.kingdoms.get(p.kingdomId);
                if(k==null || !k.isAlive() || !k.hasEnemies())return 2;
                var engaged=new HashSet<Actor>();
                foreach(var ally in k.units)
                    if(Warrior(ally,k) && ally.has_attack_target && ally.attack_target is Actor foe)
                        engaged.Add(foe);

                var groups=new Dictionary<Army,StrikePath.Tier>();
                var candidates=new List<KeyValuePair<Actor,StrikePath.Tier>>();
                bool hasMilitary=false;
                foreach(Kingdom enemy in World.world.kingdoms){
                    if(!Hostile(k,enemy))continue;
                    foreach(var a in enemy.units){
                        if(!Warrior(a,enemy))continue;
                        hasMilitary=true;
                        bool fighting=engaged.Contains(a) ||
                            (a.has_attack_target && Warrior(a.attack_target as Actor,k));
                        var tier=StrikePath.Classify(CapturingHomeCity(a,k,enemy),fighting);
                        if(a.army!=null && a.army.isAlive()){
                            StrikePath.Tier prior;
                            if(!groups.TryGetValue(a.army,out prior) || tier>prior)groups[a.army]=tier;
                        }
                        if(Soldier(a,enemy))candidates.Add(new KeyValuePair<Actor,StrikePath.Tier>(a,tier));
                    }
                }
                Actor target=null;
                City city=null;
                Building building=null;
                long best=-1;
                int ties=0;
                foreach(var candidate in candidates){
                    var a=candidate.Key;
                    StrikePath.Tier tier;
                    if(a.army==null || !groups.TryGetValue(a.army,out tier))tier=candidate.Value;
                    long score=StrikePath.Priority(a.getHealth(),VehicleUnits.Identify(a)?.kind==2,tier);
                    if(score<best)continue;
                    if(score>best){best=score;ties=0;}
                    if(Random.Range(0,++ties)==0)target=a;
                }
                // Airborne troops still count as military even when a surface
                // weapon cannot hit them. Do not redirect such shots to a city.
                if(target==null){
                    if(hasMilitary)return 2;
                    int count=0;
                    foreach(Kingdom enemy in World.world.kingdoms){
                        if(!Hostile(k,enemy))continue;
                        foreach(var town in enemy.cities){
                            if(town==null || !town.isAlive() || town.kingdom!=enemy)continue;
                            Building anchor=null;
                            foreach(var b in town.buildings){
                                if(!CityTarget(town,b,enemy))continue;
                                if(b.asset.type=="type_hall"){anchor=b;break;}
                                if(anchor==null || b.asset.type=="type_bonfire")anchor=b;
                            }
                            if(anchor!=null && Random.Range(0,++count)==0){city=town;building=anchor;}
                        }
                    }
                    if(building==null)return 2;
                }
                bool missile=Guided(platform,p);
                if(shell==null){shell=Art(false);rocket=Art(true);}
                var fx=new GameObject("GalaxyOrbitalStrike").AddComponent<SpriteRenderer>();
                fx.sprite=missile?rocket:shell;
                fx.sortingLayerName="EffectsTop";
                fx.sortingOrder=10002;
                fx.transform.rotation=Quaternion.Euler(0,0,16.4f);
                var shot=new Shot{platform=platform,owner=k,enemy=target!=null?target.kingdom:city.kingdom,
                    target=target,city=city,building=building,id=target!=null?target.id:building.id,
                    aim=target!=null?target.current_position:(Vector2)building.current_tile.posV3,missile=missile,fx=fx};
                if(missile){
                    shot.tube=platform.nextTube&3;
                    platform.nextTube=(shot.tube+1)%4;
                }
                shot.launchClock=GalaxyRuntime.Save.orbitClock;
                shot.path=new StrikePath(shot.aim.x,shot.aim.y,missile,MapBox.width,MapBox.height);
                if(missile)AddWake(shot);
                else{
                    if(tracer==null)tracer=Tracer();
                    var trail=new GameObject("OrbitalTracer").AddComponent<SpriteRenderer>();
                    trail.transform.SetParent(fx.transform,false);
                    trail.sprite=tracer;
                    trail.sortingLayerName=fx.sortingLayerName;
                    trail.sortingOrder=fx.sortingOrder-1;
                    shot.trail=trail;
                }
                shot.particles=new StrikeParticles(fx,missile,(int)shot.id);
                if(GalaxyView.Active){
                    shot.aimDelay=.48;
                    fx.enabled=false;
                    if(shot.trail!=null)shot.trail.enabled=false;
                }
                shots.Add(shot);
                Advance(shot,0);
                return missile?12:18;
        }
    }
}
