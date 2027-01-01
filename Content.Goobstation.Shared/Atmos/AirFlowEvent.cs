using System.Numerics;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Atmos;

[Serializable, NetSerializable]
public sealed class AirFlowEvent(NetEntity grid, Dictionary<Vector2i, ushort[]> chunks) : EntityEventArgs
{
    public readonly NetEntity Grid = grid;
    public readonly Dictionary<Vector2i, ushort[]> Chunks = chunks;
}

public static class AirFlow
{
    public const int ChunkSize = 8;

    private const int MaxStrength = 31;
    private const int Headings = 32;

    public static ushort Pack(Vector2i relative, Vector2 flow)
    {
        var position = relative.Y * ChunkSize + relative.X;
        var turn = MathF.Atan2(flow.Y, flow.X) / MathF.Tau;
        var heading = (int) MathF.Round(turn * Headings) & (Headings - 1);
        var level = (int) MathF.Round(Math.Clamp(flow.Length(), 0f, 1f) * MaxStrength);
        return (ushort) ((position << 10) | (heading << 5) | level);
    }

    public static (Vector2i Relative, Vector2 Flow) Unpack(ushort packed)
    {
        var position = packed >> 10;
        var angle = ((packed >> 5) & (Headings - 1)) * MathF.Tau / Headings;
        var strength = (packed & MaxStrength) / (float) MaxStrength;
        return (new Vector2i(position % ChunkSize, position / ChunkSize),
            new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * strength);
    }
}
