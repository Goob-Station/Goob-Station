using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Goobstation.Common.Kitchen;
using Content.Goobstation.Shared.Cooking.Components;
using Content.Goobstation.Shared.Cooking.Prototypes;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking;

public sealed partial class MealRecipeSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private OpenableSystem _openable = default!;

    [Dependency] private EntityQuery<StackComponent> _stackQuery;
    [Dependency] private EntityQuery<SolutionTransferComponent> _transferQuery;

    private readonly Dictionary<ProtoId<CookingMethodPrototype>, List<MealRecipePrototype>> _byMethod = new();
    private readonly Dictionary<(ProtoId<CookingMethodPrototype>, EntProtoId), MealRecipePrototype> _singleBySolid = new();
    private readonly Dictionary<ProtoId<CookingMethodPrototype>, List<MealRecipePrototype>> _singleByTag = new();
    private readonly Dictionary<(ProtoId<CookingMethodPrototype>, EntProtoId), MealRecipePrototype> _singleByGroup = new();
    private readonly Dictionary<ProtoId<CookingIngredientGroupPrototype>, HashSet<string>> _groupEntities = new();
    private readonly Dictionary<EntProtoId, List<MealRecipePrototype>> _byResult = new();
    private readonly Dictionary<EntProtoId, List<MealRecipePrototype>> _byIngredient = new();

    private readonly HashSet<EntityUid> _claimed = new();
    private readonly Dictionary<EntProtoId, int> _available = new();

    public override void Initialize()
    {
        base.Initialize();

        Reload();
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<MealRecipePrototype>() || args.WasModified<CookingIngredientGroupPrototype>())
            Reload();
    }

    private void Reload()
    {
        _byMethod.Clear();
        _singleBySolid.Clear();
        _singleByTag.Clear();
        _singleByGroup.Clear();
        _groupEntities.Clear();
        _byResult.Clear();
        _byIngredient.Clear();

        foreach (var group in ProtoMan.EnumeratePrototypes<CookingIngredientGroupPrototype>())
        {
            _groupEntities[group.ID] = group.Entities.Select(e => e.Id).ToHashSet();
        }

        foreach (var recipe in ProtoMan.EnumeratePrototypes<MealRecipePrototype>()
                     .OrderByDescending(r => r.Priority)
                     .ThenByDescending(r => r.IngredientCount()))
        {
            GetOrNew(_byMethod, recipe.Method).Add(recipe);

            if (recipe.Result is { } result)
                GetOrNew(_byResult, result).Add(recipe);

            foreach (var solid in recipe.Ingredients.Solids.Keys)
                GetOrNew(_byIngredient, solid).Add(recipe);

            foreach (var group in recipe.Groups.Keys)
            {
                foreach (var entity in GetGroupEntities(group))
                    GetOrNew(_byIngredient, entity).Add(recipe);
            }

            if (!IsSingleItem(recipe))
                continue;

            if (recipe.Ingredients.Solids.Count == 1)
                _singleBySolid.TryAdd((recipe.Method, recipe.Ingredients.Solids.Keys.First()), recipe);
            else if (recipe.Groups.Count == 1)
            {
                foreach (var entity in GetGroupEntities(recipe.Groups.Keys.First()))
                    _singleByGroup.TryAdd((recipe.Method, entity), recipe);
            }
            else
                GetOrNew(_singleByTag, recipe.Method).Add(recipe);
        }
    }

    private static List<MealRecipePrototype> GetOrNew<T>(Dictionary<T, List<MealRecipePrototype>> dict, T key) where T : notnull
    {
        if (!dict.TryGetValue(key, out var list))
        {
            list = new List<MealRecipePrototype>();
            dict[key] = list;
        }

        return list;
    }

    private static bool IsSingleItem(MealRecipePrototype recipe)
    {
        var ingredients = recipe.Ingredients;
        if (ingredients.Reagents.Count > 0 || ingredients.Stacks.Count > 0)
            return false;

        var singles = ingredients.Solids.Count + recipe.Tags.Count + recipe.Groups.Count;
        if (singles != 1)
            return false;

        return ingredients.Solids.Count == 1 && ingredients.Solids.Values.First() == 1
            || recipe.Tags.Count == 1 && recipe.Tags.Values.First() == 1
            || recipe.Groups.Count == 1 && recipe.Groups.Values.First() == 1;
    }

    public IEnumerable<EntProtoId> GetGroupEntities(ProtoId<CookingIngredientGroupPrototype> group)
    {
        return ProtoMan.Resolve(group, out var proto) ? proto.Entities : Enumerable.Empty<EntProtoId>();
    }

    private bool InGroup(ProtoId<CookingIngredientGroupPrototype> group, string proto)
    {
        return _groupEntities.TryGetValue(group, out var set) && set.Contains(proto);
    }

    public IReadOnlyList<MealRecipePrototype> GetRecipes(ProtoId<CookingMethodPrototype> method)
    {
        return _byMethod.TryGetValue(method, out var list) ? list : Array.Empty<MealRecipePrototype>();
    }

    public IReadOnlyList<MealRecipePrototype> GetRecipesMaking(EntProtoId result)
    {
        return _byResult.TryGetValue(result, out var list) ? list : Array.Empty<MealRecipePrototype>();
    }

    public IReadOnlyList<MealRecipePrototype> GetRecipesUsing(EntProtoId ingredient)
    {
        return _byIngredient.TryGetValue(ingredient, out var list) ? list : Array.Empty<MealRecipePrototype>();
    }

    public bool TryGetItemRecipe(ProtoId<CookingMethodPrototype> method, EntityUid item, [NotNullWhen(true)] out MealRecipePrototype? recipe)
    {
        recipe = null;
        if (MetaData(item).EntityPrototype?.ID is not { } proto)
            return false;

        if (_singleBySolid.TryGetValue((method, proto), out recipe))
            return true;

        if (_singleByGroup.TryGetValue((method, proto), out recipe))
            return true;

        if (!_singleByTag.TryGetValue(method, out var tagged))
            return false;

        foreach (var candidate in tagged)
        {
            if (_tag.HasTag(item, candidate.Tags.Keys.First()))
            {
                recipe = candidate;
                return true;
            }
        }

        return false;
    }

    public bool TryFindRecipe(ProtoId<CookingMethodPrototype> method,
        IReadOnlyList<EntityUid> items,
        IReadOnlyList<EntityUid> tools,
        MealRecipePlan plan,
        [NotNullWhen(true)] out MealRecipePrototype? recipe,
        bool includeSecret = true,
        Entity<SolutionComponent>? reagentSource = null,
        float? temperature = null)
    {
        recipe = null;
        CountAvailable(items);

        foreach (var candidate in GetRecipes(method))
        {
            if (candidate.Secret && !includeSecret)
                continue;

            if (candidate.MinTemperature is { } min && (temperature == null || temperature < min))
                continue;

            if (!QuickCheck(candidate))
                continue;

            if (!TryMatch(candidate, items, tools, plan, reagentSource))
                continue;

            recipe = candidate;
            return true;
        }

        return false;
    }

    public void FindAllRecipes(ProtoId<CookingMethodPrototype> method,
        IReadOnlyList<EntityUid> items,
        IReadOnlyList<EntityUid> tools,
        List<MealRecipePrototype> found,
        bool includeSecret = false)
    {
        found.Clear();
        CountAvailable(items);
        var plan = new MealRecipePlan();

        foreach (var candidate in GetRecipes(method))
        {
            if (candidate.Secret && !includeSecret || !QuickCheck(candidate))
                continue;

            if (TryMatch(candidate, items, tools, plan))
                found.Add(candidate);
        }
    }

    private void CountAvailable(IReadOnlyList<EntityUid> items)
    {
        _available.Clear();
        foreach (var item in items)
        {
            if (MetaData(item).EntityPrototype?.ID is not { } proto)
                continue;

            _available[proto] = _available.GetValueOrDefault(proto) + 1;
        }
    }

    private bool QuickCheck(MealRecipePrototype recipe)
    {
        foreach (var (solid, amount) in recipe.Ingredients.Solids)
        {
            if (_available.GetValueOrDefault(solid) < amount)
                return false;
        }

        return true;
    }

    public bool TryMatch(MealRecipePrototype recipe,
        IReadOnlyList<EntityUid> items,
        IReadOnlyList<EntityUid> tools,
        MealRecipePlan plan,
        Entity<SolutionComponent>? reagentSource = null)
    {
        plan.Clear();
        _claimed.Clear();

        foreach (var quality in recipe.Tools)
        {
            if (!HasTool(quality, items, tools))
                return false;
        }

        foreach (var (solid, amount) in recipe.Ingredients.Solids)
        {
            var needed = amount;
            foreach (var item in items)
            {
                if (needed == 0)
                    break;

                if (_claimed.Contains(item) || MetaData(item).EntityPrototype?.ID != solid.Id)
                    continue;

                _claimed.Add(item);
                plan.Solids.Add(item);
                needed--;
            }

            if (needed > 0)
                return false;
        }

        foreach (var (group, amount) in recipe.Groups)
        {
            var needed = amount;
            foreach (var item in items)
            {
                if (needed == 0)
                    break;

                if (_claimed.Contains(item) || MetaData(item).EntityPrototype?.ID is not { } proto || !InGroup(group, proto))
                    continue;

                _claimed.Add(item);
                plan.Solids.Add(item);
                needed--;
            }

            if (needed > 0)
                return false;
        }

        foreach (var (tag, amount) in recipe.Tags)
        {
            var needed = amount;
            foreach (var item in items)
            {
                if (needed == 0)
                    break;

                if (_claimed.Contains(item) || _stackQuery.HasComp(item) || !_tag.HasTag(item, tag))
                    continue;

                _claimed.Add(item);
                plan.Solids.Add(item);
                needed--;
            }

            if (needed > 0)
                return false;
        }

        foreach (var (stackId, amount) in recipe.Ingredients.Stacks)
        {
            var needed = amount;
            foreach (var item in items)
            {
                if (needed == 0)
                    break;

                if (_claimed.Contains(item) || !_stackQuery.TryComp(item, out var stack) || stack.StackTypeId != stackId)
                    continue;

                var used = Math.Min(needed, stack.Count);
                plan.Stacks.Add((item, used));
                needed -= used;
                if (used == stack.Count)
                    _claimed.Add(item);
            }

            if (needed > 0)
                return false;
        }

        foreach (var (reagent, amount) in recipe.Ingredients.Reagents)
        {
            if (!TryPlanReagent(reagent, amount, items, plan, reagentSource))
                return false;
        }

        return true;
    }

    private bool HasTool(ProtoId<ToolQualityPrototype> quality, IReadOnlyList<EntityUid> items, IReadOnlyList<EntityUid> tools)
    {
        foreach (var tool in tools)
        {
            if (_tool.HasQuality(tool, quality))
                return true;
        }

        foreach (var item in items)
        {
            if (_tool.HasQuality(item, quality))
                return true;
        }

        return false;
    }

    private bool TryPlanReagent(ProtoId<ReagentPrototype> reagent,
        FixedPoint2 amount,
        IReadOnlyList<EntityUid> items,
        MealRecipePlan plan,
        Entity<SolutionComponent>? reagentSource)
    {
        var needed = amount;
        if (reagentSource is { } source)
        {
            var available = source.Comp.Solution.GetTotalPrototypeQuantity(reagent);
            if (available > 0)
            {
                var used = FixedPoint2.Min(needed, available);
                plan.Reagents.Add((source, reagent, used));
                needed -= used;
            }
        }

        foreach (var item in items)
        {
            if (needed <= 0)
                break;

            if (_claimed.Contains(item) || !TryGetReagentSource(item, out var soln, out var solution))
                continue;

            var available = solution.GetTotalPrototypeQuantity(reagent);
            foreach (var planned in plan.Reagents)
            {
                if (planned.Solution.Owner == soln.Value.Owner && planned.Reagent == reagent)
                    available -= planned.Amount;
            }

            if (available <= 0)
                continue;

            var used = FixedPoint2.Min(needed, available);
            plan.Reagents.Add((soln.Value, reagent, used));
            needed -= used;
        }

        return needed <= 0;
    }

    private bool TryGetReagentSource(EntityUid item,
        [NotNullWhen(true)] out Entity<SolutionComponent>? soln,
        [NotNullWhen(true)] out Solution? solution)
    {
        soln = null;
        solution = null;
        if (_openable.IsClosed(item))
            return false;

        if (_solution.TryGetDrainableSolution(item, out soln, out solution))
            return true;

        return _transferQuery.HasComp(item) && _solution.TryGetRefillableSolution(item, out soln, out solution);
    }

    public void Consume(MealRecipePlan plan)
    {
        foreach (var (soln, reagent, amount) in plan.Reagents)
        {
            _solution.RemoveReagent(soln, reagent, amount);
        }

        foreach (var (stack, count) in plan.Stacks)
        {
            if (!TerminatingOrDeleted(stack))
                _stack.ReduceCount(stack, count);
        }

        foreach (var solid in plan.Solids)
        {
            QueueDel(solid);
        }
    }

    public List<EntityUid> SpawnResults(MealRecipePrototype recipe, EntityCoordinates coords)
    {
        var spawned = new List<EntityUid>();
        if (_net.IsClient || recipe.Result is not { } result)
            return spawned;

        for (var i = 0; i < recipe.Count; i++)
        {
            var ent = SpawnAtPosition(result, coords);
            ApplyQuality(ent, recipe);
            spawned.Add(ent);
        }

        return spawned;
    }

    public void ApplyQuality(EntityUid food, MealRecipePrototype recipe)
    {
        ApplyQuality(food, recipe.Complexity, recipe.Buff);
    }

    public void ApplyQuality(EntityUid food, int complexity, EntProtoId? buff)
    {
        if (complexity <= 0 && buff == null)
            return;

        var quality = EnsureComp<FoodQualityComponent>(food);
        quality.Complexity = Math.Max(quality.Complexity, complexity);
        quality.Buff = buff ?? quality.Buff;
        Dirty(food, quality);
    }

    [SubscribeLocalEvent]
    private void OnMealSpawned(ref MealSpawnedEvent args)
    {
        ApplyQuality(args.Result, args.Complexity, args.Buff);
    }

    public List<EntityUid> ReplaceItem(EntityUid item, EntProtoId proto, int count = 1)
    {
        var results = new List<EntityUid>(count);
        if (_net.IsClient)
            return results;

        var coords = Transform(item).Coordinates;
        _container.TryGetContainingContainer(item, out var container);
        if (container != null)
            _container.Remove(item, container, force: true);

        for (var i = 0; i < count; i++)
        {
            var result = container != null ? SpawnAttachedTo(proto, coords) : SpawnAtPosition(proto, coords);
            if (container != null && !_container.Insert(result, container))
                _transform.AttachToGridOrMap(result);

            results.Add(result);
        }

        QueueDel(item);
        return results;
    }
}
