namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent]
public sealed partial class FoodChillStatusEffectComponent : Component
{
    [DataField]
    public float CoolingPerLevel = 2.75f;

    [DataField]
    public float MinTemperatureBase = 360f;

    [DataField]
    public float MinTemperaturePerLevel = 12f;
}
