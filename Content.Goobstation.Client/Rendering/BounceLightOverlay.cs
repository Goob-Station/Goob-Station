using System.Numerics;
using System.Runtime.InteropServices;
using Content.Client.Graphics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class BounceLightOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> SeedShader = "GiSeed";
    private static readonly ProtoId<ShaderPrototype> JumpFloodShader = "GiJumpFlood";
    private static readonly ProtoId<ShaderPrototype> TraceShader = "GiTrace";
    private static readonly ProtoId<ShaderPrototype> CompositeShader = "GiComposite";
    private static readonly ProtoId<ShaderPrototype> CopyShader = "GiCopy";
    private static readonly ProtoId<ShaderPrototype> CopyByPixelShader = "LightCopy";
    private static readonly ProtoId<ShaderPrototype> EmissionSeedShader = "GiEmissionSeed";

    private const float HistoryWeight = 0.85f;
    private const float HistoryFrameRate = 60f;

    private const int FrameCycle = 64;

    private const int MaxSeedVertices = 4096;

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private ILightManager _lightManager = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IOverlayManager _overlayManager = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public const int ContentZIndex = SoftLightOverlay.ContentZIndex - 1;

    private readonly OverlayResourceCache<CachedResources> _resources = new();
    private readonly RenderingSystem _rendering;
    private readonly OccluderSystem _occluders;
    private readonly SharedTransformSystem _xform;

    private readonly ShaderInstance _seedShaderInst;
    private readonly ShaderInstance _jumpFloodShaderInst;
    private readonly ShaderInstance _traceShaderInst;
    private readonly ShaderInstance _compositeShaderInst;
    private readonly ShaderInstance _copyShaderInst;
    private readonly ShaderInstance _copyByPixelShaderInst;
    private readonly ShaderInstance _emissionSeedShaderInst;

    private int _frame;

    private const float Distance = 6f;
    private const float Strength = 0.6f;
    private const float Blur = 4f;
    private const float SurfaceTint = 0.6f;
    private const float FloorBounce = 10f;
    private const float MaxLightScale = 0.5f;

    private readonly List<Vector2> _vertices = new(4096);
    private readonly List<ushort> _indices = new(6144);

    private bool _unsupported;
    private float _historyWeight = HistoryWeight;

    public BounceLightOverlay(RenderingSystem rendering)
    {
        _rendering = rendering;
        IoCManager.InjectDependencies(this);
        ZIndex = ContentZIndex;

        _occluders = _entMan.System<OccluderSystem>();
        _xform = _entMan.System<SharedTransformSystem>();

        _seedShaderInst = _proto.Index(SeedShader).InstanceUnique();
        _jumpFloodShaderInst = _proto.Index(JumpFloodShader).InstanceUnique();
        _traceShaderInst = _proto.Index(TraceShader).InstanceUnique();
        _compositeShaderInst = _proto.Index(CompositeShader).InstanceUnique();
        _copyShaderInst = _proto.Index(CopyShader).InstanceUnique();
        _copyByPixelShaderInst = _proto.Index(CopyByPixelShader).InstanceUnique();
        _emissionSeedShaderInst = _proto.Index(EmissionSeedShader).InstanceUnique();
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        _historyWeight = MathF.Pow(HistoryWeight, Math.Clamp(args.DeltaSeconds, 0f, 0.25f) * HistoryFrameRate);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        var eye = args.Viewport.Eye;
        if (_unsupported || eye == null
            || eye != _eye.CurrentEye
            || !eye.DrawLight
            || !_lightManager.Enabled
            || !_lightManager.DrawLighting)
            return false;

        return _entMan.TryGetComponent<MapComponent>(args.MapUid, out var map) && map.LightingEnabled;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var viewport = args.Viewport;
        var eye = viewport.Eye!;
        var light = viewport.LightRenderTarget;
        var size = GetTargetSize(viewport, _rendering.BounceResolution);

        var res = _resources.GetForViewport(viewport, static _ => new CachedResources());
        if (res.SeedA?.Size != size && !TryCreateTargets(res, size))
            return;

        var historyValid = res.HistoryValid && res.HistoryMap == args.MapId;

        var handle = args.WorldHandle;
        var sizeF = (Vector2) size;
        var giMatrix = res.SeedA!.GetWorldToLocalMatrix(eye, viewport.RenderScale * (sizeF / viewport.Size));
        var giBounds = args.WorldBounds.Enlarged(1f);

        var pixelsPerTile = (Vector2.Transform(Vector2.UnitX, giMatrix) - Vector2.Transform(Vector2.Zero, giMatrix)).Length();
        var maxDistance = MathF.Max(1f, Distance * pixelsPerTile);

        var emission = res.Emission!;
        Texture? emissionSource = null;
        var emissionBounds = default(Box2Rotated);
        Texture? albedoSource = null;
        var hasEmission = _rendering.BounceDetail
            && _overlayManager.TryGetOverlay<PostProcessOverlay>(out var post)
            && post.TryGetEmission(viewport, args.MapId, out emissionSource, out albedoSource, out emissionBounds);
        if (hasEmission)
        {
            var emissionTexture = emissionSource!;
            var sourceBounds = emissionBounds;
            handle.RenderInRenderTarget(emission,
                () =>
                {
                    handle.UseShader(_copyShaderInst);
                    handle.SetTransform(giMatrix);
                    handle.DrawTextureRect(emissionTexture, sourceBounds);
                }, Color.Black);
        }

        var albedo = res.Albedo!;
        var hasAlbedo = hasEmission && albedoSource != null;
        if (hasAlbedo)
        {
            var albedoTexture = albedoSource!;
            var sourceBounds = emissionBounds;
            handle.RenderInRenderTarget(albedo,
                () =>
                {
                    handle.UseShader(_copyShaderInst);
                    handle.SetTransform(giMatrix);
                    handle.DrawTextureRect(albedoTexture, sourceBounds);
                }, Color.Transparent);
        }

        var mapId = args.MapId;
        var queryBounds = args.WorldAABB.Enlarged(1f);
        handle.RenderInRenderTarget(res.SeedA,
            () =>
            {
                handle.UseShader(_seedShaderInst);
                handle.SetTransform(Matrix3x2.Identity);
                var state = new OccluderQueryState(this, handle, giMatrix);
                _occluders.QueryAabb(ref state,
                    static (ref OccluderQueryState state, in ComponentTreeEntry<OccluderComponent> entry) =>
                    {
                        state.Overlay.AppendPolygon(entry, ref state);
                        return true;
                    },
                    mapId,
                    queryBounds);
                Flush(handle);

                if (hasEmission)
                {
                    _emissionSeedShaderInst.SetParameter("targetSize", sizeF);
                    handle.UseShader(_emissionSeedShaderInst);
                    handle.SetTransform(giMatrix);
                    handle.DrawTextureRect(emission.Texture, giBounds);
                }
            }, Color.Transparent);

        var step = 1;
        while (step < maxDistance && step < Math.Max(size.X, size.Y))
            step <<= 1;

        _jumpFloodShaderInst.SetParameter("targetSize", sizeF);
        var source = res.SeedA;
        var dest = res.SeedB!;
        for (; step >= 1; step >>= 1)
        {
            _jumpFloodShaderInst.SetParameter("stepSize", (float) step);
            var input = source;
            handle.RenderInRenderTarget(dest,
                () =>
                {
                    handle.UseShader(_jumpFloodShaderInst);
                    handle.SetTransform(giMatrix);
                    handle.DrawTextureRect(input.Texture, giBounds);
                }, Color.Transparent);

            (source, dest) = (dest, source);
        }

        var sdf = source;

        var history = res.History!;
        if (historyValid)
        {
            var accumulated = res.Accumulated!;
            var previousBounds = res.HistoryBounds;
            handle.RenderInRenderTarget(history,
                () =>
                {
                    handle.UseShader(_copyShaderInst);
                    handle.SetTransform(giMatrix);
                    handle.DrawTextureRect(accumulated.Texture, previousBounds);
                }, Color.Transparent);
        }
        else
        {
            handle.RenderInRenderTarget(history, () => { }, Color.Transparent);
        }

        _traceShaderInst.SetParameter("LIGHT_TEXTURE", light.Texture);
        _traceShaderInst.SetParameter("targetSize", sizeF);
        _traceShaderInst.SetParameter("maxDistance", maxDistance);
        _traceShaderInst.SetParameter("rays", _rendering.BounceRays);
        _traceShaderInst.SetParameter("HISTORY_TEXTURE", history.Texture);
        _traceShaderInst.SetParameter("EMISSION_TEXTURE", emission.Texture);
        _traceShaderInst.SetParameter("ALBEDO_TEXTURE", albedo.Texture);
        _traceShaderInst.SetParameter("surfaceTint", hasAlbedo ? SurfaceTint : 0f);
        _traceShaderInst.SetParameter("floorBounce", hasAlbedo ? FloorBounce : 0f);
        _traceShaderInst.SetParameter("emissionGain", hasEmission
            ? 1f / Strength
            : 0f);
        _traceShaderInst.SetParameter("historyWeight", _historyWeight);
        _traceShaderInst.SetParameter("feedback", Strength);
        _frame = (_frame + 1) % FrameCycle;
        _traceShaderInst.SetParameter("frame", (float) _frame);
        var accumulatedTarget = res.Accumulated!;
        handle.RenderInRenderTarget(accumulatedTarget,
            () =>
            {
                handle.UseShader(_traceShaderInst);
                handle.SetTransform(giMatrix);
                handle.DrawTextureRect(sdf.Texture, giBounds);
            }, Color.Black);

        res.HistoryValid = true;
        res.HistoryBounds = args.WorldBounds;
        res.HistoryMap = args.MapId;

        _copyByPixelShaderInst.SetParameter("targetSize", sizeF);
        handle.RenderInRenderTarget(res.Bounce!,
            () =>
            {
                handle.UseShader(_copyByPixelShaderInst);
                handle.SetTransform(giMatrix);
                handle.DrawTextureRect(accumulatedTarget.Texture, giBounds);
            }, Color.Black);

        _clyde.BlurRenderTarget(viewport, res.Bounce!, res.BlurBuffer!, eye, Blur);

        var lightMatrix = light.GetWorldToLocalMatrix(eye, viewport.RenderScale * (light.Size / (Vector2) viewport.Size));
        giBounds.GetCorners(out var bottomLeft, out var bottomRight, out _, out var topLeft);
        var shader = _compositeShaderInst;
        shader.SetParameter("FOV_TEXTURE", viewport.FovRenderTarget.Texture);
        shader.SetParameter("fovEnabled", eye.DrawFov ? 1f : 0f);
        shader.SetParameter("fovOrigin", bottomLeft - eye.Position.Position);
        shader.SetParameter("fovAxisX", bottomRight - bottomLeft);
        shader.SetParameter("fovAxisY", topLeft - bottomLeft);
        shader.SetParameter("targetSize", (Vector2) light.Size);
        shader.SetParameter("strength", Strength);

        var bounce = res.Bounce!;
        handle.RenderInRenderTarget(light,
            () =>
            {
                handle.UseShader(shader);
                handle.SetTransform(lightMatrix);
                handle.DrawTextureRect(bounce.Texture, giBounds);
            }, null);

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private static Vector2i GetTargetSize(IClydeViewport viewport, float resolution)
    {
        var light = (Vector2) viewport.LightRenderTarget.Size;
        var size = Vector2.Min(light, (Vector2) viewport.Size * MaxLightScale) * resolution;
        return new Vector2i(
            Math.Max(1, (int) MathF.Ceiling(size.X)),
            Math.Max(1, (int) MathF.Ceiling(size.Y)));
    }

    private bool TryCreateTargets(CachedResources res, Vector2i size)
    {
        res.Dispose();

        try
        {
            var seedFormat = new RenderTargetFormatParameters(RenderTargetColorFormat.RG32F);
            var format = new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba16F);
            var smooth = new TextureSampleParameters { Filter = true };
            res.SeedA = _clyde.CreateRenderTarget(size, seedFormat, name: "gi-seed-a");
            res.SeedB = _clyde.CreateRenderTarget(size, seedFormat, name: "gi-seed-b");
            res.History = _clyde.CreateRenderTarget(size, format, name: "gi-history");
            res.Bounce = _clyde.CreateRenderTarget(size, format, smooth, name: "gi-bounce");
            res.Accumulated = _clyde.CreateRenderTarget(size, format, name: "gi-accumulated");
            res.Emission = _clyde.CreateRenderTarget(size, format, smooth, name: "gi-emission-reprojected");
            res.Albedo = _clyde.CreateRenderTarget(size, format, smooth, name: "gi-albedo-reprojected");
            res.BlurBuffer = _clyde.CreateRenderTarget(size, format, smooth, name: "gi-bounce-blur");
            return true;
        }
        catch (Exception e)
        {
            res.Dispose();
            _unsupported = true;
            _log.GetSawmill("rendering").Warning($"Bounce light disabled, no float render targets: {e.Message}");
            return false;
        }
    }

    private void AppendPolygon(in ComponentTreeEntry<OccluderComponent> entry, ref OccluderQueryState state)
    {
        var polygon = entry.Component.Polygon;
        if (polygon.Length < 3)
            return;

        Matrix3x2 matrix;
        if (entry.Transform.ParentUid == entry.Component.TreeUid)
        {
            if (state.TreeUid != entry.Transform.ParentUid)
            {
                state.TreeUid = entry.Transform.ParentUid;
                state.TreeToTarget = Matrix3x2.Multiply(_xform.GetWorldMatrix(entry.Transform.ParentUid), state.WorldToTarget);
            }

            matrix = Matrix3x2.Multiply(entry.Transform.LocalMatrix, state.TreeToTarget);
        }
        else
        {
            matrix = Matrix3x2.Multiply(_xform.GetWorldMatrix(entry.Transform), state.WorldToTarget);
        }

        if (_vertices.Count + polygon.Length > MaxSeedVertices)
            Flush(state.Handle);

        var indexBase = (ushort) _vertices.Count;
        foreach (var vertex in polygon)
        {
            _vertices.Add(Vector2.Transform(vertex, matrix));
        }

        for (var i = 1; i < polygon.Length - 1; i++)
        {
            _indices.Add(indexBase);
            _indices.Add((ushort) (indexBase + i));
            _indices.Add((ushort) (indexBase + i + 1));
        }
    }

    private void Flush(DrawingHandleWorld handle)
    {
        if (_vertices.Count == 0)
            return;

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList,
            CollectionsMarshal.AsSpan(_indices),
            CollectionsMarshal.AsSpan(_vertices),
            Color.White);

        _vertices.Clear();
        _indices.Clear();
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();

        base.DisposeBehavior();
    }

    private struct OccluderQueryState(BounceLightOverlay overlay, DrawingHandleWorld handle, Matrix3x2 worldToTarget)
    {
        public readonly BounceLightOverlay Overlay = overlay;
        public readonly DrawingHandleWorld Handle = handle;
        public readonly Matrix3x2 WorldToTarget = worldToTarget;
        public EntityUid TreeUid = EntityUid.Invalid;
        public Matrix3x2 TreeToTarget = Matrix3x2.Identity;
    }

    private sealed class CachedResources : IDisposable
    {
        public IRenderTexture? SeedA;
        public IRenderTexture? SeedB;
        public IRenderTexture? Bounce;
        public IRenderTexture? BlurBuffer;

        public IRenderTexture? Accumulated;

        public IRenderTexture? History;
        public IRenderTexture? Emission;

        public IRenderTexture? Albedo;
        public bool HistoryValid;
        public Box2Rotated HistoryBounds;
        public MapId HistoryMap;

        public void Dispose()
        {
            Accumulated?.Dispose();
            Accumulated = null;
            Emission?.Dispose();
            Emission = null;
            Albedo?.Dispose();
            Albedo = null;
            HistoryValid = false;
            SeedA?.Dispose();
            SeedB?.Dispose();
            Bounce?.Dispose();
            BlurBuffer?.Dispose();
            History?.Dispose();
            SeedA = SeedB = Bounce = BlurBuffer = History = null;
        }
    }
}
