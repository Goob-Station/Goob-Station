using Robust.Shared.Serialization;

namespace Content.Goobstation.Shared.Atmos;

[Serializable, NetSerializable]
public sealed class BreathFogEvent(NetEntity breather) : EntityEventArgs
{
    public readonly NetEntity Breather = breather;
}
