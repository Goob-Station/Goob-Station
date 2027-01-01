using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Medical.Injuries;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ConcussedComponent : Component
{
    public const float MaxLevel = 3f;

    [DataField, AutoNetworkedField]
    public float Level;

    [ViewVariables]
    public float ExactLevel;

    [ViewVariables]
    public float LastRing;
}

[RegisterComponent]
public sealed partial class ConcussionTraumaComponent : Component;
