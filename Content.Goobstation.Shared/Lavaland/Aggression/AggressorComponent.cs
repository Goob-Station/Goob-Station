using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Lavaland.Aggression;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AggressorComponent : Component
{
    [DataField, AutoNetworkedField]
    public HashSet<EntityUid> Aggressives = new();
}
