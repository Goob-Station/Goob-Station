using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Stains;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class StainableComponent : Component
{
    [DataField]
    public FixedPoint2 MaxVolume = 10;

    [ViewVariables, AutoNetworkedField]
    public Color Color = Color.Transparent;

    [ViewVariables, AutoNetworkedField]
    public float Intensity;

    [ViewVariables, AutoNetworkedField]
    public float Blood;

    [ViewVariables, AutoNetworkedField]
    public float Residue;

    [ViewVariables]
    public FixedPoint2 ResidueVolume;

    [ViewVariables]
    public HashSet<string> ResidueDna = new();

    [ViewVariables]
    public Solution Reagents = new();

    [ViewVariables]
    public TimeSpan NextFlick;
}

[Serializable, NetSerializable]
public enum StainRegion : byte
{
    Body,
    Hands,
    Feet,
    Head,
}
