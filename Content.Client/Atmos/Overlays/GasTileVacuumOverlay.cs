using System.Numerics;
using Content.Client.Graphics;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Atmos.EntitySystems;
using Content.Shared.CCVar;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing; // Goob
using Color = Robust.Shared.Maths.Color;

namespace Content.Client.Atmos.Overlays;

/// <summary>
/// Overlay responsible for rendering vacuum overlay.
/// </summary>
public sealed partial class GasTileVacuumOverlay : Overlay
{
    /// <summary>
    /// Draw before other overlays so the vacuum shader does not desaturate them.
    /// </summary>
    public const int ContentZIndex = -1;

    public override bool RequestScreenTexture { get; set; } = true;
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    private static readonly ProtoId<ShaderPrototype> VacuumOverlayShader = "VacuumDesaturation";
    private static readonly Color EmptyColor = new(0, 0, 0, 0);

    [Dependency] private IEntityManager _entManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IGameTiming _timing = default!; // Goob
    [Dependency] private IConfigurationManager _configManager = default!;

    private readonly SharedMapSystem _maps;
    private readonly SharedTransformSystem _xformSys;
    private readonly ShaderInstance _unshader;
    private readonly ShaderInstance _shader;

    private List<Entity<MapGridComponent>> _intersectingGrids = new();
    private readonly OverlayResourceCache<CachedResources> _resources = new();

    // Overlay settings
    private float _intensity; // overlay intensity. 0.0f = turned off, 1.0f = full grayscale

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public GasTileVacuumOverlay()
    {
        IoCManager.InjectDependencies(this);
        ZIndex = ContentZIndex;
        _maps = _entManager.System<SharedMapSystem>();
        _xformSys = _entManager.System<SharedTransformSystem>();

        _unshader = _proto.Index(UnshadedShader).Instance();
        _shader = _proto.Index(VacuumOverlayShader).InstanceUnique();
        _configManager.OnValueChanged(CCVars.VacuumOverlayIntensity, SetVacuumOverlayIntensity, invokeImmediately: true);
    }

    private void SetVacuumOverlayIntensity(float intensity)
    {
        _intensity = MathHelper.Clamp(intensity, 0f, 1f);
        _shader.SetParameter("intensity", _intensity);
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (args.MapId == MapId.Nullspace)
            return false;

        var res = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());

        // Goob start
        CollectTiles(args, res);
        if (_rects.Count == 0)
            return false;
        // Goob end

        var target = args.Viewport.RenderTarget;

        // Probably the resolution of the game window changed, remake the textures.
        if (res.VacuumTarget?.Texture.Size != target.Size)
        {
            res.VacuumTarget?.Dispose();
            res.VacuumTarget = _clyde.CreateRenderTarget(
                target.Size,
                new RenderTargetFormatParameters(RenderTargetColorFormat.Rgba8Srgb),
                name: $"{nameof(GasTileVacuumOverlay)}-blur");
        }

        args.WorldHandle.UseShader(_unshader);

        var worldHandle = args.WorldHandle;

        // We're rendering in the context of the vacuum target texture, which will encode data as to where vacuum effect will be
        args.WorldHandle.RenderInRenderTarget(res.VacuumTarget,
            () => DrawTiles(worldHandle), // Goob
            // This clears the buffer to all zero first...
            EmptyColor);

        return true;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var res = _resources.GetForViewport(args.Viewport, static _ => new CachedResources());

        if (ScreenTexture is null || res.VacuumTarget is null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);

        args.WorldHandle.UseShader(_shader);
        args.WorldHandle.DrawTextureRect(res.VacuumTarget.Texture, args.WorldBounds);

        args.WorldHandle.UseShader(null);
        args.WorldHandle.SetTransform(Matrix3x2.Identity);
    }

    protected override void DisposeBehavior()
    {
        _resources.Dispose();

        _configManager.UnsubValueChanged(CCVars.VacuumOverlayIntensity, SetVacuumOverlayIntensity);
        base.DisposeBehavior();
    }

    internal sealed class CachedResources : IDisposable
    {
        public IRenderTexture? VacuumTarget;

        // Goob start
        public readonly Dictionary<(EntityUid Grid, Vector2i Chunk), ChunkFade> Fades = new();
        public TimeSpan LastDraw;
        public uint Pass;
        // Goob end

        public void Dispose()
        {
            VacuumTarget?.Dispose();
        }
    }
}
