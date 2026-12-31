using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView
    {
        PlanetView _chartFrom,_chartTo;
        LineRenderer _chartCurve;
        readonly LineRenderer[] _courseEnds=new LineRenderer[2];
        readonly SpriteRenderer[] _courseLights=new SpriteRenderer[3];
        Spacecraft _chartCraft;
        internal string ChartFrom {get{return _chartFrom?.data.id;}}
        internal string ChartTo {get{return _chartTo?.data.id;}}

        void ClearChart()
        {
            _chartFrom=_chartTo=null;_chartCraft=null;
            if(_chartCurve!=null)_chartCurve.enabled=false;
            foreach(var ring in _courseEnds)if(ring!=null)ring.enabled=false;
            foreach(var flare in _courseLights)if(flare!=null)flare.enabled=false;
        }
        internal void Plot(string from,string to,Spacecraft ship)
        {
            if(string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from==to)return;
            var a=FindPlanetView(from);var b=FindPlanetView(to);
            if(a==null || b==null)return;
            _system=StarAtlas.SystemOf(from);
            if(StarAtlas.Crossing(from,to))ShowAtlas();
            else FocusSystem(_system);
            _chartFrom=a;_chartTo=b;
            _chartCraft=ship??new Spacecraft{kind=SpacecraftKind.Freighter,homePlanetId=from,
                targetPlanetId=to,orbitRadius=1.66,orbitPeriod=18,orbitPhase=1.4};
            _pitch=52;_yaw=0;
            float span=Vector3.Distance(a.go.transform.localPosition,b.go.transform.localPosition);
            _distance=Mathf.Max(4.4f,1.64f*span+2*(a.data.visualRadius+b.data.visualRadius));
            StrikeAssets();
            if(_chartCurve==null){
                _chartCurve=StrikeLine(_root,65,3);_chartCurve.gameObject.layer=GalaxyLayer;
                for(int i=0;i<2;i++){
                    var ring=_courseEnds[i]=StrikeLine(_root,48,4);
                    ring.gameObject.layer=GalaxyLayer;
                    ring.loop=true;
                }
                for(int i=0;i<3;i++){
                    var light=_courseLights[i]=StrikeLight(_root);
                    light.gameObject.layer=GalaxyLayer;
                }
            }
            UpdateChart();
        }
        Vector3 ChartCenter()
        {
            var a=_chartFrom.go.transform.localPosition;var b=_chartTo.go.transform.localPosition;
            return (a+b)*.5f+Vector3.up*(Vector3.Distance(a,b)*.057f);
        }
        void UpdateChart()
        {
            if(_chartFrom==null || _chartTo==null || _chartCurve==null)return;
            var line=_chartCurve;
            float pixel=Mathf.Max(.0003f,_distance*.95f/Mathf.Max(1,_camera.pixelHeight));
            line.enabled=true;line.startWidth=line.endWidth=pixel*2.1f;
            line.startColor=new Color(.25f,.87f,.85f,.77f);
            line.endColor=new Color(1,.70f,.32f,.90f);
            for(int i=0;i<=64;i++)line.SetPosition(i,Leg(_chartFrom,_chartTo,_chartCraft,i/64f,_save.orbitClock));
            for(int i=0;i<2;i++){
                var ring=_courseEnds[i];
                var anchor=i==0?_chartFrom:_chartTo;
                var center=anchor.go.transform.localPosition;
                float radius=Mathf.Max(pixel*12,anchor.data.visualRadius*1.26f);
                ring.enabled=true;ring.startWidth=ring.endWidth=pixel*1.5f;
                ring.startColor=ring.endColor=i==0?line.startColor:line.endColor;
                for(int j=0;j<48;j++){
                    float angle=j*Mathf.PI*2/48;
                    var dir=_camera.transform.right*Mathf.Cos(angle)+_camera.transform.up*Mathf.Sin(angle);
                    ring.SetPosition(j,center+radius*dir);
                }
            }
            for(int i=0;i<_courseLights.Length;i++){
                float u=Mathf.Repeat((float)(_save.orbitClock*.21%1)+i/3f,1);
                var point=Leg(_chartFrom,_chartTo,_chartCraft,u,_save.orbitClock);
                Flare(_courseLights[i],point,Color.Lerp(line.startColor,line.endColor,u),pixel*33,1);
            }
        }
    }
}
