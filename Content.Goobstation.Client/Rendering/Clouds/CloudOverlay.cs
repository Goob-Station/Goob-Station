using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Goobstation.Client.Rendering.Clouds;

public sealed partial class CloudOverlay : Overlay
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private const float MinDensity = 0.004f;
    private const float FlowRange = 2f;
    private static readonly TimeSpan FieldLifetime = TimeSpan.FromSeconds(10);

    private readonly CloudVisualsSystem _clouds;
    private readonly SharedTransformSystem _xform;
    private readonly List<EntityUid> _stale = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    public CloudOverlay(CloudVisualsSystem clouds)
    {
        IoCManager.InjectDependencies(this);
        ZIndex = 10;

        _clouds = clouds;
        _xform = _entMan.System<SharedTransformSystem>();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return HasContent(_clouds.Foam) || HasContent(_clouds.Bubbles) || _clouds.Smoke.Count > 0;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        DrawLayer(args, _clouds.Foam);
        DrawLayer(args, _clouds.Bubbles);
        foreach (var (grid, smoke) in _clouds.Smoke)
        {
            DrawSmoke(args, grid, smoke);
        }

        args.WorldHandle.UseShader(null);
    }

    private static bool HasContent(CloudLayer layer)
    {
        return layer.Grids.Count > 0 || layer.Fields.Count > 0;
    }

    private void DrawLayer(in OverlayDrawArgs args, CloudLayer layer)
    {
        foreach (var (grid, cells) in layer.Grids)
        {
            DrawGrid(args, layer, grid, cells);
        }

        _stale.Clear();
        foreach (var (grid, field) in layer.Fields)
        {
            if (_timing.RealTime - field.LastUsed > FieldLifetime)
                _stale.Add(grid);
        }

        foreach (var grid in _stale)
        {
            layer.Fields[grid].Dispose();
            layer.Fields.Remove(grid);
        }
    }

    private void DrawGrid(in OverlayDrawArgs args, CloudLayer layer, EntityUid grid, Dictionary<Vector2i, CloudLayer.Cell> cells)
    {
        if (!TryGetArea(args, grid, out var matrix, out var tileSize, out var area))
            return;

        if (!layer.Fields.TryGetValue(grid, out var field))
            layer.Fields[grid] = field = new TileField { Shader = _proto.Index(layer.Shader).InstanceUnique() };

        field.LastUsed = _timing.RealTime;
        field.Begin(area);

        var any = false;
        foreach (var (tile, cell) in cells)
        {
            if (cell.Density < MinDensity || !field.Contains(tile))
                continue;

            field.Set(tile, Pack(cell.Color, cell.Density));
            any = true;
        }

        if (any)
            DrawField(args, field, matrix, tileSize);
    }

    private void DrawSmoke(in OverlayDrawArgs args, EntityUid grid, SmokeGrid smoke)
    {
        if (!TryGetArea(args, grid, out var matrix, out var tileSize, out var area))
            return;

        var field = smoke.Field;
        field.Begin(area);

        var any = false;
        foreach (var (index, tile) in smoke.Simulation.Tiles)
        {
            if (tile.Solid || !field.Contains(index))
                continue;

            for (var y = 0; y < SmokeSimulation.Resolution; y++)
            {
                for (var x = 0; x < SmokeSimulation.Resolution; x++)
                {
                    var drag = tile.GetDrag(x, y) / (FlowRange * 2f);
                    field.Set(index, x, y, Pack(tile.Color, tile.GetDensity(x, y)), new Rgba32(drag.X + 0.5f, drag.Y + 0.5f, 0f, 1f));
                }
            }

            any |= tile.Peak >= MinDensity;
        }

        if (!any || field.Shader == null)
            return;

        var eye = args.Viewport.Eye;
        field.Shader.SetParameter("eyeWorld", eye?.Position.Position ?? args.WorldBounds.Center);
        field.Shader.SetParameter("blockSight", eye?.DrawFov ?? true ? 1f : 0f);
        DrawField(args, field, matrix, tileSize);
    }

    private bool TryGetArea(in OverlayDrawArgs args, EntityUid grid, out Matrix3x2 matrix, out float tileSize, out Box2 area)
    {
        matrix = Matrix3x2.Identity;
        tileSize = 1f;
        area = default;
        if (!_entMan.TryGetComponent<MapGridComponent>(grid, out var gridComp)
            || !_entMan.TryGetComponent<TransformComponent>(grid, out var gridXform)
            || gridXform.MapID != args.MapId)
            return false;

        matrix = _xform.GetWorldMatrix(gridXform);
        if (!Matrix3x2.Invert(matrix, out var inverse))
            return false;

        tileSize = gridComp.TileSize;
        var local = inverse.TransformBox(args.WorldBounds);
        area = new Box2(local.BottomLeft / tileSize, local.TopRight / tileSize);
        return true;
    }

    private static Rgba32 Pack(Color color, float density)
    {
        density = Math.Clamp(density, 0f, 1f);
        return new Rgba32(color.R * density, color.G * density, color.B * density, density);
    }

    private void DrawField(in OverlayDrawArgs args, TileField field, Matrix3x2 matrix, float tileSize)
    {
        field.Upload(_clyde, matrix, tileSize, args.WorldBounds);

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(field.Shader);
        handle.DrawRect(args.WorldBounds, Color.White);
    }
}
