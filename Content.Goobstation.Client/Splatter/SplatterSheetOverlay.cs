using System.Numerics;
using Content.Client.Graphics;
using Content.Goobstation.Shared.Splatter;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Goobstation.Client.Splatter;

public abstract class SplatterSheetOverlay : Overlay
{
    private const int Overhang = 2;

    private static readonly TimeSpan DryRefresh = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RunRefresh = TimeSpan.FromSeconds(0.08);
    private static readonly TimeSpan SheetLifetime = TimeSpan.FromSeconds(10);

    protected readonly IEntityManager EntMan;
    protected readonly SharedTransformSystem XformSystem;

    private readonly IGameTiming _timing;
    private readonly SplatterPainter _painter;
    private readonly SplatterPredictionSystem _prediction;

    private readonly OverlayResourceCache<SplatterSheetCache> _resources = new();
    private readonly Dictionary<EntityUid, SplatterBatch> _batches = new();
    private readonly Stack<SplatterBatch> _pool = new();

    private SplatterSheetCache _sheets = default!;
    private TimeSpan _now;
    private TimeSpan _realTime;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    protected abstract bool Walls { get; }

    protected readonly record struct VisibleSplatter(
        EntityUid Uid,
        SplatterVisualsComponent Visuals,
        List<SplatterDrop> Drops,
        List<SplatterColor> Palette,
        int First,
        Vector2 Center,
        Vector2i Face);

    protected sealed class SplatterBatch
    {
        public SplatterSheet Sheet = default!;
        public readonly List<VisibleSplatter> Splatters = new();
        public readonly List<PredictedStain> Predicted = new();
        public readonly HashSet<Vector2i> Tiles = new();
        public bool Animating;
        public bool Drying;
        public bool Running;
    }

    protected SplatterSheetOverlay(IEntityManager entMan, IGameTiming timing, SplatterPainter painter, DrawDepth depth)
    {
        EntMan = entMan;
        XformSystem = entMan.System<SharedTransformSystem>();
        _timing = timing;
        _painter = painter;
        _prediction = entMan.System<SplatterPredictionSystem>();
        ZIndex = (int) depth;
    }

    protected abstract void Collect(in OverlayDrawArgs args);

    protected abstract void DrawSheet(DrawingHandleWorld handle, EntityUid grid, SplatterBatch batch, Texture texture);

    protected virtual void FinishPaint(EntityUid grid, SplatterBatch batch, SplatterCanvas canvas)
    {
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        _now = _timing.CurTime;
        _realTime = _timing.RealTime;
        _sheets = _resources.GetForViewport(args.Viewport, static _ => new SplatterSheetCache());

        Collect(args);
        CollectPredicted(args);

        var handle = args.WorldHandle;
        var eyeRotation = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        foreach (var (grid, batch) in _batches)
        {
            if (batch.Tiles.Count > 0)
                DrawBatch(handle, grid, batch, eyeRotation);

            batch.Splatters.Clear();
            batch.Predicted.Clear();
            batch.Tiles.Clear();
            _pool.Push(batch);
        }

        _batches.Clear();
        handle.SetTransform(Matrix3x2.Identity);
        _sheets.Prune(_realTime, SheetLifetime);
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();
        base.DisposeBehavior();
    }

    protected void Add(in OverlayDrawArgs args, EntityUid grid, VisibleSplatter splatter)
    {
        var batch = GetBatch(args, grid);
        var tile = SplatterSheet.TileAt(splatter.Center);
        if (!batch.Sheet.Contains(tile, Overhang))
            return;

        batch.Splatters.Add(splatter);
        AddTiles(batch, tile);
        batch.Animating |= splatter.Visuals.AnimateUntil > _realTime;
        batch.Drying |= splatter.Visuals.DryUntil + DryRefresh > _now;
        batch.Running |= splatter.Visuals.RunUntil > _now;
    }

    private void CollectPredicted(in OverlayDrawArgs args)
    {
        foreach (var stain in _prediction.Stains)
        {
            if (stain.Landed is not { } landed
                || (stain.Face != Vector2i.Zero) != Walls
                || !EntMan.TryGetComponent<TransformComponent>(stain.Grid, out var xform)
                || xform.MapID != args.MapId)
                continue;

            var batch = GetBatch(args, stain.Grid);
            if (!batch.Sheet.Contains(stain.Tile, Overhang))
                continue;

            batch.Predicted.Add(stain);
            AddTiles(batch, stain.Tile);
            batch.Animating |= landed + SplatterVisualsSystem.LandDuration > _realTime;
            batch.Running |= Walls;
        }
    }

    private static void AddTiles(SplatterBatch batch, Vector2i center)
    {
        for (var x = -1; x <= 1; x++)
        {
            for (var y = -1; y <= 1; y++)
            {
                batch.Tiles.Add(center + new Vector2i(x, y));
            }
        }
    }

    private SplatterBatch GetBatch(in OverlayDrawArgs args, EntityUid grid)
    {
        if (_batches.TryGetValue(grid, out var batch))
            return batch;

        if (!_pool.TryPop(out batch))
            batch = new SplatterBatch();

        batch.Animating = false;
        batch.Drying = false;
        batch.Running = false;
        batch.Sheet = _sheets.Get(grid);
        batch.Sheet.Fit(XformSystem.GetInvWorldMatrix(grid).TransformBox(args.WorldBounds));
        _batches[grid] = batch;
        return batch;
    }

    private void DrawBatch(DrawingHandleWorld handle, EntityUid grid, SplatterBatch batch, Angle eyeRotation)
    {
        var sheet = batch.Sheet;
        sheet.LastUsed = _realTime;

        var light = SplatterPainter.LightStep(XformSystem.GetWorldRotation(grid) + eyeRotation);
        var key = GetKey(batch, light);
        if (batch.Animating || !sheet.Valid || sheet.Key != key)
        {
            Paint(grid, batch);
            _painter.Canvas.Render(handle, sheet, SplatterPainter.LightDirection(light));
            sheet.Key = key;
            sheet.Valid = !batch.Animating;
        }

        if (sheet.Shaded is not { } shaded)
            return;

        handle.SetTransform(XformSystem.GetWorldMatrix(grid));
        DrawSheet(handle, grid, batch, shaded.Texture);
    }

    private int GetKey(SplatterBatch batch, int light)
    {
        var key = new HashCode();
        key.Add(batch.Sheet.Origin);
        key.Add(batch.Sheet.Tiles);
        key.Add(light);
        if (batch.Drying)
            key.Add((int) (_now / DryRefresh));

        if (batch.Running)
            key.Add((int) (_now / RunRefresh));

        foreach (var entry in batch.Splatters)
        {
            key.Add(entry.Uid);
            key.Add(entry.Visuals.Revision);
        }

        if (batch.Predicted.Count > 0)
            key.Add(_prediction.Revision);

        return key.ToHashCode();
    }

    private void Paint(EntityUid grid, SplatterBatch batch)
    {
        var canvas = _painter.Canvas;
        canvas.Begin(batch.Sheet);

        batch.Splatters.Sort(static (a, b) => a.Uid.CompareTo(b.Uid));
        foreach (var entry in batch.Splatters)
        {
            var landed = entry.Visuals.Landed;
            for (var i = 0; i < entry.Drops.Count; i++)
            {
                var index = (entry.First + i) % entry.Drops.Count;
                var drop = entry.Drops[index];
                if (drop.Color >= entry.Palette.Count)
                    continue;

                var landing = index < landed.Count
                    ? SplatterVisualsSystem.LandingProgress(landed[index], _realTime)
                    : 1f;
                _painter.Drop(entry.Center, drop, entry.Palette[drop.Color], _now, landing, entry.Face);
            }
        }

        foreach (var stain in batch.Predicted)
        {
            var center = (Vector2) stain.Tile + new Vector2(0.5f, 0.5f);
            var landing = SplatterVisualsSystem.LandingProgress(stain.Landed ?? _realTime, _realTime);
            _painter.Drop(center, stain.Drop, stain.Color, _now, landing, stain.Face);
        }

        FinishPaint(grid, batch, canvas);
    }
}
