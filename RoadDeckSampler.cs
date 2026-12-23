using System;
using System.Collections.Generic;
using Colossal.Collections;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using RunwaySkylines.Flight;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using NVector = System.Numerics.Vector3;

namespace RunwaySkylines
{
    // Read only: use the same bounded network tree API as Metro Studio's RoadSnap.
    // Cache the rendered edge's actual left/right boundary curves (two half edges);
    // their 3D coordinates include grade and bridge height, not terrain height.
    internal sealed class RoadDeckSampler
    {
        private readonly EntityManager _em;
        private readonly global::Game.Net.SearchSystem _search;
        private readonly HashSet<Entity> _seen = new HashSet<Entity>();
        private float2 _min, _max;
        private float _refreshAt = -1;
        private bool _warned, _reportedLanes;
        private readonly CrossSection[] _endSections = new CrossSection[4];
        private int _endCount;
        public LandingSurfaces Surfaces { get; } = new LandingSurfaces();

        public RoadDeckSampler(World world)
        {
            _em = world.EntityManager;
            _search = world.GetOrCreateSystemManaged<global::Game.Net.SearchSystem>();
        }

        private struct Iterator : INativeQuadTreeIterator<Entity, QuadTreeBoundsXZ>
        {
            public Bounds2 Bounds;
            public NativeList<Entity> Hits;
            public bool Intersect(QuadTreeBoundsXZ bounds)
                => MathUtils.Intersect(bounds.m_Bounds.xz, Bounds);
            public void Iterate(QuadTreeBoundsXZ bounds, Entity entity)
            {
                if (MathUtils.Intersect(bounds.m_Bounds.xz, Bounds)) Hits.Add(entity);
            }
        }

        public void Refresh(NVector a, NVector b, float radius, float now)
        {
            var aa = new float2(a.X, a.Z);
            var bb = new float2(b.X, b.Z);
            var min = math.min(aa, bb) - radius;
            var max = math.max(aa, bb) + radius;
            // At most a few main-thread tree queries per second unless the
            // camera or aircraft leaves the cached coverage.
            if (now < _refreshAt && math.all(min >= _min) && math.all(max <= _max)) return;
            _min = min - 64f;
            _max = max + 64f;
            _refreshAt = now + .5f;
            Surfaces.Clear();
            _seen.Clear();
            if (_search == null) return;
            try { ReadTree(); }
            catch (Exception ex)
            {
                // A missing/changed SDK surface cannot stop ordinary terrain flight.
                Surfaces.Clear();
                if (!_warned)
                {
                    _warned = true;
                    Mod.Log.Info("Runway Skylines road deck sampling unavailable; terrain fallback: " + ex.Message);
                }
            }
        }

        private void ReadTree()
        {
            var tree = _search.GetNetSearchTree(true, out var deps);
            deps.Complete();
            using var hits = new NativeList<Entity>(32, Allocator.Temp);
            var iterator = new Iterator { Bounds = new Bounds2(_min, _max), Hits = hits };
            tree.Iterate(ref iterator);
            int laneStrips = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                Entity e = hits[i];
                if (!_seen.Add(e) || !_em.HasComponent<Edge>(e) || !_em.HasComponent<Road>(e) ||
                    _em.HasComponent<Temp>(e) || _em.HasComponent<Deleted>(e) ||
                    !_em.HasComponent<Composition>(e)) continue;
                var comp = _em.GetComponentData<Composition>(e).m_Edge;
                if (comp == Entity.Null || !_em.HasComponent<NetCompositionData>(comp)) continue;
                var flags = _em.GetComponentData<NetCompositionData>(comp).m_Flags.m_General;
                if ((flags & CompositionFlags.General.Tunnel) != 0) continue;
                // CarLane curves describe the path on which the game actually
                // moves cars, including graded/elevated approaches. Use their
                // measured lane width as additional supporting surface; some
                // rendered edge boundaries follow a retaining wall, not its deck.
                int lanes = AddCarLanes(e);
                laneStrips += lanes;
                // An owned road may be a building's hidden network. Include
                // only its actual live car-lane strips, not the whole footprint.
                if (_em.HasComponent<Owner>(e) || !_em.HasComponent<EdgeGeometry>(e)) continue;
                var geometry = _em.GetComponentData<EdgeGeometry>(e);
                _endCount = 0;
                Add(geometry.m_Start.m_Left, geometry.m_Start.m_Right);
                Add(geometry.m_End.m_Left, geometry.m_End.m_Right);
                // EdgeGeometry may be trimmed at the node. Extend its nearest
                // matching section to the edge's logical endpoint to bridge
                // short ordinary node seams without a fake tall terrain slab.
                if (_em.HasComponent<Curve>(e))
                {
                    var curve = _em.GetComponentData<Curve>(e).m_Bezier;
                    FillNode(Convert(curve.a));
                    FillNode(Convert(curve.d));
                }
            }
            if (!_reportedLanes && laneStrips > 0)
            {
                _reportedLanes = true;
                Mod.Log.Info($"Runway Skylines road support: {laneStrips} live car-lane curves, {Surfaces.Count} surface triangles.");
            }
        }

        private int AddCarLanes(Entity edge)
        {
            if (!_em.HasBuffer<Game.Net.SubLane>(edge)) return 0;
            var lanes = _em.GetBuffer<Game.Net.SubLane>(edge, true);
            int count = 0;
            for (int i = 0; i < lanes.Length; i++)
            {
                Entity lane = lanes[i].m_SubLane;
                if (!_em.HasComponent<Game.Net.CarLane>(lane) || !_em.HasComponent<Curve>(lane) ||
                    !_em.HasComponent<PrefabRef>(lane) || _em.HasComponent<Temp>(lane) ||
                    _em.HasComponent<Deleted>(lane)) continue;
                Entity prefab = _em.GetComponentData<PrefabRef>(lane).m_Prefab;
                if (!_em.HasComponent<NetLaneData>(prefab)) continue;
                float width = _em.GetComponentData<NetLaneData>(prefab).m_Width;
                if (!math.isfinite(width) || width < .5f || width > 16f) continue;
                var curve = _em.GetComponentData<Curve>(lane).m_Bezier;
                int before = Surfaces.Count;
                Surfaces.AddRoadLane(Convert(curve.a), Convert(curve.b),
                    Convert(curve.c), Convert(curve.d), width);
                if (Surfaces.Count > before) count++;
            }
            return count;
        }

        private readonly struct CrossSection
        {
            public readonly NVector Left, Right;
            public NVector Middle => (Left + Right) * .5f;
            public CrossSection(NVector left, NVector right) { Left = left; Right = right; }
        }

        private void FillNode(NVector node)
        {
            int closest = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < _endCount; i++)
            {
                float distance = NVector.DistanceSquared(node, _endSections[i].Middle);
                if (distance < best) { best = distance; closest = i; }
            }
            if (closest < 0 || best < .0025f || best > 225f) return;
            var section = _endSections[closest];
            var offset = node - section.Middle;
            Surfaces.AddStrip(section.Left, section.Right, section.Left + offset, section.Right + offset);
        }

        private static NVector Convert(float3 p) => new NVector(p.x, p.y, p.z);
        private void Add(Bezier4x3 left, Bezier4x3 right)
        {
            if (!math.all(math.isfinite(left.a)) || !math.all(math.isfinite(left.b)) ||
                !math.all(math.isfinite(left.c)) || !math.all(math.isfinite(left.d)) ||
                !math.all(math.isfinite(right.a)) || !math.all(math.isfinite(right.b)) ||
                !math.all(math.isfinite(right.c)) || !math.all(math.isfinite(right.d))) return;
            // Pair matching endpoints even when a game's half-edge boundary
            // curves happen to run in opposite directions.
            bool reverse = math.distancesq(left.a.xz, right.d.xz) + math.distancesq(left.d.xz, right.a.xz) <
                math.distancesq(left.a.xz, right.a.xz) + math.distancesq(left.d.xz, right.d.xz);
            float length = math.max(
                math.distance(left.a, left.b) + math.distance(left.b, left.c) + math.distance(left.c, left.d),
                math.distance(right.a, right.b) + math.distance(right.b, right.c) + math.distance(right.c, right.d));
            int steps = (int)math.clamp(math.ceil(length / 4f), 4f, 96f);
            var l0 = Convert(left.a);
            var r0 = Convert(reverse ? right.d : right.a);
            _endSections[_endCount++] = new CrossSection(l0, r0);
            for (int j = 1; j <= steps; j++)
            {
                float t = (float)j / steps;
                var l1 = Convert(MathUtils.Position(left, t));
                var r1 = Convert(MathUtils.Position(right, reverse ? 1f - t : t));
                Surfaces.AddStrip(l0, r0, l1, r1);
                l0 = l1; r0 = r1;
            }
            _endSections[_endCount++] = new CrossSection(l0, r0);
        }
    }
}
