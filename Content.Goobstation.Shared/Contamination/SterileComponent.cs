using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Contamination;

[RegisterComponent, NetworkedComponent]
public sealed partial class SterileComponent : Component
{
    [DataField]
    public bool Permanent;
}
