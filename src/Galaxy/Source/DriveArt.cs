using System;

namespace Galaxy
{
    // View is the elevation of the course in map space, in 45 degree steps.
    // The renderer mirrors the five east-facing views for westward travel.
    internal sealed class DriveArt
    {
        const int W=32,H=24;
        readonly char[][] rows=new char[H][];
        int phase;
        DriveArt(int step){
            phase=step;
            for(int y=0;y<H;y++) rows[y]=new string('.',W).ToCharArray();
        }
        void Bar(int x,int y,int w,int h,char c){
            for(int j=y;j<y+h;j++) for(int i=x;i<x+w;i++) rows[H-1-j][i]=c;
        }
        void Dot(int x,int y,char c){rows[H-1-y][x]=c;}
        static readonly int[] X={0,1,1,1,0,-1,-1,-1},Y={1,1,0,-1,-1,-1,0,1};
        void Wheel(int x,int y,int r){
            for(int i=-r;i<=r;i++) for(int j=-r;j<=r;j++)
                if(i*i+j*j<=r*r+1) Dot(x+i,y+j,i*i+j*j>=r*r?'n':'a');
            for(int i=0;i<8;i+=4){
                int a=(phase+i)%8;
                for(int t=1;t<r;t++) Dot(x+X[a]*t,y+Y[a]*t,i==0?'W':'o');
                Dot(x+X[a]*r,y+Y[a]*r,'g');
            }
            Dot(x,y,'d');
        }
        void Side(int era){
            var art=MilitaryPixels.Draw(era,2);
            for(int i=0;i<art.Length;i++)art[i].CopyTo(0,rows[H-art.Length+i],3,26);
            if(era<=0){
                Bar(7,1,5,5,'.'); Wheel(9,3,2);
                for(int i=0;i<2;i++){
                    int x=19+5*i;
                    Bar(x,1,1,3,'.');
                    int offset=X[(phase+4*i)%8];
                    Bar(x+offset,1,1,2,'d');Dot(x,3,'r');
                }
            }else if(era==1){
                Bar(9,1,7,7,'.');Wheel(12,4,3);
            }else if(era<5){
                // Opposite runs of the chain move around the sprockets.
                for(int i=0;i<18;i++){
                    Dot(6+i,1,Link(i+phase));
                    Dot(6+i,4,Link(i-phase));
                }
                for(int i=0;i<5;i++){
                    int q=(phase/2+i)%4;
                    Dot(7+4*i+(q==1||q==2?1:0),2+(q<2?1:0),'M');
                }
                Dot(5,2,Link(phase-1));Dot(5,3,Link(phase-2));
                Dot(24,2,Link(phase+18));Dot(24,3,Link(phase+19));
            }else for(int i=0;i<13;i++) Dot(8+i,3,Glow(i));
        }
        char Link(int k){return "VDDHVDHD"[(k+800)%8];}
        char Glow(int k){return "ILLFFFFL"[(k+phase)%8];}
        void End(int era,int dir){
            bool front=dir<0;
            if(era<=1){
                int r=era==1?7:6;
                for(int i=-1;i<=1;i+=2){
                    int x=15+i*r;
                    Bar(x,1,2,7,'n');
                    for(int j=1;j<=7;j++) Dot(x,j,Link(j+dir*phase));
                }
                Bar(16-r,4,2*r,2,'a');
                if(era==1){
                    Bar(13,5,6,5,'g');Bar(14,7,4,3,'M');
                    Bar(15,front?6:9,2,front?3:6,'D');
                    Bar(14,front?6:14,4,2,'d');
                }else{
                    Bar(11,6,10,4,era==0?'S':'a');Bar(11,9,10,1,'o');
                    Bar(14,10,4,4,'g');Bar(14,12,4,1,'s');
                    if(era==0){Bar(10,9,1,8,'d');Bar(11,15,4,2,'R');}
                    if(front){
                        Bar(13,4,6,6,'r');Bar(14,6,4,5,'a');Bar(14,6,4,2,'d');
                        for(int i=0;i<2;i++) Bar(13+i*5,1,1,3+(phase/4+i)%2,'d');
                    }else Bar(15,13,2,3,'a');
                }
                return;
            }
            char hull=Paint(era);
            for(int s=0;s<2;s++){
                int x=7+s*13;
                for(int j=era==5?3:1;j<8;j++)
                    Bar(x,j,5,1,era==5?Glow(j):Link(j+phase*dir));
            }
            Bar(11,3,10,5,'D');Bar(7,6,18,4,hull);Bar(8,9,16,2,'M');
            Bar(8,7,3,1,front?'W':'R');Bar(21,7,3,1,front?'W':'R');
            Bar(10,10,12,4,hull);Bar(11,13,10,1,'I');
            if(!front) for(int i=12;i<=19;i+=2) Bar(i,7,1,2,'H');
            if(era>=4) Bar(10,11,12,1,'L');
            Bar(15,front?6:12,2,6,era>=4?'F':'d');
            Bar(14,front?5:17,4,2,era>=4?'L':'D');
        }
        char Paint(int era){return era==2?'g':era==3?'b':era==4?'V':'Q';}
        void Diagonal(int era,int dir){
            if(era<=1){
                int x=dir>0?9:13;
                Wheel(17,7,2);
                for(int i=0;i<17;i++) Bar(7+i,6+dir*(i-8)/4,1,2,'a');
                if(era==1){
                    for(int i=0;i<16;i++) Bar(11+i,9+dir*i/4,1,3,i>12?'d':'g');
                    Bar(13,11,5,1,'M');
                }else{
                    Bar(6,6,10,5,era==0?'S':'a');Bar(6,10,10,1,'o');
                    Bar(9,11,4,4,'g');Bar(10,12,3,2,'s');
                    if(era==0){Bar(6,9,1,9,'d');Bar(7,16,4,2,'R');}
                    int h=dir>0?8:3;
                    for(int i=0;i<2;i++) Bar(19+5*i+X[(phase+4*i)%8],h-2,1,4,'d');
                    Bar(18,h+1,8,5,'r');Bar(23,h+4,3,5,'a');Bar(25,h+5,3,2,'a');
                }
                Wheel(x,4,3);
                return;
            }
            char hull=Paint(era);
            for(int i=0;i<20;i++){
                int y=3+dir*(i-10)/4;
                Bar(6+i,y+1,1,8,hull);
                if(era!=5){
                    Bar(6+i,y,1,4,'D');Dot(6+i,y,Link(i+phase));
                    Dot(6+i,y+3,Link(i-phase));if(i%3==1) Dot(6+i,y+1,'V');
                }else Dot(6+i,y+2,Glow(i));
                Dot(6+i,y+7,'M');
            }
            Bar(dir<0?20:6,5,6,3,'H');
            Bar(dir<0?21:7,7,4,1,dir<0?'W':'R');
            Bar(10,10,12,4,hull);Bar(12,14,8,1,'I');
            Bar(11,11,4,1,era>=4?'L':'Y');
            for(int i=0;i<12;i++){
                int y=12+dir*i/2;
                Bar(17+i,y,1,2,era>=4?'F':'d');
                if(era>=4) Dot(17+i,y+1,'L');
            }
        }
        internal static string[] Draw(int era,int view,int step){
            var d=new DriveArt(step);
            if(view==0)d.Side(era);
            else if(Math.Abs(view)==2)d.End(era,Math.Sign(view));
            else d.Diagonal(era,view);
            return Array.ConvertAll(d.rows,r=>new string(r));
        }
    }
}
