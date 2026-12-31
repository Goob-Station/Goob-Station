using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FoodSequenceDispenserComponent : Component
{
    [DataField]
    public string Solution = "dispenser";

    [DataField(required: true)]
    public List<FoodDispenserEntry> Elements = new();

    [DataField]
    public List<FoodDispenserEntry> Products = new();

    [DataField, AutoNetworkedField]
    public int Selected = -1;

    [DataField]
    public int ComplexityPerElement = 1;

    [DataField]
    public EntProtoId? Buff;

    [DataField]
    public SoundSpecifier? Sound;

    [ViewVariables]
    public EntityUid? SoundStream;
}

[DataDefinition]
public sealed partial class FoodDispenserEntry
{
    [DataField(required: true)]
    public EntProtoId Entity;

    [DataField]
    public Dictionary<ProtoId<ReagentPrototype>, FixedPoint2> Cost = new();
}
