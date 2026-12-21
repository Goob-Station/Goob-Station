using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Physics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.ContinuousBeam;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ContinuousBeamComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Active;

    [DataField, AutoNetworkedField]
    public EntityUid? Shooter;

    [DataField, AutoNetworkedField]
    public Vector2? AimDirection;

    [DataField, AutoNetworkedField]
    public EntityUid? Target;

    [DataField, AutoNetworkedField]
    public Vector2 LocalDirection = new(0f, -1f);

    [DataField, AutoNetworkedField]
    public float Offset;

    [DataField, AutoNetworkedField]
    public float Range = 20f;

    [DataField, AutoNetworkedField]
    public CollisionGroup CollisionMask = CollisionGroup.Opaque;

    [DataField, AutoNetworkedField]
    public bool PenetrateMobs;

    [DataField, AutoNetworkedField]
    public TimeSpan? ActiveUntil;

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public float DamageMultiplier = 1f;

    [DataField]
    public Color? HitColor = Color.Red;

    [DataField]
    public TimeSpan TickInterval = TimeSpan.FromSeconds(0.25);

    [ViewVariables]
    public TimeSpan NextTick;

    [ViewVariables]
    public float Length;

    [ViewVariables]
    public bool Obstructed;

    [ViewVariables]
    public EntityUid? Blocker;

    [ViewVariables]
    public HashSet<EntityUid> Victims = new();

    [DataField(required: true)]
    public SpriteSpecifier Sprite = default!;

    [DataField]
    public float Width = 1f;

    [DataField]
    public SoundSpecifier? StartSound;

    [DataField]
    public SoundSpecifier? LoopSound;
}
