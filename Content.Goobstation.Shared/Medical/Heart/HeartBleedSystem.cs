using Content.Shared.Body.Events;

namespace Content.Goobstation.Shared.Medical.Heart;

public sealed partial class HeartBleedSystem : EntitySystem
{
    private const float RestingRate = 75f;
    private const float StoppedBleed = 0.25f;
    private const float MinBleed = 0.6f;
    private const float MaxBleed = 1.75f;

    [SubscribeLocalEvent]
    private void OnBleedModifier(Entity<HeartRateComponent> ent, ref BleedModifierEvent args)
    {
        args.BleedAmount *= GetBleedMultiplier(ent.Comp);
    }

    public static float GetBleedMultiplier(HeartRateComponent heart)
    {
        if (heart.Rhythm == HeartRhythm.Stopped)
            return StoppedBleed;

        return Math.Clamp(0.5f + 0.5f * heart.Rate / RestingRate, MinBleed, MaxBleed);
    }
}
