using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Cooking;

[Serializable, NetSerializable]
public sealed partial class FoodPrepDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public ProtoId<MealRecipePrototype> Recipe;
}

[Serializable, NetSerializable]
public sealed partial class CookingToolDoAfterEvent : SimpleDoAfterEvent
{
    [DataField]
    public ProtoId<MealRecipePrototype> Recipe;
}

[ByRefEvent]
public readonly record struct MealPreparedEvent(EntityUid Cook, EntityUid Result, ProtoId<MealRecipePrototype> Recipe);
