using System;

namespace Galaxy
{
    // Pixel coordinates start at the bottom left. All parts share a ground line
    // and a light source on the left. No Unity calls or gameplay RNG here.
    internal sealed partial class BuildingArt
    {
        private const int Width = 40, Height = 44;
        private readonly char[,] pixels = new char[Width, Height];
        private uint state;
        private readonly int era;
        private readonly char wall, roof, trim;
        private readonly int window;
        private int top;

        internal static int Variant(long seed, string planet, long id, int x, int y)
        {
            unchecked
            {
                uint h = (uint)(seed ^ (seed >> 32) ^ id ^ (id >> 32));
                if (planet != null) foreach (char c in planet) h = h * 16777619u ^ c;
                h ^= (uint)x * 0x9e3779b9u ^ (uint)y * 0x85ebca6bu;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu;
                return (int)((h ^ (h >> 16)) & 63);
            }
        }

        private BuildingArt(string kind, int age, int variant)
        {
            era = age;
            unchecked
            {
                state = 2166136261u;
                foreach (char c in kind) state = (state ^ c) * 16777619u;
                state ^= (uint)(age * 1973 + variant * 7919);
                if (state == 0) state = 17;
            }
            wall = Pick(age == 1 ? "wsst" : age == 2 ? "aSts" : "ssSw");
            roof = Pick(age == 1 ? "RarB" : age == 2 ? "gBar" : "gbS");
            trim = Pick(age <= 2 ? "aRd" : "bdg");
            window = Roll(3);
        }

        private int Roll(int n)
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return (int)(state % (uint)n);
        }
        private char Pick(string colors) { return colors[Roll(colors.Length)]; }
        private void Dot(int x, int y, char c)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) throw new InvalidOperationException("Building outside lot");
            pixels[x,y] = c;
            if (y > top) top = y;
        }
        private void Fill(int x, int y, int w, int h, char c)
        {
            for (int i=0;i<w;i++) for (int j=0;j<h;j++) Dot(x+i,y+j,c);
        }
        private void Box(int x,int y,int w,int h,char c)
        {
            Fill(x,y,w,h,c);
            // Light falls across the top plane and the right face recedes.
            if(c!='n') Fill(x,y+h-1,w,1,c=='a'?'o':c=='g'?'S':'w');
            Fill(x+w-1,y,1,h-1,c=='a'?'r':c=='n'?'n':'g');
        }

        // Wave function collapse over a row of attached bays. Each bit is one
        // possible height. Adjacent bays may step by at most one storey.
        internal int[] Skyline(int count,int anchor)
        {
            int[] masks = new int[count];
            for (int i=0;i<count;i++) masks[i] = 7;
            masks[anchor] = 4;
            while (true)
            {
                bool changed;
                do
                {
                    changed = false;
                    for (int i=0;i<count;i++)
                    {
                        int options = masks[i];
                        for (int j=i-1;j<=i+1;j+=2)
                        {
                            if (j<0 || j>=count) continue;
                            int m=masks[j];
                            options &= m | (m<<1) | (m>>1);
                        }
                        if (options==0) throw new InvalidOperationException("No compatible bay");
                        if (masks[i]!=options) { masks[i]=options; changed=true; }
                    }
                } while (changed);
                int choice=-1, fewest=4;
                int start=Roll(count);
                for (int j=0;j<count;j++)
                {
                    int i=(start+j)%count, m=masks[i];
                    int n=(m&1)+((m>>1)&1)+((m>>2)&1);
                    if (n>1 && n<fewest) { choice=i; fewest=n; }
                }
                if (choice<0) break;
                int pick=Roll(fewest);
                for (int bit=1;bit<=4;bit<<=1)
                    if ((masks[choice]&bit)!=0 && pick--==0) { masks[choice]=bit; break; }
            }
            for(int i=0;i<count;i++) masks[i] = masks[i]==4 ? 2 : masks[i]-1;
            return masks;
        }

        private void Block(int x,int y,int w,int h,char facing)
        {
            Box(x,y,w,h,facing);
            Fill(x+1,y+1,1,h-2,'w');
            Fill(x+w-4,y+1,3,h-2,'g');
            Fill(x+1,y+1,w-2,1,'d');
            Fill(x+1,y+h-2,w-3,1,'S');
            for (int i=0;i<w*h/32;i++)
                Dot(x+2+Roll(w-6),y+2+Roll(h-4),facing=='a'?'r':'S');
        }

        // Project the ridge away from the viewer. Each column starts at
        // the front gable and ends at the corresponding rear roof tile.
        private void Roof(int x,int y,int w,int rise)
        {
            int depth=Math.Min(Height-1-y-rise, Math.Min(9,4+w/5));
            bool warm=roof=='R'||roof=='a'||roof=='r';
            char light=warm?'o':'c', shade=warm?'r':'B';
            char tile=warm?(roof=='a'?'a':'R'):(roof=='g'?'g':'b');
            int mid=(w-1)/2;
            for(int i=0;i<w;i++)
            {
                int z=rise*Math.Min(i,w-1-i)/mid;
                Fill(x+i,y,1,z+1,i>mid?'S':wall);
                Dot(x+i,y+z,'n');
                for(int j=1;j<=depth;j++)
                {
                    bool seam=(j+i/3)%4==0;
                    char c=i<mid?(seam?tile:light):(seam?shade:tile);
                    if(i==0 || i==w-1 || j==1) c=shade;
                    if(i==mid || i==w-1-mid) c=j==1?shade:light;
                    if(i==mid+1 && j>1) c=shade;
                    // Keep the clay/slate centre, paint the eaves and ridge.
                    if(j==1)c='3';
                    else if(j==2 || i==mid || i==w-1-mid)c=i<=mid?'0':'2';
                    else if(i==0 || i==w-1)c='4';
                    Dot(x+i,y+z+j,c);
                }
            }
            if(rise>=4) Fill(x+mid-1,y,3,2,'d');
        }

        private void Terrace(int x,int y,int w,int depth)
        {
            depth=Math.Min(depth,Height-1-y);
            Fill(x,y,w,1,'d');
            Fill(x,y+1,w,2,'S');
            for(int j=3;j<=depth;j++){
                int inset=(j-1)/2;
                Fill(x+inset,y+j,w-2*inset,1,'S');
            }
            Fill(x+2,y+2,w-4,depth-2,'s');
            Fill(x+2,y+depth,w-4,1,'w');
            Fill(x+1,y+2,1,depth-2,'w');
            Fill(x+w-2,y+2,1,depth-2,'g');
            if(w>=16 && depth>=5){
                Fill(x+w-9,y+2,6,2,'g');
                Fill(x+w-10,y+3,6,2,'B');
                for(int i=0;i<3;i++) Dot(x+w-10+2*i,y+4,'b');
            }
            Fill(x,y+1,w-1,1,'1'); Fill(x,y,w,1,'3');
        }
        private void Windows(int x,int y,int w,int floors)
        {
            int step=window==1 ? 5 : 4;
            for(int f=0;f<floors;f++)
            {
                int row=y+3+f*4;
                if (era>=3 && window==2) Fill(x+1,row,w-5,3,'B');
                for(int i=x+2;i+2<x+w-4;i+=step)
                {
                    char glass=Roll(7)==0 ? 'y' : era==1?'b':'c';
                    Fill(i,row,step-2,3,'n');
                    Fill(i,row,step-2,1,glass);
                    if (era>=3 || window==1) Dot(i,row+1,'b');
                    if (era==1) Dot(i,row+2,wall);
                }
                if (era==2 || (era>=4 && f%2==0))
                    Fill(x+1,row+3,w-5,1,era==2?'a':trim);
                Dot(x+w-3,row,'B');
            }
        }

        private void Door(int x,int y,int w)
        {
            Box(x,y,w,6,'n');
            Fill(x+1,y+1,w-2,3,era<=2?'a':'b');
            Fill(x,y,w,1,'g');
            Fill(x-1,y+5,w+2,1,'g');
            Fill(x,y+6,w,1,'1');
            Dot(x+1,y+2,'y');
        }

        private void Dome(int x,int y,int radius,bool split)
        {
            for(int j=0;j<=radius;j++)
            {
                int half=(int)Math.Sqrt(radius*radius-j*j);
                Fill(x-half-1,y+j,2*half+3,1,'s');
                Fill(x-half,y+j,2*half+1,1,'s');
                if(half>1) { Dot(x-half+1,y+j,'W'); Fill(x+half/2,y+j,half-half/2+1,1,'g'); }
                if(split) Dot(x,y+j,'n');
            }
            Dot(x,y+radius+1,'w');
            Fill(x-radius-1,y,2*radius+3,1,'d');
        }

        private void Stack(int x,int y,int height)
        {
            Box(x,y,4,height,'S');
            Fill(x+1,y+1,1,height-2,'s');
            for(int i=height-3;i>height-9 && i>0;i-=4) Fill(x+1,y+i,2,2,'1');
            Fill(x,y+height-1,4,1,'g');
        }
        private void Mast(int x,int y,int height)
        {
            Fill(x,y,1,height,'d');
            Fill(x-1,y+height-3,3,1,'d');
            Dot(x,y+height,'R');
        }

        private void House(string kind)
        {
            bool tower=kind=="type_watch_tower", hall=kind=="type_hall";
            bool temple=kind=="type_temple", market=kind=="type_market";
            bool library=kind=="type_library", military=kind=="type_barracks";
            int bays=tower?1:market||military?4:2+Roll(3);
            int stride=bays==4?8:bays==3?10:bays==2?12:14;
            int width=stride*bays+3, left=(Width-width)/2;
            int peak=hall||temple ? bays/2 : Roll(bays);
            int[] shape=Skyline(bays,peak);
            int max=tower?4+Roll(2):market?2:military?3:era<=2?2+Roll(2):era==3?3+Roll(2):5+Roll(2);
            if(hall||temple) max=Math.Min(max,5);
            int height=4+4*max;
            Fill(left-1,0,width+2,2,'g');
            if(era==2) Stack(left+2,3,height+2+Roll(5));
            for(int i=0;i<bays;)
            {
                int end=i+1;
                while(end<bays && shape[end]==shape[i] && Roll(3)!=0) end++;
                int x=left+i*stride, w=stride*(end-i)+3;
                int floors=Math.Max(1,max-2+shape[i]), h=4+4*floors;
                Block(x,1,w,h,wall);
                Windows(x,1,w,floors);
                if(era==1 || (era==2 && Roll(2)==0)) Roof(x,h,w,3+Roll(3));
                else
                {
                    Terrace(x,h,w,6);
                    if(Roll(3)!=0) Box(x+2+Roll(w-8),h+3,6,3,'S');
                    if(era>=4 && Roll(2)==0) Mast(x+w-4,h+3,4+Roll(4));
                }
                i=end;
            }
            int mid=left+stride*peak+stride/2;
            if(tower)
            {
                Block(left-2,height-4,width+4,7,wall);
                Fill(left,height-1,width,2,'B');
                for(int i=0;i<width;i+=4) Dot(left+i,height-1,'c');
                int annex = 8 + Roll(6);
                if(Roll(3)!=0)
                {
                    Block(3,1,12,annex,wall); Windows(3,1,12,1);
                    if(era<=2) Roof(3,annex,12,3);
                    else Box(5,annex,6,4,'S');
                }
                if(Roll(3)==0) { Fill(left+width,height-3,3,1,'g'); Mast(left+width+2,height-3,10); }
                if(era<=2 && Roll(3)!=0) Roof(left-2,height+2,width+4,3+Roll(4));
                else { Terrace(left-2,height+2,width+4,5); Mast(mid,height+5,6); }
            }
            if(era==4 && !tower && !hall && !temple && !market && !military)
            {
                Box(mid-4,height-1,9,4,'B');
                Mast(mid,height+2,6);
                for (int j=0;j<3;j++) Fill(mid-3+j,height+4+j,7-j*2,1,'c');
            }
            if(temple || hall)
            {
                if (temple) Dome(mid,height,6,false);
                else { Box(mid-4,height-2,9,8,'s'); Terrace(mid-4,height+5,9,3); Box(mid-2,height,5,5,'w'); Dot(mid,height+2,'n'); Dot(mid,height+3,'n'); }
                if(hall) { Fill(mid,height+6,1,5,'d'); Fill(mid+1,height+9,4,2,'1'); Dot(mid+4,height+9,'3'); }
            }
            if(market)
            {
                for(int i=1;i<width-2;i++) Fill(left+i,6,1,3,(i/3)%2==0?'w':'1');
                Fill(left+1,5,width-3,1,'n');
                for(int i=2;i<width-4;i+=6) { Fill(left+i,1,1,4,'a'); Fill(left+i+1,2,4,1,Pick("yoa")); }
            }
            if(military)
            {
                for(int i=0;i<width-1;i+=4) Box(left+i,height-4,3,4,'g');
                Mast(left+4,height,8); Fill(left+5,height+6,5,2,'1'); Fill(left+8,height+6,2,1,'3');
            }
            if(library||hall||temple)
            {
                for(int i=-6;i<=6;i+=3) Fill(20+i,2,2,7,'w');
                Fill(12,9,17,2,'d'); Fill(13,10,15,1,'w');
                if(era<=2) Roof(11,11,19,3);
            }
            Door(tower||hall||temple||library?17:left+2+Roll(width-10),1,military?8:5);
        }
        private void Tank(int x,int h)
        {
            Block(x,1,8,h,'s');
            Fill(x+1,h-3,6,2,'2'); Fill(x+1,h-2,4,1,'0');
            Fill(x+1,3,6,1,'g');
            Fill(x+2,h+1,4,1,'g');
        }

        private void Cooling(int x,int h)
        {
            for(int y=1;y<=h;y++)
            {
                int edge=(int)Math.Round(3*Math.Sin(Math.PI*y/h));
                int span=15-edge*2;
                Fill(x+edge,y,span,1,'S');
                Fill(x+edge+1,y,span-2,1,'S');
                Fill(x+edge+1,y,span/2,1,'s');
                Dot(x+edge+2,y,'w');
                Dot(x+14-edge-1,y,'g');
            }
            Box(x,h-1,15,3,'g');
            Fill(x,1,15,3,'d');
            for(int i=1;i<14;i+=3) Fill(x+i,1,1,2,'n');
        }

        private void Works(string kind)
        {
            int h=9+Roll(5), x=3+Roll(5);
            int count=1+Roll(3), tall=21+Roll(7);
            switch(kind)
            {
                case "galaxy_observatory":
                    int center=14+Roll(12), r=6+Roll(4);
                    Block(center-r-2,1,2*r+5,h+2,wall);
                    Windows(center-r-2,1,2*r+5,1);
                    Dome(center,h+2,r,true);
                    for(int j=0;j<9;j++)
                    {
                        Fill(center+j,h+5+j,4,1,'g');
                        Fill(center+j+1,h+5+j,2,1,'S');
                    }
                    Fill(center+8,h+13,4,1,'n');
                    break;
                case "galaxy_power_plant":
                    if(count==1) Cooling(17,tall-3);
                    if(count==2 && Roll(2)==0) Cooling(16,tall-6);
                    for(int i=0;i<count;i++) Stack(4+8*i,1,tall-Roll(4));
                    Mast(33,h-2,13);
                    for(int i=0;i<3;i++) Fill(30,h+2+3*i,7,1,'d');
                    break;
                case "galaxy_steel_mill":
                    Stack(28,1,tall);
                    Box(x+4,h+3,25-x,4,'g');
                    Block(x,1,13,tall-3,'a');
                    for(int j=8;j<tall-3;j+=4) Box(x-1,j,15,3,'g');
                    Box(x+2,tall-3,9,4,'S');
                    break;
                case "galaxy_vehicle_works":
                    if(era==1){
                        Block(4,1,32,h+1,wall);
                        Roof(3,h+1,34,5);
                        for(int bay=0;bay<2;bay++){
                            int door=7+bay*15;
                            Fill(door,1,10,7,'a');
                            Fill(door+4,1,1,7,'r');
                            Fill(door,6,10,1,'r');
                            Fill(door,2,10,1,'r');
                        }
                        Fill(3,0,34,1,'g');
                        return;
                    }
                    Block(3,1,34,h+5,wall);
                    for(int j=0;j<3;j++){
                        int bay=4+j*11;
                        Roof(bay,h+5,11,3);
                        Fill(bay+1,2,8,h,'B');
                        for(int k=0;k<h-2;k+=2) Fill(bay+1,3+k,8,1,'b');
                        Fill(bay+1,h+2,8,1,'y');
                    }
                    Mast(32,h+8,6);
                    Fill(2,0,36,1,'g');
                    return;
                case "galaxy_machine_works":
                    for(int i=0;i<count;i++) Stack(6+i*8,1,tall-5);
                    Block(3,1,34,h+2,wall);
                    if (count==1)
                    {
                        Roof(2,h+2,36,6);
                        Box(22,1,13,h+8,'a');
                        Fill(23,h+5,11,2,'B');
                        for(int i=24;i<=32;i+=3) Dot(i,h+5,'c');
                    }
                    else for(int i=0;i<3;i++)
                    for(int j=0;j<10;j++)
                    {
                        int slope=j/2;
                        Fill(4+i*11+j,h+2,1,slope+1,'b');
                        Dot(4+i*11+j,h+2+slope,'S');
                    }
                    break;
                default:
                    Block(x+3,1,23,tall-5,'s');
                    Windows(x+3,1,23,3);
                    Box(x+6,tall-5,10,4,'g');
                    Mast(x+20,tall-6,8);
                    if(count>1) Dome(x+10,tall-4,4,false);
                    break;
            }
            int front=kind=="galaxy_observatory"?8:h;
            int w=20+Roll(10);
            Block(x,1,w,front,wall);
            Windows(x,1,w,1);
            Terrace(x,front,w,kind=="galaxy_observatory"?4:6);
            Fill(x+1,front-1,w-2,1,'2');
            if(kind=="galaxy_steel_mill")
            {
                Box(x+3,1,12,6,'n');
                Fill(x+4,2,10,2,'R'); Fill(x+5,2,8,1,'o'); Fill(x+7,2,4,1,'y');
            }
            else if(kind=="galaxy_machine_works")
            {
                int doors=w>24 && Roll(2)==1 ? 2 : 1;
                for(int i=0;i<doors;i++)
                {
                    int dx=x+2+i*10;
                    Box(dx,1,9,7,'g');
                    for(int j=2;j<7;j+=2) Fill(dx+1,j,7,1,'S');
                    Fill(dx,7,9,1,'d');
                }
            }
            else Door(x+2+Roll(w-11),1,5);
            if(w+x<31 && kind!="galaxy_observatory")
            {
                Fill(w+x,3,31-w-x,2,'d');
                Fill(w+x,4,31-w-x,1,'S');
                Tank(30,6+Roll(5));
            }
            Fill(2,0,36,1,'g');
        }

        internal static bool IsFusion(string kind,int stage)
        {
            return stage==5 || kind=="galaxy_fusion_lab" || kind=="galaxy_food_synthesizer";
        }

        internal static int PlanDensity(int width) { return width / Width; }

        internal static float RenderWidth(string kind,int stage,bool large)
        {
            return IsFusion(kind,stage) ? (large?88.2f:66.6f) : (large?40f:32f);
        }

        internal static string[] Generate(string kind,int stage,int variant)
        {
            if(kind=="galaxy_space_base") return LaunchArt.Draw(variant,LaunchArt.Ready);
            var a=new BuildingArt(kind,stage,variant);
            if(IsFusion(kind,stage)) a.Fusion(kind);
            else if(kind.StartsWith("galaxy_")) a.Works(kind);
            else a.House(kind);
            bool mirror=a.Roll(2)==1;
            var result=new string[a.top+1];
            var row=new char[Width];
            for(int y=0;y<=a.top;y++)
            {
                for(int x=0;x<Width;x++)
                {
                    char c=a.pixels[mirror?Width-1-x:x,y];
                    row[x]=c==0?'.':c;
                }
                result[a.top-y]=new string(row);
            }
            return IsFusion(kind,stage) ? DetailFusion(result,variant,kind) : result;
        }
    }
}
