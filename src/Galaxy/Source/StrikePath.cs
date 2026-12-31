using System;

namespace Galaxy
{
    internal sealed class StrikePath
    {
        internal static int Radius(bool missile){return missile?12:10;}
        internal static int Scorch(int x,int y,int seed,bool missile)
        {
            int r2=x*x+y*y;
            if(r2>81)return 0;
            double angle=Math.Atan2(y,x),phase=(seed&1023)*.006136;
            int h=unchecked(seed^x*73856093^y*19349663);
            h=unchecked((h^(h>>16))*1103515245);
            double jitter=((h>>8)&255)/255.0-.5;
            double edge=.64*Math.Sin(3*angle+phase)+.43*Math.Cos(5*angle-phase)+.95*jitter;
            double d=Math.Sqrt(r2)-edge;
            double core=missile?4.15:3.15;
            if(d<=core)return 15;
            if(d<core+1.2)return 12;
            if(d<core+2.6+jitter)return 6+(h&3);
            return 0;
        }
        internal enum Tier { City, Army, Engaged, Capturing }
        internal static Tier Classify(bool capturing,bool engaged)
        {
            return capturing?Tier.Capturing:engaged?Tier.Engaged:Tier.Army;
        }
        internal static long Priority(int health,bool armored,Tier tier)
        {
            // Health and armor cannot promote a target into another tactical tier.
            return ((long)tier<<32)+Math.Max(0,health)+(armored?80L:0L);
        }
        readonly bool guided;
        readonly double aimX,aimY,run,rise,speed;
        internal double Speed {get{return guided?Math.Max(24,speed):speed;}}
        internal double x,y,heading,elapsed;
        internal bool hit;
        internal StrikePath(double tx,double ty,bool missile,int width=0,int height=0)
        {
            guided=missile;
            aimX=tx;aimY=ty;
            rise=height>0?Math.Max(.5,height-ty):34;
            run=width>0?Math.Min(Math.Max(10,rise*.27),Math.Max(0,width*.5-1))*(tx<width*.5?-1:1):10;
            x=tx-run;y=ty+rise;
            speed=Math.Sqrt(run*run+rise*rise)/1.5;
            heading=Math.Atan2(-rise,run);
        }
        // Simulated seconds, independent of render rate. Bank through turns and
        // reduce speed in tight turns so the seeker can reacquire a crossing unit.
        internal void Step(double dt,double tx,double ty)
        {
            if(hit || dt<=0)return;
            elapsed+=dt;
            if(!guided){
                double left=Math.Max(0,1-elapsed/1.5);
                x=aimX-run*left;y=aimY+rise*left;
                hit=left==0;
                return;
            }
            double dx=tx-x,dy=ty-y;
            double diff=Math.Atan2(dy,dx)-heading;
            diff=Math.Atan2(Math.Sin(diff),Math.Cos(diff));
            double turn=4.2*dt;
            heading+=Math.Max(-turn,Math.Min(turn,diff));
            double travel=Math.Max(24,speed)*dt*Math.Max(0,Math.Cos(diff));
            if(dx*dx+dy*dy<=Math.Pow(Math.Max(.25,travel),2)){
                x=tx;y=ty;hit=true;
                return;
            }
            x+=Math.Cos(heading)*travel;
            y+=Math.Sin(heading)*travel;
        }
    }
}
