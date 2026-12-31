using Content.Shared.Alert;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Emoting.Surrender;

[RegisterComponent, NetworkedComponent]
public sealed partial class SurrenderingComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype> Alert = "Surrendering";
}

public sealed partial class StopSurrenderingAlertEvent : BaseAlertEvent;
