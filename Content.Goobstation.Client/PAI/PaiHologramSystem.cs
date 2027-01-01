using System.Numerics;
using Content.Client.Clothing;
using Content.Client.Graphics;
using Content.Client.Items.Systems;
using Content.Goobstation.Client.Visuals;
using Content.Goobstation.Shared.PAI;
using Content.Shared.CCVar;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Content.Shared.Movement.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Client.PAI;

public sealed partial class PaiHologramSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IOverlayManager _overlay = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSilhouetteSystem _silhouette = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ProtoId<ShaderPrototype> HologramShader = "PaiHologram";
    private static readonly ProtoId<ShaderPrototype> ConeShader = "PaiProjectionCone";
    private static readonly ProtoId<ShaderPrototype> SpotShader = "PaiProjectionSpot";

    private const string PostShaderId = "pai-hologram";
    private const string BaseLayer = "base";
    private const float ExtendTime = 0.4f;
    private const float RevealTime = 0.4f;
    private const float CollapseTime = 0.3f;
    private const float HitTime = 0.5f;
    private const float StrainDistance = 2f;
    private const float MinClearance = 0.05f;
    private const float HeldAlpha = 0.85f;
    private const float IconBrightening = 0.3f;

    private readonly List<Vector2> _outline = new();

    public readonly Dictionary<EntityUid, PaiProjectionVisuals> Projections = new();
    public readonly List<PaiProjectionVisuals> Collapsing = new();

    public override void Initialize()
    {
        base.Initialize();
        _overlay.AddOverlay(new PaiProjectionOverlay(this));
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlay.RemoveOverlay<PaiProjectionOverlay>();

        foreach (var visuals in Projections.Values)
        {
            visuals.Dispose();
        }

        foreach (var visuals in Collapsing)
        {
            visuals.Dispose();
        }

        Projections.Clear();
        Collapsing.Clear();
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<PaiHologramComponent> ent, ref ComponentStartup args)
    {
        var visuals = new PaiProjectionVisuals(
            _prototype.Index(HologramShader).InstanceUnique(),
            _prototype.Index(ConeShader).InstanceUnique(),
            _prototype.Index(SpotShader).InstanceUnique());

        visuals.Hologram.SetParameter("tint", ent.Comp.Color);
        visuals.Hologram.SetParameter("reveal", 0f);
        visuals.Hologram.SetParameter("glitch", 0f);
        Projections[ent] = visuals;

        if (TryComp<SpriteComponent>(ent, out var sprite))
        {
            _sprite.SetPostShader((ent, sprite), new SpriteComponent.PostShaderArgs(PostShaderId, visuals.Hologram)
            {
                Before = ContentPostShaderIds.BeforeOutlines,
            });
        }

        UpdateChassis(ent);
    }

    [SubscribeLocalEvent]
    private void OnState(Entity<PaiHologramComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        UpdateChassis(ent);
    }

    [SubscribeLocalEvent(after: [typeof(ItemSystem)])]
    private void OnGetHeldVisuals(Entity<PaiHologramComponent> ent, ref GetInhandVisualsEvent args)
    {
        ProjectLayers(ent, args.Layers);
    }

    [SubscribeLocalEvent(after: [typeof(ClientClothingSystem)])]
    private void OnGetWornVisuals(Entity<PaiHologramComponent> ent, ref GetEquipmentVisualsEvent args)
    {
        ProjectLayers(ent, args.Layers);
    }

    private void ProjectLayers(Entity<PaiHologramComponent> ent, List<(string, PrototypeLayerData)> layers)
    {
        foreach (var (_, layer) in layers)
        {
            layer.Color = ent.Comp.Color.WithAlpha(HeldAlpha);
            layer.Shader = "unshaded";
        }
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<PaiHologramComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SpriteComponent>(ent, out var sprite))
            _sprite.RemovePostShader((ent, sprite), PostShaderId);

        if (!Projections.Remove(ent, out var visuals))
            return;

        if (!visuals.Visible || !visuals.HasBeam)
        {
            visuals.Dispose();
            return;
        }

        visuals.CollapseStart = _timing.RealTime;
        visuals.CollapseReach = visuals.Reach;
        Collapsing.Add(visuals);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var reducedMotion = _config.GetCVar(CCVars.ReducedMotion);

        foreach (var (uid, visuals) in Projections)
        {
            UpdateProjection(uid, visuals, reducedMotion);
        }

        for (var i = Collapsing.Count - 1; i >= 0; i--)
        {
            var visuals = Collapsing[i];
            var elapsed = (float) (_timing.RealTime - visuals.CollapseStart).TotalSeconds / CollapseTime;
            if (elapsed >= 1f)
            {
                visuals.Dispose();
                Collapsing.RemoveAt(i);
                continue;
            }

            visuals.Reach = visuals.CollapseReach * (1f - elapsed);
        }
    }

    private void UpdateProjection(EntityUid uid, PaiProjectionVisuals visuals, bool reducedMotion)
    {
        visuals.Visible = false;

        if (!TryComp<PaiHologramComponent>(uid, out var hologram))
            return;

        var contained = _container.IsEntityInContainer(uid);
        if (visuals.Resting != hologram.Resting || visuals.Contained != contained)
        {
            visuals.Resting = hologram.Resting;
            visuals.Contained = contained;
            UpdateChassis((uid, hologram));
        }

        var elapsed = (float) (_timing.CurTime - hologram.ProjectedAt).TotalSeconds;
        visuals.Color = hologram.Color;
        visuals.Reach = Math.Clamp(elapsed / ExtendTime, 0f, 1f);
        visuals.Glitch = 0f;
        visuals.Strain = 0f;

        if (!reducedMotion && hologram.LastHit is { } hit)
            visuals.Glitch = Math.Clamp(1f - (float) (_timing.CurTime - hit).TotalSeconds / HitTime, 0f, 1f);

        visuals.Hologram.SetParameter("tint", hologram.Color);
        visuals.Hologram.SetParameter("reveal", Math.Clamp((elapsed - ExtendTime) / RevealTime, 0f, 1f));
        visuals.Hologram.SetParameter("glitch", visuals.Glitch);

        if (contained || !TryComp(hologram.Source, out TransformComponent? sourceXform))
            return;

        var xform = Transform(uid);
        if (xform.MapID == MapId.Nullspace || xform.MapID != sourceXform.MapID)
            return;

        visuals.MapId = xform.MapID;
        visuals.Visible = true;

        if (reducedMotion)
            return;

        var distance = Vector2.Distance(_transform.GetWorldPosition(sourceXform), _transform.GetWorldPosition(xform));
        visuals.Strain = Math.Clamp((distance - hologram.LeashRange + StrainDistance) / StrainDistance, 0f, 1f);
    }

    public void UpdateBeam(EntityUid uid, PaiProjectionVisuals visuals, Angle eyeRotation)
    {
        visuals.HasBeam = false;

        if (!TryComp<PaiHologramComponent>(uid, out var hologram)
            || !TryComp<SpriteComponent>(uid, out var sprite)
            || !TryComp(hologram.Source, out TransformComponent? sourceXform))
            return;

        visuals.From = _transform.GetWorldPosition(sourceXform);
        _silhouette.GetOutline((uid, sprite), eyeRotation, _outline);
        if (_outline.Count == 0)
            return;

        var center = Vector2.Zero;
        foreach (var point in _outline)
        {
            center += point;
        }

        var direction = center / _outline.Count - visuals.From;
        if (direction.LengthSquared() < MinClearance * MinClearance)
            return;

        direction = Vector2.Normalize(direction);
        var normal = new Vector2(-direction.Y, direction.X);
        var clearance = float.MaxValue;
        var highest = float.MinValue;
        var lowest = float.MaxValue;

        foreach (var point in _outline)
        {
            var offset = point - visuals.From;
            var along = Vector2.Dot(offset, direction);
            if (along < MinClearance)
                return;

            clearance = MathF.Min(clearance, along);
            var slope = Vector2.Dot(offset, normal) / along;

            if (slope > highest)
            {
                highest = slope;
                visuals.Upper = point;
            }

            if (slope < lowest)
            {
                lowest = slope;
                visuals.Lower = point;
            }
        }

        visuals.Clearance = clearance - MinClearance;
        visuals.HasBeam = true;
    }

    private void UpdateChassis(Entity<PaiHologramComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite)
            || !_prototype.TryIndex(ent.Comp.Chassis, out var chassis))
            return;

        var color = _container.IsEntityInContainer(ent)
            ? Color.InterpolateBetween(ent.Comp.Color, Color.White, IconBrightening)
            : Color.White;

        SetChassisLayers((ent, sprite), chassis, color, ent.Comp.Resting);
    }

    public void SetChassisLayers(Entity<SpriteComponent> ent, PaiChassisPrototype chassis, Color color, bool resting = false)
    {
        var restState = resting ? chassis.RestState : null;
        var idle = new PrototypeLayerData
        {
            RsiPath = chassis.Sprite.ToString(),
            State = restState ?? chassis.State,
            Color = color,
        };
        var moving = new PrototypeLayerData
        {
            RsiPath = chassis.Sprite.ToString(),
            State = restState ?? chassis.MovingState ?? chassis.State,
            Color = color,
        };

        var isMoving = false;
        if (TryComp<SpriteMovementComponent>(ent, out var movement))
        {
            movement.NoMovementLayers[BaseLayer] = idle;
            movement.MovementLayers[BaseLayer] = moving;
            isMoving = movement.IsMoving;
        }

        _sprite.LayerSetData(ent.AsNullable(), BaseLayer, isMoving ? moving : idle);
    }
}
