using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Lavaland.MobPhases;

/// <summary>
/// Calculates current phase of the mob using damage thresholds.
/// </summary>
[RegisterComponent, Access(typeof(MobPhasesSystem))]
[NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class MobPhasesComponent : Component
{
    [DataField, AutoNetworkedField]
    public int CurrentPhase = 1;

    /// <summary>
    /// If true, when the boss heals the damage, allows them to switch to a previous phase.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool CanSwitchBack;

    /// <summary>
    /// At which damage this megafauna switches phases.
    /// </summary>
    [AutoNetworkedField]
    public Dictionary<FixedPoint2, int> PhaseThresholds = new();

    /// <summary>
    /// Stores unscaled phase values that were set on MapInit.
    /// </summary>
    [DataField("phaseThresholds")]
    public Dictionary<FixedPoint2, int> BasePhaseThresholds = new();

    /// <summary>
    /// For resetting phases.
    /// </summary>
    public int StartPhase;

    public Dictionary<MobState, FixedPoint2> StartThresholds = new();

    /// <summary>
    /// Phase number.
    /// </summary>
    [DataField]
    public Dictionary<int, MobPhaseData> Phases = new();

    [AutoNetworkedField]
    public bool Transitioning;

    [AutoNetworkedField, AutoPausedField]
    public TimeSpan TransitionStart;

    [AutoNetworkedField, AutoPausedField]
    public TimeSpan TransitionEnd;
}
