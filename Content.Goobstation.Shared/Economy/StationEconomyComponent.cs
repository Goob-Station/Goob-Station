using Content.Shared.Cargo.Prototypes;
using Content.Shared.Roles;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class StationEconomyComponent : Component
{
    [DataField]
    public ProtoId<PayrollProfilePrototype> Profile = "Default";

    [DataField, AutoNetworkedField]
    public ProtoId<CargoAccountPrototype> TreasuryAccount = "Cargo";

    [DataField]
    public Dictionary<int, BankAccount> Accounts = new();

    [DataField]
    public Dictionary<ProtoId<DepartmentPrototype>, int> DepartmentWages = new();

    [DataField]
    public Dictionary<int, PrepaidOrder> PrepaidOrders = new();

    [DataField]
    public Dictionary<int, PendingTransfer> PendingTransfers = new();

    [DataField]
    public TimeSpan PayInterval = TimeSpan.FromMinutes(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPayday;

    [DataField]
    public float PayModifier = 1f;

    [DataField]
    public int HistoryLimit = 20;

    [DataField, AutoNetworkedField]
    public int Reserve;

    [DataField]
    public TimeSpan RefreshInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRefresh;

    [ViewVariables]
    public int ProjectionHash;
}

[DataDefinition]
public sealed partial class PrepaidOrder
{
    [DataField]
    public int Account;

    [DataField]
    public int Amount;

    [DataField]
    public string Product = string.Empty;
}

[DataDefinition]
public sealed partial class PendingTransfer
{
    [DataField]
    public int FromAccount;

    [DataField]
    public uint FromNumber;

    [DataField]
    public uint ToNumber;

    [DataField]
    public int Amount;
}
