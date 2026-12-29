using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Economy;

[Prototype]
public sealed partial class PayrollProfilePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public Dictionary<ProtoId<DepartmentPrototype>, int> DepartmentWages = new();

    [DataField]
    public Dictionary<ProtoId<JobPrototype>, ProtoId<DepartmentPrototype>> JobDepartments = new();

    [DataField]
    public float DefaultWeight = 1f;

    [DataField]
    public Dictionary<ProtoId<JobPrototype>, float> JobWeights = new();

    [DataField]
    public int StartingBalance = 100;

    [DataField]
    public Dictionary<ProtoId<JobPrototype>, int> JobStartingBalances = new();

    [DataField]
    public int MaxWage = 400;

    [DataField]
    public float MaxPayMultiplier = 2f;

    [DataField]
    public int MaxBonus = 1000;
}
