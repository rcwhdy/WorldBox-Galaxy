namespace Galaxy
{
    internal static class FusionSpacing
    {
        // Two samples per tile. The lot pivot is one plan pixel above
        // the bottom edge. Ignore transparent pixels and single antenna tips.
        internal sealed class Outline
        {
            readonly ulong[] rows;
            internal Outline(string[] art,float width)
            {
                int w=art[0].Length;
                double step=2.0*w/width;
                int pivot=BuildingArt.PlanDensity(w);
                rows=new ulong[(int)System.Math.Ceiling((art.Length-pivot)/step)];
                for(int y=0;y<rows.Length;y++)
                {
                    int r=art.Length-1-pivot-(int)((y+.5)*step);
                    if(r<0) continue;
                    for(int x=0;x<64;x++)
                    {
                        int col=(int)System.Math.Floor(w*.5+(x-31.5)*step);
                        if(col>=0 && col<w && art[r][col]!='.') rows[y]|=1UL<<x;
                    }
                }
            }

            internal bool Blocks(Outline other,int dx,int dy)
            {
                if(dx<=-32 || dx>=32) return false;
                int hits=0;
                for(int y=System.Math.Max(0,dy*2);y<rows.Length && y-dy*2<other.rows.Length;y++)
                {
                    ulong b=other.rows[y-dy*2];
                    ulong shared=rows[y] & (dx>=0 ? b<<(2*dx) : b>>(-2*dx));
                    while(shared!=0){
                        if(++hits>=8)return true;
                        shared&=shared-1;
                    }
                }
                return false;
            }
        }

        internal static bool Contains(int dx,int dy,bool large)
        {
            // Match the visual footprint without changing the native collision box.
            int diameter=large?60:50;
            return 4*(dx*dx+dy*dy)<=diameter*diameter;
        }

        internal static int Clearance(int dx,int dy,bool largeA,bool largeB)
        {
            int size=(largeA?1:0)+(largeB?1:0);
            return System.Math.Max(dx*100/(26+size*4),dy*100/(32+size*2));
        }
    }
}
