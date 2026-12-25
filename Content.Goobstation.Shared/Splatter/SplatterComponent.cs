using System.Numerics;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Splatter;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class SplatterComponent : Component
{
    [DataField]
    public string Solution = "splatter";

    [DataField]
    public int MaxDrops = 40;

    [DataField]
    public int MaxPalette = 4;

    [DataField]
    public FixedPoint2 KeepVolume = 1;

    [ViewVariables, AutoNetworkedField]
    public List<SplatterDrop> Drops = new();

    [ViewVariables, AutoNetworkedField]
    public List<SplatterColor> Palette = new();

    [ViewVariables, AutoNetworkedField]
    public int NextIndex;
}

[Serializable, NetSerializable]
public record struct SplatterDrop(
    sbyte X,
    sbyte Y,
    SplatterShape Shape,
    byte Variant,
    byte Direction,
    byte Color,
    byte Shade,
    byte Alpha,
    byte Size,
    TimeSpan Time);

[Serializable, NetSerializable]
public record struct SplatterColor(Color Fresh, Color Dried, TimeSpan DryTime, ProtoId<SplatterStylePrototype> Style);

[Serializable, NetSerializable]
public enum SplatterShape : byte
{
    Drip,
    Drop,
    Splat,
    Streak,
    Smear,
    Chunk,
}

public static class SplatterShapes
{
    public const int MinShade = 205;
    public const float FullSize = 100f;
    public const int SmearStrengths = 3;

    public static int Variants(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Splat => 8,
            SplatterShape.Smear => SmearStrengths,
            SplatterShape.Chunk => 5,
            _ => 6,
        };
    }

    public static byte PackDirection(Vector2 direction)
    {
        if (direction.LengthSquared() < 0.0001f)
            return 0;

        var turn = MathF.Atan2(direction.Y, direction.X) / MathF.Tau;
        return (byte) ((int) MathF.Round(turn * 256f) & 0xFF);
    }

    public static float UnpackDirection(byte direction)
    {
        return direction / 256f * MathF.Tau;
    }

    public static byte PackSize(float scale)
    {
        return (byte) Math.Clamp((int) MathF.Round(scale * FullSize), 20, 255);
    }

    public static bool Directional(SplatterShape shape)
    {
        return shape is SplatterShape.Streak or SplatterShape.Smear;
    }

    public static byte ParticleSize(SplatterShape shape)
    {
        return shape switch
        {
            SplatterShape.Drip => 0,
            SplatterShape.Splat or SplatterShape.Chunk => 2,
            _ => 1,
        };
    }
}
