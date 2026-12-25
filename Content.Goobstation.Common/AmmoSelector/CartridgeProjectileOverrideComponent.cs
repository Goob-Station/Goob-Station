using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Common.AmmoSelector;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CartridgeProjectileOverrideComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntProtoId? Proto;
}
