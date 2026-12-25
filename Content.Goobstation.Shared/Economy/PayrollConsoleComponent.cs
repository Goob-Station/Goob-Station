using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Economy;

[RegisterComponent]
public sealed partial class PayrollConsoleComponent : Component
{
    [DataField]
    public string CardSlotId = "payroll_card";

    [DataField]
    public SoundSpecifier ConfirmSound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
}

[Serializable, NetSerializable]
public enum PayrollConsoleUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class PayrollDepartmentEntry
{
    public readonly ProtoId<DepartmentPrototype> Department;
    public readonly int Wage;
    public readonly int Payable;
    public readonly int Cost;

    public PayrollDepartmentEntry(ProtoId<DepartmentPrototype> department, int wage, int payable, int cost)
    {
        Department = department;
        Wage = wage;
        Payable = payable;
        Cost = cost;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollEmployeeEntry
{
    public readonly int AccountNumber;
    public readonly string Name;
    public readonly string JobTitle;
    public readonly ProtoId<DepartmentPrototype>? Department;
    public readonly float PayMultiplier;
    public readonly int ProjectedPay;
    public readonly int LastPaycheck;
    public readonly bool Payable;
    public readonly bool CanLink;
    public readonly bool HasCard;

    public PayrollEmployeeEntry(
        int accountNumber,
        string name,
        string jobTitle,
        ProtoId<DepartmentPrototype>? department,
        float payMultiplier,
        int projectedPay,
        int lastPaycheck,
        bool payable,
        bool canLink,
        bool hasCard)
    {
        AccountNumber = accountNumber;
        Name = name;
        JobTitle = jobTitle;
        Department = department;
        PayMultiplier = payMultiplier;
        ProjectedPay = projectedPay;
        LastPaycheck = lastPaycheck;
        Payable = payable;
        CanLink = canLink;
        HasCard = hasCard;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollConsoleBuiState : BoundUserInterfaceState
{
    public readonly int Treasury;
    public readonly int Reserve;
    public readonly TimeSpan NextPayday;
    public readonly float PayModifier;
    public readonly int MaxWage;
    public readonly float MaxPayMultiplier;
    public readonly int MaxBonus;
    public readonly List<PayrollDepartmentEntry> Departments;
    public readonly List<PayrollEmployeeEntry> Employees;
    public readonly string? CardName;
    public readonly int? CardAccount;

    public PayrollConsoleBuiState(
        int treasury,
        int reserve,
        TimeSpan nextPayday,
        float payModifier,
        int maxWage,
        float maxPayMultiplier,
        int maxBonus,
        List<PayrollDepartmentEntry> departments,
        List<PayrollEmployeeEntry> employees,
        string? cardName,
        int? cardAccount)
    {
        Treasury = treasury;
        Reserve = reserve;
        NextPayday = nextPayday;
        PayModifier = payModifier;
        MaxWage = maxWage;
        MaxPayMultiplier = maxPayMultiplier;
        MaxBonus = maxBonus;
        Departments = departments;
        Employees = employees;
        CardName = cardName;
        CardAccount = cardAccount;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollSetWageMessage : BoundUserInterfaceMessage
{
    public readonly ProtoId<DepartmentPrototype> Department;
    public readonly int Wage;

    public PayrollSetWageMessage(ProtoId<DepartmentPrototype> department, int wage)
    {
        Department = department;
        Wage = wage;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollSetMultiplierMessage : BoundUserInterfaceMessage
{
    public readonly int AccountNumber;
    public readonly float Multiplier;

    public PayrollSetMultiplierMessage(int accountNumber, float multiplier)
    {
        AccountNumber = accountNumber;
        Multiplier = multiplier;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollBonusMessage : BoundUserInterfaceMessage
{
    public readonly int AccountNumber;
    public readonly int Amount;
    public readonly string Reason;

    public PayrollBonusMessage(int accountNumber, int amount, string reason)
    {
        AccountNumber = accountNumber;
        Amount = amount;
        Reason = reason;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollUnlinkCardMessage : BoundUserInterfaceMessage
{
    public readonly int AccountNumber;

    public PayrollUnlinkCardMessage(int accountNumber)
    {
        AccountNumber = accountNumber;
    }
}

[Serializable, NetSerializable]
public sealed class PayrollLinkCardMessage : BoundUserInterfaceMessage
{
    public readonly int AccountNumber;

    public PayrollLinkCardMessage(int accountNumber)
    {
        AccountNumber = accountNumber;
    }
}
