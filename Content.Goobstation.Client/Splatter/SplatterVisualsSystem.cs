using System.Numerics;
using Content.Client.Clickable;
using Content.Goobstation.Shared.Splatter;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Splatter;

public sealed partial class SplatterVisualsSystem : EntitySystem
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SplatterPredictionSystem _prediction = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public static readonly TimeSpan LandDuration = TimeSpan.FromSeconds(0.14);

    private const float ClickPadding = 1f;

    private static readonly TimeSpan LandWindow = TimeSpan.FromSeconds(1);

    private SplatterPainter _painter = default!;
    private SplatterOverlay _floor = default!;
    private WallSplatterOverlay _walls = default!;
    private DoorSplatterOverlay _doors = default!;

    public override void Initialize()
    {
        base.Initialize();

        _painter = new SplatterPainter(_clyde, _proto, _sprite);
        _floor = new SplatterOverlay(EntityManager, _timing, _painter);
        _walls = new WallSplatterOverlay(EntityManager, _timing, _painter);
        _doors = new DoorSplatterOverlay(_walls);

        _overlays.AddOverlay(_floor);
        _overlays.AddOverlay(_walls);
        _overlays.AddOverlay(_doors);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlays.RemoveOverlay(_floor);
        _overlays.RemoveOverlay(_walls);
        _overlays.RemoveOverlay(_doors);

        _floor.Dispose();
        _walls.Dispose();
        _doors.Dispose();
        _painter.Dispose();
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<SplatterComponent> ent, ref ComponentStartup args)
    {
        RefreshFloor(ent);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<SplatterComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshFloor(ent);
    }

    [SubscribeLocalEvent]
    private void OnWallStartup(Entity<WallSplatterComponent> ent, ref ComponentStartup args)
    {
        RefreshWall(ent);
    }

    [SubscribeLocalEvent]
    private void OnWallHandleState(Entity<WallSplatterComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshWall(ent);
    }

    [SubscribeLocalEvent]
    private void OnClickCheck(Entity<SplatterComponent> ent, ref ClickHitTestEvent args)
    {
        var xform = Transform(ent);
        if (args.Hit || !xform.ParentUid.IsValid())
            return;

        var local = Vector2.Transform(args.WorldPosition, _transform.GetInvWorldMatrix(xform.ParentUid));
        var pixels = (local - xform.LocalPosition) / SplatterPainter.PixelSize;
        foreach (var drop in ent.Comp.Drops)
        {
            if (!Touches(drop, pixels - new Vector2(drop.X, drop.Y)))
                continue;

            args.Hit = true;
            return;
        }
    }

    public static float LandingProgress(TimeSpan landed, TimeSpan now)
    {
        return (float) ((now - landed) / LandDuration);
    }

    private void RefreshFloor(Entity<SplatterComponent> ent)
    {
        Refresh(ent, ent.Comp.Drops, ent.Comp.Palette, Transform(ent), Vector2i.Zero);
    }

    private void RefreshWall(Entity<WallSplatterComponent> ent)
    {
        TryComp(Transform(ent).ParentUid, out TransformComponent? wall);
        Refresh(ent, ent.Comp.Drops, ent.Comp.Palette, wall, ent.Comp.Face);
    }

    private void Refresh(
        EntityUid uid,
        List<SplatterDrop> drops,
        List<SplatterColor> palette,
        TransformComponent? xform,
        Vector2i face)
    {
        var visuals = EnsureComp<SplatterVisualsComponent>(uid);
        var now = _timing.CurTime;
        var realTime = _timing.RealTime;
        var grid = xform?.GridUid ?? EntityUid.Invalid;
        var tile = SplatterSheet.TileAt(xform?.LocalPosition ?? Vector2.Zero);

        visuals.Revision++;
        visuals.DryUntil = TimeSpan.Zero;
        visuals.RunUntil = TimeSpan.Zero;

        for (var i = 0; i < drops.Count; i++)
        {
            var drop = drops[i];
            if (drop.Color < palette.Count && drop.Time + palette[drop.Color].DryTime > visuals.DryUntil)
                visuals.DryUntil = drop.Time + palette[drop.Color].DryTime;

            if (face != Vector2i.Zero && drop.Time + SplatterPainter.RunDuration > visuals.RunUntil)
                visuals.RunUntil = drop.Time + SplatterPainter.RunDuration;

            var known = i < visuals.Drops.Count;
            if (known && visuals.Drops[i] == drop)
                continue;

            var landed = TimeSpan.Zero;
            if (now - drop.Time < LandWindow)
            {
                landed = _prediction.Confirm(grid, tile, face, drop) ?? realTime;
                if (landed + LandDuration > visuals.AnimateUntil)
                    visuals.AnimateUntil = landed + LandDuration;
            }

            if (known)
            {
                visuals.Drops[i] = drop;
                visuals.Landed[i] = landed;
            }
            else
            {
                visuals.Drops.Add(drop);
                visuals.Landed.Add(landed);
            }
        }

        if (visuals.Drops.Count <= drops.Count)
            return;

        visuals.Drops.RemoveRange(drops.Count, visuals.Drops.Count - drops.Count);
        visuals.Landed.RemoveRange(drops.Count, visuals.Landed.Count - drops.Count);
    }

    private static bool Touches(SplatterDrop drop, Vector2 offset)
    {
        var size = drop.Size / SplatterShapes.FullSize;
        if (!SplatterShapes.Directional(drop.Shape))
        {
            var radius = ClickRadius(drop.Shape) * size + ClickPadding;
            return offset.LengthSquared() <= radius * radius;
        }

        var local = new Angle(-SplatterShapes.UnpackDirection(drop.Direction)).RotateVec(offset);
        var (halfLength, halfWidth) = drop.Shape == SplatterShape.Smear
            ? (14f * size, 4.5f)
            : (7f * size, 2.2f * size);

        return MathF.Abs(local.X) <= halfLength + ClickPadding && MathF.Abs(local.Y) <= halfWidth + ClickPadding;
    }

    private static float ClickRadius(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Drip => 1.2f,
            SplatterShape.Splat => 6f,
            _ => 3f,
        };
    }
}
