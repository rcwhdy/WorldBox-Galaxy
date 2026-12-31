using System.Runtime.CompilerServices;
using UnityEngine;
namespace Galaxy
{
    internal static class VehicleMotion
    {
        sealed class State
        {
            public long id;
            public int tick;
            public Course course;
            public Vector2 last;
        }
        static readonly ConditionalWeakTable<Actor,State> States=new ConditionalWeakTable<Actor,State>();
        static readonly Sprite[,,] Frames=new Sprite[7,5,8];
        static readonly int[,] Widths=new int[7,5];

        static readonly Sprite[,,] Baked=new Sprite[11,32,8];
        static readonly bool[] attempted=new bool[11];
        static Sprite Frame(VehicleUnits.Type model,Course course)
        {
            bool air=model.kind==Arsenal.Air;
            int slot=air?model.era+5:model.era+1;
            if(!attempted[slot]){
                attempted[slot]=true;
                try{
                    string file=(air?"Air":"Land")+(model.era+1);
                    var path=System.IO.Path.Combine(GalaxyMod.Instance.GetDeclaration().FolderPath,"Fleet",file+".png");
                    var sheet=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    int directions=air?32:16,steps=air?3:8;
                    if(!sheet.LoadImage(System.IO.File.ReadAllBytes(path),true) ||
                       sheet.width!=steps*48 || sheet.height!=directions*48) throw new System.IO.IOException(file);
                    sheet.name="GalaxyFleet_"+file;
                    sheet.filterMode=FilterMode.Point;
                    sheet.wrapMode=TextureWrapMode.Clamp;
                    sheet.hideFlags=HideFlags.HideAndDontSave;
                    var pivot=new Vector2(.5f,air?.5f:16f/48f);
                    for(int n=0;n<directions;n++) for(int j=0;j<steps;j++)
                        Baked[slot,n,j]=Sprite.Create(sheet,new Rect(j*48,(directions-1-n)*48,48,48),pivot,1.42f,0,SpriteMeshType.FullRect);
                }catch(System.Exception e){GalaxyLog.Warn("Vehicle sheet fallback: "+e.Message);}
            }
            int index=air?(course.bank>7?2:course.bank< -7?0:1):course.frame;
            return Baked[slot,course.heading,index];
        }

        static void Prepare(int era,int view)
        {
            int i=era+1,j=view+2;
            // A single point-sampled sheet per orientation, shared by all units.
            var atlas=new Texture2D(32*8,24,TextureFormat.RGBA32,false);
            atlas.name="GalaxyDrive_"+era+"_"+view;
            atlas.filterMode=FilterMode.Point;
            atlas.wrapMode=TextureWrapMode.Clamp;
            atlas.hideFlags=HideFlags.HideAndDontSave;
            Vector2 pivot=Vector2.zero;
            var colors=new Color32[32*24];
            for(int f=0;f<8;f++){
                var art=DriveArt.Draw(era,view,f);
                if(f==0){
                    float center;int bottom,width;
                    MilitaryPixels.Contact(art,out center,out bottom,out width);
                    Widths[i,j]=view==0?width:Mathf.Abs(view)==1?18:width;
                    pivot=new Vector2((view==0?center:16f)/32f,(bottom-(era==5?1:0))/24f);
                }
                for(int y=0;y<24;y++) for(int x=0;x<32;x++)
                    SpaceIcons.Palette.TryGetValue(art[23-y][x],out colors[y*32+x]);
                atlas.SetPixels32(f*32,0,32,24,colors);
            }
            atlas.Apply(false,true);
            for(int f=0;f<8;f++)
                Frames[i,j,f]=Sprite.Create(atlas,new Rect(32*f,0,32,24),pivot,1f,0,SpriteMeshType.FullRect);
        }

        internal static void Render(Actor a,VehicleUnits.Type m,ActorRenderData d,int i)
        {
            State state=States.GetOrCreateValue(a);
            Vector2 position=a.current_position;
            bool air=m.kind==Arsenal.Air;
            int tick=Time.frameCount;
            if(state.course==null || state.id!=a.id || tick-state.tick>10){
                state.id=a.id;
                state.course=new Course();
                state.last=position;
                Vector2 dir=a.next_step_position-position;
                if(a.is_moving && dir.sqrMagnitude>.001f)
                    state.course.Advance(dir.normalized.x*.001f,dir.normalized.y*.001f,1f,m.era,air);
            }
            state.tick=tick;
            var c=state.course;
            var motion=position-state.last;
            if(!Config.paused) c.Advance(motion.x,motion.y,Mathf.Abs(d.scales[i].x),m.era,air);
            state.last=position;
            var baked=Frame(m,c);
            if(baked!=null){
                d.main_sprite_colored[i]=baked;
                d.flip_x_states[i]=false;
                if(air) d.shadow_scales[i]*=1.6f;
                else if(d.shadows[i] && d.shadow_sprites[i]!=null){
                    var shadow=d.shadow_sprites[i];
                    float side=Mathf.Abs(Mathf.Cos(c.heading*Mathf.PI/8));
                    float w=Mathf.Lerp(11f,m.era==1?13f:20f,side);
                    d.shadow_scales[i].x=Mathf.Abs(d.scales[i].x)*w*shadow.pixelsPerUnit/shadow.rect.width;
                    d.shadow_scales[i].y*=1.4f+(1-side)*1.4f;
                }
                return;
            }
            d.flip_x_states[i]=c.mirror;
            if(air){
                d.rotations[i]=new Vector3(c.bank,0,c.angle);
                d.shadow_scales[i]*=1.6f;
                return;
            }
            int row=m.era+1,col=c.view+2;
            if(Frames[row,col,0]==null) Prepare(m.era,c.view);
            d.main_sprite_colored[i]=Frames[row,col,c.frame];
            if(d.shadows[i] && d.shadow_sprites[i]!=null){
                var shadow=d.shadow_sprites[i];
                float width=shadow.rect.width/shadow.pixelsPerUnit;
                if(width>0f) d.shadow_scales[i].x=Mathf.Abs(d.scales[i].x)*(Widths[row,col]+2)/width;
            }
        }
    }
}
