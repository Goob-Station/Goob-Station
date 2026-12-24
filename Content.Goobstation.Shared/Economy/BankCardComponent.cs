namespace Content.Goobstation.Shared.Economy;

[RegisterComponent]
public sealed partial class BankCardComponent : Component
{
    [DataField]
    public int? AccountNumber;

    [DataField]
    public EntityUid? Station;
}
