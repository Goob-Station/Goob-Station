using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Orbiting;

/// <summary>
/// Spawns a ring of entities that orbit around this entity.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class OrbitingRingComponent : Component
{
    /// <summary>
    /// The prototype spawned in the ring.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Prototype;

    /// <summary>
    /// How far the ring goes before it stops growing.
    /// </summary>
    [DataField]
    public float Distance = 2f;

    /// <summary>
    /// How quickly the ring grows.
    /// </summary>
    [DataField]
    public float GrowSpeed = 1f;

    /// <summary>
    /// Speed at which the ring rotates.
    /// </summary>
    [DataField]
    public float RotationSpeed = MathF.Tau;

    /// <summary>
    /// How many entities to spawn around this entity.
    /// </summary>
    [DataField]
    public int Count = 7;

    /// <summary>
    /// If not null, what to say when the ring spawns in.
    /// </summary>
    [DataField]
    public LocId? Speech;

    /// <summary>
    /// Sound played when the ring is spawned.
    /// </summary>
    [DataField]
    public SoundSpecifier? Sound;
}
