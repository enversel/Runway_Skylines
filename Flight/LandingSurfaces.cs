using System;
using System.Collections.Generic;
using System.Numerics;

namespace RunwaySkylines.Flight
{
    // One-sided road deck surfaces, independent of Unity and the game simulation.
    // Never replace the terrain heightmap: an aircraft or camera underneath a
    // bridge must still be supported by the original ground or a lower deck.
    public sealed class LandingSurfaces
    {
        private const float CellSize = 64f;
        private readonly List<Triangle> _triangles = new List<Triangle>();
        private readonly Dictionary<long, List<Triangle>> _cells = new Dictionary<long, List<Triangle>>();

        private static int Cell(float coordinate) => (int)Math.Floor(coordinate / CellSize);
        private static long Key(int x, int z) => ((long)x << 32) | (uint)z;
        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private static bool Finite(Vector3 v) => Finite(v.X) && Finite(v.Y) && Finite(v.Z);

        private readonly struct Triangle
        {
            public readonly Vector3 A, B, C, Normal;
            public Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                A = a; B = b; C = c; Normal = Vector3.Cross(b - a, c - a);
            }
            public bool Height(float x, float z, out float y)
            {
                y = 0;
                float u = ((x - A.X) * (C.Z - A.Z) - (z - A.Z) * (C.X - A.X)) / -Normal.Y;
                float v = ((B.X - A.X) * (z - A.Z) - (B.Z - A.Z) * (x - A.X)) / -Normal.Y;
                if (u < -.0001f || v < -.0001f || u + v > 1.0001f) return false;
                y = A.Y + (B.Y - A.Y) * u + (C.Y - A.Y) * v;
                return Finite(y);
            }
            public float PlaneHeight(float x, float z) =>
                A.Y - (Normal.X * (x - A.X) + Normal.Z * (z - A.Z)) / Normal.Y;
            public bool Ray(Vector3 origin, Vector3 direction, out float t, out Vector3 hit)
            {
                t = 0; hit = default;
                float denominator = Vector3.Dot(Normal, direction);
                if (Math.Abs(denominator) < .000001f) return false;
                t = Vector3.Dot(Normal, A - origin) / denominator;
                if (t < 0 || !Finite(t)) return false;
                hit = origin + direction * t;
                return Height(hit.X, hit.Z, out _);
            }
        }

        public void Clear() { _triangles.Clear(); _cells.Clear(); }
        public int Count => _triangles.Count;
        public void AddStrip(Vector3 left0, Vector3 right0, Vector3 left1, Vector3 right1)
        {
            Add(left0, right0, left1);
            Add(right0, right1, left1);
        }

        // The game's car paths supply a true 3D drivable ribbon. Use the
        // measured road lane width; 5cm overlap handles lane-boundary seams.
        public void AddRoadLane(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width)
        {
            if (!Finite(a) || !Finite(b) || !Finite(c) || !Finite(d) ||
                !Finite(width) || width < .5f || width > 16f) return;
            float length = Vector3.Distance(a,b) + Vector3.Distance(b,c) + Vector3.Distance(c,d);
            if (!Finite(length) || length < .05f || length > 2048f) return;
            int steps = (int)Math.Max(2f, Math.Min(512f, Math.Ceiling(length / 2f)));
            Vector3 previousLeft = default, previousRight = default;
            bool previousValid = false;
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps, u = 1f - t;
                Vector3 p = u*u*u*a + 3f*u*u*t*b + 3f*u*t*t*c + t*t*t*d;
                Vector3 tangent = u*u*(b-a) + 2f*u*t*(c-b) + t*t*(d-c);
                var side = new Vector3(tangent.Z, 0, -tangent.X);
                if (side.LengthSquared() < .00001f)
                    side = new Vector3(d.Z-a.Z, 0, a.X-d.X);
                if (side.LengthSquared() < .00001f) { previousValid = false; continue; }
                side = Vector3.Normalize(side) * (width * .5f + .05f);
                var left = p - side; var right = p + side;
                if (previousValid) AddStrip(previousLeft, previousRight, left, right);
                previousLeft = left; previousRight = right; previousValid = true;
            }
        }

        // Ground contact follows a connected surface, not just a height below
        // last frame. A graded approach can rise or drop each frame; a stacked
        // overpass must still not be selected from a road underneath it.
        public float FollowGround(Vector3 previousWheel, float x, float z,
            Func<float, float, float> terrain, out bool onPreviousDeck, out bool onConnectedDeck)
        {
            float previousTerrain = terrain(previousWheel.X, previousWheel.Z);
            onPreviousDeck = previousWheel.Y > previousTerrain + .15f;
            onConnectedDeck = false;
            float distance = (float)Math.Sqrt((x-previousWheel.X)*(x-previousWheel.X) +
                (z-previousWheel.Z)*(z-previousWheel.Z));
            float tolerance = .24f + distance * .75f;
            float best = terrain(x,z);
            if (!_cells.TryGetValue(Key(Cell(x), Cell(z)), out var list)) return best;
            foreach (var tri in list)
            {
                if (!tri.Height(x,z,out float y) || y < best ||
                    Math.Abs(y-previousWheel.Y) > tolerance) continue;
                // Extrapolate the plane by one short simulation step. If it
                // cannot meet the previous wheel, it is another vertical layer.
                float oldY = tri.PlaneHeight(previousWheel.X, previousWheel.Z);
                if (!Finite(oldY) || Math.Abs(oldY-previousWheel.Y) > .24f) continue;
                best = y;
                onConnectedDeck = true;
            }
            return best;
        }

        private void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            if (!Finite(a) || !Finite(b) || !Finite(c)) return;
            var tri = new Triangle(a, b, c);
            // Vertical curb/wall/degenerate projections are not landing surfaces.
            if (Math.Abs(tri.Normal.Y) < .0001f) return;
            int loX = Cell(Math.Min(a.X, Math.Min(b.X, c.X)));
            int hiX = Cell(Math.Max(a.X, Math.Max(b.X, c.X)));
            int loZ = Cell(Math.Min(a.Z, Math.Min(b.Z, c.Z)));
            int hiZ = Cell(Math.Max(a.Z, Math.Max(b.Z, c.Z)));
            if (hiX - loX > 64 || hiZ - loZ > 64) return; // reject corrupt giant geometry
            _triangles.Add(tri);
            for (int x = loX; x <= hiX; x++)
                for (int z = loZ; z <= hiZ; z++)
                {
                    long key = Key(x, z);
                    if (!_cells.TryGetValue(key, out var list))
                        _cells[key] = list = new List<Triangle>();
                    list.Add(tri);
                }
        }

        public float HeightBelow(float x, float z, float ceiling, Func<float, float, float> terrain)
        {
            float ground = terrain(x, z);
            if (!_cells.TryGetValue(Key(Cell(x), Cell(z)), out var list)) return ground;
            float best = ground;
            foreach (var tri in list)
                if (tri.Height(x, z, out float y) && y <= ceiling && y > best)
                    best = y;
            return best;
        }

        // First visible deck intersected from above, compared to the original
        // terrain ray. The sorted vertical reference is not the ground ray's XZ.
        public Vector3? Pick(Vector3 origin, Vector3 direction, Vector3? terrainHit,
            Func<float, float, float> terrain)
        {
            if (direction.Y >= -.001f) return terrainHit;
            float best = terrainHit.HasValue ? Vector3.Dot(terrainHit.Value - origin, direction) /
                direction.LengthSquared() : 24000f;
            Vector3? result = terrainHit;
            foreach (var tri in _triangles)
                if (tri.Ray(origin, direction, out float t, out Vector3 hit) && t < best &&
                    hit.Y >= terrain(hit.X, hit.Z) + .025f)
                { best = t; result = hit; }
            return result;
        }
    }
}
