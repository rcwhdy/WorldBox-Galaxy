using System;
using V=System.Numerics.Vector3;


namespace Galaxy
{
    // Position and tangent are unit vectors in a planet-centred frame.
    // Integrate in radians so the same steering limits work on small moons.
    public sealed class FighterOrbit
    {
        public V radial,forward;
        public float speed=.70f,turn;
        public double clock;
        const float MaxTurn=1.18f,TurnAcceleration=2.4f;
        static float Clamp(float a,float lo,float hi){return Math.Max(lo,Math.Min(hi,a));}
        static float Approach(float a,float b,float d){return a+Clamp(b-a,-d,d);}
        public static FighterOrbit Start(Spacecraft c,double now)
        {
            double phase=c.orbitPhase+now*2*Math.PI/Math.Max(.01,c.orbitPeriod);
            float cs=(float)Math.Cos(phase),sn=(float)Math.Sin(phase);
            double tilt=c.inclination*Math.PI/180;
            V north=new V(0,-(float)Math.Sin(tilt),(float)Math.Cos(tilt));
            return new FighterOrbit{radial=V.UnitX*cs+north*sn,forward=north*cs-V.UnitX*sn,clock=now,speed=(float)(2*Math.PI/Math.Max(.01,c.orbitPeriod))};
        }

        internal V Predict(float seconds)
        {
            double a=speed*seconds;
            return radial*(float)Math.Cos(a)+forward*(float)Math.Sin(a);
        }

        internal void Advance(double now,V aim,bool engaged,int hand)
        {
            double elapsed=Math.Min(.25,Math.Max(0,now-clock));
            clock=now;
            while(elapsed>0){
                float dt=(float)Math.Min(elapsed,1.0/90);
                elapsed-=Math.Min(elapsed,1.0/90);
                V side=V.Cross(radial,forward);
                float command=0, desired=.70f;
                if(engaged){
                    float cosine=Clamp(V.Dot(radial,aim),-1,1);
                    float bearing=(float)Math.Atan2(V.Dot(aim,side),V.Dot(aim,forward));
                    // Break past the target instead of reversing on top of it.
                    float close=Clamp((cosine-.87f)/.115f,0,1);
                    command=Clamp(bearing*1.9f,-MaxTurn,MaxTurn)*(1-close)+hand*.88f*close;
                    desired=.82f+.30f*Clamp((1-cosine)*1.4f,0,1)-.22f*Math.Abs(command);
                }
                turn=Approach(turn,command,TurnAcceleration*dt);
                speed=Approach(speed,desired,.44f*dt);
                double yaw=turn*dt,arc=speed*dt;
                V tangent=forward*(float)Math.Cos(yaw)+side*(float)Math.Sin(yaw);
                V old=radial;
                radial=V.Normalize(old*(float)Math.Cos(arc)+tangent*(float)Math.Sin(arc));
                V next=tangent*(float)Math.Cos(arc)-old*(float)Math.Sin(arc);
                forward=V.Normalize(next-radial*V.Dot(next,radial));
            }
        }
    }
}
