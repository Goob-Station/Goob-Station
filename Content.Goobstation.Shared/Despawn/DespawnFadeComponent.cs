using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Despawn;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DespawnFadeComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Duration = 0.25f;

    [ViewVariables]
    public TimeSpan Started;

    [ViewVariables]
    public float? Energy;

    [ViewVariables]
    public float? Alpha;
}
