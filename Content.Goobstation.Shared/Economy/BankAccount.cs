using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[DataDefinition]
public sealed partial class BankAccount
{
    [DataField]
    public int Number;

    [DataField]
    public string OwnerName = string.Empty;

    [DataField]
    public string JobTitle = string.Empty;

    [DataField]
    public ProtoId<JobPrototype>? Job;

    [DataField]
    public ProtoId<DepartmentPrototype>? Department;

    [DataField]
    public int Balance;

    [DataField]
    public float PayMultiplier = 1f;

    [DataField]
    public float JobWeight = 1f;

    [DataField]
    public int LastPaycheck;

    [DataField]
    public EntityUid? Card;

    [DataField]
    public EntityUid? Mind;

    [DataField]
    public List<BankTransaction> History = new();
}

[DataDefinition, Serializable, NetSerializable]
public partial record struct BankTransaction
{
    [DataField]
    public TimeSpan Time;

    [DataField]
    public int Amount;

    [DataField]
    public string Description;

    public BankTransaction(TimeSpan time, int amount, string description)
    {
        Time = time;
        Amount = amount;
        Description = description;
    }
}
