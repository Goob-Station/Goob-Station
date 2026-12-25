using System.Numerics;
using Content.Shared.Physics;
using Content.Shared.Tag;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using PhysicsTransform = Robust.Shared.Physics.Transform;

namespace Content.Goobstation.Shared.Splatter;

public abstract partial class SharedSplatterSystem
{
    [Dependency] private TagSystem _tag = default!;

    public const float WallEdge = 0.43f;
    public const float WallBevel = 0.33f;
    public const float WallReach = 0.46f;

    private const float WallHeight = 0.7f;
    private const float WallScatter = 0.5f;
    private const float WallScatterBias = 0.35f;
    private const float GlancingRatio = 1.2f;
    private const float WallStep = 0.1f;
    private const float PaneOffset = 0.25f;
    private const int BlockingLayer = (int) (CollisionGroup.Impassable | CollisionGroup.InteractImpassable);

    private static readonly ProtoId<TagPrototype> WallTag = "Wall";
    private static readonly ProtoId<TagPrototype> WindowTag = "Window";
    private static readonly ProtoId<TagPrototype> AirlockTag = "Airlock";
    private static readonly ProtoId<TagPrototype> DiagonalTag = "Diagonal";

    private readonly Dictionary<(EntityUid Grid, Vector2i Tile), bool> _blockedCache = new();

    private EntityQuery<FixturesComponent> _fixturesQuery;

    private readonly record struct Obstruction(Vector2i Tile, Vector2i Face, float Progress);

    private readonly record struct Impact(
        Vector2 Position,
        Vector2i Tile,
        Vector2i Face,
        Vector2 Direction,
        SplatterShape Shape,
        float Time);

    public bool TryGetWall(EntityUid gridUid, MapGridComponent grid, Vector2i tile, out EntityUid wall)
    {
        var anchored = MapSystem.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            var uid = ent.Value;
            if (!_tag.HasTag(uid, WallTag) && !_tag.HasTag(uid, WindowTag) && !_tag.HasTag(uid, AirlockTag)
                || _tag.HasTag(uid, DiagonalTag)
                || !BlocksTile(uid))
                continue;

            wall = uid;
            return true;
        }

        wall = default;
        return false;
    }

    public bool IsDoor(EntityUid wall)
    {
        return _tag.HasTag(wall, AirlockTag);
    }

    protected void ClearBlockedCache()
    {
        _blockedCache.Clear();
    }

    protected bool IsBlocked(EntityUid gridUid, MapGridComponent grid, Vector2i tile)
    {
        if (_blockedCache.TryGetValue((gridUid, tile), out var cached))
            return cached;

        var blocked = false;
        var anchored = MapSystem.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (!BlocksTile(ent.Value))
                continue;

            blocked = true;
            break;
        }

        _blockedCache[(gridUid, tile)] = blocked;
        return blocked;
    }

    private bool BlocksTile(EntityUid uid)
    {
        return BlockerBounds(uid) is { } bounds && bounds.Contains(Vector2.Zero);
    }

    private bool HasPane(EntityUid gridUid, MapGridComponent grid, Vector2i tile, Vector2i edge)
    {
        var anchored = MapSystem.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var ent))
        {
            if (BlockerBounds(ent.Value) is not { } bounds || bounds.Contains(Vector2.Zero))
                continue;

            var offset = Transform(ent.Value).LocalRotation.RotateVec(bounds.Center);
            if (Vector2.Dot(offset, edge) > PaneOffset)
                return true;
        }

        return false;
    }

    private Box2? BlockerBounds(EntityUid uid)
    {
        if (!_physicsQuery.TryComp(uid, out var body)
            || !body.CanCollide
            || !body.Hard
            || (body.CollisionLayer & BlockingLayer) == 0
            || !_fixturesQuery.TryComp(uid, out var fixtures))
            return null;

        Box2? bounds = null;
        foreach (var fixture in fixtures.Fixtures.Values)
        {
            if (!fixture.Hard || (fixture.CollisionLayer & BlockingLayer) == 0)
                continue;

            var box = fixture.Shape.ComputeAABB(PhysicsTransform.Empty, 0);
            bounds = bounds is { } existing ? existing.Union(box) : box;
        }

        return bounds;
    }

    private Impact ResolveImpact(
        EntityUid gridUid,
        MapGridComponent grid,
        SplatterShot shot,
        SplatterStylePrototype style,
        Vector2 start,
        Vector2 target,
        float time)
    {
        var travel = target - start;
        if (Trace(gridUid, grid, start, travel) is not { } hit)
            return new Impact(target, ToTile(grid, target), Vector2i.Zero, travel, shot.Shape, time);

        var point = start + travel * hit.Progress;
        if (hit.Face == Vector2i.Zero || !TryGetWall(gridUid, grid, hit.Tile, out _))
            return new Impact(point, ToTile(grid, point), Vector2i.Zero, travel, shot.Shape, time);

        var elapsed = time * hit.Progress;
        var height = shot.Height * (1f - hit.Progress)
            + style.Gravity * elapsed * (time - elapsed) / 2f
            + (shot.Spin / 255f - WallScatterBias) * WallScatter;
        var center = MapSystem.TileCenterToVector((gridUid, grid), hit.Tile);
        Vector2 face = hit.Face;
        var along = new Vector2(-face.Y, face.X);
        var offset = Math.Clamp(Vector2.Dot(point - center, along), -WallReach, WallReach);
        var depth = WallEdge - WallBevel * Math.Clamp(height / WallHeight, 0f, 1f);

        var sideways = Vector2.Dot(travel, along);
        var inward = MathF.Abs(Vector2.Dot(travel, face));
        var fall = (shot.Height + style.Gravity * time * (elapsed - time / 2f)) * WallBevel / WallHeight;
        var shape = shot.Shape;
        if (MathF.Abs(sideways) > inward * GlancingRatio)
            shape = SplatterShape.Streak;
        else if (SplatterShapes.Directional(shape))
            shape = SplatterShape.Drop;

        return new Impact(center + along * offset + face * depth,
            hit.Tile,
            hit.Face,
            along * sideways + face * fall,
            shape,
            elapsed);
    }

    private Obstruction? Trace(EntityUid gridUid, MapGridComponent grid, Vector2 from, Vector2 travel)
    {
        var length = travel.Length();
        if (length < WallStep)
            return null;

        var startTile = ToTile(grid, from);
        var previous = startTile;
        var steps = (int) MathF.Ceiling(length / WallStep);
        for (var i = 1; i <= steps; i++)
        {
            var tile = ToTile(grid, from + travel * (i / (float) steps));
            if (tile == previous)
                continue;

            var reached = (i - 1) / (float) steps;
            if (tile != startTile && IsBlocked(gridUid, grid, tile))
            {
                var (hitTile, face) = ResolveFace(gridUid, grid, tile, previous - tile, travel);
                return new Obstruction(hitTile, face, reached);
            }

            if (HasPane(gridUid, grid, previous, tile - previous) || HasPane(gridUid, grid, tile, previous - tile))
                return new Obstruction(previous, Vector2i.Zero, reached);

            previous = tile;
        }

        return null;
    }

    protected (Vector2i Tile, Vector2i Face) ResolveFace(
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i tile,
        Vector2i toward,
        Vector2 travel)
    {
        if (toward.X == 0 || toward.Y == 0)
            return (tile, toward);

        var horizontal = new Vector2i(toward.X, 0);
        var vertical = new Vector2i(0, toward.Y);
        var horizontalBlocked = IsBlocked(gridUid, grid, tile + horizontal);
        var verticalBlocked = IsBlocked(gridUid, grid, tile + vertical);
        if (horizontalBlocked && verticalBlocked)
            return (tile + horizontal, vertical);

        if (horizontalBlocked)
            return (tile, vertical);

        if (verticalBlocked)
            return (tile, horizontal);

        return (tile, MathF.Abs(travel.X) > MathF.Abs(travel.Y) ? horizontal : vertical);
    }
}
