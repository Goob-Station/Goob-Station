namespace Content.Goobstation.Common.Economy;

[ByRefEvent]
public record struct CargoOrderPrepayEvent(EntityUid Console, EntityUid User, EntityUid Station, int OrderId, int Cost, string Product, bool Requested, bool Handled = false, bool Cancelled = false);

[ByRefEvent]
public record struct CargoOrderPrepaidSettledEvent(int OrderId, int Cost);

[ByRefEvent]
public record struct CargoOrderPrepaidRefundEvent(int OrderId);

[ByRefEvent]
public record struct CargoOrderCancelAttemptEvent(EntityUid Actor, int OrderId, bool Allowed = false);
