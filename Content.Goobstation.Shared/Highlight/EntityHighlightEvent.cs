using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Highlight;

[Serializable, NetSerializable]
public sealed class EntityHighlightEvent(NetEntity source, NetEntity? target, Color color, TimeSpan expiresAt) : EntityEventArgs
{
    public readonly NetEntity Source = source;
    public readonly NetEntity? Target = target;
    public readonly Color Color = color;
    public readonly TimeSpan ExpiresAt = expiresAt;
}
