using Content.Goobstation.Common.Economy;

namespace Content.Shared.VendingMachines;

public abstract partial class SharedVendingMachineSystem
{
    private bool GoobTryPurchase(EntityUid uid, VendingMachineComponent component, VendingMachineInventoryEntry entry, EntityUid? user)
    {
        if (user is not { } buyer)
            return true;

        var ev = new VendingPurchaseAttemptEvent(buyer, entry.ID, entry.Type == InventoryType.Regular);
        RaiseLocalEvent(uid, ref ev);

        if (!ev.Cancelled)
            return true;

        if (!ev.Silent)
            Deny((uid, component), buyer);

        return false;
    }
}
