using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Medical.Triage;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TriageTagComponent : Component
{
    [DataField, AutoNetworkedField]
    public TriageLevel Level = TriageLevel.Green;

    [DataField(required: true)]
    public EntityWhitelist Whitelist = default!;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TriagedComponent : Component
{
    [DataField, AutoNetworkedField]
    public TriageLevel Level = TriageLevel.Green;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TriageTagStorageComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Copied;
}

[Serializable, NetSerializable]
public enum TriageLevel : byte
{
    Green,
    Yellow,
    Red,
    Black,
}

[Serializable, NetSerializable]
public enum TriageTagVisuals : byte
{
    Level,
}
