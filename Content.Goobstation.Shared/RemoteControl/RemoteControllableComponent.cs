using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.RemoteControl;

/// <summary>
/// Entity that can be bound to a remote control device and remotely controlled.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RemoteControllableComponent : Component
{
    [DataField]
    public EntProtoId ReturnAction = "ActionRemoteControlReturn";

    [DataField, AutoNetworkedField]
    public EntityUid? ReturnActionEntity;

    /// <summary>
    /// The device this entity is bound to.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Device;

    /// <summary>
    /// The entity currently controlling this one.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Controller;
}
