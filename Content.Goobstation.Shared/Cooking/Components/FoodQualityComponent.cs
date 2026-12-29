using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FoodQualityComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Complexity;

    [DataField, AutoNetworkedField]
    public EntProtoId? Buff;

    [DataField, AutoNetworkedField]
    public bool Bitten;
}
