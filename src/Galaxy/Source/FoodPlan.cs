using System;

namespace Galaxy
{
    internal static class FoodPlan
    {
        public static int Cycles(double previous,double now)
        {
            if(previous<0 || previous>now) return 2;
            return (int)Math.Min(4,Math.Floor((now-previous)/5));
        }
        public static int Batch(int residents,int inStock,int cycles)
        {
            int reserve=Math.Max(12,residents*2);
            return Math.Min(Math.Max(0,reserve-inStock),cycles*Math.Max(3,(residents+3)/4));
        }
    }
}
