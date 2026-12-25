using Content.Shared.Chemistry.Components;

namespace Content.Shared.Nutrition;

[ByRefEvent]
public readonly record struct PressurizedSolutionSprayedEvent(EntityUid Container, EntityUid? Target, Solution Solution);
