using Content.Goobstation.Server.Contamination;
using Content.Goobstation.Shared.Cooking;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Nutrition.Components;

namespace Content.Goobstation.Server.Cooking;

public sealed partial class DeepFryerSystem : SharedDeepFryerSystem
{
    [Dependency] private CookingApplianceSystem _appliance = default!;
    [Dependency] private ContaminationSystem _contamination = default!;
    [Dependency] private MealRecipeSystem _recipes = default!;
    [Dependency] private NameModifierSystem _name = default!;
    [Dependency] private CookingAudioSystem _audio = default!;

    [Dependency] private EntityQuery<CookingApplianceComponent> _applianceQuery;
    [Dependency] private EntityQuery<EdibleComponent> _edibleQuery;

    private const string FoodSolution = "food";
    private const string Nutriment = "Nutriment";

    private readonly List<EntityUid> _items = new();

    [SubscribeLocalEvent]
    private void OnTick(Entity<DeepFryerComponent> ent, ref CookingApplianceTickEvent args)
    {
        if (!_applianceQuery.TryComp(ent, out var appliance))
            return;

        _items.Clear();
        _items.AddRange(_appliance.GetItems((ent, appliance)));
        var step = args.Interval * appliance.SpeedMultiplier;

        foreach (var item in _items)
        {
            if (TerminatingOrDeleted(item) || _recipes.TryGetItemRecipe(appliance.Method, item, out _))
                continue;

            var fried = EnsureComp<DeepFriedComponent>(item);
            fried.FryTime += step;

            var stage = 0;
            while (stage < ent.Comp.Stages.Count && fried.FryTime >= ent.Comp.Stages[stage])
            {
                stage++;
            }

            if (stage == fried.Stage)
                continue;

            if (stage >= ent.Comp.Stages.Count)
            {
                _recipes.ReplaceItem(item, appliance.BurntResult);
                _audio.PlayReplacing(ref appliance.CookedStream, appliance.BurntSound, ent);
                continue;
            }

            if (fried.Stage == 0)
                MakeEdible(ent, item);

            fried.Stage = stage;
            Dirty(item, fried);
            _contamination.Disinfect(item, 1f);
            _name.RefreshNameModifiers(item);
            DrainOil(ent, ent.Comp.OilPerStage);
        }
    }

    [SubscribeLocalEvent]
    private void OnCooked(Entity<DeepFryerComponent> ent, ref ApplianceItemCookedEvent args)
    {
        AbsorbOil(ent, args.Result);
        DrainOil(ent, ent.Comp.OilPerStage);
    }

    private void MakeEdible(Entity<DeepFryerComponent> ent, EntityUid item)
    {
        if (!_edibleQuery.HasComp(item))
        {
            AddComp<EdibleComponent>(item);
            if (Solution.EnsureSolutionEntity(item, FoodSolution, out var food, ent.Comp.FriedNutriment + ent.Comp.OilAbsorbed))
                Solution.TryAddReagent(food.Value, Nutriment, ent.Comp.FriedNutriment);
        }

        AbsorbOil(ent, item);
    }

    private void AbsorbOil(Entity<DeepFryerComponent> ent, EntityUid food)
    {
        if (!Solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var vat, out _)
            || !Solution.EnsureSolutionEntity(food, FoodSolution, out var target))
            return;

        var oil = TakeOil(ent, vat.Value, ent.Comp.OilAbsorbed);
        if (oil.Volume <= 0)
            return;

        target.Value.Comp.Solution.MaxVolume += oil.Volume;
        Solution.TryAddSolution(target.Value, oil);
    }

    private void DrainOil(Entity<DeepFryerComponent> ent, FixedPoint2 amount)
    {
        if (Solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var vat, out _))
            TakeOil(ent, vat.Value, amount);
    }

    private Solution TakeOil(Entity<DeepFryerComponent> ent, Entity<SolutionComponent> vat, FixedPoint2 amount)
    {
        var taken = new Solution();
        foreach (var oil in ent.Comp.Oils)
        {
            if (amount <= 0)
                break;

            var removed = Solution.RemoveReagent(vat, oil, amount);
            if (removed <= 0)
                continue;

            taken.AddReagent(oil, removed);
            amount -= removed;
        }

        return taken;
    }
}
