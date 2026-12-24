namespace Content.Shared._Shitmed.Surgery;

public sealed class SurgerySanitizationEvent : HandledEntityEventArgs;

public sealed class SurgeryPainEvent : CancellableEntityEventArgs;

public sealed class SurgeryIgnorePreviousStepsEvent : HandledEntityEventArgs;

[ByRefEvent]
public readonly record struct SurgeryStepContaminationEvent(EntityUid User, EntityUid Body, EntityUid Part, EntityUid Tool);
