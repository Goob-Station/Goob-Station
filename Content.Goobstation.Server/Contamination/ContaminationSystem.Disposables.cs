using Content.Goobstation.Shared.Disposable;
using Content.Shared.Hands;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;

namespace Content.Goobstation.Server.Contamination;

public sealed partial class ContaminationSystem
{
    [SubscribeLocalEvent]
    private void OnDisposableLeftHand(Entity<DisposableComponent> ent, ref GotUnequippedHandEvent args)
    {
        ent.Comp.LeftHandTick = _timing.CurTick;
    }

    [SubscribeLocalEvent]
    private void OnDisposableEquipped(Entity<DisposableComponent> ent, ref GotEquippedEvent args)
    {
        ent.Comp.EquippedTick = _timing.CurTick;

        if (ent.Comp.LeftHandTick != _timing.CurTick)
            return;

        var dirtyFace = (args.SlotFlags & SlotFlags.MASK) != 0 && !HasWashedFace(args.Equipee);
        var dirtyHands = (args.SlotFlags & SlotFlags.GLOVES) != 0 && !HasWashedHands(args.Equipee);
        if (dirtyFace || dirtyHands)
            MarkNonSterile(ent);
    }
}
