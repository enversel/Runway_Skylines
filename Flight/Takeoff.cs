using System;
using System.Numerics;

namespace RunwaySkylines.Flight
{
    public enum Stage { Closed, Preview, Placed, Flying }

    public sealed class Takeoff
    {
        public Stage Stage { get; private set; } = Stage.Preview;
        public Vector3? Point { get; private set; }
        public float Heading { get; private set; }
        public FlightSession Session { get; private set; }

        public Takeoff(float heading) { Heading = heading; }

        public void Move(Vector3? ground, float angleDelta)
        {
            if (Stage != Stage.Preview) return;
            Point = ground;
            Heading = (float)Math.IEEERemainder(Heading + angleDelta, 2 * Math.PI);
        }

        public void Place()
        {
            if (Stage == Stage.Preview && Point.HasValue) Stage = Stage.Placed;
        }

        public void Reposition()
        {
            if (Stage == Stage.Placed) Stage = Stage.Preview;
        }

        public bool Launch()
        {
            if (Stage != Stage.Placed) return false;
            Session = new FlightSession(Point.Value, Heading);
            Stage = Stage.Flying;
            return true;
        }

        public static Vector3? Pick(Vector3 origin, Vector3 direction, Func<float, float, float> height)
        {
            // Intersect the visible terrain rather than a sea-level plane.
            if (direction.Y >= -.001f) return null;
            float lo = 0;
            for (int i = 0; i < 256; ++i)
            {
                Vector3 p = origin + direction * lo;
                float gap = p.Y - height(p.X, p.Z);
                if (gap <= 0) return null;
                float hi = lo + FlightMath.Limit(gap * .7f, .5f, 512f);
                if (hi > 24000) return null;
                p = origin + direction * hi;
                if (p.Y <= height(p.X, p.Z))
                {
                    for (int j = 0; j < 14; ++j)
                    {
                        float mid = .5f * (lo + hi);
                        p = origin + direction * mid;
                        if (p.Y > height(p.X, p.Z)) lo = mid;
                        else hi = mid;
                    }
                    p = origin + direction * hi;
                    p.Y = height(p.X, p.Z);
                    return p;
                }
                lo = hi;
            }
            return null;
        }
    }
}
