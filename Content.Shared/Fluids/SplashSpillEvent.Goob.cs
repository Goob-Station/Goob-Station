using Content.Shared.Chemistry.Components;
using Robust.Shared.Map;

namespace Content.Shared.Fluids;

[ByRefEvent]
public readonly record struct SplashSpillEvent(EntityUid Entity, EntityCoordinates Coordinates, Solution Solution);

[ByRefEvent]
public readonly record struct SolutionSplashedOnEvent(EntityUid User, EntityUid Container, EntityUid Target, Solution Solution);
