using Robust.Shared.GameStates;

namespace Content.Shared._Shitmed.Medical.Surgery.Bandages;

[RegisterComponent, NetworkedComponent]
public sealed partial class BandageComponent : Component
{
    [DataField]
    public float InstantReduction = 0.5f;

    [DataField]
    public float BleedReduction = 0.04f;

    [DataField]
    public float Absorbency = 40f;
}
