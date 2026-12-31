using Content.Goobstation.Shared.Cooking;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Goobstation.Server.Cooking;

public sealed partial class CookingPotReactionSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MealRecipeSystem _recipes = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    [Dependency] private EntityQuery<SolutionContainerManagerComponent> _managerQuery;
    [Dependency] private EntityQuery<EdibleComponent> _edibleQuery;

    private readonly MealRecipePlan _plan = new();
    private readonly List<EntityUid> _items = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<CookingPotComponent>();
        while (query.MoveNext(out var uid, out var pot))
        {
            if (now < pot.NextUpdate)
                continue;

            pot.NextUpdate = now + pot.UpdateInterval;
            TryCook((uid, pot));
        }
    }

    private void TryCook(Entity<CookingPotComponent> ent)
    {
        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out var soln, out var solution)
            || !_container.TryGetContainer(ent, ent.Comp.Container, out var container))
            return;

        _items.Clear();
        _items.AddRange(container.ContainedEntities);
        if (_items.Count == 0 && solution.Volume <= 0)
            return;

        if (!_recipes.TryFindRecipe(ent.Comp.Method, _items, _items, _plan, out var recipe,
                reagentSource: soln.Value, temperature: solution.Temperature))
        {
            TryCustomSoup(ent, soln.Value, solution);
            return;
        }

        var extracted = new Solution();
        foreach (var solid in _plan.Solids)
        {
            if (!_managerQuery.TryComp(solid, out var manager))
                continue;

            foreach (var (_, sub) in _solution.EnumerateSolutions((solid, manager)))
            {
                extracted.AddSolution(sub.Comp.Solution, ProtoMan);
            }
        }

        _recipes.Consume(_plan);

        extracted.ScaleSolution(ent.Comp.IngredientReagentMultiplier);
        foreach (var (reagent, amount) in recipe.ResultReagents)
        {
            extracted.AddReagent(reagent, amount);
        }

        if (extracted.Volume > solution.AvailableVolume)
            extracted.ScaleSolution((float) (solution.AvailableVolume / extracted.Volume));

        extracted.Temperature = solution.Temperature;
        _solution.TryAddSolution(soln.Value, extracted);

        foreach (var result in _recipes.SpawnResults(recipe, Transform(ent).Coordinates))
        {
            _container.Insert(result, container);
        }

        _audio.PlayPvs(ent.Comp.CookedSound, ent);
        _popup.PopupEntity(Loc.GetString("cooking-pot-cooked", ("pot", ent)), ent);
    }

    private void TryCustomSoup(Entity<CookingPotComponent> ent, Entity<SolutionComponent> soln, Solution solution)
    {
        if (solution.Temperature < ent.Comp.CustomTemperature
            || solution.GetTotalPrototypeQuantity(ent.Comp.CustomWater) < ent.Comp.CustomWaterRequired)
            return;

        var ingredients = 0;
        foreach (var item in _items)
        {
            if (_edibleQuery.HasComp(item))
                ingredients++;
        }

        if (ingredients < ent.Comp.CustomMinIngredients)
            return;

        var extracted = new Solution();
        foreach (var item in _items)
        {
            if (!_edibleQuery.HasComp(item))
                continue;

            if (_managerQuery.TryComp(item, out var manager))
            {
                foreach (var (_, sub) in _solution.EnumerateSolutions((item, manager)))
                {
                    extracted.AddSolution(sub.Comp.Solution, ProtoMan);
                }
            }

            QueueDel(item);
        }

        _solution.RemoveReagent(soln, ent.Comp.CustomWater, ent.Comp.CustomWaterUsed);
        if (extracted.Volume > solution.AvailableVolume)
            extracted.ScaleSolution((float) (solution.AvailableVolume / extracted.Volume));

        extracted.Temperature = solution.Temperature;
        _solution.TryAddSolution(soln, extracted);

        _audio.PlayPvs(ent.Comp.CookedSound, ent);
        _popup.PopupEntity(Loc.GetString("cooking-pot-custom", ("pot", ent)), ent);
    }
}
