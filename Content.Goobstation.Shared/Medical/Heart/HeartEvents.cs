namespace Content.Goobstation.Shared.Medical.Heart;

[ByRefEvent]
public readonly record struct CprPerformedEvent(EntityUid User);

[ByRefEvent]
public record struct GetBrainOxygenLimitEvent(float Limit);

[ByRefEvent]
public record struct GetHeartRateEvent(float Rate);

[ByRefEvent]
public record struct BreathAttemptEvent(bool Cancelled = false);
