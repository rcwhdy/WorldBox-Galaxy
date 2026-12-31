using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Galaxy
{
    public partial class GalaxyHUD
    {
        private RectTransform _spacePanel;
        private Text _spaceText;
        private Button _spaceButton;
        private bool _spacePanelOpen;
        private int _spaceVersion = -1;
        private float _nextSpaceRefresh;

        private string KindName(string kind)
        {
            if(FrontierText.Kind(kind)!=null)return FrontierText.Kind(kind);
            if(kind==SpacecraftKind.Fighter)return L("轨道战斗机","Orbital fighter");
            if(kind==SpacecraftKind.Cannon)return L("轨道炮平台","Orbital gun");
            if(kind==SpacecraftKind.Missile)return L("制导导弹平台","Missile platform");
            if (kind == SpacecraftKind.Satellite) return L("卫星", "Satellite");
            if (kind == SpacecraftKind.Station) return L("空间站", "Station");
            if (kind == SpacecraftKind.Probe) return L("探测器", "Probe");
            if (kind == SpacecraftKind.Collector) return L("气体采集器", "Gas collector");
            if(kind==SpacecraftKind.Colony)return L("殖民船","Colony ship");
            if (kind == SpacecraftKind.Crewed) return L("载人飞船", "Crewed ship");
            if (kind == SpacecraftKind.Sounding) return L("探空火箭", "Sounding rocket");
            return kind ?? "?";
        }

        private string PhaseName(string phase)
        {
            switch (phase)
            {
                case SpacecraftPhase.Launching: return L("发射中", "Launching");
                case SpacecraftPhase.Transfer: return L("转移中", "In transfer");
                case SpacecraftPhase.InOrbit: return L("在轨", "In orbit");
                case SpacecraftPhase.Collecting: return L("采集中", "Collecting");
                case SpacecraftPhase.Returning: return L("返航中", "Returning");
                case SpacecraftPhase.Returned: return L("已返回", "Returned");
                case SpacecraftPhase.Derelict: return L("废弃", "Derelict");
                default: return phase ?? "?";
            }
        }

        private string MissionName(string mission)
        {
            if(FrontierText.Kind(mission)!=null)return FrontierText.Kind(mission);
            switch (mission)
            {
                case SpaceMission.Sounding: return L("探空火箭", "Sounding rocket");
                case SpaceMission.Satellite: return L("人造卫星", "Satellite");
                case SpacecraftKind.Fighter: return L("轨道战斗机","Orbital fighter");
                case SpaceMission.Station: return L("空间站", "Station");
                case SpaceMission.Probe: return L("无人探测器", "Probe");
                case SpaceMission.Collector: return L("气体采集器", "Gas collector");
                case SpacecraftKind.Colony: return L("殖民","Colonize");
                case SpaceMission.Crewed: return L("载人飞船", "Crewed ship");
                default: return mission ?? "?";
            }
        }

        private string TierNameHud(int tier)
        {
            switch (tier)
            {
                case 1: return L("探空时代", "Sounding age");
                case 2: return L("卫星时代", "Satellite age");
                case 3: return L("轨道时代", "Orbital age");
                case 4: return L("行星际时代", "Interplanetary age");
                default: return L("未起步", "Not started");
            }
        }

        private string PropulsionNameHud(int level)
        {
            switch (level)
            {
                case 1: return L("离子推进", "Ion");
                case 2: return L("核裂变推进", "Fission");
                case 3: return L("核聚变推进", "Fusion");
                default: return L("化学推进", "Chemical");
            }
        }

        private string BaseName(string status)
        {
            switch (status)
            {
                case SpaceBaseStatus.UnderConstruction: return L("建设中", "Under construction");
                case SpaceBaseStatus.Operational: return L("已建成", "Operational");
                case SpaceBaseStatus.Lost: return L("已失去", "Lost");
                case SpaceBaseStatus.Captured: return L("被占领", "Captured");
                default: return L("无", "None");
            }
        }

        private string PlanetName(string id)
        {
            if (GalaxyRuntime.Save == null || string.IsNullOrEmpty(id)) return id ?? "";
            for (int i = 0; i < GalaxyRuntime.Save.planets.Count; i++)
            {
                PlanetData p = GalaxyRuntime.Save.planets[i];
                if (p != null && p.id == id) return _english ? p.nameEn : p.name;
            }
            return id;
        }

        private string GameTime(double seconds)
        {
            if (seconds <= 0) return "0";
            int months = (int)(seconds / 5.0);
            int years = months / 12;
            months %= 12;
            if (_english) return years + "y " + months + "m";
            return years + "年" + months + "月";
        }

        private void BuildSpaceUi(RectTransform root)
        {
            _spacePanelOpen = false;
            _spaceVersion = -1;
            _spaceButton = ButtonAt(root, "SpaceButton", L("航天", "Spaceflight"), new Vector2(760f, -14f),
                new Vector2(120f, 34f), GalaxyColors.Primary, ToggleSpacePanel);
            _spacePanel = Panel(root, "SpacePanel", GalaxyColors.Panel,
                new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            _spacePanel.pivot = new Vector2(0f, 1f);
            _spacePanel.sizeDelta = new Vector2(470f, 500f);
            _spacePanel.anchoredPosition = new Vector2(360f, -96f);
            Text title = TextAt(_spacePanel, "SpaceTitle", L("文明航天", "Civilization spaceflight"), 19,
                TextAnchor.MiddleLeft, new Vector2(14f, -8f), new Vector2(360f, 30f));
            title.color = GalaxyColors.Title;
            ButtonAt(_spacePanel, "SpaceClose", L("关闭", "Close"), new Vector2(386f, -8f),
                new Vector2(70f, 30f), GalaxyColors.Close, ToggleSpacePanel);
            _spaceText = TextAt(_spacePanel, "SpaceText", "", 14, TextAnchor.UpperLeft,
                new Vector2(14f, -44f), new Vector2(442f, 444f));
            _spaceText.color = GalaxyColors.Text;
            _spacePanel.gameObject.SetActive(false);
        }

        private void ClearSpaceUi()
        {
            _spacePanel = null;
            _spaceText = null;
            _spaceButton = null;
            _spacePanelOpen = false;
        }

        private void ToggleSpacePanel()
        {
            if (_spacePanel == null) return;
            if(!_spacePanelOpen && CommandOpen)ToggleCommand();
            _spacePanelOpen = !_spacePanelOpen;
            _spacePanel.gameObject.SetActive(_spacePanelOpen);
            if (_spacePanelOpen)
            {
                _spaceVersion = -1;
                RefreshSpaceUi(_view == null ? null : _view.Selected);
            }
        }

        private void RefreshSpaceUi(PlanetData selected)
        {
            if (_spacePanel == null || _spaceText == null) return;
            Spacecraft craft = _view == null ? null : _view.SelectedCraft;
            if (craft != null && !_spacePanelOpen)
            {
                // Craft info is shown in the existing right-hand details panel.
                return;
            }
            if (!_spacePanelOpen) return;
            if (Time.unscaledTime < _nextSpaceRefresh && SpaceRuntime.Version == _spaceVersion) return;
            _nextSpaceRefresh = Time.unscaledTime + 0.5f;
            _spaceVersion = SpaceRuntime.Version;
            SpaceSave data = SpaceRuntime.Data;
            StringBuilder sb = new StringBuilder();
            if (data == null)
            {
                sb.Append(L("尚未加载航天数据。", "Space data is not loaded."));
                _spaceText.text = sb.ToString();
                return;
            }
            sb.Append(L("文明计划", "Programs"));
            if(PlanetSimulation.LastCount>1)
                sb.Append(L(" · 上轮同步星球 ", " · Planets synced last tick ")).Append(PlanetSimulation.LastCount);
            sb.AppendLine();
            int shownPrograms = 0;
            for (int i = 0; i < data.programs.Count && shownPrograms < 14; i++)
            {
                SpaceProgram p = data.programs[i];
                if (p == null || !p.active) continue;
                if (selected != null && p.planetId != selected.id) continue;
                shownPrograms++;
                if(!string.IsNullOrEmpty(p.motherProgram)){
                    var parent=SpaceRuntime.FindProgram(p.motherProgram);
                    sb.Append(L("殖民地 · 母国 ","Colony of ")).Append(parent==null?p.motherProgram:parent.name)
                        .Append(L(" · 人口 "," · Population ")).Append(p.population).AppendLine();
                }
                double tierGoal = SpaceRules.TierGoal(p.tier);
                double propGoal = SpaceRules.PropulsionGoal(p.propulsionLevel);
                int researchPct = tierGoal > 0 ? (int)(100.0 * p.research / tierGoal) : 100;
                int propPct = propGoal > 0 ? (int)(100.0 * p.propulsionResearch / propGoal) : 100;
                sb.Append(p.name).Append(" · ").Append(TierNameHud(p.tier))
                    .Append(" · ").Append(PropulsionNameHud(p.propulsionLevel)).AppendLine();
                sb.Append("  ").Append(L("研究 ", "Research ")).Append(researchPct).Append("% · ")
                    .Append(L("推进 ", "Propulsion ")).Append(propPct).Append("% · ")
                    .Append(L("气体 ", "Gas ")).Append((int)p.gasStockpile).AppendLine();
                sb.Append(L("  火箭 ", "  Rockets ")).Append(p.depot.rockets).Append("/3   ")
                    .Append(L("推进剂 ", "Fuel ")).Append(p.depot.propellant).AppendLine("/36");
                sb.Append("  ").Append(L("基地: ", "Base: ")).Append(BaseName(p.baseStatus));
                if (p.baseStatus == SpaceBaseStatus.UnderConstruction)
                    sb.Append(" ").Append(p.baseProgress).Append("%");
                if (!string.IsNullOrEmpty(p.baseCityName)) sb.Append(" · ").Append(p.baseCityName);
                sb.AppendLine();
                if (!string.IsNullOrEmpty(p.pendingMission))
                {
                    sb.Append("  ").Append(L("下一项: ", "Next: ")).Append(MissionName(p.pendingMission));
                    if (p.depot.waitingFuel > 0 && p.depot.rockets == 0)
                        sb.Append(L(" · 等待火箭", " · Awaiting rocket"));
                    else if (p.depot.waitingFuel > p.depot.propellant)
                        sb.Append(L(" · 需要推进剂 ", " · Fuel needed ")).Append(p.depot.waitingFuel);
                    else if (p.nextLaunchClock > 0)
                    {
                        double left = p.nextLaunchClock - (GalaxyRuntime.Save == null ? 0 : GalaxyRuntime.Save.galaxyClock);
                        if (left > 0) sb.Append(" (").Append(GameTime(left)).Append(")");
                    }
                    sb.AppendLine();
                }
                sb.AppendLine();
            }
            if (shownPrograms == 0) sb.AppendLine(L("  暂无文明航天项目", "  No civilization program"));
            sb.AppendLine(L("在轨与任务", "Craft and missions"));
            int shownCraft = 0;
            for (int i = 0; i < data.craft.Count && shownCraft < 18; i++)
            {
                Spacecraft c = data.craft[i];
                if (c == null) continue;
                if (c.phase == SpacecraftPhase.Launching || c.phase == SpacecraftPhase.Returned) continue;
                if (selected != null && c.homePlanetId != selected.id && c.targetPlanetId != selected.id) continue;
                shownCraft++;
                sb.Append("  ").Append(c.name).Append(" · ").Append(KindName(c.kind)).Append(" · ")
                    .Append(PhaseName(c.phase));
                if (c.phase == SpacecraftPhase.Transfer || c.phase == SpacecraftPhase.Returning)
                {
                    double clock = GalaxyRuntime.Save == null ? 0 : GalaxyRuntime.Save.galaxyClock;
                    double eta = c.phase == SpacecraftPhase.Transfer ? c.arriveClock : c.returnClock;
                    if (eta > clock) sb.Append(" · ").Append(GameTime(eta - clock));
                }
                sb.AppendLine();
            }
            if (shownCraft == 0) sb.AppendLine(L("  暂无可见航天器", "  No visible craft"));
            sb.AppendLine(L("最近记录", "Recent events"));
            int shownEvents = 0;
            for (int i = data.events.Count - 1; i >= 0 && shownEvents < 8; i--)
            {
                SpaceEvent e = data.events[i];
                if (e == null) continue;
                if (selected != null && e.planetId != selected.id) continue;
                shownEvents++;
                string line = EventText(e);
                if (!string.IsNullOrEmpty(line)) sb.Append("  ").AppendLine(line);
            }
            _spaceText.text = sb.ToString();
        }

        private string EventText(SpaceEvent e)
        {
            string owner = string.IsNullOrEmpty(e.ownerName) ? L("某文明", "A civilization") : e.ownerName;
            string type = e.type ?? string.Empty;
            switch (type)
            {
                case "TechUp": return owner + L(" 研究出", " researched ") + SpaceTech.Name(e.detail, GalaxyCfg.English);
                case "StageUp": return owner + L(" 进入新文明阶段", " entered a new civilization era");
                case "TierUp": return owner + L(" 进入新航天时代", " entered a new space age");
                case "PropulsionUp": return owner + L(" 掌握新推进技术", " mastered a new propulsion");
                case "BaseBuilt": return owner + L(" 建成航天基地", " completed a space base");
                case "BaseLost": return owner + L(" 失去航天基地", " lost its space base");
                case "LaunchStart": return owner + L(" 开始发射", " started a launch");
                case "LaunchFailed": return owner + L(" 发射失败", " launch failed");
                case "OrbitInserted": return owner + L(" 航天器入轨", " craft reached orbit");
                case "Arrive": return owner + L(" 航天器到达 ", " craft arrived at ") + PlanetName(e.targetPlanetId);
                case "Serviced": return owner + L(" 维护延寿 ", " serviced ") + e.detail;
                case "OrbitalKill": return owner + L(" 击毁了 ", " intercepted ") + e.detail;
                case "DefenceKill":return e.detail+L(" 的防空火力击落了 "," intercepted a ship from ")+owner;
                case "Departure":return owner+L(" 的飞船离港"," departed");
                case "FrontierArrival":return owner+L(" 抵达轨道 · "," arrived at ")+PlanetName(e.targetPlanetId);
                case "Docked":return owner+L(" 的货船已停靠 "," docked at ")+e.detail;
                case "Delivered":return owner+L(" 收到物资 "," received supplies × ")+e.detail;
                case "PortLost":return owner+L(" 的货船失去目的港"," lost the receiving port");
                case "LandingReady":return owner+L(" 即将登陆 "," ready to land at ")+PlanetName(e.targetPlanetId);
                case "Withdrawal":return owner+L(" 的登陆部队返航"," recalled the expedition");
                case "Beachhead":return owner+L(" 在 "," landed at ")+PlanetName(e.targetPlanetId)+L(" 登陆 · "," · ")+e.detail+L(" 人"," troops");
                case "Maneuver":return e.detail+L(" 奔赴 "," deployed to ")+PlanetName(e.targetPlanetId);
                case "FirstContact":return owner+L(" 首次接触 "," contacted ")+(e.detail??PlanetName(e.targetPlanetId));
                case "TradePact":return owner+L(" 与 "," signed a trade pact with ")+e.detail+L(" 通商","");
                case "StarWar":return owner+L(" 向 "," declared war on ")+e.detail+L(" 宣战","");
                case "Truce":return owner+L(" 与 "," made peace with ")+e.detail+L(" 停战","");
                case "Revolt":return owner+L(" 发起独立战争"," rebelled");
                case "Autonomy":return owner+L(" 成为自治领"," gained autonomy");
                case "Succession":return owner+L(" 在母国灭亡后独立"," gained independence after its parent fell");
                case "Independent":return owner+L(" 和平独立"," gained independence");
                case "Retired": return owner + L(" 退役 ", " retired ") + e.detail;
                case "ColonyReady": return owner+L(" 等待登陆 "," awaiting landing on ")+PlanetName(e.targetPlanetId);
                case "Settled": return owner+L(" 建立殖民地 · "," settled ")+PlanetName(e.targetPlanetId);
                case "Landed": return owner + L(" 在 ", " landed on ") + PlanetName(e.targetPlanetId);
                case "CrewReturned": return owner + L(" 船员返回", " crew returned");
                case "CrewLost": return owner + L(" 船员失联", " crew lost");
                default: return owner + " " + type;
            }
        }

        private string DescribeCraftInfo(Spacecraft c)
        {
            if (c == null) return "";
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(c.name);
            sb.Append(L("类型：", "Type: ")).AppendLine(KindName(c.kind));
            sb.Append(L("来自：", "From: ")).AppendLine(c.ownerName ?? L("未知", "Unknown"));
            if(c.frontierShip){
                var s=SpaceRuntime.Data;
                string to=PlanetName(c.targetPlanetId);
                sb.Append(PlanetName(c.homePlanetId)).Append(" → ").AppendLine(to);
                sb.Append(PhaseName(c.phase));
                double end=c.phase==SpacecraftPhase.Returning?c.returnClock:c.phase==SpacecraftPhase.Transfer?c.arriveClock:c.clearanceClock;
                if(end>_save.galaxyClock)sb.Append("   ·   ").Append(Countdown(end));
                sb.AppendLine();
                int hp=OrbitalCombat.Hull(c);
                sb.Append(L("耐久 ","Hull ")).Append(hp-c.hullDamage).Append("/").Append(hp);
                if(SpacecraftKind.Warship(c.kind))sb.Append("   ·   ").Append(FrontierText.Status(c.order)).Append("   ").Append(c.groupId);
                sb.AppendLine();
                if(c.kind==SpacecraftKind.Freighter){
                    var r=StarFreight.Find(s,c.id);
                    if(r!=null)sb.AppendLine(FrontierText.Manifest(r.remaining));
                }
                if(c.kind==SpacecraftKind.Lander)sb.Append(L("远征军 ","Troops ")).Append(c.crew.Count).AppendLine();
                var ally=SpaceRuntime.FindProgram(c.recipient);
                if(ally!=null)sb.Append(L("目标国家  ","Recipient  ")).AppendLine(ally.name);
                return sb.ToString();
            }
            if(c.kind==SpacecraftKind.Colony && c.phase==SpacecraftPhase.InOrbit)
                sb.AppendLine(L("进入目标星球后自动选址建城","Enter the destination to found a settlement."));
            if (c.crewed && c.crew != null && c.crew.Count > 0)
            {
                sb.Append(L("载人：是，", "Crewed: yes, ")).Append(c.crew.Count).Append(L(" 人", " crew")).AppendLine();
                for (int i = 0; i < c.crew.Count; i++)
                {
                    CrewMember m = c.crew[i];
                    if (m == null) continue;
                    sb.Append(L("  船员：", "  Crew: ")).Append(m.name);
                    sb.Append("（").Append(m.assetId).Append("，").Append(m.age).Append(L("岁", "y"));
                    if (!string.IsNullOrEmpty(m.profession)) sb.Append("，").Append(m.profession);
                    sb.AppendLine("）");
                }
            }
            else
            {
                sb.AppendLine(L("载人：否", "Crewed: no"));
            }
            sb.Append(L("任务：", "Mission: ")).Append(MissionName(c.mission));
            if (!string.IsNullOrEmpty(c.targetPlanetId))
                sb.Append(" → ").Append(PlanetName(c.targetPlanetId));
            sb.AppendLine();
            sb.Append(L("状态：", "Status: ")).Append(PhaseName(c.phase));
            double clock = GalaxyRuntime.Save == null ? 0 : GalaxyRuntime.Save.galaxyClock;
            if (c.phase == SpacecraftPhase.Transfer && c.arriveClock > clock)
                sb.Append(L(" · 剩余 ", " · ETA ")).Append(GameTime(c.arriveClock - clock));
            else if (c.phase == SpacecraftPhase.Returning && c.returnClock > clock)
                sb.Append(L(" · 剩余 ", " · ETA ")).Append(GameTime(c.returnClock - clock));
            sb.AppendLine();
            if (c.launchFuel > 0)
                sb.Append(L("任务推进剂：", "Mission fuel: ")).Append(c.launchFuel)
                    .AppendLine(c.kind==SpacecraftKind.Colony?L("（单程）"," (one way)"):c.crewed ? L("（含返航）", " (round trip)") : "");
            if (c.serviceUntil > 0)
                sb.Append(c.serviced ? L("已延寿，剩余：", "Extended, remaining: ") :
                    L("剩余寿命：", "Service left: ")).AppendLine(GameTime(c.serviceUntil - clock));
            sb.Append(L("推进：", "Propulsion: ")).AppendLine(PropulsionNameHud(c.propulsionLevel));
            if (!string.IsNullOrEmpty(c.targetPlanetId) && c.kind == SpacecraftKind.Collector)
            {
                PlanetData target = null;
                if (GalaxyRuntime.Save != null)
                    for (int i = 0; i < GalaxyRuntime.Save.planets.Count; i++)
                        if (GalaxyRuntime.Save.planets[i] != null && GalaxyRuntime.Save.planets[i].id == c.targetPlanetId)
                            target = GalaxyRuntime.Save.planets[i];
                double yield = SpaceRules.CollectorBaseYield(target) *
                    SpaceRules.CollectorYieldMultiplier(c.propulsionLevel) * GalaxyCfg.SpaceGasMultiplier;
                if (yield > 0) sb.Append(L("气体年产：", "Gas per year: ")).Append(yield.ToString("0.0")).AppendLine();
            }
            if (!string.IsNullOrEmpty(c.launchCityName))
                sb.Append(L("发射基地：", "Launch base: ")).AppendLine(c.launchCityName);
            sb.Append(L("母星：", "Home: ")).Append(PlanetName(c.homePlanetId));
            return sb.ToString();
        }
    }
}
