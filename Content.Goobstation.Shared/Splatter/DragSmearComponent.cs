using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Splatter;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DragSmearComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public float Wetness;

    [ViewVariables, AutoNetworkedField]
    public TimeSpan LastSmear;
}
