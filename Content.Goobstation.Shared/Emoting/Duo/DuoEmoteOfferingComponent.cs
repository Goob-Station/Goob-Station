using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Emoting.Duo;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DuoEmoteOfferingComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Target;

    [DataField, AutoNetworkedField]
    public ProtoId<DuoEmotePrototype> Emote;

    [DataField, AutoNetworkedField]
    public EntityUid? Item;

    [DataField]
    public string? Choice;

    [DataField]
    public TimeSpan ExpiresAt;

    [DataField]
    public ProtoId<AlertPrototype> OfferingAlert = "DuoEmoteOffering";
}

public sealed partial class AcceptDuoEmoteAlertEvent : BaseAlertEvent;

public sealed partial class RetractDuoEmoteAlertEvent : BaseAlertEvent;
