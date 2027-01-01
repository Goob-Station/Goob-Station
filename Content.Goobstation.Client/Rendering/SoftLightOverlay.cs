using System.Numerics;
using Content.Client.Graphics;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class SoftLightOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> CopyShader = "LightCopy";
    private static readonly ProtoId<ShaderPrototype> TonemapShader = "LightTonemap";

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private ILightManager _light = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public const int ContentZIndex = -150;

    private const float Knee = 0.7f;
    private const float MaxLight = 1.15f;

    private readonly OverlayResourceCache<CachedResources> _resources = new();
    private readonly ShaderInstance _copy;
    private readonly ShaderInstance _tonemap;

    private bool _unsupported;

    public SoftLightOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = ContentZIndex;

        _copy = _proto.Index(CopyShader).InstanceUnique();
        _tonemap = _proto.Index(TonemapShader).InstanceUnique();
        _tonemap.SetParameter("knee", Knee);
        _tonemap.SetParameter("maxLight", MaxLight);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return !_unsupported
            && args.Viewport.Eye is { DrawLight: true }
            && _light.Enabled
            && _light.DrawLighting
            && _entMan.TryGetComponent<MapComponent>(args.MapUid, out var map)
            && map.LightingEnabled;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var viewport = args.Viewport;
        var target = viewport.LightRenderTarget;
        var res = _resources.GetForViewport(viewport, static _ => new CachedResources());

        if (res.Copy?.Size != target.Size)
        {
            res.Copy?.Dispose();
            res.Copy = null;

            try
            {
                res.Copy = _clyde.CreateRenderTarget(target.Size,
                    new RenderTargetFormatParameters(RenderTargetColorFormat.R11FG11FB10F),
                    name: "soft-light-copy");
            }
            catch (Exception e)
            {
                _unsupported = true;
                _log.GetSawmill("rendering").Warning($"Soft light disabled, no float render targets: {e.Message}");
                return;
            }
        }

        var size = (Vector2) target.Size;
        var matrix = target.GetWorldToLocalMatrix(viewport.Eye!, viewport.RenderScale * (size / (Vector2) viewport.Size));
        var bounds = args.WorldBounds.Enlarged(1f);
        var handle = args.WorldHandle;
        var copy = res.Copy;

        _copy.SetParameter("targetSize", size);
        _tonemap.SetParameter("targetSize", size);

        handle.RenderInRenderTarget(copy,
            () =>
            {
                handle.UseShader(_copy);
                handle.SetTransform(matrix);
                handle.DrawTextureRect(target.Texture, bounds);
            },
            null);

        handle.RenderInRenderTarget(target,
            () =>
            {
                handle.UseShader(_tonemap);
                handle.SetTransform(matrix);
                handle.DrawTextureRect(copy.Texture, bounds);
            },
            null);

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();
        base.DisposeBehavior();
    }

    private sealed class CachedResources : IDisposable
    {
        public IRenderTexture? Copy;

        public void Dispose()
        {
            Copy?.Dispose();
            Copy = null;
        }
    }
}
