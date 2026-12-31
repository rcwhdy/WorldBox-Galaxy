using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    public partial class GalaxyHUD
    {
        Text _atlasTitle,_systemLine;
        readonly Button[] _systemButtons=new Button[StarAtlas.Count];
        readonly Button[] _starLabels=new Button[StarAtlas.Count];
        int _displaySystem=-1;
        bool _displayAtlas;
        string _shownRoute;

        void BuildAtlas(RectTransform root,RectTransform list)
        {
            _displaySystem=-1;
            _systemLine=TextAt(list,"StarClass","",14,TextAnchor.MiddleLeft,new Vector2(15,-46),new Vector2(300,23));
            _systemLine.color=GalaxyColors.Hint;
            FitLine(_systemLine);
            for(int i=0;i<StarAtlas.Count;i++){
                int index=i;
                string name=StarAtlas.Name(i,_english);
                _systemButtons[i]=ButtonAt(list,"System"+i,name,new Vector2(14+i*102,-12),new Vector2(96,32),
                    GalaxyColors.Row,()=>SelectSystem(index));
                var label=_starLabels[i]=ButtonAt(root,"AtlasStar"+i,name+"   ·   "+StarAtlas.Spectrum(i),
                    Vector2.zero,new Vector2(166,34),GalaxyColors.Panel,()=>SelectSystem(index));
                var rt=label.GetComponent<RectTransform>();
                rt.anchorMin=rt.anchorMax=Vector2.zero;rt.pivot=new Vector2(.5f,0);
                var t=label.GetComponentInChildren<Text>();
                Color tint;
                if(ColorUtility.TryParseHtmlString(StarAtlas.Tint(i),out tint))t.color=tint;
                FitLine(t);
                label.gameObject.SetActive(false);
            }
            ButtonAt(root,"Atlas",L("星图","Star map"),new Vector2(626,-14),new Vector2(120,34),
                GalaxyColors.Primary,()=>{if(_view.AtlasVisible)SelectSystem(_view.SystemIndex);else _view.ShowAtlas();});
        }

        void SelectSystem(int i)
        {
            if(_view==null || TransitionFx.Busy || PlanetSwitcher.Switching)return;
            _view.FocusSystem(i);
            RefreshAtlas();
        }
        void RefreshAtlas()
        {
            if(_view==null || _planetList==null)return;
            int system=_view.SystemIndex;
            bool atlas=_view.AtlasVisible;
            string route=_view.ChartFrom==null?null:_view.ChartFrom+"/"+_view.ChartTo;
            if(_displaySystem!=system || _displayAtlas!=atlas || _shownRoute!=route){
                _shownRoute=route;
                _displaySystem=system;_displayAtlas=atlas;
                _atlasTitle.text=atlas?L("星际航图   ·   3 个恒星系","Atlas   /   Three systems"):
                    StarAtlas.Name(system,_english)+L("   ·   恒星系视图","   /   System view");
                if(route!=null)_atlasTitle.text=L("航线   /   ","Route   /   ")+PlanetName(_view.ChartFrom)+" → "+PlanetName(_view.ChartTo);
                int row=0;
                for(int i=0;i<_rowImages.Count && i<_save.planets.Count;i++){
                    bool visible=StarAtlas.SystemOf(_save.planets[i].id)==system;
                    _rowImages[i].gameObject.SetActive(visible);
                    if(visible)_rowImages[i].rectTransform.anchoredPosition=new Vector2(14,-75-row++*44);
                }
                _planetList.sizeDelta=new Vector2(330,83+row*44);
                for(int i=0;i<StarAtlas.Count;i++)
                    _systemButtons[i].image.color=i==system?GalaxyColors.Selected:GalaxyColors.Row;
                int home=StarAtlas.SystemOf(GalaxyRuntime.LoadedPlanetId);
                string range=home==system?L("当前星系","Local system"):
                    StarAtlas.Separation(home,system).ToString("0.0")+L(" 光年"," ly");
                _systemLine.text=StarAtlas.Spectrum(system)+"     ·     "+row+L(" 个天体"," bodies")+"     ·     "+range;
            }
            for(int i=0;i<StarAtlas.Count;i++){
                var label=_starLabels[i];
                bool visible=atlas && route==null;
                if(visible){
                    Vector3 pos=_view.StarPoint(i);
                    visible=pos.z>0 && pos.x>=0 && pos.x<=Screen.width && pos.y>=0 && pos.y<=Screen.height;
                    if(visible)label.image.rectTransform.anchoredPosition=(Vector2)pos/_canvas.scaleFactor+Vector2.up*22;
                }
                if(label.gameObject.activeSelf!=visible)label.gameObject.SetActive(visible);
            }
        }
        bool StarLabelAt(Vector2 position)
        {
            foreach(var button in _starLabels)if(button!=null && ContainsPoint(button.image.rectTransform,position))return true;
            return false;
        }
    }
}

