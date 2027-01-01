using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Maps;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class PostProcessOverlay
{
    private static readonly ProtoId<ShaderPrototype> EmissionShader = "GiEmissionExtract";
    private static readonly ProtoId<ShaderPrototype> AlbedoShader = "GiAlbedoExtract";
    private static readonly ProtoId<ShaderPrototype> MaskShader = "GiClear";

    private const float EmissionScale = 0.25f;
    private const float EmissionThreshold = 0.1f;
    private const float SpaceLightStrength = 0.3f;
    private const float MovingSpriteMargin = 0.25f;

    private static readonly Color DefaultSpaceLight = Color.FromHex("#9db8ff");

    private readonly ShaderInstance _emissionShader;
    private readonly ShaderInstance _albedoShader;
    private readonly ShaderInstance _maskShader;
    private readonly Predicate<Tile> _isStationTile;
    private readonly HashSet<Entity<SpriteComponent>> _movingSprites = new();
    private readonly List<Box2Rotated> _movingSpriteBounds = new();

    private bool _emissionUnsupported;

    private bool EmissionWanted => _rendering.BounceLight && _rendering.BounceDetail && !_emissionUnsupported;

    public bool TryGetEmission(IClydeViewport viewport,
        MapId map,
        [NotNullWhen(true)] out Texture? texture,
        out Texture? albedo,
        out Box2Rotated bounds)
    {
        texture = null;
        albedo = null;
        bounds = default;

        var res = _resources.GetForViewport(viewport, static _ => new CachedResources());
        if (res.Emission == null || res.EmissionFrame != _timing.CurFrame - 1 || res.EmissionMap != map)
            return false;

        texture = res.Emission.Texture;
        albedo = res.Albedo?.Texture;
        bounds = res.EmissionBounds;
        return true;
    }

    private void DrawEmission(in OverlayDrawArgs args)
    {
        var viewport = args.Viewport;
        var size = GetScaledSize(viewport, EmissionScale);
        var res = _resources.GetForViewport(viewport, static _ => new CachedResources());
        if (res.Emission?.Size != size && !TryCreateEmissionTargets(res, size))
            return;

        var handle = args.WorldHandle;
        var matrix = res.Emission!.GetWorldToLocalMatrix(viewport.Eye!, viewport.RenderScale * (size / (Vector2) viewport.Size));
        var bounds = args.WorldBounds.Enlarged(1f);
        var station = _gridStencil.GetTileStencil(args, "station-tiles", _isStationTile).Texture;
        var light = viewport.LightRenderTarget.Texture;

        _emissionShader.SetParameter("SCREEN_TEXTURE", ScreenTexture!);
        _emissionShader.SetParameter("LIGHT_TEXTURE", light);
        _emissionShader.SetParameter("STENCIL_TEXTURE", station);
        _emissionShader.SetParameter("targetSize", (Vector2) size);
        _emissionShader.SetParameter("threshold", EmissionThreshold);
        _emissionShader.SetParameter("emissionStrength", 1f);
        _emissionShader.SetParameter("starlight", GetSpaceLight(args.MapUid) * SpaceLightStrength);
        _albedoShader.SetParameter("SCREEN_TEXTURE", ScreenTexture!);
        _albedoShader.SetParameter("LIGHT_TEXTURE", light);
        _albedoShader.SetParameter("STENCIL_TEXTURE", station);
        _albedoShader.SetParameter("targetSize", (Vector2) size);
        _maskShader.SetParameter("STENCIL_TEXTURE", station);
        _maskShader.SetParameter("targetSize", (Vector2) size);

        CollectMovingSprites(args.MapId, args.WorldAABB, viewport.Eye!.Rotation);
        DrawSurface(handle, res.Emission, _emissionShader, matrix, bounds, Color.Black);
        DrawSurface(handle, res.Albedo!, _albedoShader, matrix, bounds, Color.Transparent);
        _movingSpriteBounds.Clear();

        res.EmissionFrame = _timing.CurFrame;
        res.EmissionBounds = args.WorldBounds;
        res.EmissionMap = args.MapId;
    }

    private bool TryCreateEmissionTargets(CachedResources res, Vector2i size)
    {
        res.Emission?.Dispose();
        res.Albedo?.Dispose();
        res.Emission = null;
        res.Albedo = null;

        try
        {
            var format = new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba16F);
            res.Emission = _clyde.CreateRenderTarget(size, format, SmoothSampling, name: "gi-emission");
            res.Albedo = _clyde.CreateRenderTarget(size, format, SmoothSampling, name: "gi-albedo");
            return true;
        }
        catch (Exception e)
        {
            res.Emission?.Dispose();
            res.Emission = null;
            _emissionUnsupported = true;
            _log.GetSawmill("rendering").Warning($"Glow capture disabled, no float render targets: {e.Message}");
            return false;
        }
    }

    private void DrawSurface(DrawingHandleWorld handle,
        IRenderTexture target,
        ShaderInstance shader,
        Matrix3x2 matrix,
        Box2Rotated bounds,
        Color clear)
    {
        handle.RenderInRenderTarget(target,
            () =>
            {
                handle.UseShader(shader);
                handle.SetTransform(matrix);
                handle.DrawRect(bounds, Color.White);

                handle.UseShader(_maskShader);
                foreach (var box in _movingSpriteBounds)
                {
                    handle.DrawRect(box, Color.Transparent);
                }
            },
            clear);

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private void CollectMovingSprites(MapId mapId, Box2 worldAABB, Angle eyeRotation)
    {
        _movingSprites.Clear();
        _movingSpriteBounds.Clear();
        _lookup.GetEntitiesIntersecting(mapId,
            worldAABB,
            _movingSprites,
            LookupFlags.Dynamic | LookupFlags.Sundries | LookupFlags.Approximate);

        foreach (var sprite in _movingSprites)
        {
            if (!sprite.Comp.Visible || _entMan.GetComponent<TransformComponent>(sprite.Owner).Anchored)
                continue;

            var (position, rotation) = _xform.GetWorldPositionRotation(sprite.Owner);
            _movingSpriteBounds.Add(_sprite.CalculateBounds(sprite, position, rotation, eyeRotation).Enlarged(MovingSpriteMargin));
        }

        _movingSprites.Clear();
    }

    private bool IsStationTile(Tile tile)
    {
        return !tile.IsEmpty && _tileDefs[tile.TypeId] is not ContentTileDefinition { ShowsSpace: true };
    }

    private Vector3 GetSpaceLight(EntityUid map)
    {
        var color = Color.FromSrgb(DefaultSpaceLight);
        if (_entMan.TryGetComponent<MapLightComponent>(map, out var mapLight))
            color = Color.FromSrgb(mapLight.AmbientLightColor);

        var rgb = new Vector3(color.R, color.G, color.B);
        var peak = MathF.Max(rgb.X, MathF.Max(rgb.Y, rgb.Z));
        return peak > 0.001f ? rgb / peak : Vector3.Zero;
    }
}
