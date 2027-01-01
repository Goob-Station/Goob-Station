using System.Numerics;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Robust.Client.Graphics;
using Color = Robust.Shared.Maths.Color;

namespace Content.Client.Atmos.Overlays;

public sealed partial class GasTileHeatBlurOverlay
{
    private readonly List<(Matrix3x2 Matrix, Box2 Box, float Strength)> _hotTiles = new();

    private void CollectTiles(in OverlayDrawArgs args)
    {
        _hotTiles.Clear();
        _intersectingGrids.Clear();
        _maps.FindGridsIntersecting(args.MapId, args.WorldAABB, ref _intersectingGrids);

        var overlayQuery = _entManager.GetEntityQuery<GasTileOverlayComponent>();
        var worldToViewport = args.Viewport.GetWorldToLocalMatrix();

        foreach (var grid in _intersectingGrids)
        {
            if (!overlayQuery.TryGetComponent(grid.Owner, out var comp))
                continue;

            var (_, _, gridToWorld, worldToGrid) = _xformSys.GetWorldPositionRotationMatrixWithInv(grid.Owner);
            var matrix = gridToWorld * worldToViewport;
            var area = worldToGrid.TransformBox(args.WorldBounds).Enlarged(grid.Comp.TileSize);
            var bounds = new Box2i(
                (int) MathF.Floor(area.Left),
                (int) MathF.Floor(area.Bottom),
                (int) MathF.Ceiling(area.Right),
                (int) MathF.Ceiling(area.Top));

            foreach (var chunk in comp.Chunks.Values)
            {
                if (!chunk.IsVisible(bounds))
                    continue;

                var enumerator = new GasChunkEnumerator(chunk);
                while (enumerator.MoveNext(out var gas))
                {
                    var tile = chunk.Origin + (enumerator.X, enumerator.Y);
                    if (!bounds.Contains(tile))
                        continue;

                    var strength = GetHeatDistortionStrength(gas.ByteGasTemperature);
                    if (strength <= 0f)
                        continue;

                    var box = Box2.CenteredAround(tile + grid.Comp.TileSizeHalfVector, grid.Comp.TileSizeVector * ShaderSpilling);
                    _hotTiles.Add((matrix, box, strength));
                }
            }
        }
    }

    private void DrawTiles(DrawingHandleWorld handle)
    {
        foreach (var (matrix, box, strength) in _hotTiles)
        {
            handle.SetTransform(matrix);
            handle.DrawTextureRect(_heatGradientTexture, box, new Color(strength, 0f, 0f));
        }
    }
}
