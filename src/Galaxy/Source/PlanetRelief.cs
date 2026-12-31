using System;

namespace Galaxy
{
    // Logical materials map to vanilla main/top tile pairs in PlanetTerrain.
    internal enum Ground : byte
    {
        Rock, Basalt, Hill, Peak, Summit, Dust, Dune, Sand, Rust, Cinder, Lava,
        Frost, Glacier, Snow, Sea, Shelf, Lagoon, Crystal, Cyan, Meadow, Forest
    }

    internal sealed class PlanetRelief
    {
        private readonly int width, height;
        private readonly uint salt;
        private readonly Random random;
        private readonly Ground[] cells;

        internal static bool CloudWorld(PlanetData planet)
        {
            return planet != null && (planet.id == "jupiter" || planet.id == "saturn" ||
                planet.id == "uranus" || planet.id == "neptune" || planet.id=="aurora_crown");
        }

        public static string Description(PlanetData p, bool english)
        {
            if (p.id == "earth") return english ? "Original world" : "保留原世界地貌";
            if (!CloudWorld(p) && p.visited && p.terrainVersion == 0) return english ? "Existing map preserved" : "沿用已有地图";
            switch (p.id)
            {
                case "moon": return english ? "Lunar maria, highlands and impact rings" : "玄武岩月海、高地与环形山";
                case "mercury": return english ? "Impact basins and rocky scarps" : "陨石坑群、环形山与断崖";
                case "venus": return english ? "Volcanic plains and lava fissures" : "熔岩平原、盾状火山与裂谷";
                case "mars": return english ? "Polar caps, Olympus Mons and canyons" : "南北冰盖、奥林帕斯山与水手峡谷";
                case "jupiter": return english ? "Freezing clouds · Great Red Spot" : "极寒云海 · 大红斑";
                case "saturn": return english ? "Freezing clouds · Polar hexagon" : "极寒云海 · 北极六边形";
                case "uranus": return english ? "Freezing clouds · Cyan bands" : "极寒云海 · 青蓝色斜云带";
                case "neptune": return english ? "Freezing clouds · Dark storm" : "极寒云海 · 深蓝风暴";
                case "aurora_salt": return english?"Salt pans and cliffs":"盐海盆地与陡崖";
                case "aurora_tide": return english?"Tropical archipelagos":"热带岛链与蓝色泻湖";
                case "aurora_crown": return english?"Ice giant with a double vortex":"双涡旋冰巨星";
                case "ember_forge": return english?"Volcanic ridges":"熔岩脊和黑色火山平原";
                case "ember_dusk": return english?"Twilight grasslands":"暮光草原与镜湖";
                case "ember_veil": return english?"Glaciers and crystal fjords":"冰川与晶体峡湾";
                default: return "";
            }
        }

        private PlanetRelief(long seed, PlanetData p)
        {
            width = p.Width;
            height = p.Height;
            cells = new Ground[width * height];
            unchecked
            {
                salt = (uint)(seed ^ (seed >> 32));
                foreach (char c in p.id) salt = (salt ^ c) * 16777619u;
                random = new Random((int)salt);
            }
        }

        public static Ground[] Generate(long seed, PlanetData p)
        {
            if (p.id == "earth" || p.mapSizeZones < 2 || p.mapSizeZones > 9 || p.Height < 128 || p.Height > 576)
                throw new ArgumentException("Invalid planet for terrain generation");
            return new PlanetRelief(seed, p).Build(p.id);
        }

        // Smooth value noise, independent of Unity's global random state.
        private double Value(int x, int y)
        {
            unchecked
            {
                uint a = salt ^ ((uint)x * 0x8da6b343u) ^ ((uint)y * 0xd8163841u);
                a = (a ^ (a >> 16)) * 0x7feb352du;
                a = (a ^ (a >> 15)) * 0x846ca68bu;
                return (a ^ (a >> 16)) / 2147483648.0 - 1;
            }
        }

        private double Noise(double x, double y)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            double u = x-i, v = y-j;
            u *= u*(3-2*u);
            v *= v*(3-2*v);
            return (1-v)*((1-u)*Value(i,j)+u*Value(i+1,j)) + v*((1-u)*Value(i,j+1)+u*Value(i+1,j+1));
        }

        private double BandNoise(double x, double y, int frequency)
        {
            if (width == height) return Noise(x*frequency,y*frequency);
            double span = frequency * (double)width / height;
            double n = Noise(x*span,y*frequency);
            if (x < 0.87) return n;
            double t = (x-0.87)/0.13;
            return n + (Noise((x-1)*span,y*frequency)-n)*t*t*(3-2*t);
        }

        private Ground[] Build(string id)
        {
            Func<double,double,double,double,Ground> sample;
            switch (id)
            {
                case "aurora_salt": sample=Salt;break;
                case "aurora_tide": sample=Tide;break;
                case "aurora_crown": sample=Crown;break;
                case "ember_forge": sample=Forge;break;
                case "ember_dusk": sample=Dusk;break;
                case "ember_veil": sample=Veil;break;
                case "moon": sample = Lunar; break;
                case "mercury": sample = Mercury; break;
                case "venus": sample = Venus; break;
                case "mars": sample = Mars; break;
                case "jupiter": sample = Jupiter; break;
                case "saturn": sample = Saturn; break;
                case "uranus": sample = Uranus; break;
                case "neptune": sample = Neptune; break;
                default: throw new ArgumentException("Unknown terrain " + id);
            }
            for (int row=0; row<height; row++)
            for (int col=0; col<width; col++)
            {
                double x=(col+0.5)/width, y=(row+0.5)/height;
                double n=BandNoise(x,y,6)+0.45*BandNoise(x,y,15)+0.2*BandNoise(x,y,32);
                double fine=BandNoise(x,y,55)+0.4*BandNoise(x,y,121);
                cells[row*width+col]=sample(x,y,n,fine);
            }
            if (id == "moon")
            {
                for (int i = 0; i < 95; i++)
                    Crater(random.NextDouble(), random.NextDouble(), 0.012 + 0.055 * Math.Pow(random.NextDouble(), 3));
                Crater(0.63, 0.35, 0.12);
                Crater(0.22, 0.75, 0.085);
            }
            if (id=="mercury")
            {
                for (int i=0; i<58; i++)
                    Crater(random.NextDouble(),random.NextDouble(),0.023+0.064*Math.Pow(random.NextDouble(),3));
                Crater(0.33,0.64,0.17);
                Crater(0.76,0.24,0.106);
            }
            return cells;
        }

        private static double Radius(double x,double y) { return Math.Sqrt(x*x+y*y); }

        private Ground Lunar(double x, double y, double n, double f)
        {
            double basin = Math.Min(Radius((x - .32) * 1.6, y - .51),
                                    Radius((x - .56) * 2.4, y - .69));
            if (basin + .055 * n < .21 || n < -.64) return Ground.Basalt;
            return n + .27 * f > .42 ? Ground.Hill : Ground.Rock;
        }

        private Ground Mercury(double x,double y,double n,double f)
        {
            double scarp=Math.Abs(x-0.65-0.15*Math.Sin(5*y)-0.04*n);
            if (scarp<0.012 && y>0.23 && y<0.92) return Ground.Peak;
            return n+0.21*f>0.76 ? Ground.Hill : n>0.02 ? Ground.Rock : Ground.Basalt;
        }

        private void Crater(double x,double y,double radius)
        {
            int r=(int)Math.Ceiling(height*radius*1.2);
            int cx=(int)(x*width), cy=(int)(y*height);
            for(int j=Math.Max(0,cy-r);j<=Math.Min(height-1,cy+r);j++)
            for(int i=cx-r;i<=cx+r;i++)
            {
                double d=Radius(i-cx,j-cy)/(height*radius)+Noise(i*0.24,j*0.24)*0.11;
                double erosion=Noise(i*0.17,j*0.17);
                if(d>0.65 && erosion>0.62) continue;
                if(d>1.1) continue;
                cells[j*width+(i+width)%width]=d>0.95 ? Ground.Hill : d>0.74 ? Ground.Peak :
                    d>0.58 ? Ground.Rock : d<0.14 && radius>0.06 ? Ground.Summit : Ground.Basalt;
            }
        }

        private Ground Salt(double x,double y,double n,double f)
        {
            double a=n+.22*Math.Cos(14*x+6*y);
            return a<-.84?Ground.Lagoon:a<-.4?Ground.Sand:a<.21?Ground.Dust:a<.66?Ground.Dune:a<.95?Ground.Hill:Ground.Peak;
        }
        private Ground Tide(double x,double y,double n,double f)
        {
            double a=n+.22*Math.Sin(18*y+6*x)+.15*f;
            return a<-.46?Ground.Sea:a<-.1?Ground.Shelf:a<.1?Ground.Lagoon:a<.18?Ground.Sand:
                a<.73?Ground.Meadow:a<.96?Ground.Forest:Ground.Hill;
        }
        private Ground Crown(double x,double y,double n,double f)
        {
            double a=Math.Sin(43*y+n*.65)+.45*f;
            if(Radius((x-.36)*2,y-.46)<.08 || Radius((x-.65)*2,y-.67)<.1)return Ground.Sea;
            return a<-.55?Ground.Cyan:a<.2?Ground.Glacier:a<.8?Ground.Frost:Ground.Crystal;
        }
        private Ground Forge(double x,double y,double n,double f)
        {
            double r=Math.Abs(Math.Sin(19*x+13*y+2*n)+.1*f);
            return r<.087?Ground.Lava:r<.19?Ground.Cinder:n<-.5?Ground.Rust:n<.35?Ground.Basalt:n<.8?Ground.Rock:Ground.Peak;
        }
        private Ground Dusk(double x,double y,double n,double f)
        {
            double a=n+.13*f-.6*Math.Abs(.5-y);
            return a<-.93?Ground.Sea:a<-.58?Ground.Shelf:a<-.50?Ground.Sand:a<.05?Ground.Meadow:
                a<.61?Ground.Forest:a<.98?Ground.Hill:Ground.Peak;
        }
        private Ground Veil(double x,double y,double n,double f)
        {
            double a=n+.32*Math.Sin(35*x+8*y)+.15*f;
            return a<-.67?Ground.Sea:a<-.49?Ground.Lagoon:a<-.17?Ground.Crystal:a<.4?Ground.Glacier:
                a<.75?Ground.Frost:a<1?Ground.Snow:Ground.Summit;
        }

        private Ground Venus(double x,double y,double n,double f)
        {
            double scale=(double)width/height;
            double d=Math.Min(Radius(scale*(x-0.32),y-0.68)/0.18,
                Math.Min(Radius(scale*(x-0.73),y-0.36)/0.145,Radius(scale*(x-0.47),y-0.29)/0.086));
            d+=0.17*n+0.08*f;
            double flow=Math.Abs(y-0.68+0.36*(x-0.32)+0.017*n+0.006*f);
            if(x>0.32 && x<0.63 && flow<0.009*(0.65-x)/0.33) return Ground.Lava;
            if(x>0.32 && x<0.63 && flow<0.016) return Ground.Cinder;
            double rift=Math.Abs(y-0.47-0.17*Math.Sin(5*x+0.28)-0.064*n-0.009*f);
            if(d<0.22 || rift<0.005 && n>0.05) return Ground.Lava;
            if(d<0.37) return Ground.Summit;
            if(d<0.55) return Ground.Peak;
            if(d<0.82) return Ground.Hill;
            if(rift<0.032 || d<1 || n+0.14*f>0.59) return Ground.Cinder;
            if(n< -0.52) return Ground.Dune;
            return n+0.15*f>0 ? Ground.Rust : Ground.Dust;
        }

        private Ground Mars(double x,double y,double n,double f)
        {
            double latitude=Math.Abs(2*y-1)+0.052*n+0.013*f;
            if(latitude>0.91) return Ground.Snow;
            if(latitude>0.83) return Ground.Frost;
            double olympus=Radius((x-0.225)*width/height/0.165,(y-0.625)/0.15)+0.09*n+0.03*f;
            double slope=Math.Atan2(y-0.625,x-0.225);
            olympus+=0.045*Math.Sin(9*slope+2*n)+0.056*f;
            if(olympus<0.16) return Ground.Basalt;
            if(olympus<0.31) return Ground.Summit;
            if(olympus<0.49) return Ground.Peak;
            if(olympus<0.72) return Ground.Hill;
            if(olympus<1) return Ground.Rust;
            double valley=y-0.45-0.035*Math.Sin(x*12)-0.025*n;
            double canyonWidth=0.05*Math.Sin((x-0.25)*Math.PI/0.66);
            // Smaller troughs break away from the main canyon.
            if(x>0.38 && x<0.73)
            {
                double arm=(x-0.38)/0.35;
                double offset=Math.Min(Math.Abs(valley-0.12*arm-0.012*n),
                    Math.Abs(valley+0.105*arm+0.016*Math.Sin(21*x+n)));
                if(offset<0.017*(1-0.75*arm)) return Ground.Sand;
                if(offset<0.028*(1-0.68*arm)) return Ground.Basalt;
            }
            canyonWidth+=0.013*Noise(31*x,5*y);
            if(x>0.25 && x<0.91 && Math.Abs(valley)<canyonWidth+0.009*f)
            {
                if(Math.Abs(valley)<canyonWidth*0.31) return Ground.Sand;
                return Math.Abs(valley)<canyonWidth*0.61 ? Ground.Basalt : Ground.Hill;
            }
            double basin=Radius((x-0.69)/0.15,(y-0.24)/0.1)+0.21*n+0.08*f;
            if(basin<0.78) return Ground.Dust;
            if(basin<1) return Ground.Hill;
            double elevation=n+0.24*f+0.95*(0.5-y)+0.10;
            return elevation>1.06 ? Ground.Peak : elevation>0.72 ? Ground.Hill :
                elevation>0.26 ? Ground.Rust : elevation> -0.22 ? Ground.Dune : Ground.Dust;
        }

        // Twist the sampling coordinates in bounded eddies, leaving the
        // surrounding belts tangent to the rim rather than cutting them off.
        private static void Eddy(ref double x,ref double y,double cx,double cy,double rx,double ry,double spin)
        {
            double u=(x-cx)/rx, v=(y-cy)/ry;
            double falloff=1-u*u-v*v;
            if(falloff<=0) return;
            double a=spin*falloff*falloff;
            double cos=Math.Cos(a),sin=Math.Sin(a);
            x=cx+rx*(u*cos-v*sin);
            y=cy+ry*(u*sin+v*cos);
        }

        private Ground Jupiter(double x,double y,double n,double f)
        {
            Eddy(ref x,ref y,0.23,0.68,0.18,0.084,5.6);
            Eddy(ref x,ref y,0.78,0.79,0.125,0.066,-4.7);
            Eddy(ref x,ref y,0.28,0.25,0.11,0.069,5.2);
            double dx=(x-0.65)/0.19,dy=(y-0.36)/0.102;
            double d=Radius(dx,dy)+0.045*n+0.018*f;
            double spiral=Math.Sin(17*d+2*Math.Atan2(dy,dx)+n);
            if(d<0.96) return d<0.32 || spiral>0.18 ? Ground.Cinder : Ground.Rust;
            if(d<1.14) return Ground.Sand;
            double bend=0.126*dy*Math.Exp(-0.68*d*d);
            double v=y-bend+0.013*n+0.004*f+0.008*Math.Sin(21*x+16*y);
            double belt=Math.Sin(39*v)+0.32*Math.Sin(107*v)+0.15*f;
            return belt>1.12 ? Ground.Rust : belt>0.46 ? Ground.Dune :
                belt> -0.29 ? Ground.Dust : belt> -1.04 ? Ground.Sand : Ground.Rock;
        }

        private Ground Saturn(double x,double y,double n,double f)
        {
            double dx=Math.Abs(x-0.5)*width/height,dy=Math.Abs(y-0.81);
            double hex=Math.Max(dy,dx*0.8660254+dy*0.5)+0.005*n+0.002*f;
            if(hex<0.039) return Ground.Basalt;
            if(hex<0.086) return Ground.Dust;
            if(hex<0.113) return Ground.Dune;
            if(hex<0.128) return Ground.Sand;
            Eddy(ref x,ref y,0.36,0.49,0.26,0.064,5.5);
            Eddy(ref x,ref y,0.71,0.28,0.16,0.055,-4.8);
            double bend=0.029*(y>0.81 ? 1 : -1)*Math.Exp(-13*Math.Abs(hex-0.125));
            double v=y-bend+0.007*n+0.002*f+0.004*Math.Sin(12*x+31*y);
            double stripe=Math.Sin(73*v)+0.47*Math.Sin(181*v)+0.32*Math.Cos(19*v);
            return stripe>1.36 ? Ground.Rock : stripe>0.64 ? Ground.Dune :
                stripe> -0.44 ? Ground.Dust : Ground.Sand;
        }

        private Ground Uranus(double x,double y,double n,double f)
        {
            Eddy(ref x,ref y,0.29,0.39,0.078,0.179,3.9);
            Eddy(ref x,ref y,0.72,0.77,0.082,0.147,-3.8);
            double v=x+0.21*y+0.044*n+0.009*f;
            double band=Math.Sin(v*25)+0.36*Math.Sin(v*57)+0.21*n;
            if(v<0.195+0.016*f) return band<0 ? Ground.Snow : Ground.Glacier;
            return band>1.12 ? Ground.Shelf : band>0.4 ? Ground.Lagoon :
                band> -0.28 ? Ground.Crystal : band> -0.86 ? Ground.Cyan : Ground.Frost;
        }

        private Ground Neptune(double x,double y,double n,double f)
        {
            Eddy(ref x,ref y,0.72,0.75,0.21,0.12,6.4);
            Eddy(ref x,ref y,0.69,0.21,0.11,0.074,-5.0);
            double dx=(x-0.40)/0.235,dy=(y-0.42)/0.13;
            double d=Radius(dx,dy)+0.052*n+0.015*f;
            if(d<0.84) return Ground.Sea;
            double angle=Math.Atan2(dy,dx);
            double arc=Math.Sin(16*d+2*angle+n);
            if(d<1.34) return arc+0.5*n+0.3*f>0.67 ? Ground.Snow :
                arc+n>0 ? Ground.Frost : Ground.Shelf;
            double v=y+0.045*n+0.009*f-0.076*dy*Math.Exp(-0.5*d*d);
            double wind=Math.Sin(37*v)+0.45*Math.Sin(73*v)+0.33*n+0.16*f;
            return wind>1.26 ? Ground.Glacier : wind>0.84 ? Ground.Frost :
                wind>0.45 ? Ground.Lagoon : wind> -0.73 ? Ground.Shelf : Ground.Sea;
        }
    }
}
