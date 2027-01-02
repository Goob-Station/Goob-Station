using Robust.Shared.Audio;

namespace Content.Goobstation.Common.Movement;

[RegisterComponent]
public sealed partial class FootstepLayerComponent : Component
{
    [DataField(required: true)]
    public SoundSpecifier Sound = default!;

    [DataField]
    public bool RequireActive;
}
