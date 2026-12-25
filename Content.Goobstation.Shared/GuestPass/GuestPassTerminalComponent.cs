using Content.Shared.Access;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Goobstation.Shared.GuestPass;

[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState(raiseAfterAutoHandleState: true), AutoGenerateComponentPause]
public sealed partial class GuestPassTerminalComponent : Component
{
    [DataField]
    public string IdSlot = "GuestPassTerminal-id";

    [DataField]
    public HashSet<ProtoId<AccessGroupPrototype>> AccessGroups = new();

    [DataField]
    public HashSet<ProtoId<AccessLevelPrototype>> RequiredAccess = new() { "Command" };

    [DataField]
    public ProtoId<AccessLevelPrototype> FullGrantAccess = "HeadOfPersonnel";

    [DataField]
    public int DefaultDurationMinutes = 5;

    [DataField]
    public int MaxDurationMinutes = 15;

    [DataField]
    public int MaxNameLength = 32;

    [DataField]
    public int MaxReasonLength = 100;

    [DataField]
    public TimeSpan PrintCooldown = TimeSpan.FromSeconds(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan NextPrint;

    [DataField, AutoNetworkedField]
    public List<string> Log = new();

    [DataField]
    public int MaxLogEntries = 50;

    [DataField]
    public EntProtoId PassPrototype = "GuestPass";

    [DataField]
    public EntProtoId LogPaperPrototype = "Paper";

    [DataField]
    public SoundSpecifier PrintSound = new SoundPathSpecifier("/Audio/Machines/short_print_and_rip.ogg");
}
