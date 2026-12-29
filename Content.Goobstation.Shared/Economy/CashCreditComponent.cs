using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class CashCreditComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Credit;

    [DataField]
    public ProtoId<StackPrototype> CashType = "Credit";

    [DataField]
    public bool AcceptsCash = true;

    [DataField]
    public SoundSpecifier InsertSound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");
}

[Serializable, NetSerializable]
public sealed class CashCreditEjectMessage : BoundUserInterfaceMessage;
