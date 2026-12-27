using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CoffeeCartridgeComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Charges = 4;

    [DataField(required: true)]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Reagents = new();
}
