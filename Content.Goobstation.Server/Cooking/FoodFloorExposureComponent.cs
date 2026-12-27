using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Server.Cooking;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class FoodFloorExposureComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan Since;

    [DataField]
    public bool Exposed;
}
