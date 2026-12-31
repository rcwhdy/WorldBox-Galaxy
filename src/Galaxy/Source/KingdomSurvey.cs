using System;
using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    internal static class KingdomSurvey
    {
        // Run on the main thread only. Never keep simulation objects across map loads.
        internal static bool Capture(PlanetData planet)
        {
            if (planet == null || planet != GalaxyRuntime.LoadedPlanet ||
                MapBox.instance == null || MapBox.instance.kingdoms == null) return false;
            try
            {
                var next = new List<KingdomSummary>();
                foreach (Kingdom k in MapBox.instance.kingdoms)
                {
                    if (k == null || !k.isAlive() || string.IsNullOrWhiteSpace(k.name)) continue;
                    var color = k.getColor();
                    next.Add(new KingdomSummary {
                        name = k.name.Replace('\r',' ').Replace('\n',' ').Trim(),
                        population = Math.Max(0,k.getPopulationPeople()),
                        color = color == null ? null : "#" + ColorUtility.ToHtmlStringRGB(color.k_color_0)
                    });
                }
                next.Sort((a,b) => {
                    int order = b.population.CompareTo(a.population);
                    if (order == 0) order = string.CompareOrdinal(a.name,b.name);
                    return order == 0 ? string.CompareOrdinal(a.color,b.color) : order;
                });
                var old = planet.kingdoms;
                if (old != null && old.Count == next.Count)
                {
                    int i = 0;
                    while (i < next.Count && old[i].name == next[i].name &&
                        old[i].population == next[i].population && old[i].color == next[i].color) i++;
                    if (i == next.Count) return false;
                }
                planet.kingdoms = next;
                return true;
            }
            catch (Exception ex)
            {
                GalaxyLog.Warn("Kingdom survey " + planet.id + ": " + ex.Message);
                return false;
            }
        }
    }
}
