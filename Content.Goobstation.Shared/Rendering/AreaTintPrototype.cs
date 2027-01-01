using Content.Shared.Random.Rules;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Rendering;

[Prototype]
public sealed partial class AreaTintPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ProtoId<RulesPrototype> Rules;

    [DataField]
    public int Priority;

    [DataField]
    public Color Tint = Color.White;

    [DataField]
    public Color Shadows = Color.Black;

    [DataField]
    public float Saturation = 1f;

    [DataField]
    public float Contrast = 1f;
}
