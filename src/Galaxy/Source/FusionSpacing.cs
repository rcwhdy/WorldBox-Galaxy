namespace Galaxy
{
    internal static class FusionSpacing
    {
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
