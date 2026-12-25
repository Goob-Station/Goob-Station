using Robust.Shared.Prototypes;

namespace Content.Goobstation.Common.Kitchen;

[ByRefEvent]
public readonly record struct MealSpawnedEvent(EntityUid Result, int Complexity, EntProtoId? Buff);
