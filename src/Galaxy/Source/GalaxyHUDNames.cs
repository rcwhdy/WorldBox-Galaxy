using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    public partial class GalaxyHUD
    {
        private const int PageSize = 5;
        private const int PreviewSize = 3;
        private sealed class NameTag
        {
            public RectTransform box, leader;
            public Text title;
            public Image background;
            public Text[] names = new Text[PreviewSize];
            public Image[] flags = new Image[PreviewSize];
            public List<KingdomSummary> snapshot;
            public Vector2 size;
            public bool highlighted;
        }

        private readonly List<NameTag> _tags = new List<NameTag>();
        private readonly List<Rect> _occupied = new List<Rect>();
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _planetList, _details, _directory;
        private Text _directoryTitle;
        private readonly Text[] _countries = new Text[PageSize], _people = new Text[PageSize];
        private readonly Image[] _flags = new Image[PageSize];
        private Button _prev, _next;
        private PlanetData _directoryPlanet;
        private List<KingdomSummary> _directorySnapshot;
        private int _page;
        private float _nextSurvey;
        private bool _rowsDirty;

        private static bool ContainsPoint(RectTransform panel,Vector2 position)
        {
            return panel != null && panel.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(panel,position,null);
        }

        internal bool BlocksSpace(Vector2 position)
        {
            if (_canvasGo == null) return false;
            return StarLabelAt(position) || ContainsPoint(_planetList,position) || ContainsPoint(_directory,position) ||
                ContainsPoint(_details,position) || ContainsPoint(_sizePanel,position) ||
                ContainsPoint(_spacePanel,position) || ContainsPoint(_command,position) ||
                position.y >= Screen.height - 72*_canvas.scaleFactor || ScrollWindow.isWindowActive();
        }

        internal int TagAt(Vector2 position)
        {
            for (int i=0;i<_tags.Count;i++)
                if (ContainsPoint(_tags[i].box,position)) return i;
            return -1;
        }

        private void ClearNames()
        {
            _tags.Clear();
            _occupied.Clear();
            _directoryPlanet = null;
            _directorySnapshot = null;
            _page = 0;
        }

        private static void FitLine(Text text)
        {
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = text.fontSize;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static Color Flag(KingdomSummary k)
        {
            Color c;
            if (string.IsNullOrEmpty(k.color) || !ColorUtility.TryParseHtmlString(k.color, out c))
                return GalaxyColors.Accent;
            return Color.Lerp(c, Color.white, .14f);
        }

        private static string ShortName(string value, int max)
        {
            if (value.Length <= max) return value;
            var text = new System.Globalization.StringInfo(value);
            return text.LengthInTextElements <= max ? value : text.SubstringByTextElements(0,max)+"…";
        }

        private Image Marker(RectTransform parent, int y)
        {
            var mark = Panel(parent,"Flag",Color.white,Vector2.up,Vector2.up,Vector2.zero,Vector2.zero);
            mark.sizeDelta = new Vector2(5,14);
            mark.anchoredPosition = new Vector2(13,y);
            var image = mark.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private void BuildNames(RectTransform root)
        {
            _rowsDirty = true;
            _nextSurvey = Time.unscaledTime + 1;
            if (!GalaxyCfg.ShowLabels) return;
            foreach (var p in _save.planets)
            {
                var tag = new NameTag();
                tag.leader = Panel(root,"Leader",GalaxyColors.Line,
                    Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero);
                tag.leader.GetComponent<Image>().raycastTarget = false;
                tag.leader.pivot = new Vector2(0,.5f);
                tag.box = Panel(root,"Label_"+p.id,Color.clear,Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero);
                tag.box.pivot = Vector2.zero;
                tag.background = tag.box.GetComponent<Image>();
                tag.background.raycastTarget = false;
                tag.title = TextAt(tag.box,"Title","",17,TextAnchor.MiddleCenter,Vector2.zero,new Vector2(100,26));
                tag.title.raycastTarget = false;
                tag.title.gameObject.AddComponent<Shadow>();
                for (int n=0;n<PreviewSize;n++)
                {
                    tag.flags[n] = Marker(tag.box,-39-21*n);
                    tag.names[n] = TextAt(tag.box,"Country","",15,TextAnchor.MiddleLeft,
                        new Vector2(23,-28-21*n),new Vector2(160,22));
                    FitLine(tag.names[n]);
                }
                _tags.Add(tag);
            }
        }

        private void BuildDirectory(RectTransform root)
        {
            _directory = Panel(root,"Kingdoms",GalaxyColors.Panel,
                Vector2.right,Vector2.right,Vector2.zero,Vector2.zero);
            _directory.pivot = Vector2.right;
            _directory.sizeDelta = new Vector2(440,198);
            _directory.anchoredPosition = new Vector2(-16,324);
            _directoryTitle = TextAt(_directory,"Summary","",17,TextAnchor.MiddleLeft,
                new Vector2(14,-6),new Vector2(314,32));
            _directoryTitle.color = GalaxyColors.Title;
            FitLine(_directoryTitle);
            var blue = GalaxyColors.Button;
            _prev = ButtonAt(_directory,"Previous","<",new Vector2(334,-7),new Vector2(42,30),blue,
                () => { if (_page>0) _page--; _directorySnapshot=null; });
            _next = ButtonAt(_directory,"Next",">",new Vector2(384,-7),new Vector2(42,30),blue,
                () => { _page++; _directorySnapshot=null; });
            for (int n=0;n<PageSize;n++)
            {
                int y = -44-n*29;
                _flags[n] = Marker(_directory,y-13);
                _countries[n] = TextAt(_directory,"Name","",17,TextAnchor.MiddleLeft,
                    new Vector2(26,y),new Vector2(286,26));
                _people[n] = TextAt(_directory,"Population","",16,TextAnchor.MiddleRight,
                    new Vector2(312,y),new Vector2(112,26));
                _people[n].color = GalaxyColors.Hint;
                FitLine(_countries[n]);
                FitLine(_people[n]);
            }
            _directory.gameObject.SetActive(false);
        }

        private void RefreshDirectory(PlanetData planet)
        {
            var list = planet == null ? null : planet.kingdoms;
            if (planet == _directoryPlanet && list == _directorySnapshot) return;
            if (planet != _directoryPlanet) _page=0;
            _directoryPlanet = planet;
            _directorySnapshot = list;
            bool show = list != null && list.Count>0;
            _directory.gameObject.SetActive(show);
            if (!show) return;
            _directory.anchoredPosition = new Vector2(-16,_sizePanel.gameObject.activeSelf ? 392 : 324);
            int pages = (list.Count+PageSize-1)/PageSize;
            _page = Mathf.Clamp(_page,0,pages-1);
            _prev.gameObject.SetActive(pages>1);
            _next.gameObject.SetActive(pages>1);
            _prev.interactable = _page>0;
            _next.interactable = _page+1<pages;
            string status = planet == GalaxyRuntime.LoadedPlanet ? L("当前","Live") : L("上次记录","Last visit");
            _directoryTitle.text = status+"  ·  "+list.Count+L(" 国 / 人口"," kingdoms / Pop.")+"   "+(_page+1)+"/"+pages;
            int rows = Mathf.Min(PageSize,list.Count-_page*PageSize);
            _directory.sizeDelta = new Vector2(440,52+rows*29);
            for(int n=0;n<PageSize;n++)
            {
                bool on = n<rows;
                _countries[n].enabled = _people[n].enabled = _flags[n].enabled = on;
                if (!on) continue;
                var k=list[_page*PageSize+n];
                _countries[n].text = ShortName(k.name,28);
                _people[n].text = k.population.ToString("N0");
                _flags[n].color = Flag(k);
            }
        }

        private void UpdateTag(NameTag tag, PlanetData p, bool selected)
        {
            var list=p.kingdoms;
            if (tag.size.x>0 && tag.snapshot==list && selected==tag.highlighted) return;
            if (tag.snapshot!=list) _rowsDirty=true;
            tag.snapshot=list;
            tag.highlighted=selected;
            int count=list==null ? 0 : list.Count;
            int rows=Mathf.Min(PreviewSize,count);
            string title=L(p.name,p.nameEn);
            tag.title.text=title+(count>rows ? "   +"+(count-rows) : "");
            tag.title.color=selected ? GalaxyColors.Accent : Color.white;
            tag.background.color=count>0 ? GalaxyColors.Panel : Color.clear;
            tag.size = new Vector2(count>0 ? 190 : Mathf.Max(54,tag.title.preferredWidth+12),count>0 ? 34+rows*21 : 26);
            tag.box.sizeDelta=tag.size;
            tag.title.rectTransform.sizeDelta=new Vector2(tag.size.x,27);
            for (int n=0;n<PreviewSize;n++)
            {
                tag.flags[n].enabled=tag.names[n].enabled=n<rows;
                if (n>=rows) continue;
                tag.flags[n].color=Flag(list[n]);
                tag.names[n].text=ShortName(list[n].name,11);
            }
        }

        private void Reserve(RectTransform panel, RectTransform root)
        {
            if (!panel.gameObject.activeSelf) return;
            panel.GetWorldCorners(_corners);
            Vector2 min=(Vector2)root.InverseTransformPoint(_corners[0])-root.rect.min;
            Vector2 max=(Vector2)root.InverseTransformPoint(_corners[2])-root.rect.min;
            _occupied.Add(Rect.MinMaxRect(min.x-6,min.y-6,max.x+6,max.y+6));
        }

        private void RefreshNames(PlanetData selected)
        {
            if (Time.unscaledTime>=_nextSurvey && !GalaxyView.InFlight && !SmoothLoader.isLoading()
                && _save==GalaxyRuntime.Save)
            {
                _nextSurvey=Time.unscaledTime+1;
                if (KingdomSurvey.Capture(GalaxyRuntime.LoadedPlanet)) _rowsDirty=true;
            }
            RefreshDirectory(selected);
            if (_tags.Count==0) return;
            var root=(RectTransform)_canvasGo.transform;
            _occupied.Clear();
            _view.ReserveBodies(_occupied,Mathf.Max(.001f,_canvas.scaleFactor));
            Reserve(_planetList,root);
            Reserve(_details,root);
            Reserve(_directory,root);
            Reserve(_sizePanel,root);
            Reserve(_spacePanel,root);
            Reserve(_command,root);
            // Prioritize the selection, then inhabited worlds, then ordinary labels.
            for(int priority=0;priority<3;priority++)
            for(int i=0;i<_tags.Count;i++)
            {
                var p=_save.planets[i];
                bool inhabited=p.kingdoms!=null && p.kingdoms.Count>0;
                if ((selected==p ? 0 : inhabited ? 1 : 2)!=priority) continue;
                var tag=_tags[i];
                UpdateTag(tag,p,p==selected);
                Vector3 point=_view.LabelPosition(i);
                Vector2 anchor=(Vector2)point/Mathf.Max(.001f,_canvas.scaleFactor);
                bool showLabel=_view.ChartFrom!=null ? p.id==_view.ChartFrom || p.id==_view.ChartTo :
                    !_view.AtlasVisible && StarAtlas.SystemOf(p.id)==_view.SystemIndex;
                bool visible=showLabel && point.z>0 && anchor.x>=0 && anchor.x<=root.rect.width &&
                    anchor.y>=0 && anchor.y<=root.rect.height && Place(tag,anchor,root.rect.size,inhabited);
                if (tag.box.gameObject.activeSelf!=visible) tag.box.gameObject.SetActive(visible);
                if (!visible) tag.leader.gameObject.SetActive(false);
            }
        }

        private bool Place(NameTag tag, Vector2 a, Vector2 bounds, bool country)
        {
            Vector2 size=tag.size;
            for (int i=0;i<(country ? 12 : 6);i++)
            {
                int side=i%3;
                float rise=(i/3)*(country ? 52 : 34);
                float x=side==0 ? a.x-size.x/2 : side==1 ? a.x+36 : a.x-size.x-36;
                float y=a.y+6+rise;
                if (country && i>=9) y=a.y-size.y-30;
                if (bounds.x<size.x+12 || bounds.y<size.y+124) return false;
                var box=new Rect(Mathf.Clamp(x,6,bounds.x-size.x-6),Mathf.Clamp(y,42,bounds.y-size.y-78),size.x,size.y);
                bool overlap=false;
                foreach(var r in _occupied) if (r.Overlaps(box)) { overlap=true; break; }
                if (overlap) continue;
                _occupied.Add(new Rect(box.x-3,box.y-2,size.x+6,size.y+4));
                tag.box.anchoredPosition=box.min;
                Vector2 end=new Vector2(Mathf.Clamp(a.x,box.xMin,box.xMax),Mathf.Clamp(a.y,box.yMin,box.yMax));
                Vector2 delta=end-a;
                bool line=delta.sqrMagnitude>144;
                if (tag.leader.gameObject.activeSelf!=line) tag.leader.gameObject.SetActive(line);
                if (line)
                {
                    tag.leader.anchoredPosition=a;
                    tag.leader.sizeDelta=new Vector2(delta.magnitude,1.4f);
                    tag.leader.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                }
                return true;
            }
            return false;
        }
    }
}
