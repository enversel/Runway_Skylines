using System;

namespace RunwaySkylines.Flight
{
    // Discrete editor heading steps; not used by the in-flight pilot controls.
    internal static class PlacementRotation
    {
        public const float CoarseRadians = (float)(Math.PI / 4);
        public const float FineRadians = (float)(Math.PI / 72);
        private const double RepeatIntervalSeconds = .12;

        public static bool RotateHeld(bool pressed, bool held, double now, ref double nextRepeat)
        {
            if (pressed || (held && now >= nextRepeat))
            {
                nextRepeat = now + RepeatIntervalSeconds;
                return true;
            }
            if (!held) nextRepeat = 0;
            return false;
        }

        public static float WheelDelta(float delta)
        {
            if (delta == 0 || float.IsNaN(delta) || float.IsInfinity(delta)) return 0;

            // Preserve normalized scroll ticks and Windows 120-unit detents.
            double magnitude = Math.Abs((double)delta);
            double ticks = Math.Round(magnitude >= 120 ? magnitude / 120
                : magnitude <= 8 ? magnitude : 1, MidpointRounding.AwayFromZero);
            ticks = Math.Max(1, Math.Min(ticks, 24));
            return (delta > 0 ? -1 : 1) * (float)ticks * FineRadians;
        }
    }
}
