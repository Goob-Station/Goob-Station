using Content.Goobstation.Shared.Cooking.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CookingProgressComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<CookingMethodPrototype> Method;

    [DataField, AutoNetworkedField]
    public ProtoId<MealRecipePrototype>? Recipe;

    [DataField, AutoNetworkedField]
    public TimeSpan Elapsed;

    [DataField, AutoNetworkedField]
    public TimeSpan Required;
}
