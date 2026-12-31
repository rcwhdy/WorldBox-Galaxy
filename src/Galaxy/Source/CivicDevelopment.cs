using HarmonyLib;

namespace Galaxy
{
    internal static class CivicDevelopment
    {
        private const string Built = "galaxy_civic_era";
        private const string Target = "galaxy_renovate_to";
        private const string Working = "galaxy_renovating";

        public static int Level(Building b)
        {
            int level;
            b.data.get(Built, out level, 0);
            return level;
        }

        private static bool Finished(Building b, Kingdom k)
        {
            return b != null && b.asset != null && b.data != null && b.kingdom == k &&
                b.isAlive() && b.isUsable() && !b.isAbandoned() && !b.isUnderConstruction();
        }

        public static void Survey(SpaceProgram p, Kingdom k)
        {
            int stage = SpaceTech.Stage(p);
            p.civicBuildings = p.upgradedBuildings = 0;
            p.medievalTotal = p.medievalComplete = 0;
            p.missingBuilding = null;
            if (stage < SpaceTech.Medieval) return;
            var checklist = stage == SpaceTech.Medieval ? new CivicChecklist() : null;
            foreach (City city in k.cities)
            {
                if (city == null || city.buildings == null) continue;
                foreach (Building b in city.buildings)
                {
                    if (!Finished(b,k) || b.asset.id.StartsWith("galaxy_")) continue;
                    if (checklist != null) checklist.Include(b.asset.type);
                    else if (SpaceBuildingVisuals.IsCivicType(b.asset.type))
                    {
                        p.civicBuildings++;
                        if (Level(b) >= stage) p.upgradedBuildings++;
                    }
                }
            }
            if (checklist != null) checklist.Apply(p, GalaxyCfg.English);
        }

        // Existing residents work through the city's normal construction slot.
        public static bool Begin(Building b, Kingdom k, SpaceProgram p)
        {
            if (!SpaceRuntime.Enabled || k == null || p == null || p.kingdomId != k.id || !Finished(b,k) ||
                b.asset.id.StartsWith("galaxy_") || !SpaceBuildingVisuals.IsCivicType(b.asset.type)) return false;
            int current = Level(b);
            int target = SpaceTech.NextBuildingStage(current, SpaceTech.Stage(p));
            if (target <= current || b.current_tile == null || b.current_tile.zone == null) return false;
            City city = b.city;
            if (city == null || city.kingdom != k || city.hasBuildingToBuild()) return false;
            foreach (Building other in city.buildings)
                if (other != null && other.isUnderConstruction()) return false;
            b.asset.checkSpritesAreLoaded();
            if (!EnsureScaffold(b.asset)) return false;
            b.data.set(Target, target);
            b.data.addFlag(Working);
            b.setUnderConstruction();
            city.under_construction_building = b;
            return true;
        }

        internal static bool EnsureScaffold(BuildingAsset asset)
        {
            var sprites = asset.building_sprites;
            if (sprites == null) return false;
            if (sprites.construction != null) return true;
            if (sprites.animation_data == null || sprites.animation_data.Count == 0 ||
                sprites.animation_data[0] == null) return false;
            var main = sprites.animation_data[0].main;
            if (main == null || main.Length == 0 || main[0] == null) return false;
            sprites.construction = SpaceIcons.CivicScaffold(asset.id, main[0]);
            return sprites.construction != null;
        }

        public static void Renovate(SpaceProgram p, double now)
        {
            int stage = SpaceTech.Stage(p);
            if (stage < SpaceTech.Renaissance || now < p.nextRenovation || p.civicBuildings <= p.upgradedBuildings) return;
            p.nextRenovation = now + 12;
            Kingdom k = MapBox.instance.kingdoms.get(p.kingdomId);
            if (k == null || k.cities == null || k.cities.Count == 0) return;
            for (int i = 0; i < k.cities.Count; i++)
            {
                City city = k.cities[(p.renovationCursor + i) % k.cities.Count];
                if (city == null || city.hasBuildingToBuild() || city.isGettingCaptured() || city.isInDanger()) continue;
                Building candidate = null;
                int lowest = stage;
                foreach (Building b in city.buildings)
                {
                    if (!Finished(b,k) || b.asset.id.StartsWith("galaxy_") ||
                        !SpaceBuildingVisuals.IsCivicType(b.asset.type)) continue;
                    int level = Level(b);
                    if (level < lowest) { candidate = b; lowest = level; }
                }
                if (candidate != null && Begin(candidate,k,p))
                {
                    p.renovationCursor = (p.renovationCursor + i + 1) % k.cities.Count;
                    return;
                }
            }
        }

        [HarmonyPatch(typeof(Building), "isUnderConstruction")]
        private static class WorkCheck
        {
            private static void Postfix(Building __instance, ref bool __result)
            {
                if (!__result && __instance.data != null && __instance.data.hasFlag(Working)) __result = true;
            }
        }

        [HarmonyPatch(typeof(Building), "completeConstruction")]
        private static class WorkDone
        {
            private static void Postfix(Building __instance)
            {
                var data = __instance.data;
                if (data == null || !data.hasFlag(Working)) return;
                int target;
                data.get(Target, out target, 0);
                if (target == Level(__instance) + 1 && target <= SpaceTech.MaxStage) data.set(Built,target);
                data.removeInt(Target);
                data.removeFlag(Working);
            }
        }
    }
}
