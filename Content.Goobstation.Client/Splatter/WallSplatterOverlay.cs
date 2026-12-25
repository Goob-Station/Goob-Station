using System.Numerics;
using Content.Goobstation.Shared.Splatter;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Goobstation.Client.Splatter;

public sealed class WallSplatterOverlay : SplatterSheetOverlay
{
    private readonly SharedSplatterSystem _splatter;
    private readonly EntityQuery<TransformComponent> _xformQuery;
    private readonly List<DoorQuad> _doors = new();

    protected override bool Walls => true;

    private readonly record struct DoorQuad(EntityUid Grid, Texture Texture, Box2 Quad, UIBox2 Region);

    public WallSplatterOverlay(IEntityManager entMan, IGameTiming timing, SplatterPainter painter)
        : base(entMan, timing, painter, DrawDepth.Objects)
    {
        _splatter = entMan.System<SplatterSystem>();
        _xformQuery = entMan.GetEntityQuery<TransformComponent>();
    }

    public void DrawDoors(DrawingHandleWorld handle)
    {
        foreach (var door in _doors)
        {
            handle.SetTransform(XformSystem.GetWorldMatrix(door.Grid));
            handle.DrawTextureRectRegion(door.Texture, door.Quad, null, door.Region);
        }

        _doors.Clear();
        handle.SetTransform(Matrix3x2.Identity);
    }

    protected override void Collect(in OverlayDrawArgs args)
    {
        _doors.Clear();

        var query = EntMan.AllEntityQueryEnumerator<WallSplatterComponent, SplatterVisualsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var splatter, out var visuals, out var xform))
        {
            if (splatter.Drops.Count == 0
                || xform.MapID != args.MapId
                || xform.GridUid is not { } grid
                || !_xformQuery.TryGetComponent(xform.ParentUid, out var wall)
                || wall.ParentUid != grid)
                continue;

            Add(args, grid, new VisibleSplatter(uid,
                visuals,
                splatter.Drops,
                splatter.Palette,
                splatter.Drops.Count >= splatter.MaxDrops ? splatter.NextIndex : 0,
                wall.LocalPosition,
                splatter.Face));
        }
    }

    protected override void DrawSheet(DrawingHandleWorld handle, EntityUid grid, SplatterBatch batch, Texture texture)
    {
        if (!EntMan.TryGetComponent<MapGridComponent>(grid, out var gridComp))
            return;

        foreach (var tile in batch.Tiles)
        {
            if (!batch.Sheet.Contains(tile, 0) || !_splatter.TryGetWall(grid, gridComp, tile, out var wall))
                continue;

            var quad = Box2.FromDimensions(tile, Vector2.One);
            var region = batch.Sheet.Region(tile);
            if (_splatter.IsDoor(wall))
                _doors.Add(new DoorQuad(grid, texture, quad, region));
            else
                handle.DrawTextureRectRegion(texture, quad, null, region);
        }
    }
}

public sealed class DoorSplatterOverlay : Overlay
{
    private readonly WallSplatterOverlay _walls;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public DoorSplatterOverlay(WallSplatterOverlay walls)
    {
        _walls = walls;
        ZIndex = (int) DrawDepth.Effects;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        _walls.DrawDoors(args.WorldHandle);
    }
}
