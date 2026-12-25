using Content.Goobstation.Shared.Lavaland.MobPhases;
using System.Linq;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Conditions;

/// <summary>
/// Condition that returns true if the boss is currently at specific phase.
/// Returns false if doesn't have <see cref="MobPhasesComponent"/> or phase doesn't equal to any of RequiredPhases.
/// </summary>
public sealed partial class PhaseMegafaunaCondition : MegafaunaCondition
{
    [DataField("phases", required: true)]
    public int[] RequiredPhases;

    public override bool EvaluateImplementation(MegafaunaCalculationBaseArgs args)
    {
        var entMan = args.EntityManager;
        if (!entMan.TryGetComponent(args.Entity, out MobPhasesComponent? phasesComp))
            return false;

        return RequiredPhases.Contains(phasesComp.CurrentPhase);
    }
}
