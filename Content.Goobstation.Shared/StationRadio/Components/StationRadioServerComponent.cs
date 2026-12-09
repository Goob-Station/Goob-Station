using Content.Goobstation.Shared.StationRadio.Systems;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.StationRadio.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StationRadioServerComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public RadioStats CurrentRadioStats;
}
