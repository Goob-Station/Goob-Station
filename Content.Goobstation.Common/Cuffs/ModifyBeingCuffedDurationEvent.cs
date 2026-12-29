namespace Content.Goobstation.Common.Cuffs;

[ByRefEvent]
public record struct ModifyBeingCuffedDurationEvent(EntityUid User, float Duration);
