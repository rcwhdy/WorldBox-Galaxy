using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Builds a planet texture from the live tile colors. This deliberately does
    /// not depend on world_layer.texture, which is not refreshed for small maps.
    /// </summary>
    public static class PlanetSnapshot
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, PlanetHeightMap> HeightCache =
            new Dictionary<string, PlanetHeightMap>();

        public static Texture2D Get(PlanetData planet)
        {
            if (planet == null) return null;
            if (planet.terrainVersion == 0 && (planet.type == PlanetType.GasGiant || planet.type == PlanetType.IceGiant)) return null;
            if (planet.id == GalaxyRuntime.LoadedPlanetId) return Capture(planet, false);
            Texture2D cached;
            if (Cache.TryGetValue(planet.id, out cached) && cached != null) return cached;
            if (string.IsNullOrEmpty(GalaxyRuntime.HomePath)) return null;
            string path = Path.Combine(GalaxyRuntime.GetPlanetFolder(planet), "surface.png");
            Texture2D texture = null;
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 5000000) return null;
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (texture.LoadImage(File.ReadAllBytes(path)))
                {
                    PrepareGlobe(texture, texture.GetPixels32(), planet.id);
                    return Cache[planet.id] = texture;
                }
            }
            catch (Exception e) { GalaxyLog.Warn(e.Message); }
            if (texture != null) UnityEngine.Object.Destroy(texture);
            return null;
        }

        internal static Live BeginLive(PlanetData planet){return new Live(planet);}
        // Main-thread tile reads are bounded per frame. Colour and elevation use
        // the same tile visit. Only a complete, still-current map is published.
        internal sealed class Live
        {
            readonly PlanetData planet;
            readonly WorldTile[] tiles;
            readonly int w,h;
            readonly Color32[] pixels,air;
            readonly float[] heights;
            readonly byte[] water;
            int cursor;
            bool decorated;
            int pass;
            internal Color32[] Pixels { get {return pixels;} }
            internal Live(PlanetData p)
            {
                planet=p;tiles=MapBox.instance.tiles_list;
                w=MapBox.width;h=MapBox.height;
                pixels=new Color32[w*h];heights=new float[w*h];water=new byte[w*h];
                air=PlanetAtmosphere.Snapshot(p);
            }
            internal Texture2D Step()
            {
                if(planet!=GalaxyRuntime.LoadedPlanet || tiles!=MapBox.instance.tiles_list ||
                   w!=MapBox.width || h!=MapBox.height)throw new InvalidOperationException("Live map changed");
                int count=Math.Min(tiles.Length,pixels.Length);
                int end=Math.Min(count,cursor+Math.Max(8192,(count+9)/10));
                var cloud=air==null?null:PlanetAtmosphere.EnsureTile();
                for(;cursor<end;cursor++){
                    var t=tiles[cursor];if(t==null)continue;
                    int at=t.y*w+t.x;
                    Color32 color=air!=null && t.main_type==cloud?air[cursor]:t.getColor();
                    if(t.hasBuilding() && t.building!=null){
                        var building=t.building.getColorForMinimap(t);
                        if(building.a!=0)color=building;
                    }
                    pixels[at]=color;
                    heights[cursor]=Mathf.Clamp01(t.Height/255f);
                    if(t.main_type!=null && t.main_type.liquid)water[cursor]=255;
                }
                if(cursor<count)return null;
                if(!decorated){
                    GalaxyOverview.Snapshot(planet.id,pixels);
                    decorated=true;
                    return null;
                }
                // Interleave latitude rows so both ice caps share the frame budget.
                ShadeRows(pixels,planet.id,w,h,pass,4);
                if(++pass<4)return null;
                Texture2D texture;
                if(!Cache.TryGetValue(planet.id,out texture) || texture==null || texture.width!=w || texture.height!=h){
                    if(texture!=null)UnityEngine.Object.Destroy(texture);
                    Cache[planet.id]=texture=new Texture2D(w,h,TextureFormat.RGBA32,true);
                }
                UploadGlobe(texture,pixels);
                HeightCache[planet.id]=new PlanetHeightMap(w,h,heights,water);
                return texture;
            }
        }

        public static Texture2D Capture(PlanetData planet, bool persist = true)
        {
            if (planet == null) return null;
            if (planet.terrainVersion == 0 && (planet.type == PlanetType.GasGiant || planet.type == PlanetType.IceGiant)) return null;
            MapBox box = MapBox.instance;
            if (box == null || box.tiles_list == null || MapBox.width <= 0 || MapBox.height <= 0) return null;

            try
            {
                int width = MapBox.width;
                int height = MapBox.height;
                Color32[] atmosphere = PlanetAtmosphere.Snapshot(planet);
                Color32[] pixels = new Color32[width * height];
                for (int i = 0; i < box.tiles_list.Length && i < pixels.Length; i++)
                {
                    WorldTile tile = box.tiles_list[i];
                    if (tile == null)
                    {
                        pixels[i] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    Color32 color = atmosphere != null && tile.main_type == PlanetAtmosphere.EnsureTile() ? atmosphere[i] : tile.getColor();
                    if (tile.hasBuilding() && tile.building != null)
                    {
                        Color32 buildingColor = tile.building.getColorForMinimap(tile);
                        if (buildingColor.a != 0) color = buildingColor;
                    }
                    pixels[tile.y * width + tile.x] = color;
                }

                GalaxyOverview.Snapshot(planet.id,pixels);
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
                if (persist)
                {
                    KingdomSurvey.Capture(planet);
                    texture.SetPixels32(pixels);
                }

                Texture2D old;
                if (Cache.TryGetValue(planet.id, out old) && old != null)
                {
                    UnityEngine.Object.Destroy(old);
                }
                Cache[planet.id] = texture;
                if (persist) try
                {
                    string path = Path.Combine(GalaxyRuntime.GetPlanetFolder(planet), "surface.png");
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                }
                catch (Exception e) { GalaxyLog.Warn("Snapshot cache: " + e.Message); }
                PrepareGlobe(texture, pixels, planet.id);
                CaptureHeight(planet, persist);
                GalaxyLog.Info("snapshot captured: " + planet.id + " " + width + "x" + height);
                return texture;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("snapshot failed for " + planet.id + ": " + e.Message);
                return null;
            }
        }

        private static void PrepareGlobe(Texture2D texture, Color32[] pixels, string id)
        {
            // Only the GPU copy is softened. Keep map.wbox and the PNG atlas exact.
            ShadeRows(pixels,id,texture.width,texture.height,0,1);
            UploadGlobe(texture,pixels);
        }

        private static void ShadeRows(Color32[] pixels,string id,int w,int h,int start,int stride)
        {
            int seam = Math.Max(1, w / 80), cap = Math.Max(1, h / 64);
            for (int y = start; y < h; y+=stride)
            {
                int row = y*w;
                for (int dx = 0; dx < seam; dx++)
                {
                    int left = row+dx, right = row+w-1-dx;
                    Color32 a = pixels[left], b = pixels[right];
                    float blend = 0.5f * (1-Mathf.SmoothStep(0,1,dx/(float)seam));
                    pixels[left] = Color32.Lerp(a,b,blend);
                    pixels[right] = Color32.Lerp(b,a,blend);
                }
                int pole = Math.Min(y,h-1-y);
                if (id == "earth" && pole < h/6)
                    for (int x=0; x<w; x++)
                        pixels[row+x] = PolarIce.Shade(pixels[row+x], x, y, w, h);
                if (pole >= cap) continue;
                Color mean = Color.clear;
                for (int x=0; x<w; x++) mean += (Color)pixels[row+x];
                Color32 average = mean / w;
                float keep = Mathf.SmoothStep(0,1,pole/(float)cap);
                for (int x=0; x<w; x++) pixels[row+x] = Color32.Lerp(average,pixels[row+x],keep);
            }
        }

        private static void UploadGlobe(Texture2D texture,Color32[] pixels)
        {
            GlobeMesh.Wrap(texture);
            texture.filterMode = FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true);
        }

        public static void Clear()
        {
            foreach (Texture2D texture in Cache.Values)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
            }
            Cache.Clear();
            HeightCache.Clear();
        }

        // Elevation is sampled from the live map tiles when the planet is
        // active and cached beside surface.png so space-view relief survives
        // a planet switch.
        internal static PlanetHeightMap GetHeight(PlanetData planet)
        {
            if (planet == null) return null;

            PlanetHeightMap cached;
            if (HeightCache.TryGetValue(planet.id, out cached) && cached != null) return cached;
            if (planet.id == GalaxyRuntime.LoadedPlanetId) return CaptureHeight(planet,false);
            if (string.IsNullOrEmpty(GalaxyRuntime.HomePath)) return null;
            if (PlanetRelief.CloudWorld(planet)) return null;
            string path = Path.Combine(GalaxyRuntime.GetPlanetFolder(planet), "height.png");
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 5000000) return null;
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!texture.LoadImage(File.ReadAllBytes(path)))
                {
                    UnityEngine.Object.Destroy(texture);
                    return null;
                }
                int width = texture.width, height = texture.height;
                Color32[] pixels = texture.GetPixels32();
                float[] heights = new float[width * height];
                byte[] water = new byte[width * height];
                for (int i = 0; i < heights.Length && i < pixels.Length; i++)
                {
                    heights[i] = pixels[i].r / 255f;
                    water[i] = pixels[i].g;
                }
                UnityEngine.Object.Destroy(texture);
                return HeightCache[planet.id] =
                    new PlanetHeightMap(width, height, heights, water);
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("height cache for " + planet.id + ": " + e.Message);
                return null;
            }
        }

        private static PlanetHeightMap CaptureHeight(PlanetData planet, bool persist)
        {
            MapBox box = MapBox.instance;
            if (planet == null || box == null || box.tiles_list == null ||
                MapBox.width <= 0 || MapBox.height <= 0) return null;
            try
            {
                int width = MapBox.width, height = MapBox.height;
                float[] heights = new float[width * height];
                byte[] water = new byte[width * height];
                for (int i = 0; i < box.tiles_list.Length && i < heights.Length; i++)
                {
                    WorldTile tile = box.tiles_list[i];
                    if (tile == null) continue;
                    heights[i] = Mathf.Clamp01(tile.Height / 255f);
                    if (tile.main_type != null && tile.main_type.liquid) water[i] = 255;
                }
                PlanetHeightMap result = new PlanetHeightMap(width, height, heights, water);
                HeightCache[planet.id] = result;
                if (persist) SaveHeight(planet, result);
                return result;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("height capture for " + planet.id + ": " + e.Message);
                return null;
            }
        }

        private static void SaveHeight(PlanetData planet, PlanetHeightMap map)
        {
            try
            {
                Texture2D texture = new Texture2D(map.Width, map.Height, TextureFormat.RGB24, false);
                Color32[] pixels = new Color32[map.Width * map.Height];
                for (int i = 0; i < pixels.Length; i++)
                {
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(map.HeightData[i] * 255f), 0, 255);
                    pixels[i] = new Color32(r, map.Water[i], 0, 255);
                }
                texture.SetPixels32(pixels);
                texture.Apply(false);
                string path = Path.Combine(GalaxyRuntime.GetPlanetFolder(planet), "height.png");
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.Destroy(texture);
            }
            catch (Exception e) { GalaxyLog.Warn("height cache write: " + e.Message); }
        }
    }
}
