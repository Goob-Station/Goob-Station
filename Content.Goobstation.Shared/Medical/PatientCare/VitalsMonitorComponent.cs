using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Medical.PatientCare;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VitalsMonitorComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Patient;

    [DataField, AutoNetworkedField]
    public bool Muted;

    [DataField]
    public SoundSpecifier? BeatSound;

    [DataField]
    public SoundSpecifier? AlarmSound;

    [ViewVariables]
    public TimeSpan NextBeep;
}
