using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Contamination;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class AutoclaveComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(30);

    [DataField, AutoNetworkedField]
    public bool Running;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan EndTime;

    [DataField]
    public SoundSpecifier RunningSound = new SoundPathSpecifier("/Audio/Machines/microwave_loop.ogg", AudioParams.Default.WithLoop(true).WithVolume(-4f));

    [DataField]
    public SoundSpecifier DoneSound = new SoundPathSpecifier("/Audio/Machines/microwave_done_beep.ogg");

    [DataField]
    public float LivingHeatDamage = 150f;

    [ViewVariables]
    public EntityUid? Stream;
}

[Serializable, NetSerializable]
public enum AutoclaveVisuals : byte
{
    Running,
}

[Serializable, NetSerializable]
public enum AutoclaveVisualLayers : byte
{
    Lights,
    LightsUnshaded,
}
