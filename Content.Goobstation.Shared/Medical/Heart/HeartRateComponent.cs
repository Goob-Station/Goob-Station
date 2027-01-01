using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Medical.Heart;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class HeartRateComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Rate = 75;

    [DataField, AutoNetworkedField]
    public HeartRhythm Rhythm = HeartRhythm.Steady;

    [ViewVariables]
    public EntityUid? Heart;

    [DataField]
    public float ExactRate = 75f;

    [DataField]
    public bool Unstable;

    [DataField]
    public float ShockLoad;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan GraceEnd;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRelapse;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWarning;

    [ViewVariables]
    public TimeSpan DefibbedAt;
}

[Serializable, NetSerializable]
public enum HeartRhythm : byte
{
    Steady,
    Racing,
    Stopped,
}
