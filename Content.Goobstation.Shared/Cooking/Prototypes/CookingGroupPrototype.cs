using Content.Shared.Guidebook;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Cooking.Prototypes;

[Prototype]
public sealed partial class CookingGroupPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public ProtoId<GuideEntryPrototype> Guide;
}
