using Content.Goobstation.Server.Stains;
using Content.Goobstation.Shared.Washing;
using Content.Shared.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Fluids.EntitySystems;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Robust.Shared.Map.Components;
using Content.Shared.Audio;
using Content.Shared.Interaction;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Washing;

public sealed partial class ShowerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private StainSystem _stains = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private SharedMapSystem _map = default!;

    private const string WaterReagent = "Water";
    private static readonly FixedPoint2 WaterPerWash = FixedPoint2.New(0.5f);
    private static readonly FixedPoint2 MaxPuddle = FixedPoint2.New(10f);

    private readonly HashSet<EntityUid> _nearby = new();

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<ShowerComponent> ent, ref MapInitEvent args)
    {
        UpdateVisuals(ent);
    }

    [SubscribeLocalEvent]
    private void OnActivate(Entity<ShowerComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        SetEnabled(ent, !ent.Comp.Enabled);
    }

    public void SetEnabled(Entity<ShowerComponent> ent, bool enabled)
    {
        if (ent.Comp.Enabled == enabled)
            return;

        ent.Comp.Enabled = enabled;
        ent.Comp.NextWash = _timing.CurTime;
        Dirty(ent);
        UpdateVisuals(ent);
        _audio.PlayPvs(enabled ? ent.Comp.StartSound : ent.Comp.EndSound, ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ShowerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var shower, out var xform))
        {
            if (!shower.Enabled || now < shower.NextWash)
                continue;

            shower.NextWash = now + shower.WashInterval;
            if (!xform.Anchored)
            {
                SetEnabled((uid, shower), false);
                continue;
            }

            Wash((uid, shower), xform);
            WetFloor(xform);
        }
    }

    private void Wash(Entity<ShowerComponent> ent, TransformComponent xform)
    {
        _nearby.Clear();
        _lookup.GetEntitiesInRange(xform.Coordinates, ent.Comp.Radius, _nearby, LookupFlags.Dynamic | LookupFlags.Sundries);
        foreach (var uid in _nearby)
        {
            if (_container.IsEntityInContainer(uid))
                continue;

            if (!_stains.WashEntity(uid, ent.Comp.SkinWashFraction, ent.Comp.ClothingWashFraction, ent.Comp.ItemWashFraction))
                continue;

            if (TryComp<FlammableComponent>(uid, out var flammable) && flammable.OnFire)
                _flammable.Extinguish(uid, flammable);
        }
    }

    private void WetFloor(TransformComponent xform)
    {
        if (xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var gridComp))
            return;

        var tile = _map.GetTileRef(grid, gridComp, xform.Coordinates);
        if (_puddle.TryGetPuddle(tile, out var puddle)
            && TryComp<PuddleComponent>(puddle, out var puddleComp)
            && puddleComp.Solution is { } solution
            && solution.Comp.Solution.Volume >= MaxPuddle)
            return;

        _puddle.TrySpillAt(tile, new Solution(WaterReagent, WaterPerWash), out _, false, false);
    }

    private void UpdateVisuals(Entity<ShowerComponent> ent)
    {
        _ambient.SetAmbience(ent, ent.Comp.Enabled);
    }
}
