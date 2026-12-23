using System;
using System.Numerics;
using static System.Math;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    // SI units. World +Y is up, body +Z points through the spinner, +X to starboard.
    public sealed class FlightModel
    {
        public const float Mass = 2650f, WingArea = 22.49f, Gravity = 9.80665f;
        public const float StepSeconds = 1f / 120f;
        private const float Rad = (float)PI / 180f;
        public const float WheelHeight = 1.95f;
        public FlightMotion Motion { get; } = new FlightMotion();
        private Vector3 _rates;
        private float _groundPitch, _heading;

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Quaternion Attitude { get; private set; }
        public Vector3 Forward => Vector3.Transform(Vector3.UnitZ, Attitude);
        public Vector3 Right => Vector3.Transform(Vector3.UnitX, Attitude);
        public Vector3 Up => Vector3.Transform(Vector3.UnitY, Attitude);
        public float Bank => (float)Atan2(-Right.Y, Up.Y);
        public float Speed => Velocity.Length();
        public bool Grounded { get; private set; }
        public bool Crashed { get; private set; }
        public bool Stalled { get; private set; }
        public float Lift { get; private set; }
        public float Drag { get; private set; }
        public float Alpha { get; private set; }

        public FlightModel(Vector3 groundPoint, float heading, float airspeed = 0, float height = 0)
        {
            _heading = heading;
            Grounded = height <= 0;
            Position = groundPoint + Vector3.UnitY * (WheelHeight + Max(0, height));
            Attitude = Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading);
            Velocity = Forward * airspeed;
        }

        // ISA troposphere, followed by the isothermal layer. No wind in this prototype.
        public static float Density(float altitude)
        {
            float h = Max(0, altitude);
            return h <= 11000 ? 1.225f * (float)Pow(1 - 2.25577e-5f * h, 4.25588f)
                              : .36392f * (float)Exp(-(h - 11000) / 6341.6f);
        }

        private static float PeakLift(float flaps) => 1.48f + .44f * flaps;
        private static float BaseLift(float flaps) => .24f + .38f * flaps;

        public static float StallSpeed(float altitude, bool flaps) => StallSpeed(altitude, flaps ? 1f : 0f);
        public static float StallSpeed(float altitude, float flaps)
            => (float)Sqrt(2 * Mass * Gravity / (Density(altitude) * WingArea * PeakLift(flaps)));

        private static float LiftCoefficient(float alpha, float flaps)
        {
            float peak = PeakLift(flaps);
            float linear = BaseLift(flaps) + 5.1f * alpha;
            float limited = Limit(linear, -1.2f, peak);
            // Flow separation rolls lift off past the critical angle.
            return limited * (float)Exp(-.82f * Abs(linear - limited));
        }

        private void Steer(Controls pilot, float pressure, float dt)
        {
            float authority = Limit(pressure / 1600f, 0, 1);
            var aim = pilot.Target;
            aim.Track(this, pilot.Yaw != 0, pilot.Pitch != 0);
            float pitch = pilot.Pitch;
            float yaw = pilot.Yaw;
            if (Grounded)
            {
                float steering = yaw != 0 ? yaw : Limit(aim.Turn * 5, -1, 1);
                if (aim.Active && pitch == 0)
                    pitch = Limit((_groundPitch + aim.Climb) / (16 * Rad), 0, 1);
                Motion.Tick(pilot, this, pitch, steering, pilot.Roll);
                _heading += steering * Min(Speed * .045f, .47f) * dt;
                float requested = Limit(16 * pitch * Min(1, pressure / 850f), 0, 13.8f) * Rad;
                _groundPitch += (requested - _groundPitch) * (1 - (float)Exp(-5 * dt));
                Attitude = Quaternion.CreateFromYawPitchRoll(_heading, -_groundPitch, 0);
                _rates = Vector3.Zero;
                return;
            }

            // Coordinate a turn with banked lift. Start rolling out before the nose
            // reaches the target, and reserve enough lift for recovery near stall.
            float bank = Bank;
            float weight = Mass * Gravity;
            float available = pressure * WingArea * PeakLift(Motion.Flap) / weight;
            float bankLimit = Min(72 * Rad, (float)Acos(1 / Max(1.02f, available * .87f)));
            float turnRate = aim.Turn * 1.25f;
            // Keep small mouse corrections shallow even at high in-game speeds.
            float bankForError = Min(bankLimit, Abs(aim.Turn) * 3f);
            float requestedBank = Limit((float)Atan(turnRate * Speed / Gravity), -bankForError, bankForError);
            float bankError = requestedBank - bank;
            float roll = pilot.Roll != 0 ? pilot.Roll : Limit(bankError * 1.95f + _rates.Z * .5f, -1, 1);
            float upright = Max(.31f, (float)Cos(bank));
            // The rudder points down in a steep bank. Blend out yaw assistance
            // and retain positive lift when turning toward a lower target.
            if (yaw == 0) yaw = Limit(aim.Turn * .85f, -.25f, .25f) * upright;
            if (pitch == 0 && aim.Active)
                pitch = Limit(aim.Climb * 5.5f, -upright * upright, 1);
            float alpha = (float)Atan2(-Vector3.Dot(Velocity, Up), Vector3.Dot(Velocity, Forward));
            float slip = (float)Atan2(Vector3.Dot(Velocity, Right), Max(1, Vector3.Dot(Velocity, Forward)));
            float load = 1 / upright;
            float trim = (Mass * Gravity * load / Max(1, pressure * WingArea) - BaseLift(Motion.Flap)) / 5.1f;
            // The instructor trims for level flight, with a nose drop below flying speed.
            trim = Limit(trim, -.06f, .19f);
            // Reduce elevator sensitivity at high dynamic pressure (roughly 5 g of additional lift).
            float pitchRange = Min(.155f, 5 * Mass * Gravity / Max(1, 5.1f * pressure * WingArea));
            float target = Limit(trim + pitch * pitchRange, -.22f, .241f);
            float pitchRate = Limit((target - alpha) * 3.3f, -1.2f, 1.2f);
            float yawRate = Limit(slip * 4 + yaw * .57f, -1, 1);
            Motion.Tick(pilot, this, pitch + pitchRate * .3f, yaw + yawRate * .7f, roll);
            var rates = new Vector3(-pitchRate * (.25f + .75f * authority),
                yawRate * authority, -roll * authority * 2.15f);
            _rates = Vector3.Lerp(_rates, rates, 1 - (float)Exp(-7 * dt));
            var rotation = Quaternion.CreateFromYawPitchRoll(_rates.Y * dt, _rates.X * dt, _rates.Z * dt);
            Attitude = Quaternion.Normalize(Attitude * rotation);
        }

        // Optional arcade feel: preserve the existing bank controller and narrow
        // mouse corrections. Only a sustained broad turn gets up to 20% more
        // horizontal track rotation, with no direct change to speed or altitude.
        internal static Vector3 LargeTurnVelocity(Vector3 previous, Vector3 next, float bank)
        {
            float blend = Limit((Abs(bank) - 20 * Rad) / (30 * Rad), 0, 1);
            if (blend == 0) return next;
            float oldLength = previous.X * previous.X + previous.Z * previous.Z;
            float newLength = next.X * next.X + next.Z * next.Z;
            if (oldLength < 1 || newLength < 1) return next;
            float angle = (float)Atan2(previous.Z * next.X - previous.X * next.Z,
                previous.X * next.X + previous.Z * next.Z);
            // Do not magnify outward drift when the player reverses the bank.
            if (angle * bank <= 0) return next;
            float extra = angle * .2f * blend * blend * (3 - 2 * blend);
            float sin = (float)Sin(extra), cos = (float)Cos(extra);
            return new Vector3(next.X * cos + next.Z * sin, next.Y, next.Z * cos - next.X * sin);
        }

        public void Step(Controls pilot, Func<float, float, float> terrain, LandingSurfaces surfaces = null)
        {
            if (Crashed) return;
            const float dt = StepSeconds;
            Motion.Actuate(pilot);
            float speed = Speed;
            float q = .5f * Density(Position.Y) * speed * speed;
            Steer(pilot, q, dt);
            Vector3 forward = Forward, right = Right;
            Vector3 airflow = speed > .01f ? Velocity / speed : forward;
            float longitudinal = Vector3.Dot(airflow, forward);
            float side = Vector3.Dot(airflow, right);
            Alpha = (float)Atan2(-Vector3.Dot(airflow, Up), longitudinal);
            float cl = LiftCoefficient(Alpha, Motion.Flap);
            float demand = BaseLift(Motion.Flap) + 5.1f * Alpha;
            Stalled = !Grounded && (speed < StallSpeed(Position.Y, Motion.Flap) ||
                demand < -1.2f || demand > PeakLift(Motion.Flap));
            float cd = .024f + .055f * cl * cl + Motion.Flap * .085f
                + Motion.Gear * .024f + .65f * (1 - longitudinal * longitudinal);
            Lift = q * WingArea * cl;
            Drag = q * WingArea * cd;
            float thrust = pilot.Throttle * Min(8050, 640000 / Max(1, speed));
            Vector3 liftAxis = Vector3.Cross(airflow, right);
            var force = forward * thrust + liftAxis * Lift - airflow * Drag
                - right * (side * q * WingArea * .72f) - Vector3.UnitY * (Mass * Gravity);

            if (Grounded)
            {
                // Wheels constrain side slip. Release only when upward forces exceed weight.
                var track = new Vector3((float)Sin(_heading), 0, (float)Cos(_heading));
                float friction = (Motion.GearLocked ? .023f : .6f) + (pilot.Brake ? .38f : 0);
                float resistance = friction * Max(0, -force.Y);
                float acceleration = (Vector3.Dot(force, track) - resistance) / Mass;
                Velocity = track * Max(0, speed + dt * acceleration);
                if (force.Y > 0 && speed >= StallSpeed(Position.Y, Motion.Flap) && Motion.GearLocked)
                {
                    Grounded = false;
                    Velocity += Vector3.UnitY * (force.Y / Mass * dt);
                }
            }
            else
            {
                Vector3 predicted = Velocity + force * (dt / Mass);
                Velocity = Stalled ? predicted : LargeTurnVelocity(Velocity, predicted, Bank);
            }

            Vector3 next = Position + Velocity * dt;
            float ground = terrain(next.X, next.Z);
            float contactTolerance = .08f + speed * dt * .2f;
            // A one-sided support can catch a descending aircraft from above,
            // but must never pull an aircraft/ground vehicle up from underneath.
            float wheelReference = Position.Y - WheelHeight;
            float ceiling = Max(wheelReference, next.Y - WheelHeight) + .015f;
            bool wasOnDeck = false, connectedDeck = false;
            float surface = surfaces == null ? ground :
                Grounded ? surfaces.FollowGround(new Vector3(Position.X, wheelReference, Position.Z),
                    next.X, next.Z, terrain, out wasOnDeck, out connectedDeck) :
                surfaces.HeightBelow(next.X, next.Z, ceiling, terrain);
            float floor = surface + WheelHeight;
            // Follow continuous up/down grades. Crossing a real deck edge
            // still releases contact rather than snapping to distant ground.
            if (wasOnDeck && !connectedDeck && floor < Position.Y - contactTolerance)
                Grounded = false;
            if (Grounded || next.Y <= floor)
            {
                if (!Grounded)
                {
                    Crashed = !Motion.GearLocked || Velocity.Y < -5 || Abs(Bank) > 15 * Rad
                        || forward.Y < -.12f || forward.Y > .35f || floor - next.Y > .5f;
                    _heading = (float)Atan2(forward.X, forward.Z);
                    _groundPitch = (float)Asin(Limit(forward.Y, 0, .24f));
                    Grounded = true;
                    Stalled = false;
                }
                else if (!connectedDeck && Abs(floor - Position.Y) > .08f + speed * dt * .2f) Crashed = true;
                next.Y = floor;
                Velocity = Crashed ? Vector3.Zero : new Vector3(Velocity.X, 0, Velocity.Z);
            }
            Position = next;
            pilot.Target.Track(this, pilot.Yaw != 0, pilot.Pitch != 0);
        }
    }
}
