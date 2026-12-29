using Content.Goobstation.Shared.Cooking.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.NameModifier.EntitySystems;

namespace Content.Goobstation.Shared.Cooking;

public abstract partial class SharedDeepFryerSystem : EntitySystem
{
    [Dependency] protected SharedSolutionContainerSystem Solution = default!;

    [SubscribeLocalEvent]
    private void OnActiveCheck(Entity<DeepFryerComponent> ent, ref CookingApplianceActiveEvent args)
    {
        if (GetOil(ent) < ent.Comp.MinimumOil)
            args.Cancelled = true;
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<DeepFryerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var oil = GetOil(ent);
        var key = oil < ent.Comp.MinimumOil ? "deep-fryer-examine-low-oil" : "deep-fryer-examine-oil";
        args.PushMarkup(Loc.GetString(key, ("amount", oil), ("minimum", ent.Comp.MinimumOil)));
    }

    [SubscribeLocalEvent]
    private void OnRefreshName(Entity<DeepFriedComponent> ent, ref RefreshNameModifiersEvent args)
    {
        if (ent.Comp.Stage > 0)
            args.AddModifier($"deep-fried-name-{Math.Min(ent.Comp.Stage, 3)}");
    }

    [SubscribeLocalEvent]
    private void OnFriedExamined(Entity<DeepFriedComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Stage > 0)
            args.PushMarkup(Loc.GetString($"deep-fried-examine-{Math.Min(ent.Comp.Stage, 3)}"));
    }

    public FixedPoint2 GetOil(Entity<DeepFryerComponent> ent)
    {
        if (!Solution.TryGetSolution(ent.Owner, ent.Comp.Solution, out _, out var solution))
            return FixedPoint2.Zero;

        var total = FixedPoint2.Zero;
        foreach (var oil in ent.Comp.Oils)
        {
            total += solution.GetTotalPrototypeQuantity(oil);
        }

        return total;
    }
}
