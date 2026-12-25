using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.GuestPass;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GuestPassComponent : Component
{
    [DataField, AutoNetworkedField]
    public string Reason = string.Empty;

    [DataField, AutoNetworkedField]
    public string IssuedBy = string.Empty;

    [DataField, AutoNetworkedField]
    public bool Expired;

    [DataField]
    public bool Expiring;

    [DataField]
    public TimeSpan WarningTime = TimeSpan.FromMinutes(2);
}
