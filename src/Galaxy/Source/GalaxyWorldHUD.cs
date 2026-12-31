using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Galaxy
{
    /// <summary>
    /// Persistent Galaxy-only control HUD. Unlike GalaxyHUD (which belongs to
    /// the space view), this panel is visible on both the planet map and in
    /// the space view and can edit the selected country's space age, place a
    /// base manually and add/configure spacecraft.
    /// </summary>
    public class GalaxyWorldHUD : MonoBehaviour
    {
        public static GalaxyWorldHUD Instance;
        public static bool PlacementMode;
        private bool _renovating;

        private static readonly string[] AddKinds =
        {
            SpacecraftKind.Satellite, SpacecraftKind.Fighter, SpacecraftKind.Cannon, SpacecraftKind.Missile, SpacecraftKind.Station, SpacecraftKind.Probe,
            SpacecraftKind.Collector, SpacecraftKind.Crewed, SpacecraftKind.Colony
        };

        private GameObject _canvasGo;
        private Canvas _canvas;
        private RectTransform _panel;
        private ConsoleDrag _drag,_iconDrag;
        private RectTransform _launcher;
        private bool _expanded;
        private GameObject _ownedEvents;
        private Font _font, _fallback;
        private bool _built;
        private bool _visible;

        private long _selectedKingdomId = -1;
        private int _addKindIndex;
        private string _addTargetId;
        private int _newCrewCount = 3;
        private int _newPropulsion;
        private int _craftIndex;
        private string _selectedCraftId;
        private string _status = "";
        private float _statusUntil;
        private float _nextRefresh;
        private int _spaceVersion = -1;
        private bool _previousKingdomChosen;

        private Text _industryText;
        private Text _countryText, _tierText, _propText, _baseText;
        private Text _addTypeText, _addTargetText, _crewText, _newPropText;
        private Text _craftText, _craftPhaseText, _craftTargetText, _craftPropText, _statusText;
        private Image _baseIcon, _addIcon, _craftIcon;

        private readonly List<Kingdom> _kingdoms = new List<Kingdom>();
        private readonly List<Spacecraft> _crafts = new List<Spacecraft>();

        public static GalaxyWorldHUD Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("GalaxyWorldHUD");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Instance = go.AddComponent<GalaxyWorldHUD>();
            return Instance;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PlacementMode = false;
        }

        private void Update()
        {
            bool visible = !GalaxyRuntime.Disabled && GalaxyCfg.Enabled && Config.game_loaded &&
                !SmoothLoader.isLoading() && !PlanetSwitcher.Switching;
            if (visible != _visible)
            {
                _visible = visible;
                if (_canvasGo != null) _canvasGo.SetActive(visible);
                if (!visible) PlacementMode = false;
            }
            if (!visible) return;
            if (!_built) Build();
            if (_canvasGo == null) return;
            if (_drag != null) (_expanded?_drag:_iconDrag).Refresh();
            EnsureEventSystem();
            if(!_expanded){
                bool show=!GalaxyView.Active || GalaxyHUD.Instance==null || !GalaxyHUD.Instance.CommandOpen;
                if(_launcher!=null && _launcher.gameObject.activeSelf!=show)_launcher.gameObject.SetActive(show);
                return;
            }
            if (PlacementMode && GalaxyView.Active)
            {
                PlacementMode = false;
                SetStatus(L("已切换至宇宙视图，取消放置", "Space view opened; placement cancelled"));
            }
            HandlePlacement();
            if (Time.unscaledTime >= _nextRefresh || SpaceRuntime.Version != _spaceVersion)
            {
                _nextRefresh = Time.unscaledTime + 0.25f;
                _spaceVersion = SpaceRuntime.Version;
                RefreshUi();
            }
            if (Time.unscaledTime > _statusUntil && !PlacementMode && !string.IsNullOrEmpty(_status))
            {
                _status = "";
                RefreshUi();
            }
        }

        private string L(string zh, string en)
        {
            return GalaxyCfg.English ? en : zh;
        }

        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            GameObject go = new GameObject("GalaxyWorldHUD EventSystem");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _ownedEvents = go;
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        private Font FindFont()
        {
            try
            {
                if (CanvasMain.instance != null && CanvasMain.instance.canvas_ui != null)
                {
                    Text text = CanvasMain.instance.canvas_ui.GetComponentInChildren<Text>(true);
                    if (text != null && text.font != null) return text.font;
                }
            }
            catch (Exception) { }
            try { return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { return null; }
        }

        private void Build()
        {
            _built = true;
            _font = FindFont();
            if (_font == null || !_font.HasCharacter('星'))
            {
                if (_fallback == null)
                    _fallback = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
                if (_fallback != null) _font = _fallback;
            }
            _canvasGo = new GameObject("GalaxyWorldHUDCanvas");
            UnityEngine.Object.DontDestroyOnLoad(_canvasGo);
            _canvas = _canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 31002;
            CanvasScaler scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();
            RectTransform root = _canvasGo.GetComponent<RectTransform>();
            _panel = Panel(root, "GalaxyToolsPanel", GalaxyColors.Panel,
                new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, Vector2.zero);
            _panel.anchorMin=_panel.anchorMax=_panel.pivot=new Vector2(0f,1f);
            _panel.sizeDelta = new Vector2(392f, 596f);
            var launcher=ButtonAt(root,"GalaxyLauncher","",Vector2.zero,new Vector2(54f,54f),()=>Expand(true));
            _launcher=(RectTransform)launcher.transform;
            launcher.image.color=GalaxyColors.Panel;
            IconAt(_launcher,"Emblem",SpaceIcons.GetBase(),new Vector2(6f,-5f),new Vector2(42f,42f));
            _iconDrag=launcher.gameObject.AddComponent<ConsoleDrag>();
            _iconDrag.panel=_launcher;

            _baseIcon = IconAt(_panel, "BaseIcon", SpaceIcons.GetBase(), new Vector2(12f, -6f), new Vector2(34f, 34f));
            Text title = TextAt(_panel, "Title", L("星系控制台", "Galaxy Console"), 18, TextAnchor.MiddleLeft,
                new Vector2(58f, -8f), new Vector2(300f, 32f));
            title.color = GalaxyColors.Title;
            var handle=Panel(_panel,"DragHeader",Color.clear,new Vector2(0f,1f),new Vector2(0f,1f),
                new Vector2(0f,-42f),new Vector2(246f,0f));
            handle.GetComponent<Image>().raycastTarget=true;
            _drag=handle.gameObject.AddComponent<ConsoleDrag>();
            _drag.panel=_panel;
            _drag.positions=_iconDrag.positions;
            ButtonAt(_panel,"Minimize","−",new Vector2(346f,-8f),new Vector2(32f,30f),()=>Expand(false));
            ButtonAt(_panel, "Renovate", L("改建", "Renovate"), new Vector2(248f, -8f),
                new Vector2(94f, 30f), OnRenovate);

            _countryText = TextAt(_panel, "Country", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -46f), new Vector2(262f, 28f));
            ButtonAt(_panel, "CountryPrev", "<", new Vector2(280f, -45f), new Vector2(44f, 28f), OnCountryPrev);
            ButtonAt(_panel, "CountryNext", ">", new Vector2(330f, -45f), new Vector2(44f, 28f), OnCountryNext);

            _tierText = TextAt(_panel, "Tier", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -76f), new Vector2(240f, 26f));
            ButtonAt(_panel, "TierMinus", L("文明-", "Era-"), new Vector2(260f, -75f), new Vector2(58f, 28f), OnTierMinus);
            ButtonAt(_panel, "TierPlus", L("文明+", "Era+"), new Vector2(322f, -75f), new Vector2(58f, 28f), OnTierPlus);

            _propText = TextAt(_panel, "Propulsion", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -106f), new Vector2(240f, 26f));
            ButtonAt(_panel, "PropMinus", L("推进-", "Prop-"), new Vector2(260f, -105f), new Vector2(58f, 28f), OnPropMinus);
            ButtonAt(_panel, "PropPlus", L("推进+", "Prop+"), new Vector2(322f, -105f), new Vector2(58f, 28f), OnPropPlus);

            _baseText = TextAt(_panel, "Base", "", 14, TextAnchor.MiddleLeft,
                new Vector2(56f, -136f), new Vector2(226f, 30f));
            ButtonAt(_panel, "PlaceBase", L("放置基地", "Place base"), new Vector2(282f, -134f), new Vector2(94f, 32f),
                OnPlaceBase);

            Text addTitle = TextAt(_panel, "AddTitle", L("手动飞船", "Manual craft"), 16, TextAnchor.MiddleLeft,
                new Vector2(14f, -172f), new Vector2(200f, 28f));
            addTitle.color = GalaxyColors.Title;

            _addIcon = IconAt(_panel, "AddIcon", SpaceIcons.GetKind(AddKinds[0]), new Vector2(14f, -198f), new Vector2(28f, 28f));
            _addTypeText = TextAt(_panel, "AddType", "", 15, TextAnchor.MiddleLeft,
                new Vector2(52f, -198f), new Vector2(170f, 28f));
            ButtonAt(_panel, "AddTypePrev", "<", new Vector2(230f, -198f), new Vector2(38f, 28f), OnAddTypePrev);
            ButtonAt(_panel, "AddTypeNext", ">", new Vector2(274f, -198f), new Vector2(38f, 28f), OnAddTypeNext);

            _addTargetText = TextAt(_panel, "AddTarget", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -228f), new Vector2(250f, 28f));
            ButtonAt(_panel, "AddTargetPrev", "<", new Vector2(272f, -228f), new Vector2(38f, 28f), OnAddTargetPrev);
            ButtonAt(_panel, "AddTargetNext", ">", new Vector2(316f, -228f), new Vector2(38f, 28f), OnAddTargetNext);

            _crewText = TextAt(_panel, "CrewCount", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -258f), new Vector2(118f, 28f));
            ButtonAt(_panel, "CrewMinus", "-", new Vector2(132f, -258f), new Vector2(30f, 28f), OnCrewMinus);
            ButtonAt(_panel, "CrewPlus", "+", new Vector2(166f, -258f), new Vector2(30f, 28f), OnCrewPlus);
            _newPropText = TextAt(_panel, "NewProp", "", 15, TextAnchor.MiddleLeft,
                new Vector2(204f, -258f), new Vector2(94f, 28f));
            ButtonAt(_panel, "NewPropMinus", "-", new Vector2(300f, -258f), new Vector2(30f, 28f), OnNewPropMinus);
            ButtonAt(_panel, "NewPropPlus", "+", new Vector2(334f, -258f), new Vector2(30f, 28f), OnNewPropPlus);

            ButtonAt(_panel, "AddCraft", L("添加飞船", "Add craft"), new Vector2(14f, -292f), new Vector2(160f, 34f),
                OnAddCraft);
            ButtonAt(_panel,"Command",L("星际指挥","Command"),new Vector2(184,-292),new Vector2(190,34),()=>{
                var owner=GetSelectedProgram();
                if(PlanetSwitcher.Switching || TransitionFx.Busy || GalaxyView.InFlight || GalaxyRuntime.Save==null)return;
                Expand(false);
                if(!GalaxyView.Active)GalaxyView.Ensure().Show(GalaxyRuntime.Save);
                GalaxyHUD.Instance?.OpenCommand(owner?.key);
            });

            _craftIcon = IconAt(_panel, "CraftIcon", SpaceIcons.GetKind(AddKinds[0]), new Vector2(14f, -332f), new Vector2(28f, 28f));
            _craftText = TextAt(_panel, "Craft", "", 15, TextAnchor.MiddleLeft,
                new Vector2(50f, -332f), new Vector2(216f, 28f));
            ButtonAt(_panel, "CraftPrev", "<", new Vector2(268f, -332f), new Vector2(38f, 28f), OnCraftPrev);
            ButtonAt(_panel, "CraftNext", ">", new Vector2(312f, -332f), new Vector2(38f, 28f), OnCraftNext);

            _craftPhaseText = TextAt(_panel, "CraftPhase", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -362f), new Vector2(228f, 28f));
            ButtonAt(_panel, "CraftPhasePrev", L("相位-", "Phase-"), new Vector2(244f, -361f), new Vector2(64f, 28f),
                OnCraftPhasePrev);
            ButtonAt(_panel, "CraftPhaseNext", L("相位+", "Phase+"), new Vector2(312f, -361f), new Vector2(64f, 28f),
                OnCraftPhaseNext);

            _craftTargetText = TextAt(_panel, "CraftTarget", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -392f), new Vector2(228f, 28f));
            ButtonAt(_panel, "CraftTargetPrev", L("目标-", "Target-"), new Vector2(244f, -391f), new Vector2(64f, 28f),
                OnCraftTargetPrev);
            ButtonAt(_panel, "CraftTargetNext", L("目标+", "Target+"), new Vector2(312f, -391f), new Vector2(64f, 28f),
                OnCraftTargetNext);

            _craftPropText = TextAt(_panel, "CraftProp", "", 15, TextAnchor.MiddleLeft,
                new Vector2(14f, -422f), new Vector2(228f, 28f));
            ButtonAt(_panel, "CraftPropPrev", L("推进-", "Prop-"), new Vector2(244f, -421f), new Vector2(64f, 28f),
                OnCraftPropPrev);
            ButtonAt(_panel, "CraftPropNext", L("推进+", "Prop+"), new Vector2(312f, -421f), new Vector2(64f, 28f),
                OnCraftPropNext);

            _statusText = TextAt(_panel, "Status", "", 13, TextAnchor.UpperLeft,
                new Vector2(14f, -452f), new Vector2(364f, 40f));
            _statusText.color = GalaxyColors.Text;
            _industryText = TextAt(_panel, "Industry", "", 13, TextAnchor.UpperLeft,
                new Vector2(14f, -490f), new Vector2(364f, 102f));
            Expand(false);
        }

        internal void Minimize(){if(_expanded)Expand(false);}

        private void Expand(bool open)
        {
            _expanded=open;
            _panel.gameObject.SetActive(open);
            _launcher.gameObject.SetActive(!open);
            if(open){
                _drag.Refresh();
                RefreshUi();
            }else{
                PlacementMode=false;
                _iconDrag.Refresh();
            }
        }

        private void OnCountryPrev() { MoveCountry(-1); }
        private void OnCountryNext() { MoveCountry(1); }
        private void OnTierMinus() { ChangeTier(-1); }
        private void OnTierPlus() { ChangeTier(1); }
        private void OnPropMinus() { ChangePropulsion(-1); }
        private void OnPropPlus() { ChangePropulsion(1); }
        private void OnAddTypePrev() { ChangeAddType(-1); }
        private void OnAddTypeNext() { ChangeAddType(1); }
        private void OnAddTargetPrev() { ChangeAddTarget(-1); }
        private void OnAddTargetNext() { ChangeAddTarget(1); }
        private void OnCrewMinus() { _newCrewCount = Math.Max(2, _newCrewCount - 1); RefreshUi(); }
        private void OnCrewPlus() { _newCrewCount = Math.Min(5, _newCrewCount + 1); RefreshUi(); }
        private void OnNewPropMinus() { _newPropulsion = Math.Max(0, _newPropulsion - 1); RefreshUi(); }
        private void OnNewPropPlus() { _newPropulsion = Math.Min(3, _newPropulsion + 1); RefreshUi(); }
        private void OnCraftPrev() { MoveCraft(-1); }
        private void OnCraftNext() { MoveCraft(1); }
        private void OnCraftPhasePrev() { ChangeCraftPhase(-1); }
        private void OnCraftPhaseNext() { ChangeCraftPhase(1); }
        private void OnCraftTargetPrev() { ChangeCraftTarget(-1); }
        private void OnCraftTargetNext() { ChangeCraftTarget(1); }
        private void OnCraftPropPrev() { ChangeCraftProp(-1); }
        private void OnCraftPropNext() { ChangeCraftProp(1); }

        private void OnRenovate()
        {
            SpaceProgram p = GetSelectedProgram();
            if (GalaxyView.Active || p == null || SpaceTech.Stage(p) < SpaceTech.Renaissance)
            {
                SetStatus(L("文艺复兴后可在地表指定改建", "Select a surface building after the Renaissance unlocks"));
                return;
            }
            _renovating = true;
            PlacementMode = true;
            SetStatus(L("点击本国建筑安排改建，右键取消", "Click a building to renovate. Right-click cancels."));
        }

        private void OnPlaceBase()
        {
            if (PlacementMode)
            {
                PlacementMode = false;
                SetStatus(L("已取消放置", "Placement cancelled"));
                return;
            }
            if (GalaxyView.Active)
            {
                SetStatus(L("请先返回星球地表再放置基地", "Return to the planet surface first"));
                return;
            }
            if (GetSelectedKingdom() == null)
            {
                SetStatus(L("没有可选国家", "No country selected"));
                return;
            }
            _renovating = false;
            PlacementMode = true;
            SetStatus(L("点击地图放置航天基地，右键取消", "Click the map to place the base; right-click cancels"));
        }

        private void OnAddCraft()
        {
            Kingdom kingdom = GetSelectedKingdom();
            if (kingdom == null) { SetStatus(L("没有可选国家", "No country selected")); return; }
            string kind = AddKinds[_addKindIndex];
            string error;
            if (!SpaceRuntime.TryAddManualCraft(kingdom, kind, _addTargetId, _newPropulsion, _newCrewCount, out error))
            {
                SetStatus(error ?? L("添加失败", "Failed"));
                return;
            }
            SetStatus(kind==SpacecraftKind.Colony?L("殖民船已出发 · 单程","One-way colony flight launched"):SpacecraftKind.Weapon(kind)?KindName(kind)+L("已入轨"," deployed"):L("已添加飞船", "Craft added"));
            if(SpaceRuntime.Data.craft.Count>0)_selectedCraftId=SpaceRuntime.Data.craft[SpaceRuntime.Data.craft.Count-1].id;
            _craftIndex = 0;
            RefreshUi();
        }

        private void HandlePlacement()
        {
            if (!PlacementMode) return;
            if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
            {
                PlacementMode = false;
                SetStatus(L("已取消放置", "Placement cancelled"));
                return;
            }
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (BlocksPointer(Input.mousePosition)) return;
            WorldTile tile = null;
            try { tile = World.world.getMouseTilePos(); }
            catch (Exception) { }
            if (tile == null)
            {
                try
                {
                    Vector3 worldPos = World.world.camera.ScreenToWorldPoint(Input.mousePosition);
                    tile = World.world.GetTile((int)worldPos.x, (int)worldPos.y);
                }
                catch (Exception) { }
            }
            if (tile == null)
            {
                SetStatus(L("没有选中地块", "No tile under cursor"));
                return;
            }
            Kingdom kingdom = GetSelectedKingdom();
            string error;
            if (kingdom == null)
            {
                SetStatus(L("没有可选国家", "No country selected"));
                return;
            }
            if (_renovating)
            {
                PlacementMode = false;
                _renovating = false;
                SetStatus(CivicDevelopment.Begin(tile.building, kingdom, GetSelectedProgram())
                    ? L("改建已开工，等待居民完工", "Renovation assigned to workers")
                    : L("请选择未达本时代的本国房屋，城市须空闲", "Choose an eligible building in an idle city"));
                return;
            }
            if (SpaceRuntime.TryPlaceSpaceBase(kingdom, tile, out error))
            {
                PlacementMode = false;
                SetStatus(L("航天基地已放置", "Space base placed"));
                RefreshUi();
            }
            else
            {
                SetStatus(error ?? L("放置失败", "Placement failed"));
            }
        }

        private void SetStatus(string message)
        {
            _status = message ?? "";
            _statusUntil = Time.unscaledTime + 8f;
            if (_statusText != null) _statusText.text = _status;
        }

        private List<Kingdom> GetKingdoms()
        {
            _kingdoms.Clear();
            try
            {
                if (MapBox.instance != null && MapBox.instance.kingdoms != null)
                {
                    foreach (Kingdom kingdom in MapBox.instance.kingdoms)
                    {
                        if (kingdom == null || !kingdom.isAlive() || kingdom.wild) continue;
                        if (kingdom.cities == null || kingdom.cities.Count == 0) continue;
                        _kingdoms.Add(kingdom);
                    }
                }
            }
            catch (Exception) { }
            _kingdoms.Sort((a, b) =>
            {
                int p = b.getPopulationPeople().CompareTo(a.getPopulationPeople());
                return p != 0 ? p : a.id.CompareTo(b.id);
            });
            return _kingdoms;
        }

        private Kingdom GetSelectedKingdom()
        {
            GetKingdoms();
            if (_kingdoms.Count == 0) return null;
            for (int i = 0; i < _kingdoms.Count; i++)
                if (_kingdoms[i].id == _selectedKingdomId) return _kingdoms[i];
            _selectedKingdomId = _kingdoms[0].id;
            return _kingdoms[0];
        }

        private SpaceProgram GetSelectedProgram()
        {
            Kingdom kingdom = GetSelectedKingdom();
            if (kingdom == null) return null;
            return SpaceRuntime.EnsureProgramForKingdom(kingdom);
        }

        private void MoveCountry(int direction)
        {
            GetKingdoms();
            if (_kingdoms.Count == 0) return;
            int index = 0;
            for (int i = 0; i < _kingdoms.Count; i++)
                if (_kingdoms[i].id == _selectedKingdomId) { index = i; break; }
            index = (index + direction + _kingdoms.Count) % _kingdoms.Count;
            _selectedKingdomId = _kingdoms[index].id;
            _craftIndex = 0;
            _selectedCraftId = null;
            _previousKingdomChosen = false;
            SpaceProgram p = GetSelectedProgram();
            if (p != null) _newPropulsion = p.propulsionLevel;
            SetStatus(_kingdoms[index].name);
            RefreshUi();
        }

        private void ChangeTier(int delta)
        {
            Kingdom kingdom = GetSelectedKingdom();
            SpaceProgram p = GetSelectedProgram();
            if (kingdom == null || p == null) { SetStatus(L("没有可选国家", "No country selected")); return; }
            if (!SpaceRuntime.SetCivilizationStageForKingdom(kingdom, SpaceTech.Stage(p) + delta))
            {
                SetStatus(L("还缺基础建筑：", "Missing building: ") + p.missingBuilding);
                return;
            }
            SetStatus(L("文明阶段已修改", "Civilization era changed"));
            RefreshUi();
        }

        private void ChangePropulsion(int delta)
        {
            Kingdom kingdom = GetSelectedKingdom();
            SpaceProgram p = GetSelectedProgram();
            if (kingdom == null || p == null) { SetStatus(L("没有可选国家", "No country selected")); return; }
            SpaceRuntime.SetPropulsionForKingdom(kingdom, p.propulsionLevel + delta);
            SetStatus(L("推进等级已修改", "Propulsion changed"));
            RefreshUi();
        }

        private void ChangeAddType(int direction)
        {
            _addKindIndex = (_addKindIndex + direction + AddKinds.Length) % AddKinds.Length;
            _addTargetId = AddKinds[_addKindIndex]==SpacecraftKind.Colony && GalaxyRuntime.LoadedPlanetId=="earth"?"moon":null;
            RefreshUi();
        }

        private List<PlanetData> ValidTargets(string kind, PlanetData home)
        {
            List<PlanetData> list = new List<PlanetData>();
            if (home == null || GalaxyRuntime.Save == null) return list;
            if (SpacecraftKind.Local(kind))
            {
                list.Add(home);
                return list;
            }
            for (int i = 0; i < GalaxyRuntime.Save.planets.Count; i++)
            {
                PlanetData p = GalaxyRuntime.Save.planets[i];
                if (p == null || p.id == home.id) continue;
                if (kind == SpacecraftKind.Probe) list.Add(p);
                else if (kind == SpacecraftKind.Collector && SpaceRules.IsGasOrIce(p)) list.Add(p);
                else if ((kind == SpacecraftKind.Crewed || kind==SpacecraftKind.Colony) && SpaceRules.IsLandable(p)) list.Add(p);
            }
            return list;
        }

        private void ChangeAddTarget(int direction)
        {
            PlanetData home = GalaxyRuntime.LoadedPlanet;
            List<PlanetData> targets = ValidTargets(AddKinds[_addKindIndex], home);
            if (targets.Count == 0) { _addTargetId = null; RefreshUi(); return; }
            int index = 0;
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].id == _addTargetId) { index = i; break; }
            index = (index + direction + targets.Count) % targets.Count;
            _addTargetId = targets[index].id;
            RefreshUi();
        }

        private List<string> AllowedPhases(string kind)
        {
            List<string> list = new List<string>();
            if (SpacecraftKind.Local(kind)) list.Add(SpacecraftPhase.InOrbit);
            else if (kind == SpacecraftKind.Probe)
            {
                list.Add(SpacecraftPhase.Transfer);
                list.Add(SpacecraftPhase.InOrbit);
            }
            else if (kind == SpacecraftKind.Collector)
            {
                list.Add(SpacecraftPhase.Transfer);
                list.Add(SpacecraftPhase.Collecting);
            }
            else if (kind == SpacecraftKind.Crewed)
            {
                list.Add(SpacecraftPhase.Transfer);
                list.Add(SpacecraftPhase.Returning);
            }
            return list;
        }

        private SpaceProgram SelectedProgramForCraft(out Spacecraft craft)
        {
            craft = null;
            Kingdom kingdom = GetSelectedKingdom();
            if (kingdom == null) return null;
            SpaceProgram p = SpaceRuntime.EnsureProgramForKingdom(kingdom);
            if (p == null) return null;
            _crafts.Clear();
            SpaceSave data = SpaceRuntime.Data;
            if (data != null && data.craft != null)
            {
                for (int i = 0; i < data.craft.Count; i++)
                {
                    Spacecraft c = data.craft[i];
                    if (c != null && c.ownerKey == p.key && !(c.kind==SpacecraftKind.Colony && c.crewRestored)) _crafts.Add(c);
                }
            }
            if (_crafts.Count == 0) { _selectedCraftId = null; _craftIndex = 0; return p; }
            if (_craftIndex < 0) _craftIndex = 0;
            if (_craftIndex >= _crafts.Count) _craftIndex = _crafts.Count - 1;
            if (!string.IsNullOrEmpty(_selectedCraftId))
            {
                for (int i = 0; i < _crafts.Count; i++)
                    if (_crafts[i].id == _selectedCraftId) { _craftIndex = i; break; }
            }
            craft = _crafts[_craftIndex];
            _selectedCraftId = craft.id;
            return p;
        }

        private void MoveCraft(int direction)
        {
            Spacecraft craft;
            SpaceProgram p = SelectedProgramForCraft(out craft);
            if (p == null || _crafts.Count == 0) return;
            _craftIndex = (_craftIndex + direction + _crafts.Count) % _crafts.Count;
            _selectedCraftId = _crafts[_craftIndex].id;
            RefreshUi();
        }

        private void ChangeCraftPhase(int direction)
        {
            Spacecraft craft;
            SelectedProgramForCraft(out craft);
            if (craft == null) return;
            List<string> phases = AllowedPhases(craft.kind);
            if (phases.Count == 0) return;
            int index = 0;
            for (int i = 0; i < phases.Count; i++) if (phases[i] == craft.phase) { index = i; break; }
            index = (index + direction + phases.Count) % phases.Count;
            string error;
            if (!SpaceRuntime.TryConfigureCraft(craft.id, craft.targetPlanetId, phases[index], craft.propulsionLevel, out error))
                SetStatus(error ?? L("修改失败", "Failed"));
            else SetStatus(L("飞船状态已修改", "Craft state changed"));
            RefreshUi();
        }

        private void ChangeCraftTarget(int direction)
        {
            Spacecraft craft;
            SelectedProgramForCraft(out craft);
            if (craft == null) return;
            PlanetData home = SpaceRules.FindPlanet(GalaxyRuntime.Save == null ? null : GalaxyRuntime.Save.planets, craft.homePlanetId);
            List<PlanetData> targets = ValidTargets(craft.kind, home);
            if (targets.Count == 0) return;
            int index = 0;
            for (int i = 0; i < targets.Count; i++) if (targets[i].id == craft.targetPlanetId) { index = i; break; }
            index = (index + direction + targets.Count) % targets.Count;
            string error;
            if (!SpaceRuntime.TryConfigureCraft(craft.id, targets[index].id, craft.phase, craft.propulsionLevel, out error))
                SetStatus(error ?? L("修改失败", "Failed"));
            else SetStatus(L("飞船目标已修改", "Craft target changed"));
            RefreshUi();
        }

        private void ChangeCraftProp(int direction)
        {
            Spacecraft craft;
            SelectedProgramForCraft(out craft);
            if (craft == null) return;
            int level = (craft.propulsionLevel + direction + 4) % 4;
            string error;
            if (!SpaceRuntime.TryConfigureCraft(craft.id, craft.targetPlanetId, craft.phase, level, out error))
                SetStatus(error ?? L("修改失败", "Failed"));
            else SetStatus(L("飞船推进已修改", "Craft propulsion changed"));
            RefreshUi();
        }

        private void RefreshUi()
        {
            if (!_built || _panel == null) return;
            _industryText.text = "";
            Kingdom kingdom = GetSelectedKingdom();
            if (kingdom == null)
            {
                _countryText.text = L("无可用国家", "No living country");
                _tierText.text = ""; _propText.text = ""; _baseText.text = "";
                _addTypeText.text = ""; _addTargetText.text = ""; _crewText.text = ""; _newPropText.text = "";
                _craftText.text = ""; _craftPhaseText.text = ""; _craftTargetText.text = ""; _craftPropText.text = "";
                _statusText.text = PlacementMode ? L("点击地图放置航天基地，右键取消", "Click the map to place the base; right-click cancels") : _status;
                return;
            }
            SpaceProgram p = SpaceRuntime.EnsureProgramForKingdom(kingdom);
            if (p == null)
            {
                _countryText.text = L("国家: ", "Country: ") + kingdom.name;
                _tierText.text = L("等待星系数据...", "Waiting for galaxy data...");
                _propText.text = "";
                _baseText.text = "";
                _addIcon.sprite = SpaceIcons.GetKind(AddKinds[_addKindIndex]);
                _addTypeText.text = L("类型: ", "Type: ") + KindName(AddKinds[_addKindIndex]);
                _addTargetText.text = L("目标: -", "Target: -");
                _crewText.text = L("船员: ", "Crew: ") + _newCrewCount;
                _newPropText.text = L("推进: ", "Prop: ") + _newPropulsion;
                _craftIcon.sprite = SpaceIcons.GetKind(AddKinds[_addKindIndex]);
                _craftText.text = L("飞船: -", "Craft: -");
                _craftPhaseText.text = L("相位: -", "Phase: -");
                _craftTargetText.text = L("目标: -", "Target: -");
                _craftPropText.text = L("推进: -", "Prop: -");
                _statusText.text = SpaceRuntime.UnsupportedSchema
                    ? L("航天旁路版本不支持", "Unsupported space save version")
                    : L("正在等待星系数据...", "Waiting for galaxy data...");
                return;
            }
            if (!_previousKingdomChosen)
            {
                _newPropulsion = p.propulsionLevel;
                _newCrewCount = Math.Max(2, Math.Min(5, GalaxyCfg.SpaceCrewCount));
                _previousKingdomChosen = true;
            }
            _countryText.text = L("国家: ", "Country: ") + kingdom.name + "  (" + _kingdoms.Count + ")";
            int stage = SpaceTech.Stage(p);
            if (stage == SpaceTech.Medieval && !SpaceTech.CityComplete(p))
                _industryText.text = L("全国建成篝火、仓库、民居和议事厅各一座。\n基础等级即可，帐篷也算民居。",
                    "Build a bonfire, stockpile, home and hall.\nAny tier counts, including tents.");
            if (stage >= SpaceTech.Renaissance)
            {
                _industryText.color = GalaxyColors.Text;
                _industryText.text = L("本时代建筑 ", "Current architecture ") +
                    p.upgradedBuildings + "/" + p.civicBuildings + (stage==5?L(" · 食品合成厂 "," · Food plants ")+p.foodPlants:L(" · 居民逐栋改建", " · Worker renovations"));
            }
            if (stage >= 2)
            {
                IndustryState g = p.industry;
                _industryText.color = g.power < g.demand ? GalaxyColors.Accent : GalaxyColors.Text;
                _industryText.text += L("\n电力 ", "\nPower ") + g.power + "/" + g.demand +
                    L("   钢材 ", "   Steel ") + g.steel + L("   零件 ", "   Parts ") + g.parts +
                    L("   电厂燃料 ", "   Plant fuel ") + g.fuel +
                    L("\n电工 ", "\nOperators ") + g.operators.Count + "/" + g.plants +
                    L("   冶金工 ", "   Smelters ") + g.metallurgists.Count + "/" + g.mills +
                    L("   工程师 ", "   Engineers ") + g.engineers.Count + "/" + g.factories +
                    "\n" + IndustryHint(p);
            }
            if (stage >= 3)
            {
                LaunchDepot depot = p.depot;
                string state = p.baseStatus != SpaceBaseStatus.Operational ? L("基地停工", "Offline") :
                    depot.shortMetal && depot.shortWood ? L("缺金属和木材", "Need metal/wood") :
                    depot.shortWood ? L("缺木材", "Need wood") :
                    depot.shortMetal ? L("缺金属", "Need metal") :
                    depot.rockets == LaunchDepot.MaxRockets ? L("满库", "Full") :
                    L("组装 ", "Build ") + depot.assembly + "/3";
                _industryText.text += L("\n火箭 ", "\nRockets ") + depot.rockets + "/3   " +
                    L("推进剂 ", "Fuel ") + depot.propellant + "/36   " + state;
            }
            _industryText.text+=L("\n载具工厂 ","\nWorks ")+p.vehiclePlants+L("   战车 ","   Vehicles ")+p.landUnits+
                L("   飞机 ","   Aircraft ")+p.airUnits+"  "+Arsenal.Name(stage,0,GalaxyCfg.English);
            _tierText.text = L("文明: ", "Era: ") + SpaceTech.StageName(stage, GalaxyCfg.English) +
                "  " + (stage + 1) + "/" + (SpaceTech.MaxStage + 1);
            _propText.text = L("推进: ", "Propulsion: ") + PropulsionName(p.propulsionLevel) + "  " + p.propulsionLevel + "/3";
            _baseText.text = L("基地: ", "Base: ") + BaseName(p.baseStatus) +
                (string.IsNullOrEmpty(p.baseCityName) ? "" : " · " + p.baseCityName);
            _baseText.color = p.baseStatus == SpaceBaseStatus.Operational ? GalaxyColors.Ready
                : (p.baseStatus == SpaceBaseStatus.UnderConstruction ? GalaxyColors.Title : GalaxyColors.Text);

            string addKind = AddKinds[_addKindIndex];
            _addIcon.sprite = SpaceIcons.GetKind(addKind);
            _addTypeText.text = L("类型: ", "Type: ") + KindName(addKind);
            PlanetData home = GalaxyRuntime.LoadedPlanet;
            List<PlanetData> addTargets = ValidTargets(addKind, home);
            if (addTargets.Count == 0) _addTargetId = null;
            else if (string.IsNullOrEmpty(_addTargetId) || addTargets.FindIndex(x => x.id == _addTargetId) < 0)
                _addTargetId = addTargets[0].id;
            _addTargetText.text = L("目标: ", "Target: ") + (string.IsNullOrEmpty(_addTargetId) ? L("无", "none") : PlanetName(_addTargetId));
            _crewText.text = L("船员: ", "Crew: ") + _newCrewCount;
            _newPropText.text = L("推进: ", "Prop: ") + _newPropulsion;

            Spacecraft craft;
            SpaceProgram cp = SelectedProgramForCraft(out craft);
            if (craft == null)
            {
                _craftIcon.sprite = SpaceIcons.GetKind(addKind);
                _craftText.text = L("飞船: 无", "Craft: none");
                _craftPhaseText.text = L("相位: -", "Phase: -");
                _craftTargetText.text = L("目标: -", "Target: -");
                _craftPropText.text = L("推进: -", "Prop: -");
            }
            else
            {
                _craftIcon.sprite = SpaceIcons.GetKind(craft.kind);
                _craftText.text = L("飞船: ", "Craft: ") + craft.name + "  " + (_craftIndex + 1) + "/" + _crafts.Count;
                _craftPhaseText.text = L("相位: ", "Phase: ") + PhaseName(craft.phase);
                if(craft.frontierShip || craft.kind==SpacecraftKind.Fighter || craft.hullDamage>0)
                    _craftPhaseText.text+=L(" · 耐久 "," · Hull ")+(OrbitalCombat.Hull(craft)-craft.hullDamage)+"/"+OrbitalCombat.Hull(craft);
                if(craft.kind==SpacecraftKind.Colony && craft.phase==SpacecraftPhase.InOrbit)
                    _craftPhaseText.text=L("等待登陆","Awaiting landing");
                var defense=SpaceRuntime.FindProgram(craft.ownerKey);
                if(OrbitalFire.Ready(craft,defense))
                    _craftPhaseText.text+=OrbitalFire.Guided(craft,defense)?L(" · 天基导弹"," · Missile"):L(" · 轨道炮"," · Cannon");
                _craftTargetText.text = L("目标: ", "Target: ") + PlanetName(craft.targetPlanetId);
                _craftPropText.text = L("推进: ", "Prop: ") + PropulsionName(craft.propulsionLevel);
            }
            _statusText.text = PlacementMode
                ? _status
                : (string.IsNullOrEmpty(_status) ? TechSummary(p) : _status);
        }

        private string IndustryHint(SpaceProgram p)
        {
            IndustryState g = p.industry;
            if (SpaceTechBuildings.MissingIndustry(p) != null)
                return g.buildHint ?? L("正在检查工业用地与物资", "Checking sites and resources");
            if (g.operators.Count == 0 || g.metallurgists.Count == 0 || g.engineers.Count == 0)
                return L("缺少工人，需本城成年平民", "Needs local adult civilians");
            if (g.power == 0 && g.demand > 0)
                return L("等待供电，需一城木材至少9", "Power requires 9 wood in one city");
            if (g.shortOre)
                return L("冶炼需一城金属至少3或石料至少9", "Need 3 metal or 9 stone in one city");
            if (g.power < g.demand)
                return L("供电紧张，机械厂优先用电", "Low power. Machine works first");
            return L("自动发射可用2零件降低25%失败风险", "2 parts reduce launch risk by 25%");
        }

        private string TechSummary(SpaceProgram p)
        {
            if (p == null) return "";
            string next = SpaceTech.Next(p);
            if (next == SpaceTech.MedievalMilestone || next == SpaceTech.RenaissanceMilestone)
            {
                string line = L("时代发展 ", "Era progress ") + (int)p.techProgress + "/" +
                    (int)SpaceTech.Goal(next) + " → " + SpaceTech.Name(next, GalaxyCfg.English);
                if (p.population < SpaceTech.RequiredPopulation(p, next))
                    line += L("  需人口 ", "  Need ") + SpaceTech.RequiredPopulation(p, next);
                if (next == SpaceTech.MedievalMilestone)
                    return line + L("\n古典时期 · 使用原版建筑", "\nClassical city · original buildings");
                return line + L("\n基础建筑 ", "\nBasic buildings ") + p.medievalComplete + "/" +
                    p.medievalTotal + (SpaceTech.CityComplete(p) ? L("  已建齐", "  Complete") :
                    L("  尚缺 ", "  Missing ") + p.missingBuilding);
            }
            string labs = L("科研点: ", "Research: ") + Math.Max(0, p.labs);
            if (string.IsNullOrEmpty(next))
                return L("科技: 全部完成", "Tech: complete") + "   " + labs;
            int need = SpaceTech.RequiredPopulation(p, next);
            string hint;
            if (GalaxyCfg.SpaceResearchMultiplier <= 0)
                hint = L("研究已在设置中暂停", "Research disabled in settings");
            else if (p.population < need)
                hint = L("研究暂停，人口 ", "Population needed ") + p.population + "/" + need;
            else if (SpaceTech.NeedsIndustrialProof(p, next))
                hint = L("晋级需产出零件，或电厂、钢厂和探空", "Build parts or power + mill + sounding");
            else if (p.population < SpaceTech.TargetPopulation(p, next))
                hint = L("研究较慢，建议人口达到 ", "Slow research. Target population ") +
                    SpaceTech.TargetPopulation(p, next);
            else if (SpaceTech.Prepared(p, next))
                hint = L("发展条件已满足", "Development conditions met");
            else if (next == SpaceTech.SpaceEngineering)
                hint = L("供电或生产钢材可加速", "Power or steel speeds research");
            else if (next == SpaceTech.OrbitalEngineering)
                hint = L("完成探空或制造零件可加速", "Sounding or parts speed research");
            else
                hint = L("增加科研建筑可加速", "Research buildings speed progress");
            return L("科技: ", "Tech: ") + SpaceTech.Name(next, GalaxyCfg.English) + " " +
                (int)p.techProgress + "/" + (int)SpaceTech.Goal(next) + "   " + labs + "\n" + hint;
        }

        private string KindName(string kind)
        {
            if(FrontierText.Kind(kind)!=null)return FrontierText.Kind(kind);
            switch (kind)
            {
                case SpacecraftKind.Fighter: return L("轨道战斗机","Orbital fighter");
                case SpacecraftKind.Cannon: return L("轨道炮平台","Orbital gun");
                case SpacecraftKind.Missile: return L("制导导弹平台","Missile platform");
                case SpacecraftKind.Satellite: return L("卫星", "Satellite");
                case SpacecraftKind.Station: return L("空间站", "Station");
                case SpacecraftKind.Probe: return L("探测器", "Probe");
                case SpacecraftKind.Collector: return L("采集器", "Collector");
                case SpacecraftKind.Colony: return L("殖民船","Colony ship");
                case SpacecraftKind.Crewed: return L("载人飞船", "Crewed ship");
                case SpacecraftKind.Sounding: return L("探空火箭", "Sounding rocket");
                default: return kind ?? "?";
            }
        }

        private string PhaseName(string phase)
        {
            switch (phase)
            {
                case SpacecraftPhase.Launching: return L("发射中", "Launching");
                case SpacecraftPhase.Transfer: return L("转移", "Transfer");
                case SpacecraftPhase.InOrbit: return L("在轨", "In orbit");
                case SpacecraftPhase.Collecting: return L("采集", "Collecting");
                case SpacecraftPhase.Returning: return L("返航", "Returning");
                case SpacecraftPhase.Returned: return L("已返回", "Returned");
                case SpacecraftPhase.Derelict: return L("废弃", "Derelict");
                default: return phase ?? "?";
            }
        }

        private string TierName(int tier)
        {
            switch (tier)
            {
                case 1: return L("探空", "Sounding");
                case 2: return L("卫星", "Satellite");
                case 3: return L("轨道", "Orbital");
                case 4: return L("行星际", "Interplanetary");
                default: return L("未起步", "Not started");
            }
        }

        private string PropulsionName(int level)
        {
            switch (level)
            {
                case 1: return L("离子", "Ion");
                case 2: return L("核裂变", "Fission");
                case 3: return L("核聚变", "Fusion");
                default: return L("化学", "Chemical");
            }
        }

        private string BaseName(string status)
        {
            switch (status)
            {
                case SpaceBaseStatus.UnderConstruction: return L("建设中", "Under construction");
                case SpaceBaseStatus.Operational: return L("已建成", "Operational");
                case SpaceBaseStatus.Lost: return L("已失去", "Lost");
                case SpaceBaseStatus.Captured: return L("被占领", "Captured");
                default: return L("无", "None");
            }
        }

        private string PlanetName(string id)
        {
            if (string.IsNullOrEmpty(id)) return L("无", "none");
            if (GalaxyRuntime.Save != null)
            {
                for (int i = 0; i < GalaxyRuntime.Save.planets.Count; i++)
                {
                    PlanetData p = GalaxyRuntime.Save.planets[i];
                    if (p != null && p.id == id) return L(p.name, p.nameEn);
                }
            }
            return id;
        }

        public static bool BlocksPointer(Vector2 screenPoint)
        {
            GalaxyWorldHUD hud = Instance;
            if (hud == null || !hud._visible || hud._panel == null) return false;
            var drag=hud._expanded?hud._drag:hud._iconDrag;
            return drag!=null && drag.panel.gameObject.activeInHierarchy && (drag.Active || RectTransformUtility.RectangleContainsScreenPoint(drag.panel,screenPoint,null));
        }

        // Tiny UI helpers, matching the game's Runtime-built HUD style.
        private RectTransform Panel(RectTransform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        private Text TextAt(RectTransform parent, string name, string value, int size, TextAnchor anchor,
            Vector2 position, Vector2 dimensions)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = dimensions;
            Text text = go.GetComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = anchor;
            text.text = value;
            text.color = Color.white;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private Button ButtonAt(RectTransform parent, string name, string label, Vector2 position,
            Vector2 dimensions, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = dimensions;
            Image image = go.GetComponent<Image>();
            image.color = GalaxyColors.Button;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = GalaxyColors.Hover;
            colors.pressedColor = GalaxyColors.Pressed;
            button.colors = colors;
            button.onClick.AddListener(action);
            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.SetParent(rt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            Text text = textGo.GetComponent<Text>();
            text.font = _font;
            text.fontSize = 13;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = label;
            text.color = Color.white;
            text.supportRichText = false;
            text.raycastTarget = false;
            return button;
        }

        private Image IconAt(RectTransform parent, string name, Sprite sprite, Vector2 position, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }
}
