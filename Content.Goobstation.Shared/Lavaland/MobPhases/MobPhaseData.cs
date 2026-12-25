using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Goobstation.Shared.Lavaland.MobPhases.Modifiers;

namespace Content.Goobstation.Shared.Lavaland.MobPhases;

/// <summary>
/// Everything a mob does when it enters a phase.
/// </summary>
[DataDefinition]
public sealed partial class MobPhaseData
{
    /// <summary>
    /// Next phase to enter. If null there's no phase meaning the mob just dies.
    /// </summary>
    [DataField]
    public int? NextPhase;

    /// <summary>
    /// Each phase has its own health threshold.
    /// </summary>
    [DataField]
    public Dictionary<MobState, FixedPoint2> Thresholds = new();

    [DataField]
    public MobPhaseTransition? Transition;

    /// <summary>
    /// Modifiers to apply to the mob when switching phases, like health, speed, etc.
    /// </summary>
    [DataField]
    public List<MobPhaseModifier> Modifiers = new();
}
