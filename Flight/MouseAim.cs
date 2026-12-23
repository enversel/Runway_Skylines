using System.Numerics;
using static System.Math;
using static RunwaySkylines.Flight.FlightMath;

namespace RunwaySkylines.Flight
{
    // Store azimuth and elevation in the world. Banking changes the screen projection,
    // never the destination. Angles are radians, mouse travel is in screen heights.
    internal sealed class MouseAim
    {
        private const float MaxElevation = 1.31f;
        private const float MaxLead = 1.55f;
        private float _heading, _elevation;
        private float _aspect = 16f / 9f;
        private Vector2 _movement;
        public bool Active { get; private set; }
        public float Turn { get; private set; }
        public float Climb { get; private set; }
        public Vector2 Cursor { get; private set; }

        public void Move(Vector2 delta, float aspect)
        {
            _movement += delta;
            if (aspect > 0) _aspect = aspect;
        }

        public void Reset()
        {
            Active = false;
            Turn = Climb = 0;
            _movement = Cursor = Vector2.Zero;
        }

        private static float Wrap(float angle) => (float)Atan2(Sin(angle), Cos(angle));

        public void Track(FlightModel plane, bool manualYaw, bool manualPitch)
        {
            if (!Active && _movement == Vector2.Zero) return;
            var nose = plane.Forward;
            float heading = (float)Atan2(nose.X, nose.Z);
            float elevation = (float)Asin(Limit(nose.Y, -1, 1));
            if (!Active || manualYaw) _heading = heading;
            if (!Active || manualPitch) _elevation = elevation;
            Active = true;
            if (_movement != Vector2.Zero)
            {
                // Rotate screen input into the horizon frame, including during rollout.
                float bank = plane.Bank;
                float c = (float)Cos(bank), s = (float)Sin(bank);
                var delta = _movement * 1.5f;
                if (!manualYaw)
                {
                    float dx = (c * delta.X + s * delta.Y) / Max(.35f, (float)Cos(_elevation));
                    _heading = Wrap(heading + Limit(Wrap(_heading - heading) + dx, -MaxLead, MaxLead));
                }
                if (!manualPitch)
                    _elevation = Limit(_elevation + c * delta.Y - s * delta.X, -MaxElevation, MaxElevation);
                _movement = Vector2.Zero;
            }

            Turn = Wrap(_heading - heading);
            Climb = _elevation - elevation;
            var target = new Vector3((float)(Sin(_heading) * Cos(_elevation)), (float)Sin(_elevation),
                (float)(Cos(_heading) * Cos(_elevation)));
            var local = Vector3.Transform(target, Quaternion.Conjugate(plane.Attitude));
            // HUD travel at a 68-degree vertical FOV. Clamp only the marker at the edge.
            const float halfHeight = .67451f; // tan(68 degrees / 2)
            var projection = new Vector2(local.X / (.44f * halfHeight * _aspect), local.Y / (.60f * halfHeight));
            Cursor = projection / Max(Max(.01f, local.Z), projection.Length());
        }
    }
}
