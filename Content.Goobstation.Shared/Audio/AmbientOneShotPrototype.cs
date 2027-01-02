using Content.Shared.Random.Rules;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Audio;

[Prototype]
public sealed partial class AmbientOneShotPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    [DataField(required: true)]
    public ProtoId<RulesPrototype> Rules;

    [DataField]
    public TimeSpan MinInterval = TimeSpan.FromSeconds(30);

    [DataField]
    public TimeSpan MaxInterval = TimeSpan.FromSeconds(90);

    [DataField]
    public float MinDistance = 3f;

    [DataField]
    public float MaxDistance = 7f;
}
