namespace Content.Goobstation.Shared.Lavaland.MobPhases;

/// <summary>
/// Some stuff you can do when a mob transitions from one phase to the next.
/// </summary>
[DataDefinition]
public sealed partial class MobPhaseTransition
{
    /// <summary>
    /// How many seconds to transition. Zero means instant.
    /// </summary>
    [DataField(required: true)]
    public float Duration;

    /// <summary>
    /// If true, mob has godmode during transition.
    /// </summary>
    [DataField]
    public bool Invulnerable;

    /// <summary>
    /// If true, no attacks or movement during transition.
    /// </summary>
    [DataField]
    public bool Freeze;

    /// <summary>
    /// If not null then health gets restored on phase transition.
    /// </summary>
    [DataField]
    public float? RestoreHealthTo;
}
