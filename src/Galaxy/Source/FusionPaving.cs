namespace Galaxy
{
    internal static class FusionPaving
    {
        public const int Period=80, Plaza=Period*Period, Road=Plaza*2, Edge=Road+256, Apron=Edge+16, Border=Apron+36, Count=Border+1024;
        internal static readonly int[] DX={-1,1,0,0,-1,1,-1,1};
        internal static readonly int[] DY={0,0,-1,1,-1,-1,1,1};

        public static int Margin(int mask,int x,int y)
        {
            return Border+mask+256*((x&1)+2*(y&1));
        }

        static int Verge(int key,int x,int y)
        {
            int mask=(key-Border)&255;
            int variant=(key-Border)>>8;
            int u=x+16*(variant&1), v=y+8*(variant&2);
            int noise=(u*37+v*73+u*v*11)&31;
            int distance=32;
            for(int i=0;i<8;i++)
            {
                if((mask&(1<<i))==0) continue;
                int a=DX[i]<0?x:DX[i]>0?15-x:0;
                int b=DY[i]<0?y:DY[i]>0?15-y:0;
                int d=i<4?a+b:(a+b)*2/3+3;
                distance=System.Math.Min(distance,d);
            }
            // Paired exposed sides round off projecting corners.
            int side=(x<8?1:2)|(y<8?4:8);
            if((mask&side)==side)
                distance=System.Math.Min(distance,System.Math.Min(x,15-x)+System.Math.Min(y,15-y)-5);
            int fringe=distance+((u/4+v/4)&1);
            if(fringe<3) return 9;
            if(fringe<6) return noise<6?10:8;
            if(fringe<8) return noise<10?8:11;
            if(distance==8) return 1;
            return (u+2*v)%11<2?4:noise<9?2:3;
        }
        public static int Panel(int x,int y,bool plaza)
        {
            return (plaza?Plaza:0)+(x%Period)+(y%Period)*Period;
        }

        // The repeating unit is a whole district. Features use world pixel
        // coordinates, including across the wrap at the edge of the atlas.
        public static int Surface(int x,int y,bool plaza)
        {
            int u=(x+2*y+17)&255, v=(2*x-y+75)&255;
            int bend=System.Math.Abs(v-128);
            u=(u+System.Math.Max(0,bend-65)/2)&255;
            int block=u>>5;
            int along=(v+block*13)&255;
            int strip=u&31;
            int green=(x-y+System.Math.Abs((y&127)-64)/2+61)&127;
            int noise=unchecked((x*73+y*137+x*y*19) & 255);
            // Diagonal distributor with a narrow luminous edge and service bays.
            int trunk=System.Math.Abs(u-13);
            if(trunk<=13)
            {
                if(trunk>=12) return 0;
                if(trunk>=9) return (v&63)<8?5:4;
                if(trunk<=1) return 5;
                if(trunk<=3) return 0;
                return 6;
            }
            if(v<7) return v<2?0:v==4?4:2;
            // Planting has its own three tones, independent of concrete.
            int leaves=noise<44?10:noise>210?11:8;
            if(green<13 && u>20) return green<2?11:leaves;
            if(green<16 && u>20) return 3;
            if(strip<3 && (along&127)<87) return strip==1 && (along&63)<8?4:1;

            // Subdivide each angled strip into offset service runs. Each
            // run has its own pitch, independent of the 16px tile grid.
            int bay=(strip-3)/10;
            int across=(strip+7)%10;
            int shift=block*7+bay*19;
            int run=(along+shift)&255;
            int pitch=bay==1?16:32;
            int step=run%pitch;
            int module=(block*13+bay*7+run/pitch*3)&7;
            if(module==5 || module==7)
            {
                if(across==2 && step>3) return 3;
                if(step==4 && across>4) return 1;
                return module==5?2:plaza?3:leaves;
            }
            if(across==0) return (run&31)<5?4:1;
            if(across==1) return 3;
            if(step<2) return 2;
            if(step==2) return 1;
            if(module==0) return across==2?11:leaves;
            if(module==1 || module==6) // paired conduits with couplers
            {
                if(across==3 || across==7) return step%11<2?4:3;
                if(across==5 && step>5) return step%13<3?5:1;
                return 2;
            }
            if(module==2) // inset radiator fins
            {
                if(across>3 && across<9 && step>4 && step<pitch-2)
                    return step%6<3?1:3;
                return plaza?3:2;
            }
            if(across==8 && step%12<4) return module==3?7:1;
            if(across==3 && step<pitch-4) return 4;
            if(step>6 && step<pitch-4 && across>4 && across<8)
                return module==4?3:1;
            return plaza?3:2;
        }

        public static int Foundation(int i,int j,bool large,bool compact)
        {
            return Apron+(compact?18:0)+(large?9:0)+i+1+(j+1)*3;
        }

        public static int Distance(int key)
        {
            int n=(key-Apron)%9, x=n%3-1, y=n/3-1;
            return x*x+y*y;
        }

        // A single chamfered plinth spans the footprint. The entrance ramp
        // faces the same way as the amber doors on the building sprites.
        static int Plinth(int key,int x,int y)
        {
            bool large=(key-Apron)%18>=9;
            bool compact=key>=Apron+18;
            int n=(key-Apron)%9;
            int a=System.Math.Abs(n%3*16+x-24);
            int b=n/3*16+y-24;
            int half=23;
            int depth=compact && b<0?5:large?16:13;
            int inset=System.Math.Min(half-a,depth-System.Math.Abs(b));
            inset=System.Math.Min(inset,half+depth-6-a-System.Math.Abs(b));
            if(b<0 && b>=-depth-3 && a<=4)
            {
                if(a==4) return 0;
                if(a==3) return b%4==0?7:3;
                return b%3==0?4:2;
            }
            if(inset<0) return 9;
            if(inset==0) return 0;
            if(inset==1) return b<0?3:6;
            if(inset==2) return b<0 && a>7 && a<14?5:4;
            if(inset==3) return 2;
            if(a>=half-6 && b%3==0) return 4;
            if(b<0 && a==6) return 7;
            return b<0?3:2;
        }

        public static int Pixel(int key,int x,int y)
        {
            if(key>=Border) return Verge(key,x,y);
            if(key>=Apron) return Plinth(key,x,y);
            if(key<Road)
            {
                int panel=key%Plaza;
                return Surface((panel%Period*16+x)/5,(panel/Period*16+y)/5,key>=Plaza);
            }
            // Bits 0..3 are W E S N. Bits 4..7 are SW SE NW NE.
            // Use doubled pixel centres for symmetry about the grid corners.
            int dx=x*2-15, dy=y*2-15;
            int ax=System.Math.Abs(dx), ay=System.Math.Abs(dy);
            int index=(dx>0?1:0)+(dy>0?2:0);
            int d;
            if(key>=Edge)
            {
                if(((key-Edge)&(1<<index))==0) return 9;
                d=(32-ax-ay)*7/10;
            }
            else
            {
                int mask=key-Road;
                bool h=(mask&(dx<0?1:2))!=0, v=(mask&(dy<0?4:8))!=0;
                d=System.Math.Max(ax,ay)+System.Math.Min(ax,ay)/2;
                if(h) d=System.Math.Min(d,ay);
                if(v) d=System.Math.Min(d,ax);
                if((mask&(16<<index))!=0)
                    d=System.Math.Min(d,System.Math.Abs(ax-ay)*7/10);
                // Clip an isolated right angle into a diagonal link.
                if(mask==5 || mask==6 || mask==9 || mask==10)
                {
                    int a=(mask&1)!=0?-dx:dx, b=(mask&4)!=0?-dy:dy;
                    d=a-b>=8?ay:b-a>=8?ax:System.Math.Abs(a+b-8)*7/10;
                }
            }
            if(d<=1) return 5;
            if(d<=5) return 4;
            if(d<=7) return 1;
            if(key>=Edge && d<=11) return d==11?1:2;
            return 9; // transparent shoulder reveals the same district surface
        }
    }
}
