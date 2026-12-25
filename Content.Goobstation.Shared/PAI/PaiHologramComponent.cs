using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.PAI;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PaiHologramComponent : Component
{
    [ViewVariables]
    public EntityUid? Card;

    [DataField, AutoNetworkedField]
    public EntityUid? Source;

    [DataField, AutoNetworkedField]
    public ProtoId<PaiChassisPrototype> Chassis = "Repairbot";

    [DataField, AutoNetworkedField]
    public Color Color = Color.FromHex("#6adaff");

    [DataField, AutoNetworkedField]
    public float LeashRange = 9f;

    [DataField, AutoNetworkedField]
    public TimeSpan ProjectedAt;

    [DataField, AutoNetworkedField]
    public TimeSpan? LastHit;

    [DataField, AutoNetworkedField]
    public bool Resting;

    [DataField]
    public EntProtoId RestAction = "ActionPaiToggleRest";

    [DataField, AutoNetworkedField]
    public EntityUid? RestActionEntity;

    [DataField]
    public TimeSpan WriggleTime = TimeSpan.FromSeconds(2);
}
