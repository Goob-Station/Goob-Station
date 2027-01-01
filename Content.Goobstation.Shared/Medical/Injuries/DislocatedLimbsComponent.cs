using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DislocatedLimbsComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public bool LeftArm;

    [ViewVariables, AutoNetworkedField]
    public bool RightArm;

    [ViewVariables, AutoNetworkedField]
    public int Legs;

    [ViewVariables]
    public TimeSpan NextPopup;
}
