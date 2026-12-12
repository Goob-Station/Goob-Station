using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.ContinuousBeam;

[RegisterComponent, NetworkedComponent]
public sealed partial class ContinuousBeamGunComponent : Component
{
    [DataField]
    public TimeSpan KeepAlive = TimeSpan.FromSeconds(0.25);
}
