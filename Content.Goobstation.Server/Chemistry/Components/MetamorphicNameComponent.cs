using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Server.Chemistry.Components;

[RegisterComponent]
public sealed partial class MetamorphicNameComponent : Component
{
    [DataField]
    public string Solution = "food";

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public ProtoId<ReagentPrototype>? CurrentReagent;

    [DataField]
    public string? InitialDescription;
}
