using System.Numerics;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Goobstation.Shared.Projectiles.ImpactMarks;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(ImpactMarksSystem))]
public sealed partial class BulletHolesComponent : Component
{
    [DataField]
    public int MaxHoles = 15;

    [DataField]
    public FixedPoint2 MinDamage = 5;

    [DataField]
    public float MaxOffset = 0.375f;

    [DataField]
    public float MaxDepth = 0.35f;

    [DataField]
    public FixedPoint2 DentMinDamage = 10;

    [DataField]
    public float DentMaxOffset = 0.25f;

    [DataField]
    public int DentVariants = 3;

    [DataField]
    public ResPath Sprite = new("/Textures/_Goobstation/Effects/bullet_holes.rsi");

    [DataField, AutoNetworkedField]
    public List<BulletHole> Holes = new();

    [DataField, AutoNetworkedField]
    public int NextIndex;
}

[DataDefinition, Serializable, NetSerializable]
public partial record struct BulletHole
{
    [DataField]
    public Vector2 Offset;

    [DataField]
    public Angle Rotation;

    [DataField]
    public BulletHoleType Type;

    [DataField]
    public byte Variant;
}

[Serializable, NetSerializable]
public enum BulletHoleType : byte
{
    Bullet,
    Scorch,
    Dent,
}
