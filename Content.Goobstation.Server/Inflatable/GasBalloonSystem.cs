using Content.Goobstation.Shared.Inflatable;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Destructible;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Containers;

namespace Content.Goobstation.Server.Inflatable;

public sealed partial class GasBalloonSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private GasTankSystem _gasTank = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnInflateDoAfter(Entity<InflatableComponent> ent, ref InflateDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        var air = _atmos.GetContainingMixture(args.User, false, true)?.RemoveVolume(ent.Comp.BreathVolume)
            ?? new GasMixture(ent.Comp.BreathVolume);

        args.Handled = Inflate(ent, args.User, air, Loc.GetString("inflatable-blow-done", ("item", ent.Owner)));
    }

    [SubscribeLocalEvent]
    private void OnInteractUsing(Entity<InflatableComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<GasTankComponent>(args.Used, out var tank))
            return;

        if (_container.TryGetContainingContainer(ent.Owner, out _) && !_hands.IsHolding(args.User, ent.Owner))
            return;

        var air = _gasTank.RemoveAirVolume((args.Used, tank), ent.Comp.TankVolume);
        args.Handled = Inflate(ent, args.User, air, Loc.GetString("inflatable-tank-done", ("item", ent.Owner), ("tank", args.Used)));
    }

    private bool Inflate(Entity<InflatableComponent> ent, EntityUid user, GasMixture air, string message)
    {
        var balloon = Spawn(ent.Comp.Inflated, _transform.GetMapCoordinates(ent));
        EnsureComp<GasBalloonComponent>(balloon).Air = air;

        if (_hands.IsHolding(user, ent.Owner, out var hand) && _hands.TryDrop(user, hand, checkActionBlocker: false, doDropInteraction: false))
            _hands.TryPickup(user, balloon, hand, checkActionBlocker: false);

        _popup.PopupEntity(message, user, user);
        QueueDel(ent);
        return true;
    }

    [SubscribeLocalEvent]
    private void OnTerminating(Entity<GasBalloonComponent> ent, ref EntityTerminatingEvent args)
    {
        var xform = Transform(ent);
        if (xform.MapUid is not { } map || TerminatingOrDeleted(map) || TerminatingOrDeleted(xform.ParentUid))
            return;

        if (ent.Comp.Air is { } air && _atmos.GetContainingMixture(ent.Owner, false, true) is { } environment)
            _atmos.Merge(environment, air);
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<GasBalloonComponent> ent, ref DestructionEventArgs args)
    {
        if (ent.Comp.Remains is { } remains)
            Spawn(remains, _transform.GetMapCoordinates(ent));
    }
}
