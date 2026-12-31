using System;
using System.Collections.Generic;

namespace Galaxy
{
    // Pixel space, origin at the bottom left of the 40 x 44 building lot.
    internal static class LaunchArt
    {
        internal const int Ready=0, Open=1, Empty=2, Body=3, Clamped=4;
        internal const float Liftoff=1.1f, Duration=6.35f;
        internal static string[] Draw(int variant,int state)
        {
            var rows=new char[44][];
            for(int y=0;y<44;y++) rows[y]=new string('.',40).ToCharArray();
            Action<int,int,int,int,char> rect=(x,y,w,h,c)=>{
                for(int j=y;j<y+h;j++)for(int i=x;i<x+w;i++)rows[43-j][i]=c;
            };
            Action<int,int,string> line=(x,y,s)=>{
                for(int i=0;i<s.Length;i++)if(s[i]!='.')rows[43-y][x+i]=s[i];
            };
            if(state!=Body){
                // Raised concrete apron, recessed flame trench and safety striping.
                rect(1,1,38,6,'N');rect(2,4,36,4,'H');rect(3,7,34,2,'M');
                rect(5,9,30,2,'V');rect(1,4,38,1,'Q');
                for(int x=2;x<38;x+=4){rect(x,2,2,1,'Y');rect(x+1,3,2,1,'o');}
                rect(13,1,14,6,'D');rect(15,1,10,6,'N');rect(16,6,8,1,'V');
                for(int j=1;j<=4;j++)rect(15+j, j,10-2*j,1,'H');
                // Steel service tower with alternate truss bays, warning lights and retractable bridges.
                int h=33+(variant&3);
                rect(5,7,7,h-7,'N');rect(5,7,1,h-7,'2');rect(6,7,1,h-7,'0');
                rect(10,7,1,h-7,'2');rect(11,7,1,h-7,'4');
                for(int y=9;y<h-1;y++){
                    int z=(y-9)%6;
                    rect(7+(z<3?z:5-z),y,1,1,'M');
                    if(z==0)rect(5,y,7,1,'V');
                }
                for(int y=14;y<=30;y+=8){
                    int reach=(state==Ready || state==Clamped)?7:3;
                    rect(10,y,reach,2,'D');rect(10,y+1,reach,1,'Y');
                    rect(4,y,3,2,'Q');rect(5,y,1,1,'Y');
                }
                rect(4,h-2,9,3,'D');rect(4,h,9,1,'Q');rect(5,h-1,6,1,'F');
                rect(6,h+1,1,4,'V');rect(6,h+4,1,1,'Y');rect(10,h+1,1,2,'N');
                // Cryogenic storage and mission control, with an exposed roof deck.
                int tank=18+((variant>>2)&3);
                rect(29,7,8,tank-7,'V');rect(30,8,5,tank-8,'Q');rect(30,8,1,tank-8,'P');
                line(29,tank,"VMPPPQMV");line(30,tank+1,"MIPIQV");line(31,tank+2,"MQQV");
                rect(29,tank-4,8,2,'2');rect(30,tank-4,2,2,'0');
                rect(36,8,1,tank-6,'H');rect(28,9,1,tank-8,'D');rect(27,10,2,1,'M');
                rect(27,5,12,7,'D');rect(28,5,9,6,'V');rect(28,8,10,2,'N');
                for(int x=28;x<38;x+=2)rect(x,8,1,1,((variant>>4)&1)==0?'L':'Y');
                rect(27,10,12,1,'1');rect(27,11,12,1,'P');rect(28,12,10,2,'M');rect(29,14,8,1,'I');
                rect(31,12,4,1,'H');rect(34,5,2,2,'N');
                rect(2,5,10,5,'H');rect(3,6,7,3,'D');rect(2,10,10,1,'I');
                rect(3,11,8,1,'M');rect(4,12,6,1,'Q');
                for(int i=0;i<3;i++)rect(4+2*i,7,1,1,(variant&32)==0?'Y':'L');
                line(12,7,"VQQHDDDDDDDDHQQV");
                line(12,8,"YYD..........DYY");
            }
            if(state!=Empty && state!=Clamped){
                // The moving body is this exact layer, including all three engine bells.
                string[] ship={
                    "......WW......","......PQ......",".....WPQM.....",".....WPQM.....",
                    "....WPQQMV....","....WPQQMV....","....WPIIMV....","....NDDDDN....",
                    "....HLLFFH....","....WPIIMV....","....WPQQMV....","....WPQQMV....",
                    "....WPQQMV....","....WPQQMV....","..W.HDDDDH.W..",".WQ.WPQQMV.QV.",
                    ".WQVWPQQMVWQMV",".WQVWPFFMVWQMV",".WQVWPFFMVWQMV",".WQVWPQQMVWQMV",
                    ".YorWPQQMVYoRr",".YorWPQQMVYoRr",".WQVMPQQMVWQMV",".WQVHDDDDHWQMV",
                    ".WQVWPIIMVWQMV","VWQVWPIIMVWQMV","HWQVDMMMMDDQMV","DHDNDHHHHDNDHD",
                    ".DV..VHHV..VD.","DHHDDHMMHDDHHD"};
                for(int i=0;i<ship.Length;i++) line(13,38-i,ship[i]);
            }
            var result=new string[44];
            for(int y=0;y<44;y++)result[y]=new string(rows[y]);
            return result;
        }
        internal static float Ramp(float x){return Math.Min(1,Math.Max(0,x));}
        internal static float Rise(float time)
        {
            float t=Math.Max(0,time-Liftoff);
            return t*t*(6+2.4f*t);
        }
        internal static float Reload(float time)
        {
            float u=Ramp((time-5.25f)/(Duration-5.25f));
            return u*u*(3-2*u);
        }
        internal static float FlightScale(float zoom,float screenHeight,float pixel)
        {
            // At least 18 screen pixels high when the camera pulls back.
            return Math.Max(1,Math.Min(14,36*zoom/(Math.Max(1,screenHeight)*30*Math.Max(.01f,pixel))));
        }
        internal static bool ClearedTop(float time,float nozzleY){return time>=Liftoff && nozzleY>1f;}
        internal static float BodyOffset(float t,float mag){return Rise(t)+8*(1-mag);}
        internal static int Rack(float t){return t<.68f?Clamped:Empty;}
        internal static int Pad(float time){return time<.68f?Ready:time<Liftoff?Open:Empty;}
        internal struct Puff
        {
            public int tile;
            public float x,y,w,h,angle,alpha;
            public char color;
            public Puff(int shape,float px,float py,float width,float height,char c,float opacity,float turn=0)
            {
                tile=shape;x=px;y=py;w=width;h=height;color=c;alpha=Ramp(opacity);angle=turn;
            }
        }
        static float Wave(float a){return (float)Math.Sin(a);}
        internal static void Exhaust(float t,int seed,List<Puff> p,float exitTime=float.PositiveInfinity)
        {
            p.Clear();
            if(t>=exitTime+2f && t>=5.25f)return;
            float rise=Rise(t), nozzle=8+rise, spin=(seed&255)*.37f;
            float thrust=Ramp((t-.46f)*2)*Ramp((exitTime+.3f-t)/.3f);
            float flash=Ramp((t-.65f)*4)*Ramp((1.64f-t)*1.8f);
            if(t<1.4f)p.Add(new Puff(0,-13.5f,36,7,7,'Y',.55f+.43f*Wave(22*t)));
            // Steam vents, then rolling banks of smoke escaping the flame trench.
            for(int i=0;i<76;i++){
                float side=(i&1)==0?-1:1;
                float born=.14f+(i/2)*.064f;
                float age=t-born;
                if(age<0 || age>2.6f)continue;
                float u=age/2.6f,n=Wave(i*37+spin),v=Wave(i*9.71f+spin);
                float size=(born<.52f?3:8)*(1+u*1.3f)*(.85f+.26f*n);
                float x=side*(3+(19+v*8)*age/(.72f+age)+n*2);
                float y=3+age*(3.2f+v*2)+n*2+u*u*9;
                float a=Ramp(age*6)*Ramp((1-u)*2);
                p.Add(new Puff(1,x,y,size,size*.82f,i%3==0?'H':'V',a*.84f,i+age));
                p.Add(new Puff(1,x-.7f,y+size*.19f,size*.84f,size*.65f,born<1.15f?'I':'M',a*.92f,i+age));
            }
            for(int i=0;i<54;i++){
                float age=i*.036f, born=t-age;
                if(born<Liftoff || born>exitTime)continue;
                float u=i/54f, s=5+u*10;
                p.Add(new Puff(1,Wave(i*.32f+spin+t*2)*u*4,6+Rise(born)+u*3,s,s*1.4f,i%3==0?'M':'Q',.74f*(1-u),i));
            }
            if(thrust>0){
                p.Add(new Puff(0,0,nozzle-3,38,34,'Y',thrust));
                for(int i=-1;i<=1;i++){
                    float len=(i==0?24:16)*thrust*(1+.12f*Wave(t*51+i*11+spin));
                    len=Math.Min(len,nozzle+1);
                    for(int j=0;j<10;j++){
                        float k=j*.1f,x=i*(5+k*1.2f)+Wave(j+t*41)*k*.52f;
                        p.Add(new Puff(1,x,nozzle-len*(k+.05f),(.98f-k*.77f)*(i==0?5:3.5f),len*.24f,j<5?'Y':'o',thrust*(1-.5f*k)));
                        if(j<7)p.Add(new Puff(2,x,nozzle-len*k,(1-k)*(i==0?3.6f:2.3f),len*.21f,'P',thrust));
                    }
                }
            }
            if(flash>0){
                p.Add(new Puff(0,0,6,60,32,'Y',flash));
                p.Add(new Puff(0,0,6,50,5,'P',flash));
            }
            for(int i=0;i<48;i++){
                float age=t-.6f-i*.032f;
                if(age<0 || age>1.15f)continue;
                float n=Wave(spin+i*4.13f);
                float side=i%2==0?-1:1;
                p.Add(new Puff(3,side*(3+age*(17+7*n)),4+age*(17+8*Wave(i*21))-age*age*14,
                    1.8f,.6f,i%3==0?'P':'Y',1-age*.87f,side*(.7f-age)));
            }
        }
    }
}
