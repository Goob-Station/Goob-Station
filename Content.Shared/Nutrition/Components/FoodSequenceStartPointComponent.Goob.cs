using System.Numerics;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared.Nutrition.Components;

public sealed partial class FoodSequenceStartPointComponent
{
    [DataField]
    public List<ProtoId<TagPrototype>> FallbackKeys = new();

    [DataField]
    public bool AcceptAnyFood;

    [DataField]
    public bool UseItemNames;

    [DataField]
    public Vector2 AnythingScale = Vector2.One;
}
