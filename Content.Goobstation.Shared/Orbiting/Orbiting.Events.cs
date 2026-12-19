using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Orbiting;

public sealed partial class OrbitingRingEvent : InstantActionEvent
{
    /// <summary>
    /// Overrides the component's distance if set.
    /// </summary>
    [DataField]
    public float? Distance;

    /// <summary>
    /// Overrides the component's prototype if set.
    /// </summary>
    [DataField]
    public EntProtoId? Prototype;
}
