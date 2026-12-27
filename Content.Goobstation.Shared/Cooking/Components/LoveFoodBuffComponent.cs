using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class LoveFoodBuffComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Buff;
}
