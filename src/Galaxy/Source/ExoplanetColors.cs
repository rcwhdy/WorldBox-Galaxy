using UnityEngine;

namespace Galaxy
{
    // Logical terrain and orbital albedo share the world seed. Generated off
    // the render thread. Visited worlds use their native map capture instead.
    internal static class ExoplanetColors
    {
        internal static Color32[] Make(PlanetData planet,long seed)
        {
            Ground[] tiles=PlanetRelief.Generate(seed,planet);
            var colors=new Color32[tiles.Length];
            bool forge=planet.id=="ember_forge",crown=planet.id=="aurora_crown";
            for(int i=0;i<tiles.Length;i++){
                int rgb;
                switch(tiles[i]){
                    case Ground.Forest:rgb=0x285B43;break;
                    case Ground.Meadow:rgb=0x82AB53;break;
                    case Ground.Sand:rgb=0xE7C789;break;
                    case Ground.Dust:rgb=0xE8DAB7;break;
                    case Ground.Dune:rgb=0xB9774B;break;
                    case Ground.Lava:rgb=0xFF641D;break;
                    case Ground.Cinder:rgb=0xB33616;break;
                    case Ground.Basalt:rgb=0x342A33;break;
                    case Ground.Rock:rgb=forge?0x694238:0x887D71;break;
                    case Ground.Rust:rgb=0xA25941;break;
                    case Ground.Hill:rgb=planet.id=="aurora_salt"?0x90604B:0x836D4A;break;
                    case Ground.Peak:rgb=forge?0x9C8275:0xB7B5A3;break;
                    case Ground.Shelf:rgb=0x17699B;break;
                    case Ground.Lagoon:rgb=0x31A29F;break;
                    case Ground.Sea:rgb=crown?0x292D72:0x163C6E;break;
                    case Ground.Cyan:rgb=0x3173BB;break;
                    case Ground.Crystal:rgb=crown?0x6D87D3:0x609DCD;break;
                    case Ground.Glacier:rgb=crown?0x639CD9:0x9EC6D8;break;
                    case Ground.Frost:rgb=crown?0x9CC6EC:0xDBE9EB;break;
                    default:rgb=0xF2F9FC;break;
                }
                colors[i]=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            }
            return colors;
        }
    }
}

