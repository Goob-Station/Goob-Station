using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Kitchen;
using Content.Shared.Tag;
using Content.Shared.Tools;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Guidebook.Controls;

public sealed class MealGuideRecipe
{
    public static readonly ProtoId<CookingMethodPrototype> MicrowaveMethod = "Microwave";

    public required IPrototype Source;
    public required ProtoId<CookingMethodPrototype> Method;
    public required CookingIngredients Ingredients;
    public Dictionary<ProtoId<TagPrototype>, int> Tags = new();
    public Dictionary<ProtoId<CookingIngredientGroupPrototype>, int> Groups = new();
    public List<ProtoId<ToolQualityPrototype>> Tools = new();
    public EntProtoId? Result;
    public int Count = 1;
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> ResultReagents = new();
    public TimeSpan Time;
    public float? MinTemperature;
    public int Complexity;
    public EntProtoId? Buff;
    public required string Group;

    public static MealGuideRecipe From(MealRecipePrototype recipe)
    {
        return new MealGuideRecipe
        {
            Source = recipe,
            Method = recipe.Method,
            Ingredients = recipe.Ingredients,
            Tags = recipe.Tags,
            Groups = recipe.Groups,
            Tools = recipe.Tools,
            Result = recipe.Result,
            Count = recipe.Count,
            ResultReagents = recipe.ResultReagents,
            Time = recipe.Time,
            MinTemperature = recipe.MinTemperature,
            Complexity = recipe.Complexity,
            Buff = recipe.Buff,
            Group = recipe.Group,
        };
    }

    public static MealGuideRecipe From(MicrowaveMealRecipePrototype recipe)
    {
        return new MealGuideRecipe
        {
            Source = recipe,
            Method = MicrowaveMethod,
            Ingredients = recipe.Ingredients,
            Result = recipe.Result,
            Time = TimeSpan.FromSeconds(recipe.Time),
            Complexity = recipe.Complexity,
            Buff = recipe.Buff,
            Group = recipe.Group,
        };
    }

    public static IEnumerable<MealGuideRecipe> All(IPrototypeManager proto)
    {
        foreach (var recipe in proto.EnumeratePrototypes<MealRecipePrototype>())
        {
            yield return From(recipe);
        }

        foreach (var recipe in proto.EnumeratePrototypes<MicrowaveMealRecipePrototype>())
        {
            yield return From(recipe);
        }
    }
}
