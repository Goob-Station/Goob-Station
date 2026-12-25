using Content.Goobstation.Client.Guidebook.Controls;
using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Kitchen;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Client.Guidebook;

public sealed partial class MealGuideSystem : EntitySystem
{
    private List<MealGuideRecipe>? _all;
    private readonly Dictionary<EntProtoId, List<MealGuideRecipe>> _byResult = new();
    private readonly Dictionary<EntProtoId, List<MealGuideRecipe>> _byIngredient = new();

    [SubscribeLocalEvent]
    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<MealRecipePrototype>()
            || args.WasModified<MicrowaveMealRecipePrototype>()
            || args.WasModified<CookingIngredientGroupPrototype>())
            _all = null;
    }

    public IReadOnlyList<MealGuideRecipe> All()
    {
        if (_all != null)
            return _all;

        _all = new List<MealGuideRecipe>(MealGuideRecipe.All(ProtoMan));
        _byResult.Clear();
        _byIngredient.Clear();

        foreach (var recipe in _all)
        {
            if (recipe.Result is { } result)
                GetOrNew(_byResult, result).Add(recipe);

            foreach (var solid in recipe.Ingredients.Solids.Keys)
                GetOrNew(_byIngredient, solid).Add(recipe);

            foreach (var group in recipe.Groups.Keys)
            {
                if (!ProtoMan.Resolve(group, out var groupProto))
                    continue;

                foreach (var entity in groupProto.Entities)
                    GetOrNew(_byIngredient, entity).Add(recipe);
            }
        }

        return _all;
    }

    public IReadOnlyList<MealGuideRecipe> Making(EntProtoId result)
    {
        All();
        return _byResult.TryGetValue(result, out var list) ? list : Array.Empty<MealGuideRecipe>();
    }

    public IReadOnlyList<MealGuideRecipe> Using(EntProtoId ingredient)
    {
        All();
        return _byIngredient.TryGetValue(ingredient, out var list) ? list : Array.Empty<MealGuideRecipe>();
    }

    private static List<MealGuideRecipe> GetOrNew(Dictionary<EntProtoId, List<MealGuideRecipe>> dict, EntProtoId key)
    {
        if (!dict.TryGetValue(key, out var list))
        {
            list = new List<MealGuideRecipe>();
            dict[key] = list;
        }

        return list;
    }
}
