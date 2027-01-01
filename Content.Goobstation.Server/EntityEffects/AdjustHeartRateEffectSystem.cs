using Content.Goobstation.Server.Medical.Heart;
using Content.Goobstation.Shared.EntityEffects;
using Content.Goobstation.Shared.Medical.Heart;
using Content.Shared.EntityEffects;
using Robust.Shared.Random;

namespace Content.Goobstation.Server.EntityEffects;

public sealed partial class AdjustHeartRateEffectSystem : EntityEffectSystem<HeartRateComponent, AdjustHeartRate>
{
    [Dependency] private HeartRateSystem _heart = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Effect(Entity<HeartRateComponent> ent, ref EntityEffectEvent<AdjustHeartRate> args)
    {
        var effect = args.Effect;
        if (effect.RestartChance > 0f && HasComp<CardiacArrestComponent>(ent) && _random.Prob(effect.RestartChance))
            _heart.RestartHeart(ent);

        if (effect.Amount != 0f)
            _heart.AdjustRate(ent, effect.Amount, effect.Cap, effect.Floor);
    }
}
