using Content.Goobstation.Shared.PAI;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.MentorHelp;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class MentorHologramComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<PaiChassisPrototype> Chassis = "Repairbot";

    [DataField, AutoNetworkedField]
    public Color Color = Color.FromHex("#6adaff");

    [DataField, AutoNetworkedField]
    public TimeSpan ProjectedAt;

    [DataField]
    public Color HighlightColor = Color.FromHex("#3fa9ff");

    [DataField]
    public TimeSpan HighlightDuration = TimeSpan.FromSeconds(15);

    [DataField]
    public float LeashRange = 6f;

    [DataField]
    public float VoiceRange = 10f;

    [DataField]
    public List<EntProtoId> Actions = new();
}
