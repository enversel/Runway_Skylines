using System;
using System.Collections.Generic;
using System.Numerics;

namespace RunwaySkylines.Flight
{
    // Visual mesh partition for the approved packed game artwork. The four
    // wing atlas tiles carry the painted panel boundary. No flight physics,
    // hitboxes, or other aircraft systems depend on this mesh.
    public static class WingVisual
    {
        // Match the existing painted outer panel in the RSM4 wing textures.
        // Coordinates are local to the graphical aircraft.
        public const float Inner = 2.74f, Outer = 4.92f;
        public const float InnerZ = -.938f, OuterZ = -.500f;
        private const float InnerY = -.408f, OuterY = -.161f;
        public static Vector3 Hinge(int side) => new Vector3(side * Inner, InnerY, InnerZ);
        public static Vector3 Axis(int side) => Vector3.Normalize(
            new Vector3(side * (Outer - Inner), OuterY - InnerY, OuterZ - InnerZ));

        public readonly struct Vertex
        {
            public readonly Vector3 Position, Normal;
            public readonly Vector2 UV;
            public Vertex(Vector3 p, Vector3 n, Vector2 uv) { Position = p; Normal = n; UV = uv; }
            public static Vertex Lerp(Vertex a, Vertex b, float t)
            {
                var n = Vector3.Lerp(a.Normal, b.Normal, t);
                if (n.LengthSquared() > 1e-12f) n = Vector3.Normalize(n);
                return new Vertex(Vector3.Lerp(a.Position, b.Position, t), n, Vector2.Lerp(a.UV, b.UV, t));
            }
        }
        public sealed class Part
        {
            public readonly List<Vertex> Vertices = new List<Vertex>();
            public readonly List<int> Indices = new List<int>();
            internal void Polygon(List<Vertex> v)
            {
                if (v.Count < 3) return;
                int start = Vertices.Count;
                Vertices.AddRange(v);
                for (int i = 1; i + 1 < v.Count; ++i)
                {
                    if (Vector3.Cross(v[i].Position - v[0].Position,
                        v[i+1].Position - v[0].Position).LengthSquared() < 1e-16f) continue;
                    Indices.Add(start); Indices.Add(start + i); Indices.Add(start + i + 1);
                }
            }
        }
        public sealed class Parts
        {
            public readonly Part Body = new Part(), Positive = new Part(), Negative = new Part();
        }

        private static int WingTile(Vertex v)
        {
            int x = (int)Math.Floor(v.UV.X * 4), y = (int)Math.Floor((1 - v.UV.Y) * 3);
            return (x == 0 || x == 1) && (y == 1 || y == 2) ? x + y*4 : -1;
        }

        private static float Distance(Vertex v, int side, int boundary)
        {
            float x = side * v.Position.X;
            if (boundary == 0) return x - Inner;
            if (boundary == 1) return Outer - x;
            return InnerZ + (OuterZ-InnerZ) * (x-Inner)/(Outer-Inner) - v.Position.Z;
        }

        private static List<Vertex> Clip(List<Vertex> polygon, int side, int boundary, bool accept)
        {
            var result = new List<Vertex>(polygon.Count + 1);
            if (polygon.Count == 0) return result;
            Vertex a = polygon[polygon.Count - 1];
            float da = Distance(a, side, boundary);
            bool insideA = accept ? da >= 0 : da < 0;
            foreach (var b in polygon)
            {
                float db = Distance(b, side, boundary);
                bool insideB = accept ? db >= 0 : db < 0;
                if (insideA != insideB)
                    result.Add(Vertex.Lerp(a, b, da/(da-db)));
                if (insideB) result.Add(b);
                a = b; da = db; insideA = insideB;
            }
            return result;
        }

        public static Parts Split(Vertex[] vertices, int[] indices)
        {
            var result = new Parts();
            result.Body.Vertices.AddRange(vertices);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int ia=indices[i], ib=indices[i+1], ic=indices[i+2];
                Vertex a=vertices[ia], b=vertices[ib], c=vertices[ic];
                int tile=WingTile(a), side = a.Position.X >= 0 ? 1 : -1;
                if (tile < 0 || WingTile(b) != tile || WingTile(c) != tile ||
                    side*a.Position.X < 1 || side*b.Position.X < 1 || side*c.Position.X < 1 ||
                    Math.Max(side*a.Position.X, Math.Max(side*b.Position.X, side*c.Position.X)) < Inner ||
                    Math.Min(side*a.Position.X, Math.Min(side*b.Position.X, side*c.Position.X)) > Outer ||
                    (Distance(a,side,2) < 0 && Distance(b,side,2) < 0 && Distance(c,side,2) < 0))
                {
                    result.Body.Indices.Add(ia); result.Body.Indices.Add(ib); result.Body.Indices.Add(ic);
                    continue;
                }
                var clip = new List<Vertex> { a, b, c };
                // Disjoint outside pieces remain part of the existing fixed skin.
                // The remaining polygon is the movable original panel, not an
                // overlaid duplicate. Interpolated UVs maintain the exact paint.
                for (int plane=0; plane<3 && clip.Count>=3; ++plane)
                {
                    result.Body.Polygon(Clip(clip, side, plane, false));
                    clip=Clip(clip,side,plane,true);
                }
                (side>0 ? result.Positive : result.Negative).Polygon(clip);
            }
            return result;
        }
    }
}
