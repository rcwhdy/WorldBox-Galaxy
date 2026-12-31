using System;
using HarmonyLib;

namespace Galaxy
{
    // The original loader still constructs the world, neighbours, zones and
    // databases. Replace only the procedural pass before cleanUpWorld/redraw.
    [HarmonyPatch(typeof(MapGenerator), "prepare")]
    internal static class PlanetTerrain
    {
        private struct TilePair
        {
            public readonly TileType main;
            public readonly TopTileType top;
            public TilePair(TileType basis, TopTileType biome = null)
            {
                if (basis == null) throw new InvalidOperationException("Missing base tile");
                main = basis;
                top = biome;
            }
        }

        private static TilePair[] Palette()
        {
            var a = new TilePair[Enum.GetValues(typeof(Ground)).Length];
            a[(int)Ground.Rock] = new TilePair(TileLibrary.soil_low, TopTileLibrary.rocklands_low);
            a[(int)Ground.Basalt] = new TilePair(TileLibrary.soil_high, TopTileLibrary.rocklands_high);
            a[(int)Ground.Hill] = new TilePair(TileLibrary.hills);
            a[(int)Ground.Peak] = new TilePair(TileLibrary.mountains);
            a[(int)Ground.Summit] = new TilePair(TileLibrary.summit);
            a[(int)Ground.Dust] = new TilePair(TileLibrary.soil_low, TopTileLibrary.desert_low);
            a[(int)Ground.Dune] = new TilePair(TileLibrary.soil_high, TopTileLibrary.desert_high);
            a[(int)Ground.Sand] = new TilePair(TileLibrary.sand);
            a[(int)Ground.Rust] = new TilePair(TileLibrary.soil_low, TopTileLibrary.infernal_low);
            a[(int)Ground.Cinder] = new TilePair(TileLibrary.soil_high, TopTileLibrary.infernal_high);
            a[(int)Ground.Lava] = new TilePair(TileLibrary.lava1);
            a[(int)Ground.Frost] = new TilePair(TileLibrary.soil_high, TopTileLibrary.permafrost_high);
            a[(int)Ground.Glacier] = new TilePair(TileLibrary.soil_low, TopTileLibrary.permafrost_low);
            a[(int)Ground.Snow] = new TilePair(TileLibrary.hills, TopTileLibrary.snow_hills);
            a[(int)Ground.Sea] = new TilePair(TileLibrary.deep_ocean);
            a[(int)Ground.Shelf] = new TilePair(TileLibrary.close_ocean);
            a[(int)Ground.Lagoon] = new TilePair(TileLibrary.shallow_waters);
            a[(int)Ground.Crystal] = new TilePair(TileLibrary.soil_low, TopTileLibrary.crystal_low);
            a[(int)Ground.Cyan] = new TilePair(TileLibrary.soil_high, TopTileLibrary.crystal_high);
            a[(int)Ground.Meadow] = new TilePair(TileLibrary.soil_low,TopTileLibrary.grass_low);
            a[(int)Ground.Forest] = new TilePair(TileLibrary.soil_high,TopTileLibrary.grass_high);
            return a;
        }

        private static bool Prefix()
        {
            PlanetData planet = PlanetSwitcher.NewPlanet;
            if (planet == null || GalaxyRuntime.Disabled || GalaxyRuntime.Save == null) return true;
            int written = 0;
            try
            {
                int width = planet.Width, height = planet.Height;
                WorldTile[] tiles = MapBox.instance.tiles_list;
                if (MapBox.width != width || MapBox.height != height || tiles.Length != width * height)
                    throw new InvalidOperationException("Planet dimensions do not match " + planet.id);
                bool clouds = PlanetRelief.CloudWorld(planet);
                TilePair[] palette = clouds ? null : Palette();
                Ground[] cells = clouds ? null : PlanetRelief.Generate(GalaxyRuntime.Save.seed, planet);
                TilePair atmosphere = clouds ? new TilePair(PlanetAtmosphere.EnsureTile()) : default(TilePair);
                MapGenerator.template = AssetManager.map_gen_templates.get(Config.current_map_template);
                for (; written < tiles.Length; written++)
                {
                    WorldTile tile = tiles[written];
                    TilePair pair = clouds ? atmosphere : palette[(int)cells[tile.x + tile.y * width]];
                    tile.Height = Math.Max(0, pair.main.height_min);
                    tile.setTileTypes(pair.main, pair.top, false);
                }
                AssetManager.tiles.setListTo(DepthGeneratorType.Gameplay);
                MapBox.instance.map_stats.name = GalaxyCfg.English ? planet.nameEn : planet.name;
                planet.terrainVersion = clouds ? 2 : 1;
                GalaxyLog.Info("Terrain ready: " + planet.id + " tiles=" + written);
                return false;
            }
            catch (Exception e)
            {
                GalaxyLog.Error("Planet terrain failed, restoring vanilla generator: " + e);
                try
                {
                    for (int i = 0; i < written; i++)
                        MapBox.instance.tiles_list[i].setTopTileType(null, false);
                    AssetManager.tiles.setListTo(DepthGeneratorType.Generator);
                }
                catch (Exception cleanup) { GalaxyLog.Warn(cleanup.Message); }
                return true;
            }
        }
    }
}
