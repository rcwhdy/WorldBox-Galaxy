using System;
using System.Collections.Generic;
using System.IO;
using ai.behaviours;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Runtime for the V2-01 space layer. It scans the loaded planet, advances
    /// civilization programs and drives mod-owned spacecraft. The ship itself
    /// is never an Actor; real residents are temporarily stored as snapshots
    /// for crewed missions.
    /// </summary>
    public static partial class SpaceRuntime
    {
        public static SpaceSave Data;
        public static string HomePath;
        public static int Version;
        public static bool UnsupportedSchema;
        public static string LastSaveError;

        private static double _lastWorldTime = -1;
        private static double _lastSurveyWorld = -1;
        private static float _nextSaveRealtime;
        private static bool _dirty;

        public static bool Enabled
        {
            get { return !GalaxyRuntime.Disabled && GalaxyCfg.SpaceEnabled && GalaxyRuntime.Save != null; }
        }

        private static string SidecarPath
        {
            get { return string.IsNullOrEmpty(HomePath) ? null : Path.Combine(HomePath, "galaxy.space.json"); }
        }

        public static SpaceTuning Tuning()
        {
            SpaceTuning t = new SpaceTuning();
            t.ResearchMultiplier = GalaxyCfg.SpaceResearchMultiplier;
            t.FailureMultiplier = GalaxyCfg.SpaceFailureMultiplier;
            t.GasMultiplier = GalaxyCfg.SpaceGasMultiplier;
            t.CrewCount = GalaxyCfg.SpaceCrewCount;
            t.ObjectLimit = GalaxyCfg.SpaceObjectLimit;
            t.EventLogLimit = GalaxyCfg.SpaceEventLogLimit;
            return t;
        }

        public static void Load(GalaxySave galaxy, string homePath)
        {
            OrbitalFire.Clear();
            Data = null;
            HomePath = homePath;
            UnsupportedSchema = false;
            _dirty = false;
            _lastWorldTime = CurrentWorldTime();
            _lastSurveyWorld = -1;
            _nextSaveRealtime = 0f;
            try { SpaceBaseBuilding.EnsureRegistered(); } catch (Exception) { }
            if (galaxy == null) return;
            if (string.IsNullOrEmpty(homePath))
            {
                // Preview/unsaved worlds still get in-memory space data so the
                // persistent HUD and manual controls work before the first
                // planet switch allocates a save path.
                Data = new SpaceSave();
                Data.galaxyId = galaxy.galaxyId;
                Data.seed = galaxy.seed;
                Version++;
                MigratePrograms();
                GalaxyLog.Info("space runtime initialized in preview (not saved yet)");
                return;
            }
            string path = Path.Combine(homePath, "galaxy.space.json");
            SpaceSave loaded = null;
            if (File.Exists(path) || File.Exists(path + ".bak"))
            {
                string error;
                loaded = SpaceJson.Load(path, out error);
                if (loaded == null && error == "unsupported schema")
                {
                    UnsupportedSchema = true;
                    GalaxyLog.Warn("galaxy.space.json has an unsupported schema; space layer disabled for this galaxy.");
                    return;
                }
            }
            if (loaded != null && (loaded.galaxyId != galaxy.galaxyId || loaded.seed != galaxy.seed))
            {
                GalaxyLog.Warn("space sidecar belongs to a different galaxy; keeping the file but starting empty.");
                loaded = null;
            }
            if (loaded == null)
            {
                Data = new SpaceSave();
                Data.galaxyId = galaxy.galaxyId;
                Data.seed = galaxy.seed;
            }
            else
            {
                Data = loaded;
                Data.galaxyId = galaxy.galaxyId;
                Data.seed = galaxy.seed;
            }
            Version++;
            MigratePrograms();
            GalaxyLog.Info("space runtime loaded: programs=" + Data.programs.Count + " craft=" + Data.craft.Count +
                " path=" + path);
        }

        internal static void RestoreSnapshot(SpaceSave saved,string home)
        {
            HomePath=home;
            Data=saved;
            UnsupportedSchema=false;
            _dirty=false;
            _lastWorldTime=CurrentWorldTime();
            _lastSurveyWorld=-1;
            _nextSaveRealtime=0;
            Version++;
            MigratePrograms();
        }

        private static void MigratePrograms()
        {
            PlanetSimulation.LastCount=0;
            if (Data == null || Data.programs == null) return;
            for (int i = 0; i < Data.programs.Count; i++)
                SpaceTech.Migrate(Data.programs[i]);
        }

        public static void Clear()
        {
            OrbitalFire.Clear();
            Data = null;
            HomePath = null;
            UnsupportedSchema = false;
            _dirty = false;
            _lastWorldTime = -1;
            _lastSurveyWorld = -1;
        }

        public static void MarkDirty()
        {
            _dirty = true;
        }

        public static void AttachHome(string homePath)
        {
            if (Data == null || GalaxyRuntime.Save == null)
            {
                Load(GalaxyRuntime.Save, homePath);
                return;
            }
            HomePath = homePath;
            Data.galaxyId = GalaxyRuntime.Save.galaxyId;
            Data.seed = GalaxyRuntime.Save.seed;
            MarkDirty();
            SaveIfDirty(true);
        }

        public static bool SaveIfDirty(bool force)
        {
            if (Data == null || UnsupportedSchema)
            {
                LastSaveError = "space data is not loaded";
                return false;
            }
            if (GalaxyRuntime.Save == null)
            {
                LastSaveError = "galaxy data is not loaded";
                return false;
            }
            if (string.IsNullOrEmpty(HomePath))
            {
                // Preview/unsaved world: keep the data in memory. AttachHome()
                // writes it once the first switch/save allocates a path.
                LastSaveError = null;
                return true;
            }
            if (!force && !_dirty) return true;
            if (!force && Time.realtimeSinceStartup < _nextSaveRealtime) return true;
            try
            {
                if(force)FlushPlanets();
                Data.schemaVersion = 1;
                Data.galaxyId = GalaxyRuntime.Save.galaxyId;
                Data.seed = GalaxyRuntime.Save.seed;
                Data.savedAt = DateTime.UtcNow.ToString("o");
                SpaceJson.Save(SidecarPath, Data);
                _dirty = false;
                _nextSaveRealtime = Time.realtimeSinceStartup + 8f;
                LastSaveError = null;
                return true;
            }
            catch (Exception e)
            {
                LastSaveError = e.Message;
                GalaxyLog.Error("save space sidecar failed: " + e);
                return false;
            }
        }

        public static void OnPlanetWillUnload()
        {
            OrbitalFire.Clear();
            if(Enabled && Data!=null && !UnsupportedSchema)
                foreach(var p in Data.programs)
                    if(p!=null && p.active && p.planetId==GalaxyRuntime.LoadedPlanetId)
                        IndustrySurvey.Freeze(p);
            FlushPlanets();
            SaveIfDirty(true);
        }

        internal static void FlushPlanets(){
            if(Enabled && Data!=null && !UnsupportedSchema){
                var tuning=Tuning();var events=new List<SpaceEvent>();
                if(PlanetSimulation.Advance(Data,GalaxyRuntime.Save,GalaxyRuntime.LoadedPlanetId,
                    GalaxyRuntime.Save.galaxyClock,0,tuning,events,true)){
                    MarkDirty();PublishEvents(events,tuning);
                }
            }
        }

        public static void OnPlanetLoaded(string planetId)
        {
            OrbitalFire.Clear();
            try { OnPlanetLoadedInner(planetId); }
            catch (Exception e) { GalaxyLog.Error("space planet-loaded hook failed: " + e); }
        }

        private static void OnPlanetLoadedInner(string planetId)
        {
            if (Data == null || UnsupportedSchema || string.IsNullOrEmpty(planetId)) return;
            PlanetData loaded = GalaxyRuntime.GetPlanet(planetId);
            if (loaded == null) return;
            _lastWorldTime = CurrentWorldTime();
            _lastSurveyWorld = -1;
            double clock = GalaxyRuntime.Save == null ? _lastWorldTime : GalaxyRuntime.Save.galaxyClock;
            foreach(var p in Data.programs)
                if(p!=null && p.planetId==planetId && p.remote!=null){
                    IndustrySurvey.Settle(p);
                    MarkDirty();
                }
            Survey(loaded, clock, _lastWorldTime);
            ReconcileCrew(loaded, new List<SpaceEvent>());
            ProcessCrafts(clock, loaded);
            AdvanceFrontier(loaded.id,clock,0);
            SaveIfDirty(false);
        }

        /// <summary>Called after the map save hook has persisted the current map.</summary>
        public static void OnPlanetSaved(string planetId)
        {
            if (Data == null || UnsupportedSchema || string.IsNullOrEmpty(planetId)) return;
            bool changed = false;
            for (int i = Data.craft.Count - 1; i >= 0; i--)
            {
                Spacecraft c = Data.craft[i];
                if(c==null)continue;
                if(c.kind==SpacecraftKind.Colony && c.crewRestored && c.launchSucceeded){
                    if(c.targetPlanetId==planetId){Data.craft.RemoveAt(i);changed=true;}
                    continue;
                }
                if(c.homePlanetId!=planetId)continue;
                if (c.phase == SpacecraftPhase.Returned && c.crewRestored)
                {
                    Data.craft.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed)
            {
                MarkDirty();
                Version++;
            }
            SaveIfDirty(true);
        }

        public static void Tick()
        {
            try { TickInner(); }
            catch (Exception e) { GalaxyLog.Error("space tick failed: " + e); }
        }

        private static void TickInner()
        {
            if (!Enabled || Data == null || UnsupportedSchema) return;
            if (PlanetSwitcher.Switching || SmoothLoader.isLoading() || TransitionFx.Busy || GalaxyView.InFlight) return;
            if (GalaxyRuntime.Save == null || MapBox.instance == null || MapBox.instance.map_stats == null) return;
            if (Config.paused)
            {
                SaveIfDirty(false);
                return;
            }
            PlanetData loaded = GalaxyRuntime.LoadedPlanet;
            if (loaded == null) return;

            GalaxyRuntime.SyncClock();
            double clock = GalaxyRuntime.Save.galaxyClock;
            double world = MapBox.instance.map_stats.world_time;
            if (_lastWorldTime < 0) _lastWorldTime = world;
            double dt = world - _lastWorldTime;
            if (dt < 0) dt = 0;
            if (dt > 3600) dt = 3600;
            _lastWorldTime = world;

            if (_lastSurveyWorld < 0 || world - _lastSurveyWorld >= 1.0)
            {
                Survey(loaded, clock, world);
                _lastSurveyWorld = world;
                if(dt>0)foreach(var program in Data.programs)
                    if(program!=null && program.active && program.planetId==GalaxyRuntime.LoadedPlanetId && SpaceTech.Stage(program)==5)
                        try { FusionLots.Resolve(MapBox.instance.kingdoms.get(program.kingdomId),program); }
                        catch(Exception ex){ GalaxyLog.Warn("Fusion lot cleanup failed: "+ex.Message); }
            }

            if (dt > 0)
            {
                SpaceTuning tuning = Tuning();
                List<SpaceEvent> produced = new List<SpaceEvent>();
                for (int i = 0; i < Data.programs.Count; i++)
                {
                    SpaceProgram p = Data.programs[i];
                    if (p == null || !p.active || p.planetId != loaded.id) continue;
                    IndustrySurvey.Produce(p, dt);
                }
                PlanetSimulation.Advance(Data,GalaxyRuntime.Save,loaded.id,clock,dt,tuning,produced);
                PublishEvents(produced, tuning);

                for (int i = 0; i < Data.programs.Count; i++)
                {
                    SpaceProgram p = Data.programs[i];
                    if (p == null || !p.active || p.planetId != loaded.id) continue;
                    if (string.IsNullOrEmpty(p.pendingMission))
                    {
                        TrySchedule(p, loaded, world);
                    }
                    if (!string.IsNullOrEmpty(p.pendingMission) && world >= p.nextLaunchClock)
                    {
                        TryLaunch(p, loaded, world);
                    }
                    TryNudgeSpecialBuildings(p, world);
                    try { CivicDevelopment.Renovate(p, world); }
                    catch (Exception ex) { GalaxyLog.Warn("renovation failed for " + p.key + ": " + ex.Message); }
                }
                MarkDirty();
            }

            ReconcileCrew(loaded, new List<SpaceEvent>());
            ProcessCrafts(clock, loaded);
            Reentry.Tick(Data,loaded.id,dt);
            AdvanceFrontier(loaded.id,clock,dt);
            OrbitalFire.Tick(loaded.id,dt);
            SaveIfDirty(false);
        }

        internal static bool AtWar(Spacecraft a,Spacecraft b)
        {
            var p=FindProgram(a.ownerKey);
            var q=FindProgram(b.ownerKey);
            if(p==null || q==null || !p.active || !q.active || p.key==q.key)return false;
            if(p.planetId==q.planetId && p.planetId==GalaxyRuntime.LoadedPlanetId)
                return OrbitalFire.Hostile(FrontierPorts.Local(p),FrontierPorts.Local(q));
            return FrontierRelations.Enemies(Data,p,q);
        }

        private static double CurrentWorldTime()
        {
            try
            {
                if (MapBox.instance == null || MapBox.instance.map_stats == null) return 0;
                return MapBox.instance.map_stats.world_time;
            }
            catch (Exception) { return 0; }
        }

        public static SpaceProgram FindProgram(string key)
        {
            if (Data == null || Data.programs == null || string.IsNullOrEmpty(key)) return null;
            for (int i = 0; i < Data.programs.Count; i++)
            {
                SpaceProgram p = Data.programs[i];
                if (p != null && p.key == key) return p;
            }
            return null;
        }

        private static SpaceProgram FindOrCreateProgram(PlanetData loaded, Kingdom kingdom)
        {
            string key = loaded.id + ":" + kingdom.id;
            SpaceProgram p = FindProgram(key);
            if (p != null) return p;
            p = new SpaceProgram();
            p.key = key;
            p.planetId = loaded.id;
            p.kingdomId = kingdom.id;
            Data.programs.Add(p);
            MarkDirty();
            return p;
        }

        private static string ColorOf(Kingdom kingdom)
        {
            try
            {
                ColorAsset color = kingdom.getColor();
                if (color != null) return "#" + ColorUtility.ToHtmlStringRGB(color.k_color_0);
            }
            catch (Exception) { }
            return null;
        }

        private static void Survey(PlanetData loaded, double clock, double world)
        {
            if (Data == null || loaded == null || MapBox.instance == null) return;
            SpaceTuning tuning = Tuning();
            List<SpaceEvent> produced = new List<SpaceEvent>();
            HashSet<string> liveKeys = new HashSet<string>();

            // Base scan is done first so a freshly observed base can be matched.
            Dictionary<long, Building> baseByKingdom = new Dictionary<long, Building>();
            Dictionary<long, int> baseRank = new Dictionary<long, int>();
            IndustrySurvey industry = new IndustrySurvey();
            Dictionary<long, int> labsByKingdom = new Dictionary<long, int>();
            try
            {
                try { World.world.buildings.checkContainer(); } catch (Exception) { }
                List<Building> buildings = World.world.buildings.getSimpleList();
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b == null || !b.isAlive()) continue;
                    Kingdom owner = b.kingdom;
                    if (owner == null || owner.wild) continue;
                    if (SpaceBaseBuilding.IsSpaceBase(b))
                    {
                    int rank = 0;
                    if (b.isUnderConstruction()) rank = 1;
                    else if (b.isUsable() && !b.isAbandoned()) rank = 2;
                    int previous;
                    if (!baseByKingdom.ContainsKey(owner.id) || !baseRank.TryGetValue(owner.id, out previous) || rank > previous)
                    {
                        baseByKingdom[owner.id] = b;
                        baseRank[owner.id] = rank;
                    }
                    }
                    else if (b.asset != null && b.isUsable() && !b.isUnderConstruction() && !b.isAbandoned())
                    {
                        industry.Record(b);
                        int weight = SpaceTechBuildings.LabWeight(b.asset.id);
                        if (weight > 0)
                        {
                            int current;
                            labsByKingdom.TryGetValue(owner.id, out current);
                            labsByKingdom[owner.id] = Math.Min(24, current + weight);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("space base scan failed: " + e.Message);
            }

            try
            {
                if (MapBox.instance.kingdoms != null)
                {
                    foreach (Kingdom kingdom in MapBox.instance.kingdoms)
                    {
                        if (kingdom == null || !kingdom.isAlive() || kingdom.wild) continue;
                        if (kingdom.cities == null || kingdom.cities.Count == 0) continue;
                        SpaceProgram p = FindOrCreateProgram(loaded, kingdom);
                        if (!p.active)
                        {
                            p.active = true;
                            p.archiveReason = null;
                        }
                        p.name = kingdom.name;
                        p.colorHex = ColorOf(kingdom);
                        p.population = Math.Max(0, kingdom.getPopulationPeople());
                        p.cities = kingdom.cities.Count;
                        if(p.motherProgram!=null)Colonization.Supply(p,kingdom,world);
                        int labs;
                        p.labs = labsByKingdom.TryGetValue(kingdom.id, out labs) ? labs : 0;
                        try { CivicDevelopment.Survey(p, kingdom); }
                        catch (Exception ex)
                        {
                            p.medievalTotal = p.medievalComplete = 0;
                            GalaxyLog.Warn("city development survey failed for " + p.key + ": " + ex.Message);
                        }
                        try { FusionFood.Survey(p,kingdom,world); }
                        catch(Exception ex){ GalaxyLog.Warn("Food synthesis failed: "+ex); }
                        if(SpaceTech.Stage(p)==5)
                        {
                            try { FusionDistrict.Expand(kingdom); }
                            catch(Exception ex){ GalaxyLog.Warn("District expansion failed: "+ex.Message); }
                        }
                        industry.Assign(p, kingdom);
                        try { Military.Survey(p,kingdom,world); }
                        catch(Exception ex){GalaxyLog.Warn("Military survey failed: "+ex);}
                        try {
                            FrontierPorts.Grow(p,kingdom);
                            FrontierPorts.Deliver(Data,p,kingdom,clock,produced);
                            FrontierPorts.Survey(p,kingdom);
                        }catch(Exception ex){GalaxyLog.Warn("Port survey failed for "+p.key+" "+ex.Message);}
                        liveKeys.Add(p.key);
                    }
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("space kingdom survey failed: " + e.Message);
            }

            for (int i = 0; i < Data.programs.Count; i++)
            {
                SpaceProgram p = Data.programs[i];
                if (p == null || p.planetId != loaded.id || !p.active) continue;
                string oldStatus = p.baseStatus;
                Building baseBuilding;
                long kingdomId = p.kingdomId;
                if (p.active && baseByKingdom.TryGetValue(kingdomId, out baseBuilding) && baseBuilding != null)
                {
                    bool construction = baseBuilding.isUnderConstruction();
                    bool usable = !construction && baseBuilding.isUsable() && !baseBuilding.isAbandoned();
                    p.baseBuildingId = baseBuilding.id;
                    p.baseStatus = construction ? SpaceBaseStatus.UnderConstruction
                        : (usable ? SpaceBaseStatus.Operational : SpaceBaseStatus.Lost);
                    if (baseBuilding.current_tile != null)
                        p.baseTile = baseBuilding.current_tile.pos.x + "," + baseBuilding.current_tile.pos.y;
                    City baseCity = baseBuilding.city;
                    if (baseCity != null)
                    {
                        p.baseCityId = baseCity.id;
                        p.baseCityName = baseCity.name;
                    }
                    if (construction)
                    {
                        int need = baseBuilding.asset != null ? baseBuilding.asset.construction_progress_needed : 1;
                        if (need < 1) need = 1;
                        p.baseProgress = Math.Max(0, Math.Min(99, (int)(100f * baseBuilding.getConstructionProgress() / need)));
                    }
                    else if (usable)
                    {
                        p.baseProgress = 100;
                    }
                    else
                    {
                        p.baseProgress = 0;
                    }
                }
                else if (p.active)
                {
                    p.baseStatus = SpaceBaseStatus.Lost;
                    p.baseBuildingId = -1;
                    p.baseTile = null;
                    p.baseCityId = -1;
                    p.baseCityName = null;
                    p.baseProgress = 0;
                }
                if (oldStatus != p.baseStatus)
                {
                    if (p.baseStatus == SpaceBaseStatus.Operational)
                    {
                        SpaceEvent e = SpaceRules.MakeEvent(clock, "BaseBuilt", p, null, null);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, e);
                    }
                    else if (oldStatus == SpaceBaseStatus.Operational ||
                             oldStatus == SpaceBaseStatus.UnderConstruction)
                    {
                        SpaceEvent e = SpaceRules.MakeEvent(clock, "BaseLost", p, null, null);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, e);
                    }
                    MarkDirty();
                }
            }

            // Kingdoms that disappeared become inactive; their craft become derelict.
            for (int i = 0; i < Data.programs.Count; i++)
            {
                SpaceProgram p = Data.programs[i];
                if (p == null || p.planetId != loaded.id || !p.active || liveKeys.Contains(p.key)) continue;
                p.active = false;
                p.archiveReason = "extinct";
                p.pendingMission = null;
                p.nextLaunchClock = -1;
                MarkDirty();
                for (int j = 0; j < Data.craft.Count; j++)
                {
                    Spacecraft c = Data.craft[j];
                    if (c == null || c.ownerKey != p.key || c.phase == SpacecraftPhase.Derelict) continue;
                    if(c.kind==SpacecraftKind.Colony && c.launchSucceeded && c.phase!=SpacecraftPhase.Launching)continue;
                    if(c.frontierShip)Orphaned(c,clock);
                    if (c.crewRestored)
                    {
                        c.serviceUntil = 0; c.phase = SpacecraftPhase.Derelict;
                        c.crew.Clear();
                        continue;
                    }
                    if (c.crew.Count > 0)
                    {
                        SpaceEvent lost = SpaceRules.MakeEvent(clock, "CrewLost", p, c, c.targetPlanetId);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, lost);
                        c.crew.Clear();
                    }
                    c.serviceUntil = 0; c.phase = SpacecraftPhase.Derelict;
                }
            }

            FrontierPorts.SurveyWars(Data,loaded.id);
            PublishEvents(produced, tuning);
            _lastSurveyWorld = world;
        }

        private static void PublishEvents(List<SpaceEvent> events, SpaceTuning tuning)
        {
            if (events == null || events.Count == 0) return;
            int limit = tuning == null ? 100 : tuning.EventLogLimit;
            if (Data.events == null) Data.events = new List<SpaceEvent>();
            for (int i = 0; i < events.Count; i++)
            {
                SpaceEvent e = events[i];
                if (e == null) continue;
                Data.events.Add(e);
                if (limit > 0 && Data.events.Count > limit)
                    Data.events.RemoveRange(0, Data.events.Count - limit);
                MaybeNotify(e);
                if (GalaxyCfg.SpaceDebugLog) GalaxyLog.Info("space event: " + e.type + " " + e.ownerName);
            }
            Version++;
            MarkDirty();
        }

        private static string TierName(int tier, bool english)
        {
            if (english)
            {
                switch (tier) { case 1: return "Sounding"; case 2: return "Satellite"; case 3: return "Orbital"; case 4: return "Interplanetary"; default: return "Not started"; }
            }
            switch (tier) { case 1: return "探空"; case 2: return "卫星"; case 3: return "轨道"; case 4: return "行星际"; default: return "未起步"; }
        }

        private static string PropulsionName(int level, bool english)
        {
            if (english)
            {
                switch (level) { case 1: return "Ion"; case 2: return "Nuclear fission"; case 3: return "Nuclear fusion"; default: return "Chemical"; }
            }
            switch (level) { case 1: return "离子推进"; case 2: return "核裂变推进"; case 3: return "核聚变推进"; default: return "化学推进"; }
        }

        private static void MaybeNotify(SpaceEvent e)
        {
            if (e == null || !GalaxyCfg.SpaceNotifications || GalaxyView.Active) return;
            try
            {
                if (GalaxyCompat.WorldfallActive()) return;
                bool english = GalaxyCfg.English;
                string name = e.ownerName ?? (english ? "A civilization" : "某文明");
                if(e.type=="LandingReady" || e.type=="Beachhead" || e.type=="Revolt" ||
                   e.type=="Independent" || e.type=="Autonomy" || e.type=="Succession"){
                    var dest=GalaxyRuntime.GetPlanet(e.targetPlanetId);
                    string label=dest==null?e.targetPlanetId:(english?dest.nameEn:dest.name);
                    string alert=e.type=="LandingReady"?(english?" · Expedition waiting at ":" · 远征军等待登陆 "):
                        e.type=="Beachhead"?(english?" · Beachhead established on ":" · 已建立登陆前哨 "):
                        e.type=="Revolt"?(english?" · Rebellion on ":" · 发起独立战争 "):
                        e.type=="Autonomy"?(english?" · Autonomy on ":" · 获得自治权 "):
                        (english?" · Independence on ":" · 宣布独立 ");
                    GalaxyMod.Tip(name+alert+label);
                    return;
                }
                if(e.type=="ColonyReady" || e.type=="Settled"){
                    var dest=GalaxyRuntime.GetPlanet(e.targetPlanetId);
                    string label=dest==null?e.targetPlanetId:(english?dest.nameEn:dest.name);
                    GalaxyMod.Tip(name+(e.type=="ColonyReady"?(english?" · Enter to settle: ":" · 等待登陆，请进入"):(english?" · Colony founded on ":" · 已建立殖民地："))+label);
                    return;
                }
                if (e.type == "TechUp" || e.type == "StageUp" ||
                    e.type == "TierUp" || e.type == "PropulsionUp" || e.type == "BaseBuilt" || e.type == "BaseLost")
                {
                    SpaceProgram p = FindProgram(e.ownerKey);
                    string text;
                    if (e.type == "TechUp")
                    {
                        text = english ? name + " researched " + SpaceTech.Name(e.detail, true)
                            : name + " 研究出" + SpaceTech.Name(e.detail, false);
                    }
                    else if (e.type == "StageUp")
                    {
                        int stage = p != null ? SpaceTech.Stage(p) : 0;
                        text = english ? name + " entered the " + SpaceTech.StageName(stage, true)
                            : name + " 进入" + SpaceTech.StageName(stage, false);
                    }
                    else if (e.type == "TierUp")
                    {
                        int tier = p != null ? p.tier : 0;
                        text = english ? name + " entered the " + TierName(tier, true) + " age"
                            : name + " 进入" + TierName(tier, false) + "时代";
                    }
                    else if (e.type == "PropulsionUp")
                    {
                        int level = p != null ? p.propulsionLevel : 0;
                        text = english ? name + " mastered " + PropulsionName(level, true)
                            : name + " 掌握" + PropulsionName(level, false);
                    }
                    else if (e.type == "BaseBuilt")
                    {
                        text = english ? name + " completed a space base" : name + " 建成航天基地";
                    }
                    else
                    {
                        text = english ? name + " lost its space base" : name + " 失去航天基地";
                    }
                    GalaxyMod.Tip(text);
                }
            }
            catch (Exception ex)
            {
                GalaxyLog.Warn("space notification failed: " + ex.Message);
            }
        }

        private static void TrySchedule(SpaceProgram p, PlanetData loaded, double now)
        {
            if (p == null || loaded == null || !p.active || SpaceTech.Stage(p) < 3) return;
            if (p.baseStatus != SpaceBaseStatus.Operational) return;
            if (SpaceRules.HasLaunching(Data, p.key)) return;
            string mission = null;
            if (p.tier >= 1 && !p.soundingDone)
            {
                mission = SpaceMission.Sounding;
            }
            else if (p.tier >= 3 && SpaceTech.Stage(p)>=4 &&
                     SpaceRules.CountActive(Data,p.key,SpacecraftKind.Fighter)<2 &&
                     World.world.kingdoms.get(p.kingdomId)?.hasEnemies()==true)
            {
                mission=SpacecraftKind.Fighter;
            }
            else if (p.tier >= 3 && !p.stationBuilt)
            {
                mission = SpaceMission.Station;
            }
            else if (p.tier >= 2 && now >= p.nextSatelliteClock &&
                     SpaceRules.CountActive(Data, p.key, SpacecraftKind.Satellite) < SpaceRules.MaxSatellites)
            {
                mission = SpaceMission.Satellite;
            }
            else if (p.tier >= 2 && loaded.id == "earth" && now >= p.nextProbeClock &&
                     SpaceRules.CountActive(Data, p.key, SpacecraftKind.Satellite) > 0 &&
                     !p.probed.Contains("moon"))
            {
                mission = SpaceMission.Probe;
            }
            else if (p.tier >= 3 && p.stationBuilt && loaded.id == "earth" &&
                     p.probed.Contains("moon") && !p.landed.Contains("moon") &&
                     now >= p.nextCrewedClock && !SpaceRules.HasActiveCrewed(Data, p.key))
            {
                mission = SpaceMission.Crewed;
            }
            else if(now>=p.nextCrewedClock && SpaceRules.ColonyTarget(Data,p,GalaxyRuntime.Save.planets,loaded)!=null)
                mission=SpacecraftKind.Colony;
            else if (p.tier >= 3 && p.stationBuilt && now >= p.nextProbeClock &&
                     SpaceRules.PickProbeTarget(Data, p, GalaxyRuntime.Save.planets, loaded) != null)
            {
                mission = SpaceMission.Probe;
            }
            else if (p.tier >= 3 && p.stationBuilt && p.propulsionLevel >= 1 && now >= p.nextCollectorClock &&
                     SpaceRules.PickCollectorTarget(Data, p, GalaxyRuntime.Save.planets, loaded) != null)
            {
                mission = SpaceMission.Collector;
            }
            else if (p.tier >= 4 && p.stationBuilt && p.probeCompleted && p.propulsionLevel >= 2 &&
                     now >= p.nextCrewedClock && !SpaceRules.HasActiveCrewed(Data, p.key) &&
                     SpaceRules.PickCrewedTarget(Data, p, GalaxyRuntime.Save.planets, loaded) != null)
            {
                mission = SpaceMission.Crewed;
            }
            if (mission == null) return;
            p.depot.waitingFuel = 0;
            p.pendingMission = mission;
            p.nextLaunchClock = now + (mission == SpaceMission.Sounding ? 3.0 : 5.0);
        }

        // Prefer the first missing link nationally over duplicate facilities in other cities.
        private static void TryStartIndustry(SpaceProgram p, Kingdom kingdom, string order)
        {
            string id = SpaceTechBuildings.AssetIdForOrder(order);
            BuildingAsset asset = AssetManager.buildings.get(id);
            if (asset == null) return;
            bool en = GalaxyCfg.English;
            string name = id == SpaceTechBuildings.PowerId ? (en ? "Power plant" : "发电厂") :
                id == SpaceTechBuildings.MillId ? (en ? "Mill" : "炼钢厂") : (en ? "Factory" : "机械厂");
            string hint = en ? "City busy" : "等待城市空闲";
            int lowest = int.MaxValue;
            for (int i = 0; i < kingdom.cities.Count; i++)
            {
                City city = kingdom.cities[i];
                if (city == null) continue;
                Building site = city.under_construction_building;
                if (site != null && site.asset != null && site.asset.id == id)
                {
                    p.industry.buildHint = name + (en ? " in construction" : "施工中");
                    return;
                }
            }
            for (int i = 0; i < kingdom.cities.Count; i++)
            {
                City city = kingdom.cities[i];
                if (city == null || city.under_construction_building != null) continue;
                if (!SpaceTechBuildings.CanBuild(order, city)) continue;
                if (!city.hasEnoughResourcesFor(asset.cost))
                {
                    int wood = Math.Max(0, asset.cost.wood - city.amount_wood);
                    int stone = Math.Max(0, asset.cost.stone - city.amount_stone);
                    int gold = Math.Max(0, asset.cost.gold - city.amount_gold);
                    if (wood + stone + gold < lowest)
                    {
                        lowest = wood + stone + gold;
                        hint = (en ? "Need" : "还缺") +
                            (wood > 0 ? (en ? " wood " : " 木材") + wood : "") +
                            (stone > 0 ? (en ? " stone " : " 石料") + stone : "") +
                            (gold > 0 ? (en ? " gold " : " 黄金") + gold : "");
                    }
                    continue;
                }
                Building started = CityBehBuild.tryToBuild(city, asset);
                // Layouts can skip empty lots inside populated zones. Try one zone per
                // cooldown, still using the vanilla placement check and paid construction.
                if (started == null && city.zones != null && city.zones.Count > 0)
                {
                    int index = (int)(Math.Floor(p.nextSpecialBuildClock / 4.0) % city.zones.Count);
                    TileZone zone = city.zones[index];
                    if (zone != null && zone.tiles != null)
                    {
                        for (int j = 0; j < zone.tiles.Length; j++)
                        {
                            WorldTile tile = zone.tiles[j];
                            if (tile == null || tile.zone_city != city || tile.building != null ||
                                !CityBehBuild.isGoodTileForBuilding(tile, asset, city)) continue;
                            if(asset.id==SpaceTechBuildings.FusionLabId)
                                tile=FusionLots.Choose(tile,city.zones,asset,city,false);
                            started = World.world.buildings.addBuilding(asset, tile);
                            if (started == null) continue;
                            city.under_construction_building = started;
                            started.setUnderConstruction();
                            city.spendResourcesForBuildingAsset(asset.cost);
                            break;
                        }
                    }
                }
                if (started != null)
                {
                    p.industry.buildHint = name + (en ? " in construction" : "施工中");
                    GalaxyLog.Info("industrial construction: " + id + " in " + city.name);
                    return;
                }
                lowest = 0;
                hint = en ? "Seeking land" : "正在寻找可用地块";
            }
            if (p.population < 15) hint = en ? "Needs 15 people" : "需至少15人";
            p.industry.buildHint = name + " · " + hint;
        }

        private static void TryNudgeSpecialBuildings(SpaceProgram p, double now)
        {
            if (p == null || !p.active || MapBox.instance == null || MapBox.instance.kingdoms == null) return;
            if (SpaceTech.Stage(p) < SpaceTech.Renaissance) return;
            if (now < p.nextSpecialBuildClock && p.nextSpecialBuildClock <= now + 4.0) return;
            p.nextSpecialBuildClock = now + 4.0;
            Kingdom kingdom = MapBox.instance.kingdoms.get(p.kingdomId);
            if (kingdom == null || !kingdom.isAlive() || kingdom.cities == null || kingdom.cities.Count == 0) return;
            try
            {
                string missing = SpaceTechBuildings.MissingIndustry(p);
                p.industry.buildHint = null;
                if (missing != null)
                {
                    TryStartIndustry(p, kingdom, missing);
                    return;
                }
                // Once basic industry is present, resume normal expansion.
                if (SpaceTech.Stage(p) >= 3 &&
                    p.baseStatus != SpaceBaseStatus.UnderConstruction &&
                    p.baseStatus != SpaceBaseStatus.Operational &&
                    !SpacePlot.HasActiveBasePlot(kingdom))
                {
                    BuildingAsset baseAsset = SpaceBaseBuilding.Asset;
                    if (baseAsset != null && SpaceBaseBuilding.EnsureRegistered())
                    {
                        for (int i = 0; i < kingdom.cities.Count; i++)
                        {
                            City city = kingdom.cities[i];
                            if (city == null || city.under_construction_building != null) continue;
                            if (!CanBuildBase(city)) continue;
                            Building building = CityBehBuild.tryToBuild(city, baseAsset);
                            if (building != null)
                            {
                                GalaxyLog.Info("space base construction started by " + city.name);
                                return;
                            }
                        }
                    }
                }

                // Research and industrial buildings use the same city construction queue.
                string[] orders =
                {
                    SpaceTechBuildings.ObservatoryOrder,
                    SpaceTechBuildings.ResearchInstituteOrder,
                    SpaceTechBuildings.PowerOrder,
                    SpaceTechBuildings.MillOrder,
                    SpaceTechBuildings.FactoryOrder,
                    SpaceTechBuildings.FusionLabOrder
                };
                string[] assets =
                {
                    SpaceTechBuildings.ObservatoryId,
                    SpaceTechBuildings.ResearchInstituteId,
                    SpaceTechBuildings.PowerId,
                    SpaceTechBuildings.MillId,
                    SpaceTechBuildings.FactoryId,
                    SpaceTechBuildings.FusionLabId
                };
                for (int j = 0; j < orders.Length; j++)
                {
                    BuildingAsset asset = AssetManager.buildings == null ? null : AssetManager.buildings.get(assets[j]);
                    if (asset == null) continue;
                    for (int i = 0; i < kingdom.cities.Count; i++)
                    {
                        City city = kingdom.cities[i];
                        if (city == null || city.under_construction_building != null) continue;
                        if (!SpaceTechBuildings.CanBuild(orders[j], city)) continue;
                        Building building = CityBehBuild.tryToBuild(city, asset);
                        if (building != null)
                        {
                            GalaxyLog.Info("tech building construction started: " + assets[j] + " in " + city.name);
                            return;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("special building nudge failed: " + e.Message);
            }
        }

        private static bool SelectPropulsion(SpaceProgram p, PlanetData home, PlanetData target,
            string mission, out int level, out int gasCost)
        {
            level = 0;
            gasCost = 0;
            if (mission == SpaceMission.Sounding) return true;
            for (int l = p.propulsionLevel; l >= 0; l--)
            {
                if(target!=null && StarAtlas.Crossing(home.id,target.id) && l<3)continue;
                if (mission == SpaceMission.Crewed && l < 2 &&
                    (l != 0 || !SpaceRules.LunarRoute(home, target))) continue;
                if (mission == SpaceMission.Collector && l < 1) continue;
                if (mission == SpaceMission.Probe && !SpaceRules.CanReachAtLevel(l, home, target)) continue;
                int cost = l == 3 ? (mission == SpaceMission.Crewed ? 2 : 1) : 0;
                if (cost > 0 && p.gasStockpile < cost) continue;
                level = l;
                gasCost = cost;
                return true;
            }
            return false;
        }

        private static bool SelectCrew(SpaceProgram p, PlanetData loaded, SpaceTuning tuning,
            out List<Actor> actors, out List<CrewMember> members, int countOverride = 0,bool colony=false)
        {
            actors = new List<Actor>();
            members = new List<CrewMember>();
            if (p == null || tuning == null) return false;
            City city = SpaceCrew.ResolveCity(p, p.baseCityId);
            if (city == null) return false;
            List<Actor> candidates = SpaceCrew.Eligible(city, p);
            if(colony)candidates.RemoveAll(a=>VehicleUnits.Identify(a)!=null || !a.isSapient());
            if (candidates.Count < SpaceRules.MinCrew) return false;
            long seed = GalaxyRuntime.Save == null ? 0 : GalaxyRuntime.Save.seed;
            candidates.Sort((a, b) =>
            {
                if (a == null) return b == null ? 0 : 1;
                if (b == null) return -1;
                int ha = unchecked((int)(a.id & 0x7fffffff));
                int hb = unchecked((int)(b.id & 0x7fffffff));
                double ra = SpaceRules.Random01(seed, p.key, ha, "crew", 0);
                double rb = SpaceRules.Random01(seed, p.key, hb, "crew", 0);
                int order = ra.CompareTo(rb);
                return order != 0 ? order : a.id.CompareTo(b.id);
            });
            int requested = countOverride > 0 ? countOverride : tuning.CrewCount;
            int want = Math.Max(SpaceRules.MinCrew, Math.Min(SpaceRules.MaxCrew, requested));
            want = Math.Min(want, candidates.Count);
            for (int i = 0; i < want; i++)
            {
                CrewMember m = SpaceCrew.Capture(candidates[i]);
                if (m == null) continue;
                actors.Add(candidates[i]);
                members.Add(m);
            }
            if (members.Count < SpaceRules.MinCrew)
            {
                actors.Clear();
                members.Clear();
                return false;
            }
            return true;
        }

        private static void TryLaunch(SpaceProgram p, PlanetData loaded, double now)
        {
            if (p == null || loaded == null || !p.active) return;
            if (p.baseStatus != SpaceBaseStatus.Operational) return;
            SpaceTuning tuning = Tuning();
            if (SpaceRules.ActiveCraftCount(Data) >= tuning.ObjectLimit)
            {
                p.nextLaunchClock = now + 60;
                return;
            }
            string mission = p.pendingMission;
            if (string.IsNullOrEmpty(mission)) return;
            if(mission!=SpacecraftKind.Fighter && FleetRules.Blockaded(Data,p)){
                p.nextLaunchClock=now+6;
                return;
            }
            if(mission==SpacecraftKind.Fighter && (p.tier<3 || SpaceTech.Stage(p)<4 ||
                World.world.kingdoms.get(p.kingdomId)?.hasEnemies()!=true))
            {
                p.pendingMission=null;
                MarkDirty();
                return;
            }
            bool colony=mission==SpacecraftKind.Colony;
            if(colony)mission=SpaceMission.Crewed;
            PlanetData target = loaded;
            if (mission == SpaceMission.Probe)
                target = SpaceRules.PickProbeTarget(Data, p, GalaxyRuntime.Save.planets, loaded);
            else if (mission == SpaceMission.Collector)
                target = SpaceRules.PickCollectorTarget(Data, p, GalaxyRuntime.Save.planets, loaded);
            else if (mission == SpaceMission.Crewed)
                target = colony?SpaceRules.ColonyTarget(Data,p,GalaxyRuntime.Save.planets,loaded):SpaceRules.PickCrewedTarget(Data, p, GalaxyRuntime.Save.planets, loaded);

            if (target == null)
            {
                p.pendingMission = null;
                if (mission == SpaceMission.Probe) p.nextProbeClock = now + 600;
                else if (mission == SpaceMission.Collector) p.nextCollectorClock = now + 360;
                else if (mission == SpaceMission.Crewed) p.nextCrewedClock = now + 900;
                MarkDirty();
                return;
            }
            if (SpaceTech.Stage(p) < 3 ||
                (mission == SpaceMission.Crewed && (!p.stationBuilt ||
                    (p.tier < 4 && !SpaceRules.LunarRoute(loaded, target)))) ||
                (mission == SpaceMission.Probe && p.tier < 3 && !SpaceRules.LunarRoute(loaded, target)))
            {
                p.pendingMission = null;
                return;
            }
            int fuelCost = LaunchDepot.Cost(colony?SpacecraftKind.Colony:mission, loaded, target);
            if (p.depot.rockets < 1 || p.depot.propellant < fuelCost)
            {
                p.depot.waitingFuel = fuelCost;
                p.nextLaunchClock = now + 3;
                return;
            }
            int propulsion;
            int gasCost;
            if (!SelectPropulsion(p, loaded, target, mission, out propulsion, out gasCost))
            {
                p.nextLaunchClock = now + 60;
                return;
            }
            List<Actor> crewActors = null;
            List<CrewMember> crewMembers = null;
            if (mission == SpaceMission.Crewed)
            {
                if (!SelectCrew(p, loaded, tuning, out crewActors, out crewMembers,colony?5:0,colony))
                {
                    p.pendingMission = null;
                    p.nextCrewedClock = now + 60;
                    return;
                }
            }

            int attempt = p.launchAttempts + 1;
            int oldParts = p.industry.parts;
            bool equipped = oldParts >= 2 && SpaceTech.Stage(p) >= 2;
            bool fail = SpaceRules.WillFail(GalaxyRuntime.Save.seed, p.key, attempt, mission,
                propulsion, tuning.FailureMultiplier * (equipped ? 0.75 : 1.0));
            string oldPending = p.pendingMission;
            double oldNext = p.nextLaunchClock;
            int oldAttempts = p.launchAttempts;
            double oldGas = p.gasStockpile;

            Spacecraft c = new Spacecraft();
            c.id = "sc" + Data.nextObjectId++;
            c.ownerKey = p.key;
            c.ownerName = p.name;
            c.ownerColorHex = p.colorHex;
            c.kind=colony?SpacecraftKind.Colony:mission;
            if(colony)c.colonyStage=SpaceTech.Stage(p);
            c.mission = c.kind;
            c.name = p.name + "-" + c.id;
            c.crewed = mission == SpaceMission.Crewed;
            if (crewMembers != null) c.crew.AddRange(crewMembers);
            c.homePlanetId = loaded.id;
            c.targetPlanetId = target.id;
            c.phase = SpacecraftPhase.Launching;
            c.launchClock = now;
            c.orbitInsertionClock = now + SpaceRules.LaunchAnimationSeconds;
            c.launchSucceeded = !fail;
            c.propulsionLevel = propulsion;
            c.launchBaseBuildingId = p.baseBuildingId;
            c.launchCityName = p.baseCityName;
            c.launchSite = p.baseTile;
            c.orbitRadius = mission == SpaceMission.Station ? 1.9 : (mission == SpaceMission.Satellite ? 1.45 : 1.55);
            c.orbitPeriod = mission == SpaceMission.Station ? 22 : (mission == SpaceMission.Satellite ? 12 : 16);
            if(c.kind==SpacecraftKind.Fighter) { c.orbitRadius=1.7; c.orbitPeriod=9; }
            long seed = GalaxyRuntime.Save.seed;
            c.orbitPhase = SpaceRules.Random01(seed, p.key, attempt, mission, 7) * Math.PI * 2.0;
            c.inclination = 10.0 + SpaceRules.Random01(seed, p.key, attempt, mission, 11) * 40.0;
            c.seed = unchecked((int)(SpaceRules.Random01(seed, p.key, attempt, mission, 13) * 1000000.0));
            double travel = (mission == SpaceMission.Probe || mission == SpaceMission.Collector || mission == SpaceMission.Crewed)
                ? SpaceRules.TransferYears(loaded, target, propulsion, mission == SpaceMission.Crewed) * 60.0 : 0.0;
            c.arriveClock = c.orbitInsertionClock + travel;
            if (mission == SpaceMission.Crewed && !colony) c.returnClock = c.arriveClock + travel;

            if (!p.depot.Spend(fuelCost)) return;
            p.depot.waitingFuel = 0;
            c.launchFuel = fuelCost;
            Data.craft.Add(c);
            if (equipped) p.industry.parts -= 2;
            p.launchAttempts = attempt;
            p.pendingMission = null;
            p.nextLaunchClock = -1;
            p.gasStockpile = Math.Max(0, p.gasStockpile - gasCost);
            MarkDirty();
            if (!SaveIfDirty(true))
            {
                Data.craft.Remove(c);
                p.launchAttempts = oldAttempts;
                p.pendingMission = oldPending;
                p.nextLaunchClock = oldNext;
                p.gasStockpile = oldGas;
                p.industry.parts = oldParts;
                p.depot.Refund(fuelCost);
                MarkDirty();
                return;
            }
            if (mission == SpaceMission.Crewed && crewActors != null)
            {
                bool detachOk = true;
                for (int i = 0; i < crewActors.Count; i++)
                {
                    if (!SpaceCrew.Detach(crewActors[i])) { detachOk = false; break; }
                }
                if (!detachOk)
                {
                    // Roll back crew already removed and the launch record.
                    for (int i = 0; i < c.crew.Count; i++)
                    {
                        CrewMember m = c.crew[i];
                        if (m == null || SpaceCrew.IsOnMap(m.actorId)) continue;
                        string detail;
                        SpaceCrew.Restore(m, p, out detail);
                    }
                    Data.craft.Remove(c);
                    p.launchAttempts = oldAttempts;
                    p.pendingMission = oldPending;
                    p.nextLaunchClock = oldNext;
                    p.gasStockpile = oldGas;
                    p.industry.parts = oldParts;
                    p.depot.Refund(fuelCost);
                    MarkDirty();
                    SaveIfDirty(true);
                    return;
                }
            }
            List<SpaceEvent> produced = new List<SpaceEvent>();
            SpaceEvent start = SpaceRules.MakeEvent(now, "LaunchStart", p, c, target.id);
            SpaceRules.AddEvent(produced, tuning.EventLogLimit, start);
            PublishEvents(produced, tuning);
            SpaceMapFx.PlayLaunch(c);
            GalaxyLog.Info("space launch start: " + p.name + " mission=" + mission + " craft=" + c.id +
                " propulsion=" + propulsion + " fail=" + fail);
        }

        private static bool RestoreCraftCrew(Spacecraft c, SpaceProgram p, PlanetData loaded,
            List<SpaceEvent> produced, SpaceTuning tuning)
        {
            if (c == null || c.crew == null || c.crew.Count == 0) return true;
            if (loaded == null || loaded.id != c.homePlanetId) return false;
            for (int i = c.crew.Count - 1; i >= 0; i--)
            {
                CrewMember m = c.crew[i];
                if (m == null) { c.crew.RemoveAt(i); continue; }
                if (SpaceCrew.IsOnMap(m.actorId))
                {
                    c.crew.RemoveAt(i);
                    continue;
                }
                string detail;
                if (SpaceCrew.Restore(m, p, out detail))
                {
                    c.crew.RemoveAt(i);
                }
                else
                {
                    GalaxyLog.Warn("crew restore failed for " + m.name + ": " + detail);
                    SpaceEvent lost = SpaceRules.MakeEvent(loaded != null ? MapBox.instance.map_stats.world_time : 0,
                        "CrewLost", p, c, c.targetPlanetId);
                    SpaceRules.AddEvent(produced, tuning.EventLogLimit, lost);
                    c.crew.RemoveAt(i);
                }
            }
            if (c.crew.Count == 0)
            {
                c.crewRestored = true;
                return true;
            }
            return false;
        }

        private static void ReconcileCrew(PlanetData loaded, List<SpaceEvent> produced)
        {
            if (Data == null || loaded == null) return;
            for (int i = 0; i < Data.craft.Count; i++)
            {
                Spacecraft c = Data.craft[i];
                if (c == null || c.homePlanetId != loaded.id || c.crew == null || c.crew.Count == 0) continue;
                if (c.phase == SpacecraftPhase.Returned) continue;
                for (int j = c.crew.Count - 1; j >= 0; j--)
                {
                    CrewMember m = c.crew[j];
                    if (m == null) { c.crew.RemoveAt(j); continue; }
                    if (!SpaceCrew.IsOnMap(m.actorId)) continue;
                    Actor duplicate = World.world.units.get(m.actorId);
                    if (duplicate != null) SpaceCrew.Detach(duplicate);
                }
            }
        }

        private static void ProcessCrafts(double clock, PlanetData loaded)
        {
            if (Data == null) return;
            SpaceTuning tuning = Tuning();
            List<SpaceEvent> produced = new List<SpaceEvent>();
            double worldTime = MapBox.instance != null && MapBox.instance.map_stats != null
                ? MapBox.instance.map_stats.world_time : clock;
            double now = Math.Max(clock, worldTime);
            for (int i = Data.craft.Count - 1; i >= 0; i--)
            {
                if (i >= Data.craft.Count) continue;
                Spacecraft c = Data.craft[i];
                if (c == null) { Data.craft.RemoveAt(i); continue; }
                if (c.phase == SpacecraftPhase.Derelict && (c.crew == null || c.crew.Count == 0))
                {
                    if (c.serviceUntil <= 0) { c.serviceUntil = now + SpaceRules.SecondsPerYear; MarkDirty(); }
                    if (now >= c.serviceUntil) { Data.craft.RemoveAt(i); MarkDirty(); }
                    continue;
                }
                if(c.frontierShip && c.phase!=SpacecraftPhase.Returning && c.phase!=SpacecraftPhase.Returned &&
                   c.phase!=SpacecraftPhase.Derelict)continue;
                if(c.kind==SpacecraftKind.Colony && c.launchSucceeded &&
                    (c.phase==SpacecraftPhase.InOrbit || (c.phase==SpacecraftPhase.Transfer && now>=c.arriveClock) ||
                     (c.phase==SpacecraftPhase.Returned && c.crewRestored))){
                    var origin=FindProgram(c.ownerKey);
                    if(c.phase==SpacecraftPhase.Transfer){
                        c.phase=SpacecraftPhase.InOrbit;
                        SpaceRules.AddEvent(produced,tuning.EventLogLimit,SpaceRules.MakeEvent(now,"ColonyReady",origin,c,c.targetPlanetId));
                        MarkDirty();
                    }
                    if(loaded!=null && loaded.id==c.targetPlanetId && c.nextLanding<=worldTime){
                        c.nextLanding=worldTime+10;
                        if(Colonization.Land(c,loaded)){
                            if(!c.crewRestored)SpaceRules.AddEvent(produced,tuning.EventLogLimit,SpaceRules.MakeEvent(now,"Settled",origin,c,c.targetPlanetId));
                            c.crewRestored=true;
                            c.phase=SpacecraftPhase.Returned;
                            c.nextLanding=double.MaxValue;
                            MarkDirty();
                        }
                    }
                    continue;
                }
                SpaceProgram p = FindProgram(c.ownerKey);
                if ((p == null || !p.active) && !(c.kind==SpacecraftKind.Colony && c.phase==SpacecraftPhase.Transfer))
                {
                    if (c.phase != SpacecraftPhase.Derelict)
                    {
                        if (!c.crewRestored && c.crew != null && c.crew.Count > 0)
                        {
                            SpaceEvent lost = SpaceRules.MakeEvent(now, "CrewLost", p, c, c.targetPlanetId);
                            SpaceRules.AddEvent(produced, tuning.EventLogLimit, lost);
                            c.crew.Clear();
                        }
                        c.serviceUntil = 0; c.phase = SpacecraftPhase.Derelict;
                        MarkDirty();
                    }
                    continue;
                }
                string service = CraftLife.Update(c, p, now);
                if (service != null)
                {
                    MarkDirty();
                    if (service != "Commissioned")
                    {
                        SpaceEvent record = SpaceRules.MakeEvent(now, service, p, c, c.targetPlanetId);
                        record.detail = c.name;
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, record);
                    }
                    if (service == "Retired")
                    {
                        Data.craft.RemoveAt(i);
                        if (c.kind == SpacecraftKind.Station)
                            p.stationBuilt = SpaceRules.CountActive(Data, p.key, SpacecraftKind.Station) > 0;
                        continue;
                    }
                }
                if (c.phase == SpacecraftPhase.Launching && now >= c.orbitInsertionClock)
                {
                    if (!c.launchSucceeded)
                    {
                        SpaceEvent failed = SpaceRules.MakeEvent(now, "LaunchFailed", p, c, c.targetPlanetId);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, failed);
                        p.pendingMission = c.mission;
                        p.nextLaunchClock = now + 60;
                        if (c.crewed && c.crew != null && c.crew.Count > 0)
                        {
                            if (loaded != null && loaded.id == c.homePlanetId)
                            {
                                RestoreCraftCrew(c, p, loaded, produced, tuning);
                                c.phase = SpacecraftPhase.Returned;
                                if (c.crewRestored)
                                {
                                    SpaceEvent returned = SpaceRules.MakeEvent(now, "CrewReturned", p, c, c.targetPlanetId);
                                    SpaceRules.AddEvent(produced, tuning.EventLogLimit, returned);
                                }
                            }
                            else
                            {
                                c.phase = SpacecraftPhase.Returned;
                                c.crewRestored = false;
                            }
                        }
                        else
                        {
                            Data.craft.RemoveAt(i);
                        }
                        MarkDirty();
                        continue;
                    }
                    p.launchSuccesses++;
                    if (c.kind == SpacecraftKind.Sounding)
                    {
                        p.soundingDone = true;
                        SpaceEvent inserted = SpaceRules.MakeEvent(now, "OrbitInserted", p, c, c.targetPlanetId);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, inserted);
                        Data.craft.RemoveAt(i);
                        MarkDirty();
                        continue;
                    }
                    c.phase = SpacecraftKind.Local(c.kind)
                        ? SpacecraftPhase.InOrbit : SpacecraftPhase.Transfer;
                    if (c.kind == SpacecraftKind.Station) p.stationBuilt = true;
                    if (c.kind == SpacecraftKind.Satellite) p.nextSatelliteClock = now + 8 * 60;
                    else if (c.kind == SpacecraftKind.Probe) p.nextProbeClock = now + 10 * 60;
                    else if (c.kind == SpacecraftKind.Collector) p.nextCollectorClock = now + 6 * 60;
                    else if (c.kind == SpacecraftKind.Crewed || c.kind==SpacecraftKind.Colony) p.nextCrewedClock = now + 15 * 60;
                    SpaceEvent e2 = SpaceRules.MakeEvent(now, "OrbitInserted", p, c, c.targetPlanetId);
                    SpaceRules.AddEvent(produced, tuning.EventLogLimit, e2);
                    MarkDirty();
                    continue;
                }
                if (c.phase == SpacecraftPhase.Transfer && now >= c.arriveClock)
                {
                    if (c.kind == SpacecraftKind.Probe)
                    {
                        c.phase = SpacecraftPhase.InOrbit;
                        p.probeCompleted = true;
                        if (p.probed != null && !p.probed.Contains(c.targetPlanetId)) p.probed.Add(c.targetPlanetId);
                        SpaceEvent arrive = SpaceRules.MakeEvent(now, "Arrive", p, c, c.targetPlanetId);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, arrive);
                    }
                    else if (c.kind == SpacecraftKind.Collector)
                    {
                        c.phase = SpacecraftPhase.Collecting;
                        SpaceEvent arrive = SpaceRules.MakeEvent(now, "Arrive", p, c, c.targetPlanetId);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, arrive);
                    }
                    else if (c.kind == SpacecraftKind.Crewed)
                    {
                        if (p.landed != null && p.probed != null && p.probed.Contains(c.targetPlanetId) &&
                            !p.landed.Contains(c.targetPlanetId))
                        {
                            p.landed.Add(c.targetPlanetId);
                            LandingBeacon beacon = new LandingBeacon();
                            beacon.id = "lb" + Data.nextObjectId++;
                            beacon.ownerKey = p.key;
                            beacon.ownerName = p.name;
                            beacon.ownerColorHex = p.colorHex;
                            beacon.planetId = c.targetPlanetId;
                            beacon.missionName = c.name;
                            beacon.clock = now;
                            beacon.siteSeed = c.seed;
                            Data.beacons.Add(beacon);
                            SpaceEvent landed = SpaceRules.MakeEvent(now, "Landed", p, c, c.targetPlanetId);
                            SpaceRules.AddEvent(produced, tuning.EventLogLimit, landed);
                        }
                        c.phase = SpacecraftPhase.Returning;
                        if (c.returnClock <= 0) c.returnClock = now + Math.Max(1, now - c.orbitInsertionClock);
                    }
                    MarkDirty();
                    continue;
                }
                if (c.phase == SpacecraftPhase.Returning && now >= c.returnClock)
                {
                    c.phase = SpacecraftPhase.Returned;
                    if (loaded != null && loaded.id == c.homePlanetId)
                    {
                        if (RestoreCraftCrew(c, p, loaded, produced, tuning))
                        {
                            SpaceEvent returned = SpaceRules.MakeEvent(now, "CrewReturned", p, c, c.targetPlanetId);
                            SpaceRules.AddEvent(produced, tuning.EventLogLimit, returned);
                        }
                    }
                    MarkDirty();
                    continue;
                }
                if (c.phase == SpacecraftPhase.Returned && !c.crewRestored && loaded != null && loaded.id == c.homePlanetId)
                {
                    if (RestoreCraftCrew(c, p, loaded, produced, tuning))
                    {
                        SpaceEvent returned = SpaceRules.MakeEvent(now, "CrewReturned", p, c, c.targetPlanetId);
                        SpaceRules.AddEvent(produced, tuning.EventLogLimit, returned);
                    }
                    MarkDirty();
                }
            }
            ReconcileCrew(loaded, produced);
            PublishEvents(produced, tuning);
        }

        public static bool CanBuildBase(City city)
        {
            if (city == null || city.kingdom == null || city.kingdom.wild) return false;
            if (!Enabled || Data == null || GalaxyRuntime.LoadedPlanetId == null) return false;
            string key = GalaxyRuntime.LoadedPlanetId + ":" + city.kingdom.id;
            SpaceProgram p = FindProgram(key);
            if (p == null || !p.active || SpaceTech.Stage(p) < 3) return false;
            try
            {
                List<Building> buildings = World.world.buildings.getSimpleList();
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b == null || !b.isAlive() || !SpaceBaseBuilding.IsSpaceBase(b)) continue;
                    if (b.kingdom == null || b.kingdom.id != city.kingdom.id) continue;
                    if (b.isUnderConstruction() || (b.isUsable() && !b.isAbandoned())) return false;
                }
            }
            catch (Exception)
            {
                return false;
            }
            return true;
        }

        private static double NowClock()
        {
            double clock = GalaxyRuntime.Save == null ? 0 : GalaxyRuntime.Save.galaxyClock;
            double world = CurrentWorldTime();
            return Math.Max(clock, world);
        }

        public static SpaceProgram EnsureProgramForKingdom(Kingdom kingdom)
        {
            if (Data == null || kingdom == null || !kingdom.isAlive() || kingdom.wild) return null;
            PlanetData loaded = GalaxyRuntime.LoadedPlanet;
            if (loaded == null) return null;
            SpaceProgram p = FindOrCreateProgram(loaded, kingdom);
            if (!p.active)
            {
                p.active = true;
                p.archiveReason = null;
            }
            p.name = kingdom.name;
            p.colorHex = ColorOf(kingdom);
            p.population = Math.Max(0, kingdom.getPopulationPeople());
            p.cities = kingdom.cities == null ? 0 : kingdom.cities.Count;
            MarkDirty();
            return p;
        }

        public static void RefreshNow()
        {
            if (Data == null) return;
            PlanetData loaded = GalaxyRuntime.LoadedPlanet;
            if (loaded == null) return;
            try
            {
                double world = CurrentWorldTime();
                double clock = GalaxyRuntime.Save == null ? world : GalaxyRuntime.Save.galaxyClock;
                Survey(loaded, clock, world);
                Version++;
                MarkDirty();
            }
            catch (Exception e)
            {
                GalaxyLog.Warn("space refresh failed: " + e.Message);
            }
        }

        public static bool SetTierForKingdom(Kingdom kingdom, int tier)
        {
            SpaceProgram p = EnsureProgramForKingdom(kingdom);
            if (p == null) return false;
            if (SpaceTech.Stage(p) < SpaceTech.Renaissance) return false;
            p.tier = Math.Max(0, Math.Min(4, tier));
            SpaceTech.SetStage(p, SpaceTech.StageForTier(p.tier));
            p.research = 0;
            p.pendingMission = null;
            p.nextLaunchClock = -1;
            Version++;
            MarkDirty();
            SaveIfDirty(true);
            return true;
        }

        public static bool SetCivilizationStageForKingdom(Kingdom kingdom, int stage)
        {
            SpaceProgram p = EnsureProgramForKingdom(kingdom);
            if (p == null) return false;
            stage = Math.Max(SpaceTech.Ancient, Math.Min(SpaceTech.MaxStage, stage));
            if (stage >= SpaceTech.Renaissance && SpaceTech.Stage(p) < SpaceTech.Renaissance)
            {
                if (SpaceTech.Stage(p) != SpaceTech.Medieval || stage != SpaceTech.Renaissance) return false;
                CivicDevelopment.Survey(p, kingdom);
                if (!SpaceTech.CityComplete(p)) return false;
            }
            SpaceTech.SetStage(p, stage);
            p.tier = SpaceTech.MinTierForStage(stage);
            p.research = 0;
            p.techProgress = 0;
            p.researchTech = null;
            p.pendingMission = null;
            p.nextLaunchClock = -1;
            Version++;
            MarkDirty();
            SaveIfDirty(true);
            return true;
        }

        public static bool SetPropulsionForKingdom(Kingdom kingdom, int level)
        {
            SpaceProgram p = EnsureProgramForKingdom(kingdom);
            if (p == null) return false;
            p.propulsionLevel = Math.Max(0, Math.Min(3, level));
            p.propulsionResearch = 0;
            Version++;
            MarkDirty();
            SaveIfDirty(true);
            return true;
        }

        public static bool TryPlaceSpaceBase(Kingdom kingdom, WorldTile tile, out string error)
        {
            error = null;
            if (Data == null || UnsupportedSchema)
            {
                error = "航天数据未加载";
                return false;
            }
            if (kingdom == null || !kingdom.isAlive() || kingdom.wild)
            {
                error = "请选择有效国家";
                return false;
            }
            if (tile == null)
            {
                error = "没有选中地块";
                return false;
            }
            if (GalaxyView.Active)
            {
                error = "请先返回星球地表";
                return false;
            }
            SpaceProgram program = EnsureProgramForKingdom(kingdom);
            if (program == null)
            {
                error = "无法建立国家航天档案";
                return false;
            }
            if (SpaceTech.Stage(program) < 3)
            {
                error = "需要先完成航天工程（现代科技阶段）";
                return false;
            }
            try
            {
                if (!SpaceBaseBuilding.EnsureRegistered() || SpaceBaseBuilding.Asset == null)
                {
                    error = "航天基地资产未注册";
                    return false;
                }
                if (!World.world.buildings.canBuildFrom(tile, SpaceBaseBuilding.Asset, null))
                {
                    error = "需要 5×5 可用陆地";
                    return false;
                }
                Building building = World.world.buildings.addBuilding(SpaceBaseBuilding.Asset, tile);
                if (building == null)
                {
                    error = "放置失败";
                    return false;
                }
                building.setKingdom(kingdom);
                try { World.world.buildings.checkContainer(); } catch (Exception) { }
                RefreshNow();
                Version++;
                MarkDirty();
                SaveIfDirty(true);
                GalaxyLog.Info("manual space base placed: " + building.id + " kingdom=" + kingdom.id);
                return true;
            }
            catch (Exception e)
            {
                error = "放置异常";
                GalaxyLog.Warn("manual base placement failed: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// Completes the king's "build a space base" plot. Unlike the manual
        /// console placement this picks a valid tile inside one of the kingdom's
        /// cities, then creates the real finished base building and lets the
        /// normal survey/persistence path record it.
        /// </summary>
        public static bool BuildSpaceBaseFromPlot(Actor author, out string error)
        {
            error = null;
            if (author == null || author.kingdom == null || !author.kingdom.isAlive())
            {
                error = "谋划发起者无效";
                return false;
            }
            Kingdom kingdom = author.kingdom;
            SpaceProgram p = EnsureProgramForKingdom(kingdom);
            if (p == null || SpaceTech.Stage(p) < 3)
            {
                error = "需要先完成航天工程";
                return false;
            }
            if (p.baseStatus == SpaceBaseStatus.UnderConstruction ||
                p.baseStatus == SpaceBaseStatus.Operational)
            {
                error = "王国已经有航天基地";
                return false;
            }
            if (!SpaceBaseBuilding.EnsureRegistered() || SpaceBaseBuilding.Asset == null)
            {
                error = "航天基地资产未注册";
                return false;
            }
            BuildingAsset baseAsset = SpaceBaseBuilding.Asset;
            try
            {
                City preferred = author.city;
                if (preferred != null)
                {
                    if (TryBuildPlotBaseInCity(preferred, baseAsset, out error)) return true;
                }
                if (kingdom.cities != null)
                {
                    for (int i = 0; i < kingdom.cities.Count; i++)
                    {
                        City city = kingdom.cities[i];
                        if (city == null || city == preferred) continue;
                        if (TryBuildPlotBaseInCity(city, baseAsset, out error)) return true;
                    }
                }
                // A city may be small while the kingdom owns useful land near
                // it; make a final pass over kingdom-owned city tiles.
                if (MapBox.instance != null && MapBox.instance.tiles_list != null)
                {
                    WorldTile[] tiles = MapBox.instance.tiles_list;
                    for (int i = 0; i < tiles.Length; i++)
                    {
                        WorldTile tile = tiles[i];
                        if (tile == null || tile.Type == null || !tile.Type.ground) continue;
                        City city = tile.zone_city;
                        if (city == null || city.kingdom != kingdom) continue;
                        if (!World.world.buildings.canBuildFrom(tile, baseAsset, city)) continue;
                        if (PlacePlotBase(kingdom, city, baseAsset, tile, out error)) return true;
                    }
                }
                error = "没有可用陆地放置航天基地";
                return false;
            }
            catch (Exception e)
            {
                error = "基地谋划施工异常";
                GalaxyLog.Warn("plot base placement failed: " + e.Message);
                return false;
            }
        }

        private static bool TryBuildPlotBaseInCity(City city, BuildingAsset baseAsset, out string error)
        {
            error = null;
            if (city == null || city.zones == null) return false;
            for (int i = 0; i < city.zones.Count; i++)
            {
                TileZone zone = city.zones[i];
                if (zone == null || zone.tiles == null) continue;
                for (int j = 0; j < zone.tiles.Length; j++)
                {
                    WorldTile tile = zone.tiles[j];
                    if (tile == null || tile.Type == null || !tile.Type.ground) continue;
                    if (!World.world.buildings.canBuildFrom(tile, baseAsset, city)) continue;
                    if (PlacePlotBase(city.kingdom, city, baseAsset, tile, out error)) return true;
                }
            }
            return false;
        }

        private static bool PlacePlotBase(Kingdom kingdom, City city, BuildingAsset baseAsset,
            WorldTile tile, out string error)
        {
            error = null;
            try
            {
                Building building = World.world.buildings.addBuilding(baseAsset, tile);
                if (building == null)
                {
                    error = "基地放置失败";
                    return false;
                }
                building.setKingdom(kingdom);
                RefreshNow();
                Version++;
                MarkDirty();
                SaveIfDirty(true);
                GalaxyLog.Info("space base built by plot: " + building.id + " city=" + city.name);
                return true;
            }
            catch (Exception e)
            {
                error = "基地放置异常";
                GalaxyLog.Warn("plot base placement failed: " + e.Message);
                return false;
            }
        }

        public static bool TryAddManualCraft(Kingdom kingdom, string kind, string targetId,
            int propulsionLevel, int crewCount, out string error)
        {
            error = null;
            if (Data == null || GalaxyRuntime.Save == null || UnsupportedSchema)
            {
                error = "航天数据未加载";
                return false;
            }
            PlanetData loaded = GalaxyRuntime.LoadedPlanet;
            if (loaded == null)
            {
                error = "没有加载的星球";
                return false;
            }
            SpaceProgram p = EnsureProgramForKingdom(kingdom);
            if (p == null)
            {
                error = "请选择有效国家";
                return false;
            }
            if(kind!=SpacecraftKind.Fighter && FleetRules.Blockaded(Data,p)){
                error=FrontierText.Reason("blockade");return false;
            }
            bool colony=kind==SpacecraftKind.Colony;
            if(colony && SpaceTech.Stage(p)<4){error="殖民船需要轨道时代";return false;}
            if (!SpacecraftKind.Weapon(kind) && SpaceTech.Stage(p) < 3)
            {
                error = "需要先完成航天工程（现代科技阶段）";
                return false;
            }
            if (!SpacecraftKind.Local(kind) &&
                kind != SpacecraftKind.Probe && kind != SpacecraftKind.Collector &&
                kind != SpacecraftKind.Crewed && !colony)
            {
                error = "不支持的飞船类型";
                return false;
            }
            SpaceTuning tuning = Tuning();
            if (SpaceRules.ActiveCraftCount(Data) >= tuning.ObjectLimit)
            {
                error = "航天器数量已达上限";
                return false;
            }
            PlanetData target = loaded;
            if (kind == SpacecraftKind.Probe || kind == SpacecraftKind.Collector || kind == SpacecraftKind.Crewed || colony)
            {
                target = SpaceRules.FindPlanet(GalaxyRuntime.Save.planets, targetId);
                if (target == null || target.id == loaded.id)
                {
                    error = "目标无效";
                    return false;
                }
                if (kind == SpacecraftKind.Collector && !SpaceRules.IsGasOrIce(target))
                {
                    error = "采集器需要巨行星目标";
                    return false;
                }
                if ((kind == SpacecraftKind.Crewed || colony) && !SpaceRules.IsLandable(target))
                {
                    error = "载人任务需要陆地行星目标";
                    return false;
                }
            }
            if(StarAtlas.Crossing(loaded.id,target.id) && (p.propulsionLevel<3 || propulsionLevel<3))
            { error=GalaxyCfg.English?"Interstellar travel requires fusion drive":"跨恒星系航行需要已解锁并选用聚变推进";return false; }
            if(colony && SpaceRules.HasColony(Data,p.key,target.id)){error="该国已有殖民船或殖民地";return false;}
            List<Actor> crewActors = null;
            List<CrewMember> crewMembers = null;
            if (kind == SpacecraftKind.Crewed || colony)
            {
                if (!SelectCrew(p, loaded, tuning, out crewActors, out crewMembers,
                        Math.Max(SpaceRules.MinCrew, Math.Min(SpaceRules.MaxCrew, crewCount)),colony))
                {
                    error = "船员不足（至少 2 名可用成年居民）";
                    return false;
                }
            }
            double now = NowClock();
            Spacecraft c = new Spacecraft();
            c.id = "sc" + Data.nextObjectId++;
            c.ownerKey = p.key;
            c.ownerName = p.name;
            c.ownerColorHex = p.colorHex;
            c.kind = kind;
            c.mission = kind;
            c.name = p.name + "-" + c.id;
            c.crewed = kind == SpacecraftKind.Crewed || colony;
            if(colony)c.colonyStage=SpaceTech.Stage(p);
            if (crewMembers != null) c.crew.AddRange(crewMembers);
            c.homePlanetId = loaded.id;
            c.targetPlanetId = target.id;
            c.launchClock = now;
            c.orbitInsertionClock = now;
            c.propulsionLevel = Math.Max(0, Math.Min(3, propulsionLevel));
            c.launchBaseBuildingId = p.baseBuildingId;
            c.launchCityName = p.baseCityName;
            c.launchSite = p.baseTile;
            c.orbitRadius = kind == SpacecraftKind.Station ? 1.9 : (kind == SpacecraftKind.Satellite ? 1.45 : 1.55);
            c.orbitPeriod = kind == SpacecraftKind.Station ? 22 : (kind == SpacecraftKind.Satellite ? 12 : 16);
            long seed = GalaxyRuntime.Save.seed;
            int salt = unchecked((int)(now * 1000.0)) ^ (int)kingdom.id ^ (int)Data.nextObjectId;
            if(kind==SpacecraftKind.Fighter) { c.orbitRadius=1.7; c.orbitPeriod=9; }
            if(SpacecraftKind.Weapon(kind)){
                c.orbitRadius=kind==SpacecraftKind.Cannon?1.62:1.76;
                c.orbitPeriod=kind==SpacecraftKind.Cannon?15:18;
            }
            c.orbitPhase = SpaceRules.Random01(seed, p.key, salt, "manual", 7) * Math.PI * 2.0;
            c.inclination = 10.0 + SpaceRules.Random01(seed, p.key, salt, "manual", 11) * 40.0;
            c.seed = unchecked((int)(SpaceRules.Random01(seed, p.key, salt, "manual", 13) * 1000000.0));
            if (SpacecraftKind.Local(kind))
            {
                c.phase = SpacecraftPhase.InOrbit;
                c.arriveClock = now;
                if (kind == SpacecraftKind.Station) p.stationBuilt = true;
            }
            else
            {
                c.phase = SpacecraftPhase.Transfer;
                double travel = SpaceRules.TransferYears(loaded, target, c.propulsionLevel, c.crewed) * 60.0;
                c.arriveClock = now + travel;
                if (kind == SpacecraftKind.Crewed)
                {
                    c.returnClock = c.arriveClock + travel;
                    if (p.probed != null && !p.probed.Contains(target.id)) p.probed.Add(target.id);
                }
            }
            Data.craft.Add(c);
            MarkDirty();
            if (!SaveIfDirty(true))
            {
                Data.craft.Remove(c);
                error = "航天旁路保存失败（galaxy.space.json）" +
                    (string.IsNullOrEmpty(LastSaveError) ? "" : ": " + LastSaveError);
                return false;
            }
            if ((kind == SpacecraftKind.Crewed || colony) && crewActors != null)
            {
                bool ok = true;
                for (int i = 0; i < crewActors.Count; i++)
                    if (!SpaceCrew.Detach(crewActors[i])) { ok = false; break; }
                if (!ok)
                {
                    for (int i = 0; i < c.crew.Count; i++)
                    {
                        CrewMember m = c.crew[i];
                        if (m != null && !SpaceCrew.IsOnMap(m.actorId))
                        {
                            string detail;
                            SpaceCrew.Restore(m, p, out detail);
                        }
                    }
                    Data.craft.Remove(c);
                    error = "船员移出失败";
                    SaveIfDirty(true);
                    return false;
                }
            }
            Version++;
            MarkDirty();
            SaveIfDirty(true);
            try { SpaceMapFx.PlayLaunch(c); } catch (Exception) { }
            GalaxyLog.Info("manual craft added: " + c.id + " kind=" + kind + " target=" + target.id);
            return true;
        }

        public static bool TryConfigureCraft(string craftId, string targetId, string phase,
            int propulsionLevel, out string error)
        {
            error = null;
            if (Data == null || string.IsNullOrEmpty(craftId))
            {
                error = "未选中飞船";
                return false;
            }
            Spacecraft c = null;
            for (int i = 0; i < Data.craft.Count; i++)
                if (Data.craft[i] != null && Data.craft[i].id == craftId) { c = Data.craft[i]; break; }
            if (c == null)
            {
                error = "飞船不存在";
                return false;
            }
            if(c.frontierShip){error=GalaxyCfg.English?"Use Fleet Command for this ship":"请通过星际指挥管理这艘飞船";return false;}
            if(c.kind==SpacecraftKind.Colony){error="殖民船为单程任务，出发后无法改航";return false;}
            PlanetData home = SpaceRules.FindPlanet(GalaxyRuntime.Save == null ? null : GalaxyRuntime.Save.planets, c.homePlanetId);
            if (home == null) home = GalaxyRuntime.LoadedPlanet;
            if (home == null)
            {
                error = "母星不存在";
                return false;
            }
            PlanetData target = home;
            if (c.kind == SpacecraftKind.Probe || c.kind == SpacecraftKind.Collector || c.kind == SpacecraftKind.Crewed)
            {
                target = SpaceRules.FindPlanet(GalaxyRuntime.Save.planets, targetId);
                if (target == null || target.id == home.id)
                {
                    error = "目标无效";
                    return false;
                }
                if (c.kind == SpacecraftKind.Collector && !SpaceRules.IsGasOrIce(target))
                {
                    error = "采集器需要巨行星目标";
                    return false;
                }
                if (c.kind == SpacecraftKind.Crewed && !SpaceRules.IsLandable(target))
                {
                    error = "载人任务需要陆地行星目标";
                    return false;
                }
            }
            string validPhase = phase;
            if (SpacecraftKind.Local(c.kind))
                validPhase = SpacecraftPhase.InOrbit;
            else if (c.kind == SpacecraftKind.Probe &&
                     phase != SpacecraftPhase.Transfer && phase != SpacecraftPhase.InOrbit)
                validPhase = SpacecraftPhase.Transfer;
            else if (c.kind == SpacecraftKind.Collector &&
                     phase != SpacecraftPhase.Transfer && phase != SpacecraftPhase.Collecting)
                validPhase = SpacecraftPhase.Collecting;
            else if (c.kind == SpacecraftKind.Crewed &&
                     phase != SpacecraftPhase.Transfer && phase != SpacecraftPhase.Returning)
                validPhase = SpacecraftPhase.Transfer;
            c.targetPlanetId = target.id;
            c.phase = validPhase;
            c.propulsionLevel = Math.Max(0, Math.Min(3, propulsionLevel));
            c.launchSucceeded = true;
            double now = NowClock();
            double travel = SpaceRules.TransferYears(home, target, c.propulsionLevel, c.crewed) * 60.0;
            if (validPhase == SpacecraftPhase.Transfer)
            {
                c.orbitInsertionClock = now;
                c.arriveClock = now + travel;
                if (c.crewed)
                {
                    c.returnClock = c.arriveClock + travel;
                    SpaceProgram p = FindProgram(c.ownerKey);
                    if (p != null && p.probed != null && !p.probed.Contains(target.id)) p.probed.Add(target.id);
                }
            }
            else if (validPhase == SpacecraftPhase.Returning)
            {
                c.arriveClock = now;
                c.returnClock = now + travel;
            }
            else
            {
                c.arriveClock = now;
            }
            if (c.kind == SpacecraftKind.Station)
            {
                SpaceProgram p = FindProgram(c.ownerKey);
                if (p != null) p.stationBuilt = true;
            }
            Version++;
            MarkDirty();
            SaveIfDirty(true);
            return true;
        }
    }
}
