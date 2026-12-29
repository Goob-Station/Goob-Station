using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking;

public sealed class MealRecipePlan
{
    public readonly List<EntityUid> Solids = new();
    public readonly List<(EntityUid Stack, int Count)> Stacks = new();
    public readonly List<(Entity<SolutionComponent> Solution, ProtoId<ReagentPrototype> Reagent, FixedPoint2 Amount)> Reagents = new();

    public void Clear()
    {
        Solids.Clear();
        Stacks.Clear();
        Reagents.Clear();
    }
}
