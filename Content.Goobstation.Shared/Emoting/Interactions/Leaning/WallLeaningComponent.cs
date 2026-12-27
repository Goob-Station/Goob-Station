using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Emoting.Interactions.Leaning;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class WallLeaningComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Wall;

    [DataField]
    public float Distance = 0.15f;

    [DataField]
    public Angle Tilt = Angle.FromDegrees(8);

    [DataField]
    public float TiltPivotHeight = 0.4f;

    [ViewVariables]
    public Vector2 AppliedOffset;

    [ViewVariables]
    public Angle AppliedRotation;
}
