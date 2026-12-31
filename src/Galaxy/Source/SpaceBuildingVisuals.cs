using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Provides per-building main-sprite overrides so a civilization's houses
    /// and halls visibly change with its technology stage. The game's building
    /// renderer calls this callback from Parallel.For worker threads, so this
    /// class never creates textures or touches SpaceRuntime data inside the
    /// callback. The main thread snapshots completed building stages and generates the
    /// sprites in advance; the callback only performs concurrent lookups.
    /// </summary>
    public static class SpaceBuildingVisuals
    {
        // WorldBox rebuilds coloured sprites with PPU=1, ignoring source
        // density. Correct the render snapshot only for our own sprites.
        private static readonly Dictionary<Sprite,Vector2> DrawScale = new Dictionary<Sprite,Vector2>();

        [HarmonyLib.HarmonyPatch(typeof(BuildingManager), "precalculateRenderDataParallel")]
        private static class ScaleGeneratedBuildings
        {
            private static void Postfix(BuildingManager __instance)
            {
                if (DrawScale.Count==0) return;
                var data=__instance.render_data;
                int count=__instance.countVisibleBuildings();
                for(int i=0;i<count;i++)
                {
                    Sprite main=data.main_sprites[i];
                    Vector2 factor;
                    if(ReferenceEquals(main,null) || !DrawScale.TryGetValue(main,out factor)) continue;
                    data.scales[i].x*=factor.x;
                    data.scales[i].y*=factor.y;
                }
            }
        }

        static bool Utility(string type){return type=="type_bonfire" || type=="type_stockpile";}

        [HarmonyLib.HarmonyPatch(typeof(BuildingSmokeEffect),"update")]
        private static class SealedVents
        {
            private static bool Prefix(BuildingSmokeEffect __instance)
            {
                var b=__instance.building;
                string key;
                return b==null || !_spriteKeys.TryGetValue(b.id,out key) || !key.Contains(":hab:");
            }
        }
        [HarmonyLib.HarmonyPatch(typeof(BuildingManager),"precalculateRenderDataNormal")]
        private static class EnclosedCargo
        {
            private static void Postfix(BuildingManager __instance)
            {
                var piles=__instance.visible_stockpiles;
                for(int i=piles.Count-1;i>=0;i--){
                    string key;
                    if(_spriteKeys.TryGetValue(piles[i].id,out key) && key.Contains(":hab:") && Cache.ContainsKey(key))
                        piles.RemoveAt(i);
                }
            }
        }

        internal struct PendingSprite
        {
            public string key;
            public string assetId;
            public int stage, variant;
            public string kind, habitat;
        }

        private static readonly ConcurrentDictionary<string, Sprite[]> Cache =
            new ConcurrentDictionary<string, Sprite[]>();
        private static readonly Queue<PendingSprite> Pending = new Queue<PendingSprite>();
        private static readonly HashSet<string> PendingKeys = new HashSet<string>();
        private static volatile Dictionary<long, string> _spriteKeys = new Dictionary<long, string>();
        private static float _nextScan;
        private static bool _applied;

        public static void Ensure()
        {
            if (_applied) return;
            try
            {
                if (AssetManager.buildings == null || AssetManager.buildings.list == null) return;
                for (int i = 0; i < AssetManager.buildings.list.Count; i++)
                {
                    BuildingAsset asset = AssetManager.buildings.list[i];
                    if (asset == null || asset.isTemplateAsset()) continue;
                    if (!Special(asset) && ((!IsCivicType(asset.type) && !Utility(asset.type)) || asset.id.StartsWith("galaxy_"))) continue;
                    asset.get_override_sprites_main = OverrideMain;
                }
                _applied = true;
            }
            catch (System.Exception e)
            {
                GalaxyLog.Warn("building stage visuals failed: " + e.Message);
            }
        }

        internal static bool Special(BuildingAsset asset)
        {
            return asset.id == SpaceBaseBuilding.AssetId || SpaceTechBuildings.IsTechBuilding(asset);
        }

        internal static void RegisterSpecial(BuildingAsset asset)
        {
            asset.get_override_sprites_main = OverrideMain;
        }

        internal static bool IsCivicType(string type)
        {
            switch (type)
            {
                case "type_house":
                case "type_hall":
                case "type_library":
                case "type_market":
                case "type_temple":
                case "type_watch_tower":
                case "type_barracks":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Called by the building renderer, possibly on a worker thread. Only
        /// reads immutable snapshots and concurrent dictionaries.
        /// </summary>
        private static readonly ConcurrentDictionary<long,Sprite[]> LaunchPads=new ConcurrentDictionary<long,Sprite[]>();
        internal static void SetPad(long id,Sprite[] sprites)
        {
            if(sprites!=null) LaunchPads[id]=sprites;
            else { Sprite[] old; LaunchPads.TryRemove(id,out old); }
        }
        private static Sprite[] OverrideMain(Building building)
        {
            try
            {
                if (building == null || building.asset == null || building.kingdom == null) return null;
                Sprite[] pad;
                if(building.asset.id==SpaceBaseBuilding.AssetId && LaunchPads.TryGetValue(building.id,out pad))return pad;
                string key;
                if (!_spriteKeys.TryGetValue(building.id, out key)) return null;
                Sprite[] cached;
                if (Cache.TryGetValue(key, out cached)) return cached;
                return null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Main thread: update stage snapshots, queue visible assets and create a few sprites.</summary>
        public static void Pump()
        {
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.1f;
                QueueVisibleAssets();
            }
            GeneratePending(4);
        }

        private static readonly Dictionary<string,string[]> KeyBanks = new Dictionary<string,string[]>();

        private static string LotKey(string asset, int stage, int variant)
        {
            string[] bank;
            if (!KeyBanks.TryGetValue(asset, out bank))
                KeyBanks[asset] = bank = new string[64*(SpaceTech.MaxStage+1)];
            int slot = 64*stage+variant;
            return bank[slot] ?? (bank[slot] = asset + ":lot:" + stage + ":" + variant);
        }

        private static void QueueVisibleAssets()
        {
            try
            {
                if (World.world == null || World.world.buildings == null) return;
                var keys = new Dictionary<long,string>();
                long seed = GalaxyRuntime.Save == null ? 0 : GalaxyRuntime.Save.seed;
                var kingdoms = new Dictionary<long,int>();
                var colonies=new HashSet<long>();
                var data = SpaceRuntime.Data;
                string planet = GalaxyRuntime.LoadedPlanetId;
                if (data != null && SpaceRuntime.Enabled && !string.IsNullOrEmpty(planet))
                    foreach (var p in data.programs)
                        if (p != null && p.active && p.planetId == planet)
                        {
                            kingdoms[p.kingdomId] = SpaceTech.Stage(p);
                            if(!string.IsNullOrEmpty(p.motherProgram) && planet!="earth")colonies.Add(p.kingdomId);
                        }
                if (kingdoms.Count == 0) { _spriteKeys = keys; return; }
                Building[] visible = World.world.buildings.getVisibleBuildings();
                int count = World.world.buildings.countVisibleBuildings();
                if (visible == null) return;
                if (count > visible.Length) count = visible.Length;
                for (int i = 0; i < count; i++)
                {
                    Building building = visible[i];
                    if (building == null || building.asset == null || building.kingdom == null) continue;
                    int unlocked;
                    PendingSprite pending;
                    if(!kingdoms.TryGetValue(building.kingdom.id,out unlocked) ||
                       !Describe(building,unlocked,planet,colonies.Contains(building.kingdom.id),seed,out pending))continue;
                    keys[building.id]=pending.key;
                    if(Cache.ContainsKey(pending.key) || !PendingKeys.Add(pending.key))continue;
                    Pending.Enqueue(pending);
                }
                _spriteKeys = keys;
            }
            catch (System.Exception e)
            {
                GalaxyLog.Warn("building stage queue failed: " + e.Message);
            }
        }

        internal static bool Describe(Building b,int unlocked,string planet,bool colony,long seed,out PendingSprite info)
        {
            info=default(PendingSprite);
            var asset=b.asset;
            bool special=Special(asset), utility=Utility(asset.type);
            if(!special && ((!IsCivicType(asset.type) && !utility) || asset.id.StartsWith("galaxy_")))return false;
            if(utility && !colony || unlocked<1 && asset.id!=Arsenal.Factory ||
               b.data==null || b.isUnderConstruction() || !b.isUsable() || b.isRuin())return false;
            int stage=utility?1:special?(asset.id==SpaceTechBuildings.ObservatoryId?1:2):CivicDevelopment.Level(b);
            if(asset.id==Arsenal.Factory)stage=unlocked<2?1:2;
            info.habitat=(utility || asset.type=="type_house") && colony?planet:null;
            if(info.habitat!=null && stage<1)stage=1;
            if(stage<1 || stage>SpaceTech.MaxStage)return false;
            info.variant=BuildingArt.Variant(seed,planet,b.id,b.data.mainX,b.data.mainY);
            info.stage=stage;
            info.kind=special?asset.id:asset.type;
            info.assetId=asset.id;
            info.key=LotKey(info.habitat==null?asset.id:asset.id+":hab:"+planet,stage,info.variant);
            return true;
        }
        internal static string[] Artwork(PendingSprite p)
        {
            return p.habitat!=null?HabitatArt.Generate(p.habitat,p.stage,p.variant,p.kind):BuildingArt.Generate(p.kind,p.stage,p.variant);
        }
        private static void GeneratePending(int limit)
        {
            try
            {
                int made = 0;
                while (Pending.Count > 0 && made < limit)
                {
                    PendingSprite pending = Pending.Dequeue();
                    PendingKeys.Remove(pending.key);
                    BuildingAsset asset = AssetManager.buildings == null ? null : AssetManager.buildings.get(pending.assetId);
                    if (asset == null) continue;
                    BuildingSprites sprites = asset.building_sprites;
                    if (sprites == null)
                    {
                        asset.checkSpritesAreLoaded();
                        sprites = asset.building_sprites;
                    }
                    if (sprites == null || sprites.animation_data == null || sprites.animation_data.Count == 0)
                        continue;
                    BuildingAnimationData animation = sprites.animation_data[0];
                    Sprite reference = null;
                    if (animation != null && animation.main != null && animation.main.Length > 0)
                        reference = animation.main[0];
                    if (reference == null && sprites.construction != null) reference = sprites.construction;
                    if (reference == null) continue;
                    string[] art = Artwork(pending);
                    Sprite sprite = SpaceIcons.Procedural(pending.key, art, reference);
                    if (sprite != null)
                    {
                        bool large=pending.kind=="type_hall" || pending.kind=="type_market" ||
                            pending.kind=="galaxy_fusion_lab" || pending.kind==SpaceBaseBuilding.AssetId;
                        float width=pending.kind=="type_bonfire"?22f:pending.kind=="type_stockpile"?26f:BuildingArt.RenderWidth(pending.kind,pending.stage,large);
                        // Four native pixels span one WorldBox cell. Extend the
                        // skyline above the original lot without changing paths.
                        
                        float height=width;
                        DrawScale[sprite]=new Vector2(width,height)/art[0].Length;
                        Cache[pending.key] = new[] { sprite };
                        made++;
                    }
                }
            }
            catch (System.Exception e)
            {
                GalaxyLog.Warn("building stage sprite generation failed: " + e.Message);
            }
        }
    }
}
