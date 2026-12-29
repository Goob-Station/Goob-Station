using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent, NetworkedComponent]
public sealed partial class PersonalOrderConsoleComponent : Component;

[Serializable, NetSerializable]
public sealed class PersonalOrderBalanceMessage : BoundUserInterfaceMessage
{
    public readonly bool HasAccount;
    public readonly string OwnerName;
    public readonly int AccountNumber;
    public readonly int Balance;

    public PersonalOrderBalanceMessage(bool hasAccount, string ownerName, int accountNumber, int balance)
    {
        HasAccount = hasAccount;
        OwnerName = ownerName;
        AccountNumber = accountNumber;
        Balance = balance;
    }
}
