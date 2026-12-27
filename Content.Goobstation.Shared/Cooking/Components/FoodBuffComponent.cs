using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FoodBuffComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Strength = 1;
}
