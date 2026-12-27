using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class FoodHasteStatusEffectComponent : Component
{
    [DataField]
    public float SpeedPerLevel = 0.03f;

    [DataField]
    public float ActionSpeedPerLevel = 0.06f;
}
