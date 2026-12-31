using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class DeepFryerComponent : Component
{
    [DataField]
    public string Solution = "vat_oil";

    [DataField]
    public List<ProtoId<ReagentPrototype>> Oils = new() { "Cornoil", "OilOlive", "Oil" };

    [DataField]
    public FixedPoint2 MinimumOil = 25;

    [DataField]
    public FixedPoint2 OilPerStage = 1;

    [DataField]
    public FixedPoint2 OilAbsorbed = 2;

    [DataField]
    public List<TimeSpan> Stages = new()
    {
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(35),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(90),
    };

    [DataField]
    public FixedPoint2 FriedNutriment = 5;
}
