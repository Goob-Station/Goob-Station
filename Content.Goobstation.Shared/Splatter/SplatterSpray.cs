using System.Numerics;
using Content.Shared.Chemistry.Components;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Splatter;

public sealed class SplatterSpray(
    EntityUid source,
    EntityUid grid,
    Vector2 origin,
    Angle rotation,
    ProtoId<SplatterStylePrototype> style,
    Color color,
    Solution pool,
    int seed)
{
    private const float MinJitter = 0.82f;
    private const float MaxJitter = 1.24f;

    public readonly EntityUid Source = source;
    public readonly EntityUid Grid = grid;
    public readonly Vector2 Origin = origin;
    public readonly Angle Rotation = rotation;
    public readonly ProtoId<SplatterStylePrototype> Style = style;
    public readonly Color Color = color;
    public readonly Solution Pool = pool;
    public readonly System.Random Random = new(seed);

    public EntityUid? Predictor;
    public Vector2 Velocity;
    public float Inherit;
    public float Scale = 1f;
    public Vector2 Direction;
    public Vector2 EmitOffset;
    public float EmitHeight;
    public float Mist;
    public byte Chunks;

    public readonly List<SplatterShot> Shots = new();

    public Vector2 ToWorld(Vector2 local)
    {
        return Rotation.RotateVec(local);
    }

    public float NextFloat()
    {
        return (float) Random.NextDouble();
    }

    public float NextFloat(float min, float max)
    {
        return min + (max - min) * NextFloat();
    }

    public bool Prob(float chance)
    {
        return NextFloat() < chance;
    }

    public void Add(
        Vector2 start,
        float height,
        Vector2 target,
        float time,
        SplatterShape shape,
        float weight = 1f,
        byte alpha = 255,
        int variant = -1,
        float scale = 1f)
    {
        var variants = SplatterShapes.Variants(shape);
        var rolled = Random.Next(variants);
        var size = shape == SplatterShape.Smear ? scale : scale * Scale * NextFloat(MinJitter, MaxJitter);
        Shots.Add(new SplatterShot(start,
            height,
            target,
            time,
            shape,
            weight,
            (byte) (variant >= 0 ? Math.Min(variant, variants - 1) : rolled),
            (byte) Random.Next(SplatterShapes.MinShade, 256),
            (byte) Random.Next(256),
            alpha,
            SplatterShapes.PackSize(size)));
    }
}

public readonly record struct SplatterShot(
    Vector2 Start,
    float Height,
    Vector2 Target,
    float Time,
    SplatterShape Shape,
    float Weight,
    byte Variant,
    byte Shade,
    byte Spin,
    byte Alpha,
    byte Size);

public readonly record struct SplatterLanding(
    EntityUid Grid,
    Vector2i Tile,
    Vector2i Face,
    SplatterDrop Drop,
    float Time,
    Solution Solution);
