using System;

namespace Galaxy
{
    // Shared by both directions. Reversing only changes the timeline velocity.
    internal static class FlightCurve
    {
        public static float Ease(float start, float end, float t)
        {
            float x = Math.Min(1f, Math.Max(0f, (t - start) / (end - start)));
            return x*x*(3f - 2f*x);
        }

        public static float Step(float progress, ref float velocity, bool outward, float delta, float duration)
        {
            float dt = Math.Min(delta, 0.05f);
            velocity = outward ? Math.Min(1, velocity + dt * 18f) : Math.Max(-1, velocity - dt * 18f);
            return Math.Min(1, Math.Max(0, progress + dt * velocity / duration));
        }

        public static float Zoom(float start, float end, float t)
        {
            float initial = Ease(-0.08f, 0.60f, 0);
            float pull = (Ease(-0.08f, 0.60f, t) - initial) / (1f - initial);
            return start * (float)Math.Pow(end / start, pull);
        }

        public static float Orbit(float t) { return Ease(0.44f, 1f, t); }
        public static float Opacity(float t) { return Ease(0.12f, 0.44f, t); }

        // Match the apparent diameter of the globe to the map height at handoff.
        public static float EntryDistance(float zoom, float height, float radius, float tan, float min)
        {
            return Math.Min(400f, Math.Max(min, Distance(zoom, height, radius, tan, min, 0f)));
        }

        public static float Distance(float zoom, float height, float radius, float tan, float far, float t)
        {
            float ratio = 2f * zoom / (height * tan);
            float near = radius * (float)Math.Sqrt(1f + ratio * ratio);
            return near * (float)Math.Pow(far / near, Orbit(t));
        }
    }
}
