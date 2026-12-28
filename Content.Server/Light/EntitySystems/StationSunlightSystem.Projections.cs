// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Server.Shuttles.Components;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Dynamics;

namespace Content.Server.Light.EntitySystems;

public sealed partial class StationSunlightSystem
{
    private const int MaxMovingPolygonsPerMap = 256;
    private const float MaxMovingGridSide = 96f;
    private static readonly TimeSpan MotionHold = TimeSpan.FromSeconds(1);
    private readonly Dictionary<EntityUid, TimeSpan> _movingUntil = new();
    private bool _predictMovingGrids;
    private bool _filterGlass;

    private void OnGridMoved(ref MoveEvent args)
    {
        if (args.Component.GridUid != args.Sender || args.ParentChanged
            || args.OldPosition == args.NewPosition && args.OldRotation == args.NewRotation)
            return;

        _movingUntil[args.Sender] = _timing.CurTime + MotionHold;
    }

    // Confine pose prediction to nearby small grids so rendering motion does not inflate snapshot cost.
    private bool CanPredictGrid(SunlightGrid grid)
    {
        if (!_predictMovingGrids || grid.LocalBounds.Width > MaxMovingGridSide || grid.LocalBounds.Height > MaxMovingGridSide)
            return false;

        var uid = grid.Broadphase.Owner;
        if (_movingUntil.ContainsKey(uid))
            return true;

        if (TryComp(uid, out PhysicsComponent? body)
            && (Math.Abs(body.AngularVelocity) > 0.001f || body.LinearVelocity.LengthSquared() > 0.0001f))
            return true;

        // Keep docked or stopped shuttles ready so the first rendered frame of a turn already has local contours.
        return TryComp(uid, out ShuttleComponent? shuttle) && shuttle.Enabled
            && (shuttle.AngularThrust > 0f || Array.Exists(shuttle.LinearThrust, static value => value > 0f));
    }

    private bool TryPrepareMovingGrid(MapSunlight map, SunlightGrid grid)
    {
        var budget = MaxMovingPolygonsPerMap - map.MovingPolygonCount;
        if (budget <= 0 || !CanPredictGrid(grid))
            return false;

        var worldBounds = grid.ToWorld.TransformBox(grid.LocalBounds);
        if (!map.ViewBounds.Any(view => view.Intersects(worldBounds)))
            return false;

        // Collect a complete small grid so a fast rotation can expose a contour that faced away at sample time.
        var capture = new MovingGridCapture(this, budget);
        grid.Broadphase.Comp!.StaticTree.QueryAabb(ref capture, CollectMovingFixture, grid.LocalBounds, approx: true);
        if (!capture.Incomplete)
            grid.Broadphase.Comp.DynamicTree.QueryAabb(ref capture, CollectMovingFixture, grid.LocalBounds, approx: true);

        if (capture.Incomplete || capture.Polygons.Count == 0)
            return false;

        map.MovingGrids.Add(grid.Broadphase.Owner);
        map.MovingPolygonCount += capture.Polygons.Count;
        map.ProjectionSources.Add(new ProjectionSource(grid.Broadphase.Owner, grid.ToWorld, SunlightGlassRuns.Join(capture.Polygons)));
        return true;
    }

    private static bool CollectMovingFixture(ref MovingGridCapture capture, in FixtureProxy proxy)
    {
        if (!proxy.Fixture.Hard)
            return true;

        var opaque = capture.System.IsOpaque(proxy);
        if (!capture.System.TryGetGlassTransmission(proxy.Entity, out var transmission) && !opaque)
            return true;

        if (proxy.Fixture.Shape is not PolygonShape { VertexCount: >= 3 } polygon || capture.Polygons.Count >= capture.Budget)
        {
            capture.Incomplete = true;
            return false;
        }

        capture.Polygons.Add(capture.System.ToLocalProjection(proxy.Entity, polygon, opaque ? Color.Black : transmission));
        return true;
    }

    private bool IsOpaque(in FixtureProxy proxy)
    {
        var filter = _solar.SunlightFilter;
        return (proxy.Fixture.CollisionLayer & filter.MaskBits) != 0 && filter.IsIgnored?.Invoke(proxy.Entity) != true;
    }

    private bool TryGetGlassTransmission(EntityUid uid, out Color transmission)
    {
        transmission = default;
        if (!_filterGlass || !TryComp(uid, out SunlightTransmissionComponent? pane) || !Transform(uid).Anchored
            || !TryComp(uid, out PhysicsComponent? body) || !body.CanCollide)
            return false;

        transmission = pane.Transmission.WithAlpha(1f);
        return true;
    }

    private SunlightProjectionPolygon ToLocalProjection(EntityUid uid, PolygonShape polygon, Color transmission)
    {
        var pose = _physics.GetLocalPhysicsTransform(uid);
        var points = new Vector2[polygon.VertexCount];
        for (var i = 0; i < points.Length; i++)
            points[i] = Robust.Shared.Physics.Transform.Mul(pose, polygon.Vertices[i]);

        return new SunlightProjectionPolygon(points, transmission);
    }

    private SunlightProjectionSet[]? GetRecipientProjections(List<SunlightRegion> regions)
    {
        List<SunlightProjectionSet>? sets = null;
        foreach (var grouped in regions.GroupBy(static region => region.Map))
        {
            var map = _mapSunlight[grouped.Key];
            if (map.ProjectionSources.Count == 0)
                continue;

            var bounds = grouped.Select(static region => region.Bounds).ToArray();
            var (groups, frozen, livePartition) = ClipProjectionSources(map, bounds);
            if (groups.Length != 0 || frozen.Length != 0 || map.MovingGridIds.Length != 0)
                (sets ??= []).Add(new SunlightProjectionSet(grouped.Key, map.MovingGridIds, groups, frozen, livePartition));
        }

        return sets?.ToArray();
    }

    // Keep distant sources out of the client payload while retaining the light that reaches its view.
    private (SunlightProjectionGroup[], SunlightProjectionPolygon[], ulong) ClipProjectionSources(MapSunlight map, Box2[] views)
    {
        var depth = views.Max(view => SunlightProjectionGeometry.FarDepth(view, _direction));
        var groups = new List<SunlightProjectionGroup>();
        var frozen = new List<SunlightProjectionPolygon>();
        ulong livePartition = 0;
        Span<SunlightGlassStrip> strips = stackalloc SunlightGlassStrip[SunlightProjectionGeometry.MaxGlassStrips];
        Span<Vector2> glassContour = stackalloc Vector2[SunlightProjectionGeometry.MaxVertices];
        Span<Vector2> projected = stackalloc Vector2[SunlightProjectionGeometry.MaxVertices];
        Span<Vector2> clipped = stackalloc Vector2[SunlightProjectionGeometry.MaxVertices];
        Span<Vector2> clipScratch = stackalloc Vector2[SunlightProjectionGeometry.MaxVertices];

        foreach (var source in map.ProjectionSources)
        {
            List<SunlightProjectionPolygon>? local = null;
            NetEntity? grid = null;
            foreach (var polygon in source.Polygons)
            {
                var worldBounds = source.ToWorld.TransformBox(SunlightProjectionGeometry.Bounds(polygon.Points));
                if (_predictMovingGrids && views.Any(view => view.Contains(worldBounds)))
                {
                    (local ??= []).Add(polygon);
                    grid ??= GetNetEntity(source.Grid);
                    livePartition = unchecked(livePartition + LivePolygonKey(grid.Value, polygon));
                    continue;
                }

                // Far geometry is sent as its effect inside the receiving area, without its source contour.
                if (polygon.Transmission == Color.Black)
                {
                    var count = SunlightProjectionGeometry.Project(polygon.Points, source.ToWorld, _direction, depth, projected);
                    AddFrozenProjection(projected[..count], views, clipped, clipScratch, polygon.Transmission, null, frozen);
                    continue;
                }

                var stripCount = SunlightProjectionGeometry.GetGlassStrips(polygon.Points, source.ToWorld,
                    _direction, depth, strips, glassContour);
                foreach (var strip in strips[..stripCount])
                {
                    SunlightProjectionGeometry.ProjectGlassStrip(strip, _direction, depth, projected);
                    AddFrozenProjection(projected[..4], views, clipped, clipScratch, polygon.Transmission, strip.Beam, frozen);
                }
            }

            if (local is { Count: > 0 })
            {
                var rotation = new Angle(Math.Atan2(source.ToWorld.M12, source.ToWorld.M11));
                groups.Add(new SunlightProjectionGroup(grid!.Value, source.ToWorld.Translation,
                    rotation, local.ToArray()));
            }
        }

        return (groups.ToArray(), frozen.ToArray(), livePartition);
    }

    // Sum per-polygon keys so broadphase enumeration order cannot invalidate mask history.
    // Include the contour, not just the grid: a single pane can switch between live and frozen.
    private static ulong LivePolygonKey(NetEntity grid, SunlightProjectionPolygon polygon)
    {
        const ulong prime = 1099511628211;
        var hash = unchecked((14695981039346656037UL ^ (uint) grid.GetHashCode()) * prime);
        hash = unchecked((hash ^ (uint) polygon.Transmission.ToArgb()) * prime);
        foreach (var point in polygon.Points)
        {
            hash = unchecked((hash ^ BitConverter.SingleToUInt32Bits(point.X)) * prime);
            hash = unchecked((hash ^ BitConverter.SingleToUInt32Bits(point.Y)) * prime);
        }
        return hash;
    }

    private static void AddFrozenProjection(ReadOnlySpan<Vector2> projected, Box2[] views, Span<Vector2> clipped,
        Span<Vector2> scratch, Color transmission, SunlightGlassBeam? beam, List<SunlightProjectionPolygon> frozen)
    {
        if (projected.IsEmpty)
            return;

        var volume = SunlightProjectionGeometry.Bounds(projected);
        Box2? bounds = null;
        foreach (var view in views)
        {
            if (view.Intersects(volume))
                bounds = bounds?.Union(view) ?? view;
        }

        // Clip each strip once so overlapping camera regions cannot apply it twice.
        if (bounds is not { } receiver)
            return;

        var count = SunlightProjectionGeometry.Clip(projected, receiver, clipped, scratch);
        if (count > 0)
            frozen.Add(new SunlightProjectionPolygon(clipped[..count].ToArray(), transmission, beam));
    }

    private readonly record struct ProjectionSource(EntityUid Grid, Matrix3x2 ToWorld, SunlightProjectionPolygon[] Polygons);

    private struct MovingGridCapture(StationSunlightSystem system, int budget)
    {
        public readonly StationSunlightSystem System = system;
        public readonly int Budget = budget;
        public readonly List<SunlightProjectionPolygon> Polygons = new();
        public bool Incomplete;
    }
}
