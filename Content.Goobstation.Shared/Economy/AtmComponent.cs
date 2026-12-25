using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent]
public sealed partial class AtmComponent : Component
{
    [DataField]
    public ProtoId<StackPrototype> CashType = "Credit";

    [DataField]
    public int MaxWithdraw = 5000;

    [DataField]
    public SoundSpecifier DepositSound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");

    [DataField]
    public SoundSpecifier WithdrawSound = new SoundPathSpecifier("/Audio/Machines/printer.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
}

[Serializable, NetSerializable]
public enum AtmUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class AtmBuiState : BoundUserInterfaceState
{
    public readonly bool HasAccount;
    public readonly string OwnerName;
    public readonly int AccountNumber;
    public readonly int Balance;
    public readonly int MaxWithdraw;

    public AtmBuiState(bool hasAccount, string ownerName, int accountNumber, int balance, int maxWithdraw)
    {
        HasAccount = hasAccount;
        OwnerName = ownerName;
        AccountNumber = accountNumber;
        Balance = balance;
        MaxWithdraw = maxWithdraw;
    }
}

[Serializable, NetSerializable]
public sealed class AtmWithdrawMessage : BoundUserInterfaceMessage
{
    public readonly int Amount;

    public AtmWithdrawMessage(int amount)
    {
        Amount = amount;
    }
}
