using Robust.Shared.GameStates;

namespace Content.Shared._Shitmed.Medical.Surgery.Bandages;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BandagedLimbComponent : Component
{
    [DataField]
    public float BleedReduction;

    [DataField]
    public float MaxAbsorbency;

    [DataField]
    public float Absorbency;

    [DataField, AutoNetworkedField]
    public bool Bloody;
}
