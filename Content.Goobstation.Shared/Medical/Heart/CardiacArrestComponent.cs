using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Medical.Heart;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class CardiacArrestComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan SustainedUntil;
}
