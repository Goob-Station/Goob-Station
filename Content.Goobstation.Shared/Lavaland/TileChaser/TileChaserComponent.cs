using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.Lavaland.TileChaser;

[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class TileChaserComponent : Component
{
    [AutoNetworkedField]
    public EntityUid? Target;

    [DataField, AutoNetworkedField]
    public float Speed = 4.5f;

    [DataField, AutoNetworkedField]
    public int MaxSteps = 20;

    [AutoNetworkedField]
    public int Steps;

    [DataField]
    public float BaseCooldown = 1f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField, AutoNetworkedField]
    public TimeSpan NextCycle;

    [DataField(required: true)]
    public EntProtoId Spawn;
}
