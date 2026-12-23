using System;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    // Pure presentation logic; never changes the flight model.
    public readonly struct FlightAudioMix
    {
        public readonly float Low, Mid, High, Roll, Pitch, RollPitch;
        public FlightAudioMix(float low, float mid, float high, float roll, float pitch, float rollPitch)
        {
            Low = low; Mid = mid; High = high; Roll = roll; Pitch = pitch; RollPitch = rollPitch;
        }

        private static float Smooth01(float x)
        {
            x = Limit(x, 0, 1);
            return x * x * (3 - 2 * x);
        }

        public static FlightAudioMix Resolve(float power, float speed, bool grounded, bool gearDown)
        {
            power = Limit(power, 0, 1.10f);
            speed = Math.Max(0, speed);
            // Linear crossfades with smoothstep progress maintain a bounded summed gain.
            float middle = Smooth01((power - .12f) / .43f);
            float high = Smooth01((power - .53f) / .40f);
            float roll = grounded && gearDown ? Smooth01((speed - .75f) / 20f) : 0;
            return new FlightAudioMix(1 - middle, middle * (1 - high), high * middle,
                roll * .62f, .96f + .12f * (power / 1.10f), .82f + .24f * Smooth01(speed / 30f));
        }

        public static float Wind(float speed, bool thirdPerson) =>
            thirdPerson ? 0 : .74f * Smooth01(speed / 155f);

        public static float Follow(float current, float target, float seconds, float response = 8f)
        {
            return current + (target - current) * (1 - (float)Math.Exp(-response * Math.Max(0, seconds)));
        }

        public static bool Touchdown(bool wasGrounded, bool grounded, bool gearDown, bool crashed)
            => !wasGrounded && grounded && gearDown && !crashed;
    }
}
