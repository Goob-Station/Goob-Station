namespace Content.Server._Goobstation.Cargo;

[RegisterComponent, Access(typeof(MarketSaturationSystem))]
public sealed partial class MarketSaturationComponent : Component
{
    [DataField]
    public Dictionary<string, float> Sold = new();

    [DataField]
    public TimeSpan LastRecovery;

    [DataField]
    public float PriceFalloff = 0.93f;

    [DataField]
    public float MinMultiplier = 0.15f;

    [DataField]
    public TimeSpan RecoveryHalfLife = TimeSpan.FromMinutes(10);
}
