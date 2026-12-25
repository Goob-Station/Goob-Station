using Content.Shared.Chemistry.Components;

namespace Content.Shared.Chemistry;

[ByRefEvent]
public readonly record struct ReagentTouchedEvent(EntityUid Target, Solution Solution);
