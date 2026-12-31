using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    // The building and the flying layer use the same pixel pivot and render scale.
    public class SpaceMapFx : MonoBehaviour
    {
        public static SpaceMapFx Instance;

        private sealed class RocketFx
        {
            public GameObject root;
            public Building pad;
            public float pixel;
            public SpriteRenderer spare;
            public void ReleasePad()
            {
                if(ReferenceEquals(pad,null))return;
                SpaceBuildingVisuals.SetPad(id,null);
                pad=null;
                if(spare!=null) spare.enabled=false;
            }
            public long id;
            public SpriteRenderer body;
            public StrikeParticles particles;
            public readonly List<LaunchArt.Puff> puffs=new List<LaunchArt.Puff>(320);
            public Sprite[][] frames;
            public int state=-1;
            public bool shook;
            public float time;
            public float exitTime=float.PositiveInfinity;
            public int seed;
            public void Dispose()
            {
                ReleasePad();
                particles?.Dispose();
                if(root!=null) Object.Destroy(root);
            }
        }

        private readonly List<RocketFx> _rockets = new List<RocketFx>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly List<string> _active = new List<string>();
        private string _planetId;

        public static SpaceMapFx Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("GalaxyMapFx");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Instance = go.AddComponent<SpaceMapFx>();
            return Instance;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Clear();
        }

        private void Update()
        {
            if (GalaxyRuntime.Disabled || !GalaxyCfg.Enabled || !Config.game_loaded)
            {
                Clear();
                return;
            }
            if (PlanetSwitcher.Switching || SmoothLoader.isLoading() || TransitionFx.Busy)
            {
                Clear();
                return;
            }
            string planet = GalaxyRuntime.LoadedPlanetId;
            if (planet != _planetId)
            {
                Clear();
                _planetId = planet;
            }
            if (GalaxyView.Active)
            {
                if (_rockets.Count > 0) ClearRockets();
                return;
            }
            DetectLaunches();
            UpdateAnimation(Config.paused?0:Time.unscaledDeltaTime);
        }

        private void DetectLaunches()
        {
            SpaceSave data = SpaceRuntime.Data;
            _active.Clear();
            if (data == null || data.craft == null || string.IsNullOrEmpty(_planetId)) return;
            for (int i = 0; i < data.craft.Count; i++)
            {
                Spacecraft c = data.craft[i];
                if (c == null || c.phase != SpacecraftPhase.Launching || c.homePlanetId != _planetId) continue;
                _active.Add(c.id);
                PlayLaunch(c);
            }
            if (_seen.Count > _active.Count)
            {
                HashSet<string> keep = new HashSet<string>(_active);
                _seen.RemoveWhere(id => !keep.Contains(id));
            }
        }

        internal static void PlayLaunch(Spacecraft c)
        {
            try
            {
                if(c==null || string.IsNullOrEmpty(c.launchSite) || GalaxyRuntime.Disabled ||
                   !GalaxyCfg.Enabled || !Config.game_loaded || GalaxyView.Active || PlanetSwitcher.Switching ||
                   SmoothLoader.isLoading() || TransitionFx.Busy || c.homePlanetId!=GalaxyRuntime.LoadedPlanetId)return;
                var fx=Ensure();
                if(fx._planetId!=c.homePlanetId){fx.Clear();fx._planetId=c.homePlanetId;}
                if(!fx._seen.Add(c.id))return;
                fx.Spawn(c);
            }
            catch(System.Exception e){GalaxyLog.Warn("Launch FX: "+e);}
        }

        private void Spawn(Spacecraft c)
        {
            string[] parts=c.launchSite.Split(',');
            int x,y;
            if(parts.Length!=2 || !int.TryParse(parts[0],out x) || !int.TryParse(parts[1],out y))return;
            var tile=World.world.GetTile(x,y);
            var b=tile==null?null:tile.building;
            if(b==null || b.asset==null || b.asset.id!=SpaceBaseBuilding.AssetId || b.data==null ||
               b.isRuin() || b.isUnderConstruction() || (c.launchBaseBuildingId>0 && c.launchBaseBuildingId!=b.id))return;
            // A fast-forwarded civilization can schedule another flight before
            // the previous exhaust has cleared. Keep one visual owner per pad.
            for(int i=_rockets.Count-1;i>=0;i--){
                if(_rockets[i].id!=b.id)continue;
                _rockets[i].ReleasePad();
            }
            int variant=BuildingArt.Variant(GalaxyRuntime.Save.seed,_planetId,b.id,b.data.mainX,b.data.mainY);
            var reference=SpaceIcons.GetBase();
            var frames=new Sprite[5][];
            foreach(int n in new[]{LaunchArt.Clamped,LaunchArt.Empty,LaunchArt.Body}){
                string key="pad:lot:"+n+":"+(n==LaunchArt.Body?0:variant);
                frames[n]=new[]{SpaceIcons.Procedural(key,LaunchArt.Draw(variant,n),reference)};
            }
            var r=new RocketFx{pad=b,id=b.id,seed=c.seed,frames=frames};
            r.root=new GameObject("GalaxyLaunch_"+c.id);
            r.root.transform.SetParent(transform,false);
            r.body=new GameObject("Launch vehicle").AddComponent<SpriteRenderer>();
            r.body.transform.SetParent(r.root.transform,false);
            r.body.sprite=frames[LaunchArt.Body][0];
            r.body.sortingLayerName="EffectsTop";
            r.body.sortingOrder=10004;
            r.body.flipX=b.flip_x;
            r.spare=new GameObject("Replacement vehicle").AddComponent<SpriteRenderer>();
            r.spare.transform.SetParent(r.root.transform,false);
            r.spare.sprite=r.body.sprite;
            r.spare.sortingLayerName="EffectsTop";
            r.spare.sortingOrder=10002;
            r.spare.flipX=b.flip_x;
            r.spare.enabled=false;
            // Capture the untweened scale once. Low-resolution mode hides buildings
            // by taking their tween scale to zero, even while a flight is active.
            var pos=tile.posV3;
            r.root.transform.position=new Vector3(pos.x,pos.y,-.32f);
            var scale=b.current_scale;
            r.pixel=scale.y>0?scale.y:.25f;
            r.root.transform.localScale=new Vector3(scale.x>0?scale.x:.25f,r.pixel,1);
            var origin=r.root.AddComponent<SpriteRenderer>();
            origin.sortingLayerName="EffectsTop";
            origin.sortingOrder=10005;
            r.particles=new StrikeParticles(origin,false,c.seed);
            _rockets.Add(r);
            Animate(r);
        }

        private static void Animate(RocketFx r)
        {
            float t=r.time;
            if(t>=LaunchArt.Duration) r.ReleasePad();
            if(!ReferenceEquals(r.pad,null)){
                if(r.pad==null || r.pad.id!=r.id || r.pad.current_tile==null ||
                   !r.pad.isAlive() || r.pad.isRuin()) r.ReleasePad();
                else {
                    int state=LaunchArt.Rack(t);
                    if(state!=r.state){
                        SpaceBuildingVisuals.SetPad(r.id,r.frames[state]);
                        r.state=state;
                    }
                    float reload=LaunchArt.Reload(t);
                    r.spare.enabled=reload>0 && !MapBox.isRenderMiniMap();
                    if(r.spare.enabled)r.spare.color=new Color(1,1,1,reload);
                }
            }
            var camera=World.world.move_camera.main_camera;
            float mag=camera==null?1:LaunchArt.FlightScale(camera.orthographicSize,camera.pixelHeight,r.pixel);
            // Keep the nozzle at the same world position at every zoom.
            r.body.transform.localScale=Vector3.one*mag;
            r.body.transform.localPosition=Vector3.up*LaunchArt.BodyOffset(t,mag);
            // The lowest painted row is eight pixels above the sprite pivot.
            // Follow the actual camera, even if zoom or framing changes mid-flight.
            if(camera!=null && float.IsPositiveInfinity(r.exitTime)){
                var nozzle=r.body.transform.TransformPoint(Vector3.up*8f);
                var viewport=camera.WorldToViewportPoint(nozzle);
                if(viewport.z>0 && LaunchArt.ClearedTop(t,viewport.y))r.exitTime=t;
            }
            r.body.enabled=t<r.exitTime;
            LaunchArt.Exhaust(t,r.seed,r.puffs,r.exitTime);
            r.particles.DrawLaunch(r.puffs,mag);
            if(!r.shook && t>=.82f){
                r.shook=true;
                var cam=World.world.move_camera.main_camera;
                if(cam==null || World.world._shake_timer>0)return;
                var screen=cam.WorldToViewportPoint(r.root.transform.position);
                if(screen.x>=0 && screen.x<=1 && screen.y>=0 && screen.y<=1)
                    World.world.startShake(.26f,.021f,.22f,true,true);
            }
        }

        private void UpdateAnimation(float dt)
        {
            for(int i=_rockets.Count-1;i>=0;i--){
                var r=_rockets[i];
                r.time+=dt;
                if(r.root==null || (r.time>=LaunchArt.Duration && r.time>=r.exitTime+2f)){
                    r.Dispose();
                    _rockets.RemoveAt(i);
                    continue;
                }
                Animate(r);
            }
        }

        private void Clear()
        {
            ClearRockets();
            _seen.Clear();
            _active.Clear();
            _planetId = null;
        }

        private void ClearRockets()
        {
            for (int i = 0; i < _rockets.Count; i++)
            {
                _rockets[i].Dispose();
            }
            _rockets.Clear();
        }
    }
}
