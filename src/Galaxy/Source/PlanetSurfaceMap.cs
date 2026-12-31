using System;
using UnityEngine;

namespace Galaxy
{
    internal sealed class PlanetHeightMap
    {
        public readonly int Width;
        public readonly int Height;
        public readonly float[] HeightData;
        public readonly byte[] Water;

        public PlanetHeightMap(int width, int height, float[] heightData, byte[] water)
        {
            Width = width;
            Height = height;
            HeightData = heightData;
            Water = water;
        }
    }

    // Runtime-generated tangent-space normal map (RGB) with a water/specular
    // mask in alpha. Heights come from the live WorldTile.Height values for
    // active/persisted maps, or from the deterministic PlanetRelief material
    // classes for untouched procedural planets.
    internal static class PlanetNormalMap
    {
        // Bilinear upscale of the WorldBox tile atlas plus low/mid frequency
        // colour variation. WorldBox terrain is authored per 64-pixel zone;
        // this gives the space-view globe enough surface detail to hold up
        // under the normal-mapped lighting and the star glint.
        internal static Color32[] Detail(PlanetData planet, Color32[] pixels, int sw, int sh,
            int targetWidth, int targetHeight, long seed, System.Threading.CancellationToken token)
        {
            if (targetWidth <= sw) return pixels;
            bool cloudWorld = PlanetRelief.CloudWorld(planet);
            int salt = 17;
            unchecked
            {

                salt = (int)(seed ^ (seed >> 32));
                if (planet.id != null) foreach (char c in planet.id) salt = salt * 31 + c;
            }
            float amplitude = cloudWorld ? 0.055f : planet.id == "earth" ? 0.095f :
                planet.id == "mars" ? 0.09f : 0.075f;
            Color32[] output = new Color32[targetWidth * targetHeight];
            for (int y = 0; y < targetHeight; y++)
            {
                token.ThrowIfCancellationRequested();
                float v = (y + 0.5f) / targetHeight;
                float sy = v * sh - 0.5f;
                int y0 = Mathf.FloorToInt(sy), y1 = y0 + 1;
                float fy = sy - y0;
                y0 = Mathf.Clamp(y0, 0, sh - 1);
                y1 = Mathf.Clamp(y1, 0, sh - 1);
                float lat = (v - 0.5f) * Mathf.PI;
                float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x < targetWidth; x++)
                {
                    float u = (x + 0.5f) / targetWidth;
                    float sx = u * sw - 0.5f;
                    int x0 = Mathf.FloorToInt(sx), x1 = x0 + 1;
                    float fx = sx - x0;
                    x0 = (x0 % sw + sw) % sw;
                    x1 = (x1 % sw + sw) % sw;
                    Color32 a = pixels[y0 * sw + x0], b = pixels[y0 * sw + x1];
                    Color32 c = pixels[y1 * sw + x0], d = pixels[y1 * sw + x1];
                    float r = Mathf.Lerp(Mathf.Lerp(a.r, b.r, fx), Mathf.Lerp(c.r, d.r, fx), fy) / 255f;
                    float g = Mathf.Lerp(Mathf.Lerp(a.g, b.g, fx), Mathf.Lerp(c.g, d.g, fx), fy) / 255f;
                    float bl = Mathf.Lerp(Mathf.Lerp(a.b, b.b, fx), Mathf.Lerp(c.b, d.b, fx), fy) / 255f;

                    float lon = (u - 0.5f) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(cl * Mathf.Sin(lon), sl, -cl * Mathf.Cos(lon));
                    float n1 = PlanetClouds.Fbm3(dir * 4.1f, salt + 5, 4) - 0.5f;
                    float n2 = PlanetClouds.Fbm3(dir * 14f + new Vector3(3f, 1f, 7f),
                        salt + 29, 3) - 0.5f;
                    float n3 = PlanetClouds.Fbm3(dir * 36f + new Vector3(9f, 4f, 2f),
                        salt + 43, 2) - 0.5f;
                    float water = bl > r * 1.12f && bl > g * 1.04f ? 1f : 0f;
                    float detail = n1 * amplitude + n2 * amplitude * 0.4f +
                        n3 * amplitude * 0.28f;
                    detail *= 1f - water * 0.55f;
                    float factor = 1f + detail;
                    // Slightly lift and cool deep water so it reads as an ocean
                    // rather than flat blue paint under directional light.
                    if (water > 0.5f)
                    {
                        float deep = Mathf.Clamp01(n1 + 0.5f);
                        r *= 0.38f + deep * 0.14f;
                        g *= 0.56f + deep * 0.16f;
                        bl *= 0.82f + deep * 0.12f;
                    }
                    else
                    {
                        float lum = 0.30f * r + 0.59f * g + 0.11f * bl;
                        r = Mathf.Lerp(r, lum, 0.10f) * 0.95f;
                        g = Mathf.Lerp(g, lum, 0.10f) * 0.95f;
                        bl = Mathf.Lerp(bl, lum, 0.10f) * 0.95f;
                    }
                    output[y * targetWidth + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(r * factor) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(g * factor) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(bl * factor) * 255f), 0, 255),
                        255);
                }
            }
            return Soften(output, targetWidth, targetHeight, 0.5f);
        }

        private static Color32[] Soften(Color32[] input, int width, int height, float amount)
        {
            Color32[] output = new Color32[input.Length];
            for (int y = 0; y < height; y++)
            {
                int y0 = y > 0 ? y - 1 : 0, y1 = y < height - 1 ? y + 1 : height - 1;
                for (int x = 0; x < width; x++)
                {
                    int x0 = (x - 1 + width) % width, x1 = (x + 1) % width;
                    Color32 c = input[y * width + x];
                    float r = c.r, g = c.g, b = c.b;
                    r = r + (input[y * width + x0].r + input[y * width + x1].r +
                        input[y0 * width + x].r + input[y1 * width + x].r - 4f * r) * 0.25f * amount;
                    g = g + (input[y * width + x0].g + input[y * width + x1].g +
                        input[y0 * width + x].g + input[y1 * width + x].g - 4f * g) * 0.25f * amount;
                    b = b + (input[y * width + x0].b + input[y * width + x1].b +
                        input[y0 * width + x].b + input[y1 * width + x].b - 4f * b) * 0.25f * amount;
                    output[y * width + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255), 255);
                }
            }
            return output;
        }

        internal static Color32[] Normals(PlanetData planet, Color32[] pixels, int width, int height,
            PlanetHeightMap source, long seed, System.Threading.CancellationToken token)
        {
            bool earth = planet.id == "earth";
            bool cloudWorld = PlanetRelief.CloudWorld(planet);
            bool measured = source != null;
            if (!measured && !earth && !cloudWorld) source = FromRelief(planet, seed);
            token.ThrowIfCancellationRequested();
            float[] heights = new float[width * height];
            float[] water = new float[width * height];
            if (source != null)
            {
                Resample(source, width, height, heights, water);
                // WorldBox sand begins at height 98. Flatten the ocean BEFORE
                // filtering, so deep water cannot pull down the coastline.
                float sea = measured ? 98f/255f : .12f;
                for (int i=0;i<heights.Length;i++)
                    heights[i] = Mathf.Lerp(heights[i],sea,water[i]);
            }
            else if (earth)
            {
                // Old atlases may have no elevation data. Keep the water mask
                // but never emboss buildings, vegetation or colour noise.
                for (int i=0;i<water.Length;i++)
                    water[i] = pixels[i].b>pixels[i].r*1.12f && pixels[i].b>pixels[i].g*1.04f ? 1 : 0;
            }

            // Two spatial scales: remove isolated tile edges, then recover
            // longer ridges with a wider slope estimate. Gas bands stay smooth.
            if (source != null)
            {
                heights = Blur(heights,width,height);
                heights = Blur(heights,width,height,2);
                token.ThrowIfCancellationRequested();
                heights = Blur(heights,width,height,3);
            }
            water = Blur(water,width,height);
            Color32[] output = new Color32[width*height];
            float aspect = 2f*height/width;
            for (int y=0;y<height;y++)
            {
                token.ThrowIfCancellationRequested();
                int down = Mathf.Max(0,y-2)*width, up = Mathf.Min(height-1,y+2)*width;
                float pole = Mathf.SmoothStep(0,1,Mathf.Min(y,height-1-y)/(height*.075f));
                for (int x=0;x<width;x++)
                {
                    int index = y*width+x;
                    int left = y*width+(x+width-2)%width, right = y*width+(x+2)%width;
                    bool ice = earth && (y < height/6 || y >= height-height/6)
                        && pixels[index].r > 175 && pixels[index].b > 195;
                    float ocean = Mathf.SmoothStep(0,1,water[index]);
                    byte mask = ice ? (byte)0 : (byte)Mathf.RoundToInt(ocean*255f);
                    float gain = pole*(1-ocean)*(ice ? .15f : 1f);
                    float nx = (heights[left]-heights[right])*gain;
                    float ny = (heights[down+x]-heights[up+x])*gain*aspect;
                    // Soft knee limits the tilt of cliffs without a hard crease.
                    float scale = 1f/Mathf.Sqrt(1f+20f*(nx*nx+ny*ny));
                    Vector3 normal = new Vector3(nx*scale,ny*scale,1f).normalized;
                    output[index] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((normal.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((normal.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((normal.z * 0.5f + 0.5f) * 255f), 0, 255),
                        mask);
                }
            }

            return output;
        }

        private static PlanetHeightMap FromRelief(PlanetData planet, long seed)
        {
            try
            {
                if (planet.mapSizeZones < 2 || planet.mapSizeZones > 9 ||
                    planet.Height < 128 || planet.Height > 576) return null;
                Ground[] cells = PlanetRelief.Generate(seed, planet);
                int width = planet.Width, height = planet.Height;
                float[] heights = new float[width * height];
                byte[] water = new byte[width * height];
                for (int i = 0; i < heights.Length && i < cells.Length; i++)
                {
                    heights[i] = ReliefHeight(cells[i]);
                    if (IsWater(cells[i])) water[i] = 255;
                }
                return new PlanetHeightMap(width, height, heights, water);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool IsWater(Ground g)
        {
            return g == Ground.Sea || g == Ground.Shelf || g == Ground.Lagoon;
        }

        private static float ReliefHeight(Ground g)
        {
            switch (g)
            {
                case Ground.Meadow: return 0.32f;
                case Ground.Forest: return 0.43f;
                case Ground.Sea: return 0.02f;
                case Ground.Shelf: return 0.05f;
                case Ground.Lagoon: return 0.08f;
                case Ground.Lava: return 0.10f;
                case Ground.Sand: return 0.14f;
                case Ground.Frost: return 0.17f;
                case Ground.Glacier: return 0.22f;
                case Ground.Dust: return 0.23f;
                case Ground.Rust: return 0.26f;
                case Ground.Dune: return 0.30f;
                case Ground.Rock: return 0.32f;
                case Ground.Cyan: return 0.33f;
                case Ground.Basalt: return 0.34f;
                case Ground.Cinder: return 0.36f;
                case Ground.Snow: return 0.38f;
                case Ground.Crystal: return 0.38f;
                case Ground.Hill: return 0.50f;
                case Ground.Peak: return 0.68f;
                case Ground.Summit: return 0.86f;
                default: return 0.25f;
            }
        }

        private static void Resample(PlanetHeightMap source, int width, int height,
            float[] heights, float[] water)
        {
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height * source.Height - 0.5f;
                int y0 = Mathf.FloorToInt(v), y1 = y0 + 1;
                float fy = v - y0;
                y0 = Mathf.Clamp(y0, 0, source.Height - 1);
                y1 = Mathf.Clamp(y1, 0, source.Height - 1);
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width * source.Width - 0.5f;
                    int x0 = Mathf.FloorToInt(u), x1 = x0 + 1;
                    float fx = u - x0;
                    x0 = (x0 % source.Width + source.Width) % source.Width;
                    x1 = (x1 % source.Width + source.Width) % source.Width;
                    float h00 = source.HeightData[y0 * source.Width + x0];
                    float h10 = source.HeightData[y0 * source.Width + x1];
                    float h01 = source.HeightData[y1 * source.Width + x0];
                    float h11 = source.HeightData[y1 * source.Width + x1];
                    heights[y * width + x] = Mathf.Lerp(
                        Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fy);
                    float w00 = source.Water[y0 * source.Width + x0] / 255f;
                    float w10 = source.Water[y0 * source.Width + x1] / 255f;
                    float w01 = source.Water[y1 * source.Width + x0] / 255f;
                    float w11 = source.Water[y1 * source.Width + x1] / 255f;
                    water[y * width + x] = Mathf.Lerp(
                        Mathf.Lerp(w00, w10, fx), Mathf.Lerp(w01, w11, fx), fy);
                }
            }
        }

        private static float[] Blur(float[] input, int width, int height, int stride=1)
        {
            float[] output = new float[input.Length];
            for (int y = 0; y < height; y++)
            {
                int yDown = Mathf.Max(0,y-stride);
                int yUp = Mathf.Min(height-1,y+stride);
                for (int x = 0; x < width; x++)
                {
                    int xLeft = (x - stride + width) % width;
                    int xRight = (x + stride) % width;
                    output[y * width + x] = (
                        input[yDown * width + xLeft] + input[yDown * width + x] * 2f +
                        input[yDown * width + xRight] + input[y * width + xLeft] * 2f +
                        input[y * width + x] * 4f + input[y * width + xRight] * 2f +
                        input[yUp * width + xLeft] + input[yUp * width + x] * 2f +
                        input[yUp * width + xRight]) / 16f;
                }
            }
            return output;
        }
    }

    internal static class PlanetSurfaceStyle
    {
        internal struct Style
        {
            public float NormalStrength, WaterSpecular, LandSpecular, SpecPower,
                SunIntensity, Ambient, DetailScale, DetailStrength;
        }

        public static Style For(string id)
        {
            Style s;
            s = new Style
            {
                NormalStrength = 1.1f, WaterSpecular = 0.0f, LandSpecular = 0.02f,
                SpecPower = 40f, SunIntensity = 1.25f, Ambient = 0.15f,
                DetailScale = 120f, DetailStrength = 0.03f
            };
            switch (StarAtlas.Climate(id))
            {
                case "earth":
                    s.NormalStrength = 0.93f; s.WaterSpecular = 0.29f; s.LandSpecular = 0.03f;
                    s.SpecPower = 155f; s.SunIntensity = 1.35f; s.Ambient = 0.20f;
                    s.DetailScale = 190f; s.DetailStrength = 0.035f;
                    break;
                case "mars":
                    s.NormalStrength = 1.05f; s.LandSpecular = 0.02f;
                    s.SunIntensity = 1.3f; s.Ambient = 0.18f; s.DetailStrength = 0.045f;
                    break;
                case "moon":
                case "mercury":
                    s.NormalStrength = 1.08f; s.Ambient = 0.16f; s.SunIntensity = 1.3f;
                    s.DetailStrength = 0.04f;
                    break;
                case "venus":
                    s.NormalStrength = 0.3f; s.Ambient = 0.20f; s.SunIntensity = 1.15f;
                    s.DetailStrength = 0.03f;
                    break;
                case "jupiter":
                case "saturn":
                    s.NormalStrength = 0.3f; s.Ambient = 0.20f; s.SunIntensity = 1.2f;
                    s.DetailStrength = 0.03f;
                    break;
                case "uranus":
                case "neptune":
                    s.NormalStrength = 0.28f; s.Ambient = 0.20f; s.SunIntensity = 1.2f;
                    s.DetailStrength = 0.03f;
                    break;
            }
            return s;
        }
    }
}
