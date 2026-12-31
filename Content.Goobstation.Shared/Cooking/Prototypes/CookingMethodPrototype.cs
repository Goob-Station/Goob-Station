using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Cooking.Prototypes;

[Prototype]
public sealed partial class CookingMethodPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Verb;

    [DataField]
    public SpriteSpecifier? Icon;
}
