using Content.Shared.Access;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.GuestPass;

[Serializable, NetSerializable]
public enum GuestPassTerminalUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum GuestPassVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum GuestPassState : byte
{
    Valid,
    Expiring,
    Expired,
}

[Serializable, NetSerializable]
public sealed class GuestPassIssueMessage(
    string guestName,
    string reason,
    int durationMinutes,
    HashSet<ProtoId<AccessLevelPrototype>> access) : BoundUserInterfaceMessage
{
    public string GuestName = guestName;
    public string Reason = reason;
    public int DurationMinutes = durationMinutes;
    public HashSet<ProtoId<AccessLevelPrototype>> Access = access;
}

[Serializable, NetSerializable]
public sealed class GuestPassPrintLogMessage : BoundUserInterfaceMessage;
