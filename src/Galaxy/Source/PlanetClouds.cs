using System;
using UnityEngine;

namespace Galaxy
{
    internal struct PlanetCloudStyle
    {
        public bool Enabled;
        public float BaseKm, TopKm, Density, NoiseScale;
        public float Ambient, SunGain, PhaseG;
        public float CoverageThreshold, CoverageSoftness;
        public Color Tint;
        public Color AmbientTint;
    }

    // Generates the weather map and tileable 3D shape noise used by
    // Galaxy/Clouds at runtime. The 2D map stores broad cloud coverage; the
    // 3D texture is sampled along the view ray by Galaxy/Clouds.
    internal static class PlanetClouds
    {
        internal static PlanetCloudStyle StyleFor(string id)
        {
            id=StarAtlas.Climate(id);
            PlanetCloudStyle s = new PlanetCloudStyle();
            s.Enabled = false;
            s.Tint = new Color(0.96f, 0.98f, 1f);
            s.AmbientTint = new Color(0.45f, 0.60f, 0.85f);
            if (id == "earth")
            {
                s.Enabled = true;
                s.BaseKm = 1.5f;
                s.TopKm = 16f;
                s.Density = .49f;
                s.NoiseScale = 1f / 380f;
                s.Ambient = 0.26f;
                s.SunGain = 1.17f;
                s.PhaseG = 0.45f;
                s.CoverageThreshold = .41f;
                s.CoverageSoftness = 0.28f;
            }
            else if (id == "venus")
            {
                s.Enabled = true;
                s.BaseKm = 40f;
                s.TopKm = 72f;
                s.Density = 3.5f;
                s.NoiseScale = 1f / 900f;
                s.Ambient = 0.30f;
                s.SunGain = 0.70f;
                s.PhaseG = 0.35f;
                s.CoverageThreshold = 0.20f;
                s.CoverageSoftness = 0.30f;
                s.Tint = new Color(0.95f, 0.82f, 0.55f);
                s.AmbientTint = new Color(0.60f, 0.50f, 0.35f);
            }
            return s;
        }

        // Rodrigues rotation with a falling angular velocity: continuous
        // cyclonic fronts even where they cross the atlas seam.
        private static Vector3 Curl(Vector3 d, Vector3 axis, float spin, float falloff)
        {
            float cosine = Vector3.Dot(axis,d);
            if (cosine <= 1-falloff) return d;
            float w = 1-(1-cosine)/falloff;
            float angle = spin*w*w*w;
            float c = Mathf.Cos(angle);
            return d*c + Vector3.Cross(axis,d)*Mathf.Sin(angle) + axis*(cosine*(1-c));
        }

        internal static Color32[] CreateCoverage(string id, long seed, int width, int height,
            PlanetCloudStyle style, System.Threading.CancellationToken token)
        {
            int salt = unchecked((int)(seed ^ (seed >> 32)));
            foreach (char c in id) salt = unchecked(salt * 31 + c);
            bool earth = StarAtlas.Climate(id) == "earth";
            var fronts = new Vector3[6];
            for (int j=0;j<fronts.Length;j++)
            {
                float longitude = (salt & 1023)*.006136f + j*2.39996f;
                float latitude = (j%2==0 ? 1 : -1)*(.32f+.21f*(j%3));
                fronts[j] = new Vector3(Mathf.Cos(latitude)*Mathf.Sin(longitude),
                    Mathf.Sin(latitude),Mathf.Cos(latitude)*Mathf.Cos(longitude));
            }
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                token.ThrowIfCancellationRequested();
                float v = (y + 0.5f) / height;
                float lat = (v - 0.5f) * Mathf.PI;
                float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float lon = (u - 0.5f) * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(cl * Mathf.Sin(lon), sl,
                        -cl * Mathf.Cos(lon));
                    Vector3 original = dir;
                    if (earth)
                    {
                        float warp = Fbm(dir*15,salt+99,3)-.5f;
                        dir += new Vector3(warp*.053f,warp*.038f,-warp*.04f);
                        dir.Normalize();
                        for (int j=0;j<fronts.Length;j++)
                            dir = Curl(dir, fronts[j], (j%2==0 ? 1 : -1)*(2.3f+.55f*(j%4)),
                                .028f+.013f*(j%3));
                        float shear = .16f*Mathf.Sin(dir.y*9f);
                        float c = Mathf.Cos(shear), s = Mathf.Sin(shear);
                        dir = new Vector3(c*dir.x-s*dir.z,dir.y,s*dir.x+c*dir.z);
                    }
                    Vector3 p = dir * (earth ? 4.25f : 2.2f);
                    float wx = Fbm(p * 1.25f + new Vector3(13.1f, 7.7f, 3.3f), salt + 11, 3) - 0.5f;
                    float wy = Fbm(p * 1.25f + new Vector3(2.9f, 19.4f, 8.1f), salt + 23, 3) - 0.5f;
                    float wz = Fbm(p * 1.25f + new Vector3(5.2f, 1.8f, 17.6f), salt + 37, 3) - 0.5f;
                    Vector3 q = p + new Vector3(wx, wy, wz) * 0.85f;
                    float n = Fbm(q, salt, 5) * 0.7f + Fbm(q * 2.8f, salt + 53, 3) * 0.3f;
                    // Slightly thinner clouds over the poles.
                    float polar = Mathf.Clamp01((Mathf.Abs(lat) / (Mathf.PI * 0.5f) - 0.62f) / 0.38f);
                    n -= polar * 0.08f;
                    float cirrus = 0;
                    if (earth)
                    {
                        float belt = Mathf.Exp(-lat*lat*26);
                        float breaks = Fbm(original*13,salt+105,4)-.5f;
                        n += .032f*belt-.024f*Mathf.Cos(lat*9f-3.4f)+.23f*breaks;
                        float wisps = Fbm(new Vector3(q.x*2,q.y*8,q.z*2),salt+83,3);
                        cirrus = Mathf.SmoothStep(0,1,(wisps-.51f)*4.2f);
                    }
                    float coverage = Mathf.SmoothStep(0f, 1f,
                        (n - style.CoverageThreshold) / Mathf.Max(0.001f, style.CoverageSoftness));
                    float fine = Fbm(q * 6.5f, salt + 71, 2);
                    pixels[y * width + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(coverage * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(fine * 255f), 0, 255),
                        (byte)(cirrus*255f), 255);
                }
            }
            return pixels;
        }

        internal static Color32[] CreateNoise(int size, long seed, System.Threading.CancellationToken token)
        {
            int salt = unchecked((int)(seed ^ (seed >> 32))) ^ 0x5bd1e995;
            Color32[] pixels = new Color32[size * size * size];
            for (int z = 0; z < size; z++)
            {
                token.ThrowIfCancellationRequested();
                float fz = (z + 0.5f) / size;
                for (int y = 0; y < size; y++)
                {
                    float fy = (y + 0.5f) / size;
                    for (int x = 0; x < size; x++)
                    {
                        float fx = (x + 0.5f) / size;
                        float n1 = TileableFbm(fx, fy, fz, 4, salt + 3, 3);
                        float n2 = TileableFbm(fx, fy, fz, 8, salt + 19, 2);
                        pixels[x + size * (y + size * z)] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(n1 * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(n2 * 255f), 0, 255),
                            0, 255);
                    }
                }
            }
            return pixels;
        }

        private static float Fbm(Vector3 p, int seed, int octaves)
        {
            float sum = 0f, amplitude = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(p.x, p.y, p.z, seed + i * 101) * amplitude;
                norm += amplitude;
                amplitude *= 0.5f;
                p *= 2.03f;
                p += new Vector3(1.7f, 9.2f, 3.4f);
            }
            return sum / Mathf.Max(norm, 0.0001f);
        }

        internal static float Fbm3(Vector3 p, int seed, int octaves)
        {
            return Fbm(p, seed, octaves);
        }

        private static float TileableFbm(float x, float y, float z, int period, int seed, int octaves)
        {
            float sum = 0f, amplitude = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                int p = period << i;
                sum += PeriodicValueNoise(x * p, y * p, z * p, p, seed + i * 113) * amplitude;
                norm += amplitude;
                amplitude *= 0.5f;
            }
            return sum / Mathf.Max(norm, 0.0001f);
        }

        private static float ValueNoise(float x, float y, float z, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float a = Hash(ix, iy, iz, seed), b = Hash(ix + 1, iy, iz, seed);
            float c = Hash(ix, iy + 1, iz, seed), d = Hash(ix + 1, iy + 1, iz, seed);
            float e = Hash(ix, iy, iz + 1, seed), f = Hash(ix + 1, iy, iz + 1, seed);
            float g = Hash(ix, iy + 1, iz + 1, seed), h = Hash(ix + 1, iy + 1, iz + 1, seed);
            return Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy),
                Mathf.Lerp(Mathf.Lerp(e, f, fx), Mathf.Lerp(g, h, fx), fy), fz);
        }

        private static float PeriodicValueNoise(float x, float y, float z, int period, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            int x0 = Mod(ix, period), x1 = Mod(ix + 1, period);
            int y0 = Mod(iy, period), y1 = Mod(iy + 1, period);
            int z0 = Mod(iz, period), z1 = Mod(iz + 1, period);
            float a = Hash(x0, y0, z0, seed), b = Hash(x1, y0, z0, seed);
            float c = Hash(x0, y1, z0, seed), d = Hash(x1, y1, z0, seed);
            float e = Hash(x0, y0, z1, seed), f = Hash(x1, y0, z1, seed);
            float g = Hash(x0, y1, z1, seed), h = Hash(x1, y1, z1, seed);
            return Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy),
                Mathf.Lerp(Mathf.Lerp(e, f, fx), Mathf.Lerp(g, h, fx), fy), fz);
        }

        private static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1442695041);
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0x00ffffffu) / 16777215f;
            }
        }

        private static int Mod(int value, int period)
        {
            int result = value % period;
            return result < 0 ? result + period : result;
        }
    }
}
