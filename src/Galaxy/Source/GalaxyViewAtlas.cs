using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView
    {
        readonly GameObject[] _suns=new GameObject[StarAtlas.Count];
        int _system;
        bool _atlas;
        internal bool AtlasVisible {get{return _atlas || (_selected==null && _selectedCraft==null && _distance>245);}}
        internal int SystemIndex {get{return _system;}}
        internal static Vector3 StarPosition(int i){return new Vector3(StarAtlas.X(i),0,StarAtlas.Z(i));}

        void BuildNeighbors()
        {
            _suns[0]=_star;
            for(int i=1;i<StarAtlas.Count;i++){
                var node=_suns[i]=new GameObject("Star_"+i);
                node.transform.SetParent(_root.transform,false);
                node.transform.localPosition=StarPosition(i);
                node.transform.localScale=Vector3.one*(i==1?7.4f:4.5f);
                node.AddComponent<MeshFilter>().sharedMesh=_star.GetComponent<MeshFilter>().sharedMesh;
                var renderer=node.AddComponent<MeshRenderer>();
                var mat=Own(new Material(_star.GetComponent<Renderer>().sharedMaterial));
                if(mat.HasProperty("_Color"))mat.color=i==1?new Color(.72f,1.42f,2.55f):new Color(1.15f,.54f,.34f);
                renderer.sharedMaterial=mat;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                var light=node.AddComponent<Light>();
                light.type=LightType.Point;light.shadows=LightShadows.None;
                light.range=75;light.intensity=.65f;light.cullingMask=1<<GalaxyLayer;
                light.color=ParseColor(StarAtlas.Tint(i),Color.white);
                SetLayer(node);
            }
        }

        void Illuminate(PlanetView view)
        {
            int system=StarAtlas.SystemOf(view.data.id);
            if(system==0)return;
            var block=new MaterialPropertyBlock();
            var position=_root.transform.TransformPoint(StarPosition(system));
            foreach(var renderer in view.go.GetComponentsInChildren<Renderer>(true)){
                renderer.GetPropertyBlock(block);
                block.SetVector("_GalaxySunPosition",position);
                block.SetColor("_GalaxyStarColor",ParseColor(StarAtlas.Tint(system),Color.white));
                renderer.SetPropertyBlock(block);
            }
        }
        internal void FocusPlanet(PlanetData planet)
        {
            if(planet==null)return;
            bool far=_distance>15 || _system!=StarAtlas.SystemOf(planet.id);
            Select(planet);
            if(far)_distance=Mathf.Max(.85f,planet.visualRadius*(planet.hasRing?6f:4.5f));
        }
        internal void FocusSystem(int index)
        {
            if(index<0 || index>=StarAtlas.Count)return;
            ClearChart();ClearPointer();_system=index;_atlas=false;_selected=null;_selectedCraft=null;
            _distance=index==0?164:106;_pitch=49;_yaw=0;
        }
        internal void ShowAtlas()
        {
            ClearChart();ClearPointer();_selected=null;_selectedCraft=null;
            _atlas=true;_pitch=59;_yaw=0;_distance=336;
        }
        internal Vector3 StarPoint(int i)
        {
            if(_camera==null || _suns[i]==null)return Vector3.zero;
            return _camera.WorldToScreenPoint(_suns[i].transform.position);
        }
        void SetSystemFor(string planet)
        {
            ClearChart();
            int next=StarAtlas.SystemOf(planet);
            if(next!=_system || _atlas)_distance=next==0?75:48;
            _system=next;_atlas=false;
        }
    }
}

