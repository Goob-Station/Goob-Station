using Robust.Shared.GameStates;

namespace Content.Goobstation.Common.Medical;

[RegisterComponent, NetworkedComponent]
public sealed partial class SoftCritComponent : Component
{
    [DataField]
    public float SpeedModifier = 0.25f;
}
