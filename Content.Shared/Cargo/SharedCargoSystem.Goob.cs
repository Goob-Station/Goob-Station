using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.Cargo;

public abstract partial class SharedCargoSystem
{
    public static ProtoId<CargoAccountPrototype> GoobResolveAccount(StationBankAccountComponent bank, ProtoId<CargoAccountPrototype> account)
    {
        return bank.Accounts.ContainsKey(account) ? account : bank.PrimaryAccount;
    }
}
