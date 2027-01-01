using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Medical.Heart;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BrainOxygenComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Level = 1f;

    [DataField]
    public float ExactLevel = 1f;

    [ViewVariables]
    public bool Slowed;
}
