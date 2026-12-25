using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Prototypes;

[Prototype]
public sealed partial class CookingIngredientGroupPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public List<EntProtoId> Entities = new();
}
