using System.Numerics;
using System.Runtime.InteropServices;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Robust.Client.Graphics;
using Color = Robust.Shared.Maths.Color;

namespace Content.Client.Atmos.Overlays;

public sealed partial class GasTileVacuumOverlay
{
    private const float FadeRate = 1.2f;
    private const float MinLevel = 0.005f;

    private readonly List<WorldRect> _rects = new();
    private readonly List<(Matrix3x2 Matrix, int Start, int Count)> _gridRects = new();

    private void CollectTiles(in OverlayDrawArgs args, CachedResources res)
    {
        var now = _timing.RealTime;
        var blend = 1f - MathF.Exp(-FadeRate * (float) (now - res.LastDraw).TotalSeconds);
        res.LastDraw = now;
        res.Pass++;

        _rects.Clear();
        _gridRects.Clear();
        _intersectingGrids.Clear();
        _maps.FindGridsIntersecting(args.MapId, args.WorldAABB, ref _intersectingGrids);

        var overlayQuery = _entManager.GetEntityQuery<GasTileOverlayComponent>();
        var worldToViewport = args.Viewport.GetWorldToLocalMatrix();

        foreach (var grid in _intersectingGrids)
        {
            if (!overlayQuery.TryGetComponent(grid.Owner, out var comp))
                continue;

            var (_, _, gridToWorld, worldToGrid) = _xformSys.GetWorldPositionRotationMatrixWithInv(grid.Owner);
            var area = worldToGrid.TransformBox(args.WorldBounds).Enlarged(grid.Comp.TileSize);
            var bounds = new Box2i(
                (int) MathF.Floor(area.Left),
                (int) MathF.Floor(area.Bottom),
                (int) MathF.Ceiling(area.Right),
                (int) MathF.Ceiling(area.Top));

            var start = _rects.Count;
            foreach (var chunk in comp.Chunks.Values)
            {
                if (!chunk.IsVisible(bounds))
                    continue;

                var key = (grid.Owner, chunk.Index);
                if (!res.Fades.TryGetValue(key, out var fade))
                    res.Fades[key] = fade = new ChunkFade();

                fade.Pass = res.Pass;
                CollectChunk(chunk, bounds, fade, blend, grid.Comp.TileSizeHalfVector, grid.Comp.TileSizeVector);
            }

            if (_rects.Count > start)
                _gridRects.Add((gridToWorld * worldToViewport, start, _rects.Count - start));
        }

        foreach (var (stale, fade) in res.Fades)
        {
            if (fade.Pass != res.Pass)
                res.Fades.Remove(stale);
        }
    }

    private void CollectChunk(
        GasOverlayChunk chunk,
        Box2i bounds,
        ChunkFade fade,
        float blend,
        Vector2 tileCenter,
        Vector2 tileSize)
    {
        var seen = 0ul;
        var enumerator = new GasChunkEnumerator(chunk);
        while (enumerator.MoveNext(out var gas))
        {
            var tile = chunk.Origin + (enumerator.X, enumerator.Y);
            if (!bounds.Contains(tile))
                continue;

            var index = enumerator.X + enumerator.Y * SharedGasTileOverlaySystem.ChunkSize;
            var bit = 1ul << index;
            var level = gas.AirThinness / (float) SharedGasTileOverlaySystem.MaxAirThinness;
            if ((fade.Seen & bit) != 0)
                level = MathHelper.Lerp(fade.Levels[index], level, blend);

            fade.Levels[index] = level;
            seen |= bit;
            if (level < MinLevel)
                continue;

            _rects.Add(new WorldRect(
                Box2.CenteredAround(tile + tileCenter, tileSize),
                Color.ToSrgb(new Color(level, 0f, 0f))));
        }

        fade.Seen = seen;
    }

    private void DrawTiles(DrawingHandleWorld handle)
    {
        var rects = CollectionsMarshal.AsSpan(_rects);
        foreach (var (matrix, start, count) in _gridRects)
        {
            handle.SetTransform(matrix);
            handle.DrawRectsUnmodulated(rects.Slice(start, count));
        }
    }

    internal sealed class ChunkFade
    {
        public readonly float[] Levels = new float[SharedGasTileOverlaySystem.ChunkSize * SharedGasTileOverlaySystem.ChunkSize];
        public ulong Seen;
        public uint Pass;
    }
}
