using Content.Shared.Chemistry.Components;

namespace Content.Shared.Medical;

[ByRefEvent]
public readonly record struct VomitedEvent(EntityUid Uid, Solution Solution);
