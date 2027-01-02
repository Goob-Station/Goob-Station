using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Lavaland.Audio;

[RegisterComponent, AutoGenerateComponentState]
public sealed partial class BossMusicComponent : Component
{
    [AutoNetworkedField]
    [DataField] public ProtoId<BossMusicPrototype> SoundId;
}
