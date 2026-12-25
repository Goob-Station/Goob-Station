using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Kitchen;
using Content.Shared.Tag;
using Content.Shared.Tools;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Prototypes;

[Prototype]
public sealed partial class MealRecipePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ProtoId<CookingMethodPrototype> Method;

    [IncludeDataField]
    public CookingIngredients Ingredients;

    [DataField]
    public Dictionary<ProtoId<TagPrototype>, int> Tags = new();

    [DataField]
    public Dictionary<ProtoId<CookingIngredientGroupPrototype>, int> Groups = new();

    [DataField]
    public List<ProtoId<ToolQualityPrototype>> Tools = new();

    [DataField]
    public EntProtoId? Result;

    [DataField]
    public int Count = 1;

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> ResultReagents = new();

    [DataField]
    public TimeSpan Time = TimeSpan.FromSeconds(3);

    [DataField]
    public float? MinTemperature;

    [DataField]
    public string Group = "Other";

    [DataField]
    public int Complexity;

    [DataField]
    public EntProtoId? Buff;

    [DataField]
    public bool Secret;

    [DataField]
    public int Priority;

    public int IngredientCount()
    {
        var count = Ingredients.Count().Int();
        foreach (var amount in Tags.Values)
            count += amount;

        foreach (var amount in Groups.Values)
            count += amount;

        return count;
    }
}
