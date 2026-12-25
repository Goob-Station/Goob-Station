using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;

namespace Content.Goobstation.Shared.Emoting.Surrender;

public sealed partial class SurrenderEntityEffectSystem : EntityEffectSystem<MobStateComponent, Surrender>
{
    [Dependency] private SurrenderSystem _surrender = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<Surrender> args)
    {
        _surrender.TrySurrender(entity);
    }
}

public sealed partial class Surrender : EntityEffectBase<Surrender>;
