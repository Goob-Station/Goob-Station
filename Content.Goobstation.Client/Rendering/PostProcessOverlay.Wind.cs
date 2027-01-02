using System.Numerics;
using Content.Goobstation.Client.Atmos;
using Content.Goobstation.Client.Rendering.Clouds;
using Robust.Shared.Enums;
using Robust.Client.Graphics;
using Robust.Shared.Map.Components;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class PostProcessOverlay
{
    private readonly AirFlowSystem _airFlow;
    private readonly TileField _windField = new();
    private List<Entity<MapGridComponent>> _windGrids = new();

    private bool UploadWind(in OverlayDrawArgs args)
    {
        _windGrids.Clear();
        _map.FindGridsIntersecting(args.MapId, args.WorldBounds, ref _windGrids);

        Entity<MapGridComponent>? windiest = null;
        IReadOnlyDictionary<Vector2i, AirFlowSystem.Flow>? flows = null;
        foreach (var grid in _windGrids)
        {
            var candidate = _airFlow.GetFlows(grid);
            if (candidate == null || candidate.Count <= (flows?.Count ?? 0))
                continue;

            windiest = grid;
            flows = candidate;
        }

        if (windiest is not { } chosen || flows == null)
            return false;

        var matrix = _xform.GetWorldMatrix(chosen.Owner);
        if (!Matrix3x2.Invert(matrix, out var inverse))
            return false;

        var tileSize = chosen.Comp.TileSize;
        var local = inverse.TransformBox(args.WorldBounds);
        _windField.Begin(new Box2(local.BottomLeft / tileSize, local.TopRight / tileSize));

        var any = false;
        foreach (var (tile, flow) in flows)
        {
            if (!_windField.Contains(tile))
                continue;

            var velocity = Vector2.TransformNormal(flow.Velocity, matrix);
            _windField.Set(tile, new Rgba32(
                Math.Clamp(velocity.X * 0.5f + 0.5f, 0f, 1f),
                Math.Clamp(velocity.Y * 0.5f + 0.5f, 0f, 1f),
                flow.Dust,
                1f));
            any = true;
        }

        if (!any)
            return false;

        _windField.Shader = _shader;
        _windField.Upload(_clyde, matrix, tileSize, args.WorldBounds);
        return true;
    }
}
