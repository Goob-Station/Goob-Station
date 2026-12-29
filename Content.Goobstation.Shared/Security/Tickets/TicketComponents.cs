using Content.Shared.Access;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Security.Tickets;

[RegisterComponent]
public sealed partial class TicketComponent : Component
{
    [DataField]
    public int Number;

    [DataField]
    public EntityUid? Station;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class TicketPrinterComponent : Component
{
    [DataField]
    public float Range = 3f;

    [DataField]
    public EntProtoId TicketPrototype = "SecurityTicket";

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(3);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPrint;

    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/printer.ogg");
}

[RegisterComponent]
public sealed partial class TicketConsoleComponent : Component
{
    [DataField]
    public string TicketSlotId = "ticket_slot";

    [DataField]
    public string IdSlotId = "id_slot";

    [DataField]
    public List<ProtoId<AccessLevelPrototype>> FineEditAccess = new() { "HeadOfSecurity", "Armory" };

    [DataField]
    public int MaxFine = 5000;

    [DataField]
    public SoundSpecifier PaidSound = new SoundPathSpecifier("/Audio/Machines/chime.ogg");

    [DataField]
    public SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");
}

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class StationTicketsComponent : Component
{
    [DataField]
    public Dictionary<ProtoId<TicketableCrimePrototype>, int> Fines = new();

    [DataField]
    public Dictionary<int, SecurityTicket> Tickets = new();

    [DataField]
    public int NextNumber = 1;

    [DataField]
    public TimeSpan PayWindow = TimeSpan.FromMinutes(5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}

[DataDefinition]
public sealed partial class SecurityTicket
{
    [DataField]
    public int Number;

    [DataField]
    public string Name = string.Empty;

    [DataField]
    public ProtoId<TicketableCrimePrototype> Crime;

    [DataField]
    public int Fine;

    [DataField]
    public string Issuer = string.Empty;

    [DataField]
    public TimeSpan Deadline;

    [DataField]
    public TicketStatus Status = TicketStatus.Active;
}

[Serializable, NetSerializable]
public enum TicketStatus : byte
{
    Active,
    Paid,
    Overdue,
    Cancelled,
}

[Serializable, NetSerializable]
public enum TicketPrinterUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum TicketConsoleUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed record TicketTargetEntry(NetEntity Entity, string Name);

[Serializable, NetSerializable]
public sealed record TicketCrimeEntry(ProtoId<TicketableCrimePrototype> Crime, int Fine);

[Serializable, NetSerializable]
public sealed record TicketEntry(int Number, string Name, ProtoId<TicketableCrimePrototype> Crime, int Fine, TimeSpan Deadline, TicketStatus Status);

[Serializable, NetSerializable]
public sealed class TicketPrinterBuiState(List<TicketTargetEntry> targets, List<TicketCrimeEntry> crimes) : BoundUserInterfaceState
{
    public readonly List<TicketTargetEntry> Targets = targets;
    public readonly List<TicketCrimeEntry> Crimes = crimes;
}

[Serializable, NetSerializable]
public sealed class TicketPrinterRefreshMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class TicketPrinterIssueMessage(NetEntity target, ProtoId<TicketableCrimePrototype> crime) : BoundUserInterfaceMessage
{
    public readonly NetEntity Target = target;
    public readonly ProtoId<TicketableCrimePrototype> Crime = crime;
}

[Serializable, NetSerializable]
public sealed class TicketConsoleBuiState(
    TicketEntry? inserted,
    string? cardName,
    int credit,
    List<TicketEntry> active,
    List<TicketCrimeEntry> crimes) : BoundUserInterfaceState
{
    public readonly TicketEntry? Inserted = inserted;
    public readonly string? CardName = cardName;
    public readonly int Credit = credit;
    public readonly List<TicketEntry> Active = active;
    public readonly List<TicketCrimeEntry> Crimes = crimes;
}

[Serializable, NetSerializable]
public sealed class TicketConsolePayMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class TicketConsoleCancelMessage(int number) : BoundUserInterfaceMessage
{
    public readonly int Number = number;
}

[Serializable, NetSerializable]
public sealed class TicketConsoleSetFineMessage(ProtoId<TicketableCrimePrototype> crime, int fine) : BoundUserInterfaceMessage
{
    public readonly ProtoId<TicketableCrimePrototype> Crime = crime;
    public readonly int Fine = fine;
}
