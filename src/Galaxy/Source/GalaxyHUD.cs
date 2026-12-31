using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Galaxy
{
    /// <summary>
    /// Runtime-built uGUI HUD for the system view. It deliberately uses the
    /// game's own font so Chinese labels render correctly.
    /// </summary>
    public partial class GalaxyHUD : MonoBehaviour
    {
        public static GalaxyHUD Instance;

        private bool _english;
        private string L(string zh, string en) { return _english ? en : zh; }
        private GalaxyView _view;
        private GalaxySave _save;
        private GameObject _canvasGo;
        private Canvas _canvas;
        private CanvasGroup _opacity;

        public void Fade(float alpha, bool interactive)
        {
            if (_opacity == null) return;
            _opacity.alpha = alpha;
            _opacity.blocksRaycasts = _opacity.interactable = interactive;
        }
        private Font _font, _fallback;
        private Text _timeText;
        private int _shownMonth;
        private Text _infoText;
        private Text _hintText;
        private Text _pauseText;
        private RectTransform _sizePanel;
        private readonly Button[] _sizeButtons = new Button[4];
        private readonly List<Text> _rowTexts = new List<Text>();
        private readonly List<Image> _rowImages = new List<Image>();
        private GameObject _ownedEvents;
        private PlanetData _lastSelected;
        private bool _savedPaused;
        private bool _pauseChanged;

        public static GalaxyHUD Ensure()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("GalaxyHUD");
            UnityEngine.Object.DontDestroyOnLoad(go);
            Instance = go.AddComponent<GalaxyHUD>();
            return Instance;
        }

        internal void Prepare(GalaxyView view,GalaxySave save)
        {
            if(_canvasGo!=null && _save==save && _english==GalaxyCfg.English)return;
            if(_canvasGo!=null)Hide();
            _save=save;
            _view=view;
            _english=GalaxyCfg.English;
            Build();
            Fade(0,false);
        }

        public void Show(GalaxyView view, GalaxySave save)
        {
            _shownMonth = -1;
            Prepare(view,save);
            _lastSelected = null;
            _savedPaused = Config.paused;
            _pauseChanged = GalaxyCfg.PauseInSpace;
            if (_pauseChanged) Config.paused = true;
            KingdomSurvey.Capture(GalaxyRuntime.LoadedPlanet);
            Refresh();
        }

        public void Hide()
        {
            if (_pauseChanged)
            {
                Config.paused = _savedPaused;
                _pauseChanged = false;
            }
            if (_canvasGo != null)
            {
                UnityEngine.Object.Destroy(_canvasGo);
                _canvasGo = null;
            }
            if (_ownedEvents != null) Destroy(_ownedEvents);
            _ownedEvents = null;
            ClearNames();
            ClearSpaceUi();
            _view = null;
            _save = null;
            _rowTexts.Clear();
            _rowImages.Clear();
        }

        private void LateUpdate()
        {
            if (!GalaxyView.Active || _canvasGo == null || PlanetSwitcher.Switching) return;
            Refresh();
        }

        private void Build()
        {
            if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            _rowTexts.Clear();
            _rowImages.Clear();
            _font = FindFont();
            if (_font == null || !_font.HasCharacter('星'))
            {
                if (_fallback == null) _fallback = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 18);
                if (_fallback != null) _font = _fallback;
            }

            _canvasGo = new GameObject("GalaxyHUDCanvas");
            UnityEngine.Object.DontDestroyOnLoad(_canvasGo);
            _canvas = _canvasGo.AddComponent<Canvas>();
            _opacity = _canvasGo.AddComponent<CanvasGroup>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 31001;
            CanvasScaler scaler = _canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasGo.AddComponent<GraphicRaycaster>();

            if (EventSystem.current == null)
            {
                GameObject es = new GameObject("GalaxyHUD EventSystem");
                _ownedEvents = es;
                UnityEngine.Object.DontDestroyOnLoad(es);
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            RectTransform root = _canvasGo.GetComponent<RectTransform>();

            BuildNames(root);
            Panel(root, "TopBar", GalaxyColors.Panel,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), Vector2.zero);
            Text title = _atlasTitle = TextAt(root, "Title", L("太阳系  ·  恒星系视图", "Solar System"), 24, TextAnchor.MiddleLeft,
                new Vector2(24f, -12f), new Vector2(580f, 32f));
            title.color = GalaxyColors.Title;
            _timeText = TextAt(root, "Time", "", 18, TextAnchor.MiddleRight,
                new Vector2(-24f, -12f), new Vector2(500f, 32f));
            _timeText.rectTransform.anchorMin = new Vector2(1f, 1f);
            _timeText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _timeText.rectTransform.pivot = new Vector2(1f, 1f);
            _timeText.rectTransform.anchoredPosition = new Vector2(-275f, -12f);

            _hintText = TextAt(root, "Hint", L("拖动旋转 · 滚轮缩放 · 点击选择 · 双击进入 · Esc 返回", "Drag to rotate · Scroll to zoom · Double-click to enter · Esc to return"), 15,
                TextAnchor.MiddleCenter, new Vector2(0f, 12f), new Vector2(0f, 24f));
            _hintText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _hintText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hintText.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            _hintText.color = GalaxyColors.Hint;

            RectTransform listPanel = _planetList = Panel(root, "PlanetList", GalaxyColors.Panel,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -110f), Vector2.zero);
            listPanel.sizeDelta = new Vector2(330f, 454f);
            listPanel.pivot = new Vector2(0f, 1f);

            listPanel.anchoredPosition = new Vector2(16f, -96f);
            BuildAtlas(root,listPanel);
            for (int i = 0; i < _save.planets.Count; i++)
            {
                PlanetData p = _save.planets[i];
                int index = i;
                RectTransform row = Panel(listPanel, "Row_" + p.id, GalaxyColors.Row,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
                row.sizeDelta = new Vector2(300f, 40f);
                row.pivot = new Vector2(0f, 1f);
                row.anchoredPosition = new Vector2(14f, -46f - i * 44f);
                Image image = row.GetComponent<Image>();
                Button button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => OnPlanetClicked(index));
                ColorBlock colors = button.colors;
                colors.highlightedColor = GalaxyColors.Hover;
                colors.pressedColor = GalaxyColors.Pressed;
                button.colors = colors;

                Text label = TextAt(row, "Text", RowLabel(p), 16, TextAnchor.MiddleLeft,
                    new Vector2(12f, -4f), new Vector2(276f, 36f));
                FitLine(label);
                _rowTexts.Add(label);
                _rowImages.Add(image);
            }

            BuildDirectory(root);
            _sizePanel = Panel(root, "Dimensions", GalaxyColors.Panel,
                new Vector2(1,0), new Vector2(1,0), Vector2.zero, Vector2.zero);
            _sizePanel.pivot = new Vector2(1,0);
            _sizePanel.sizeDelta = new Vector2(440,60);
            _sizePanel.anchoredPosition = new Vector2(-16,324);
            string[] captions = { L("宽 -","Width -"), L("宽 +","Width +"), L("高 -","Height -"), L("高 +","Height +") };
            for (int i=0; i<4; i++)
            {
                int action = i;
                _sizeButtons[i] = ButtonAt(_sizePanel, "Dimension"+i, captions[i],
                    new Vector2(16+104*i,-12),new Vector2(94,36),
                    GalaxyColors.Button, () => Resize(action));
            }
            _sizePanel.gameObject.SetActive(false);

            RectTransform info = _details = Panel(root, "Info", GalaxyColors.Panel,
                new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            info.sizeDelta = new Vector2(440f, 300f);
            info.pivot = new Vector2(1f, 0f);
            info.anchoredPosition = new Vector2(-16f, 16f);

            Text infoTitle = TextAt(info, "InfoTitle", L("选中天体", "Selected planet"), 19, TextAnchor.MiddleLeft,
                new Vector2(16f, -10f), new Vector2(380f, 30f));
            infoTitle.color = GalaxyColors.Title;
            _infoText = TextAt(info, "InfoText", "", 15, TextAnchor.UpperLeft,
                new Vector2(16f, -46f), new Vector2(408f, 150f));
            _infoText.color = GalaxyColors.Text;

            Button enter = ButtonAt(info, "Enter", L("进入星球", "Enter planet"), new Vector2(16f, -206f), new Vector2(190f, 36f),
                GalaxyColors.Primary, OnEnter);
            Button back = ButtonAt(info, "Back", L("返回当前星球", "Return to map"), new Vector2(220f, -206f), new Vector2(200f, 36f),
                GalaxyColors.Button, OnReturn);
            Button pause = ButtonAt(info, "Pause", L("暂停", "Pause"), new Vector2(16f, -252f), new Vector2(190f, 36f),
                GalaxyColors.Button, OnPause);
            _pauseText = pause.GetComponentInChildren<Text>();
            Button close = ButtonAt(info, "Overview", L("全景", "Overview"), new Vector2(220f, -252f), new Vector2(200f, 36f),
                GalaxyColors.Close, OnOverview);
            BuildSpaceUi(root);
            BuildCommand(root);
        }

        private void Resize(int action)
        {
            PlanetData p = _view == null ? null : _view.Selected;
            if (p == null || p.visited || GalaxyView.InFlight || TransitionFx.Busy || PlanetSwitcher.Switching) return;
            int step = action % 2 == 0 ? -1 : 1;
            if (action < 2) p.mapSizeZones = Mathf.Clamp(p.mapSizeZones + step,2,9);
            else p.mapHeightZones = Mathf.Clamp(p.mapHeightZones + step,2,9);
            _lastSelected = null;
            _rowsDirty = true;
            Refresh();
        }

        private void OnPlanetClicked(int index)
        {
            if (TransitionFx.Busy || _save == null || index < 0 || index >= _save.planets.Count) return;
            PlanetData p = _save.planets[index];
            if (_view != null) _view.FocusPlanet(p);
            GalaxyLog.Info("HUD select " + p.id);
        }

        private void OnEnter()
        {
            PlanetData p = _view == null ? null : _view.Selected;
            if (p == null)
            {
                GalaxyLog.Warn("HUD enter: no planet selected");
                return;
            }
            PlanetSwitcher.Enter(p);
        }

        private void OnReturn()
        {
            PlanetData p = GalaxyRuntime.LoadedPlanet;
            if (p == null)
            {
                GalaxyLog.Warn("HUD return: no loaded planet");
                return;
            }
            PlanetSwitcher.Enter(p);
        }

        private void OnPause()
        {
            Config.paused = !Config.paused;
            _pauseChanged = true;
            Refresh();
        }

        private void OnOverview()
        {
            if (_view != null) _view.Overview();
        }

        private void Refresh()
        {
            if (_save == null || _canvasGo == null) return;
            double clock = GalaxyRuntime.Save == null ? 0.0 : GalaxyRuntime.Save.galaxyClock;
            int year = (int)(clock / 60.0) + 1;
            int month = (int)((clock % 60.0) / 5.0) + 1;
            if (_timeText != null && _shownMonth != year*12+month)
            {
                _shownMonth = year*12+month;
                _timeText.text = _english ? "Year " + year + "   Month " + month : "第 " + year + " 年  " + month + " 月";
            }

            PlanetData selected = _view == null ? null : _view.Selected;
            Spacecraft craft = _view == null ? null : _view.SelectedCraft;
            if (craft != null)
            {
                _lastSelected = null;
                _sizePanel.gameObject.SetActive(false);
                if (_infoText != null)
                {
                    _infoText.fontSize = 13;
                    _infoText.text = DescribeCraftInfo(craft);
                }
            }
            else if (selected != _lastSelected || _infoText == null || string.IsNullOrEmpty(_infoText.text))
            {
                _lastSelected = selected;
                bool editable = selected != null && !selected.visited;
                _sizePanel.gameObject.SetActive(editable);
                if (editable)
                {
                    _sizeButtons[0].interactable = selected.mapSizeZones > 2;
                    _sizeButtons[1].interactable = selected.mapSizeZones < 9;
                    _sizeButtons[2].interactable = selected.mapHeightZones > 2;
                    _sizeButtons[3].interactable = selected.mapHeightZones < 9;
                }
                if (_infoText != null)
                {
                    _infoText.fontSize = 15;
                    _infoText.text = selected == null ? L("点击行星，或从左侧列表选择。", "Select a planet in space or from the list.") : Describe(selected);
                }
            }
            RefreshAtlas();
            RefreshNames(selected);
            RefreshSpaceUi(selected);
            RefreshCommand();
            if (_pauseText != null) _pauseText.text = Config.paused ? L("继续", "Resume") : L("暂停", "Pause");

            for (int i = 0; i < _rowImages.Count && i < _save.planets.Count; i++)
            {
                PlanetData p = _save.planets[i];
                bool isSelected = selected != null && selected.id == p.id;
                bool isLoaded = GalaxyRuntime.LoadedPlanetId == p.id;
                Color color = isSelected
                    ? GalaxyColors.Selected
                    : (isLoaded ? GalaxyColors.Loaded : GalaxyColors.Row);
                _rowImages[i].color = color;
                if (_rowsDirty) _rowTexts[i].text = RowLabel(p);
                _rowTexts[i].color = isSelected ? Color.white : GalaxyColors.Text;
            }
            _rowsDirty = false;
        }

        private string RowLabel(PlanetData p)
        {
            string mark = GalaxyRuntime.LoadedPlanetId == p.id ? "● " : "  ";
            if (GalaxyRuntime.PreviousPlanet == p.id && GalaxyRuntime.LoadedPlanetId != p.id) mark = L("[上次] ", "[Last] ");
            string count = p.kingdoms != null && p.kingdoms.Count > 0 ? "   · " + p.kingdoms.Count + L(" 国"," civ") : "";
            if (_english) return mark + p.nameEn + "    " + p.mapSizeZones + "×" + p.Height/64 + " zones" + count;
            return mark + p.name + "  " + p.nameEn + "   " + p.mapSizeZones + "×" + p.Height/64 + "区" + count;
        }

        private string Describe(PlanetData p)
        {
            string risk = PlanetRelief.CloudWorld(p)
                ? L("\n无陆地，生物会冻结并持续失血。", "\nNo land. Creatures freeze and lose health.") : "";
            if (_english) return p.nameEn + "  /  " + p.type + "\nMap   " + p.Width +
                " × " + p.Height + (p.id == "moon" ? "\nEarth orbit   " : "\nOrbit   ") + p.orbitRadius + " units · " + p.orbitPeriod +
                " s\n" + (p.visited ? "Visited" : "Unexplored") + (p.hasRing ? " · Rings" : "")
                + "\n" + PlanetRelief.Description(p, true) + risk;
            return p.name + " / " + p.nameEn + "\n"
                   + "类型：" + TypeName(p.type) + "\n"
                   + "地图：" + p.mapSizeZones + "×" + p.Height/64 + " 区块（" + p.Width + "×" + p.Height + "）\n"
                   + (p.id == "moon" ? "绕地轨道：" : "轨道：") + p.orbitRadius + " 单位 · 周期 " + p.orbitPeriod + " 秒\n"
                   + "状态：" + (p.visited ? "已访问" : "未探索")
                   + (p.hasRing ? " · 有环" : "")
                   + "\n" + PlanetRelief.Description(p, false) + risk;
        }

        private string TypeName(PlanetType type)
        {
            if (type == PlanetType.Rocky) return "岩石";
            if (type == PlanetType.Ocean) return "海洋/类地";
            if (type == PlanetType.Desert) return "沙漠";
            if (type == PlanetType.GasGiant) return "气态巨行星";
            if (type == PlanetType.IceGiant) return "冰巨星";
            return type.ToString();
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
            catch (Exception)
            {
            }
            try
            {
                return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch (Exception)
            {
                return null;
            }
        }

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
            Image image = go.GetComponent<Image>();
            image.color = color;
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
            return text;
        }

        private Button ButtonAt(RectTransform parent, string name, string label, Vector2 position,
            Vector2 dimensions, Color color, UnityEngine.Events.UnityAction action)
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
            image.color = color;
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
            text.fontSize = 16;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = label;
            text.color = Color.white;
            text.supportRichText = false;
            return button;
        }
    }
}
