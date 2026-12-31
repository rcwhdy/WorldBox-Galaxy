using System;
using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView : MonoBehaviour
    {
        public static GalaxyView Instance;
        public static bool Active;

        private const int GalaxyLayer = 30;
        // Kept well beyond the map camera's far clip, but small enough that
        // float precision still resolves the thin atmosphere shell.
        private const float RootZ = 4096f;

        private GalaxySave _save;
        private GameObject _root;
        private Camera _camera;
        private GameObject _star;
        private Texture2D _starfieldTexture;
        private readonly List<PlanetView> _planets = new List<PlanetView>();
        private readonly List<LineRenderer> _orbits = new List<LineRenderer>();

        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private T Own<T>(T item) where T : UnityEngine.Object { _owned.Add(item); return item; }
        private float _yaw = 28f;
        private float _pitch = 22f;
        private float _distance = 130f;
        private Vector3 _target = Vector3.zero;
        private PlanetView _selected;



        private int _savedCullingMask;
        private bool _maskSaved, _uiEnabled;
        private GameObject _nativeNames;
        private Canvas _nameCanvas;
        private bool _nameCanvasEnabled;
        private bool _savedMapNames;
        private bool _savedTooltip;
        private bool _uiHidden;

        private class PlanetView
        {
            public PlanetData data;
            public GameObject go;
            public Renderer renderer;
            public Material surfaceMaterial;
            public GameObject atmosphere;
            public Material atmosphereMaterial;
            public RenderTexture transmittanceLut;
            public GameObject clouds;
            public Material cloudMaterial;
            public float angle;
            public bool hasSnapshot;
        }

        public static GalaxyView Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("GalaxyView");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Instance = go.AddComponent<GalaxyView>();
            return Instance;
        }

        public void Show(GalaxySave save) { Show(save, false); }

        public void Show(GalaxySave save, bool closeEntry)
        {
            if (save == null)
            {
                GalaxyLog.Warn("GalaxyView.Show without save");
                return;
            }
            if (Active)
            {
                Hide();
            }
            _selected = null;
            ClearPointer();
            _save = save;
            BeginBaking();
            try { Build(closeEntry); }
            catch
            {
                ReleaseScene();
                throw;
            }
            _root.SetActive(true);
            _camera.enabled = true;
            Active = true;
            var manager = MapBox.instance == null ? null : MapBox.instance.nameplate_manager;
            _nativeNames = manager != null ? manager.gameObject : null;
            if (_nativeNames != null)
            {
                _savedMapNames = _nativeNames.activeSelf;
                _nameCanvas = manager.GetComponent<Canvas>();
                _nameCanvasEnabled = _nameCanvas != null && _nameCanvas.enabled;
                SuppressMapNames();
            }
            Canvas.willRenderCanvases += SuppressMapNames;
            SetSunShaderGlobal();
            GalaxyRuntime.Mode = GalaxyMode.Space;
            GalaxyHUD.Ensure().Show(this, save);
            BeginFlight(true, closeEntry);
            GalaxyLog.Info("GalaxyView shown: " + save.name + " planets=" + save.planets.Count);
        }

        public void Hide()
        {
            if (!Active) return;
            EndBlend();
            Canvas.willRenderCanvases -= SuppressMapNames;
            Active = false;
            if (_nativeNames != null) _nativeNames.SetActive(_savedMapNames);
            if (_nameCanvas != null) _nameCanvas.enabled = _nameCanvasEnabled;
            _nameCanvas = null;
            _nativeNames = null;
            if (_camera != null) _camera.enabled = false;
            if (_root != null) _root.SetActive(false);
            GalaxyRuntime.Mode = GalaxyMode.Map;
            if (GalaxyHUD.Instance != null) GalaxyHUD.Instance.Hide();
            RestoreVanillaUi();
            ReleaseScene();
        }

        private void ReleaseScene()
        {
            StopBaking();
            foreach (var item in _owned) if (item != null) Destroy(item);
            _owned.Clear();
            Destroy(_root);
            _root = null;
            _camera = null;
            ClearPointer();
            ClearSpaceflight();
            _planets.Clear();
            _orbits.Clear();
            _selected = null;
            _save = null;
        }

        private void SuppressMapNames()
        {
            if (!Active) return;
            if (_nameCanvas != null && _nameCanvas.enabled) _nameCanvas.enabled = false;
            // A map mode or another mod can reactivate the object. Keep the
            // canvas off without triggering a cycle of OnEnable/OnDisable calls.
            if (_nameCanvas == null && _nativeNames != null && _nativeNames.activeSelf)
                _nativeNames.SetActive(false);
        }

        private void HideVanillaUi()
        {
            try
            {
                MapBox box = MapBox.instance;
                if (box != null && box.camera != null)
                {
                    _savedCullingMask = box.camera.cullingMask;
                    _maskSaved = true;
                    box.camera.cullingMask = 0;
                }
                CanvasMain cm = CanvasMain.instance;
                if (cm != null)
                {
                    _uiEnabled = cm.canvas_ui.enabled;
                    cm.setMainUiEnabled(false);
                    if (cm.canvas_tooltip != null)
                    {
                        _savedTooltip = cm.canvas_tooltip.gameObject.activeSelf;
                        cm.canvas_tooltip.gameObject.SetActive(false);
                    }
                    _uiHidden = true;
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Error("HideVanillaUi failed: " + e);
            }
        }

        private void RestoreVanillaUi()
        {
            try
            {
                MapBox box = MapBox.instance;
                if (box != null && box.camera != null && _maskSaved)
                {
                    box.camera.cullingMask = _savedCullingMask;
                    _maskSaved = false;
                }
                if (_uiHidden && CanvasMain.instance != null)
                {
                    CanvasMain.instance.setMainUiEnabled(_uiEnabled);
                    if (CanvasMain.instance.canvas_tooltip != null)
                        CanvasMain.instance.canvas_tooltip.gameObject.SetActive(_savedTooltip);
                    _uiHidden = false;
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Error("RestoreVanillaUi failed: " + e);
            }
        }

        private void Build(bool closeEntry)
        {
            if (_root == null)
            {
                _root = new GameObject("GalaxyRoot");
                _root.transform.position = new Vector3(0f, 0f, RootZ);
                DontDestroyOnLoad(_root);

                GameObject camObj = new GameObject("GalaxyCamera");
                camObj.transform.SetParent(_root.transform, false);
                _camera = camObj.AddComponent<Camera>();
                _camera.depth = 10f;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(0.008f, 0.012f, 0.03f);
                _camera.cullingMask = 1 << GalaxyLayer;
                _camera.nearClipPlane = 0.05f;
                _camera.farClipPlane = 5000f;
                _camera.fieldOfView = 50f;
                _camera.allowHDR = false;
                _camera.allowMSAA = true;
                Light fill = camObj.AddComponent<Light>();
                fill.type = LightType.Directional;
                fill.cullingMask = 1 << GalaxyLayer;
                fill.color = Color.white;
                fill.intensity = 0.85f;
                fill.shadows = LightShadows.None;

                BuildStarfield();
                BuildStar();
                BuildPlanets();
                BuildSpaceflight();
                BuildCamera(closeEntry);
            }
        }

        private void BuildCamera(bool closeEntry)
        {
            if (_camera == null) return;
            _target = Vector3.zero;
            UpdatePlanets();
            Select(GalaxyRuntime.LoadedPlanet);
            _distance = 130f;
            if (closeEntry)
            {
                float zoom = MoveCamera.instance.main_camera.orthographicSize;
                float tan = Mathf.Tan(_camera.fieldOfView * .5f * Mathf.Deg2Rad);
                _distance = FlightCurve.EntryDistance(zoom, Mathf.Max(1, MapBox.height),
                    _selected.data.visualRadius, tan, MinZoomDistance());
            }
            _yaw = 28f;
            _pitch = 22f;
            _target = _selected.go.transform.localPosition;
            _camera.transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0);
            _camera.transform.localPosition = _target - _camera.transform.localRotation * Vector3.forward * _distance;
        }

        private void BuildStarfield()
        {
            Shader shader;
            Cubemap cube;
            if (AtmosphereShader.Sky(out shader, out cube))
            {
                var material = Own(new Material(shader));
                material.SetTexture("_Tex", cube);
                _camera.gameObject.AddComponent<Skybox>().material = material;
                _camera.clearFlags = CameraClearFlags.Skybox;
                GalaxyLog.Info("Skybox active: " + cube.name + " " + cube.width);
                return;
            }
            GalaxyLog.Warn("Skybox unavailable, using fallback panorama");
            _starfieldTexture = SkyTexture();
            GameObject sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sky.name = "Starfield";
            sky.GetComponent<MeshFilter>().sharedMesh = Own(GlobeMesh.Create());
            _vault = sky.transform;
            _vault.rotation = Quaternion.Euler(0, 208, 0);
            sky.transform.SetParent(_root.transform, false);
            sky.transform.localScale = Vector3.one * 4000f;
            Collider collider = sky.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            Renderer renderer = sky.GetComponent<Renderer>();
            Material mat = Own(new Material(Shader.Find("Sprites/Default")));
            mat.mainTexture = _starfieldTexture;
            mat.color = Color.white;
            mat.renderQueue = 1000;
            renderer.material = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetLayer(sky);
        }

        private void BuildStar()
        {
            float radius = _save.star == null ? 3f : _save.star.visualRadius;
            Color starColor = ParseColor(_save.star == null ? "#FFF2C4" : _save.star.colorHex, new Color(1f, 0.95f, 0.7f));
            _star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _star.name = "Star";
            _star.transform.SetParent(_root.transform, false);
            _star.transform.localScale = Vector3.one * radius * 2f;
            Collider collider = _star.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            _star.GetComponent<MeshFilter>().sharedMesh = Own(GlobeMesh.Create());
            Renderer renderer = _star.GetComponent<Renderer>();
            Shader shader = AtmosphereShader.LoadSun() ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material mat = Own(new Material(shader));
            var sun = LoadArt("Sun.jpg");
            mat.mainTexture = sun != null ? Own(sun) : Texture2D.whiteTexture;
            if (mat.HasProperty("_Color")) mat.color = Color.Lerp(Color.white, starColor, .45f);
            mat.renderQueue = shader.name == "Sprites/Default" ? 2501 : 2000;
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetLayer(_star);

            GameObject lightObj = new GameObject("StarLight");
            lightObj.transform.SetParent(_root.transform, false);
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 500f;
            light.intensity = 0.4f;
            light.cullingMask = 1 << GalaxyLayer;
            light.color = starColor;
            light.shadows = LightShadows.None;
            SetLayer(lightObj);

        }

        private void BuildPlanets()
        {
            if (_save.planets == null) return;
            Mesh globe = Own(GlobeMesh.Create());
            for (int i = 0; i < _save.planets.Count; i++)
            {
                PlanetData p = _save.planets[i];
                if (p == null) continue;

                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Planet_" + p.id;
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(_root.transform, false);
                go.transform.localScale = Vector3.one * p.visualRadius * 2f;
                Renderer renderer = go.GetComponent<Renderer>();
                go.GetComponent<MeshFilter>().sharedMesh = globe;
                Texture2D surface = PlanetSnapshot.Get(p);
                if (surface != null) GalaxyLog.Info("using snapshot for " + p.id);
                Texture2D map = surface != null ? surface : (p.id == "moon" ? LunarTexture(p) : SurfaceTexture(p));
                Material mat = CreatePlanetSurfaceMaterial(p, map);
                if (mat == null) mat = Own(GlobeMesh.MaterialFor(map));
                mat.renderQueue = mat.shader.name == "Sprites/Default" ? 2501 : 2000;
                renderer.material = mat;
                SetLayer(go);

                PlanetView pv = new PlanetView();
                pv.data = p;
                pv.go = go;
                pv.renderer = renderer;
                pv.surfaceMaterial = mat;
                pv.hasSnapshot = surface != null;
                pv.angle = p.orbitPhase * Mathf.PI * 2f;
                _planets.Add(pv);
                go.transform.localRotation = Quaternion.Euler(0, 0, p.axialTilt);
                AddAtmosphere(pv, globe);
                AddClouds(pv, globe);
                if (p.hasRing) BuildRings(go.transform);
                for (int j = 0; p.id != "earth" && j < Mathf.Min(4, p.moonCount); j++)
                {
                    var moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    moon.name = "Moon";
                    moon.transform.SetParent(go.transform, false);
                    moon.transform.localScale = Vector3.one * 0.14f;
                    moon.transform.localPosition = Quaternion.Euler(0, j * 137f, 0) * Vector3.right * (1.25f + j * 0.23f);
                    Destroy(moon.GetComponent<Collider>());
                    moon.GetComponent<Renderer>().sharedMaterial = GetMoonMaterial();
                    SetLayer(moon);
                }

                if (GalaxyCfg.ShowOrbitLines)
                {
                    _orbits.Add(BuildOrbit(p));
                }
            }
        }

        private LineRenderer BuildOrbit(PlanetData p)
        {
            GameObject go = new GameObject("Orbit_" + p.id);
            go.transform.SetParent(_root.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 320;
            line.startWidth = 1f;
            line.endWidth = 1f;
            line.widthMultiplier = .08f;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            Shader shader = Shader.Find("Sprites/Default");
            Material mat = Own(new Material(shader));
            mat.color = Color.white;
            line.material = mat;
            line.startColor = new Color(0.35f, 0.6f, 0.75f, 0.35f);
            line.endColor = new Color(0.35f, 0.6f, 0.75f, 0.15f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            SetLayer(go);
            UpdateOrbit(line, p);
            return line;
        }

        private void UpdateOrbit(LineRenderer line, PlanetData p)
        {
            float inclination = p.inclination * Mathf.Deg2Rad;
            for (int i = 0; i < line.positionCount; i++)
            {
                float a = (float)i / line.positionCount * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(a) * p.orbitRadius, 0f, Mathf.Sin(a) * p.orbitRadius);
                pos = Quaternion.Euler(inclination, 0f, 0f) * pos;
                line.SetPosition(i, pos);
            }
        }

        private void Update()
        {
            if (!Active || _save == null || PlanetSwitcher.Switching || TransitionFx.Busy) return;
            SetSunShaderGlobal();
            PumpBakes();
            if (Input.GetKeyDown(KeyCode.Escape)) ReturnToMap();
            if (InFlight)
            {
                try { AdvanceFlight(); }
                catch (Exception e) { GalaxyLog.Error("Flight aborted: " + e); Hide(); }
                return;
            }
            // Input refers to the frame on screen, before this tick's orbital motion.
            HandleSelection();
            if (InFlight || PlanetSwitcher.Switching || TransitionFx.Busy || !Active) return;
            UpdatePlanets();
            UpdateSpaceflight();
            UpdateCamera(Time.unscaledDeltaTime);
            if (_distance <= (Selected != null && Selected.id == "moon" ? 0.65f : 6f)
                && Input.mouseScrollDelta.y > 0.01f)
            {
                if (!EventSystemBlocked() && Selected != null) PlanetSwitcher.Enter(Selected);
                return;
            }
        }

        private float OrbitalAngle(PlanetData p)
        {
            float speed = p.orbitPeriod <= 0.01f ? 0.1f : Mathf.PI * 2f / p.orbitPeriod;
            return p.orbitPhase * Mathf.PI * 2f + (float)(_save.orbitClock * speed % (Math.PI * 2));
        }

        private static Vector3 OrbitalOffset(PlanetData p, float angle)
        {
            return Quaternion.Euler(p.inclination, 0f, 0f) *
                new Vector3(Mathf.Cos(angle) * p.orbitRadius, 0f, Mathf.Sin(angle) * p.orbitRadius);
        }

        private void UpdatePlanets()
        {
            if (!Config.paused) _save.orbitClock += Time.unscaledDeltaTime;
            Vector3 earth = Vector3.zero;
            // Compute the parent first even if a save has reordered the bodies.
            for (int i = 0; i < _planets.Count; i++)
            {
                PlanetData parent = _planets[i].data;
                if (parent.id != "earth") continue;
                earth = OrbitalOffset(parent, OrbitalAngle(parent));
                break;
            }
            for (int i = 0; i < _planets.Count; i++)
            {
                PlanetView pv = _planets[i];
                PlanetData p = pv.data;
                pv.angle = OrbitalAngle(p);
                Vector3 pos = OrbitalOffset(p, pv.angle);
                if (p.id == "moon")
                {
                    pos += earth;
                    if (i < _orbits.Count) _orbits[i].transform.localPosition = earth;
                }
                // Track orbital displacement exactly even at close zoom. Smooth
                // only deliberate focus, angle and distance changes.
                if (pv == _selected) _camera.transform.localPosition += pos-pv.go.transform.localPosition;
                pv.go.transform.localPosition = pos;
                if (!Config.paused) pv.go.transform.Rotate(Vector3.up, (p.rotationPeriod <= 0.01f ? 10f : 360f / p.rotationPeriod) * Time.deltaTime, Space.Self);
            }
        }

        private void UpdateCamera(float dt)
        {
            if (_camera == null) return;

            bool overUi = EventSystemBlocked();
            if (_dragging && Input.GetMouseButton(0))
            {
                _yaw += Input.GetAxis("Mouse X") * 3f;
                _pitch -= Input.GetAxis("Mouse Y") * 3f;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            }

            float scroll = overUi ? 0f : Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                _distance *= Mathf.Pow(0.85f, scroll);
                // Stop at 2.5 planet radii so the thin physical limb glow can
                // still be seen on the smaller worlds.
                _distance = Mathf.Clamp(_distance, MinZoomDistance(), 400f);
            }

            if (_selected != null)
            {
                _target = _selected.go.transform.localPosition;
            }
            else if (TryGetSelectedCraftPosition(out Vector3 craftPosition))
            {
                _target = craftPosition;
            }
            else
            {
                _target = Vector3.zero;
            }

            // A newly selected larger planet can otherwise swallow the camera
            // when the player was zoomed in on a smaller one.
            _distance = Mathf.Max(_distance, MinZoomDistance());

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desired = _target - rot * Vector3.forward * _distance;
            float lerp = 1f - Mathf.Exp(-10f * Mathf.Max(0.001f, dt));
            _camera.transform.localPosition = Vector3.Lerp(_camera.transform.localPosition, desired, lerp);
            _camera.transform.localRotation = Quaternion.Slerp(_camera.transform.localRotation,rot,lerp);
        }

        private float MinZoomDistance()
        {
            if (_selected == null) return 4f;
            return Mathf.Max(0.5f, _selected.data.visualRadius * 2.5f);
        }

        // Screen-space labels and physics picking do not share the depth buffer.
        private bool BehindSun(Vector3 point)
        {
            if (_star == null) return false;
            Vector3 eye = _camera.transform.position;
            Vector3 ray = point - eye;
            Vector3 center = _star.transform.position - eye;
            float along = Vector3.Dot(center, ray);
            if (along <= 0 || along >= ray.sqrMagnitude) return false;
            float radius = _star.transform.lossyScale.x * .5f;
            return (center - ray * (along / ray.sqrMagnitude)).sqrMagnitude < radius * radius;
        }

        internal void ReserveBodies(List<Rect> areas, float scale)
        {
            for (int i=-1; i<_planets.Count; i++)
            {
                Transform body = i<0 ? _star.transform : _planets[i].go.transform;
                Vector3 point = _camera.WorldToScreenPoint(body.position);
                if (point.z<=0) continue;
                float radius = body.lossyScale.x*.5f;
                float pixels = _camera.WorldToScreenPoint(body.position+_camera.transform.up*radius).y-point.y;
                float r = Mathf.Max(3,pixels/scale)+2;
                areas.Add(new Rect(point.x/scale-r,point.y/scale-r,2*r,2*r));
            }
        }

        public Vector3 LabelPosition(int index)
        {
            var planet = _planets[index];
            if (BehindSun(planet.go.transform.position)) return Vector3.zero;
            return _camera.WorldToScreenPoint(planet.go.transform.position + _camera.transform.up * planet.data.visualRadius);
        }

        public PlanetData Selected
        {
            get { return _selected == null ? null : _selected.data; }
        }

        public void Overview()
        {
            ClearPointer();
            _selected = null;
            _selectedCraft = null;
            _pitch = 45f;
            _distance = 170f;
        }

        public void Select(PlanetData planet)
        {
            ClearPointer();
            _selectedCraft = null;
            if (planet == null)
            {
                _selected = null;
                return;
            }
            for (int i = 0; i < _planets.Count; i++)
            {
                if (_planets[i].data.id == planet.id)
                {
                    _selected = _planets[i];
                    return;
                }
            }
        }

        private void SetLayer(GameObject go)
        {
            go.layer = GalaxyLayer;
            for (int i = 0; i < go.transform.childCount; i++)
            {
                SetLayer(go.transform.GetChild(i).gameObject);
            }
        }

        // One reusable procedural asset per frame, outside the wheel handoff.
        private readonly Dictionary<string, Texture2D> _surfaces = new Dictionary<string, Texture2D>();
        private GalaxySave _preset;
        private Texture2D _sky;
        public static bool TexturesReady;

        public void WarmTextures()
        {
            Shader shader;
            Cubemap cube;
            if (_sky == null && !AtmosphereShader.Sky(out shader, out cube)) { SkyTexture(); return; }
            if (_preset == null) _preset = SolarSystemPreset.Create(1, 4);
            foreach (PlanetData p in _preset.planets)
                if (p.id != "moon" && !_surfaces.ContainsKey(p.id)) { SurfaceTexture(p); return; }
            TexturesReady = true;
        }

        private Texture2D SkyTexture()
        {
            if (_sky == null) _sky = LoadArt("Vault.jpg") ?? MakeStarfieldTexture(1024, 512);
            return _sky;
        }

        // The same seed drives the globe, the relief normal map and the playable terrain.
        private Texture2D LunarTexture(PlanetData moon)
        {
            Ground[] cells = PlanetRelief.Generate(_save.seed, moon);
            var pixels = new Color32[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                int shade = cells[i] == Ground.Basalt ? 100 : cells[i] == Ground.Rock ? 151 :
                    cells[i] == Ground.Hill ? 172 : cells[i] == Ground.Peak ? 196 : 210;
                pixels[i] = new Color32((byte)(shade + 3), (byte)shade, (byte)(shade - 5), 255);
            }
            Texture2D map = Own(new Texture2D(moon.Width, moon.Height, TextureFormat.RGBA32, true));
            GlobeMesh.Wrap(map);
            map.filterMode = FilterMode.Trilinear;
            map.SetPixels32(pixels);
            map.Apply(true);
            return map;
        }

        private Texture2D SurfaceTexture(PlanetData planet)
        {
            Texture2D result;
            if (_surfaces.TryGetValue(planet.id, out result)) return result;
            int size = GalaxyCfg.SurfaceTextureSize;
            return _surfaces[planet.id] = MakePlanetTexture(planet, size, size / 2);
        }

        private void OnDestroy()
        {
            if (Active) Hide();
            foreach (var texture in _surfaces.Values) Destroy(texture);
            if (_sky != null) Destroy(_sky);
            TexturesReady = false;
        }

        private Texture2D MakePlanetTexture(PlanetData p, int width, int height)
        {
            Color baseColor = ParseColor(p.colorHex, Color.gray);
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            GlobeMesh.Wrap(tex);
            tex.filterMode = FilterMode.Trilinear;
            Color[] pixels = new Color[width * height];
            float seed = (p.id.GetHashCode() & 0x7fffffff) * 0.001f;
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    Color c;
                    if (p.type == PlanetType.GasGiant || p.type == PlanetType.IceGiant)
                    {
                        float band = Mathf.Sin((v * 18f + seed) * Mathf.PI) * 0.5f + 0.5f;
                        float turbulence = Mathf.PerlinNoise(u * 6f + seed, v * 18f + seed) * 0.25f;
                        c = Color.Lerp(baseColor * 0.65f, baseColor * 1.15f, band + turbulence);
                    }
                    else
                    {
                        float n = Mathf.PerlinNoise(u * 8f + seed, v * 5f + seed);
                        float n2 = Mathf.PerlinNoise(u * 20f + seed, v * 14f + seed);
                        float land = n * 0.65f + n2 * 0.35f;
                        if (p.type == PlanetType.Ocean)
                        {
                            c = land > 0.56f
                                ? Color.Lerp(new Color(0.15f, 0.42f, 0.18f), new Color(0.55f, 0.5f, 0.32f), n2)
                                : Color.Lerp(new Color(0.03f, 0.18f, 0.42f), new Color(0.12f, 0.42f, 0.68f), n);
                        }
                        else if (p.type == PlanetType.Desert)
                        {
                            c = Color.Lerp(baseColor * 0.65f, baseColor * 1.2f, land);
                        }
                        else
                        {
                            c = Color.Lerp(baseColor * 0.55f, baseColor * 1.2f, land);
                        }
                    }
                    float polar = Mathf.Clamp01((Mathf.Abs(v - 0.5f) - 0.38f) * 12f);
                    c = Color.Lerp(c, new Color(0.85f, 0.9f, 0.95f), polar * 0.65f);
                    c.a = 1f;
                    pixels[y * width + x] = p.id == "earth" ? PolarIce.Shade(c,x,y,width,height) : c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        private Texture2D MakeStarfieldTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color[] pixels = new Color[width * height];
            Color bg = new Color(0.004f, 0.008f, 0.02f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            System.Random random = new System.Random(1234567);
            for (int i = 0; i < 2600; i++)
            {
                int x = random.Next(0, width);
                int y = random.Next(0, height);
                float b = 0.3f + (float)random.NextDouble() * 0.7f;
                float tint = 0.85f + (float)random.NextDouble() * 0.15f;
                pixels[y * width + x] = new Color(b * tint, b * tint, b, 1f);
            }
            // A faint milky-way band.
            for (int y = 0; y < height; y++)
            {
                float band = Mathf.Exp(-Mathf.Pow((y - height * 0.52f) / (height * 0.09f), 2f)) * 0.12f;
                for (int x = 0; x < width; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.02f, y * 0.06f) * 0.5f;
                    Color c = pixels[y * width + x];
                    pixels[y * width + x] = new Color(c.r + band * n, c.g + band * n, c.b + band * n * 1.2f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private Color ParseColor(string hex, Color fallback)
        {
            Color color;
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out color)) return color;
            return fallback;
        }
    }
}
