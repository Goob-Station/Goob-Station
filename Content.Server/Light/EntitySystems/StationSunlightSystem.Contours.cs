// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Shared.Light;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Physics.Systems;

namespace Content.Server.Light.EntitySystems;

public sealed partial class StationSunlightSystem
{
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;

    private void PrepareContours(MapSunlight map)
    {
        // Only glass needs the extra transverse area: its penumbra can reach the viewing bounds.
        var bounds = map.Bounds;
        var queryBounds = _filterGlass
            ? new Box2(bounds.Left, bounds.Bottom - GridPadding, bounds.Right, bounds.Top + GridPadding)
            : bounds;
        var state = new ContourQuery(this, bounds);
        foreach (var grid in _maps.GetAllGrids(map.MapId))
        {
            if (!TryComp<BroadphaseComponent>(grid, out var broadphase))
                continue;

            var toWorld = _transform.GetWorldMatrix(Transform(grid));
            var toSun = toWorld * _worldToSun;
            var localBounds = grid.Comp.LocalAABB.Enlarged(GridPadding);
            var gridBounds = toSun.TransformBox(localBounds);
            if (gridBounds.Left >= queryBounds.Right || gridBounds.Bottom >= queryBounds.Top
                || gridBounds.Top <= queryBounds.Bottom)
                continue;

            if (TryPrepareMovingGrid(map, new SunlightGrid((grid.Owner, broadphase), toWorld, localBounds)))
                continue;

            // A grid upstream of the viewer can cast a shadow even when the client has not loaded it.
            var sampleBounds = new Box2(gridBounds.Left, Math.Max(queryBounds.Bottom, gridBounds.Bottom),
                Math.Min(queryBounds.Right, gridBounds.Right), Math.Min(queryBounds.Top, gridBounds.Top));
            Matrix3x2.Invert(toSun, out var sunToGrid);
            var query = sunToGrid.TransformBox(sampleBounds);
            state.GridToSun = toSun;
            state.Glass.Clear();
            broadphase.StaticTree.QueryAabb(ref state, CollectFixture, query, approx: true);
            broadphase.DynamicTree.QueryAabb(ref state, CollectFixture, query, approx: true);
            if (state.Glass.Count > 0)
                map.ProjectionSources.Add(new ProjectionSource(grid.Owner, toWorld, SunlightGlassRuns.Join(state.Glass)));
        }

        map.MovingGridIds = map.MovingGrids.Select(uid => GetNetEntity(uid)).Order().ToArray();
        map.Envelope = SunlightEnvelope.Build(state.Edges);
    }

    // Classify transmission and opacity at the fixture so opening a door naturally removes its shadow.
    private static bool CollectFixture(ref ContourQuery state, in FixtureProxy proxy)
    {
        var fixture = proxy.Fixture;
        if (!fixture.Hard)
            return true;

        if (state.System.TryGetGlassTransmission(proxy.Entity, out var transmission)
            && fixture.Shape is PolygonShape { VertexCount: >= 3 } glass)
            state.Glass.Add(state.System.ToLocalProjection(proxy.Entity, glass, transmission));

        if (!state.System.IsOpaque(proxy))
            return true;

        var pose = state.System._physics.GetLocalPhysicsTransform(proxy.Entity);
        if (fixture.Shape is PhysShapeCircle circle)
        {
            var center = Vector2.Transform(Robust.Shared.Physics.Transform.Mul(pose, circle.Position), state.GridToSun);
            AddCircleEdges(ref state, center, circle.Radius);
            return true;
        }

        if (fixture.Shape is not PolygonShape { VertexCount: >= 3 } polygon)
            return true;

        Span<Vector2> points = stackalloc Vector2[polygon.VertexCount];
        for (var i = 0; i < points.Length; i++)
            points[i] = Vector2.Transform(Robust.Shared.Physics.Transform.Mul(pose, polygon.Vertices[i]), state.GridToSun);

        for (var i = 0; i < points.Length; i++)
            AddFrontEdge(ref state, points[i], points[(i + 1) % points.Length]);

        return true;
    }

    private static void AddCircleEdges(ref ContourQuery state, Vector2 center, float radius)
    {
        // Sample the sun-facing semicircle so circular fixtures use the same envelope as walls.
        const int segments = 12;
        var previous = center + Vector2.UnitY * radius;
        for (var i = 1; i <= segments; i++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI * i / segments);
            var point = center + new Vector2(-sin, cos) * radius;
            AddFrontEdge(ref state, previous, point);
            previous = point;
        }
    }

    private static void AddFrontEdge(ref ContourQuery state, Vector2 a, Vector2 b)
    {
        // Counter-clockwise contours face the incoming light on edges with decreasing offset.
        if (a.Y > b.Y && Math.Min(a.X, b.X) < state.Bounds.Right
            && a.Y > state.Bounds.Bottom && b.Y < state.Bounds.Top)
            state.Edges.Add(SunlightSegment.FromPoints(a, b));
    }

    private SunlightRegion ClipRegion(SunlightRegion region)
    {
        var envelope = _mapSunlight[region.Map].Envelope;
        Span<SunlightEnvelope.ViewSlice> slices = stackalloc SunlightEnvelope.ViewSlice[3];
        var count = SunlightEnvelope.GetViewSlices(region.Bounds, _worldToSun, slices);
        var shapes = new List<SunlightTrapezoid>();
        SunlightEnvelope.ClipEnvelope(envelope, slices[..count], shapes);
        return region with { Trapezoids = shapes.ToArray() };
    }

    private struct ContourQuery(StationSunlightSystem system, Box2 bounds)
    {
        public readonly StationSunlightSystem System = system;
        public readonly Box2 Bounds = bounds;
        public readonly List<SunlightSegment> Edges = new();
        public readonly List<SunlightProjectionPolygon> Glass = new();
        public Matrix3x2 GridToSun;
    }
}
