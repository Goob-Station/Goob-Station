using Content.Goobstation.Shared.Despawn;

namespace Content.Goobstation.Server.Despawn;

public sealed partial class DespawnFadeSystem : SharedDespawnFadeSystem
{
    protected override bool ControlsDespawn(EntityUid uid)
    {
        return true;
    }
}
