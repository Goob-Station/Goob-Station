using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Washing;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ShowerComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled;

    [DataField]
    public TimeSpan WashInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public float SkinWashFraction = 0.35f;

    [DataField]
    public float ClothingWashFraction = 0.02f;

    [DataField]
    public float ItemWashFraction = 0.06f;

    [DataField]
    public float Radius = 0.45f;

    [DataField]
    public SoundSpecifier StartSound = new SoundPathSpecifier("/Audio/_Goobstation/Machines/Shower/shower_start.ogg");

    [DataField]
    public SoundSpecifier EndSound = new SoundPathSpecifier("/Audio/_Goobstation/Machines/Shower/shower_end.ogg");

    [ViewVariables]
    public TimeSpan NextWash;
}
