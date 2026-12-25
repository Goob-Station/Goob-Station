using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Orbiting;

/// <summary>
/// Makes this entity orbit around a parent entity, optionally growing outwards up to a maximum radius.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class OrbitingComponent : Component
{
    /// <summary>
    /// This is just to handle edge cases in which if it ever gets reparented it stops orbiting.
    /// </summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadOnly)]
    public EntityUid Target;

    /// <summary>
    /// The angle at which the orbit started.
    /// </summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadOnly)]
    public float StartAngle;

    /// <summary>
    /// When the orbit started.
    /// </summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan StartTime;

    /// <summary>
    /// Maximum distance from the target.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MaxRadius = 2f;

    /// <summary>
    /// How quickly the orbit expands outwards, in tiles per second.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float GrowSpeed = 1f;

    /// <summary>
    /// Speed at which it rotates.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float RotationSpeed = MathF.Tau; // 1 full rotation per second
}
