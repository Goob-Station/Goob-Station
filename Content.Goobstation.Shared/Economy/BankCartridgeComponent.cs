using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent]
public sealed partial class BankCartridgeComponent : Component;

[Serializable, NetSerializable]
public sealed class BankCartridgeUiState : BoundUserInterfaceState
{
    public readonly bool HasAccount;
    public readonly string OwnerName;
    public readonly int AccountNumber;
    public readonly int Balance;
    public readonly int LastPaycheck;
    public readonly TimeSpan? NextPayday;
    public readonly List<BankTransaction> History;

    public BankCartridgeUiState(
        bool hasAccount,
        string ownerName,
        int accountNumber,
        int balance,
        int lastPaycheck,
        TimeSpan? nextPayday,
        List<BankTransaction> history)
    {
        HasAccount = hasAccount;
        OwnerName = ownerName;
        AccountNumber = accountNumber;
        Balance = balance;
        LastPaycheck = lastPaycheck;
        NextPayday = nextPayday;
        History = history;
    }
}
