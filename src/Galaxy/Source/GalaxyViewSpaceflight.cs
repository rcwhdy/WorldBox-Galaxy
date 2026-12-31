using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Runtime-only 3D representations of mod-owned spacecraft. These objects
    /// are not WorldBox Actors; they are game objects parented to GalaxyRoot.
    /// </summary>
    public partial class GalaxyView
    {
        private sealed class CraftView
        {
            public Spacecraft data;
            public GameObject go;
            public Material body;
            public Material panel;
            public string hull;
            public LineRenderer beam,lane;
            public bool posed;
            public System.Numerics.Vector3 intercept;
            public bool pursuing;
            public double lastAim=-100;
        }

        private sealed class LaunchView
        {
            public Spacecraft data;
            public GameObject go;
        }

        private readonly List<CraftView> _craftViews = new List<CraftView>();
        private readonly List<LaunchView> _launchViews = new List<LaunchView>();
        private Spacecraft _selectedCraft;
        private int _spaceVersion = -1;
        private float _nextCraftSync;

        public Spacecraft SelectedCraft
        {
            get
            {
                if (_selectedCraft == null) return null;
                SpaceSave data = SpaceRuntime.Data;
                if (data == null || data.craft == null || !data.craft.Contains(_selectedCraft)) return null;
                return _selectedCraft;
            }
        }

        private void BuildSpaceflight()
        {
            ClearSpaceflight();
            SyncSpaceflight();
        }

        private void ClearSpaceflight()
        {
            for (int i = 0; i < _craftViews.Count; i++)
                if (_craftViews[i] != null && _craftViews[i].go != null) Destroy(_craftViews[i].go);
            for (int i = 0; i < _launchViews.Count; i++)
                if (_launchViews[i] != null && _launchViews[i].go != null) Destroy(_launchViews[i].go);
            _craftViews.Clear();
            _launchViews.Clear();
            _selectedCraft = null;
            _spaceVersion = -1;
        }

        private void UpdateSpaceflight()
        {
            if (!Active || _save == null) return;
            if (SpaceRuntime.Version != _spaceVersion || Time.unscaledTime >= _nextCraftSync)
            {
                _nextCraftSync = Time.unscaledTime + 0.5f;
                _spaceVersion = SpaceRuntime.Version;
                SyncSpaceflight();
            }
            UpdateCraftPositions();
            OrbitalFire.DrawSpace(this);
            Reentry.DrawSpace(this);
            if (_selectedCraft != null && !IsSelectableCraft(_selectedCraft)){
                var destination=FindPlanetView(FleetRules.Orbit(_selectedCraft));
                _selectedCraft=null;
                if(destination!=null)FocusPlanet(destination.data);
            }
        }

        private bool IsSelectableCraft(Spacecraft c)
        {
            if (c == null) return false;
            SpaceSave data = SpaceRuntime.Data;
            if (data == null || data.craft == null || !data.craft.Contains(c)) return false;
            return c.phase != SpacecraftPhase.Returned;
        }

        private static bool IsVisibleCraft(Spacecraft c)
        {
            if (c == null) return false;
            return c.phase != SpacecraftPhase.Launching && c.phase != SpacecraftPhase.Returned;
        }

        private PlanetView FindPlanetView(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _planets.Count; i++)
                if (_planets[i] != null && _planets[i].data != null && _planets[i].data.id == id)
                    return _planets[i];
            return null;
        }

        private void SyncSpaceflight()
        {
            SpaceSave data = SpaceRuntime.Data;
            if (data == null && _craftViews.Count == 0 && _launchViews.Count == 0) return;
            // Remove craft views whose data is gone or no longer visible.
            for (int i = _craftViews.Count - 1; i >= 0; i--)
            {
                CraftView view = _craftViews[i];
                Spacecraft c = view == null ? null : view.data;
                if (c == null || data == null || data.craft == null || !data.craft.Contains(c) || !IsVisibleCraft(c) || view.hull!=HullKind(c))
                {
                    if (view != null && view.go != null) Destroy(view.go);
                    _craftViews.RemoveAt(i);
                }
            }
            // Remove launch animations that are no longer launching.
            for (int i = _launchViews.Count - 1; i >= 0; i--)
            {
                LaunchView view = _launchViews[i];
                Spacecraft c = view == null ? null : view.data;
                if (c == null || data == null || data.craft == null || !data.craft.Contains(c) ||
                    c.phase != SpacecraftPhase.Launching)
                {
                    if (view != null && view.go != null) Destroy(view.go);
                    _launchViews.RemoveAt(i);
                }
            }
            if (data == null || data.craft == null) return;
            for (int i = 0; i < data.craft.Count; i++)
            {
                Spacecraft c = data.craft[i];
                if (c == null) continue;
                if (c.phase == SpacecraftPhase.Launching)
                {
                    if (!HasLaunchView(c.id)) _launchViews.Add(CreateLaunchView(c));
                }
                else if (IsVisibleCraft(c))
                {
                    if (!HasCraftView(c.id)) _craftViews.Add(CreateCraftView(c));
                }
            }
            SpaceSave current = SpaceRuntime.Data;
            if (current != null && current.craft != null)
            {
                for (int i = 0; i < _craftViews.Count; i++)
                {
                    CraftView view = _craftViews[i];
                    for (int j = 0; j < current.craft.Count; j++)
                    {
                        if (current.craft[j] != null && view.data != null && current.craft[j].id == view.data.id)
                        {
                            view.data = current.craft[j];
                            break;
                        }
                    }
                }
            }
        }

        private bool HasCraftView(string id)
        {
            for (int i = 0; i < _craftViews.Count; i++)
                if (_craftViews[i] != null && _craftViews[i].data != null && _craftViews[i].data.id == id) return true;
            return false;
        }

        private bool HasLaunchView(string id)
        {
            for (int i = 0; i < _launchViews.Count; i++)
                if (_launchViews[i] != null && _launchViews[i].data != null && _launchViews[i].data.id == id) return true;
            return false;
        }

        private Material CraftMaterial(Color color)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material mat = Own(new Material(shader));
            mat.color = color;
            return mat;
        }

        private GameObject Part(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat,
            Quaternion? rotation = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rotation.HasValue) go.transform.localRotation = rotation.Value;
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return go;
        }

        static string HullKind(Spacecraft c)
        {
            if(c.kind==SpacecraftKind.Colony)return SpacecraftKind.Crewed;
            if(c.kind!=SpacecraftKind.Satellite)return c.kind??string.Empty;
            var p=SpaceRuntime.FindProgram(c.ownerKey);
            return OrbitalFire.Ready(c,p)?(OrbitalFire.Guided(c,p)?SpacecraftKind.Missile:SpacecraftKind.Cannon):c.kind;
        }

        private CraftView CreateCraftView(Spacecraft c)
        {
            GameObject root = new GameObject("Craft_" + c.id);
            root.transform.SetParent(_root.transform, false);
            Color bodyColor = ParseColor(c.ownerColorHex, new Color(0.55f, 0.75f, 0.95f));
            if (c.phase == SpacecraftPhase.Derelict) bodyColor = new Color(0.35f, 0.35f, 0.38f);
            Material body = CraftMaterial(Color.Lerp(bodyColor, Color.white, 0.18f));
            Material panel = CraftMaterial(new Color(0.18f, 0.38f, 0.66f));
            string kind=HullKind(c);

            if (!FitHull(root,kind,body)) {
            if(kind==SpacecraftKind.Fighter)
            {
                Part(root,PrimitiveType.Sphere,Vector3.zero,new Vector3(.135f,.105f,.56f),body);
                Part(root,PrimitiveType.Sphere,new Vector3(0,.053f,.074f),new Vector3(.085f,.067f,.18f),panel);
                for(int side=-1;side<=1;side+=2)
                {
                    Part(root,PrimitiveType.Cube,new Vector3(side*.127f,0,-.028f),
                        new Vector3(.32f,.035f,.12f),body,Quaternion.Euler(0,side*38,0));
                    Part(root,PrimitiveType.Cube,new Vector3(side*.09f,.045f,-.176f),
                        new Vector3(.024f,.11f,.12f),panel,Quaternion.Euler(-28,0,-side*22));
                    Part(root,PrimitiveType.Cylinder,new Vector3(side*.085f,0,-.162f),
                        new Vector3(.071f,.095f,.071f),panel,Quaternion.Euler(90,0,0));
                }
            }
            else if (kind == SpacecraftKind.Satellite || SpacecraftKind.Weapon(kind))
            {
                Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.12f, 0.16f), body);
                Part(root, PrimitiveType.Cube, new Vector3(0.20f, 0, 0), new Vector3(0.26f, 0.04f, 0.14f), panel);
                Part(root, PrimitiveType.Cube, new Vector3(-0.20f, 0, 0), new Vector3(0.26f, 0.04f, 0.14f), panel);
            }
            else if (kind == SpacecraftKind.Station)
            {
                Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.18f, 0.22f, 0.18f), body);
                Part(root, PrimitiveType.Cube, new Vector3(0.24f, 0, 0), new Vector3(0.30f, 0.08f, 0.16f), panel);
                Part(root, PrimitiveType.Cube, new Vector3(-0.24f, 0, 0), new Vector3(0.30f, 0.08f, 0.16f), panel);
                Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.22f, 0), new Vector3(0.12f, 0.12f, 0.12f), body);
            }
            else if (kind == SpacecraftKind.Collector)
            {
                Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.13f, 0.13f, 0.20f), body);
                Part(root, PrimitiveType.Cylinder, new Vector3(0, 0, -0.20f),
                    new Vector3(0.18f, 0.15f, 0.18f), panel, Quaternion.Euler(90, 0, 0));
                Part(root, PrimitiveType.Cube, new Vector3(0.20f, 0, 0), new Vector3(0.22f, 0.04f, 0.12f), panel);
                Part(root, PrimitiveType.Cube, new Vector3(-0.20f, 0, 0), new Vector3(0.22f, 0.04f, 0.12f), panel);
            }
            else if (kind == SpacecraftKind.Crewed)
            {
                Part(root, PrimitiveType.Sphere, new Vector3(0, 0.02f, 0), new Vector3(0.22f, 0.28f, 0.22f), body);
                Part(root, PrimitiveType.Cube, new Vector3(0, -0.20f, 0), new Vector3(0.12f, 0.22f, 0.12f), panel);
                Part(root, PrimitiveType.Cube, new Vector3(0.16f, -0.05f, 0), new Vector3(0.16f, 0.04f, 0.12f), panel);
                Part(root, PrimitiveType.Cube, new Vector3(-0.16f, -0.05f, 0), new Vector3(0.16f, 0.04f, 0.12f), panel);
            }
            else
            {
                Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.14f, 0.14f, 0.18f), body);
                Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.16f, 0), new Vector3(0.20f, 0.05f, 0.20f), panel);
            }
            }
            SetLayer(root);
            CraftView view = new CraftView();
            view.data = c;
            view.go = root;
            view.body = body;
            view.panel = panel;
            view.hull=kind;
            return view;
        }

        private LaunchView CreateLaunchView(Spacecraft c)
        {
            GameObject root = new GameObject("Launch_" + c.id);
            root.transform.SetParent(_root.transform, false);
            Material body = CraftMaterial(ParseColor(c.ownerColorHex, new Color(0.8f, 0.8f, 0.9f)));
            Material flame = CraftMaterial(new Color(1f, 0.55f, 0.16f));
            if (!FitHull(root,"Launch",body)) {
            Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.10f, 0.22f, 0.10f), body);
            Part(root, PrimitiveType.Cylinder, new Vector3(0, -0.30f, 0), new Vector3(0.07f, 0.14f, 0.07f), flame);
            }
            SetLayer(root);
            LaunchView view = new LaunchView();
            view.data = c;
            view.go = root;
            return view;
        }

        private void UpdateCraftPositions()
        {
            if (_save == null) return;
            double orbitClock = _save.orbitClock;
            double spaceClock = _save.galaxyClock;
            AdvanceFighters(orbitClock);
            for (int i = 0; i < _craftViews.Count; i++)
            {
                CraftView view = _craftViews[i];
                if (view == null || view.go == null || view.data == null) continue;
                Vector3 pos;
                if (TryGetCraftPosition(view.data, orbitClock, spaceClock, out pos))
                {
                    view.go.transform.localPosition = pos;
                    float distance = Vector3.Distance(_camera.transform.position, view.go.transform.position);
                    float scale = .70f * Mathf.Clamp(distance * 0.012f, 0.45f, 1.8f);
                    if(view.data.frontierShip && view.data.phase==SpacecraftPhase.InOrbit){
                        var parent=FindPlanetView(FleetRules.Orbit(view.data));
                        if(parent!=null){
                            // In a six-ship formation the narrowest slot is .37 planet radii.
                            // Keep even the longest bow and stern clear of adjacent hulls.
                            float bound=view.data.kind==SpacecraftKind.Battleship?.39f:.48f;
                            scale=Mathf.Min(scale,parent.data.visualRadius*bound);
                        }
                    }
                    if(SpacecraftKind.Weapon(view.hull)){
                        // Distance scaling must never put the muzzle inside a small planet.
                        var body=FindPlanetView(view.data.homePlanetId);
                        if(body!=null){
                            float clearance=(pos-body.go.transform.localPosition).magnitude-1.022f*body.data.visualRadius;
                            float reach=view.hull==SpacecraftKind.Missile?.235f:.345f;
                            scale=Mathf.Min(scale,Mathf.Max(.01f,clearance*.68f/reach));
                        }
                    }
                    view.go.transform.localScale = Vector3.one * scale;
                    if(view.data.kind==SpacecraftKind.Fighter)
                        UpdateFighter(view,pos,orbitClock,spaceClock);
                    else if(view.data.frontierShip)UpdateNavy(view,pos,orbitClock,spaceClock);
                    else if(SpacecraftKind.Weapon(view.hull) && orbitClock-view.lastAim>.18){
                        var home=FindPlanetView(view.data.homePlanetId);
                        if(home!=null){
                            var down=home.go.transform.localPosition-pos;
                            var rest=WeaponPose(down,view.hull==SpacecraftKind.Missile);
                            view.go.transform.localRotation=view.lastAim<0?rest:Quaternion.RotateTowards(
                                view.go.transform.localRotation,rest,100f*(Config.paused?0:Time.unscaledDeltaTime));
                        }
                    }
                    if (!view.go.activeSelf) view.go.SetActive(true);
                }
                else if (view.go.activeSelf)
                {
                    view.go.SetActive(false);
                }
            }
            for (int i = 0; i < _launchViews.Count; i++)
            {
                LaunchView view = _launchViews[i];
                if (view == null || view.go == null || view.data == null) continue;
                Spacecraft c = view.data;
                PlanetView home = FindPlanetView(c.homePlanetId);
                if (home == null)
                {
                    view.go.SetActive(false);
                    continue;
                }
                float t = Mathf.Clamp01((float)((spaceClock - c.launchClock) /
                    System.Math.Max(0.001, c.orbitInsertionClock - c.launchClock)));
                Vector3 dir = LaunchDirection(home.data, c);
                float radius = home.data.visualRadius;
                Vector3 local = home.go.transform.localPosition + dir * radius * (1.04f + 0.85f * t);
                view.go.transform.localPosition = local;
                view.go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                float distance = Vector3.Distance(_camera.transform.position, view.go.transform.position);
                view.go.transform.localScale = Vector3.one * Mathf.Clamp(distance * 0.012f, 0.45f, 1.8f);
            }
        }

        static Vector3 UnityVector(System.Numerics.Vector3 v){return new Vector3(v.X,v.Y,v.Z);}

        void AdvanceFighters(double now)
        {
            // Snapshot aim points first so two pursuing fighters see the same instant.
            foreach(var v in _craftViews){
                var c=v.data;
                if(c.kind!=SpacecraftKind.Fighter)continue;
                if(c.fighterOrbit==null)c.fighterOrbit=FighterOrbit.Start(c,now);
                var target=c.pursuit;
                v.pursuing=target!=null &&
                    OrbitalCombat.OnOrbit(c,c.homePlanetId) && OrbitalCombat.OnOrbit(target,c.homePlanetId) &&
                    SpaceRuntime.Data.craft.Contains(target) && SpaceRuntime.AtWar(c,target);
                if(!v.pursuing)continue;
                var other=target.fighterOrbit??FighterOrbit.Start(target,now);
                float dot=System.Numerics.Vector3.Dot(c.fighterOrbit.radial,other.radial);
                float lead=Mathf.Clamp(.15f+.45f*(1-dot),.15f,.85f);
                v.intercept=other.Predict(lead);
            }
            foreach(var v in _craftViews){
                var c=v.data;
                if(c.kind==SpacecraftKind.Fighter)
                    c.fighterOrbit.Advance(now,v.intercept,v.pursuing,(c.seed&1)==0?1:-1);
            }
        }

        private void UpdateFighter(CraftView view,Vector3 pos,double orbitClock,double clock)
        {
            var c=view.data;
            var parent=FindPlanetView(c.homePlanetId);
            if(parent==null) return;
            Vector3 center=parent.go.transform.localPosition;
            Vector3 end=Vector3.zero;
            bool shooting=c.beamLife>0 && c.beamTarget!=null &&
                TryGetCraftPosition(c.beamTarget,orbitClock,clock,out end);
            Vector3 dir=UnityVector(c.fighterOrbit.forward);
            if(shooting)
            {
                if(view.beam==null)
                {
                    StrikeAssets();
                    view.beam=StrikeLine(view.go,17,8);
                    view.beam.gameObject.layer=view.go.layer;
                    view.beam.useWorldSpace=true;
                    view.beam.startColor=Color.white;
                    view.beam.endColor=new Color(.15f,.84f,1);
                }
                view.beam.startWidth=.032f*(float)c.beamLife;
                view.beam.endWidth=.012f;
                for(int i=0;i<=16;i++)
                {
                    Vector3 point=center+Vector3.Slerp(pos-center,end-center,i/16f);

                    view.beam.SetPosition(i,_root.transform.TransformPoint(point));
                }
            }
            if(view.beam!=null) view.beam.enabled=shooting;
            if(dir.sqrMagnitude>1e-8f) view.go.transform.localRotation=Quaternion.LookRotation(dir,pos-center)*Quaternion.AngleAxis(-24*c.fighterOrbit.turn,Vector3.forward);
        }

        private Vector3 LaunchDirection(PlanetData planet, Spacecraft c)
        {
            if (planet != null && !string.IsNullOrEmpty(c.launchSite))
            {
                string[] parts = c.launchSite.Split(',');
                int x, y;
                if (parts.Length == 2 && int.TryParse(parts[0], out x) && int.TryParse(parts[1], out y))
                {
                    float u = (x + 0.5f) / Mathf.Max(1, planet.Width);
                    float v = (y + 0.5f) / Mathf.Max(1, planet.Height);
                    float lon = (u - 0.5f) * Mathf.PI * 2f;
                    float lat = (0.5f - v) * Mathf.PI;
                    return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat),
                        Mathf.Cos(lat) * Mathf.Sin(lon)).normalized;
                }
            }
            float angle = (float)(SpaceRules.Random01(_save.seed, c.ownerKey, c.seed, "launch", 0) * Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(angle), 0.35f, Mathf.Sin(angle)).normalized;
        }

        private bool TryGetCraftPosition(Spacecraft c, double orbitClock, double spaceClock, out Vector3 local)
        {
            local = Vector3.zero;
            if (c == null) return false;
            PlanetView home = FindPlanetView(c.homePlanetId);
            PlanetView target = FindPlanetView(c.targetPlanetId);
            if (c.phase == SpacecraftPhase.Transfer)
            {
                if (home == null || target == null) return false;
                float t = Mathf.Clamp01((float)((spaceClock - c.orbitInsertionClock) /
                    System.Math.Max(0.001, c.arriveClock - c.orbitInsertionClock)));
                local = c.frontierShip?Leg(home,target,c,t,orbitClock):TransferPosition(home, target, t);
                return true;
            }
            if (c.phase == SpacecraftPhase.Returning)
            {
                if (home == null || target == null) return false;
                float t = Mathf.Clamp01((float)((spaceClock - c.arriveClock) /
                    System.Math.Max(0.001, c.returnClock - c.arriveClock)));
                local = c.frontierShip?Leg(target,home,c,t,orbitClock):TransferPosition(target, home, t);
                return true;
            }
            PlanetView parent = target ?? home;
            if (parent == null) return false;
            float period = c.orbitPeriod <= 0.01 ? 12f : (float)c.orbitPeriod;
            float angle = (float)(c.orbitPhase + orbitClock * (Mathf.PI * 2f / period));
            float radius = Mathf.Max(parent.data.visualRadius * (float)c.orbitRadius, parent.data.visualRadius * 1.15f);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
            offset = Quaternion.Euler((float)c.inclination, 0, 0) * offset;
            if(c.kind==SpacecraftKind.Fighter && c.fighterOrbit!=null)
                offset=UnityVector(c.fighterOrbit.radial)*radius;
            local = parent.go.transform.localPosition + offset;
            return true;
        }

        private Vector3 TransferPosition(PlanetView from, PlanetView to, float t)
        {
            Vector3 a = from.go.transform.localPosition;
            Vector3 b = to.go.transform.localPosition;
            Vector3 p = Vector3.Lerp(a, b, t);
            float lift = Vector3.Distance(a, b) * 0.18f * Mathf.Sin(t * Mathf.PI);
            return p + Vector3.up * lift;
        }

        private Spacecraft PickCraft(Vector2 point)
        {
            if (_camera == null || _craftViews.Count == 0) return null;
            float tolerance = Mathf.Clamp(Screen.height * 0.018f, 10f, 26f);
            float best = tolerance;
            Spacecraft found = null;
            for (int i = 0; i < _craftViews.Count; i++)
            {
                CraftView view = _craftViews[i];
                if (view == null || view.go == null || view.data == null || !view.go.activeInHierarchy) continue;
                Vector3 screen = _camera.WorldToScreenPoint(view.go.transform.position);
                if (screen.z <= 0) continue;
                float delta = Vector2.Distance(point, new Vector2(screen.x, screen.y));
                if (delta < best)
                {
                    best = delta;
                    found = view.data;
                }
            }
            return found;
        }

        public void SelectCraft(Spacecraft craft)
        {
            ClearPointer();
            _selectedCraft = craft;
            if(craft!=null){
                SetSystemFor(FleetRules.Orbit(craft));_selected=null;
                var planet=FindPlanetView(FleetRules.Orbit(craft));
                _distance=craft.frontierShip?1.25f:2.1f;
                if(planet!=null && craft.frontierShip && craft.phase==SpacecraftPhase.InOrbit)
                    _distance=Mathf.Clamp(planet.data.visualRadius*1.65f,.33f,1.25f);
            }
        }

        private bool TryGetSelectedCraftPosition(out Vector3 local)
        {
            local = Vector3.zero;
            if (_selectedCraft == null) return false;
            if(_selectedCraft.phase==SpacecraftPhase.Launching){
                foreach(var launch in _launchViews)
                    if(launch.data==_selectedCraft && launch.go!=null){local=launch.go.transform.localPosition;return true;}
            }
            for (int i = 0; i < _craftViews.Count; i++)
            {
                CraftView view = _craftViews[i];
                if (view != null && view.go != null && view.data != null && view.data.id == _selectedCraft.id)
                {
                    local = view.go.transform.localPosition;
                    return true;
                }
            }
            return false;
        }
    }
}
