using static System.Math;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    // Normalized extension and angles in degrees. The same clock drives the
    // aerodynamic coefficients, meshes and actuator sound duration.
    public sealed class FlightMotion
    {
        public const float GearSeconds = 4, FlapSeconds = 1.5f;
        public float Gear { get; private set; } = 1;
        public bool GearLocked => Gear >= .999f;
        public float Flap { get; private set; }
        public float Elevator { get; private set; }
        public float Rudder { get; private set; }
        public float Aileron { get; private set; }  // visual-only response to the existing roll command
        public float Wheel { get; private set; }
        public float TailWheel { get; private set; }
        public float Propeller { get; private set; }
        public float Blur { get; private set; }
        private float _rollingSpeed, _tailSpeed;

        private static float Move(float value, bool down, float seconds) =>
            Limit(value + (down ? 1 : -1) * FlightModel.StepSeconds / seconds, 0, 1);

        internal void Actuate(Controls controls)
        {
            Gear = Move(Gear, controls.GearDown, GearSeconds);
            Flap = Move(Flap, controls.Flaps, FlapSeconds);
        }

        internal void Tick(Controls controls, FlightModel plane, float pitch, float yaw, float roll = 0)
        {
            const float dt = FlightModel.StepSeconds;
            const float degrees = 180f / (float)PI;
            float response = 1 - (float)Exp(-12 * dt);
            Elevator += (Limit(pitch, -1, 1) * 24 - Elevator) * response;
            Rudder += (Limit(yaw, -1, 1) * 27 - Rudder) * response;
            Aileron += (Limit(roll, -1, 1) * 22 - Aileron) * response;
            bool contact = plane.Grounded && GearLocked;
            _rollingSpeed = contact ? plane.Speed : Max(0, _rollingSpeed - 8 * dt);
            _tailSpeed = contact ? plane.Speed : Max(0, _tailSpeed - 14 * dt);
            Wheel = (Wheel + degrees * dt * _rollingSpeed / .317f) % 360;
            TailWheel = (TailWheel + degrees * dt * _tailSpeed / .142f) % 360;
            float rpm = 260 + 1250 * controls.Throttle;
            Propeller = (Propeller + rpm * 6 * dt) % 360;
            Blur += (Limit((rpm - 510) / 460, 0, 1) - Blur) * response;
        }

        // Solve the difference between the two axle heights for the Mk Ia.
        // Keeping incidence separate prevents this ground pose from creating extra lift.
        public static float GroundPitch(float tailRise = 0)
        {
            return (float)(Atan2(1.001, 6.258) + Asin(Limit((.175f - tailRise) / 6.338f, -.3f, .3f)));
        }

        public static float GroundHeight(float pitch) =>
            .317f + 1.651f * (float)Cos(pitch) - .394f * (float)Sin(pitch);
    }

    internal sealed class ExitGesture
    {
        private double _first = double.NegativeInfinity;
        public bool Press(double time)
        {
            bool exit = time > _first && time - _first <= 1;
            _first = exit ? double.NegativeInfinity : time;
            return exit;
        }
    }
}
