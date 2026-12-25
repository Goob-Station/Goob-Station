using System.Numerics;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Splatter;

[Serializable, NetSerializable]
public sealed class SplatterSprayEvent : EntityEventArgs
{
    public ProtoId<SplatterStylePrototype> Style;
    public NetEntity Source;
    public NetCoordinates Origin;
    public Color Color;
    public Vector2 Direction;
    public Vector2 EmitOffset;
    public float EmitHeight;
    public float Mist;
    public byte Chunks;
    public List<SplatterFlight> Flights = new();
}

[Serializable, NetSerializable]
public record struct SplatterFlight(Vector2 Start, float Height, Vector2 Target, float Time, byte Size);
