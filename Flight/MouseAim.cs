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
        private const float HalfHeight = .67451f; // tan(68 degrees / 2)
        private float HorizontalScale => .44f * HalfHeight * _aspect;
        private const float VerticalScale = .60f * HalfHeight;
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

        private Vector3 Direction() => new Vector3((float)(Sin(_heading) * Cos(_elevation)),
            (float)Sin(_elevation), (float)(Cos(_heading) * Cos(_elevation)));

        private Vector2 Project(Vector3 local)
        {
            var projection = new Vector2(local.X / HorizontalScale, local.Y / VerticalScale);
            return projection / Max(Max(.01f, local.Z), projection.Length());
        }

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
                // New mouse movement starts from the visible marker, not an invisible
                // excess target outside the viewport. Between movements hold world direction.
                var marker = Project(Vector3.Transform(Direction(), Quaternion.Conjugate(plane.Attitude)));
                var delta = _movement * 1.5f;
                var ray = Vector3.Normalize(new Vector3(marker.X * HorizontalScale + delta.X,
                    marker.Y * VerticalScale + delta.Y, 1));
                var world = Vector3.Transform(ray, plane.Attitude);
                if (!manualYaw)
                    _heading = Wrap(heading + Limit(Wrap((float)Atan2(world.X, world.Z) - heading), -MaxLead, MaxLead));
                if (!manualPitch)
                    _elevation = Limit((float)Asin(Limit(world.Y, -1, 1)), -MaxElevation, MaxElevation);
                _movement = Vector2.Zero;
            }

            Turn = Wrap(_heading - heading);
            Climb = _elevation - elevation;
            Cursor = Project(Vector3.Transform(Direction(), Quaternion.Conjugate(plane.Attitude)));
        }
    }
}
