using System;

namespace Galaxy
{
    internal static class FlightCurve
    {
        internal const float Duration = .56f;

        public static float Step(float progress, bool outward, float delta, bool ready)
        {
            float step = Math.Min(Math.Max(delta, 0), .05f) / Duration;
            if (outward) return ready ? Math.Min(1f, progress + step) : progress;
            return Math.Max(0f, progress - step);
        }

        public static float Opacity(float t)
        {
            return t * t * (3f - 2f * t);
        }

        public static float EntryDistance(float zoom, float height, float radius, float tan, float min)
        {
            float ratio = 2f * zoom / (height * tan);
            return Math.Min(400f, Math.Max(min, radius * (float)Math.Sqrt(1f + ratio * ratio)));
        }
    }
}
