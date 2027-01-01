using Content.Goobstation.Server.Medical.Injuries;
using Content.Goobstation.Shared.EntityEffects;
using Content.Goobstation.Shared.Medical.Injuries;
using Content.Shared.EntityEffects;

namespace Content.Goobstation.Server.EntityEffects;

public sealed partial class AdjustConcussionEffectSystem : EntityEffectSystem<ConcussedComponent, AdjustConcussion>
{
    [Dependency] private ConcussionSystem _concussion = default!;

    protected override void Effect(Entity<ConcussedComponent> ent, ref EntityEffectEvent<AdjustConcussion> args)
    {
        _concussion.AdjustLevel(ent, args.Effect.Amount);
    }
}
