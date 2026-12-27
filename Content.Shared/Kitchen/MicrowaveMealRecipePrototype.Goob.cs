using Robust.Shared.Prototypes;

namespace Content.Shared.Kitchen;

public sealed partial class MicrowaveMealRecipePrototype
{
    [DataField("complexity")]
    private int? _complexity;

    public int Complexity => _complexity ?? Math.Clamp((Ingredients.Count().Int() + 1) / 2, 1, 4);

    [DataField]
    public EntProtoId? Buff;
}
