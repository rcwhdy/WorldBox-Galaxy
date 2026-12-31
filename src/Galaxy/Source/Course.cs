using System;
namespace Galaxy
{
    // World units, independent of camera zoom and sprite animation.
    internal sealed class Patrol
    {
        internal static float GroundMultiplier(int era) { return .8f; }
        internal long id;
        internal float cx,cy;
        internal bool anchored;

        // Fly an arc at cruise speed. When the centre moves, intercept the
        // circle tangentially instead of stopping at a sequence of waypoints.
        internal void Step(long actor,float x,float y,float focusX,float focusY,bool follow,
            float speed,float dt,int width,int height,out float nx,out float ny)
        {
            nx=x;ny=y;
            if(dt<=0 || width<4 || height<4)return;
            double radius=Math.Min(7+(actor%5), (Math.Min(width,height)-2)*.44);
            int sign=(actor&1)==0?1:-1;
            if(!anchored || id!=actor || follow){
                id=actor;
                cx=(float)Math.Max(radius+.25,Math.Min(width-1.25-radius,follow?focusX:x+sign*radius));
                cy=(float)Math.Max(radius+.25,Math.Min(height-1.25-radius,follow?focusY:y));
                anchored=!follow;
            }
            double dx=x-cx,dy=y-cy,d=Math.Sqrt(dx*dx+dy*dy);
            double distance=Math.Max(.01f,speed)*dt;
            double angle=Math.Atan2(dy,dx);
            double radial=Math.Max(-distance*.85,Math.Min(distance*.85,radius-d));
            double next=Math.Max(.001,d+radial);
            double arc=Math.Sqrt(Math.Max(0,distance*distance-radial*radial));
            angle+=sign*Math.Min(.62,arc/Math.Max(1,(d+next)*.5));
            nx=(float)Math.Max(0,Math.Min(width-1,cx+next*Math.Cos(angle)));
            ny=(float)Math.Max(0,Math.Min(height-1,cy+next*Math.Sin(angle)));
            // At a corner a tangential step can point entirely out of bounds.
            if(Math.Abs(nx-x)+Math.Abs(ny-y)<.00001 && d>0){
                double inward=Math.Min(1,distance/d);
                nx=(float)(x-dx*inward);ny=(float)(y-dy*inward);
            }
        }
    }

    // Logical heading in degrees: east=0, north=90. Keep the last bearing at rest.
    internal sealed class Course
    {
        internal float angle,bank;
        internal int view,frame,heading;
        internal bool mirror;
        double travel;
        bool started;
        internal void Advance(float dx,float dy,float scale,int era,bool air)
        {
            double distance=Math.Sqrt(dx*dx+dy*dy);
            if(distance<.00001 || distance>24 || scale<.001f) return;
            float desired=(float)(Math.Atan2(dy,dx)*180/Math.PI);
            float delta=(desired-angle+540f)%360f-180f;
            if(air){
                float turn=(float)distance*33f;
                angle=started?angle+Math.Max(-turn,Math.Min(turn,delta)):desired;
                if(angle>180)angle-=360;
                if(angle< -180)angle+=360;
                float target=started?Math.Max(-24,Math.Min(24,delta*.65f)):0;
                bank+=Math.Max(-turn,Math.Min(turn,target-bank));
            }else{
                // Four degrees of hysteresis keep diagonal paths from dithering.
                if(!started || Math.Abs(delta)>26.5f) angle=45f*(float)Math.Round(desired/45);
                mirror=Math.Abs(angle)>90;
                view=(int)((mirror?Math.Sign(angle)*180-angle:angle)/45);
                double pixels=distance/scale;
                travel=(travel+pixels*(era<=1?8.0/(2*Math.PI*(era==1?3:2)):1))%8;
                frame=(int)travel;
            }
            int sectors=air?32:16;
            float raw=air?angle:desired;
            float err=(raw-heading*360f/sectors+540f)%360f-180f;
            if(air || !started || Math.Abs(err)>13f)
                heading=((int)Math.Round(raw*sectors/360f)+sectors)%sectors;
            started=true;
        }
    }
}
