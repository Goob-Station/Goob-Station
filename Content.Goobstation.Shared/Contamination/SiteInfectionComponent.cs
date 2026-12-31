using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Contamination;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiteInfectionComponent : Component
{
    [DataField]
    public float Level;

    [DataField]
    public float Sanitization;

    [DataField, AutoNetworkedField]
    public SiteInfectionStage Stage;

    [DataField]
    public TimeSpan NextMessage;

    [DataField]
    public TimeSpan NextSepsisAttempt;
}

[Serializable, NetSerializable]
public enum SiteInfectionStage : byte
{
    Colonized,
    Local,
    Spreading,
    Septic,
    Necrotic,
}
