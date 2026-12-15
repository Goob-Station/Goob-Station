using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.RemoteControl;

/// <summary>
/// Item that binds to RemoteControllable and lets its user control it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class RemoteControlDeviceComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? BoundTo;

    [DataField]
    public bool BreakOnDrop = true;

    [DataField]
    public bool BreakOnDamage = true;

    /// <summary>
    /// Damage the user has to take in a single hit to lose control.
    /// </summary>
    [DataField]
    public FixedPoint2 BreakThreshold = 5;

    [DataField]
    public bool NotifyOnDamage = true;

    /// <summary>
    /// Damage the user has to take in a single hit to be warned about it.
    /// </summary>
    [DataField]
    public FixedPoint2 NotifyThreshold = 1;

    [DataField]
    public bool NotifyOnInteract = true;

    [DataField]
    public LocId BoundPopup = "remote-control-bound";

    [DataField]
    public LocId UnboundPopup = "remote-control-unbound";

    [DataField]
    public LocId FailPopup = "remote-control-fail";

    [DataField]
    public LocId WipedPopup = "remote-control-wiped";

    [DataField]
    public LocId DamagedPopup = "remote-control-damaged";

    [DataField]
    public LocId InteractedPopup = "remote-control-interacted";

    [DataField]
    public LocId WipeVerb = "remote-control-wipe-verb";
}
