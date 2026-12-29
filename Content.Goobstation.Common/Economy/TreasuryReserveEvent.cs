namespace Content.Goobstation.Common.Economy;

[ByRefEvent]
public record struct TreasuryReserveEvent(string Account, int Reserve = 0);
