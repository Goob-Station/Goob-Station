using Content.Shared.DoAfter;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Inflatable;

[RegisterComponent]
public sealed partial class InflatableComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Inflated;

    [DataField]
    public float BreathVolume = 1f;

    [DataField]
    public float TankVolume = 3f;

    [DataField]
    public TimeSpan BlowTime = TimeSpan.FromSeconds(3);
}

[Serializable, NetSerializable]
public sealed partial class InflateDoAfterEvent : SimpleDoAfterEvent;
