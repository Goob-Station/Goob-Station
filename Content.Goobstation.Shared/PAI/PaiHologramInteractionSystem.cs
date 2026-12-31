using Content.Shared.Actions;
using Content.Shared.Clothing.EntitySystems;
using Content.Shared.DoAfter;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.PAI;

public sealed partial class PaiHologramInteractionSystem : EntitySystem
{
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<PaiHologramComponent> ent, ref MapInitEvent args)
    {
        _actions.AddAction(ent, ref ent.Comp.RestActionEntity, ent.Comp.RestAction);
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnInteractionAttempt(Entity<PaiHologramComponent> ent, ref InteractionAttemptEvent args)
    {
        args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnPickupAttempt(Entity<PaiHologramComponent> ent, ref GettingPickedUpAttemptEvent args)
    {
        if (args.Cancelled || _prototype.Index(ent.Comp.Chassis).Carriable)
            return;

        args.Cancel();

        if (args.ShowPopup)
            _popup.PopupClient(Loc.GetString("pai-holoform-too-big", ("name", Name(ent))), ent.Owner, args.User);
    }

    [SubscribeLocalEvent]
    private void OnToggleRest(Entity<PaiHologramComponent> ent, ref PaiToggleRestActionEvent args)
    {
        SetResting(ent, !ent.Comp.Resting);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnMoveInput(Entity<PaiHologramComponent> ent, ref MoveInputEvent args)
    {
        if (_timing.ApplyingState || !args.HasDirectionalMovement)
            return;

        if (TryGetCarrier(ent, out var carrier))
            StartWriggling(ent, carrier);
        else
            SetResting(ent, false);
    }

    [SubscribeLocalEvent]
    private void OnWriggledFree(Entity<PaiHologramComponent> ent, ref PaiWriggleFreeDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetCarrier(ent, out var carrier) || carrier != args.Target)
            return;

        args.Handled = _container.TryRemoveFromContainer(ent.Owner);
    }

    public void SetChassis(Entity<PaiHologramComponent> ent, ProtoId<PaiChassisPrototype> id)
    {
        var chassis = _prototype.Index(id);
        ent.Comp.Chassis = id;
        Dirty(ent);

        _item.SetHeldPrefix(ent, chassis.HeldPrefix);
        _clothing.SetEquippedPrefix(ent, chassis.HeldPrefix);

        if (!chassis.Carriable && TryGetCarrier(ent, out _))
            _container.TryRemoveFromContainer(ent.Owner, true);
    }

    private void SetResting(Entity<PaiHologramComponent> ent, bool resting)
    {
        if (ent.Comp.Resting == resting)
            return;

        ent.Comp.Resting = resting;
        Dirty(ent);
        _actions.SetToggled(ent.Comp.RestActionEntity, resting);
    }

    private void StartWriggling(Entity<PaiHologramComponent> ent, EntityUid carrier)
    {
        var doAfter = new DoAfterArgs(EntityManager,
            ent.Owner,
            ent.Comp.WriggleTime,
            new PaiWriggleFreeDoAfterEvent(),
            ent.Owner,
            target: carrier)
        {
            NeedHand = false,
            RequireCanInteract = false,
            CancelDuplicate = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _popup.PopupClient(Loc.GetString("escape-inventory-component-start-resisting"), ent.Owner, ent.Owner);

        if (_net.IsServer)
            _popup.PopupEntity(Loc.GetString("escape-inventory-component-start-resisting-target"), carrier, carrier);
    }

    private bool TryGetCarrier(EntityUid uid, out EntityUid carrier)
    {
        carrier = default;
        if (!_container.TryGetContainingContainer((uid, null, null), out var container)
            || !HasComp<HandsComponent>(container.Owner) && !HasComp<InventoryComponent>(container.Owner))
            return false;

        carrier = container.Owner;
        return true;
    }
}
