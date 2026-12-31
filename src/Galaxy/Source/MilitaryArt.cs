using System;
using UnityEngine;
namespace Galaxy
{
    // Draw directly at sprite resolution. The crew uses the army's facing.
    internal static class MilitaryArt
    {
        static readonly Sprite[,] Cache=new Sprite[7,4];
        internal static Sprite Get(int era,int kind)
        {
            if(Cache[era+1,kind]!=null) return Cache[era+1,kind];
            string[] rows=MilitaryPixels.Draw(era,kind);
            return Cache[era+1,kind]=SpaceIcons.Military(Arsenal.Id(era,kind),rows);
        }
    }
}
