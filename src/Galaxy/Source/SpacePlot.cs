using System;
using System.Collections.Generic;
using ai.behaviours;

namespace Galaxy
{
    /// <summary>
    /// A king plot that plans and then builds a space base. It plugs into the
    /// vanilla plot/decision system: a high-priority king-only decision starts
    /// the plot, the king's clan progresses it like any other plot, and the
    /// plot action places a finished base in one of the kingdom's cities.
    /// </summary>
    public static class SpacePlot
    {
        public const string PlotId = "space_base_plot";
        public const string DecisionId = "king_plan_space_base";
        public const string TaskId = "king_plan_space_base";

        public static PlotAsset Asset;
        public static bool IsRegistered { get; private set; }

        public static void Ensure()
        {
            if (IsRegistered) return;
            try
            {
                if (AssetManager.plots_library == null || AssetManager.tasks_actor == null ||
                    AssetManager.decisions_library == null || AssetManager.professions == null)
                    return;
                EnsureLocalization();
                EnsurePlot();
                EnsureTask();
                EnsureDecision();
                IsRegistered = Asset != null;
            }
            catch (Exception e)
            {
                GalaxyLog.Error("space base plot registration failed: " + e);
            }
        }

        private static void EnsureLocalization()
        {
            try
            {
                bool en = GalaxyCfg.English;
                Add("plot_" + PlotId, en ? "Space Base Plot" : "航天基地谋划");
                Add("plot_" + PlotId + "_info",
                    en ? "The king is plotting to build a space base. When the plot completes, the kingdom gains a space base."
                       : "国王正在谋划建造一座航天基地。谋划完成后，王国将获得一座航天基地。");
                Add("plot_" + PlotId + "_info_base",
                    en ? "Requires Space Engineering and no existing space base."
                       : "需要完成航天工程，并且王国还没有航天基地。");
                Add("task_unit_" + TaskId, en ? "Plan space base" : "谋划航天基地");
            }
            catch (Exception) { }
        }

        private static void Add(string key, string text)
        {
            if (LocalizedTextManager.stringExists(key)) return;
            LocalizedTextManager.add(key, text);
        }

        private static void EnsurePlot()
        {
            PlotAsset plot = AssetManager.plots_library.get(PlotId);
            if (plot == null)
            {
                plot = new PlotAsset();
                plot.id = PlotId;
                plot.group_id = "plots_others";
                plot.path_icon = "plots/icons/plot_new_book";
                plot.is_basic_plot = true;
                plot.pot_rate = 100;
                plot.can_be_done_by_king = true;
                plot.can_be_done_by_leader = false;
                plot.can_be_done_by_clan_member = false;
                plot.min_level = 0;
                plot.min_renown_kingdom = 0;
                plot.min_renown_actor = 0;
                plot.min_intelligence = 0;
                plot.min_diplomacy = 0;
                plot.min_warfare = 0;
                plot.min_stewardship = 0;
                plot.money_cost = 0;
                plot.progress_needed = 60f;
                plot.check_is_possible = CanKingPlan;
                plot.check_should_continue = CanPlotContinue;
                plot.check_can_be_forced = (actor) => false;
                plot.try_to_start_advanced = StartPlot;
                plot.action = FinishPlot;
                AssetManager.plots_library.add(plot);
                if (!AssetManager.plots_library.basic_plots.Contains(plot))
                    AssetManager.plots_library.basic_plots.Add(plot);
            }
            else
            {
                plot.check_is_possible = CanKingPlan;
                plot.check_should_continue = CanPlotContinue;
                plot.action = FinishPlot;
                if (plot.is_basic_plot && !AssetManager.plots_library.basic_plots.Contains(plot))
                    AssetManager.plots_library.basic_plots.Add(plot);
            }
            Asset = plot;
        }

        private static void EnsureTask()
        {
            if (AssetManager.tasks_actor.get(TaskId) != null) return;
            BehaviourTaskActor task = new BehaviourTaskActor();
            task.id = TaskId;
            task.locale_key = "task_unit_" + TaskId;
            task.setIcon("ui/Icons/iconPlot");
            task.addBeh(new BehKingPlanSpaceBase());
            AssetManager.tasks_actor.add(task);
        }

        private static void EnsureDecision()
        {
            DecisionAsset decision = AssetManager.decisions_library.get(DecisionId);
            if (decision == null)
            {
                decision = new DecisionAsset();
                decision.id = DecisionId;
                decision.priority = NeuroLayer.Layer_3_High;
                decision.priority_int_cached = (int)NeuroLayer.Layer_3_High;
                decision.path_icon = "ui/Icons/iconPlot";
                decision.cooldown = 30;
                decision.unique = true;
                decision.only_adult = true;
                decision.only_safe = true;
                decision.weight = 20f;
                decision.action_check_launch = CanKingPlan;
                AssetManager.decisions_library.add(decision);
                decision.decision_index = AssetManager.decisions_library.list.IndexOf(decision);
            }
            ProfessionAsset king = AssetManager.professions.get("king");
            if (king != null)
            {
                if (king.decision_ids == null) king.decision_ids = new List<string>();
                if (!king.hasDecision(DecisionId)) king.addDecision(DecisionId);
                king.linkDecisions();
            }
        }

        public static bool CanKingPlan(Actor actor)
        {
            if (actor == null || !actor.isKing() || actor.kingdom == null || !actor.kingdom.isAlive()) return false;
            if (!actor.hasClan() || actor.hasPlot()) return false;
            if (actor.kingdom.cities == null || actor.kingdom.cities.Count == 0) return false;
            if (Asset == null || !SpaceRuntime.Enabled || SpaceRuntime.Data == null) return false;
            string key = GalaxyRuntime.LoadedPlanetId + ":" + actor.kingdom.id;
            SpaceProgram p = SpaceRuntime.FindProgram(key);
            if (p == null || !p.active || SpaceTech.Stage(p) < 3) return false;
            if (p.baseStatus == SpaceBaseStatus.UnderConstruction ||
                p.baseStatus == SpaceBaseStatus.Operational) return false;
            try
            {
                foreach (Plot plot in World.world.plots)
                {
                    if (plot == null || !plot.isActive() || plot.getAsset() != Asset) continue;
                    if (plot.target_kingdom == actor.kingdom) return false;
                    Actor author = plot.getAuthor();
                    if (author != null && author.kingdom == actor.kingdom) return false;
                }
            }
            catch (Exception) { }
            return true;
        }

        public static bool CanPlotContinue(Actor actor)
        {
            if (actor == null || !actor.isKing() || actor.kingdom == null || !actor.kingdom.isAlive()) return false;
            if (!actor.hasClan()) return false;
            if (!SpaceRuntime.Enabled || SpaceRuntime.Data == null) return false;
            string key = GalaxyRuntime.LoadedPlanetId + ":" + actor.kingdom.id;
            SpaceProgram p = SpaceRuntime.FindProgram(key);
            if (p == null || !p.active || SpaceTech.Stage(p) < 3) return false;
            return p.baseStatus != SpaceBaseStatus.UnderConstruction &&
                   p.baseStatus != SpaceBaseStatus.Operational;
        }

        public static bool HasActiveBasePlot(Kingdom kingdom)
        {
            if (kingdom == null || World.world == null || World.world.plots == null || Asset == null) return false;
            try
            {
                foreach (Plot plot in World.world.plots)
                {
                    if (plot == null || !plot.isActive() || plot.getAsset() != Asset) continue;
                    if (plot.target_kingdom == kingdom) return true;
                    Actor author = plot.getAuthor();
                    if (author != null && author.kingdom == kingdom) return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        public static bool TryStartKingPlot(Actor actor)
        {
            if (!CanKingPlan(actor)) return false;
            bool started = World.world.plots.tryStartPlot(actor, Asset);
            if (started)
                GalaxyLog.Info("king plot started: " + actor.getName() + " / " + actor.kingdom.name);
            return started;
        }

        private static bool StartPlot(Actor actor, PlotAsset plotAsset, bool forced)
        {
            Plot plot = World.world.plots.newPlot(actor, plotAsset, forced);
            if (plot == null) return false;
            plot.target_city = actor.city;
            plot.target_kingdom = actor.kingdom;
            return true;
        }

        private static bool FinishPlot(Actor actor)
        {
            string error;
            bool built = SpaceRuntime.BuildSpaceBaseFromPlot(actor, out error);
            if (!built && !string.IsNullOrEmpty(error))
                GalaxyLog.Warn("space base plot action failed: " + error);
            return built;
        }
    }

    public class BehKingPlanSpaceBase : BehaviourActionActor
    {
        public override BehResult execute(Actor pActor)
        {
            SpacePlot.TryStartKingPlot(pActor);
            return BehResult.Continue;
        }
    }
}
