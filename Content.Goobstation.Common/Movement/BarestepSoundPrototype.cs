using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Common.Movement;

[Prototype]
public sealed partial class BarestepSoundPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public SoundSpecifier Sound = default!;
}
