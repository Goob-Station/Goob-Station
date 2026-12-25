using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Splatter;

public abstract partial class SharedSplatterSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] protected SharedMapSystem MapSystem = default!;
    [Dependency] protected SharedTransformSystem XformSystem = default!;

    public static readonly ProtoId<SplatterStylePrototype> DefaultStyle = "Liquid";

    private const float PixelsPerTile = 32f;

    protected EntityQuery<MapGridComponent> GridQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;

    public override void Initialize()
    {
        base.Initialize();

        GridQuery = GetEntityQuery<MapGridComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _fixturesQuery = GetEntityQuery<FixturesComponent>();
    }

    public ProtoId<SplatterStylePrototype> StyleFor(Solution solution)
    {
        var primary = solution.GetPrimaryReagentId();
        if (primary == null)
            return DefaultStyle;

        foreach (var style in _proto.EnumeratePrototypes<SplatterStylePrototype>())
        {
            if (style.Reagents.Contains(primary.Value.Prototype))
                return style.ID;
        }

        return DefaultStyle;
    }

    public bool IsBloodReagent(ProtoId<ReagentPrototype> reagent)
    {
        foreach (var style in _proto.EnumeratePrototypes<SplatterStylePrototype>())
        {
            if (style.Blood && style.Reagents.Contains(reagent))
                return true;
        }

        return false;
    }

    public bool TryCreateSpray(
        EntityUid source,
        ProtoId<SplatterStylePrototype> style,
        Color color,
        Solution pool,
        int seed,
        [NotNullWhen(true)] out SplatterSpray? spray)
    {
        spray = null;
        var xform = Transform(source);
        if (xform.GridUid is not { } grid || !GridQuery.HasComp(grid))
            return false;

        spray = new SplatterSpray(source,
            grid,
            XformSystem.GetWorldPosition(xform),
            XformSystem.GetWorldRotation(grid),
            style,
            color,
            pool,
            seed)
        {
            Velocity = GetVelocity(source, xform),
        };
        return true;
    }

    public void Launch(SplatterSpray spray)
    {
        if (spray.Shots.Count == 0 && spray.Mist <= 0f && spray.Chunks == 0)
            return;

        if (!_proto.Resolve(spray.Style, out var style) || !GridQuery.TryComp(spray.Grid, out var grid))
            return;

        var invMatrix = XformSystem.GetInvWorldMatrix(spray.Grid);
        var toLocal = -XformSystem.GetWorldRotation(spray.Grid);
        var originLocal = Vector2.Transform(spray.Origin, invMatrix);
        var localDirection = toLocal.RotateVec(spray.Direction);
        var color = CreateColor(spray.Color, style);

        var ev = new SplatterSprayEvent
        {
            Style = spray.Style,
            Source = GetNetEntity(spray.Source),
            Origin = GetNetCoordinates(new EntityCoordinates(spray.Grid, originLocal)),
            Color = color.Fresh,
            Direction = localDirection,
            EmitOffset = toLocal.RotateVec(spray.EmitOffset),
            EmitHeight = spray.EmitHeight,
            Mist = spray.Mist,
            Chunks = spray.Chunks,
        };

        _blockedCache.Clear();

        var remainingWeight = 0f;
        foreach (var shot in spray.Shots)
        {
            remainingWeight += shot.Weight;
        }

        var landings = new List<SplatterLanding>(spray.Shots.Count);
        foreach (var shot in spray.Shots)
        {
            var time = MathF.Max(0f, shot.Time);
            var groundStart = Vector2.Transform(spray.Origin + shot.Start, invMatrix);
            var target = Vector2.Transform(shot.Target + spray.Velocity * (spray.Inherit * time), invMatrix);
            var impact = ResolveImpact(spray.Grid, grid, shot, style, groundStart, target, time);
            var share = TakeShare(spray.Pool, shot.Weight, ref remainingWeight);

            if (impact.Time > 0f)
            {
                ev.Flights.Add(new SplatterFlight(toLocal.RotateVec(shot.Start),
                    shot.Height,
                    impact.Position - originLocal,
                    impact.Time,
                    SplatterShapes.ParticleSize(shot.Shape)));
            }

            if (!MapSystem.TryGetTileRef(spray.Grid, grid, impact.Tile, out var tileRef) || tileRef.Tile.IsEmpty)
                continue;

            var direction = SplatterShapes.Directional(impact.Shape)
                ? SplatterShapes.PackDirection(impact.Direction.LengthSquared() > 0.0025f ? impact.Direction : localDirection)
                : shot.Spin;
            var drop = CreateDrop(grid,
                impact.Position - MapSystem.TileCenterToVector((spray.Grid, grid), impact.Tile),
                impact.Shape,
                shot.Variant,
                direction,
                shot.Shade,
                shot.Alpha,
                shot.Size);

            landings.Add(new SplatterLanding(spray.Grid, impact.Tile, impact.Face, drop, impact.Time, share));
        }

        Dispatch(spray, ev, color, landings);
    }

    protected abstract void Dispatch(
        SplatterSpray spray,
        SplatterSprayEvent ev,
        SplatterColor color,
        List<SplatterLanding> landings);

    protected static SplatterDrop CreateDrop(
        MapGridComponent grid,
        Vector2 offset,
        SplatterShape shape,
        byte variant,
        byte direction,
        byte shade,
        byte alpha,
        byte size)
    {
        var pixels = offset * (PixelsPerTile / grid.TileSize);
        return new SplatterDrop(
            (sbyte) Math.Clamp((int) MathF.Round(pixels.X), -16, 15),
            (sbyte) Math.Clamp((int) MathF.Round(pixels.Y), -16, 15),
            shape,
            variant,
            direction,
            0,
            shade,
            alpha,
            size,
            TimeSpan.Zero);
    }

    private Vector2 GetVelocity(EntityUid source, TransformComponent xform)
    {
        var mover = _container.TryGetOuterContainer(source, xform, out var container)
            ? container.Owner
            : source;

        return _physicsQuery.TryComp(mover, out var body) ? body.LinearVelocity : Vector2.Zero;
    }

    protected static Vector2i ToTile(MapGridComponent grid, Vector2 local)
    {
        return new Vector2i((int) MathF.Floor(local.X / grid.TileSize), (int) MathF.Floor(local.Y / grid.TileSize));
    }

    private static Solution TakeShare(Solution pool, float weight, ref float remainingWeight)
    {
        if (remainingWeight <= 0f || pool.Volume <= FixedPoint2.Zero)
            return new Solution();

        var amount = pool.Volume * Math.Clamp(weight / remainingWeight, 0f, 1f);
        remainingWeight -= weight;
        return pool.SplitSolution(amount);
    }

    protected static SplatterColor CreateColor(Color color, SplatterStylePrototype style)
    {
        var baseColor = style.Color is { } styleColor
            ? Color.InterpolateBetween(styleColor, color, style.ColorBlend)
            : color;
        var fresh = baseColor.WithAlpha(baseColor.A * style.Opacity);
        var dried = new Color(fresh.R * style.DryTint.R, fresh.G * style.DryTint.G, fresh.B * style.DryTint.B, fresh.A);
        if (style.DryColor is { } dryColor)
            dried = Color.InterpolateBetween(dried, dryColor.WithAlpha(fresh.A), style.DryColorBlend);

        return new SplatterColor(fresh, dried, style.DryTime, style.ID);
    }
}
