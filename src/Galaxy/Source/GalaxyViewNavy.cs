using UnityEngine;

namespace Galaxy
{
    public partial class GalaxyView
    {
        static Vector3 OrbitalVector(Spacecraft c,double clock)
        {
            float period=(float)(c.orbitPeriod>.01?c.orbitPeriod:12);
            float angle=(float)(c.orbitPhase+clock*(Mathf.PI*2/period));
            return Quaternion.Euler((float)c.inclination,0,0)*new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
        }
        static Vector3 Leg(PlanetView from,PlanetView to,Spacecraft c,float t,double orbitClock)
        {
            Vector3 a=from.go.transform.localPosition,b=to.go.transform.localPosition;
            float d=Vector3.Distance(a,b);
            var course=(b-a).normalized;
            var lateral=Vector3.Cross(Vector3.up,course).normalized;
            float wing=c.formationSlot==0?0:(c.formationSlot%2==1?-1:1)*((c.formationSlot+1)/2);
            float lift=Mathf.Max(.25f,d*.19f);
            float wave=Mathf.Sin(t*Mathf.PI);
            float r=Mathf.Max(1.15f,(float)c.orbitRadius);
            var orbit=OrbitalVector(c,orbitClock);
            var start=a+Vector3.Slerp(course,orbit,.26f)*from.data.visualRadius*r;
            // Start the approach on the near limb and swing onto the actual orbit.
            // A direct chord to a far-side berth would pass through the planet.
            var bend=Vector3.up*lift+lateral*(d*.03f+wing*.27f);
            var near=(-course+Vector3.up*.45f).normalized;
            float approach=Mathf.Clamp01((t-.84f)/.16f);
            var lateralEnd=Vector3.Slerp(near,orbit,approach)*to.data.visualRadius*r;
            var offset=(start-b)*(1-t)+bend*wave+lateralEnd*t;
            float safe=to.data.visualRadius*Mathf.Lerp(1.1f,r,approach);
            if(offset.sqrMagnitude<safe*safe && t>.5f)
                offset=(offset.sqrMagnitude<.000001f?near:offset.normalized)*safe;
            return b+offset;
        }
        void UpdateNavy(CraftView view,Vector3 pos,double orbitClock,double clock)
        {
            var c=view.data;
            var parent=FindPlanetView(FleetRules.Orbit(c));
            if(parent==null)return;
            var center=parent.go.transform.localPosition;
            bool cruise=c.phase==SpacecraftPhase.Transfer || c.phase==SpacecraftPhase.Returning;
            bool back=c.phase==SpacecraftPhase.Returning;
            Vector3 forward=Vector3.zero,up=Vector3.up;
            var a=FindPlanetView(back?c.targetPlanetId:c.homePlanetId);
            var b=FindPlanetView(back?c.homePlanetId:c.targetPlanetId);
            if(cruise && a!=null && b!=null){
                double start=back?c.arriveClock:c.orbitInsertionClock;
                double duration=(back?c.returnClock:c.arriveClock)-start;
                float t=Mathf.Clamp01((float)((clock-start)/System.Math.Max(.01,duration)));
                forward=Leg(a,b,c,Mathf.Min(1,t+.005f),orbitClock)-Leg(a,b,c,Mathf.Max(0,t-.005f),orbitClock);
                bool selected=c==_selectedCraft;
                bool chart=!StarAtlas.Crossing(a.data.id,b.data.id) || AtlasVisible ||
                    StarAtlas.SystemOf(a.data.id)==_system || StarAtlas.SystemOf(b.data.id)==_system;
                bool route=selected || (chart && c.formationSlot==0 && _distance>9 &&
                    (StarAtlas.Crossing(a.data.id,b.data.id) || !AtlasVisible));
                if(route){
                    if(view.lane==null){
                        StrikeAssets();view.lane=StrikeLine(view.go,41,1);
                        view.lane.gameObject.layer=view.go.layer;view.lane.useWorldSpace=true;
                    }
                    var ink=c.kind==SpacecraftKind.Freighter?new Color(.18f,.91f,.81f):c.kind==SpacecraftKind.Lander?
                        new Color(1,.45f,.2f):new Color(.52f,.72f,1);
                    var line=view.lane;
                    line.enabled=true;
                    line.startColor=new Color(ink.r,ink.g,ink.b,selected?.63f:.22f);
                    line.endColor=new Color(ink.r,ink.g,ink.b,selected?.92f:.60f);
                    line.startWidth=line.endWidth=Mathf.Clamp(_distance*1.1f/Mathf.Max(1,_camera.pixelHeight),.003f,.4f);
                    for(int j=0;j<=40;j++)line.SetPosition(j,_root.transform.TransformPoint(Leg(a,b,c,j/40f,orbitClock)));
                }else if(view.lane!=null)view.lane.enabled=false;
            }else{
                if(view.lane!=null)view.lane.enabled=false;
                up=(pos-center).normalized;
                forward=OrbitalVector(c,orbitClock+.1)-OrbitalVector(c,orbitClock);
            }
            if(forward.sqrMagnitude>1e-10f && Vector3.Cross(forward,up).sqrMagnitude>1e-10f){
                var attitude=Quaternion.LookRotation(forward,up);
                view.go.transform.localRotation=view.posed?Quaternion.RotateTowards(view.go.transform.localRotation,attitude,
                    Config.paused?0:Time.unscaledDeltaTime*94):attitude;
                view.posed=true;
            }
            Vector3 hit=Vector3.zero;
            bool firing=!cruise && c.beamLife>0 && c.beamTarget!=null &&
                TryGetCraftPosition(c.beamTarget,orbitClock,clock,out hit);
            if(firing){
                if(view.beam==null){
                    StrikeAssets();view.beam=StrikeLine(view.go,17,9);
                    view.beam.gameObject.layer=view.go.layer;
                    view.beam.useWorldSpace=true;
                }
                var beam=view.beam;
                beam.startColor=new Color(1,.98f,.76f);
                beam.endColor=c.kind==SpacecraftKind.Battleship?new Color(1,.4f,.14f):new Color(.36f,.76f,1);
                beam.startWidth=(float)c.beamLife*(.018f+.007f*FleetRules.Attack(c.kind));
                beam.endWidth=.008f;
                for(int n=0;n<=16;n++){
                    float t=n/16f;
                    var ray=Vector3.Slerp(pos-center,hit-center,t);
                    beam.SetPosition(n,_root.transform.TransformPoint(center+ray));
                }
            }
            if(view.beam!=null)view.beam.enabled=firing;
        }
    }
}

