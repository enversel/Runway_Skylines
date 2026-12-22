using System;

namespace RunwaySkylines.Flight
{
    internal static class FlightMath
    {
        // Also used by Unity targets without System.Math.Clamp.
        public static float Limit(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    }
}
