using System;
using System.IO;
using Newtonsoft.Json;

namespace Galaxy
{
    // The map and its civilisation state travel together even when a slot is
    // copied without its companion JSON files. Other planets keep separate maps.
    internal static class SlotSnapshot
    {
        const string GalaxyKey="galaxy.slot.v1";
        const string SpaceKey="galaxy.space.v1";

        internal static void Embed(SaveCustomData data,GalaxySave galaxy,SpaceSave space)
        {
            string a=JsonConvert.SerializeObject(galaxy,GalaxyJson.Settings);
            string b=JsonConvert.SerializeObject(space,SpaceJson.Settings);
            data.set(GalaxyKey,a);
            data.set(SpaceKey,b);
        }

        internal static bool Restore(string path)
        {
            var stats=MapBox.instance.map_stats;
            if(stats==null || stats.custom_data==null) return false;
            string a,b;
            stats.custom_data.get(GalaxyKey,out a);
            stats.custom_data.get(SpaceKey,out b);
            if(string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            try
            {
                var saved=GalaxyJson.Parse(a);
                var space=JsonConvert.DeserializeObject<SpaceSave>(b,SpaceJson.Settings);
                if(saved==null || space==null || space.schemaVersion!=1 ||
                   saved.galaxyId!=space.galaxyId || saved.seed!=space.seed) return false;
                GalaxyJson.Normalize(saved);
                SpaceJson.Normalize(space);
                if(!string.IsNullOrEmpty(path))
                {
                    // A planet switch can advance the shared clock while the
                    // root map is idle. Only trust the same save generation.
                    var newer=GalaxyJson.Load(Path.Combine(path,"galaxy.json"));
                    if(newer!=null && newer.galaxyId==saved.galaxyId && newer.seed==saved.seed &&
                       newer.slotRevision==saved.slotRevision && newer.slotPlanetId==saved.slotPlanetId &&
                       (newer.currentPlanetId!=saved.slotPlanetId || newer.galaxyClock>saved.galaxyClock+.5))
                        return false;
                }
                GalaxyRuntime.Save=saved;
                GalaxyRuntime.HomePath=path;
                GalaxyRuntime.LoadedPlanetId=saved.slotPlanetId;
                GalaxyRuntime.PreviousPlanet=saved.currentPlanetId;
                SpaceRuntime.RestoreSnapshot(space,path);
                if(!string.IsNullOrEmpty(path) && File.Exists(Path.Combine(path,"map.wbox")))
                    GalaxyRuntime.RememberHome();
                GalaxyLog.Info("Restored embedded galaxy "+saved.slotPlanetId+" programs="+space.programs.Count);
                return true;
            }
            catch(Exception e)
            {
                GalaxyLog.Warn("Embedded galaxy unreadable; trying sidecars: "+e.Message);
                return false;
            }
        }

        internal static GalaxySave Prepare(GalaxySave source,string from,string destination,string planet)
        {
            var snapshot=GalaxyJson.Parse(JsonConvert.SerializeObject(source,GalaxyJson.Settings));
            if(snapshot==null || !snapshot.planets.Exists(p=>p.id==planet))
                throw new InvalidDataException("Invalid galaxy or planet");
            snapshot.slotRevision=Guid.NewGuid().ToString("N");
            snapshot.currentPlanetId=snapshot.slotPlanetId=planet;
            if(!string.IsNullOrEmpty(from) && source.slotPlanetId==planet && Same(from,destination))
                return snapshot;
            // A new slot owns a separate set of planet maps. Never use an
            // overwritten slot's old maps or link saves to a rotating autosave.
            snapshot.planetStorage=snapshot.slotRevision;
            if(string.IsNullOrEmpty(from)) return snapshot;
            foreach(var p in snapshot.planets)
            {
                if(p.id==planet) continue;
                var src=GalaxyRuntime.PlanetFolder(from,source,p);
                if(!File.Exists(Path.Combine(src,"map.wbox")) && !File.Exists(Path.Combine(src,"map.wbax"))) continue;
                var dest=GalaxyRuntime.PlanetFolder(destination,snapshot,p);
                Directory.CreateDirectory(dest);
                foreach(var name in new[]{"map.wbox","map.wbax","map.meta","map_stats.s3db","preview.png","preview_small.png","surface.png","height.png"})
                {
                    string file=Path.Combine(src,name);
                    if(File.Exists(file)) File.Copy(file,Path.Combine(dest,name),false);
                }
            }
            return snapshot;
        }

        internal static bool Same(string a,string b)
        {
            return !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
                string.Equals(Path.GetFullPath(a).TrimEnd('/','\\'),Path.GetFullPath(b).TrimEnd('/','\\'),StringComparison.OrdinalIgnoreCase);
        }
    }
}
