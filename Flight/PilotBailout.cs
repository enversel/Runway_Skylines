using System;
using System.Numerics;
using static System.Math;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    public enum BailoutPhase { Seated, Freefall, Parachute, Landed }

    // Arcade presentation only. This transient avatar never creates a city entity.
    public sealed class PilotBailout
    {
        public const float HoldSeconds = 3f;
        private float _held, _fallTime;
        private Vector3 _velocity;
        public BailoutPhase Phase { get; private set; }
        public bool Active => Phase != BailoutPhase.Seated;
        public float HoldProgress => Active ? 0f : Limit(_held / HoldSeconds, 0, 1);
        public Vector3 Position { get; private set; }
        public float Heading { get; private set; }
        public Vector2 LookAngles { get; private set; }
        public bool ThirdPerson { get; private set; }

        public void CancelHold() => _held = 0;

        internal bool Hold(float seconds, bool held, FlightModel plane, bool thirdPerson)
        {
            if (Active) return true;
            if (!held || plane.Grounded || plane.Crashed)
            {
                CancelHold();
                return false;
            }
            _held += Limit(seconds, 0, .1f);
            if (_held + 1e-4f < HoldSeconds) return false;

            Position = plane.Position + Vector3.UnitY * .6f;
            Heading = (float)Atan2(plane.Forward.X, plane.Forward.Z);
            ThirdPerson = thirdPerson;
            // Mod-specific arcade movement, not a simulation of real escape systems.
            _velocity = new Vector3(plane.Velocity.X * .25f, -2f, plane.Velocity.Z * .25f);
            Phase = BailoutPhase.Freefall;
            CancelHold();
            return true;
        }

        internal void Advance(float seconds, PilotInput input, Func<float, float, float> terrain, LandingSurfaces surfaces)
        {
            if (!Active) return;
            if (input.ChangeView) ThirdPerson = !ThirdPerson;
            // Avatar mouse input always rotates the view; no modifier or
            // recentering on key release. Wrap yaw for continuous 360-degree look.
            LookAngles = new Vector2(
                (float)IEEERemainder(LookAngles.X + input.Mouse.X * 6f, 2 * PI),
                Limit(LookAngles.Y + input.Mouse.Y * 6f, -1.48f, 1.48f));
            if (Phase == BailoutPhase.Landed) return;

            float dt = Limit(seconds, 0, .1f);
            float Floor(Vector3 p, float reference) => surfaces == null ? terrain(p.X, p.Z)
                : surfaces.HeightBelow(p.X, p.Z, reference + .03f, terrain);

            float floor = Floor(Position, Position.Y);
            _fallTime += dt;
            // Deploy automatically after a brief freefall, or immediately at low altitude.
            if (Phase == BailoutPhase.Freefall && (_fallTime >= 1.2f || Position.Y - floor < 35f))
                Phase = BailoutPhase.Parachute;

            float target = Phase == BailoutPhase.Freefall ? -20f : -4f;
            float follow = 1f - (float)Exp(-dt * (Phase == BailoutPhase.Freefall ? 2f : 5f));
            _velocity.Y += (target - _velocity.Y) * follow;
            // WASD moves the fictional avatar along the game camera heading
            // without changing the automatic descent. Normalize diagonals.
            Vector2 move = input.BailMove;
            if (move.LengthSquared() > 1f) move = Vector2.Normalize(move);
            float angle = Heading + LookAngles.X;
            float sin = (float)Sin(angle), cos = (float)Cos(angle);
            float speed = Phase == BailoutPhase.Freefall ? 3f : 4.5f;
            Vector2 desired = new Vector2(cos * move.X + sin * move.Y,
                -sin * move.X + cos * move.Y) * speed;
            float drift = (float)Exp(-dt * (Phase == BailoutPhase.Freefall ? .7f : 2f));
            _velocity.X = desired.X + (_velocity.X - desired.X) * drift;
            _velocity.Z = desired.Y + (_velocity.Z - desired.Y) * drift;
            var next = Position + _velocity * dt;
            // Preserve one-sided bridge support: the avatar can land on a deck
            // approached from above, never jump to an overhead deck.
            floor = Floor(next, Position.Y);
            if (next.Y <= floor)
            {
                Position = new Vector3(next.X, floor, next.Z);
                _velocity = Vector3.Zero;
                Phase = BailoutPhase.Landed;
            }
            else Position = next;
        }

        public float Altitude(Func<float, float, float> terrain, LandingSurfaces surfaces)
        {
            float ground = surfaces == null ? terrain(Position.X, Position.Z)
                : surfaces.HeightBelow(Position.X, Position.Z, Position.Y + .03f, terrain);
            return Max(0, Position.Y - ground);
        }
    }
}
