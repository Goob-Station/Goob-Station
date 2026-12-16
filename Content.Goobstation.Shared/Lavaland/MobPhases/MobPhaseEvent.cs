namespace Content.Goobstation.Shared.Lavaland.MobPhases;

public readonly record struct MobPhaseChangedEvent
(
    int OldPhase,
    int NewPhase
);

/// <summary>
/// Raised on a mob when it starts transitioning into a phase.
/// </summary>
public readonly record struct MobPhaseTransitionStartedEvent(int Phase);

/// <summary>
/// Raised on a mob when it finishes transitioning into a phase.
/// </summary>
public readonly record struct MobPhaseTransitionEndedEvent(int Phase);

/// <summary>
/// Raised on a mob when a phase is defeated and it moves on to the next one.
/// </summary>
public readonly record struct MobPhaseDefeatedEvent(int Phase);
