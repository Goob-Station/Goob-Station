using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Audio;

[Prototype]
public sealed partial class SoundCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public SoundCategory Category;

    [DataField]
    public List<string> Paths = new();

    [DataField]
    public List<ProtoId<SoundCollectionPrototype>> Collections = new();
}

public enum SoundCategory : byte
{
    Effects,
    Footsteps,
    Handling,
    Combat,
    Voice,
    Announcement,

    Ignore,
}
