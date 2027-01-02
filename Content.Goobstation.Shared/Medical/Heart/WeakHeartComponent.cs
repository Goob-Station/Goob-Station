using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Medical.Heart;

[RegisterComponent, NetworkedComponent]
public sealed partial class WeakHeartComponent : Component
{
    [DataField]
    public TimeSpan Remaining = TimeSpan.FromMinutes(5);

    [DataField]
    public float Strain;
}
