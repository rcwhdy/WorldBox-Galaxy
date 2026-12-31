using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Galaxy
{
    internal static class BiomeGeneration
    {
        internal static readonly HashSet<string> Blocked=new HashSet<string>();
        static List<BiomeAsset> pool;
        static string SettingsPath => System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,
            "Galaxy","blocked-biomes.json");

        internal static void LoadPreferences()
        {
            try {
                var saved=BiomeSelection.Load(SettingsPath);
                Blocked.Clear();
                Blocked.UnionWith(saved);
            } catch(System.Exception ex) {
                GalaxyLog.Warn("Cannot read biome preferences: "+ex.Message);
            }
        }

        internal static bool Apply(HashSet<string> draft)
        {
            try { BiomeSelection.Save(SettingsPath,draft); }
            catch(System.Exception ex) {
                GalaxyLog.Warn("Cannot save biome preferences: "+ex.Message);
                return false;
            }
            Blocked.Clear();
            Blocked.UnionWith(draft);
            return true;
        }

        [HarmonyPatch(typeof(MapGenerator),"prepare")]
        static class Capture
        {
            static void Prefix()
            {
                pool=null;
                if(GalaxyRuntime.Disabled || PlanetSwitcher.Switching || Blocked.Count==0)return;
                pool=BiomeSelection.Filter(BiomeLibrary.pool_biomes,Blocked,b=>b.id);
            }
        }

        // Special templates still lay out terrain when all seeds are disabled.
        // They draw before checking random_biomes, so keep their unused draw valid.
        static bool SeedsEnabled(bool original){return original && (pool==null || pool.Count>0);}
        static List<BiomeAsset> Choices()
        {
            return pool!=null && pool.Count>0?pool:BiomeLibrary.pool_biomes;
        }

        [HarmonyPatch(typeof(MapGenerator),"generateBiomes")]
        static class RandomPass
        {
            static bool Prefix(){return SeedsEnabled(true);}
        }

        [HarmonyPatch]
        static class SeedDraws
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach(string name in new[]{"generateBiomes","finishRoom","specialCheckerBoard"})
                    yield return AccessTools.Method(typeof(MapGenerator),name);
            }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var field=AccessTools.Field(typeof(BiomeLibrary),"pool_biomes");
                var flag=AccessTools.Field(typeof(MapGenValues),"random_biomes");
                foreach(var op in instructions)
                {
                    if(op.opcode==OpCodes.Ldsfld && field.Equals(op.operand)){
                        op.opcode=OpCodes.Call;
                        op.operand=AccessTools.Method(typeof(BiomeGeneration),nameof(Choices));
                    }
                    yield return op;
                    if(op.opcode==OpCodes.Ldfld && flag.Equals(op.operand))
                        yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(BiomeGeneration),nameof(SeedsEnabled)));
                }
            }
        }
    }
}
