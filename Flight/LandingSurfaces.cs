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
