using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.RemoteControl;

/// <summary>
/// Added to an entity while it is remotely controlling another one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RemoteControlUserComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Controlled;

    [DataField, AutoNetworkedField]
    public EntityUid? Device;
}
