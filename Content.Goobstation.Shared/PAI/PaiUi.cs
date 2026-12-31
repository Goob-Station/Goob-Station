using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.PAI;

[Serializable, NetSerializable]
public enum PaiUiKey : byte
{
    Settings,
    Chassis,
}

[Serializable, NetSerializable]
public sealed class PaiSettingsState(
    int leashRange,
    int minRange,
    int maxRange,
    bool holoformAllowed,
    string directives,
    int maxDirectivesLength) : BoundUserInterfaceState
{
    public readonly int LeashRange = leashRange;
    public readonly int MinRange = minRange;
    public readonly int MaxRange = maxRange;
    public readonly bool HoloformAllowed = holoformAllowed;
    public readonly string Directives = directives;
    public readonly int MaxDirectivesLength = maxDirectivesLength;
}

[Serializable, NetSerializable]
public sealed class PaiSetLeashRangeMessage(int range) : BoundUserInterfaceMessage
{
    public readonly int Range = range;
}

[Serializable, NetSerializable]
public sealed class PaiSetHoloformAllowedMessage(bool allowed) : BoundUserInterfaceMessage
{
    public readonly bool Allowed = allowed;
}

[Serializable, NetSerializable]
public sealed class PaiSetDirectivesMessage(string directives) : BoundUserInterfaceMessage
{
    public readonly string Directives = directives;
}

[Serializable, NetSerializable]
public sealed class PaiSelectChassisMessage(ProtoId<PaiChassisPrototype> chassis) : BoundUserInterfaceMessage
{
    public readonly ProtoId<PaiChassisPrototype> Chassis = chassis;
}
