using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class PaymentTerminalComponent : Component
{
    [DataField, AutoNetworkedField]
    public int? OwnerAccount;

    [DataField, AutoNetworkedField]
    public string? OwnerName;

    [DataField, AutoNetworkedField]
    public int Pending;

    [DataField, AutoNetworkedField]
    public string Memo = string.Empty;

    [DataField]
    public int MaxCharge = 5000;

    [DataField]
    public int MaxMemoLength = 48;

    [DataField]
    public SoundSpecifier PaidSound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
}

[Serializable, NetSerializable]
public enum PaymentTerminalUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class PaymentTerminalLinkMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class PaymentTerminalUnlinkMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class PaymentTerminalCancelMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class PaymentTerminalChargeMessage(int amount, string memo) : BoundUserInterfaceMessage
{
    public readonly int Amount = amount;
    public readonly string Memo = memo;
}
