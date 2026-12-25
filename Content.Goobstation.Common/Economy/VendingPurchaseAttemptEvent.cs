namespace Content.Goobstation.Common.Economy;

[ByRefEvent]
public record struct VendingPurchaseAttemptEvent(EntityUid User, string Item, bool Regular, bool Cancelled = false, bool Silent = false);
