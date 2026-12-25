using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Server._Funkystation.WallStains.Systems;

public sealed partial class WallStainSystem
{
    private static readonly ProtoId<ReagentPrototype>[] CleaningReagents = { "SpaceCleaner", "Bleach" };
    private static readonly FixedPoint2 MinWashVolume = FixedPoint2.New(3);

    public Solution Rinse(Solution solution)
    {
        var cleaner = solution.GetTotalPrototypeQuantity(CleaningReagents);
        if (cleaner <= FixedPoint2.Zero)
            return solution;

        var rinsed = solution.Clone();
        foreach (var reagent in CleaningReagents)
        {
            rinsed.RemoveReagent(reagent, rinsed.GetTotalPrototypeQuantity(reagent), ignoreReagentData: true);
        }

        rinsed.AddReagent(WaterReagent, cleaner);
        return rinsed;
    }
}
