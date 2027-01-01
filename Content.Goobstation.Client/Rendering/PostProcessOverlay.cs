using System.Numerics;
using Content.Client.Graphics;
using Content.Client.Light.EntitySystems;
using Content.Goobstation.Client.Atmos;
using Content.Shared.Maps;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.Rendering;

public sealed partial class PostProcessOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> PostProcessShader = "ScreenPostProcess";
    private static readonly ProtoId<ShaderPrototype> BloomShader = "BloomExtract";

    private const float BloomScale = 0.5f;
    private const float BloomThreshold = 0.15f;
    private const float BloomRadius = 10f;
    private const float DustStrength = 0.6f;

    private static readonly TextureSampleParameters SmoothSampling = new() { Filter = true };

    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILightManager _light = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ITileDefinitionManager _tileDefs = default!;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    public const int ContentZIndex = -130;

    private readonly OverlayResourceCache<CachedResources> _resources = new();
    private readonly RenderingSystem _rendering;
    private readonly AreaTintSystem _tint;
    private readonly DamageScreenSystem _damage;
    private readonly EntityLookupSystem _lookup;
    private readonly GridStencilSystem _gridStencil;
    private readonly SharedMapSystem _map;
    private readonly SharedTransformSystem _xform;
    private readonly SpriteSystem _sprite;
    private readonly ShaderInstance _shader;
    private readonly ShaderInstance _bloomShader;
    private readonly Predicate<Tile> _isSolidFloor;

    public PostProcessOverlay(RenderingSystem rendering)
    {
        IoCManager.InjectDependencies(this);
        ZIndex = ContentZIndex;

        _rendering = rendering;
        _airFlow = _entMan.System<AirFlowSystem>();
        _tint = _entMan.System<AreaTintSystem>();
        _damage = _entMan.System<DamageScreenSystem>();
        _lookup = _entMan.System<EntityLookupSystem>();
        _gridStencil = _entMan.System<GridStencilSystem>();
        _map = _entMan.System<SharedMapSystem>();
        _xform = _entMan.System<SharedTransformSystem>();
        _sprite = _entMan.System<SpriteSystem>();
        _shader = _proto.Index(PostProcessShader).InstanceUnique();
        _bloomShader = _proto.Index(BloomShader).InstanceUnique();
        _emissionShader = _proto.Index(EmissionShader).InstanceUnique();
        _albedoShader = _proto.Index(AlbedoShader).InstanceUnique();
        _maskShader = _proto.Index(MaskShader).InstanceUnique();
        _isSolidFloor = IsSolidFloor;
        _isStationTile = IsStationTile;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return args.Viewport.Eye is { } eye
            && eye == _eye.CurrentEye
            && args.MapId != MapId.Nullspace
            && (EmissionWanted || ScreenEffectsWanted());
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        var viewport = args.Viewport;
        var eye = viewport.Eye!;
        var lit = eye.DrawLight
            && _light.Enabled
            && _light.DrawLighting
            && _entMan.TryGetComponent<MapComponent>(args.MapUid, out var map)
            && map.LightingEnabled;

        var bloom = lit ? _rendering.Bloom : 0f;
        var bloomTexture = bloom > 0f ? DrawBloom(args) : null;

        if (lit && EmissionWanted)
            DrawEmission(args);

        if (!ScreenEffectsWanted())
            return;

        var grade = _tint.Current;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("LIGHT_TEXTURE", viewport.LightRenderTarget.Texture);
        _shader.SetParameter("BLOOM_TEXTURE", bloomTexture ?? ScreenTexture);
        _shader.SetParameter("lightAvailable", lit ? 1f : 0f);
        _shader.SetParameter("bloom", bloom);
        _shader.SetParameter("dust", lit && _rendering.DustMotes ? DustStrength : 0f);
        _shader.SetParameter("FIELD", ScreenTexture);
        var windy = lit && _rendering.DustMotes && UploadWind(args);
        _shader.SetParameter("windAvailable", windy ? 1f : 0f);
        _shader.SetParameter("vignette", _rendering.Vignette);
        _shader.SetParameter("grain", _rendering.FilmGrain);
        _shader.SetParameter("radiationGrain", _damage.RadiationGrain);
        _shader.SetParameter("colorSplit", _damage.ColorSplit);
        _shader.SetParameter("gradeTint", grade.Tint);
        _shader.SetParameter("gradeShadows", grade.Shadows);
        _shader.SetParameter("gradeSaturation", grade.Saturation);
        _shader.SetParameter("gradeContrast", grade.Contrast);

        args.WorldBounds.GetCorners(out var bottomLeft, out var bottomRight, out _, out var topLeft);
        _shader.SetParameter("worldOrigin", bottomLeft);
        _shader.SetParameter("worldAxisX", bottomRight - bottomLeft);
        _shader.SetParameter("worldAxisY", topLeft - bottomLeft);
        _shader.SetParameter("FOV_TEXTURE", viewport.FovRenderTarget.Texture);
        _shader.SetParameter("fovEnabled", lit && eye.DrawFov && _light.DrawHardFov ? 1f : 0f);
        _shader.SetParameter("eyePosition", eye.Position.Position);

        var handle = args.WorldHandle;
        handle.SetTransform(Matrix3x2.Identity);
        handle.UseShader(_shader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }

    private bool ScreenEffectsWanted()
    {
        return _rendering.Bloom > 0f
            || _rendering.Vignette > 0f
            || _rendering.FilmGrain > 0f
            || _rendering.DustMotes
            || _damage.ColorSplit > 0f
            || _damage.RadiationGrain > 0f
            || !_tint.Current.IsIdentity;
    }

    private bool IsSolidFloor(Tile tile)
    {
        return !tile.IsEmpty && _tileDefs[tile.TypeId] is ContentTileDefinition { MapAtmosphere: false, ShowsSpace: false };
    }

    private static Vector2i GetScaledSize(IClydeViewport viewport, float scale)
    {
        return new Vector2i(
            Math.Max(1, (int) MathF.Ceiling(viewport.Size.X * scale)),
            Math.Max(1, (int) MathF.Ceiling(viewport.Size.Y * scale)));
    }

    private Texture DrawBloom(in OverlayDrawArgs args)
    {
        var viewport = args.Viewport;
        var size = GetScaledSize(viewport, BloomScale);
        var res = _resources.GetForViewport(viewport, static _ => new CachedResources());

        if (res.Bloom?.Size != size)
        {
            res.Bloom?.Dispose();
            res.BloomBuffer?.Dispose();
            var format = new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb);
            res.Bloom = _clyde.CreateRenderTarget(size, format, SmoothSampling, name: "bloom");
            res.BloomBuffer = _clyde.CreateRenderTarget(size, format, SmoothSampling, name: "bloom-blur");
        }

        var target = res.Bloom;
        var handle = args.WorldHandle;
        var matrix = target.GetWorldToLocalMatrix(viewport.Eye!, viewport.RenderScale * (size / (Vector2) viewport.Size));
        var bounds = args.WorldBounds.Enlarged(1f);
        var solid = _gridStencil.GetTileStencil(args, "solid-floor", _isSolidFloor);

        _bloomShader.SetParameter("SCREEN_TEXTURE", ScreenTexture!);
        _bloomShader.SetParameter("LIGHT_TEXTURE", viewport.LightRenderTarget.Texture);
        _bloomShader.SetParameter("STENCIL_TEXTURE", solid.Texture);
        _bloomShader.SetParameter("targetSize", (Vector2) size);
        _bloomShader.SetParameter("threshold", BloomThreshold);

        handle.RenderInRenderTarget(target,
            () =>
            {
                handle.UseShader(_bloomShader);
                handle.SetTransform(matrix);
                handle.DrawRect(bounds, Color.White);
            },
            Color.Black);

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
        _clyde.BlurRenderTarget(viewport, target, res.BloomBuffer!, viewport.Eye!, BloomRadius);
        return target.Texture;
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();
        _windField.Dispose();
        base.DisposeBehavior();
    }

    private sealed class CachedResources : IDisposable
    {
        public IRenderTexture? Bloom;
        public IRenderTexture? BloomBuffer;

        public IRenderTexture? Emission;
        public IRenderTexture? Albedo;
        public uint EmissionFrame;
        public Box2Rotated EmissionBounds;
        public MapId EmissionMap;

        public void Dispose()
        {
            Bloom?.Dispose();
            BloomBuffer?.Dispose();
            Emission?.Dispose();
            Albedo?.Dispose();
            Bloom = null;
            BloomBuffer = null;
            Emission = null;
            Albedo = null;
        }
    }
}
