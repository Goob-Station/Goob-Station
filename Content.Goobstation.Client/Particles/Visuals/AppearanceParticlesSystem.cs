using System.Numerics;
using Content.Goobstation.Shared.Particles;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Placeable;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Particles.Visuals;

public sealed partial class AppearanceParticlesSystem : EntitySystem
{
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private ParticleSystem _particles = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SpriteAnchorSystem _anchor = default!;

    private const float AimDistance = 10f;

    private readonly Dictionary<EntityUid, ActiveState> _active = new();
    private readonly List<EntityUid> _removed = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(ParticleSystem));
    }

    [SubscribeLocalEvent]
    private void OnAppearanceChange(Entity<AppearanceParticlesComponent> ent, ref AppearanceChangeEvent args)
    {
        var state = _appearance.TryGetData(ent, ent.Comp.Key, out var data, args.Component) ? data.ToString() : null;
        if (ent.Comp.RequiredKey is { } required
            && (!_appearance.TryGetData(ent, required, out bool enabled, args.Component) || !enabled))
            state = null;

        if (_active.TryGetValue(ent, out var active) && active.State == state)
            return;

        Stop(ent);

        List<ProtoId<ParticleEffectPrototype>>? effects = null;
        List<ProtoId<ParticleEffectPrototype>>? placedEffects = null;
        if (state != null)
        {
            ent.Comp.States.TryGetValue(state, out effects);
            ent.Comp.PlacedStates.TryGetValue(state, out placedEffects);
        }

        if (state == null || effects == null && placedEffects == null)
        {
            if (active != null)
                PlayEndEffects(ent);

            return;
        }

        active = new ActiveState(state, placedEffects);
        if (effects != null)
            Start(ent, effects, _anchor.GetPosition(GetSprite(ent), Vector2.Zero), active.Emitters);

        _active[ent] = active;
        UpdateEmitters(ent, active);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<AppearanceParticlesComponent> ent, ref ComponentShutdown args)
    {
        Stop(ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        foreach (var (uid, active) in _active)
        {
            if (TryComp(uid, out AppearanceParticlesComponent? comp))
                UpdateEmitters((uid, comp), active);
        }
    }

    private void UpdateEmitters(Entity<AppearanceParticlesComponent> ent, ActiveState active)
    {
        Move(active.Emitters, GetEmitPosition(ent), Transform(ent).GridUid);
        Aim(ent, active.Emitters);

        if (active.PlacedEffects is not { } effects)
            return;

        var placed = CompOrNull<ItemPlacerComponent>(ent)?.PlacedEntities;
        _removed.Clear();
        foreach (var item in active.Placed.Keys)
        {
            if (placed == null || !placed.Contains(item) || !CanEmitFromPlaced(item))
                _removed.Add(item);
        }

        foreach (var item in _removed)
        {
            if (active.Placed.Remove(item, out var emitters))
                Stop(emitters);
        }

        if (placed == null)
            return;

        foreach (var item in placed)
        {
            if (!CanEmitFromPlaced(item) || !TryComp(item, out SpriteComponent? sprite))
                continue;

            var position = _anchor.GetPosition((item, sprite), Vector2.Zero);
            if (!active.Placed.TryGetValue(item, out var emitters))
            {
                active.Placed[item] = emitters = new List<ActiveEmitter>();
                Start(ent, effects, position, emitters);
            }

            Move(emitters, position, Transform(item).GridUid);
        }
    }

    private void PlayEndEffects(Entity<AppearanceParticlesComponent> ent)
    {
        if (ent.Comp.EndEffects.Count == 0 || GetEmitPosition(ent) is not { } position)
            return;

        foreach (var effect in ent.Comp.EndEffects)
        {
            if (_particles.SpawnEffect(effect, position) is { } emitter)
                _particles.SetFrame(emitter, Transform(ent).GridUid);
        }
    }

    private void Aim(Entity<AppearanceParticlesComponent> ent, List<ActiveEmitter> emitters)
    {
        if (ent.Comp.Direction is not { } direction || emitters.Count == 0)
            return;

        var target = _anchor.GetPosition(GetSprite(ent), GetOffset(ent) + direction * AimDistance);
        foreach (var emitter in emitters)
        {
            emitter.TargetPosition = target.Position;
        }
    }

    private static Vector2 GetOffset(Entity<AppearanceParticlesComponent> ent)
    {
        return ent.Comp.Offset + (ent.Comp.IconPixel is { } pixel ? SpriteAnchorSystem.PixelToOffset(pixel) : Vector2.Zero);
    }

    private void Start(
        Entity<AppearanceParticlesComponent> ent,
        List<ProtoId<ParticleEffectPrototype>> effects,
        MapCoordinates position,
        List<ActiveEmitter> emitters)
    {
        Color? tint = ent.Comp.TintFromLight && TryComp(ent, out PointLightComponent? light) ? light.Color : null;
        foreach (var effect in effects)
        {
            if (_particles.SpawnEffect(effect, position, colorOverride: tint) is { } emitter)
                emitters.Add(emitter);
        }
    }

    private void Move(List<ActiveEmitter> emitters, MapCoordinates? position, EntityUid? grid)
    {
        foreach (var emitter in emitters)
        {
            emitter.Intensity = position == null ? 0f : 1f;
            if (position is not { } coords)
                continue;

            emitter.MapCoords = coords;
            if (emitter.Frame != grid)
            {
                emitter.Frame = null;
                _particles.SetFrame(emitter, grid);
            }
        }
    }

    private bool CanEmitFromPlaced(EntityUid item)
    {
        return Exists(item) && !_container.IsEntityInContainer(item);
    }

    private MapCoordinates? GetEmitPosition(Entity<AppearanceParticlesComponent> ent)
    {
        if (!_container.TryGetContainingContainer((ent.Owner, null, null), out var container))
        {
            return _anchor.GetPosition(GetSprite(ent), GetOffset(ent));
        }

        var holder = container.Owner;
        if (_container.IsEntityInContainer(holder)
            || !TryComp(holder, out SpriteComponent? sprite)
            || !sprite.Visible
            || GetHeldKey(holder, container.ID) is not { } key
            || !ent.Comp.HeldPixels.TryGetValue(key, out var pixels))
            return null;

        var facing = _anchor.GetFacing((holder, sprite));
        return pixels.TryGetValue(facing, out var held)
            ? _anchor.GetPosition((holder, sprite), SpriteAnchorSystem.PixelToOffset(held), facing)
            : null;
    }

    private string? GetHeldKey(EntityUid holder, string containerId)
    {
        if (TryComp(holder, out HandsComponent? hands) && _hands.TryGetHand((holder, hands), containerId, out var hand))
        {
            return hand.Value.Location switch
            {
                HandLocation.Left => "left",
                HandLocation.Right => "right",
                _ => null,
            };
        }

        return HasComp<InventoryComponent>(holder) ? containerId : null;
    }

    private Entity<SpriteComponent> GetSprite(EntityUid uid)
    {
        return (uid, Comp<SpriteComponent>(uid));
    }

    private void Stop(EntityUid uid)
    {
        if (!_active.Remove(uid, out var active))
            return;

        Stop(active.Emitters);
        foreach (var emitters in active.Placed.Values)
        {
            Stop(emitters);
        }
    }

    private static void Stop(List<ActiveEmitter> emitters)
    {
        foreach (var emitter in emitters)
        {
            emitter.Exhausted = true;
        }
    }

    private sealed class ActiveState(string state, List<ProtoId<ParticleEffectPrototype>>? placedEffects)
    {
        public readonly string State = state;
        public readonly List<ProtoId<ParticleEffectPrototype>>? PlacedEffects = placedEffects;
        public readonly List<ActiveEmitter> Emitters = new();
        public readonly Dictionary<EntityUid, List<ActiveEmitter>> Placed = new();
    }
}
