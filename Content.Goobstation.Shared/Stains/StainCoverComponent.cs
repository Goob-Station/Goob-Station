using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Stains;

[RegisterComponent, NetworkedComponent]
public sealed partial class StainCoverComponent : Component
{
    [DataField]
    public List<string> Slots = new();
}
