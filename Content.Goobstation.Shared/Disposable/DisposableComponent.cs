using Robust.Shared.GameStates;
using Robust.Shared.Timing;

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

    [ViewVariables]
    public GameTick EquippedTick;

    [ViewVariables]
    public GameTick LeftHandTick;
}
