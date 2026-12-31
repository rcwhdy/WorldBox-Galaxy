using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Galaxy
{
    /// <summary>
    /// Bridges real WorldBox actors and the space sidecar. Crew are detached
    /// from the map and restored from an opaque ActorData snapshot; the ship
    /// itself is never an Actor.
    /// </summary>
    internal static class SpaceCrew
    {
        internal static CrewMember Capture(Actor actor)
        {
            if (actor == null || !actor.isAlive()) return null;
            try
            {
                actor.prepareForSave();
                CrewMember m = new CrewMember();
                m.actorId = actor.id;
                m.name = actor.getName();
                m.assetId = actor.data.asset_id;
                m.subspeciesId = actor.data.subspecies.ToString();
                m.profession = actor.data.profession.ToString();
                m.age = actor.getAge();
                m.snapshot = JsonConvert.SerializeObject(actor.data, SpaceJson.Settings);
                return m;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("crew snapshot failed: " + e.Message);
                return null;
            }
        }

        internal static bool Detach(Actor actor)
        {
            if (actor == null) return true;
            try
            {
                if (!actor.isAlive())
                {
                    // Already removed (for example a previous partial attempt).
                    return true;
                }
                // Metamorphosis counts no death, but does all the normal
                // cleanup: leave the city, clear managers and schedule the
                // object for removal. The snapshot was captured beforehand.
                actor.dieAndDestroy(AttackType.Metamorphosis);
                try { World.world.units.checkObjectsToDestroy(); } catch (Exception) { }
                return true;
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("crew detach failed: " + e.Message);
                return false;
            }
        }

        internal static bool IsOnMap(long actorId)
        {
            try
            {
                Actor actor = World.world.units.get(actorId);
                return actor != null && actor.isAlive();
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static City ResolveCity(SpaceProgram program, long originalCityId)
        {
            try
            {
                if (program == null) return null;
                if (originalCityId >= 0)
                {
                    City original = World.world.cities.get(originalCityId);
                    if (IsUsableCity(original, program.kingdomId)) return original;
                }
                Kingdom kingdom = World.world.kingdoms.get(program.kingdomId);
                if (kingdom == null || !kingdom.isAlive() || kingdom.cities == null) return null;
                if (kingdom.capital != null && IsUsableCity(kingdom.capital, program.kingdomId))
                    return kingdom.capital;
                for (int i = 0; i < kingdom.cities.Count; i++)
                {
                    City city = kingdom.cities[i];
                    if (IsUsableCity(city, program.kingdomId)) return city;
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("resolve crew city failed: " + e.Message);
            }
            return null;
        }

        private static bool IsUsableCity(City city, long kingdomId)
        {
            return city != null && city.isAlive() && city.kingdom != null && city.kingdom.id == kingdomId;
        }

        internal static bool Restore(CrewMember member, SpaceProgram program, out string detail)
        {
            detail = null;
            if (member == null || program == null || string.IsNullOrEmpty(member.snapshot))
            {
                detail = "missing snapshot";
                return false;
            }
            try
            {
                ActorData data = JsonConvert.DeserializeObject<ActorData>(member.snapshot, SpaceJson.Settings);
                if (data == null) { detail = "bad snapshot"; return false; }
                if (IsOnMap(data.id)) return true; // already restored (e.g. previous save window).
                City city = ResolveCity(program, data.cityID);
                if (city == null) { detail = "no city"; return false; }
                WorldTile tile = city.getTile();
                if (tile == null) { detail = "no tile"; return false; }
                data.x = tile.pos.x;
                data.y = tile.pos.y;
                data.cityID = city.id;
                data.civ_kingdom_id = city.kingdom.id;
                // Items were removed when the actor left the map; do not try to
                // reattach stale item ids to the restored actor.
                data.saved_items = null;
                Actor actor = World.world.units.loadObject(data);
                if (actor == null) { detail = "loadObject failed"; return false; }
                if (actor.city != city) actor.joinCity(city);
                return true;
            }
            catch (Exception e)
            {
                detail = e.Message;
                GalaxyLog.Warn("crew restore failed: " + e.Message);
                return false;
            }
        }

        internal static List<Actor> Eligible(City city, SpaceProgram program)
        {
            List<Actor> result = new List<Actor>();
            if (city == null || program == null || city.units == null) return result;
            for (int i = 0; i < city.units.Count; i++)
            {
                Actor actor = city.units[i];
                if (actor == null || !actor.isAlive() || !actor.hasCity() || actor.city != city) continue;
                if (actor.isBaby() || !actor.isAdult() || actor.isKing() || actor.isCityLeader()) continue;
                result.Add(actor);
            }
            return result;
        }
    }
}
