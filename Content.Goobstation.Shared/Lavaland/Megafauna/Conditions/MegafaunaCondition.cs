using JetBrains.Annotations;

namespace Content.Goobstation.Shared.Lavaland.Megafauna.Conditions;

/// <summary>
/// Represents a condition that is checked before making some specific MegafaunaAction.
/// </summary>
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class MegafaunaCondition
{
    /// <summary>
    /// If true, inverts the result of the condition.
    /// </summary>
    [DataField]
    public bool Invert;

    public bool Evaluate(MegafaunaCalculationBaseArgs args)
    {
        var res = EvaluateImplementation(args);

        // XOR eval to invert the result.
        return res ^ Invert;
    }

    public abstract bool EvaluateImplementation(MegafaunaCalculationBaseArgs args);
}
