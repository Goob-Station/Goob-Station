using System.Numerics;
using Content.Goobstation.Shared.Splatter;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Goobstation.Client.Splatter;

public sealed class SplatterOverlay : SplatterSheetOverlay
{
    private readonly SharedMapSystem _map;

    protected override bool Walls => false;

    public SplatterOverlay(IEntityManager entMan, IGameTiming timing, SplatterPainter painter)
        : base(entMan, timing, painter, DrawDepth.Puddles)
    {
        _map = entMan.System<SharedMapSystem>();
    }

    protected override void Collect(in OverlayDrawArgs args)
    {
        var query = EntMan.AllEntityQueryEnumerator<SplatterComponent, SplatterVisualsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var splatter, out var visuals, out var xform))
        {
            if (splatter.Drops.Count == 0 || xform.MapID != args.MapId || xform.GridUid is not { } grid)
                continue;

            Add(args, grid, new VisibleSplatter(uid,
                visuals,
                splatter.Drops,
                splatter.Palette,
                splatter.Drops.Count >= splatter.MaxDrops ? splatter.NextIndex : 0,
                xform.LocalPosition,
                Vector2i.Zero));
        }
    }

    protected override void DrawSheet(DrawingHandleWorld handle, EntityUid grid, SplatterBatch batch, Texture texture)
    {
        handle.DrawTextureRect(texture, batch.Sheet.Bounds);
    }

    protected override void FinishPaint(EntityUid grid, SplatterBatch batch, SplatterCanvas canvas)
    {
        if (!EntMan.TryGetComponent<MapGridComponent>(grid, out var gridComp))
            return;

        foreach (var tile in batch.Tiles)
        {
            if (!_map.TryGetTileRef(grid, gridComp, tile, out var tileRef) || tileRef.Tile.IsEmpty)
                canvas.Cut(Box2.FromDimensions(tile, Vector2.One));
        }
    }
}
