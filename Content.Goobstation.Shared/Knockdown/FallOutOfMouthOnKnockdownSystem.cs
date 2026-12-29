using Content.Shared.Inventory;
using Content.Shared.Stunnable;

namespace Content.Goobstation.Shared.Knockdown;

public sealed partial class FallOutOfMouthOnKnockdownSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;

    [SubscribeLocalEvent]
    private void OnKnockedDown(Entity<InventoryComponent> ent, ref KnockedDownEvent args)
    {
        if (!TryComp<KnockedDownComponent>(ent, out var knocked) || !knocked.AutoStand)
            return;

        var slots = _inventory.GetSlotEnumerator(ent.AsNullable(), SlotFlags.MASK);
        while (slots.NextItem(out var item, out var slot))
        {
            if (HasComp<FallOutOfMouthOnKnockdownComponent>(item))
                _inventory.TryUnequip(ent, slot.Name, force: true, predicted: true, inventory: ent.Comp);
        }
    }
}
