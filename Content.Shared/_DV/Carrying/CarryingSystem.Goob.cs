using System.Numerics;
using Content.Goobstation.Common.Emoting;
using Content.Shared.Foldable;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Robust.Shared.Physics.Events;
using Content.Shared.Standing;
using Content.Shared.Storage.Components;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Utility;

namespace Content.Shared._DV.Carrying;

public sealed partial class CarryingSystem
{
    [Dependency] private MobStateSystem _mobState = default!;

    private const double PiggybackSlowdown = 0.075;
    private static readonly Vector2 PiggybackOffset = new(0f, 0.2f);
    private static readonly SpriteSpecifier CarryIcon =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_Goobstation/Interface/Emotes/emote_menu.rsi"), "carry");

    private void OnGetEmoteInteractions(Entity<CarriableComponent> ent, ref GetEmoteInteractionsEvent args)
    {
        var user = args.User;
        if (!args.CanInteract || !args.CanAccess || user == ent.Owner || !CanCarry(user, ent))
            return;

        args.Interactions.Add(new EmoteInteraction
        {
            Id = "carry",
            Name = Loc.GetString("carry-verb"),
            Icon = CarryIcon,
            Priority = 10,
            Act = () => StartCarryDoAfter(user, ent),
        });
    }

    private bool CanCarryGoob(EntityUid carried)
    {
        return !TryComp<FoldableComponent>(carried, out var foldable) || !foldable.IsFolded;
    }

    private EntityUid GetCarryMassSource(EntityUid carried)
    {
        if (!TryComp<EntityStorageComponent>(carried, out var storage) || storage.Contents == null)
            return carried;

        var heaviest = carried;
        var heaviestMass = TryComp<PhysicsComponent>(carried, out var ownPhysics) ? ownPhysics.Mass : 0f;
        foreach (var contained in storage.Contents.ContainedEntities)
        {
            if (!TryComp<PhysicsComponent>(contained, out var physics) || physics.Mass <= heaviestMass)
                continue;

            heaviest = contained;
            heaviestMass = physics.Mass;
        }

        return heaviest;
    }

    public bool CanPiggyback(EntityUid carrier, EntityUid rider)
    {
        return carrier != rider // kill me
            && TryComp<CarriableComponent>(rider, out var carriable)
            && _mobState.IsAlive(carrier)
            && _mobState.IsAlive(rider)
            && !HasComp<CarryingComponent>(carrier)
            && !HasComp<BeingCarriedComponent>(carrier)
            && !HasComp<BeingCarriedComponent>(rider)
            && HasComp<MapGridComponent>(Transform(carrier).ParentUid)
            && _hands.CountFreeHands(carrier) >= carriable.FreeHandsRequired
            && !_standingState.IsDown(carrier)
            && !_standingState.IsDown(rider)
            && GetPickupDuration(carrier, rider).TotalSeconds < 9f;
    }

    public bool TryPiggyback(EntityUid carrier, EntityUid rider)
    {
        if (!CanPiggyback(carrier, rider))
            return false;

        Carry(carrier, rider, true);
        return true;
    }

    public bool IsPiggybackMount(EntityUid rider, EntityUid other)
    {
        return TryComp<BeingCarriedComponent>(rider, out var carried)
            && carried.Piggyback
            && carried.Carrier == other;
    }

    [SubscribeLocalEvent]
    private void OnCarrierPreventCollide(Entity<CarryingComponent> ent, ref PreventCollideEvent args)
    {
        if (!ent.Comp.Piggyback)
            return;

        var rider = ent.Comp.Carried;
        if (TryComp<ProjectileComponent>(args.OtherEntity, out var projectile) && projectile.Shooter == rider
            || TryComp<ThrownItemComponent>(args.OtherEntity, out var thrown) && thrown.Thrower == rider)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnRiderMobStateChanged(Entity<BeingCarriedComponent> ent, ref MobStateChangedEvent args)
    {
        if (_timing.ApplyingState || !ent.Comp.Piggyback || args.NewMobState == MobState.Alive)
            return;

        DropCarried(ent.Comp.Carrier, ent);
    }

    [SubscribeLocalEvent]
    private void OnRiderDowned(Entity<BeingCarriedComponent> ent, ref DownedEvent args)
    {
        if (_timing.ApplyingState || !ent.Comp.Piggyback)
            return;

        DropCarried(ent.Comp.Carrier, ent);
    }

    [SubscribeLocalEvent]
    private void OnCarrierDowned(Entity<CarryingComponent> ent, ref DownedEvent args)
    {
        if (_timing.ApplyingState || !ent.Comp.Piggyback)
            return;

        DropCarried(ent, ent.Comp.Carried);
    }
}
