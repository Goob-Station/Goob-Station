using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Security.Tickets;

[Prototype]
public sealed partial class TicketableCrimePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public string Code = string.Empty;

    [DataField]
    public int Tier = 1;

    [DataField]
    public int Fine = 75;
}
