using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Disposable;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DisposableComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Used;

    [DataField]
    public TimeSpan? WearLimit;

    [DataField]
    public TimeSpan WornTime;
}
