using Content.Shared.Random.Rules;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Audio;

[Prototype]
public sealed partial class AmbientLoopPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public int Priority;

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    [DataField(required: true)]
    public ProtoId<RulesPrototype> Rules;

    [DataField]
    public TimeSpan FadeTime = TimeSpan.FromSeconds(4);
}
