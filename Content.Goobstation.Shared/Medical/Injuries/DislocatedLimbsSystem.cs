using Content.Shared._Shitmed.DoAfter;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Wieldable.Components;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Medical.Injuries;

public sealed partial class DislocatedLimbsSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan PopupInterval = TimeSpan.FromSeconds(2);

    private const float DoAfterMultiplier = 1.6f;
    private const float LegSpeedModifier = 0.6f;

    [SubscribeLocalEvent]
    private void OnHandUsable(Entity<DislocatedLimbsComponent> ent, ref HandUsableEvent args)
    {
        if (!IsDisabled(ent.Comp, args.Location))
            return;

        args.Usable = false;
        args.Reason = "dislocation-hand-disabled";
    }

    [SubscribeLocalEvent]
    private void OnHandInsertAttempt(Entity<DislocatedLimbsComponent> ent, ref ContainerIsInsertingAttemptEvent args)
    {
        if (_hands.TryGetHand(ent.Owner, args.Container.ID, out var hand) && IsDisabled(ent.Comp, hand.Value.Location))
            args.Cancel();
    }

    [SubscribeLocalEvent]
    private void OnBeforeInteractHand(Entity<DislocatedLimbsComponent> ent, ref BeforeInteractHandEvent args)
    {
        if (args.Handled || args.Target == ent.Owner || !IsActiveHandDisabled(ent))
            return;

        args.Handled = true;
        PopupLimp(ent);
    }

    [SubscribeLocalEvent]
    private void OnAttemptMelee(Entity<DislocatedLimbsComponent> ent, ref AttemptMeleeEvent args)
    {
        if (args.Cancelled || !IsHandDisabled(ent, args.Weapon))
            return;

        args.Cancelled = true;
        PopupLimp(ent);
    }

    [SubscribeLocalEvent]
    private void OnShotAttempted(Entity<DislocatedLimbsComponent> ent, ref ShotAttemptedEvent args)
    {
        if (args.Used.Owner == ent.Owner || !IsHandDisabled(ent, args.Used.Owner))
            return;

        args.Cancel();
        PopupLimp(ent);
    }

    [SubscribeLocalEvent]
    private void OnGetDoAfterDelay(Entity<DislocatedLimbsComponent> ent, ref GetDoAfterDelayMultiplierEvent args)
    {
        if (ent.Comp.LeftArm || ent.Comp.RightArm)
            args.Multiplier *= DoAfterMultiplier;
    }

    [SubscribeLocalEvent]
    private void OnRefreshSpeed(Entity<DislocatedLimbsComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        for (var i = 0; i < ent.Comp.Legs; i++)
        {
            args.ModifySpeed(LegSpeedModifier);
        }
    }

    private bool IsHandDisabled(Entity<DislocatedLimbsComponent> ent, EntityUid weapon)
    {
        if (TryComp(weapon, out WieldableComponent? wieldable) && wieldable.Wielded)
            return ent.Comp.LeftArm || ent.Comp.RightArm;

        return IsActiveHandDisabled(ent);
    }

    private bool IsActiveHandDisabled(Entity<DislocatedLimbsComponent> ent)
    {
        return _hands.TryGetHand(ent.Owner, _hands.GetActiveHand(ent.Owner), out var hand)
            && IsDisabled(ent.Comp, hand.Value.Location);
    }

    public static bool IsDisabled(DislocatedLimbsComponent comp, HandLocation location)
    {
        return location switch
        {
            HandLocation.Left => comp.LeftArm,
            HandLocation.Right => comp.RightArm,
            _ => false,
        };
    }

    private void PopupLimp(Entity<DislocatedLimbsComponent> ent)
    {
        if (!_timing.IsFirstTimePredicted || _timing.CurTime < ent.Comp.NextPopup)
            return;

        ent.Comp.NextPopup = _timing.CurTime + PopupInterval;
        _popup.PopupClient(Loc.GetString("dislocation-arm-limp"), ent, ent, PopupType.SmallCaution);
    }
}
