using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent]
public sealed partial class CollapsedLungComponent : Component
{
    [DataField]
    public float Severity = 0.15f;

    [DataField]
    public float GrowthPerSecond = 0.0035f;

    [DataField]
    public float StabilizedSeverity = 0.3f;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LabouredBreathingComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public float Severity;

    [ViewVariables]
    public int Breaths;
}
