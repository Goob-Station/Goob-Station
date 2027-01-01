using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.PatientCare;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PatientLineComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid? Patient;

    [ViewVariables, AutoNetworkedField]
    public PatientLineAttachment Attachment = PatientLineAttachment.Chest;

    [ViewVariables]
    public EntityUid? Hitch;

    [DataField]
    public bool CanHitch = true;

    [DataField]
    public bool RequiresLyingDown;

    [DataField]
    public bool RequiresBreathMask;

    [DataField]
    public float Range = 2f;

    [DataField]
    public Color LineColor = Color.LightGray;

    [DataField]
    public Vector2 LineOffset;

    [DataField]
    public LocId ConnectPopup = "patient-line-connected";
}

[ByRefEvent]
public readonly record struct PatientConnectedEvent(EntityUid Patient);

[ByRefEvent]
public readonly record struct PatientDisconnectedEvent(EntityUid Patient);

[Serializable, NetSerializable]
public enum PatientLineAttachment : byte
{
    Chest,
    LeftArm,
    RightArm,
    Face,
}

[Serializable, NetSerializable]
public enum PatientLineVisuals : byte
{
    Connected,
    Screen,
    Fluid,
}

[Serializable, NetSerializable]
public enum PatientScreen : byte
{
    Off,
    Idle,
    Alive,
    Critical,
    Dead,
}
