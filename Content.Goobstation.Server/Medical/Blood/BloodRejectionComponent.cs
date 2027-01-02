using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Server.Medical.Blood;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class BloodRejectionComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextPopup;
}
