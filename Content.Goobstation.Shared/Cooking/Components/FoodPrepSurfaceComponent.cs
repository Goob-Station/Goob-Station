using Content.Goobstation.Shared.Cooking.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class FoodPrepSurfaceComponent : Component
{
    [DataField]
    public ProtoId<CookingMethodPrototype> Method = "Assemble";

    [DataField]
    public float SpeedMultiplier = 1f;

    [DataField]
    public float PlaceSpread = 0.12f;

    [DataField]
    public float Range = 1.5f;

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Items/Culinary/chop.ogg");
}

[Serializable, NetSerializable]
public enum FoodPrepUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class FoodPrepSelectMessage(ProtoId<MealRecipePrototype> recipe) : BoundUserInterfaceMessage
{
    public readonly ProtoId<MealRecipePrototype> Recipe = recipe;
}
